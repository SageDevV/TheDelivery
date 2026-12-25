"""Concreto da sala do ritual e do desabamento em alta definição (2026-12-24): colunas com quina quebrada e ferro à mostra, lajes, blocos, cacos, o rombo.
Uso: blender -b --factory-startup -P build_ritual_stone.py -- <pasta de saída> [previa.png]
Material RitualStone.shader: UV em METROS (projeção pela face) e cor do vértice R = quebrado (mostra a brita), G = pó, B = água, A = oclusão."""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector, noise
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; PREV = A[1] if len(A) > 1 else None; R = np.random.default_rng(12); bpy.ops.wm.read_factory_settings(use_empty=True); col = bpy.context.scene.collection; T = np.random.default_rng(5).random((64, 64, 64)).astype(np.float32)
def mat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)
def vn(p):   # ruído de valor 3D vetorizado
    i = np.floor(p).astype(int); f = p - i; f = f * f * (3 - 2 * f); g = lambda a, b, c: T[(i[:, 0] + a) % 64, (i[:, 1] + b) % 64, (i[:, 2] + c) % 64]; x, y, z = f.T
    return ((g(0, 0, 0) * (1 - x) + g(1, 0, 0) * x) * (1 - y) + (g(0, 1, 0) * (1 - x) + g(1, 1, 0) * x) * y) * (1 - z) + ((g(0, 0, 1) * (1 - x) + g(1, 0, 1) * x) * (1 - y) + (g(0, 1, 1) * (1 - x) + g(1, 1, 1) * x) * y) * z
def fb(p, o=4): return sum((vn(p * 2.03 ** k + 17.3 * k) - .5) * .5 ** k for k in range(o))
def ridge(p, o=3): return sum((1 - np.abs(vn(p * 2.1 ** k + 9.1 * k) * 2 - 1) - .5) * .5 ** k for k in range(o))
def pebble(p):   # brita: distância ao grão mais próximo → calombos redondos
    i = np.floor(p).astype(int); best = np.full(len(p), 9., np.float32)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1): q = i + (a, b, c); h = np.stack([T[q[:, 0] % 64, q[:, 1] % 64, (q[:, 2] + k * 21) % 64] for k in range(3)], 1); best = np.minimum(best, np.linalg.norm(q + h - p, axis=1))
    return np.clip(1 - best / .62, 0, 1) ** .6
def finish(name, me, mats, vc, extra=None):
    """UV métrica por face dominante, cor do vértice, normais. extra = função(bm, uv, cor) para o vergalhão."""
    bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.new('UVMap'); cl = bm.loops.layers.float_color.new('Col'); bm.normal_update()
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i])); f.smooth = True
        for l in f.loops: c = l.vert.co; l[uv].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[ax]; l[cl] = vc[l.vert.index]
    if extra: extra(bm, uv, cl)
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); col.objects.link(o); [me.materials.append(mat(m)) for m in mats]; return o
def bar(bm, uv, cl, pts, r=.0065, seg=10, step=.009):   # vergalhão nervurado
    P = [Vector(p) for p in pts]; Q = [];   # reamostra para as nervuras
    for a, b in zip(P, P[1:]): n = max(1, int((b - a).length / step)); Q += [a.lerp(b, k / n) for k in range(n)]
    Q.append(P[-1]); rr = []
    for k, p in enumerate(Q):
        d = (Q[min(k + 1, len(Q) - 1)] - Q[max(k - 1, 0)]).normalized(); s = d.orthogonal().normalized() if k == 0 else (s - d * s.dot(d)).normalized(); t = s.cross(d); e = r * (1.10 if k % 2 else .96); rr.append([bm.verts.new(p + (s * math.cos(q / seg * 6.2832) + t * math.sin(q / seg * 6.2832)) * (e if q % (seg // 2) else r * 1.13)) for q in range(seg)])
    for k in range(len(rr) - 1):
        for q in range(seg):
            f = bm.faces.new((rr[k][q], rr[k][(q + 1) % seg], rr[k + 1][(q + 1) % seg], rr[k + 1][q])); f.material_index = 2; f.smooth = True
            for l, (a, b) in zip(f.loops, ((q, k), (q + 1, k), (q + 1, k + 1), (q, k + 1))): l[uv].uv = (a / seg * .08, b * .006); l[cl] = (0, 0, 0, 1)
    for ring, rev in ((rr[0], True), (rr[-1], False)): f = bm.faces.new(ring[::-1] if rev else ring); f.material_index = 2; [l.__setitem__(cl, (0, 0, 0, 1)) for l in f.loops]
def remesh(o, vox, tris, disp):
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True); m = o.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = vox; bpy.ops.object.modifier_apply(modifier='r'); me = o.data; n = len(me.vertices); co = np.empty(n * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); nn = np.empty(n * 3, np.float32); me.vertices.foreach_get('normal', nn); co, _ = disp(co, nn.reshape(-1, 3)); me.vertices.foreach_set('co', co.ravel()); me.update(); k = len(me.polygons) * 2; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tris / k); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); me = o.data; n = len(me.vertices); co = np.empty(n * 3, np.float32); me.vertices.foreach_get('co', co); return co.reshape(-1, 3)

# ---------------------------------------------------------------- escombro: corte por planos tortos, volume, fratura com brita à mostra
def rubble(name, size, sd, cuts, bars, flat, tris):
    rg = np.random.default_rng(sd); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=size, verts=bm.verts); planes = []
    for _ in range(cuts):
        a = rg.random() * 6.283; n = Vector((math.cos(a), math.sin(a), rg.normal(0, .22 if flat else .9))).normalized(); d = abs(n.x) * size[0] * .5 + abs(n.y) * size[1] * .5 + abs(n.z) * size[2] * .5; c = d * (.42 + .34 * rg.random()); g = bm.verts[:] + bm.edges[:] + bm.faces[:]; r = bmesh.ops.bisect_plane(bm, geom=g, plane_co=n * c, plane_no=n, clear_outer=True); ed = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        if ed: bmesh.ops.contextual_create(bm, geom=ed)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); col.objects.link(o); L = max(size); hz = size[2] / 2; small = L < .25; k = 1 if L > .6 else .75 if not small else .42
    def broken(co, nn): return np.ones(len(co), np.float32) if not flat else np.clip((np.abs(nn[:, 2]) < .80).astype(np.float32) + np.clip((fb(co * 5 + sd) - .12) * 9, 0, 1) * (co[:, 2] < 0), 0, 1)
    def disp(co, nn):
        b = broken(co, nn); big = fb(co * (2.2 / L) + sd, 3) * L * .085 + ridge(co * (5.5 / L) + sd * 3, 3) * L * .030; grit = (pebble(co * 42 + sd) * .0075 + pebble(co * 95 + sd) * .0030 + fb(co * 150, 2) * .0022) * k; face = fb(co * 9 + sd, 4) * .0030 + fb(co * 60, 2) * .0006; return co + nn * (b * (big + grit) + (1 - b) * face)[:, None], b
    co = remesh(o, L / 170 if L > .5 else L / 110 if not small else L / 60, tris, disp); me = o.data; nn = np.empty(len(co) * 3, np.float32); me.vertices.foreach_get('normal', nn); nn = nn.reshape(-1, 3); b = broken(co, nn); cav = np.clip(.62 + pebble(co * 42 + sd) * .55, 0, 1) * b + (1 - b); vc = np.stack([.08 + .92 * b, .22 + .5 * np.clip(nn[:, 2], 0, 1) + .25 * (vn(co * 13) - .3), np.zeros(len(co)), np.clip(cav, .4, 1)], 1); vc = np.clip(vc, 0, 1)
    def extra(bm, uv, cl):
        if flat:
            for f in bm.faces: f.material_index = 0 if f.normal.z < -.86 else 1
        else:
            for f in bm.faces: f.material_index = 1
        for i in range(bars):
            y = (i + .5) / bars * size[1] * .7 - size[1] * .35; pts = [Vector((size[0] * .24, y, 0))]; dr = Vector((1, rg.normal(0, .1), rg.normal(-.1, .1)))
            for _ in range(10): dr = (dr + Vector((0, rg.normal(0, .15), rg.normal(-.09, .15)))).normalized(); pts.append(pts[-1] + dr * L * (.045 + .02 * rg.random()))
            bar(bm, uv, cl, pts)
    bpy.data.objects.remove(o); o = finish(name, me, ['RubbleFace', 'RubbleCore', 'Rebar'], vc, extra); return o
rb = [rubble('Slab_A', (1.25, .95, .17), 1, 5, 4, True, 15000), rubble('Slab_B', (.95, 1.10, .17), 2, 6, 3, True, 14000), rubble('Slab_C', (1.45, .60, .17), 3, 5, 2, True, 14000), rubble('Slab_D', (.70, .62, .16), 4, 6, 2, True, 11000), rubble('Slab_E', (.85, .50, .15), 5, 5, 0, True, 11000), rubble('Block_A', (.42, .34, .30), 11, 7, 0, False, 6500), rubble('Block_B', (.30, .26, .24), 12, 7, 0, False, 5500), rubble('Block_C', (.36, .22, .20), 13, 6, 0, False, 5500), rubble('Chip_A', (.16, .12, .09), 21, 6, 0, False, 1300), rubble('Chip_B', (.11, .10, .08), 22, 6, 0, False, 1000), rubble('Chip_C', (.19, .08, .06), 23, 5, 0, False, 1200)]

# ---------------------------------------------------------------- o rombo do teto (anel de laje partida) e a máscara que abre o forro
N = 420; ang = np.arange(N) / N * 2 * math.pi; q3 = lambda k, s: np.stack([np.cos(ang) * k, np.sin(ang) * k, np.full(N, s)], 1).astype(np.float32); rad0 = 1 + .42 * fb(q3(1.3, 5.25), 2) + .24 * fb(q3(6, 5.25), 3) + .07 * fb(q3(24, 3.3), 3); prof = [(1.06, 0), (1.025, -.006), (1.0, -.012), (.985, -.030), (.972, -.016), (.955, .010), (.945, .035), (.925, .062), (.920, .090), (.905, .118), (.90, .145), (.885, .165), (.86, .175)]; vs = []; vc = []
for j, (k, z) in enumerate(prof): br = 0 if j < 3 else 1; w = 0 if j == 0 else 1; rj = rad0 * k + w * br * (.050 * fb(q3(9, z * 14), 3) + .020 * (pebble(q3(34, z * 30)) - .3)); zz = z + w * (.016 * fb(q3(11, z * 9 + 40), 3)); vs += [(1.45 * r * math.cos(a), 1.05 * r * math.sin(a), h) for r, a, h in zip(rj, ang, zz)]; vc += [(br, .3, 0, 1 if j < 6 else .7)] * N
fs = [(j * N + i, (j + 1) * N + i, (j + 1) * N + (i + 1) % N, j * N + (i + 1) % N) for j in range(len(prof) - 1) for i in range(N)]; me = bpy.data.meshes.new('Hole'); me.from_pydata([tuple(map(float, v)) for v in vs], [], fs); me.update()
def hole(bm, uv, cl):
    bm.verts.ensure_lookup_table(); [setattr(f, 'material_index', 1) for f in bm.faces]; f = bm.faces.new([bm.verts[(len(prof) - 1) * N + i] for i in range(N)][::-1]); f.material_index = 3; [l.__setitem__(cl, (0, 0, 0, 1)) for l in f.loops]
    for i in range(9):
        a = R.random() * 6.283; r = float(rad0[int(a / 6.2832 * N) % N]); p = Vector((1.35 * r * .95 * math.cos(a), .98 * r * .95 * math.sin(a), .05)); d = Vector((-math.cos(a), -math.sin(a), -.15)); pts = [p]
        for _ in range(8): d = (d + Vector((R.normal(0, .12), R.normal(0, .12), -.26))).normalized(); pts.append(pts[-1] + d * (.05 + .05 * R.random()))
        bar(bm, uv, cl, pts)
rb.append(finish('Hole', me, ['RubbleFace', 'RubbleCore', 'Rebar', 'HoleDark'], vc, hole))
bm = bmesh.new(); ring = [bm.verts.new((1.45 * .985 * float(r) * math.cos(a), 1.05 * .985 * float(r) * math.sin(a), -.014)) for r, a in zip(rad0, ang)]; ce = bm.verts.new((0, 0, -.014)); [bm.faces.new((ce, ring[(i + 1) % N], ring[i])) for i in range(N)]; me = bpy.data.meshes.new('HoleMask'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('HoleMask', me); col.objects.link(o); me.materials.append(mat('HoleMask')); rb.append(o)

# ---------------------------------------------------------------- colunas: .70 x .70 x 8.60, quinas comidas, dois trechos sem cobrimento com o ferro à mostra
def column(name, sd, spalls):
    rg = np.random.default_rng(sd); W, H, NS, NZ = .35, 8.6, 44, 560; f = np.concatenate([np.linspace(-1, 1, NS, endpoint=False)]); side = np.sign(f) * (1 - (1 - np.abs(f)) ** 1.25)   # mais malha perto das quinas
    per = [(W, s * W) for s in side] + [(-s * W, W) for s in side] + [(-W, -s * W) for s in side] + [(s * W, -W) for s in side]; per = np.array(per, np.float32); nr = np.zeros_like(per); n4 = len(per); nr[:NS] = (1, 0); nr[NS:2 * NS] = (0, 1); nr[2 * NS:3 * NS] = (-1, 0); nr[3 * NS:] = (0, -1); zs = np.linspace(0, H, NZ + 1, dtype=np.float32)
    P = np.concatenate([np.tile(per, (NZ + 1, 1)), np.repeat(zs, n4)[:, None]], 1); M = np.concatenate([np.tile(nr, (NZ + 1, 1)), np.zeros((n4 * (NZ + 1), 1), np.float32)], 1); e = np.minimum(W - np.abs(P[:, 0]), 9) + np.minimum(W - np.abs(P[:, 1]), 9)   # distância à quina
    inw = -np.stack([np.sign(P[:, 0]) * (W - np.abs(P[:, 0]) < .06), np.sign(P[:, 1]) * (W - np.abs(P[:, 1]) < .06), np.zeros(len(P))], 1); inw /= np.linalg.norm(inw, axis=1, keepdims=True) + 1e-6
    cham = np.clip(1 - e / .016, 0, 1) * .0065; bite = np.clip((fb(P * 2.1 + sd, 4) + .02) * 3.2, 0, 1) * np.clip(1 - e / .095, 0, 1); bite = np.clip(bite - .10, 0, 1) * .085; sp = np.zeros(len(P), np.float32)
    for (fa, u0, z0, ru, rz) in spalls:   # fa = face, u0 = ao longo dela
        q = P[:, 1] if fa in (0, 2) else P[:, 0]; on = (M @ np.array(((1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0))[fa])) > .5; d = np.hypot((q - u0) / ru, (P[:, 2] - z0) / rz) + fb(P * 5 + sd * 2, 4) * .75; sp = np.maximum(sp, np.clip((1 - d) * 5, 0, 1) * on)
    br = np.clip(np.maximum(bite / .018, sp), 0, 1); rough = (pebble(P * 42 + sd) * .0095 + pebble(P * 100) * .0035 + fb(P * 26, 3) * .012) * br; plane = fb(P * np.array((3, 3, 22), np.float32) + sd, 3) * .0022 + fb(P * 1.1 + sd, 2) * .006
    P2 = P + inw * (cham + bite)[:, None] - M * (sp * .040 - rough - plane * (1 - br))[:, None]; gap = np.clip(1 - P[:, 2] / .35, 0, 1); vc = np.stack([.06 + .94 * br, np.clip(.10 + .55 * gap + .30 * (vn(P * 2.3) - .35), 0, 1), np.clip((fb(P * np.array((2.2, 2.2, .35), np.float32) + 9, 3)) * 1.5, 0, .55), np.clip(1 - .55 * gap ** 2, .35, 1) * np.clip(.6 + pebble(P * 42 + sd) * .5 + (1 - br), 0, 1)], 1)
    fs = [(j * n4 + i, j * n4 + (i + 1) % n4, (j + 1) * n4 + (i + 1) % n4, (j + 1) * n4 + i) for j in range(NZ) for i in range(n4)]; me = bpy.data.meshes.new(name); me.from_pydata(P2.tolist(), [], fs); at = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT'); at.data.foreach_set('color', vc.astype(np.float32).ravel()); me.update(); o = bpy.data.objects.new(name, me); col.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = 30000 / (len(me.polygons) * 2); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); me = o.data; n = len(me.vertices); c = np.empty(n * 4, np.float32); me.color_attributes['Col'].data.foreach_get('color', c); c = c.reshape(-1, 4); me.color_attributes.remove(me.color_attributes['Col'])
    def extra(bm, uv, cl):
        [setattr(f, 'material_index', 0) for f in bm.faces]
        for (fa, u0, z0, ru, rz) in spalls:
            pt = lambda u, z, dep: ((W - dep, u, z), (u, W - dep, z), (-W + dep, u, z), (u, -W + dep, z))[fa]
            for u in np.arange(-.27, .28, .135):
                if abs(u - u0) < ru * 1.2: bar(bm, uv, cl, [pt(u + .004 * math.sin(z * 9 + u * 40), z, .031 + .003 * math.sin(z * 7 + u * 9)) for z in np.arange(z0 - rz * 1.3, z0 + rz * 1.3, .05)], .008, 8, .016)
            for z in np.arange(z0 - rz * 1.1, z0 + rz * 1.1, .17): bar(bm, uv, cl, [pt(u, z + .006 * math.sin(u * 20), .022) for u in np.arange(max(-.31, u0 - ru * 1.4), min(.31, u0 + ru * 1.4), .04)], .0042, 6, .03)
    bpy.data.objects.remove(o); return finish(name, me, ['RubbleFace', 'RubbleCore', 'Rebar'], c, extra)
cl_ = [column('Column_A', 31, [(0, .10, 1.55, .20, .46), (3, -.12, 4.3, .24, .7)]), column('Column_B', 47, [(1, -.08, 2.35, .22, .62), (2, .12, .85, .17, .34)])]
def export(objs, name):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]; bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True, colors_type='LINEAR'); print(name, {o.name: (sum(len(p.vertices) - 2 for p in o.data.polygons), [round(x, 2) for x in o.dimensions]) for o in objs})
export(rb, 'RitualRubble'); export(cl_, 'RitualColumns')
if PREV:
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.show_cavity = True; sc.display.shading.cavity_type = 'BOTH'; sc.display.shading.color_type = 'VERTEX'; sc.render.resolution_x, sc.render.resolution_y = 1900, 1000
    pos = [(-2.6, 0, 1.0), (-1.2, 0, 1.0), (.3, 0, 1.0), (1.5, 0, 1.0), (2.6, 0, 1.0), (-2.7, 0, .15), (-2.1, 0, .15), (-1.6, 0, .15), (-1.25, 0, .15), (-1, 0, .15), (-.75, 0, .15), (1.4, 0, -.1)]
    for o, p in zip(rb, pos): o.location = p; o.rotation_euler = (1.0, .2, .3) if o.name != 'Hole' else (-1.25, 0, 0)
    rb[-1].hide_render = True; cl_[0].location = (3.9, 0, -1.2); cl_[0].rotation_euler = (0, 0, -.9); cl_[1].location = (4.9, 0, -1.6); cl_[1].rotation_euler = (0, 0, -2.4)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); col.objects.link(cam); sc.camera = cam; cam.location = (1.0, -7.6, .75); cam.rotation_euler = (math.radians(89), 0, 0); cam.data.lens = 40; sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print('PRONTO')
