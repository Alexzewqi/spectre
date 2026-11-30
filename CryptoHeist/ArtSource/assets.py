"""
Crypto Heist asset builder (run: blender -b -P assets.py -- <out_dir> <tex_dir>).
Models city buildings and props, writes one FBX per asset for Unity, a meta.json with
bounds, and assets.blend (one collection per asset) for preview renders.
Blender space: Z up, model front faces -Y, origin at the bottom centre, metres.
"""
import bpy, bmesh, json, math, os, random, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv else 'out'
TEX = argv[1] if len(argv) > 1 else 'tex2'
os.makedirs(OUT, exist_ok=True)

# name: (texture or None, tint, roughness, metallic, emission strength, tile size in metres)
MATS = {
    'wall_brick_red': ('brick', (0.74, 0.37, 0.29), 0.85, 0, 0, 2.0), 'wall_brick_brown': ('brick', (0.56, 0.4, 0.3), 0.85, 0, 0, 2.0),
    'wall_brick_tan': ('brick', (0.88, 0.75, 0.55), 0.85, 0, 0, 2.0), 'wall_plaster_cream': ('plaster', (0.95, 0.9, 0.78), 0.9, 0, 0, 3.0),
    'wall_plaster_grey': ('plaster', (0.78, 0.8, 0.83), 0.9, 0, 0, 3.0), 'wall_plaster_blue': ('plaster', (0.64, 0.74, 0.83), 0.9, 0, 0, 3.0),
    'wall_plaster_white': ('plaster', (0.96, 0.96, 0.95), 0.9, 0, 0, 3.0), 'wall_concrete': ('concrete', (0.84, 0.84, 0.84), 0.8, 0, 0, 3.0),
    'trim_stone': ('concrete', (1.0, 0.98, 0.93), 0.75, 0, 0, 3.0), 'roof': ('roof', (1, 1, 1), 0.95, 0, 0, 3.0),
    'frame_dark': (None, (0.1, 0.11, 0.13), 0.45, 0.7, 0, 1), 'frame_light': (None, (0.86, 0.86, 0.87), 0.5, 0.2, 0, 1),
    'glass': (None, (0.09, 0.13, 0.17), 0.04, 0.0, 0, 1), 'spandrel': (None, (0.13, 0.17, 0.22), 0.25, 0.6, 0, 1),
    'metal_painted': (None, (0.62, 0.64, 0.67), 0.5, 0.6, 0, 1), 'metal_dark': (None, (0.09, 0.09, 0.1), 0.45, 0.8, 0, 1),
    'metal_green': (None, (0.1, 0.24, 0.17), 0.45, 0.6, 0, 1), 'metal_alu': (None, (0.78, 0.79, 0.81), 0.35, 1.0, 0, 1),
    'metal_olive': (None, (0.3, 0.34, 0.24), 0.55, 0.5, 0, 1), 'paint_red': (None, (0.72, 0.1, 0.08), 0.4, 0.3, 0, 1),
    'paint_yellow': (None, (0.92, 0.72, 0.1), 0.45, 0.2, 0, 1), 'plastic_black': (None, (0.05, 0.05, 0.055), 0.5, 0, 0, 1),
    'door_wood': ('wood', (0.75, 0.6, 0.5), 0.6, 0, 0, 2.0), 'bench_wood': ('wood', (1, 0.95, 0.9), 0.6, 0, 0, 2.0),
    'awning_red': (None, (0.62, 0.12, 0.12), 0.9, 0, 0, 1), 'awning_green': (None, (0.1, 0.36, 0.22), 0.9, 0, 0, 1),
    'awning_blue': (None, (0.12, 0.26, 0.5), 0.9, 0, 0, 1), 'awning_stripe': (None, (0.92, 0.9, 0.84), 0.9, 0, 0, 1),
    'pcb': (None, (0.05, 0.3, 0.14), 0.5, 0.1, 0, 1), 'gold': (None, (1.0, 0.78, 0.25), 0.3, 1.0, 0, 1),
    'lens_warm': (None, (1.0, 0.93, 0.7), 0.3, 0, 4.0, 1), 'light_red': (None, (1.0, 0.12, 0.08), 0.3, 0, 3.0, 1),
    'light_amber': (None, (0.35, 0.24, 0.03), 0.3, 0, 0, 1), 'light_green': (None, (0.03, 0.3, 0.1), 0.3, 0, 0, 1),
    'screen': (None, (0.2, 1.0, 0.75), 0.2, 0, 2.5, 1), 'led_green': (None, (0.2, 1.0, 0.3), 0.3, 0, 3.0, 1),
    'led_rgb': (None, (0.7, 0.3, 1.0), 0.3, 0, 3.0, 1),
}
json.dump({k: {'tex': v[0], 'tint': v[1], 'rough': v[2], 'metal': v[3], 'emit': v[4], 'tile': v[5]} for k, v in MATS.items()}, open(os.path.join(OUT, 'mats.json'), 'w'), indent=1)

bpy.ops.wm.read_factory_settings(use_empty=True)
_images = {}

def image(name):
    if name not in _images:
        _images[name] = bpy.data.images.load(os.path.abspath(os.path.join(TEX, name)))
    return _images[name]

def lin(c):
    """Unity colours are sRGB; Blender shader inputs are linear."""
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)

def material(name):
    m = bpy.data.materials.get(name)
    if m: return m
    tex, tint, rough, metal, emit, tile = MATS[name]
    tint = lin(tint)
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    b.inputs['Base Color'].default_value = (*tint, 1)
    if emit > 0:
        b.inputs['Emission Color'].default_value = (*tint, 1); b.inputs['Emission Strength'].default_value = emit
    if tex:
        a = nt.nodes.new('ShaderNodeTexImage'); a.image = image(tex + '_a.jpg')
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        nt.links.new(a.outputs['Color'], mix.inputs[6]); mix.inputs[7].default_value = (*tint, 1)
        nt.links.new(mix.outputs[2], b.inputs['Base Color'])
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = image(tex + '_n.jpg'); n.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = 1.0
        nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    return m


class Builder:
    """Accumulates quads with UVs into one mesh with several materials."""
    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new('UVMap'); self.slots = []; self.smooth = False

    def slot(self, mat):
        if mat not in self.slots: self.slots.append(mat)
        return self.slots.index(mat)

    def quad(self, pts, mat, uvs=None, smooth=False):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs); f.material_index = self.slot(mat); f.smooth = smooth
        tile = MATS[mat][5]
        if uvs is None:
            # planar UVs in metres along the face's own axes
            n = (Vector(pts[1]) - Vector(pts[0])).cross(Vector(pts[2]) - Vector(pts[0])).normalized()
            ax = Vector((0, 0, 1)).cross(n)
            ax = Vector((1, 0, 0)) if ax.length < 1e-4 else ax.normalized()
            ay = n.cross(ax)
            uvs = [(Vector(p).dot(ax), Vector(p).dot(ay)) for p in pts]
        for l, uv in zip(f.loops, uvs): l[self.uv].uv = (uv[0] / tile, uv[1] / tile)
        return f

    def box(self, c, size, mat, rot=None, skip=''):
        """Axis box centred on c. skip: letters of faces to leave out (x X y Y z Z = min/max sides)."""
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        P = lambda x, y, z: (Vector(c) + (rot @ Vector((x, y, z)) if rot else Vector((x, y, z))))
        faces = {'x': [(-hx, hy, -hz), (-hx, -hy, -hz), (-hx, -hy, hz), (-hx, hy, hz)], 'X': [(hx, -hy, -hz), (hx, hy, -hz), (hx, hy, hz), (hx, -hy, hz)],
                 'y': [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz)], 'Y': [(hx, hy, -hz), (-hx, hy, -hz), (-hx, hy, hz), (hx, hy, hz)],
                 'z': [(-hx, hy, -hz), (hx, hy, -hz), (hx, -hy, -hz), (-hx, -hy, -hz)], 'Z': [(-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]}
        for k, f in faces.items():
            if k not in skip: self.quad([P(*p) for p in f], mat)

    def cyl(self, base, r0, r1, h, mat, seg=14, axis='z', caps=True):
        """Tapered cylinder from base along an axis, smooth shaded."""
        M = {'z': Matrix.Identity(3), 'x': Matrix.Rotation(math.radians(90), 3, 'Y'), 'y': Matrix.Rotation(math.radians(-90), 3, 'X')}[axis]
        ring = lambda r, z: [Vector(base) + M @ Vector((math.cos(2 * math.pi * i / seg) * r, math.sin(2 * math.pi * i / seg) * r, z)) for i in range(seg)]
        a, b = ring(r0, 0), ring(r1, h)
        for i in range(seg):
            j = (i + 1) % seg
            self.quad([a[i], a[j], b[j], b[i]], mat, smooth=True)
        if caps:
            for rr, flip in ((b, False), (a, True)):
                vs = [self.bm.verts.new(p) for p in (rr[::-1] if flip else rr)]
                f = self.bm.faces.new(vs); f.material_index = self.slot(mat)
                for l in f.loops: l[self.uv].uv = (l.vert.co.x, l.vert.co.y)

    def finish(self, bevel=0.0):
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        for s in self.slots: me.materials.append(material(s))
        ob = bpy.data.objects.new(self.name, me)
        col = bpy.data.collections.new(self.name); bpy.context.scene.collection.children.link(col); col.objects.link(ob)
        me.use_auto_smooth = True; me.auto_smooth_angle = math.radians(40)
        if bevel > 0:
            bpy.context.view_layer.objects.active = ob
            bmesh_ob = bmesh.new(); bmesh_ob.from_mesh(me)
            bmesh.ops.remove_doubles(bmesh_ob, verts=bmesh_ob.verts, dist=1e-5)
            edges = [e for e in bmesh_ob.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(50)]
            bmesh.ops.bevel(bmesh_ob, geom=edges, offset=bevel, segments=2, profile=0.6, affect='EDGES', clamp_overlap=True)
            for f in bmesh_ob.faces: f.smooth = True
            bmesh_ob.to_mesh(me); bmesh_ob.free()
        return ob


# ------------------------------------------------------------------------------------------ buildings

def building(name, wall, floors, seed, trim='trim_stone', frame='frame_light', awning='awning_red', W=11.6, D=11.6,
             ground=4.0, storey=3.2, bay=2.9, win_w=0.52, win_h=1.75, ribbon=False, tower=False, cornice=True):
    rnd = random.Random(seed); b = Builder(name)
    H = ground + floors * storey; top = H + 1.0
    sides = [(Vector((-W / 2, -D / 2, 0)), Vector((1, 0, 0)), Vector((0, -1, 0)), W), (Vector((W / 2, -D / 2, 0)), Vector((0, 1, 0)), Vector((1, 0, 0)), D),
             (Vector((W / 2, D / 2, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), W), (Vector((-W / 2, D / 2, 0)), Vector((0, -1, 0)), Vector((-1, 0, 0)), D)]
    Z = Vector((0, 0, 1)); uoff = 0.0
    for si, (p0, U, N, L) in enumerate(sides):
        P = lambda u, v, d=0.0: p0 + U * u + Z * v - N * d
        def face(u0, v0, u1, v1, mat, d=0.0):
            if u1 - u0 < 1e-4 or v1 - v0 < 1e-4: return
            b.quad([P(u0, v0, d), P(u1, v0, d), P(u1, v1, d), P(u0, v1, d)], mat, [(uoff + u0, v0), (uoff + u1, v0), (uoff + u1, v1), (uoff + u0, v1)])
        def opening(u0, v0, u1, v1, depth, fill, sill=True, mullions=(1, 1), fr=frame):
            """Recessed opening: reveals, the fill pane, a frame grid and an optional projecting sill."""
            b.quad([P(u0, v0), P(u0, v0, depth), P(u0, v1, depth), P(u0, v1)], trim); b.quad([P(u1, v0, depth), P(u1, v0), P(u1, v1), P(u1, v1, depth)], trim)
            b.quad([P(u0, v1), P(u0, v1, depth), P(u1, v1, depth), P(u1, v1)], trim); b.quad([P(u0, v0, depth), P(u0, v0), P(u1, v0), P(u1, v0, depth)], trim)
            face(u0, v0, u1, v1, fill, depth)
            t = 0.05; fd = depth - 0.035
            for (a0, c0, a1, c1) in [(u0, v0, u0 + t, v1), (u1 - t, v0, u1, v1), (u0, v0, u1, v0 + t), (u0, v1 - t, u1, v1)]: face(a0, c0, a1, c1, fr, fd)
            for i in range(1, mullions[0] + 1):
                x = u0 + (u1 - u0) * i / (mullions[0] + 1); face(x - t / 2, v0, x + t / 2, v1, fr, fd)
            for i in range(1, mullions[1] + 1):
                y = v0 + (v1 - v0) * i / (mullions[1] + 1); face(u0, y - t / 2, u1, y + t / 2, fr, fd)
            if sill:
                c = P((u0 + u1) / 2, v0 - 0.06, -0.07); R = Matrix((U, N, Z)).transposed()
                b.box(c, (u1 - u0 + 0.24, 0.3, 0.12), trim, R)

        nb = max(2, round(L / bay)); bw = L / nb; front = si == 0
        # --- ground floor
        if front:
            door = nb // 2
            for i in range(nb):
                u0, u1 = i * bw, (i + 1) * bw; m = 0.3
                if i == door:
                    face(u0, 0, u0 + bw / 2 - 0.75, ground, wall); face(u0 + bw / 2 + 0.75, 0, u1, ground, wall); face(u0 + bw / 2 - 0.75, 2.5, u0 + bw / 2 + 0.75, ground, wall)
                    opening(u0 + bw / 2 - 0.75, 0, u0 + bw / 2 + 0.75, 2.5, 0.3, 'door_wood' if not tower else 'glass', sill=False, mullions=(1, 0), fr='frame_dark')
                else:
                    face(u0, 0, u0 + m, ground, wall); face(u1 - m, 0, u1, ground, wall); face(u0 + m, 0, u1 - m, 0.55, wall); face(u0 + m, 3.05, u1 - m, ground, wall)
                    opening(u0 + m, 0.55, u1 - m, 3.05, 0.25, 'glass', sill=False, mullions=(1, 0), fr='frame_dark')
                    if awning and not tower and rnd.random() < 0.8:
                        R = Matrix((U, N, Z)).transposed() @ Matrix.Rotation(math.radians(-24), 3, 'X')
                        b.box(P((u0 + u1) / 2, 3.12, -0.55), (bw - 0.5, 1.25, 0.06), awning, R)
                        b.box(P((u0 + u1) / 2, 2.82, -1.08), (bw - 0.5, 0.05, 0.22), 'awning_stripe', Matrix((U, N, Z)).transposed())
        else:
            for i in range(nb):
                u0, u1 = i * bw, (i + 1) * bw
                if (i + si) % 2 == 0 and not tower:
                    a, c = u0 + bw * 0.28, u1 - bw * 0.28
                    face(u0, 0, a, ground, wall); face(c, 0, u1, ground, wall); face(a, 0, c, 1.4, wall); face(a, 2.9, c, ground, wall)
                    opening(a, 1.4, c, 2.9, 0.2, 'glass', mullions=(1, 0))
                else:
                    face(u0, 0, u1, ground, wall)
        # --- upper floors
        for fl in range(floors):
            v0 = ground + fl * storey; v1 = v0 + storey
            if tower:
                face(0, v0, 0.5, v1, wall); face(L - 0.5, v0, L, v1, wall)
                face(0.5, v0, L - 0.5, v0 + 0.85, 'spandrel', 0.06)
                face(0.5, v0 + 0.85, L - 0.5, v1, 'glass', 0.1)
                n = max(2, round((L - 1) / 1.35))
                for i in range(n + 1):
                    x = 0.5 + (L - 1) * i / n
                    b.box(P(x, (v0 + v1) / 2, 0.0), (0.07, 0.16, storey), 'frame_dark', Matrix((U, N, Z)).transposed(), skip='zZ')
                b.box(P(L / 2, v0 + 0.85, 0.02), (L - 1, 0.12, 0.07), 'frame_dark', Matrix((U, N, Z)).transposed())
            elif ribbon:
                s0, s1 = v0 + 0.95, v0 + 0.95 + win_h
                face(0, v0, L, s0, wall); face(0, s1, L, v1, wall); face(0, s0, 0.6, s1, wall); face(L - 0.6, s0, L, s1, wall)
                opening(0.6, s0, L - 0.6, s1, 0.22, 'glass', mullions=(max(2, round(L / 1.5)), 0), fr='frame_dark')
            else:
                s0, s1 = v0 + 0.95, v0 + 0.95 + win_h
                face(0, v0, L, s0, wall); face(0, s1, L, v1, wall)
                for i in range(nb):
                    u0, u1 = i * bw, (i + 1) * bw; a = u0 + bw * (1 - win_w) / 2; c = u1 - bw * (1 - win_w) / 2
                    face(u0, s0, a, s1, wall); face(c, s0, u1, s1, wall)
                    opening(a, s0, c, s1, 0.22, 'glass', mullions=(1, 1))
        # --- parapet (outer face continues the wall), string course and cornice
        face(0, H, L, top, wall)
        R = Matrix((U, N, Z)).transposed()
        if not tower:
            b.box(P(L / 2, ground - 0.12, -0.06), (L + 0.12, 0.12, 0.24), trim, R)
        if cornice:
            b.box(P(L / 2, top - 0.22, -0.16), (L + 0.32, 0.32, 0.44), trim, R)
        b.quad([P(0, H, 0.3), P(0, top, 0.3), P(L, top, 0.3), P(L, H, 0.3)], wall)       # inner parapet face
        b.quad([P(0, top), P(L, top), P(L, top, 0.3), P(0, top, 0.3)], trim)                # cap
        uoff += L
    # --- roof deck and plant
    b.quad([(-W / 2, -D / 2, H), (W / 2, -D / 2, H), (W / 2, D / 2, H), (-W / 2, D / 2, H)], 'roof')
    b.quad([(-W / 2, D / 2, 0), (W / 2, D / 2, 0), (W / 2, -D / 2, 0), (-W / 2, -D / 2, 0)], 'roof')
    b.box((W * 0.22, D * 0.2, H + 1.25), (2.6, 3.0, 2.5), wall)                                # stair bulkhead
    b.box((W * 0.22 - 1.32, D * 0.2, H + 1.05), (0.05, 1.0, 2.0), 'frame_dark')
    for i in range(rnd.randint(2, 4)):
        x = -W * 0.3 + (i % 2) * 2.0; y = -D * 0.28 + (i // 2) * 2.2
        b.box((x, y, H + 0.55), (1.5, 1.1, 0.9), 'metal_painted'); b.cyl((x, y, H + 1.0), 0.36, 0.36, 0.06, 'metal_dark', 14)
        b.box((x, y, H + 0.07), (1.7, 1.3, 0.14), 'frame_dark')
    if rnd.random() < 0.6:
        b.cyl((-W * 0.25, D * 0.28, H + 0.9), 1.1, 1.1, 2.0, 'metal_painted', 16); b.cyl((-W * 0.25, D * 0.28, H + 2.9), 1.15, 0.2, 0.5, 'metal_dark', 16)
        for a in range(4):
            b.box((-W * 0.25 + math.cos(a * 1.57 + 0.78) * 0.8, D * 0.28 + math.sin(a * 1.57 + 0.78) * 0.8, H + 0.45), (0.1, 0.1, 0.9), 'frame_dark')
    return b.finish()


# ------------------------------------------------------------------------------------------ props

def streetlight():
    b = Builder('Prop_Streetlight')
    b.cyl((0, 0, 0), 0.17, 0.13, 0.5, 'metal_dark'); b.cyl((0, 0, 0.5), 0.085, 0.055, 6.3, 'metal_dark')
    b.cyl((0, -1.7, 6.72), 0.04, 0.045, 1.7, 'metal_dark', axis='y', seg=10)                 # arm reaches forward (-Y)
    b.box((0, -1.75, 6.72), (0.3, 0.75, 0.13), 'metal_dark'); b.box((0, -1.78, 6.645), (0.22, 0.55, 0.03), 'lens_warm')
    b.cyl((0, 0, 6.6), 0.07, 0.07, 0.24, 'metal_dark')
    return b.finish(0.012)

def trafficlight():
    b = Builder('Prop_TrafficLight')
    b.cyl((0, 0, 0), 0.13, 0.1, 0.35, 'metal_dark'); b.cyl((0, 0, 0.35), 0.06, 0.055, 3.0, 'metal_dark')
    b.box((0, 0, 3.85), (0.34, 0.3, 1.02), 'plastic_black')
    for i, m in enumerate(['light_red', 'light_amber', 'light_green']):
        z = 4.17 - i * 0.32
        b.cyl((0, -0.19, z), 0.105, 0.105, 0.04, m, axis='y', seg=16)
        b.box((0, -0.25, z + 0.13), (0.26, 0.2, 0.025), 'plastic_black')
    return b.finish(0.012)

def bench():
    b = Builder('Prop_Bench')
    for x in (-0.75, 0.75):
        b.box((x, 0.0, 0.22), (0.07, 0.5, 0.44), 'metal_dark'); b.box((x, 0.22, 0.66), (0.07, 0.07, 0.5), 'metal_dark'); b.box((x, 0.0, 0.03), (0.09, 0.6, 0.06), 'metal_dark')
    for i in range(4): b.box((0, -0.19 + i * 0.125, 0.46), (1.8, 0.105, 0.04), 'bench_wood')
    for i in range(3): b.box((0, 0.26, 0.62 + i * 0.13), (1.8, 0.04, 0.105), 'bench_wood')
    return b.finish(0.008)

def bin_():
    b = Builder('Prop_Bin')
    b.cyl((0, 0, 0), 0.24, 0.29, 0.85, 'metal_green', 16); b.cyl((0, 0, 0.85), 0.31, 0.31, 0.06, 'metal_dark', 16); b.cyl((0, 0, 0.91), 0.2, 0.2, 0.01, 'plastic_black', 16)
    return b.finish(0.008)

def hydrant():
    b = Builder('Prop_Hydrant')
    b.cyl((0, 0, 0), 0.15, 0.15, 0.06, 'paint_red'); b.cyl((0, 0, 0.06), 0.105, 0.1, 0.48, 'paint_red'); b.cyl((0, 0, 0.54), 0.13, 0.13, 0.05, 'paint_red')
    b.cyl((0, 0, 0.59), 0.1, 0.03, 0.12, 'paint_red'); b.cyl((0, 0, 0.71), 0.035, 0.035, 0.05, 'metal_alu', 8)
    b.cyl((-0.17, 0, 0.38), 0.055, 0.055, 0.34, 'paint_red', axis='x', seg=10); b.cyl((0, -0.16, 0.34), 0.07, 0.07, 0.08, 'metal_alu', axis='y', seg=10)
    return b.finish(0.006)

def atm():
    b = Builder('Prop_ATM')
    b.box((0, 0, 0.95), (0.95, 0.72, 1.9), 'metal_dark')
    b.box((0, -0.3, 1.32), (0.8, 0.16, 0.62), 'plastic_black', Matrix.Rotation(math.radians(-12), 3, 'X'))
    b.box((0, -0.39, 1.34), (0.56, 0.02, 0.4), 'screen', Matrix.Rotation(math.radians(-12), 3, 'X'))
    b.box((0, -0.42, 0.93), (0.8, 0.26, 0.06), 'metal_alu', Matrix.Rotation(math.radians(14), 3, 'X'))
    for r in range(4):
        for c in range(3): b.box((-0.1 + c * 0.085, -0.5 + r * 0.055, 0.985 - r * 0.0138), (0.06, 0.04, 0.012), 'plastic_black', Matrix.Rotation(math.radians(14), 3, 'X'))
    b.box((0.26, -0.365, 1.02), (0.2, 0.02, 0.025), 'plastic_black'); b.box((0.26, -0.37, 0.72), (0.34, 0.02, 0.05), 'plastic_black')
    b.box((0, 0, 1.98), (1.03, 0.8, 0.16), 'gold'); b.box((0, -0.37, 0.4), (0.7, 0.02, 0.5), 'metal_painted')
    return b.finish(0.014)

def rig():
    b = Builder('Prop_Rig'); W, D, Hh = 1.36, 0.92, 1.24; t = 0.045
    for x in (-W / 2 + t / 2, W / 2 - t / 2):
        for y in (-D / 2 + t / 2, D / 2 - t / 2): b.box((x, y, Hh / 2), (t, t, Hh), 'metal_alu')
    for z in (0.14, 0.62, Hh - t / 2):
        for y in (-D / 2 + t / 2, D / 2 - t / 2): b.box((0, y, z), (W, t, t), 'metal_alu')
        for x in (-W / 2 + t / 2, W / 2 - t / 2): b.box((x, 0, z), (t, D, t), 'metal_alu')
    b.box((0, 0, 0.17), (W - 0.1, D - 0.1, 0.02), 'metal_dark')                         # lower tray
    b.box((-0.36, 0.1, 0.3), (0.42, 0.5, 0.24), 'plastic_black'); b.cyl((-0.36, -0.16, 0.3), 0.09, 0.09, 0.015, 'metal_dark', axis='y', seg=12)
    b.box((0.26, 0.05, 0.2), (0.62, 0.62, 0.02), 'pcb')
    for i in range(4): b.box((0.1 + i * 0.045, 0.2, 0.25), (0.012, 0.3, 0.08), 'plastic_black')
    b.box((0.4, -0.05, 0.25), (0.18, 0.18, 0.09), 'metal_alu'); b.cyl((0.4, -0.05, 0.3), 0.07, 0.07, 0.02, 'plastic_black', seg=12)
    b.box((0, 0, 0.64), (W - 0.1, D - 0.1, 0.02), 'metal_dark')                         # GPU shelf
    b.box((0, -D / 2 + 0.01, Hh - 0.02), (W - 0.12, 0.025, 0.035), 'led_green')
    for i in range(6): b.cyl((-0.5 + i * 0.2, -0.3, 0.2), 0.012, 0.012, 0.46, 'paint_yellow', seg=6)
    return b.finish(0.006)

def gpu():
    """Graphics card standing on its edge: 0.14 thick (X), 0.72 long (Y), 0.4 tall (Z); fans face +X."""
    b = Builder('Prop_GPU')
    b.box((0, 0, 0.2), (0.1, 0.72, 0.4), 'plastic_black'); b.box((-0.055, 0, 0.2), (0.012, 0.72, 0.4), 'metal_alu')
    for y in (-0.22, 0, 0.22):
        b.cyl((0.05, y, 0.2), 0.1, 0.1, 0.02, 'metal_dark', axis='x', seg=14); b.cyl((0.068, y, 0.2), 0.03, 0.03, 0.012, 'metal_alu', axis='x', seg=10)
    b.box((0.02, 0, 0.405), (0.06, 0.6, 0.012), 'led_rgb'); b.box((0, -0.365, 0.2), (0.12, 0.012, 0.42), 'metal_alu'); b.box((0, 0, -0.008), (0.02, 0.5, 0.03), 'gold')
    return b.finish(0.008)

def turret_base():
    b = Builder('Prop_TurretBase')
    b.cyl((0, 0, 0), 0.46, 0.4, 0.14, 'metal_dark', 16); b.cyl((0, 0, 0.14), 0.2, 0.16, 1.05, 'metal_olive', 14); b.cyl((0, 0, 1.19), 0.26, 0.26, 0.1, 'metal_dark', 16)
    for a in range(3):
        ang = a * 2.094; b.box((math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.05), (0.5, 0.14, 0.1), 'metal_dark', Matrix.Rotation(ang, 3, 'Z'))
    return b.finish(0.012)

def turret_head():
    """Origin at the pivot; barrels point toward -Y (Unity +Z)."""
    b = Builder('Prop_TurretHead')
    b.box((0, 0.05, 0.02), (0.62, 0.8, 0.42), 'metal_olive'); b.box((0, 0.05, 0.25), (0.5, 0.6, 0.06), 'metal_dark')
    for x in (-0.13, 0.13): b.cyl((x, -1.1, 0.0), 0.04, 0.045, 0.75, 'metal_dark', axis='y', seg=10)
    b.box((0, -0.36, 0.14), (0.2, 0.05, 0.1), 'plastic_black'); b.cyl((0, -0.415, 0.14), 0.035, 0.035, 0.03, 'light_red', axis='y', seg=10)
    b.box((0.36, 0.05, 0.0), (0.12, 0.5, 0.3), 'metal_dark'); b.cyl((-0.2, 0.3, 0.28), 0.008, 0.008, 0.45, 'metal_dark', seg=6)
    return b.finish(0.012)


BUILDINGS = [
    dict(name='Bld_1', wall='wall_brick_red', floors=5, seed=1, awning='awning_green'),
    dict(name='Bld_2', wall='wall_plaster_cream', floors=4, seed=2, awning='awning_red', frame='frame_dark'),
    dict(name='Bld_3', wall='wall_brick_brown', floors=6, seed=3, awning='awning_blue', win_w=0.46),
    dict(name='Bld_4', wall='wall_plaster_grey', floors=5, seed=4, awning=None, frame='frame_dark', win_w=0.66, win_h=2.0, cornice=False, trim='wall_plaster_white'),
    dict(name='Bld_5', wall='wall_brick_tan', floors=4, seed=5, awning='awning_red', bay=2.3, win_w=0.5),
    dict(name='Bld_6', wall='wall_plaster_blue', floors=3, seed=6, awning='awning_blue', trim='wall_plaster_white'),
    dict(name='Bld_7', wall='wall_concrete', floors=8, seed=7, awning=None, ribbon=True, frame='frame_dark', cornice=False, trim='wall_concrete', win_h=1.5),
    dict(name='Bld_8', wall='wall_concrete', floors=11, seed=8, awning=None, tower=True, storey=3.5, cornice=False, trim='wall_concrete'),
]
def import_car(path):
    """Quaternius car (CC0): smooth its shading and give it glossy paint and dark glass."""
    name = os.path.splitext(os.path.basename(path))[0]
    bpy.ops.wm.obj_import(filepath=path)
    parts = list(bpy.context.selected_objects); bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.name = name; ob.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)       # bake the importer's axis conversion into the mesh
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in ob.data.polygons: p.use_smooth = True
    ob.data.use_auto_smooth = True; ob.data.auto_smooth_angle = math.radians(32)
    for m in ob.data.materials:
        b = m.node_tree.nodes.get('Principled BSDF')
        if not b: continue
        if 'Windows' in m.name: b.inputs['Base Color'].default_value = (0.09, 0.13, 0.17, 1); b.inputs['Roughness'].default_value = 0.04
        elif 'Black' in m.name or 'Grey' in m.name: b.inputs['Roughness'].default_value = 0.5; b.inputs['Metallic'].default_value = 0.6
        else: b.inputs['Roughness'].default_value = 0.2; b.inputs['Metallic'].default_value = 0.35
        if 'Windows' not in m.name: b.inputs['Base Color'].default_value = (*lin(tuple(b.inputs['Base Color'].default_value)[:3]), 1)
        if 'ights' in m.name and 'Tail' not in m.name: b.inputs['Emission Color'].default_value = b.inputs['Base Color'].default_value; b.inputs['Emission Strength'].default_value = 1.5
    col = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
    for c in list(ob.users_collection): c.objects.unlink(ob)
    col.objects.link(ob)
    return ob

CARS = sorted(p for p in (os.path.join(argv[2], f) for f in os.listdir(argv[2])) if os.path.basename(p).startswith('Car_') and p.endswith('.obj')) if len(argv) > 2 else []
objs = [import_car(p) for p in CARS] + [building(**b) for b in BUILDINGS] + [streetlight(), trafficlight(), bench(), bin_(), hydrant(), atm(), rig(), gpu(), turret_base(), turret_head()]

meta = {}
for ob in objs:
    me = ob.data; me.calc_loop_triangles()
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    # Unity local = (-x, z, -y)
    meta[ob.name] = {'min': [-max(xs), min(zs), -max(ys)], 'max': [-min(xs), max(zs), -min(ys)], 'tris': len(me.loop_triangles)}
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, ob.name + '.fbx'), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, mesh_smooth_type='FACE',
                             use_mesh_modifiers=True, add_leaf_bones=False, path_mode='STRIP', bake_anim=False)
    print('ASSET', ob.name, meta[ob.name]['tris'], 'tris', os.path.getsize(os.path.join(OUT, ob.name + '.fbx')) // 1024, 'K')
json.dump(meta, open(os.path.join(OUT, 'meta.json'), 'w'))
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(os.path.join(OUT, 'assets.blend')))
