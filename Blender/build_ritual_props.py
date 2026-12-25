"""Sala do ritual e desabamento: velas derretidas, escombro de laje com vergalhão, o rombo do teto e a versão leve das TVs (para as pilhas).
Uso: blender -b --factory-startup -P build_ritual_props.py -- <WakeTvs.fbx> <pasta de saída> [prévia.png]"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix, noise
A = sys.argv[sys.argv.index('--') + 1:]; TV, OUT = A[:2]; PREV = A[2] if len(A) > 2 else None; R = np.random.default_rng(12); bpy.ops.wm.read_factory_settings(use_empty=True); col = bpy.context.scene.collection
def mat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)
def obj(n, bm, mats, smooth=True):
    me = bpy.data.meshes.new(n); bm.normal_update(); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(n, me); col.objects.link(o)
    for m in mats: me.materials.append(mat(m))
    for p in me.polygons: p.use_smooth = smooth
    return o
def fbm(p, s=1, o=4): return sum(noise.noise(Vector(p) * s * 2 ** k) * .5 ** k for k in range(o))
def export(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True); print(name, {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs})

# ---------------------------------------------------------------- velas: v = 0 no topo (perto da chama) e 1 no chão → brilho e fuligem saem da textura
def candle(name, stems, puddle):
    bm = bmesh.new(); uv = bm.loops.layers.uv.new('UVMap'); wick = []
    def surf(f, nu, nv, vv, mi=0):   # f(u, v) → ponto; u fecha
        g = [[bm.verts.new(f(i / nu, j / nv)) for i in range(nu)] for j in range(nv + 1)]
        for j in range(nv):
            for i in range(nu):
                fc = bm.faces.new((g[j][i], g[j][(i + 1) % nu], g[j + 1][(i + 1) % nu], g[j + 1][i])); fc.material_index = mi
                for l, (a, b) in zip(fc.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))): l[uv].uv = (a / nu * 2, vv(b / nv))
        return g
    for (x, y, h, r, sd, lean) in stems:
        rg = np.random.default_rng(sd); drips = [(rg.random() * 6.283, .10 + .16 * rg.random(), .25 + .75 * rg.random(), .5 + .7 * rg.random()) for _ in range(9)]; tilt = rg.random() * 6.283; la = rg.random() * 6.283
        def side(u, v, x=x, y=y, h=h, r=r, sd=sd, lean=lean, drips=drips, tilt=tilt, la=la):
            a = u * 6.2832; rim = h * (1 + .05 * math.cos(a - tilt) + .03 * fbm((math.cos(a) * 1.5, math.sin(a) * 1.5, sd), 1.2, 2)); z = rim * (1 - v); q = r * (.93 + .10 * v * v + .030 * fbm((math.cos(a), math.sin(a), z * 18 + sd), 1.6))
            for (da, w, ln, k) in drips:   # escorridos com gota na ponta
                d = abs((a - da + math.pi) % 6.2832 - math.pi) / w
                if d < 1.6: e = math.exp(-d * d * 2.2); t = v / ln; q += r * .20 * k * e * (max(0, 1 - t ** 6) if t < 1 else 0) * (.65 + .55 * math.exp(-((t - .93) / .09) ** 2))
            if v > .93: q += r * .5 * ((v - .93) / .07) ** 2
            s = z / h; return (x + q * math.cos(a) + lean * s * s * math.cos(la) * h, y + q * math.sin(a) + lean * s * s * math.sin(la) * h, z)
        g = surf(side, 40, 30, lambda b, h=h: min(1, .04 + b * h / .30))
        lx, ly = x + lean * math.cos(la) * h, y + lean * math.sin(la) * h; dep = min(.022, h * .3)
        def cup(u, v): p = side(u, 0); k = 1 - v; return (lx + (p[0] - lx) * (k * .90 + .10 * (1 if v == 0 else 0)), ly + (p[1] - ly) * (k * .90 + .10 * (1 if v == 0 else 0)), p[2] * (1 - v) + (h - dep) * v - .004 * math.sin(v * 3.14)) if v < 1 else (lx + 1e-4 * math.cos(u * 6.28), ly + 1e-4 * math.sin(u * 6.28), h - dep)
        t = surf(lambda u, v: cup(u, v), 40, 5, lambda b: .03); [f.normal_flip() for f in bm.faces if any(vv in f.verts for vv in t[1]) or any(vv in f.verts for vv in t[4])]
        tip = (lx + .004, ly + .002, h - dep + .020); surf(lambda u, v: (lx + (tip[0] - lx) * v + .0017 * math.cos(u * 6.28), ly + (tip[1] - ly) * v + .0017 * math.sin(u * 6.28), h - dep + .020 * v), 6, 3, lambda b: .0, 1); wick.append(tip)
    if puddle:   # poça de cera no piso
        px, py, pr, sd = puddle; f = lambda u, v: ((lambda a, q: (px + q * math.cos(a), py + q * math.sin(a), max(.0005, .009 * (1 - v ** 3) * (1 + .5 * fbm((u * 6 % 6, v * 3, sd), 1.4, 2)))))(u * 6.2832, pr * v * (1 + .30 * fbm((math.cos(u * 6.2832) * 1.4, math.sin(u * 6.2832) * 1.4, sd), 1.1, 3)) + 1e-4)); surf(f, 48, 8, lambda b: .92)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4); o = obj(name, bm, ['CandleWax', 'CandleWick']); print(name, 'pavios', [tuple(round(c, 3) for c in w) for w in wick]); return o, wick
cs = [candle('Candle_A', [(0, 0, .205, .031, 3, .03)], (0, 0, .085, 3)), candle('Candle_B', [(0, 0, .118, .036, 8, .02)], (.01, 0, .10, 8)), candle('Candle_C', [(0, 0, .052, .038, 21, 0)], (0, .01, .12, 21)), candle('Candle_D', [(-.045, .01, .165, .027, 31, .05), (.038, .035, .095, .031, 32, .02), (.022, -.052, .240, .025, 33, .04)], (0, 0, .15, 31)), candle('Candle_E', [(0, 0, .275, .024, 41, .07)], (.01, .01, .08, 41))]
export([c[0] for c in cs], 'RitualCandles'); open(f'{OUT}/RitualCandles.txt', 'w').write('\n'.join(c[0].name + ' ' + ' '.join('%.4f,%.4f,%.4f' % (-w[0], w[2], -w[1]) for w in c[1]) for c in cs))

# ---------------------------------------------------------------- escombro: laje quebrada (faces de fratura irregulares) com vergalhão, bloco, caco
def rubble(name, size, sd, cuts, bars=0, flat=False):
    rg = np.random.default_rng(sd); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    for _ in range(cuts):   # corta quinas por planos tortos
        a = rg.random() * 6.283; n = Vector((math.cos(a), math.sin(a), rg.normal(0, .22 if flat else .9))).normalized(); d = abs(n.x) * size[0] * .5 + abs(n.y) * size[1] * .5 + abs(n.z) * size[2] * .5; g = bm.verts[:] + bm.edges[:] + bm.faces[:]; r = bmesh.ops.bisect_plane(bm, geom=g, plane_co=n * d * (.42 + .34 * rg.random()), plane_no=n, clear_outer=True); ed = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        if ed: bmesh.ops.contextual_create(bm, geom=ed)
    L = max(size); bmesh.ops.triangulate(bm, faces=bm.faces)
    for _ in range(4): lim = L / 11; es = [e for e in bm.edges if e.calc_length() > lim]; es and (bmesh.ops.subdivide_edges(bm, edges=es, cuts=1), bmesh.ops.triangulate(bm, faces=bm.faces))
    bm.normal_update(); mv = {}
    for v in bm.verts: face = abs(v.normal.z) > .96 and flat; k = L * (.004 if face else .035); q = v.co / L; mv[v] = v.normal * (fbm((q.x * 5 + sd, q.y * 5, q.z * 5), 1.3) * k + fbm((q.x * 21, q.y * 21 + sd, q.z * 21), 1, 2) * k * .35)
    for v, d in mv.items(): v.co += d
    uv = bm.loops.layers.uv.new('UVMap'); bm.normal_update()
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i])); f.material_index = 0 if flat and ax == 2 and n.z < 0 else 1; f.smooth = True
        for l in f.loops: c = l.vert.co; l[uv].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[ax]
    for i in range(bars):
        y = (i + .5) / bars * size[1] * .7 - size[1] * .35; pts = [Vector((size[0] * .30, y, 0))]; dr = Vector((1, rg.normal(0, .1), rg.normal(-.1, .1)))
        for k in range(9): dr = (dr + Vector((0, rg.normal(0, .16), rg.normal(-.09, .16)))).normalized(); pts.append(pts[-1] + dr * L * (.045 + .02 * rg.random()))
        rg_ = []; rr = .0065
        for k, p in enumerate(pts):
            d = (pts[min(k + 1, 9)] - pts[max(k - 1, 0)]).normalized(); s = d.cross(Vector((0, 0, 1))).normalized(); t = s.cross(d); rg_.append([bm.verts.new(p + (s * math.cos(q * 1.047) + t * math.sin(q * 1.047)) * rr) for q in range(6)])
        for k in range(9):
            for q in range(6):
                fc = bm.faces.new((rg_[k][q], rg_[k][(q + 1) % 6], rg_[k + 1][(q + 1) % 6], rg_[k + 1][q])); fc.material_index = 2; fc.smooth = True
                for l, (a, b) in zip(fc.loops, ((q, k), (q + 1, k), (q + 1, k + 1), (q, k + 1))): l[uv].uv = (a / 6, b)
    o = obj(name, bm, ['RubbleFace', 'RubbleCore', 'Rebar']); w = o.modifiers.new('w', 'WEIGHTED_NORMAL'); w.keep_sharp = True; return o
rb = [rubble('Slab_A', (1.25, .95, .17), 1, 5, 4, True), rubble('Slab_B', (.95, 1.10, .17), 2, 6, 3, True), rubble('Slab_C', (1.45, .60, .17), 3, 5, 2, True), rubble('Slab_D', (.70, .62, .16), 4, 6, 2, True), rubble('Slab_E', (.85, .50, .15), 5, 5, 0, True), rubble('Block_A', (.42, .34, .30), 11, 7), rubble('Block_B', (.30, .26, .24), 12, 7), rubble('Block_C', (.36, .22, .20), 13, 6), rubble('Chip_A', (.16, .12, .09), 21, 6), rubble('Chip_B', (.11, .10, .08), 22, 6), rubble('Chip_C', (.19, .08, .06), 23, 5)]
# o rombo: anel de laje partida em volta de um buraco preto, vergalhões pendurados
bm = bmesh.new(); uv = bm.loops.layers.uv.new('UVMap'); N = 96; rad = lambda a, k: 1 + .20 * fbm((math.cos(a) * 1.3, math.sin(a) * 1.3, k), 1.0, 2) + .10 * fbm((math.cos(a) * 6, math.sin(a) * 6, k), 1.0, 3); prof = [(1.06, 0, 0), (1.0, -.012, 5), (.965, -.035, 5), (.93, .05, 6), (.90, .17, 7), (.86, .175, 8)]; g = []
for (k, z, s) in prof: g.append([bm.verts.new((1.45 * k * rad(i / N * 6.2832, 5 + s * .05) * math.cos(i / N * 6.2832), 1.05 * k * rad(i / N * 6.2832, 5 + s * .05) * math.sin(i / N * 6.2832), z + (.02 * fbm((i * .35, z * 9, s), 1, 2) if s else 0))) for i in range(N)])
for j in range(len(prof) - 1):
    for i in range(N):
        f = bm.faces.new((g[j][i], g[j + 1][i], g[j + 1][(i + 1) % N], g[j][(i + 1) % N])); f.material_index = 1; f.smooth = False
        for l in f.loops: l[uv].uv = (l.vert.co.x + l.vert.co.z, l.vert.co.y + l.vert.co.z)
f = bm.faces.new(g[-1][::-1]); f.material_index = 3
for i in range(9):
    a = R.random() * 6.283; p = Vector((1.35 * rad(a, 5.3) * .95 * math.cos(a), .98 * rad(a, 5.3) * .95 * math.sin(a), .05)); d = Vector((-math.cos(a), -math.sin(a), -.15)); pts = [p]
    for k in range(8): d = (d + Vector((R.normal(0, .12), R.normal(0, .12), -.26))).normalized(); pts.append(pts[-1] + d * (.05 + .05 * R.random()))
    rr = []
    for k, q in enumerate(pts): t = (pts[min(k + 1, 8)] - pts[max(k - 1, 0)]).normalized(); s = t.orthogonal().normalized(); u = s.cross(t); rr.append([bm.verts.new(q + (s * math.cos(m * 1.047) + u * math.sin(m * 1.047)) * .0065) for m in range(6)])
    for k in range(8):
        for m in range(6): fc = bm.faces.new((rr[k][m], rr[k][(m + 1) % 6], rr[k + 1][(m + 1) % 6], rr[k + 1][m])); fc.material_index = 2; fc.smooth = True
rb.append(obj('Hole', bm, ['RubbleFace', 'RubbleCore', 'Rebar', 'HoleDark'], False)); [setattr(p, 'use_smooth', p.material_index == 2) for p in rb[-1].data.polygons]
bm = bmesh.new(); ring = [bm.verts.new((1.45 * .985 * rad(i / N * 6.2832, 5.25) * math.cos(i / N * 6.2832), 1.05 * .985 * rad(i / N * 6.2832, 5.25) * math.sin(i / N * 6.2832), -.014)) for i in range(N)]; ce = bm.verts.new((0, 0, -.014))   # máscara: abre o teto (CeilingHole.shader)
[bm.faces.new((ce, ring[(i + 1) % N], ring[i])) for i in range(N)]; rb.append(obj('HoleMask', bm, ['HoleMask'], False))
export(rb, 'RitualRubble')

# ---------------------------------------------------------------- TVs leves
old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=TV); tv = [o for o in bpy.data.objects if o not in old and o.type == 'MESH']; bpy.ops.object.select_all(action='DESELECT')
for o in tv:
    o.select_set(True)
bpy.context.view_layer.objects.active = tv[0]; bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
for o in tv:
    bpy.context.view_layer.objects.active = o; o.name = o.name.split('.')[0] + ''; d = o.modifiers.new('d', 'DECIMATE'); d.ratio = 640 / max(1, sum(len(p.vertices) - 2 for p in o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); print(o.name, [m.name for m in o.data.materials], 'tela', sum(p.material_index == 1 for p in o.data.polygons), [round(x, 2) for x in o.dimensions])
export(tv, 'RitualTvsFar')

if PREV:
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'MATCAP'; sc.display.shading.show_cavity = True; sc.render.resolution_x = 1800; sc.render.resolution_y = 900; x = 0
    for o in [c[0] for c in cs]: o.location = (x * .32 - 1.0, 0, 1.25); x += 1; o.scale = (1, 1, 1)
    pos = [(-2.4, 0, .4), (-1.1, 0, .4), (.4, 0, .4), (1.7, 0, .4), (2.6, 0, .4), (-2.6, 0, -.6), (-2.1, 0, -.6), (-1.6, 0, -.6), (-1.25, 0, -.6), (-1, 0, -.6), (-.75, 0, -.6), (1.2, 0, -.75)]
    for o, p in zip(rb, pos): o.location = p; o.rotation_euler = (1.0, .2, .3) if o.name != 'Hole' else (-1.25, 0, 0)
    for i, o in enumerate(tv): o.location = (1.2 + i * .8, 0, 1.2); o.rotation_euler[2] += .5
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); col.objects.link(cam); sc.camera = cam; cam.location = (0, -7.2, .9); cam.rotation_euler = (math.radians(86), 0, 0); cam.data.lens = 42; sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print('PRONTO')
