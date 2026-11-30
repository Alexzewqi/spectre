"""Generates the game's tileable textures (albedo + normal map) with numpy. Every map wraps seamlessly.
Run from this folder:  python3 textures.py   (needs numpy and Pillow; writes ./tex and tex_sheet.png)"""
import os
os.makedirs('tex', exist_ok=True)
import numpy as np
from PIL import Image
N = 1024
rng = np.random.default_rng(11)
fy = np.fft.fftfreq(N)[:, None]; fx = np.fft.fftfreq(N)[None, :]; F = np.sqrt(fx * fx + fy * fy); F[0, 0] = 1e-6

def norm01(a):
    a = a - a.min(); return a / (a.max() + 1e-9)
def noise(beta, lo=0.0, hi=1.0):
    """Periodic fractal noise: white noise shaped to a 1/f^beta spectrum, band-limited to [lo, hi] of Nyquist."""
    w = np.fft.fft2(rng.standard_normal((N, N)))
    s = 1.0 / F ** beta; s[(F < lo * 0.5) | (F > hi * 0.5)] = 0
    return norm01(np.real(np.fft.ifft2(w * s)))
def blur(a, sigma):
    return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * sigma) ** 2 * F * F)))
def normal_map(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength * N / 256
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength * N / 256
    n = np.stack([-dx, dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return (n * 0.5 + 0.5)
def save(name, rgb, h, strength):
    Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).save(f'tex/{name}_a.jpg', quality=90)
    Image.fromarray((np.clip(normal_map(h, strength), 0, 1) * 255).astype(np.uint8)).save(f'tex/{name}_n.jpg', quality=90)
def col(c, v):   # colour scaled by a greyscale variation map
    return np.asarray(c)[None, None, :] * v[..., None]
yy, xx = np.mgrid[0:N, 0:N] / N

# asphalt: dark aggregate with speckle and worn patches
fine = noise(0.2, 0.25, 1.0); grain = noise(0.8, 0.05, 0.6); patch = noise(2.2, 0, 0.03)
stones = (fine > 0.72).astype(float)
v = 0.19 + 0.05 * grain + 0.05 * (patch - 0.5) + 0.07 * stones
save('asphalt', col([1.0, 1.0, 1.04], v), 0.6 * fine + 0.4 * grain, 2.2)

# paving: 4x4 concrete slabs with dark joints
def grid(nx, ny, w):
    gx = np.abs(((xx * nx) % 1.0) - 0.5); gy = np.abs(((yy * ny) % 1.0) - 0.5)
    return np.clip((0.5 - np.maximum(gx, gy)) / w, 0, 1)      # 0 in the joint, 1 on the slab
g = grid(4, 4, 0.03); cell = (np.floor(xx * 4) * 7 + np.floor(yy * 4) * 13) % 5 / 5.0
v = (0.56 + 0.08 * (cell - 0.5) + 0.07 * (noise(1.6, 0, 0.2) - 0.5) + 0.05 * (noise(0.3, 0.3, 1) - 0.5)) * (0.55 + 0.45 * g)
save('paving', col([1.0, 0.99, 0.96], v), 0.75 * g + 0.25 * noise(0.5, 0.2, 1), 2.6)

# concrete: pale with blotches, pores and faint formwork lines
pores = (noise(0.1, 0.4, 1) > 0.83).astype(float)
v = 0.66 + 0.1 * (noise(2.0, 0, 0.05) - 0.5) + 0.05 * (noise(0.9, 0.05, 0.5) - 0.5) - 0.12 * blur(pores, 0.6)
save('concrete', col([1.0, 0.99, 0.97], v), 0.7 * noise(1.0, 0.05, 0.6) - 0.5 * blur(pores, 0.8), 1.4)

# brick: running bond, 8 across x 24 courses, per-brick tone, recessed mortar
rows, cols = 24, 8
r = np.floor(yy * rows); off = (r % 2) * 0.5
bx = (xx * cols + off) % 1.0; by = (yy * rows) % 1.0
m = np.clip(np.minimum(np.minimum(bx, 1 - bx) * cols / rows * 3.2, np.minimum(by, 1 - by)) / 0.09, 0, 1)   # 0 mortar, 1 brick face
bid = (np.floor(xx * cols + off) % cols) * 31 + r * 17
tone = (np.sin(bid * 12.9898) * 43758.5453) % 1.0
face = 0.62 + 0.2 * (tone - 0.5) + 0.1 * (noise(1.2, 0.02, 0.5) - 0.5) + 0.06 * (noise(0.2, 0.4, 1) - 0.5)
v = face * m + 0.86 * (1 - m)
save('brick', col([1.0, 0.97, 0.94], v), 0.8 * m + 0.2 * noise(0.6, 0.2, 1), 3.0)

# plaster: near white, soft staining, fine sand grain
v = 0.86 + 0.07 * (noise(2.4, 0, 0.03) - 0.5) + 0.04 * (noise(0.2, 0.5, 1) - 0.5)
save('plaster', col([1, 1, 1], v), noise(0.4, 0.3, 1), 0.9)

# roof: dark bitumen with gravel
gr = noise(0.1, 0.3, 1)
v = 0.3 + 0.1 * (gr > 0.6) + 0.06 * (noise(2.0, 0, 0.05) - 0.5)
save('roof', col([1.0, 0.98, 0.95], v), gr, 2.4)

# wood: 8 vertical planks with stretched grain
pl = np.floor(xx * 8); pt = (np.sin(pl * 91.7) * 1000) % 1.0
w = np.fft.fft2(rng.standard_normal((N, N))); s = 1.0 / (np.sqrt((fx * 1.0) ** 2 + (fy * 14) ** 2) + 1e-4) ** 1.3
grainw = norm01(np.real(np.fft.ifft2(w * s)))
gap = np.clip(np.minimum((xx * 8) % 1.0, 1 - (xx * 8) % 1.0) / 0.035, 0, 1)
v = (0.5 + 0.2 * (pt - 0.5) + 0.22 * (grainw - 0.5)) * (0.45 + 0.55 * gap)
save('wood', np.clip(col([0.78, 0.56, 0.36], v * 1.35), 0, 1), 0.6 * gap + 0.4 * grainw, 2.2)

# metal: corrugated sheet with light weathering
ridge = 0.5 + 0.5 * np.sin(xx * 2 * np.pi * 16)
v = 0.58 + 0.1 * (ridge - 0.5) + 0.08 * (noise(2.0, 0, 0.06) - 0.5) + 0.03 * (noise(0.3, 0.4, 1) - 0.5)
rust = np.clip((noise(2.2, 0, 0.05) - 0.62) * 5, 0, 1)
rgb = col([0.95, 0.98, 1.0], v) * (1 - rust[..., None] * 0.6) + np.asarray([0.42, 0.22, 0.1])[None, None, :] * rust[..., None] * 0.6
save('metal', rgb, ridge + 0.1 * noise(0.5, 0.3, 1), 2.0)

# grass: mown lawn
a = noise(1.8, 0, 0.08); b = noise(0.4, 0.2, 1)
rgb = np.stack([0.2 + 0.1 * a + 0.06 * b, 0.4 + 0.14 * a + 0.1 * b, 0.13 + 0.05 * a + 0.04 * b], -1)
save('grass', rgb, b, 1.6)

# contact sheet for a quick look
names = ['asphalt', 'paving', 'concrete', 'brick', 'plaster', 'roof', 'wood', 'metal', 'grass']
sheet = Image.new('RGB', (len(names) * 260, 520))
for i, n in enumerate(names):
    sheet.paste(Image.open(f'tex/{n}_a.jpg').resize((256, 256)), (i * 260, 0)); sheet.paste(Image.open(f'tex/{n}_n.jpg').resize((256, 256)), (i * 260, 260))
sheet.save('tex_sheet.png')
