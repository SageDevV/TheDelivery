"""Prólogo (Nightmare), realismo (2026-12-23): relevo do corredor. blender -b --python build_nightmare_arch.py -- <modelos escaneados> <saida.fbx> <pasta tex> <texturas do corredor> <fotos 4K dos moveis> [previas]
Frente -Y (Unity +Z). Parede: origem na face de trás, no piso (pilar) ou na altura do eixo (canos). Teto: origem no teto, pendurado para -Z.
UV igual ao das paredes do NightmareFinishSetup: reboco 1 = 2 m, petróleo 1 = 1,2 m; resto em metros. Móveis e quadros de luz: Poly Haven (CC0).
"""
import bpy, bmesh, sys, os, math, random, shutil, numpy as np
from mathutils import Vector, Matrix, noise
A = sys.argv[sys.argv.index("--") + 1:]; SCAN, FBX, TEX, SURF = A[:4]; HI = A[4]; PREV = A[5] if len(A) > 5 else None
os.makedirs(TEX, exist_ok=True); R = random.Random(7); bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection; MT = {}; OBS = []
DIV = {"NmPlaster": 2, "NmPlasterPeel": 2, "NmPetrol": 1.2, "NmPetrolPeel": 1.2}
def mat(n): MT.setdefault(n, bpy.data.materials.new(n)); return MT[n]
class B:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.ms = []
    def mi(s, m): s.ms.append(m) if m not in s.ms else None; return s.ms.index(m)
    def geom(s, fs, m, smooth=False):
        i = s.mi(m); d = DIV.get(m, 1)
        for f in fs:
            f.material_index = i; f.smooth = smooth; f.normal_update(); n = f.normal; k = max(range(3), key=lambda a: abs(n[a]))
            for l in f.loops: c = l.vert.co; l[s.uv].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k][0] / d, ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k][1] / d
    def box(s, x0, x1, y0, y1, z0, z1, m, bev=0.0, M=None):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0)))
        if not bev and min(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)) > .003: bev = min(.0012, .3 * min(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)))
        if bev: bmesh.ops.bevel(t, geom=t.edges[:], offset=bev, segments=3, profile=.5, affect='EDGES')
        s.add(t, m, M, bool(bev))
    def add(s, t, m, M=None, smooth=False):
        if M: bmesh.ops.transform(t, matrix=M, verts=t.verts[:])
        me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); s.geom(s.bm.faces[n:], m, smooth)
    def tube(s, pts, r, m, seg=14, cap=True):
        """cano por pontos, UV: u ao longo, v em volta (metros)"""
        pts = [Vector(p) for p in pts]; seg = seg * 2 if r > .004 else int(seg * 1.4); i = s.mi(m); rings = []; L = 0; up = None
        for k, p in enumerate(pts):
            d = ((pts[min(k + 1, len(pts) - 1)] - p).normalized() + (p - pts[max(k - 1, 0)]).normalized()).normalized(); a = (up if up else (Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0)))); a = (a - d * a.dot(d)).normalized(); up = a; b = d.cross(a)
            L += (p - pts[k - 1]).length if k else 0; rings.append((L, [s.bm.verts.new(p + (a * math.cos(2 * math.pi * j / seg) + b * math.sin(2 * math.pi * j / seg)) * r) for j in range(seg)]))
        for (l0, r0), (l1, r1) in zip(rings, rings[1:]):
            for j in range(seg):
                f = s.bm.faces.new((r0[j], r0[(j + 1) % seg], r1[(j + 1) % seg], r1[j])); f.material_index = i; f.smooth = True
                for l, uv in zip(f.loops, ((l0, j), (l0, j + 1), (l1, j + 1), (l1, j))): l[s.uv].uv = (uv[0], uv[1] / seg * 2 * math.pi * r)
        if cap: s.geom([s.bm.faces.new(rings[0][1][::-1]), s.bm.faces.new(rings[-1][1])], m)
    def cyl(s, a, b, r, m, seg=20): s.tube([a, b], r, m, seg)
    def done(s, name, recalc=True):
        if recalc: bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        s.bm.normal_update(); [setattr(e, "smooth", len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(42)) for e in s.bm.edges]; me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(mat(m)) for m in s.ms]; o = bpy.data.objects.new(name, me); COL.objects.link(o); OBS.append(o); return o

def jag(t, amp, seed):                             # quinas lascadas: pequenos dentes para dentro
    q = random.Random(seed)
    for v in t.verts: v.co += Vector((q.uniform(-amp, amp), q.uniform(-amp, amp) * .5, q.uniform(-amp, amp)))
HM = {}
def height(m, u, v):
    k = "NhPeel" if m.endswith("Peel") else "NhWall"
    if k not in HM: im = bpy.data.images.load(f"{SURF}/HD/{k}_Height.png"); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)[..., 0]; HM[k] = sum(np.roll(np.roll(a, i, 0), j, 1) for i in (-6, -2, 2, 6) for j in (-6, -2, 2, 6)) / 16
    a = HM[k]; n = a.shape[0]; return float(a[int(v * n) % n, int(u * n) % n])
def prof(pts, step):                               # subdivide o perfil e devolve [(ponto, normal, comprimento)]
    o = []; L = 0
    for k in range(len(pts) - 1): a, c = Vector(pts[k]), Vector(pts[k + 1]); l = (c - a).length; n = max(1, round(l / step)); [o.append((a.lerp(c, i / n), L + l * i / n)) for i in range(n)]; L += l
    o.append((Vector(pts[-1]), L)); r = []
    for k, (p, l) in enumerate(o): d = (o[min(k + 1, len(o) - 1)][0] - o[max(k - 1, 0)][0]).normalized(); r.append((p, Vector((-d.y, d.x)), l))
    return r
def rnd(w, d, r, n=4):                             # U: parede → frente arredondada → parede (x, y)
    return [(-w / 2, 0)] + [(-w / 2 + r - r * math.cos(a), -d + r - r * math.sin(a)) for a in [k * math.pi / 2 / n for k in range(n + 1)]] + [(w / 2 - r + r * math.sin(a), -d + r - r * math.cos(a)) for a in [k * math.pi / 2 / n for k in range(n + 1)]] + [(w / 2, 0)]
def sweep(b, pf, a0, a1, m, step, at, amp=.009, seed=0, caps=False):
    """perfil 2D corrido ao longo de um eixo; o relevo da tinta e lascas de quina entram na malha"""
    n = max(1, round((a1 - a0) / step)); d = DIV.get(m, 1); i = b.mi(m); V = []; o = R.random(); cs = [l for p, nn, l in pf if abs(abs(nn.x) - .7) < .12]
    for k in range(n + 1):
        t = a0 + (a1 - a0) * k / n; row = []
        for p, nn, l in pf:
            e = min(1, min(k, n - k) / 2) if amp else 0; h = (1 - height(m, l / d + o, t / d)) * amp * e if amp else 0; q = noise.fractal(Vector((p.x * 7, t * 7, seed)), 1, 2, 4); cn = max(0, 1 - min((abs(l - c) for c in cs), default=1) / .055) ** 1.5; h += cn * min(.011, max(0, q - .10) * .055) * e if amp else 0
            row.append(b.bm.verts.new(at(p - nn * h, t)))
        V.append(row)
    for k in range(n):
        for j in range(len(pf) - 1):
            f = b.bm.faces.new((V[k][j], V[k][j + 1], V[k + 1][j + 1], V[k + 1][j])); f.material_index = i; f.smooth = True
            for lp, (u, v) in zip(f.loops, ((pf[j][2], k), (pf[j + 1][2], k), (pf[j + 1][2], k + 1), (pf[j][2], k + 1))): lp[b.uv].uv = (u / d + o, (a0 + (a1 - a0) * v / n) / d)
    if caps: b.geom([b.bm.faces.new(V[0]), b.bm.faces.new(V[-1][::-1])], m)
UP = lambda p, t: Vector((p.x, p.y, t))
def course(b, w, d, z, pr, m):                     # moldura que dá a volta no pilar: pr = (saliência, altura)
    ends = lambda q: [Vector(q[0]).lerp(Vector(q[1]), t / 3) for t in range(3)] + [Vector(c) for c in q[1:5]] + [Vector(q[5]).lerp(Vector(q[6]), t / 10) for t in range(10)] + [Vector(c) for c in q[6:10]] + [Vector(q[10]).lerp(Vector(q[11]), t / 3) for t in range(4)]
    rows = [[UP(p, z + h) for p in ends(rnd(w + 2 * k, d + k, min(.02, .010 + k)))] for k, h in pr]; i = b.mi(m); V = [[b.bm.verts.new(p) for p in r] for r in rows]; l = [0]; [l.append(l[-1] + (r - q).length) for q, r in zip(rows[0], rows[0][1:])]; dv = DIV.get(m, 1)
    for k in range(len(V) - 1):
        for j in range(len(V[0]) - 1):
            f = b.bm.faces.new((V[k][j], V[k][j + 1], V[k + 1][j + 1], V[k + 1][j])); f.material_index = i; f.smooth = True
            for lp, (u, v) in zip(f.loops, ((j, k), (j + 1, k), (j + 1, k + 1), (j, k + 1))): lp[b.uv].uv = (l[u] / dv, (z + pr[v][1]) / dv)
for i, (up, lo) in enumerate((("NmPlaster", "NmPetrol"), ("NmPlasterPeel", "NmPetrolPeel"))):
    b = B(); pf = prof(rnd(.44, .12, .012), .030); sweep(b, pf, 1.2, 5.32, up, .036, UP, seed=3 + i); sweep(b, pf, 0, 1.2, lo, .030, UP, seed=5 + i)
    course(b, .44, .12, 0, [(.030, 0), (.030, .118), (.027, .124), (.027, .131), (.029, .136), (.027, .145), (.020, .153), (.010, .160), (0, .164)], lo); course(b, .44, .12, 1.2, [(0, -.032), (.008, -.030), (.0095, -.024), (.0145, -.0205), (.0145, -.0165), (.0195, -.0125), (.0225, -.006), (.0232, .001), (.0222, .008), (.0185, .014), (.0135, .0165), (.0135, .0205), (.010, .026), (.0075, .03), (0, .032)], "NmWood")
    course(b, .44, .12, 5.02, [(0, -.03), (.006, -.028), (.006, -.012), (.014, 0), (.024, .014), (.032, .034), (.036, .056), (.036, .064), (.046, .068), (.046, .118), (.042, .126), (.042, .14), (0, .142)], up); b.done("NmPilaster" + "AB"[i], False)
    b = B(); r = .016; pf = prof([(-.17, 0), (-.17, -.40 + r)] + [(-.17 + r - r * math.cos(a), -.40 + r - r * math.sin(a)) for a in [k * math.pi / 8 for k in range(1, 5)]] + [(.17 - r + r * math.sin(a), -.40 + r - r * math.cos(a)) for a in [k * math.pi / 8 for k in range(5)]] + [(.17, 0)], .034)
    sweep(b, pf, -1.74, 1.74, up, .038, lambda p, t: Vector((t, p.x, p.y)), seed=20 + i, caps=True); b.done("NmBeam" + "AB"[i], False)

# canos: 10 m, dois diâmetros, luvas a cada 2,5 m, abraçadeiras a cada 1,25 m
b = B()
for z, r, y in ((0, .057, -.25), (-.17, .030, -.22), (-.255, .017, -.205)):
    b.cyl((-5, y, z), (5, y, z), r, "NmPipe", 20 if r > .04 else 12)
    for x in (-3.75, -1.25, 1.25, 3.75):
        if r > .02: b.cyl((x - .06, y, z), (x + .06, y, z), r * 1.24, "NmPipe", 20); b.cyl((x - .072, y, z), (x - .056, y, z), r * 1.42, "NmPipe", 20); b.cyl((x + .056, y, z), (x + .072, y, z), r * 1.42, "NmPipe", 20)
for x in [-4.4 + k * 1.26 for k in range(8)]: b.box(x - .02, x + .02, -.012, 0, -.33, .12, "NmPipe", .002); b.box(x - .016, x + .016, -.32, -.008, .062, .072, "NmPipe", .001); b.box(x - .016, x + .016, -.316, -.308, -.075, .070, "NmPipe", .001); b.box(x - .016, x + .016, -.316, -.008, -.075, -.066, "NmPipe", .001); b.box(x - .012, x + .012, -.255, -.008, -.215, -.205, "NmPipe", .001); b.box(x - .012, x + .012, -.225, -.008, -.28, -.272, "NmPipe", .001)
for x in (-3.75, -1.25, 1.25, 3.75):
    for z, r, y in ((0, .057, -.25), (-.17, .030, -.22)):
        for e in (-1, 1): [b.cyl((x + e * .060, y + r * 1.32 * math.cos(a), z + r * 1.32 * math.sin(a)), (x + e * .080, y + r * 1.32 * math.cos(a), z + r * 1.32 * math.sin(a)), r * .085, "NmPipe", 6) for a in [k * math.pi / 3 for k in range(6)]]
for x in [-4.4 + k * 1.26 for k in range(8)]: [b.cyl((x, -.018, z), (x, -.010, z), .007, "NmPipe", 6) for z in (-.30, .10)]
b.done("NmPipes")
# descida com registro
b = B(); y = -.13; b.tube([(0, y, 5.32), (0, y, .30)], .045, "NmPipe", 18)
for z in (.30, 1.55, 2.9, 4.15): b.cyl((0, y, z - .012), (0, y, z + .012), .078, "NmPipe", 20); b.cyl((0, y, z + .016), (0, y, z + .040), .078, "NmPipe", 20); [b.cyl((.063 * math.cos(a), y + .063 * math.sin(a), z - .024), (.063 * math.cos(a), y + .063 * math.sin(a), z + .052), .006, "NmPipe", 6) for a in [k * math.pi / 3 for k in range(6)]]
b.cyl((0, y, .0), (0, y, .30), .045, "NmPipe", 18); b.cyl((0, y, 0), (0, y, .03), .085, "NmPipe", 20); b.cyl((0, y, 1.02), (0, y, 1.22), .066, "NmPipe", 20); b.cyl((0, y - .05, 1.12), (0, y - .19, 1.12), .014, "NmPipe", 10)
b.tube([(.10 * math.cos(a), y - .185, 1.12 + .10 * math.sin(a)) for a in [k * 2 * math.pi / 28 for k in range(29)]], .010, "NmRed", 10, False); [b.cyl((0, y - .185, 1.12), (.10 * math.cos(a), y - .185, 1.12 + .10 * math.sin(a)), .006, "NmRed", 8) for a in [k * 2 * math.pi / 5 for k in range(5)]]; b.cyl((0, y - .175, 1.12), (0, y - .20, 1.12), .02, "NmRed", 12)
for z in (.75, 2.2, 3.6): b.box(-.02, .02, -.19, 0, z - .012, z + .012, "NmPipe", .002)
b.done("NmRiser")

# luminária industrial: chapa dobrada aberta embaixo, dois tubos à vista, correntes de verdade e cabo
b = B(); L = 1.30; zt = -2.03
prof = [(-.055, zt), (.055, zt), (.062, zt - .045), (.165, zt - .10), (.165, zt - .112), (.158, zt - .112), (.158, zt - .104), (.052, zt - .052), (-.052, zt - .052), (-.158, zt - .104), (-.158, zt - .112), (-.165, zt - .112), (-.165, zt - .10), (-.062, zt - .045)]
t = bmesh.new(); r0 = [t.verts.new((-L / 2, p[0], p[1])) for p in prof]; r1 = [t.verts.new((L / 2, p[0], p[1])) for p in prof]; n = len(prof); [t.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k])) for k in range(n)]; t.faces.new(r0[::-1]); t.faces.new(r1); bmesh.ops.triangulate(t, faces=[f for f in t.faces if len(f.verts) > 4]); b.add(t, "NmEnamel")
for x in (-1, 1): b.box(x * L / 2 - .004, x * L / 2 + .004, -.165, .165, zt - .112, zt - .0, "NmEnamel"); [b.box(x * (L / 2 - .03) - .018, x * (L / 2 - .03) + .018, y - .018, y + .018, zt - .125, zt - .05, "NmBlack", .003) for y in (-.075, .075)]
for x in (-.45, .45):
    b.cyl((x, 0, -.03), (x, 0, 0), .05, "NmEnamel", 24); b.tube([(x + .012 * math.cos(a), 0, zt + .012 + .014 * math.sin(a)) for a in [k * math.pi / 5 for k in range(11)]], .0025, "NmSteel", 6, False)
    for k in range(58):
        z = -.045 - k * .0342; pt = [((.0075 * math.cos(a)), .0135 * math.sin(a) + (.0075 if math.sin(a) > 0 else -.0075)) for a in [q * math.pi / 5 for q in range(11)]]; b.tube([(x + (p[0] if k % 2 else 0), 0 if k % 2 else p[0], z + p[1]) for p in pt], .0023, "NmSteel", 5, False)
b.tube([(.02 * math.sin(k * .9), .02 + .012 * math.sin(k * .6), -k * .203) for k in range(11)], .005, "NmBlack", 8); b.done("NmFixture")
b = B()
for y in (-.075, .075): b.cyl((-L / 2 + .045, y, zt - .098), (L / 2 - .045, y, zt - .098), .016, "NmTube", 16)
b.done("NmTubes")

# grelha de ventilação com palhetas
b = B(); b.box(-.34, .34, -.03, 0, 0, .05, "NmPipe", .004); b.box(-.34, .34, -.03, 0, .43, .48, "NmPipe", .004); b.box(-.34, -.29, -.03, 0, .05, .43, "NmPipe", .004); b.box(.29, .34, -.03, 0, .05, .43, "NmPipe", .004); b.box(-.29, .29, -.004, 0, .05, .43, "NmBlack")
for k in range(11): M = Matrix.Translation((0, -.017, .075 + k * .033)) @ Matrix.Rotation(math.radians(-38), 4, 'X'); b.box(-.29, .29, -.015, .015, -.001, .001, "NmPipe", 0, M)
b.done("NmVent")
# cabos soltos: catenária entre dois pontos do teto, um arrebentado pendendo
b = B()
for w, sag, y, r in ((3.0, .75, 0, .011), (2.6, 1.15, .06, .008), (3.2, .45, -.05, .014)): b.tube([(-w / 2 + w * k / 28, y + .03 * math.sin(k * .5), -sag * (1 - (2 * k / 28 - 1) ** 2)) for k in range(29)], r, "NmBlack", 8)
b.tube([(.55 + .05 * math.sin(k * .35), .1 + .06 * math.sin(k * .22), -k * .085) for k in range(23)], .009, "NmBlack", 8)
for k in range(5): b.tube([(.55 + .05 * math.sin(22 * .35), .1 + .06 * math.sin(22 * .22), -1.87), (.55 + .05 * math.sin(22 * .35) + R.uniform(-.03, .03), .1 + .06 * math.sin(22 * .22) + R.uniform(-.03, .03), -1.95 - R.uniform(0, .03))], .0018, "NmCopper", 5)
b.done("NmCables")
# entulho de reboco ao pé da parede: placas finas irregulares + farelo
for i in range(3):
    b = B(); q = random.Random(40 + i)
    for k in range(230):
        big = k < 22; s = q.uniform(.05, .15) if big else q.uniform(.006, .035) * (1 if k < 110 else .55); th = q.uniform(.010, .024) if big else s * .5; t = bmesh.new(); sd = q.uniform(0, 99)
        if big:                                    # placa de reboco: contorno fraturado, borda chanfrada, miolo areento
            n = 34; m0 = q.randint(4, 7); ph = q.uniform(0, 6); rr = []
            for j in range(n): a = 2 * math.pi * j / n; w = 2 * math.pi / m0; r0 = math.cos(w / 2) / math.cos(((a + ph) % w) - w / 2); rr.append(s * min(1.15, r0) * (1 + .16 * noise.noise(Vector((math.cos(a) * 2.2, math.sin(a) * 2.2, sd))) + .07 * noise.noise(Vector((math.cos(a) * 9, math.sin(a) * 9, sd)))))
            rows = [[Vector((rr[j] * f * math.cos(2 * math.pi * j / n), rr[j] * f * math.sin(2 * math.pi * j / n), 0)) + Vector((0, 0, z + (.0022 * noise.noise(Vector((rr[j] * f * math.cos(2 * math.pi * j / n) * 40, rr[j] * f * math.sin(2 * math.pi * j / n) * 40, sd))) if z > .003 else .0015 * noise.noise(Vector((j, z * 200, sd)))))) for j in range(n)] for f, z in ((.02, 0), (.5, 0), (.93, 0), (1.0, th * .22), (.985 , th * .6), (.95, th * .93), (.90, th), (.7, th), (.48, th), (.25, th), (.02, th))]; V = [[t.verts.new(p) for p in r] for r in rows]
            [t.faces.new((V[a][j], V[a][(j + 1) % n], V[a + 1][(j + 1) % n], V[a + 1][j])) for a in range(len(V) - 1) for j in range(n)]
        else:
            bmesh.ops.create_icosphere(t, subdivisions=3 if s > .024 else 2, radius=1)
            for v in t.verts: c = v.co.copy(); v.co = c * s * (.85 + .40 * noise.noise(c * 1.4 + Vector((sd, 0, 0))) + .14 * noise.noise(c * 4 + Vector((sd, 2, 0)))); v.co.z *= .55
        bmesh.ops.recalc_face_normals(t, faces=t.faces[:])
        dy = min(.75, abs(q.gauss(0, .26))) + .03; M = Matrix.Translation((q.gauss(0, .45), -dy, th * .3 + (q.uniform(0, .05) if big and dy < .25 else 0))) @ Matrix.Rotation(q.uniform(0, 6.28), 4, 'Z') @ Matrix.Rotation(q.uniform(-.35, .35) if big else q.uniform(-.8, .8), 4, 'X'); b.add(t, "NmPlasterPeel" if big and q.random() < .8 else "NmRubble", M, True)
    b.done(f"NmRubble{'ABC'[i]}", False)
# escaneados
for d in ("painted_wooden_chair_02", "painted_wooden_bench", "painted_wooden_cabinet_02"):
    old = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f"{SCAN}/{d}/{d}.gltf"); new = [o for o in bpy.data.objects if o not in old]; me = [o for o in new if o.type == 'MESH']
    for o in me: o.data = o.data.copy(); o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in me]; bpy.context.view_layer.objects.active = me[0]
    if len(me) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; [bpy.data.objects.remove(x) for x in list(bpy.data.objects) if x not in old and x != o]; v = np.array([k.co[:] for k in o.data.vertices]); lo, hi = v.min(0), v.max(0); wall = d.startswith("utility")
    o.data.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -hi[1] if wall or "cabinet" in d or "bench" in d else -(lo[1] + hi[1]) / 2, -lo[2]))); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0002); bm.to_mesh(o.data); bm.free(); md = o.modifiers.new("b", "BEVEL"); md.width = .0035; md.segments = 3; md.limit_method = "ANGLE"; md.angle_limit = math.radians(35); md.use_clamp_overlap = True; md.loop_slide = True; bpy.context.view_layer.update(); o.data = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); [setattr(p, "use_smooth", True) for p in o.data.polygons]; o.data.set_sharp_from_angle(angle=math.radians(40)); n = "Nm_" + d; o.name = o.data.name = n; o.data.materials.clear(); o.data.materials.append(mat(n)); [setattr(p, "material_index", 0) for p in o.data.polygons]; OBS.append(o); print("SCAN OK", d, (hi - lo).round(2), len(o.data.polygons))
    im = bpy.data.images.load(f"{HI}/{d}_arm.jpg"); im.colorspace_settings.name = 'Non-Color'; im.scale(2048, 2048); a = np.empty(2048 * 2048 * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(-1, 4)
    for s, q in (("MS", np.column_stack((a[:, 2], a[:, 2], a[:, 2], 1 - a[:, 1]))), ("Occlusion", np.column_stack((a[:, 0],) * 3 + (np.ones(len(a)),)))): k = bpy.data.images.new(s, 2048, 2048, alpha=True); k.colorspace_settings.name = 'Non-Color'; k.alpha_mode = 'CHANNEL_PACKED'; k.pixels.foreach_set(q.astype(np.float32).ravel()); k.filepath_raw = f"{TEX}/{n}_{s}.png"; k.file_format = 'PNG'; k.save()
    for s, q in (("BaseColor", "diff"), ("Normal", "nor_gl")): shutil.copy(f"{HI}/{d}_{q}.jpg", f"{TEX}/{n}_{s}.jpg")
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='EDGE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False)
print("ARCH OK", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in OBS})
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 24; SC.cycles.use_denoising = True
    PL = {"NmWood": (.05, .03, .02), "NmRed": (.35, .02, .02), "NmEnamel": (.6, .6, .57), "NmBlack": (.02, .02, .02), "NmSteel": (.4, .4, .4), "NmTube": (1, 1, 1), "NmCopper": (.7, .3, .15), "NmRubble": (.35, .32, .28)}
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]; p.inputs["Roughness"].default_value = .6
        if n in PL: p.inputs["Base Color"].default_value = (*PL[n], 1); continue
        for f in (f"{SURF}/{n}_BaseColor.png", f"{SURF}/HD/{n.replace('Nm', 'Nh', 1)}_BaseColor.jpg", f"{TEX}/{n}_BaseColor.jpg"):
            if os.path.exists(f): t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f); nt.links.new(t.outputs[0], p.inputs["Base Color"])
    w = bpy.data.worlds.new("w"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .55, .65, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .6; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.7, .3, .4); COL.objects.link(sun)
    SC.render.resolution_x = SC.render.resolution_y = 480; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.lens = 50; cam.data.clip_start = .01
    foc = {"NmPilasterB": (0, 0, .9, .75), "NmPipes": (0, -.1, -.1, .7), "NmRiser": (0, -.1, 1.2, .6), "NmFixture": (0, 0, -2.0, .7), "NmBeamB": (-.9, 0, -.2, .8)}
    for i, n in enumerate(("NmPilasterB", "NmBeamB", "NmPipes", "NmRiser", "NmFixture", "NmVent", "NmCables", "NmRubbleA", "Nm_painted_wooden_chair_02", "Nm_painted_wooden_cabinet_02")):
        o = bpy.data.objects[n]; [setattr(q, "hide_render", q is not o) for q in OBS]; bpy.data.objects["NmTubes"].hide_render = n != "NmFixture"; v = np.array([k.co[:] for k in o.data.vertices]); c = Vector((v.min(0) + v.max(0)) / 2); r = float(np.linalg.norm(v.max(0) - v.min(0))) / 2
        if n in foc: c = Vector(foc[n][:3]); r = foc[n][3]
        d = Vector((.45, -1, -.35 if n == "NmFixture" else .35)).normalized(); cam.location = c + d * r * 2.9; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/arch_{i:02d}.png"; bpy.ops.render.render(write_still=True)
    print("PREV OK")
