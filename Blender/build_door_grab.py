"""O estrago na última porta quando a criatura agarra a moldura (NightmareRitual, "olhos"). Saída: Models/Nightmare/Wake/DoorGrab.fbx
blender -b --factory-startup -P Blender/build_door_grab.py -- <NightmareHD.fbx> <saída.fbx> [pasta de prévias]
Tudo no eixo da porta, em metros: s para o lado da mão, h altura, d para fora da sala (o lado da sala é d < 0). Peças:
GrabFrame   a moldura inteira, igual à da cena, com a guarnição do lado da mão rachada no veio, amassada sob as garras e com a tira de fora solta
GrabSplinters  lascas em pé ao longo da rachadura       GrabPlates  placas de reboco levantadas e o buraco onde o resto caiu
GrabCrack0..3  rachaduras na parede, da mais perto à mais longe (a 3 só no aperto do fim)      GrabChip* / GrabCrumb*  o que voa"""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]; SRC, OUT = A[:2]; PV = A[2] if len(A) > 2 else None
R = np.random.default_rng(41); RN = np.random.default_rng(9).random(4096) * 2 - 1
# as pontas das garras, medidas no clipe "Telecinese" (s, h); os meios dos dedos ficam por cima da guarnição
TIPS = dict(Index=(.700, 2.018), Middle=(.712, 2.093), Ring=(.724, 2.162), Pinky=(.711, 2.268), Thumb=(.722, 2.014)); C = np.array([.715, 2.13])
def n1(t, s=0): t = t + s * 37.7; i = math.floor(t); f = t - i; f = f * f * (3 - 2 * f); return RN[i % 4096] * (1 - f) + RN[(i + 1) % 4096] * f
def n2(x, y, s=0):
    i, j = math.floor(x), math.floor(y); u, v = x - i, y - j; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v); g = lambda a, b: RN[(a * 131 + b * 757 + s * 97) % 4096]; return (g(i, j) * (1 - u) + g(i + 1, j) * u) * (1 - v) + (g(i, j + 1) * (1 - u) + g(i + 1, j + 1) * u) * v
def B(s, h, d): return Vector((-s, -d, h))
def S(co): return -co.x, co.z, -co.y
MAT = {}
def mat(n, c=(.5, .5, .5, 1)):
    if n not in MAT: m = MAT[n] = bpy.data.materials.new(n); m.diffuse_color = c
    return MAT[n]
COL = dict(NmFrame=(.72, .70, .62, 1), NmWoodRaw=(.62, .42, .24, 1), NmPlasterPeel=(.34, .43, .45, 1), NmGrabLime=(.78, .75, .68, 1), NmBrick=(.42, .20, .14, 1), NmGrabDark=(.02, .02, .02, 1))
def obj(name, bm, mats, smooth=None):
    me = bpy.data.meshes.new(name); bm.faces.sort(key=lambda f: f.material_index); bm.faces.index_update(); bm.normal_update()   # o Unity numera as partes pela ordem em que aparecem
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for m in mats: me.materials.append(mat(m, COL[m]))
    if smooth: bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth))
    return o

# ---------------------------------------------------------------- a moldura
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=SRC); fr = bpy.data.objects['Frame_Apt']; bm = bmesh.new(); bm.from_mesh(fr.data); bm.transform(fr.matrix_world)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for v in bm.verts: v.co = Vector((v.co.x * 1.3, v.co.y, v.co.z * 1.35))
H0, H1 = 1.22, 2.80
def front(f):   # só a guarnição do lado da mão, na face da sala
    s, h, d = S(f.calc_center_median()); return s > .592 and d < -.070
def cut(geom, no, co):
    g = list({x for f in geom for x in (*f.edges, *f.verts)} | set(geom)); r = bmesh.ops.bisect_plane(bm, geom=g, dist=1e-5, plane_co=co, plane_no=no); return
hs = [h for h in np.arange(H0, H1, .0045) if .28 > abs(h - 2.13) or int(round((h - H0) / .0045)) % 3 == 0]
for h in hs: cut([f for f in bm.faces if front(f) and min(v.co.z for v in f.verts) < h - 1e-4 and max(v.co.z for v in f.verts) > h + 1e-4], (0, 0, 1), (0, 0, h))
for s in np.arange(.5985, .694, .0035): cut([f for f in bm.faces if front(f) and H0 - .01 < f.calc_center_median().z < H1 + .01 and min(-v.co.x for v in f.verts) < s - 1e-4 and max(-v.co.x for v in f.verts) > s + 1e-4], (1, 0, 0), (-s, 0, 0))
bm.verts.ensure_lookup_table(); env = lambda h: math.exp(-((h - 2.13) / .30) ** 2); live = lambda h: float(np.interp(h, [H0 + .06, H0 + .30, 2.60, 2.74], [0, 1, 1, 0]))
sc = lambda h: .654 + .009 * n1(h * 3.1, 1) + .0035 * n1(h * 13, 2) + .0012 * n1(h * 60, 3); s2 = lambda h: .621 + .008 * n1(h * 3.7, 5) + .003 * n1(h * 16, 6); s3 = lambda h: .676 + .006 * n1(h * 4.3, 7) + .002 * n1(h * 19, 8)
brk = lambda s: 2.352 + 1.1 * (s - .67) + .016 * n1(s * 160, 11) + .010 * n1(s * 420, 12); brk2 = lambda s: 1.905 - .9 * (s - .67) + .014 * n1(s * 150, 14)
raw = {}
for v in bm.verts:
    s, h, d = S(v.co)
    if s < .5945 or d > -.066 or h < H0 or h > H1: continue
    q = 0.; e, l = env(h), live(h); x = s - sc(h); w = .0022 + .0052 * e; g = .016 * (.30 + .70 * e) * l * max(0, 1 - abs(x) / w)
    lift = 0.
    if x > 0: k = min(1, x / .004); k = k * k * (3 - 2 * k); up = 1 if brk2(s) < h < brk(s) else .30; lift = (.0025 + .0135 * e * up) * l * k + .010 * e * l * up * max(0, x) / .045
    for c_, a, b, dp in ((s2, 1.74, 2.58, .008), (s3, 1.62, 2.44, .009)):
        w2 = .0016 + .0026 * e; g2 = dp * float(np.interp(h, [a, a + .15, b - .15, b], [0, 1, 1, 0])) * max(0, 1 - abs(s - c_(h)) / w2); g = max(g, g2)
    for t in TIPS.values():   # a garra afunda a madeira e levanta a beirada
        r = math.hypot((s - min(t[0], .690)) / 1.25, h - t[1]); g += .015 * math.exp(-(r / .010) ** 2); lift += .0035 * math.exp(-((r - .019) / .006) ** 2)
    crush = .0022 * e * max(0, n2(s * 190, h * 80, 3)); d2 = d + g + crush - lift; v.co = B(s + .35 * max(0, lift - .003), h, d2); raw[v] = g + (.0030 if lift > .004 and x < .0045 else 0)
W = bm.loops.layers.uv.active
for f in bm.faces:
    f.material_index = 0; m = max((raw.get(v, 0) for v in f.verts), default=0)
    if m == 0: continue
    f.normal_update(); steep = abs(f.normal.y) < .62 and front(f)
    if m > .0032 or (steep and .60 < -f.calc_center_median().x < .69 and max(raw.get(v, 0) for v in f.verts) > .0004):
        f.material_index = 1
        for lp in f.loops: s, h, d = S(lp.vert.co); lp[W].uv = (h * .9, .56 + (s + d - .56) * .9)
print('moldura', len(bm.verts), 'crua', sum(f.material_index for f in bm.faces)); obj('GrabFrame', bm, ['NmFrame', 'NmWoodRaw'], 38)

# ---------------------------------------------------------------- lascas
def shard(bm, base, ax, wd, L, w, th, W, bend=0., mi=0, scale=1.):
    ax = np.asarray(ax, float); ax /= np.linalg.norm(ax); wd = np.asarray(wd, float); wd -= ax * (wd @ ax); wd /= np.linalg.norm(wd); nn = np.cross(ax, wd); rows = []; K = 6; sd = R.random() * 99; tip = R.uniform(-.35, .35)
    for i in range(K + 1):
        t = i / K; c = np.asarray(base) + ax * L * t + nn * bend * L * t * t; k = (1 - t) ** .75 * (1 + .30 * n1(t * 5, sd)); a = w * k / 2 + .0002; b = th * (1 - .7 * t) / 2 + .0001; o = w * tip * t; rows.append([bm.verts.new(B(*(c + wd * (o + x * a) + nn * (y * b)))) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    fs = [bm.faces.new((rows[i][j], rows[i][(j + 1) % 4], rows[i + 1][(j + 1) % 4], rows[i + 1][j])) for i in range(K) for j in range(4)] + [bm.faces.new(rows[0][::-1]), bm.faces.new(rows[-1])]
    for f in fs:
        f.material_index = mi
        for lp in f.loops: s, h, d = S(lp.vert.co); lp[W].uv = (h * .9 * scale + sd, .56 + float(np.clip((s + d - .56) * .9, -.04, .04)))
bm = bmesh.new(); W = bm.loops.layers.uv.new('UVMap')
for i in range(150):
    h = float(np.clip(R.normal(2.13, .20), 1.42, 2.62)); e = env(h); big = R.random() < .22; L = R.uniform(.05, .17) * (.5 + .5 * e) if big else R.uniform(.012, .055); up = 1 if R.random() < .5 else -1; c = (sc, sc, sc, s2, s3)[R.integers(5)]
    shard(bm, (c(h) + R.uniform(-.004, .006), h, -.092 - .006 * e), (R.uniform(-.16, .16), up, -R.uniform(.03, .16) - (.30 * R.random() if R.random() < .35 else 0)), (1, 0, R.uniform(-.8, .8)), L, R.uniform(.004, .010) if big else R.uniform(.0016, .0045), R.uniform(.0014, .0035), W, -R.uniform(0, .25))
for t in TIPS.values():   # em leque em volta de cada garra
    for i in range(9): a = R.uniform(-1, 1); shard(bm, (min(t[0], .688) + R.uniform(-.008, .004), t[1] + R.uniform(-.010, .010), -.096), (R.uniform(-.5, .3), (1 if a > 0 else -1), -R.uniform(.15, .8)), (1, 0, .3), R.uniform(.010, .042), R.uniform(.002, .005), R.uniform(.001, .0026), W, -R.uniform(0, .3))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); obj('GrabSplinters', bm, ['NmWoodRaw'], 30)

# ---------------------------------------------------------------- reboco: células em volta das garras
def clip(P, a, n):
    r = []
    for i in range(len(P)):
        p, q = P[i], P[(i + 1) % len(P)]; u, v = (p - a) @ n, (q - a) @ n
        if u <= 0: r.append(p)
        if (u < 0 < v) or (v < 0 < u): r.append(p + (q - p) * (u / (u - v)))
    return r
seeds = []
while len(seeds) < 34:
    a = R.uniform(-1.62, 1.62); r = .03 + .50 * R.random() ** 1.25; q = C + np.array([math.cos(a) * r * .85, math.sin(a) * r * 1.25])
    if q[0] > .700 and all(np.linalg.norm(q - z) > (.022 + .15 * r) * R.uniform(.75, 1.5) for z in seeds): seeds.append(q)
seeds = np.array(seeds); bm = bmesh.new(); W = bm.loops.layers.uv.new('UVMap'); plates = 0; keep, hole = set(), set()
def edge(p, q, k):   # beirada quebrada, a mesma dos dois lados
    n = max(2, int(np.linalg.norm(q - p) / .0055)); t = (q - p) / max(1e-6, np.linalg.norm(q - p)); o = np.array([-t[1], t[0]]); return [p + (q - p) * i / n + o * math.sin(math.pi * i / n) * (.0045 * n2(*((p + (q - p) * i / n) * 90), 5) + .0022 * n2(*((p + (q - p) * i / n) * 300), 6)) for i in range(n)]
for si, z in enumerate(seeds):
    P = [np.array(p) for p in ((.6975, 1.50), (1.40, 1.50), (1.40, 2.90), (.6975, 2.90))]
    for sj, y in enumerate(seeds):
        if si != sj and P: P = clip(P, (z + y) / 2, y - z)
    if len(P) < 3: continue
    c = np.mean(P, 0); r = np.linalg.norm((c - C) / (.85, 1.25))
    if r < .105: hole.add(si); continue
    if r > .27 + .10 * R.uniform(-1, 1): continue
    keep.add(si)
    near = math.exp(-r / .15); gap = .0010 + .0045 * near; area = [c + (p - c) * (1 - gap / max(.02, np.linalg.norm(p - c))) for p in P]; ring = [e for i in range(len(area)) for e in edge(area[i], area[(i + 1) % len(area)], 0)]
    rad = (c - C) / np.linalg.norm(c - C); base = .0030 + .017 * near; tl = (.02 + .20 * near) * R.uniform(.5, 1.4); tw = R.uniform(-.05, .05); th = .011
    dz = lambda q: -.1005 - max(.0026, base - tl * float((q - c) @ rad) + tw * float((q - c) @ np.array([-rad[1], rad[0]])))
    rows = []
    for ins, dep in ((0, th), (0, .0034), (.0012, .0010), (.0030, 0)): rows.append([bm.verts.new(B(*(lambda q: (q[0], q[1], dz(q) + dep))(p + (c - p) / max(1e-6, np.linalg.norm(c - p)) * ins * (1 + .8 * n2(*(p * 220), 8))))) for p in ring])
    m = len(ring); ctr = bm.verts.new(B(c[0], c[1], dz(c))); plates += 1
    for i in range(3):
        for j in range(m): f = bm.faces.new((rows[i][j], rows[i][(j + 1) % m], rows[i + 1][(j + 1) % m], rows[i + 1][j])); f.material_index = 1
    for j in range(m): f = bm.faces.new((rows[3][j], rows[3][(j + 1) % m], ctr)); f.material_index = 0
# o fundo: tijolo onde o reboco caiu, escuro por baixo das placas
def brick(q):   # fiadas de 7,5 cm com junta de 1 cm: 1 no tijolo, 0 na argamassa
    y = q[1] / .075 + .06 * n2(*(q * 14), 27); k = math.floor(y); a = (y - k) * .075; b = ((q[0] + (k % 2) * .11 + .04) % .22); return min(1, max(0, (min(a, .075 - a, b, .22 - b) - .0045 - .0015 * n2(*(q * 120), 28)) / .0035))
own_ = lambda q: int(np.argmin(np.linalg.norm(seeds - q, axis=1)))
def rel(q): return 0. if own_(q) not in hole else .0055 * brick(q) + .0014 * n2(*(q * 70), 21) + .0009 * n2(*(q * 210), 22)
G = {}; st = .0045
for i in range(92):
    for j in range(190):
        q = np.array([.697 + i * st, 1.68 + j * st]); G[i, j] = (bm.verts.new(B(q[0], q[1], -.1010 - rel(q))), q)
for i in range(91):
    for j in range(189):
        q = G[i, j][1] + st / 2; r = np.linalg.norm((q - C) / (.85, 1.25)) + .022 * n2(*(q * 26), 23)
        near_ = {int(np.argmin(np.linalg.norm(seeds - q - o, axis=1))) for o in ((0, 0), (.012, 0), (-.012, 0), (0, .012), (0, -.012))}
        if r > .40 or not near_ <= (keep | hole): continue
        f = bm.faces.new([G[a, b][0] for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]); f.material_index = 3 if own_(q) in keep else 2 if brick(q) > .5 and n2(*(q * 34), 26) < .55 else 1
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
for f in bm.faces:
    for lp in f.loops: s, h, d = S(lp.vert.co); lp[W].uv = (s / 2, h / 2) if f.material_index == 0 else ((s + d) * 1.4, h * 1.4)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for f in bm.faces:   # tudo olha para a sala (d < 0 → +y daqui)
    if f.material_index in (0, 2, 3) and f.normal.y < 0: f.normal_flip()
print('placas', plates, len(bm.verts)); o = obj('GrabPlates', bm, ['NmPlasterPeel', 'NmGrabLime', 'NmBrick', 'NmGrabDark'], 30)
for p in o.data.polygons:
    if p.material_index == 0: p.use_smooth = False

# ---------------------------------------------------------------- rachaduras: caminhos que saem das garras, com galhos
PATHS = []
def walk(p, a, L, w, gen, key, lim):
    pts = [(np.array(p), w)]; run = 0; h0 = a; sd = R.random() * 99; st = .011
    while run < L:
        a = h0 + .55 * n1(run * 9, sd) + .75 * n1(run * 38, sd + 3) + .5 * n1(run * 90, sd + 5); q = pts[-1][0] + np.array([math.cos(a), math.sin(a)]) * st; run += st
        if q[0] < .6985 or q[0] > 1.56 or q[1] > 3.6 or q[1] < 1.28: break
        pts.append((q, w * max(.10, 1 - run / L) ** .8 * (1 + .45 * n1(run * 60, sd + 9))))
        if gen < 2 and R.random() < (.034, .026)[gen] and run > .05: walk(q, a + R.choice([-1, 1]) * R.uniform(.45, 1.0), (L - run) * R.uniform(.35, .75), pts[-1][1] * .62, gen + 1, key, lim)
    PATHS.append((pts, key))
for a, L, w in ((-1.42, .62, .0060), (-1.0, .80, .0052), (-.55, .60, .0056), (-.12, .92, .0062), (.30, .66, .0050), (.72, 1.02, .0066), (1.12, .86, .0054), (1.45, .70, .0058)): walk(C + np.array([math.cos(a) * .10, math.sin(a) * .15]), a, L, w, 0, 0, 0)
for a, L, w in ((-1.25, .95, .0044), (-.32, 1.05, .0048), (.52, 1.20, .0050), (1.28, 1.15, .0046)): walk(C + np.array([math.cos(a) * .20, math.sin(a) * .28]), a, L, w, 0, 3, 0)
bms = [bmesh.new() for _ in range(4)]; WS = [b.loops.layers.uv.new('UVMap') for b in bms]
for pts, key in PATHS:
    for lay, (off, wk, mi, dd) in enumerate(((0, 1, 0, -.1022), (.62, .55, 1, -.1016))):   # o vão escuro e, de um lado, a tinta lascada
        sd = R.random() * 99; prev = None
        for i in range(len(pts)):
            p, w = pts[i]; t = pts[min(i + 1, len(pts) - 1)][0] - pts[max(i - 1, 0)][0]; t = t / max(1e-6, np.linalg.norm(t)); o = np.array([-t[1], t[0]]); ww = w * wk * (1 if lay == 0 else max(0, .4 + 1.3 * n1(i * .35, sd))) + 2e-4; c = p + o * w * off; r = np.linalg.norm(p - C); k = 3 if key == 3 else 0 if r < .30 else 1 if r < .58 else 2
            cur = (c - o * ww / 2, c + o * ww / 2, k)
            if prev: 
                b = bms[k]; vs = [b.verts.new(B(q[0], q[1], dd)) for q in (prev[0], prev[1], cur[1], cur[0])]; f = b.faces.new(vs); f.material_index = mi; f.normal_update()
                if f.normal.y < 0: f.normal_flip()
                for lp in f.loops: s, h, d = S(lp.vert.co); lp[WS[k]].uv = (s * 1.4, h * 1.4)
            prev = cur
for i, b in enumerate(bms): bmesh.ops.remove_doubles(b, verts=b.verts, dist=2e-5); obj(f'GrabCrack{i}', b, ['NmGrabDark', 'NmGrabLime'])

# ---------------------------------------------------------------- o que voa (1 m de tamanho: a partícula dá a escala)
for i in range(3):
    bm = bmesh.new(); W = bm.loops.layers.uv.new('UVMap'); shard(bm, (0, -.5, 0), (0, 1, 0), (1, 0, 0), 1., (.10, .16, .07)[i], (.05, .035, .05)[i], W, (.10, -.06, .16)[i], 0, .2); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); obj(f'GrabChip{i}', bm, ['NmWoodRaw'], 30)
    bm = bmesh.new(); W = bm.loops.layers.uv.new('UVMap'); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=.5)
    for v in bm.verts: q = v.co.normalized(); v.co = Vector((q.x * .5, q.y * (.30, .22, .36)[i] , q.z * .42)) * (1 + .38 * n2(q.x * 2.1 + i * 7, q.z * 2.1 + q.y * 1.7, 31) + .14 * n2(q.x * 6 + q.y * 5, q.z * 6, 32))
    for f in bm.faces: [setattr(lp[W], 'uv', (lp.vert.co.x * .3 + i * .3, lp.vert.co.z * .3)) for lp in f.loops]
    obj(f'GrabCrumb{i}', bm, ["NmGrabLime"], 35)
print({o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == 'MESH'})
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', path_mode='STRIP', bake_space_transform=True, use_tspace=False)
if PV:
    for o in bpy.data.objects:
        if 'Chip' in o.name or 'Crumb' in o.name: o.hide_render = True
    def box(s0, s1, h0, h1, d0, d1, c): bpy.ops.mesh.primitive_cube_add(size=1, location=(-(s0 + s1) / 2, -(d0 + d1) / 2, (h0 + h1) / 2)); o = bpy.context.object; o.scale = (s1 - s0, d1 - d0, h1 - h0); o.data.materials.append(mat('NmPlasterPeel'))
    box(.69, 1.63, 0, 4, -.1, .1, 0); sc_ = bpy.context.scene; r = sc_.render; r.engine = 'BLENDER_WORKBENCH'; sh = sc_.display.shading; sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_cavity = True; sh.show_shadows = True; r.resolution_x, r.resolution_y = 800, 800; r.image_settings.file_format = 'JPEG'; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc_.collection.objects.link(cam); sc_.camera = cam; cam.data.clip_start = .01
    for n, (e, a, fov) in enumerate([((0, 1.62, -2.5), (.80, 2.15, -.1), 34), ((.45, 2.0, -.95), (.72, 2.13, -.1), 40), ((1.3, 2.3, -.7), (.72, 2.13, -.1), 40)]): e, a = B(*e), B(*a); cam.location = e; cam.rotation_euler = (a - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.angle = math.radians(fov); r.filepath = f'{PV}/k{n}.jpg'; bpy.ops.render.render(write_still=True)
