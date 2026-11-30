"""Graffiti (transparent PNG), shop signs and billboards for the city. Run: python3 decor.py  (needs Pillow, numpy)."""
import os, random, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter
os.makedirs('tex', exist_ok=True)
F = '/usr/share/fonts/opentype/inter/'
def font(name, size): return ImageFont.truetype(F + name, size)
rnd = random.Random(4)

def graffiti(name, text, fill, edge, w=768, h=384, tilt=-6, sub=None):
    im = Image.new('RGBA', (w * 2, h * 2), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    size = 10
    while True:                                     # biggest size that fits
        f = font('InterDisplay-BlackItalic.otf', size + 8); bb = d.textbbox((0, 0), text, font=f, stroke_width=size // 6)
        if bb[2] - bb[0] > w * 1.55 or bb[3] - bb[1] > h * 1.1: break
        size += 8
    f = font('InterDisplay-BlackItalic.otf', size); sw = max(8, size // 7)
    bb = d.textbbox((0, 0), text, font=f, stroke_width=sw); x = (w * 2 - (bb[2] - bb[0])) / 2 - bb[0]; y = (h * 2 - (bb[3] - bb[1])) / 2 - bb[1] - (30 if sub else 0)
    # spray halo
    halo = Image.new('RGBA', im.size, (0, 0, 0, 0)); hd = ImageDraw.Draw(halo); hd.text((x, y), text, font=f, fill=(*fill, 110), stroke_width=sw * 3, stroke_fill=(*fill, 110))
    im.alpha_composite(halo.filter(ImageFilter.GaussianBlur(26)))
    d.text((x + sw, y + sw), text, font=f, fill=(0, 0, 0, 230), stroke_width=sw, stroke_fill=(0, 0, 0, 230))            # drop shadow
    d.text((x, y), text, font=f, fill=(*fill, 255), stroke_width=sw, stroke_fill=(*edge, 255))
    # highlight band across the letters
    mask = Image.new('L', im.size, 0); ImageDraw.Draw(mask).text((x, y), text, font=f, fill=255)
    band = Image.new('RGBA', im.size, (255, 255, 255, 0)); ImageDraw.Draw(band).rectangle([0, y + (bb[3] - bb[1]) * 0.18, w * 2, y + (bb[3] - bb[1]) * 0.42], fill=(255, 255, 255, 90))
    im.paste(Image.alpha_composite(im, band), (0, 0), mask)
    if sub:
        f2 = font('Inter-BlackItalic.otf', 54); d.text((x + 30, y + (bb[3] - bb[1]) + 34), sub, font=f2, fill=(*edge, 255), stroke_width=8, stroke_fill=(0, 0, 0, 255))
    for _ in range(90):                               # drips and spatter
        px, py = rnd.uniform(60, w * 2 - 60), rnd.uniform(40, h * 2 - 40); r = rnd.uniform(2, 9)
        d.ellipse([px - r, py - r, px + r, py + r], fill=(*(fill if rnd.random() < 0.6 else edge), rnd.randint(120, 230)))
    for _ in range(6):
        px = rnd.uniform(x, x + bb[2] - bb[0]); py = y + (bb[3] - bb[1]) * 0.9; d.line([px, py, px, py + rnd.uniform(40, 150)], fill=(*edge, 230), width=rnd.randint(6, 12))
    im = im.rotate(tilt, resample=Image.BICUBIC).resize((w, h), Image.LANCZOS); im.save(f'tex/{name}.png', optimize=True)

graffiti('graffiti_1', 'HODL', (255, 70, 150), (255, 240, 80))
graffiti('graffiti_2', 'SPECTRE', (60, 220, 255), (20, 30, 120), tilt=-4)
graffiti('graffiti_3', 'RUG PULL', (140, 255, 90), (20, 70, 30), tilt=5)
graffiti('graffiti_4', 'WAGMI', (255, 150, 40), (120, 20, 20), sub='to the moon')
graffiti('graffiti_5', '1337', (190, 110, 255), (255, 255, 255), tilt=-9)
graffiti('graffiti_6', 'NO KEYS', (255, 230, 60), (200, 40, 40), sub='no coins', tilt=3)

def sign(name, text, bg, fg, w=768, h=192, accent=None):
    im = Image.new('RGB', (w, h), bg); d = ImageDraw.Draw(im)
    d.rectangle([8, 8, w - 9, h - 9], outline=accent or fg, width=6)
    size = 150
    while size > 20:
        f = font('InterDisplay-Black.otf', size); bb = d.textbbox((0, 0), text, font=f)
        if bb[2] - bb[0] < w - 70 and bb[3] - bb[1] < h - 50: break
        size -= 6
    d.text(((w - (bb[2] - bb[0])) / 2 - bb[0], (h - (bb[3] - bb[1])) / 2 - bb[1]), text, font=f, fill=fg)
    im.save(f'tex/{name}.jpg', quality=90)

sign('sign_pizza', 'PIZZA', (200, 40, 30), (255, 240, 200)); sign('sign_coffee', 'COFFEE', (70, 45, 30), (245, 225, 190))
sign('sign_market', '24/7 MARKET', (20, 110, 60), (255, 255, 255)); sign('sign_laundry', 'LAUNDRY', (40, 120, 200), (255, 255, 255))
sign('sign_bar', 'BAR & GRILL', (25, 25, 30), (255, 190, 60), accent=(255, 80, 60)); sign('sign_tattoo', 'TATTOO', (15, 15, 18), (255, 60, 140))
sign('sign_gym', 'IRON GYM', (240, 200, 30), (20, 20, 20)); sign('sign_phones', 'PHONES', (120, 50, 190), (255, 255, 255))
sign('sign_barber', 'BARBER', (245, 245, 240), (190, 30, 40), accent=(30, 60, 160)); sign('sign_books', 'BOOKS', (235, 225, 200), (60, 40, 30))
sign('sign_mart', 'MINI MART', (20, 150, 75), (255, 255, 255)); sign('sign_jewel', 'JEWELRY', (95, 40, 150), (255, 215, 90), accent=(255, 215, 90))
sign('sign_pawn', 'PAWN SHOP', (190, 30, 25), (255, 220, 90), accent=(255, 220, 90))

def billboard(name, lines, bg1, bg2, fg, accent):
    w, h = 1024, 512; im = Image.new('RGB', (w, h)); px = im.load()
    for yy in range(h):
        t = yy / h
        for xx in range(w): px[xx, yy] = tuple(int(bg1[i] * (1 - t) + bg2[i] * t) for i in range(3))
    d = ImageDraw.Draw(im)
    for i in range(6): d.ellipse([850 - i * 22, 330 + i * 6, 990 - i * 6, 462 - i * 6], outline=accent, width=4)
    y = 70
    for text, size, col in lines:
        f = font('InterDisplay-Black.otf', size)
        while d.textbbox((0, 0), text, font=f)[2] > w - 110: size -= 6; f = font('InterDisplay-Black.otf', size)
        d.text((60, y), text, font=f, fill=col); y += int(size * 1.12)
    d.rectangle([0, h - 28, w, h], fill=accent); im.save(f'tex/{name}.jpg', quality=90)

billboard('billboard_1', [('SPECTRECOIN', 130, (255, 215, 80)), ('TO THE MOON', 100, (255, 255, 255)), ('buy the dip.', 60, (190, 220, 255))], (20, 20, 60), (70, 30, 120), (255, 255, 255), (255, 215, 80))
billboard('billboard_2', [('WANTED', 170, (255, 240, 220)), ('REWARD 500 SPC', 92, (255, 215, 80)), ('call the city police', 54, (255, 255, 255))], (150, 25, 25), (60, 10, 15), (255, 255, 255), (20, 20, 20))
billboard('billboard_3', [('CITY VAULT', 150, (30, 40, 60)), ('YOUR KEYS.', 96, (20, 110, 60)), ('OUR PROBLEM.', 96, (20, 110, 60))], (245, 235, 205), (225, 205, 150), (30, 40, 60), (30, 40, 60))
names = ['graffiti_%d.png' % i for i in range(1, 7)] + ['sign_pizza.jpg', 'sign_bar.jpg', 'sign_mart.jpg', 'sign_jewel.jpg', 'sign_pawn.jpg', 'billboard_1.jpg', 'billboard_2.jpg', 'billboard_3.jpg']
sheet = Image.new('RGB', (4 * 400, 4 * 210), (120, 110, 100))
for i, n in enumerate(names):
    im = Image.open('tex/' + n).convert('RGBA'); im.thumbnail((390, 200)); sheet.paste(im, ((i % 4) * 400 + 5, (i // 4) * 210 + 5), im)
sheet.save('decor_sheet.png')
