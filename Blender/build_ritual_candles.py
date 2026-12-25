"""Velas do ritual em alta definição (2026-12-24): cera modelada como volume (corpo + escorridos + poça grossa), fundida, alisada e só então malha.
Uso: blender -b --factory-startup -P build_ritual_candles.py -- <pasta de saída> [previa.png]
UV: v = 0 na borda perto da chama → 1 no chão (o brilho por dentro sai daí, RitualWax.shader). RitualCandles.txt guarda a ponta de cada pavio."""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector, noise
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; PREV = A[1] if len(A) > 1 else None; bpy.ops.wm.read_factory_settings(use_empty=True); col = bpy.context.scene.collection
def mat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)
def fbm(p, s=1, o=4): return sum(noise.noise(Vector(p) * s * 2 ** k) * .5 ** k for k in range(o))
def link(n, bm): me = bpy.data.meshes.new(n); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(n, me); col.objects.link(o); return o
TPL = {}; BALLS = []
def tpl(seg):   # esfera pronta por resolução: milhares de gotas sem passar pelo bmesh
    if seg not in TPL: b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=seg, v_segments=seg // 2 + 2, radius=1); bmesh.ops.triangulate(b, faces=b.faces); b.verts.index_update(); TPL[seg] = (np.array([v.co for v in b.verts]), np.array([[v.index for v in f.verts] for f in b.faces])); b.free()
    return TPL[seg]
def ball(bm, c, r, sz=(1, 1, 1), seg=14): v, f = tpl(seg); BALLS.append((v * r * np.array(sz) + np.array(c), f))
def candle(name, stems, puddle, tris):
    bm = bmesh.new(); wick = []; meta = []; rg0 = np.random.default_rng(stems[0][4] * 7 + 1)
    for (x, y, h, r, sd, lean) in stems:
        rg = np.random.default_rng(sd); tilt = rg.random() * 6.283; la = rg.random() * 6.283; notch = [(rg.random() * 6.283, .42 + .3 * rg.random(), .05 + .08 * rg.random()) for _ in range(2)]; dep = min(.015, h * .26); axis = lambda z: (x + lean * (z / h) ** 2 * math.cos(la) * h, y + lean * (z / h) ** 2 * math.sin(la) * h)
        def rim(a): return h * (1 + .035 * math.cos(a - tilt)) - sum(dp * min(h, .12) * math.exp(-((math.remainder(a - na, 6.2832)) / w) ** 2) for na, w, dp in notch) + .0016 * fbm((math.cos(a) * 1.4, math.sin(a) * 1.4, sd), 1.2, 2)
        def rad(a, z): k = z / h; return r * (.94 + .16 * max(0, 1 - z / .05) ** 2 + .055 * fbm((math.cos(a) * 1.1, math.sin(a) * 1.1, z * 11 + sd), 1.3, 3) + .05 * max(0, k - .82) / .18)
        N, J = 84, 60; g = []
        for j in range(J + 1):   # por fora, do chão à borda
            row = []
            for i in range(N): a = i / N * 6.2832; z = rim(a) * j / J; q = rad(a, z); cx, cy = axis(z); row.append(bm.verts.new((cx + q * math.cos(a), cy + q * math.sin(a), z - .004 * (j == 0))))
            g.append(row)
        for k, (f, dz) in enumerate(((.965, .0022), (.90, .0026), (.82, .0008), (.76, -.005), (.68, None), (.45, None), (.15, None))):   # a borda rola para dentro; embaixo, a cera líquida
            row = []
            for i in range(N): a = i / N * 6.2832; zr = rim(a); q = rad(a, zr) * f; z = zr + dz if dz is not None else h - dep; z = max(z, h - dep); cx, cy = axis(h); row.append(bm.verts.new((cx + q * math.cos(a), cy + q * math.sin(a), z)))
            g.append(row)
        for a_, b_ in zip(g, g[1:]): [bm.faces.new((a_[i], a_[(i + 1) % N], b_[(i + 1) % N], b_[i])) for i in range(N)]
        bm.faces.new(g[0][::-1]); bm.faces.new(g[-1])
        n = int(7 + r * 160)   # escorridos: nascem na borda, preferem as falhas, engrossam na ponta; alguns chegam ao chão e empilham
        for m in range(n):
            na = notch[m % 2][0] + rg.normal(0, .5) if m < n * .6 else rg.random() * 6.283; ln = rg.uniform(.25, 1.0) if m % 3 else 1.08; w = rg.uniform(.0030, .0056) * (1.25 if m % 3 == 0 else 1); z = rim(na) - .004; a = na; end = max(0.0, rim(na) - ln * h); i = 0
            while z > end:
                q = rad(a, max(z, 0)); cx, cy = axis(max(z, 0)); t = 1 - (z - end) / max(1e-4, rim(na) - end); wr = w * (.62 + .25 * noise.noise(Vector((z * 60, m, sd))) + .55 * math.exp(-((t - .97) / .05) ** 2)); ball(bm, (cx + (q + wr * .42) * math.cos(a), cy + (q + wr * .42) * math.sin(a), z), wr, (1, 1, 1.5), 8); z -= wr * .85; a += rg.normal(0, .012); i += 1
            if end <= 0: 
                for _ in range(3): b = rg.uniform(.004, .009); d = r * 1.05 + rg.uniform(0, .016); ball(bm, (x + d * math.cos(a + rg.normal(0, .15)), y + d * math.sin(a + rg.normal(0, .15)), b * .25), b, (1.5, 1.5, .75), 10)
        for m in range(14): a = rg.random() * 6.283; b = rg.uniform(.005, .011); ball(bm, (x + r * 1.02 * math.cos(a), y + r * 1.02 * math.sin(a), b * .3), b, (1.3, 1.3, .9), 10)
        lx, ly = axis(h); base = h - dep; wick.append((lx + .0035 * math.cos(la), ly + .0035 * math.sin(la), base + .019)); meta.append((x, y, h, r, lean, la, base, sd))
    px, py, pr, sd = puddle; rg = np.random.default_rng(sd + 5)   # a poça: camadas grossas de borda redonda, com línguas
    for m in range(30): a = rg.random() * 6.283; d = pr * rg.uniform(.1, .72); b = pr * rg.uniform(.20, .42); ball(bm, (px + d * math.cos(a), py + d * math.sin(a), .0005), b, (1, 1, rg.uniform(.0045, .0075) / b), 26)
    for m in range(7):
        a = rg.random() * 6.283; d = pr * .6; w = rg.uniform(.008, .014); L = pr * rg.uniform(.85, 1.35)
        while d < L: ball(bm, (px + d * math.cos(a), py + d * math.sin(a), .0004), w * (1 + .5 * (d > L - w)), (1, 1, .0042 / w), 16); d += w * .5; a += rg.normal(0, .05)
    for m in range(9): a = rg.random() * 6.283; d = pr * rg.uniform(1.15, 2.1); b = rg.uniform(.002, .006); ball(bm, (px + d * math.cos(a), py + d * math.sin(a), 0), b, (1, 1, .42), 12)
    o = link(name, bm); V = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', V); vs = [V.reshape(-1, 3)]; fs = [list(p.vertices) for p in o.data.polygons]; at = len(vs[0])
    for v, f in BALLS: vs.append(v); fs += (f + at).tolist(); at += len(v)
    BALLS.clear(); me = bpy.data.meshes.new(name); me.from_pydata(np.concatenate(vs).tolist(), [], fs); o.data = me; bpy.context.view_layer.objects.active = o; o.select_set(True); m = o.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .00115; bpy.ops.object.modifier_apply(modifier='r'); m = o.modifiers.new('s', 'SMOOTH'); m.factor = .5; m.iterations = 7; bpy.ops.object.modifier_apply(modifier='s'); n0 = len(o.data.polygons) * 2; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tris / n0); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); o.select_set(False)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < .0004 for v in f.verts) and f.normal.z < -.5], context='FACES'); uv = bm.loops.layers.uv.new('UVMap')
    for v in bm.verts: v.co.z = max(v.co.z, 0)
    def depth(p):
        b = 1e9; o_ = 1
        for (x, y, h, r, lean, la, base, sd) in meta:
            k = min(1, max(0, p.z / h)) ** 2 * lean * h; d = math.hypot(p.x - x - k * math.cos(la), p.y - y - k * math.sin(la)) / r
            if d < b: b = d; o_ = min(1, .03 + max(0, h - p.z) / .30) if d < 1.9 else .92
        return min(1, max(o_, .80) if p.z < .012 else o_)
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: c = l.vert.co; l[uv].uv = (c.x * 4 + c.y * 4, depth(c))
    for (x, y, h, r, lean, la, base, sd), tip in zip(meta, wick):   # pavio carbonizado, curvo
        lx, ly = tip[0] - .0035 * math.cos(la), tip[1] - .0035 * math.sin(la); P = [Vector((lx, ly, base - .003)), Vector((lx, ly, base + .006)), Vector((lx + .001 * math.cos(la), ly + .001 * math.sin(la), base + .013)), Vector(tip), Vector((tip[0] + .0016 * math.cos(la), tip[1] + .0016 * math.sin(la), tip[2] + .0012))]; rr = []
        for k, p in enumerate(P): q = (.0011, .0012, .0013, .0015, .0007)[k]; rr.append([bm.verts.new((p.x + q * math.cos(i * .785), p.y + q * math.sin(i * .785), p.z)) for i in range(8)])
        for a_, b_ in zip(rr, rr[1:]):
            for i in range(8): f = bm.faces.new((a_[i], a_[(i + 1) % 8], b_[(i + 1) % 8], b_[i])); f.material_index = 1; f.smooth = True; [setattr(l[uv], 'uv', (0, 0)) for l in f.loops]
        f = bm.faces.new(rr[-1]); f.material_index = 1
    bm.normal_update(); bm.to_mesh(o.data); bm.free(); o.data.materials.clear(); [o.data.materials.append(mat(n)) for n in ('CandleWax', 'CandleWick')]; print(name, 'tri', sum(len(p.vertices) - 2 for p in o.data.polygons), 'de', n0, [round(c, 3) for c in o.dimensions]); return o, wick
cs = [candle('Candle_A', [(0, 0, .205, .031, 3, .03)], (0, 0, .085, 3), 11000), candle('Candle_B', [(0, 0, .118, .036, 8, .02)], (.01, 0, .10, 8), 10000), candle('Candle_C', [(0, 0, .052, .038, 21, 0)], (0, .01, .12, 21), 9000), candle('Candle_D', [(-.045, .01, .165, .027, 31, .05), (.038, .035, .095, .031, 32, .02), (.022, -.052, .240, .025, 33, .04)], (0, 0, .15, 31), 24000), candle('Candle_E', [(0, 0, .275, .024, 41, .07)], (.01, .01, .08, 41), 11000)]
bpy.ops.object.select_all(action='DESELECT'); [c[0].select_set(True) for c in cs]; bpy.context.view_layer.objects.active = cs[0][0]; bpy.ops.export_scene.fbx(filepath=f'{OUT}/RitualCandles.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True); open(f'{OUT}/RitualCandles.txt', 'w').write('\n'.join(c[0].name + ' ' + ' '.join('%.4f,%.4f,%.4f' % (-w[0], w[2], -w[1]) for w in c[1]) for c in cs))
if PREV:
    sc = bpy.context.scene; m = mat('CandleWax'); m.use_nodes = True; p = [n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]; p.inputs['Base Color'].default_value = (.62, .54, .40, 1); p.inputs['Roughness'].default_value = .35; m = mat('CandleWick'); m.use_nodes = True; [n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0].inputs['Base Color'].default_value = (.01, .01, .01, 1)
    for i, (o, _) in enumerate(cs): o.location = ((i - 2) * .27, 0, 0)
    me = bpy.data.meshes.new('f'); me.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); col.objects.link(bpy.data.objects.new('f', me)); me.materials.append(mat('floor')); mat('floor').use_nodes = True; [n for n in mat('floor').node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0].inputs['Base Color'].default_value = (.06, .055, .05, 1)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); col.objects.link(cam); sc.camera = cam; cam.data.lens = 60; cam.location = (0, -2.0, .85); cam.rotation_euler = (math.radians(69), 0, 0)
    for loc, e, c, s in (((-1.4, -1.2, 1.4), 22, (.75, .87, 1), .5), ((1.3, .8, .9), 22, (1, .7, .42), .3)): l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA')); l.data.energy = e; l.data.size = s; l.data.color = c; l.location = loc; col.objects.link(l); l.rotation_euler = (Vector((0, 0, .08)) - l.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1700, 700; sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print("PRONTO")
