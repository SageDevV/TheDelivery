"""Prólogo (Nightmare), alta definição (2026-12-24): portas, impressos, relógio, quadros, extintor, garras, rachaduras, pedaços de parede, tijolos, luz de emergência.
blender -b --python build_nightmare_hd.py -- <saida.fbx ABSOLUTO> <texturas HD> [previas]
Mesmos nomes, origem e medidas das peças antigas (build_door.py, build_nightmare.py, build_interior.py): o NightmareHDSetup troca a malha no lugar.
Frente -Y. UV em metros (2048 px/m) nos materiais que repetem; 0..1 nos impressos. Relevo é polígono, não desenho.
"""
import bpy, bmesh, sys, os, math, random, numpy as np
from mathutils import Vector, Matrix, noise
A = sys.argv[sys.argv.index("--") + 1:]; FBX, HD = A[:2]; PREV = A[2] if len(A) > 2 else None
R = random.Random(11); bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection; MT = {}; OBS = []; PI = math.pi
DIV = {"NmPlasterPeel": 2, "NmBrick": 1}
def mat(n): MT.setdefault(n, bpy.data.materials.new(n)); return MT[n]
def fbm(p, f, o=4): return noise.fractal(Vector(p) * f, 1., 2., o)
LOW = False                                        # versão de longe: mesmas formas, sem parafuso, chanfro fino nem gomo
class B:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.ms = []
    def mi(s, m): s.ms.append(m) if m not in s.ms else None; return s.ms.index(m)
    def grid(s, P, m, uv, close=False, smooth=True, flip=False):
        """P[j][i] pontos; uv(j, i) -> (u, v)"""
        V = [[s.bm.verts.new(p) for p in r] for r in P]; k = s.mi(m); n = len(P[0])
        for j in range(len(P) - 1):
            for i in range(n if close else n - 1):
                q = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]; q = q[::-1] if flip else q
                try: f = s.bm.faces.new([V[a][b % n] for a, b in q])
                except ValueError: continue
                f.material_index = k; f.smooth = smooth
                for l, (a, b) in zip(f.loops, q): l[s.uv].uv = uv(a, b)
        return V
    def add(s, t, m, M=None, smooth=False, spin=False, keep=False):
        if M: bmesh.ops.transform(t, matrix=M, verts=t.verts[:])
        me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); i = s.mi(m); d = DIV.get(m, 1); o = (R.random(), R.random()) if m in ("NmDoor", "NmFrame", "NmSteel", "NmBrass") else (0, 0)
        for f in s.bm.faces[n:]:
            f.material_index = i; f.smooth = smooth; f.normal_update(); nn = f.normal; k = max(range(3), key=lambda a: abs(nn[a]))
            if keep: continue
            for l in f.loops: c = l.vert.co; u, v = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k]; u, v = (v, u) if spin else (u, v); l[s.uv].uv = (u / d + o[0], v / d + o[1])
    def box(s, x0, x1, y0, y1, z0, z1, m, bev=0., seg=3, M=None, spin=False):
        x0, x1 = sorted((x0, x1)); y0, y1 = sorted((y0, y1)); z0, z1 = sorted((z0, z1)); t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0)))
        if LOW: bev = 0
        if bev: bmesh.ops.bevel(t, geom=t.edges[:], offset=bev, segments=seg, profile=.5, affect='EDGES')
        s.add(t, m, M, bool(bev), spin)
    def tube(s, pts, r, m, seg=16, cap=True, flat=1.):
        pts = [Vector(p) for p in pts]; P = []; L = [0]; up = None; rs = r if isinstance(r, (list, tuple)) else [r] * len(pts)
        if LOW: q = sorted({round(i * (len(pts) - 1) / 5) for i in range(6)}); pts = [pts[i] for i in q]; rs = [rs[i] for i in q]; seg = 6
        for k, p in enumerate(pts):
            d = ((pts[min(k + 1, len(pts) - 1)] - p).normalized() + (p - pts[max(k - 1, 0)]).normalized()).normalized(); a = up if up else (Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))); a = (a - d * a.dot(d)).normalized(); up = a; b = d.cross(a)
            if k: L.append(L[-1] + (p - pts[k - 1]).length)
            P.append([p + (a * math.cos(2 * PI * j / seg) + b * math.sin(2 * PI * j / seg) * flat) * rs[k] for j in range(seg)])
        V = s.grid(P, m, lambda j, i: (L[j], i / seg * 2 * PI * max(rs)), True)
        if cap:
            for ring in (V[0][::-1], V[-1]): f = s.bm.faces.new(ring); f.material_index = s.mi(m); f.normal_update(); [setattr(l[s.uv], "uv", (l.vert.co.x + l.vert.co.y, l.vert.co.z)) for l in f.loops]
    def lathe(s, prof, c, m, axis='Y', seg=48, sgn=-1., uvr=None):
        """prof: (raio, distância ao longo do eixo). axis Y: sgn=-1 sai da parede para quem olha"""
        if LOW: seg = 10; prof = prof[::3] + ([prof[-1]] if (len(prof) - 1) % 3 else [])
        c = Vector(c); L = [0]; [L.append(L[-1] + math.dist(prof[k], prof[k - 1])) for k in range(1, len(prof))]; rm = max(p[0] for p in prof)
        def at(r, h, a): return c + (Vector((r * math.cos(a), sgn * h, r * math.sin(a))) if axis == 'Y' else Vector((r * math.cos(a), r * math.sin(a), h * (1 if sgn > 0 else -1))) if axis == 'Z' else Vector((sgn * h, r * math.cos(a), r * math.sin(a))))
        s.grid([[at(max(r, 1e-5), h, 2 * PI * i / seg) for i in range(seg)] for r, h in prof], m, uvr or (lambda j, i: (i / seg * 2 * PI * rm, L[j])), True)
    def screw(s, x, y, z, sg, r=.0042, m="NmBrass"):
        if LOW: return
        s.lathe([(r, 0), (r, .0008), (r * .7, .0017), (0, .0021)], (x, y, z), m, seg=14, sgn=sg); a = R.uniform(0, PI); M = Matrix.Translation((x, y + sg * .0020, z)) @ Matrix.Rotation(a, 4, 'Y'); s.box(-r * .85, r * .85, -.0003, .0003, -.0005, .0005, "NmBlack", M=M)
    def ring(s, x0, x1, z0, z1, prof, m, cut=.05, amp=0., fill=False, uvc=None):
        """moldura em esquadria: prof [(recuo para dentro, y)]; lados divididos a cada cut e com ondulação amp"""
        if LOW: prof = prof[::3] + ([prof[-1]] if (len(prof) - 1) % 3 else []); cut = 9; amp = 0
        def side(a, b): n = max(1, int(abs(b - a) / cut)); return [a + (b - a) * i / n for i in range(n)]
        base = [(x, z0, 0, -1) for x in side(x0, x1)] + [(x1, z, 1, 0) for z in side(z0, z1)] + [(x, z1, 0, 1) for x in side(x1, x0)] + [(x0, z, -1, 0) for z in side(z1, z0)]; cx, cz = (x0 + x1) / 2, (z0 + z1) / 2; w, h = (x1 - x0) / 2, (z1 - z0) / 2; o = (R.random(), R.random()); L = [0]; [L.append(L[-1] + math.dist(prof[k], prof[k - 1])) for k in range(1, len(prof))]
        def P(d, y, p): x = cx + (p[0] - cx) * (w - d) / w; z = cz + (p[1] - cz) * (h - d) / h; return Vector((x, y + (amp * fbm((x * 3, y * 9, z * 3), 14) if amp else 0), z))
        pts = [[P(d, y, p) for p in base] for d, y in prof]; n = len(base)
        def uv(j, i): q = pts[j][i % n]; p = base[i % n]; nx = base[(i) % n]; return ((q.x + o[0], q.z + o[1]))
        V = s.grid(pts, m, uvc or uv, True); s.fixn = None
        for f in {f for r in V for v in r for f in v.link_faces}:     # veio acompanha o comprimento da peça
            c = f.calc_center_median(); hz = abs(c.x - cx) / w < abs(c.z - cz) / h
            if hz and uvc is None: [setattr(l[s.uv], "uv", (l[s.uv].uv.y, l[s.uv].uv.x)) for l in f.loops]
        if fill:
            r = V[-1]; f = s.bm.faces.new(r); f.material_index = s.mi(m); f.normal_update(); [setattr(l[s.uv], "uv", (l.vert.co.x + o[0], l.vert.co.z + o[1])) for l in f.loops]
        return V
    def done(s, name, recalc=False, angle=None):
        if recalc: bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        s.bm.normal_update()
        if angle: [setattr(e, "smooth", len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(angle)) for e in s.bm.edges]
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(mat(m)) for m in s.ms]; o = bpy.data.objects.new(name, me); COL.objects.link(o); OBS.append(o); return o
def text(b, s, x, z, y, sz, m, sg, ext=.0012, font="arialbd.ttf"):
    cu = bpy.data.curves.new("t", 'FONT'); cu.body = s; cu.size = sz; cu.extrude = ext / 2; cu.bevel_depth = 0 if LOW else .00025; cu.bevel_resolution = 1; cu.resolution_u = 2 if LOW else 5; cu.align_x = cu.align_y = 'CENTER'; cu.font = bpy.data.fonts.load("C:/Windows/Fonts/" + font, check_existing=True); o = bpy.data.objects.new("t", cu); COL.objects.link(o); bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); t = bmesh.new(); t.from_mesh(me); bpy.data.objects.remove(o)
    b.add(t, m, Matrix.Translation((x, y, z)) @ Matrix.Rotation(PI if sg > 0 else 0, 4, 'Z') @ Matrix.Rotation(PI / 2, 4, 'X'))

# ------------------------------------------------------------------ portas
T = .045
def leaf(name, W, H, out, number, chain=False):
    b = B(); name += "_Low" if LOW else ""; h2, t2 = H / 2, T / 2; st, rt, rb, l0, l1, mu = .115, .12, .22, -.11, .07, .05; D = "NmDoor"
    for x0, x1, z0, z1, sp in ((0, -st, -h2, h2, 0), (-W + st, -W, -h2, h2, 0), (-st, -W + st, h2 - rt, h2, 1), (-st, -W + st, -h2, -h2 + rb, 1), (-st, -W + st, l0, l1, 1), (-W / 2 + mu, -W / 2 - mu, -h2 + rb, l0, 0), (-W / 2 + mu, -W / 2 - mu, l1, h2 - rt, 0)): b.box(x0, x1, -t2, t2, z0, z1, D, .0022, 3, spin=bool(sp))
    ov = [(-.004, .0012), (.000, .0042), (.004, .0050), (.008, .0040), (.0105, .0012), (.0115, -.0016), (.0145, -.0022), (.0175, -.0008), (.0205, -.0014), (.0235, -.0052), (.0245, -.0095), (.0245, -.0112)]    # moldura (bolection) que abraça a almofada
    fd = [(.024, -.0108), (.036, -.0108), (.037, -.0098), (.052, -.0050), (.066, -.0032), (.067, -.0022), (.070, -.0020)]                                                          # campo em relevo com chanfro largo
    for xa, xb in ((-W / 2 + mu, -st), (-W + st, -W / 2 - mu)):
        for za, zb in ((-h2 + rb, l0), (l1, h2 - rt)):
            for sg in (1, -1): V = b.ring(xa, xb, za, zb, [(d, sg * (t2 + y)) for d, y in ov], D, .30); b.ring(xa, xb, za, zb, [(d, sg * (t2 + y)) for d, y in fd], D, .30, 0., True)
    for z in (h2 - .25, 0, -h2 + .25):                                                                                      # dobradiça de cinco gomos, pino com bolota, chapa parafusada
        y = -out * (t2 - .004); [b.lathe([(0, 0), (.0072, 0), (.0080, .0008), (.0080, .0182), (.0072, .0190), (0, .0190)], (.004, y, z - .05 + k * .0202), "NmSteel", 'Z', 20, 1.) for k in range(5)]
        for e in (1, -1): b.lathe([(.0055, 0), (.0062, .002), (.0062, .004), (.0040, .0052), (.0050, .0075), (.0038, .0105), (0, .0118)], (.004, y, z + e * .05), "NmSteel", 'Z', 16, e)
        b.box(0, -.028, -out * (t2 + .0016), -out * t2, z - .05, z + .05, "NmSteel", .0006); [b.screw(-.012 - (k % 2) * .009, -out * (t2 + .0016), z - .036 + k * .024, -out, .0036, "NmSteel") for k in range(4)]
    hx = -W + .065
    for sg in (1, -1):
        yf = sg * t2; b.box(hx - .024, hx + .024, yf, yf + sg * .0065, -.17, .11, "NmBrass", .0028, 4); b.ring(hx - .020, hx + .020, -.166, .106, [(0, yf + sg * .006), (.0015, yf + sg * .0082), (.0032, yf + sg * .0088), (.0048, yf + sg * .0080), (.0060, yf + sg * .0062)], "NmBrass", .02)
        for z in (-.156, .096): b.screw(hx, yf + sg * .0065, z, sg)
        b.lathe([(.0185, 0), (.0190, .002), (.0165, .0042), (.0150, .0060), (.0118, .0072), (.0105, .011), (.0105, .026), (.0118, .030)], (hx, yf + sg * .0062, -.07), "NmBrass", seg=36, sgn=sg)
        n = 26; pts = [(hx - .012 + .128 * k / n, yf + sg * (.037 + .0045 * math.sin(k / n * PI) - (.010 * max(0, k / n - .82) / .18)), -.070 + .0035 * math.sin(k / n * PI * 1.2)) for k in range(n + 1)]; rs = [.0098 * math.sin(min(1, (k + .6) / 3.2) * PI / 2) * (1 - .30 * k / n) * (1 if k < n - 1 else .8 if k < n else .45) for k in range(n + 1)]; b.tube(pts, rs, "NmBrass", 20, True, .72)
        if sg == out:
            b.lathe([(.0165, 0), (.0168, .0022), (.0150, .0042), (.0138, .0046), (.0136, .0076), (.0128, .0084), (0, .0084)], (hx, yf + sg * .0062, .05), "NmBrass", seg=36, sgn=sg)
            for a in (0, PI / 2): b.box(-.0062, .0062, -.0003, .0003, -.0009, .0009, "NmBlack", M=Matrix.Translation((hx, yf + sg * .0148, .05)) @ Matrix.Rotation(a, 4, 'Y'))    # tetra
        else: b.lathe([(.016, 0), (.016, .004), (.013, .0062), (.0075, .007), (.0075, .012), (0, .012)], (hx, yf + sg * .0062, .05), "NmBrass", seg=32, sgn=sg); b.box(hx - .0035, hx + .0035, yf + sg * .016, yf + sg * .030, .034, .066, "NmBrass", .003, 4)
    px = -W / 2                                                                                                             # olho mágico e plaqueta
    b.lathe([(.0145, 0), (.0148, .0016), (.0130, .0040), (.0100, .0050), (.0082, .0046), (.0075, .0030)], (px, out * t2, .53), "NmBrass", seg=36, sgn=out); b.lathe([(.0078, .0028), (.0060, .0042), (.0035, .0050), (0, .0053)], (px, out * t2, .53), "NmLens", seg=28, sgn=out); b.lathe([(.0115, 0), (.0115, .0022), (.0095, .0036), (.006, .0036), (.0055, .001), (0, .001)], (px, -out * t2, .53), "NmBrass", seg=28, sgn=-out)
    z = .70; t2 += .0052; b.box(px - .075, px + .075, out * (t2 - .0052), out * (t2 + .0030), z - .032, z + .032, "NmBrass", .0012, 3); b.ring(px - .072, px + .072, z - .029, z + .029, [(0, out * (t2 + .0028)), (.0012, out * (t2 + .0044)), (.0028, out * (t2 + .0044)), (.0040, out * (t2 + .0028))], "NmBrass", .02); text(b, number, px, z - .001, out * (t2 + .0036), .046, "NmInk", out, font="georgiab.ttf"); [b.screw(px + e * .064, out * (t2 + .003), z, out, .0032) for e in (1, -1)]; t2 = T / 2
    if chain:
        yi = -out * t2; cz = .42; b.box(hx - .06, hx + .03, yi, yi - out * .005, cz - .013, cz + .013, "NmBrass", .0018); b.box(hx - .052, hx + .012, yi - out * .0050, yi - out * .0056, cz - .0028, cz + .0028, "NmBlack"); [b.screw(x, yi - out * .005, cz, -out, .003) for x in (hx + .022,)]; b.lathe([(.0035, 0), (.0035, .007), (.0065, .0085), (.0065, .0115), (0, .013)], (hx - .05, yi - out * .005, cz), "NmBrass", seg=20, sgn=-out); yc = yi - out * .014
        for k in range(0 if LOW else 15): cx, zz = hx - .05 + .006 * math.sin(k * .5), cz - .010 - k * .0115; b.tube([(cx + (0 if k % 2 else .0045 * math.sin(a)), yc + (.0045 * math.sin(a) if k % 2 else 0), zz + .0075 * math.cos(a)) for a in [q * PI / 9 for q in range(19)]], .0016, "NmBrass", 9, False)
        b.lathe([(0, -.0065), (.0046, -.0046), (.0065, 0), (.0046, .0046), (0, .0065)], (hx - .05, yc, cz - .010 - 15 * .0115 - .004), "NmBrass", 'Z', 18, 1.)
    return b.done(name, True, 38)
def frame(name, Wo, Ho, D=.15):
    b = B(); name += "_Low" if LOW else ""; d2 = D / 2 + .001; F = "NmFrame"
    for s in (1, -1): b.box(s * Wo / 2, s * (Wo / 2 - .012), -d2, d2, 0, Ho, F, .002); b.box(s * (Wo / 2 - .012), s * (Wo / 2 - .024), -.012, .014, 0, Ho - .012, F, .0025)
    b.box(-Wo / 2, Wo / 2, -d2, d2, Ho - .012, Ho, F, .002, spin=True); b.box(-Wo / 2 + .012, Wo / 2 - .012, -.012, .014, Ho - .024, Ho - .012, F, .0025, spin=True)
    pr = [(.080, 0), (.080, .015), (.0785, .0185), (.074, .0205), (.069, .0205), (.0665, .018), (.0655, .0145), (.062, .0135), (.058, .0150), (.040, .0165), (.024, .0158), (.0205, .0140), (.0185, .0110), (.0150, .0100), (.0105, .0112), (.0070, .0092), (.0045, .0050), (.0040, 0)]   # alisar de catálogo: (distância da borda do vão, saliência)
    for sg in (1, -1):                                                                                                      # corre em U: sobe, vira em esquadria, desce
        n = 1 if LOW else 8; m = 2 if LOW else 4; q_ = pr[::3] + [pr[-1]] if LOW else pr; w = Wo / 2 - .014; h = Ho - .014; path = [(-1, 0, z) for z in [h * i / n for i in range(n)]] + [(-1, 1, h)] + [(0, 1, x) for x in [-w + 2 * w * i / m for i in range(1, m)]] + [(1, 1, h)] + [(1, 0, z) for z in [h * i / n for i in range(n - 1, -1, -1)]]; o = R.random(); L = [0]; [L.append(L[-1] + math.dist(pr[k], pr[k - 1])) for k in range(1, len(pr))]
        def P(p, q): kx, kz, t = p; d, y = q; x = kx * (w + d) if kx else t; z = h + d if kz else t; y2 = y + (.0006 * fbm((x * 2, sg * 3, z * 2), 9) if y > 9 else 0); return Vector((x, sg * (d2 + y2), z))
        b.grid([[P(p, q) for q in q_] for p in path], F, lambda j, i: (L[i] + o, (path[j][2] if not (path[j][1] and not path[j][0]) else h + w + path[j][2]) if path[j][0] <= 0 else 2 * w + 2 * h - path[j][2]))
        for s in (1, -1): b.box(s * (w + .001), s * (w + .083), sg * d2, sg * (d2 + .023), 0, .135, F, .003)                     # sapata do alisar
    return b.done(name, True, 40)

# ------------------------------------------------------------------ impressos
def sheet(b, w, h, nx, nz, f, m, uv, up=False, keep=lambda u, v: True, back="NmPaper"):
    """folha fina: f(u, v) -> quanto descola da parede (m); frente + verso"""
    P = [[(lambda d: Vector((u * w - w / 2, h * v - (h / 2 if up else 0), d)) if up else Vector((u * w - w / 2, -d, h * v)))(f(u, v)) for u in [i / nx for i in range(nx + 1)]] for v in [j / nz for j in range(nz + 1)]]
    b.grid(P, m, lambda j, i: uv(i / nx, j / nz)); off = Vector((0, 0, -.00035)) if up else Vector((0, .00035, 0)); b.grid([[p + off for p in r] for r in P], back, lambda j, i: (i / nx * w, j / nz * h), flip=True)
def curl(u, v, k, seed): c = lambda a, d: max(0, 1 - math.hypot(u - a[0], (v - a[1]) * 1.4) / d) ** 2; return .0012 + .0009 * (fbm((u * 2, v * 3, seed), 1.3) + 1) + k * (.020 * c((1, 0), .42) + .013 * c((0, 0), .33)) + .003 * max(0, .30 - v) ** 2 * 10
def tape(b, x, z, a):
    M = Matrix.Translation((x, -.0032, z)) @ Matrix.Rotation(math.radians(a), 4, 'Y'); b.grid([[M @ Vector((-.03 + .06 * i / 16 + (.0008 * R.uniform(-1, 1) if i in (0, 16) else 0), -.0012 - .0010 * fbm((i * .3, j * .6, x * 9), 1.), -.009 + .018 * j / 5)) for i in range(17)] for j in range(6)], "NmTape", lambda j, i: (i / 16 * .06, j / 5 * .018))
b = B(); sheet(b, .21, .297, 44, 60, lambda u, v: curl(u, v, 1, 1), "NmPoster", lambda u, v: (u, v)); [tape(b, s * .105, .297, s * 40) for s in (-1, 1)]; b.done("MissingPoster")
b = B(); cut = lambda u: .42 - .055 * fbm((u * 3, 1, 5), 1.6, 5) - .018 * fbm((u * 30, 2, 1), 1., 3); ft = lambda u, v: curl(u, v, .2, 3) + .016 * max(0, 1 - (v - cut(u)) / .16) ** 2 * (.3 + .7 * u)
def torn(m, lo, hi, nz, y=0.):
    P = [[(lambda v: Vector((u * .21 - .105, -ft(u, v) + y, v * .297)))(cut(u) + lo(u) + (hi(u) - lo(u)) * j / nz) for u in [i / 90 for i in range(91)]] for j in range(nz + 1)]; b.grid(P, m, lambda j, i: (P[j][i].x / .21 + .5, P[j][i].z / .297)); return P
P = torn("NmPoster", lambda u: 0, lambda u: 1 - cut(u), 40); b.grid([[p + Vector((0, .00035, 0)) for p in r] for r in P], "NmPaper", lambda j, i: (P[j][i].x, P[j][i].z), flip=True); torn("NmPaper", lambda u: -.012 - .010 * abs(fbm((u * 9, 4, 4), 2.)), lambda u: .004, 3, .0002); [tape(b, s * .105, .297, s * 40) for s in (-1, 1)]; b.done("MissingPosterTorn")
b = B()
for i, (nx, nz, an) in enumerate(((-.10, .20, 4), (0, .24, -3), (.10, .19, 6), (-.05, .09, -5), (.06, .08, 2), (-.13, .05, 8))):
    M = Matrix.Translation((nx, 0, nz)) @ Matrix.Rotation(math.radians(an), 4, 'Y'); c = i % 3; r = 1 - i // 3; k = R.uniform(.010, .020); tw = R.uniform(-.4, .4); n = 16
    P = [[M @ Vector((-.038 + .076 * u, -.0008 - k * max(0, .78 - v) ** 2 * (1 + tw * (u - .5) * 2) * 1.6, -.038 + .076 * v)) for u in [q / n for q in range(n + 1)]] for v in [q / n for q in range(n + 1)]]; b.grid(P, "NmNotes", lambda j, i: ((c + .004 + i / n * .992) / 3, (r + .004 + j / n * .992) / 2)); b.grid([[p + Vector((0, .0003, 0)) for p in q] for q in P], "NmNotes", lambda j, i: ((c + .1) / 3, (r + .1) / 2), flip=True)
b.done("StickyNotes")
b = B(); fs = lambda u, v: .0007 + .010 * max(0, 1 - math.hypot(1 - u, v) / .35) ** 2 + .014 * max(0, 1 - math.hypot(u, 1 - v) / .30) ** 2 + .0016 * (1 - min(1, abs(v - .34) / .16)) + .0013 * (1 - min(1, abs(v - .67) / .14)) + .0010 * (fbm((u, v, 7), 4.) + .8); sheet(b, .21, .297, 42, 60, fs, "NmSheet", lambda u, v: (u, v), True); b.done("PaperSheet")
b = B(); t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=6, radius=1); uv = t.loops.layers.uv.new("UVMap")
for f in t.faces:
    for l in f.loops: c = l.vert.co; l[uv].uv = (.5 + c.x * .33 + .12 * c.z, .5 + c.y * .33 + .1 * c.z)
for v in t.verts: p = v.co.copy(); q = p + Vector([noise.noise(p * 1.6 + Vector((k * 7, 3, k))) for k in range(3)]) * .35; r = 1.04 - .34 * abs(noise.noise(q * 1.9)) - .20 * abs(noise.noise(q * 3.7 + Vector((4, 1, 2)))) - .06 * abs(noise.noise(q * 8)) + .12 * noise.noise(p * 1.1); v.co = p * .040 * r + Vector((0, 0, .034))
b.add(t, "NmSheet", smooth=True, keep=True); b.done("PaperBall", False, 24)

# ------------------------------------------------------------------ quadros e relógio
for n, fw, fh in (("A", .36, .46), ("B", .50, .38), ("C", .30, .40)):
    b = B(); pr = [(0, 0), (0, -.014), (.0012, -.0175), (.004, -.0200), (.008, -.0215), (.012, -.0205), (.0145, -.0180), (.0160, -.0165), (.0175, -.0168), (.0195, -.0190), (.0225, -.0235), (.0260, -.0250), (.0290, -.0240), (.0305, -.0215), (.0315, -.0185), (.0325, -.0180), (.0340, -.0190), (.0350, -.0180), (.0355, -.0095)]
    V = b.ring(-fw / 2, fw / 2, 0, fh, pr, "NmGilt", .008, .0004)
    for r, k in ((V[11], .0016), (V[4], .0009)):                                                                            # talha: contas e gomos esculpidos no perfil
        for i, v in enumerate(r): v.co.y -= k * (1 if i % 2 else -1)
    for sx in (-1, 1):
        for sz in (0, 1):                                                                                                   # folha entalhada na quina
            c = Vector((sx * (fw / 2 - .018), -.0215, .018 if not sz else fh - .018)); [b.lathe([(.0075 - .0012 * abs(k), 0), (.0070 - .0012 * abs(k), .0022), (.0040, .0044), (0, .0052)], c + Vector((-sx * .009 * max(0, k), 0, (1 if not sz else -1) * .009 * max(0, -k))), "NmGilt", seg=16) for k in (-2, -1, 0, 1, 2)]
    b.grid([[Vector((-fw / 2 + .034 + (fw - .068) * i / 12, -.0098 - .0012 * math.sin(i / 12 * PI) * math.sin(j / 12 * PI), .034 + (fh - .068) * j / 12)) for i in range(13)] for j in range(13)], "NmPhoto" + n, lambda j, i: (i / 12, j / 12)); b.done("PictureFrame_" + n, False, 50)
b = B(); Rr = .16; b.lathe([(0, 0), (.150, 0), (.156, .006), (.160, .014), (.160, .030), (.1585, .0385), (.1550, .0450), (.1500, .0490), (.1460, .0500), (.1425, .0480), (.1405, .0440), (.1395, .0400)], (0, 0, Rr), "NmBlack", seg=96)
b.lathe([(.1400, .0375), (.120, .0378), (.06, .0380), (0, .0380)], (0, 0, Rr), "NmClock", seg=96, uvr=lambda j, i: (.5 + (.14, .12, .06, 0)[j] / .296 * math.cos(2 * PI * i / 96), .5 + (.14, .12, .06, 0)[j] / .296 * math.sin(2 * PI * i / 96)))
b.lathe([(.0085, .0378), (.0085, .0400), (.0065, .0412), (.0042, .0416), (.0042, .0465), (.0030, .0480), (0, .0484)], (0, 0, Rr), "NmBrass", seg=28); b.done("WallClock")

# ------------------------------------------------------------------ extintor (0,17 x 0,59)
b = B(); C = (0, -.09, 0); b.lathe([(0, .056), (.050, .054), (.060, .050), (.064, .050), (.0655, .054), (.0680, .057), (.0730, .064), (.0750, .072), (.0750, .150), (.0750, .300), (.0750, .418), (.0757, .420), (.0757, .4235), (.0750, .4255), (.0735, .440), (.0680, .456), (.0580, .470), (.0440, .480), (.0290, .486), (.0225, .4885), (.0215, .492), (.0215, .500)], C, "NmRed", 'Z', 64, 1.)
b.lathe([(.0600, .050), (.0680, .044), (.0690, .038), (.0660, .034), (.0560, .034)], C, "NmBlack", 'Z', 64, 1.)                              # anel da base
b.lathe([(.0200, .497), (.0205, .499), (.0205, .511), (.0165, .514), (.0165, .528), (.0190, .530), (.0190, .546), (.0150, .550), (.0060, .551), (0, .551)], C, "NmBrass", 'Z', 40, 1.)
b.tube([(0, -.090, .538), (0, -.108, .538), (0, -.120, .538)], [.0085, .0085, .0072], "NmBrass", 24); b.tube([(.012, -.090, .538), (.027, -.100, .538)], .0055, "NmBrass", 18)                 # saídas
for z0, z1, y1, k in ((.553, .5555, -.182, 0), (.5725, .575, -.192, 1)):                                                                      # cabo e gatilho: chapa dobrada em U
    n = 22; prof = [(-.0125, -.010), (-.0135, -.004), (-.0125, 0), (-.008, .0015), (0, .002), (.008, .0015), (.0125, 0), (.0135, -.004), (.0125, -.010)]; b.grid([[Vector((x * (1 - .15 * t), -.066 + (y1 + .066) * t, z0 + z + (.010 * t ** 2 * (1 if k else -.8)) + (.006 * math.sin(t * PI) if k else 0))) for x, z in prof] for t in [q / n for q in range(n + 1)]], "NmBlack" if k else "NmSteel", lambda j, i: (i * .003, j * .006)); b.grid([[Vector((x * (1 - .15 * t) * .88, -.066 + (y1 + .066) * t, z0 + z - .0012 + (.010 * t ** 2 * (1 if k else -.8)) + (.006 * math.sin(t * PI) if k else 0))) for x, z in prof] for t in [q / n for q in range(n + 1)]], "NmSteel", lambda j, i: (i * .003, j * .006), flip=True)
[b.box(e * .0125, e * .0150, -.098, -.064, .538, .5765, "NmSteel", .0009) for e in (-1, 1)]; b.box(-.0125, .0125, -.092, -.070, .545, .556, "NmBrass", .002); b.tube([(-.018, -.074, .566), (.018, -.074, .566)], .0034, "NmSteel", 18); b.tube([(-.020, -.098, .5605), (.020, -.098, .5605)], .0018, "NmSteel", 10); b.tube([(-.020 - .011 * (1 - math.cos(a)) , -.098 + .011 * math.sin(a), .5605) for a in [q * PI / 12 for q in range(25)]], .0014, "NmSteel", 8, False)      # pino e argola
b.lathe([(0, 0), (.0150, 0), (.0165, .002), (.0165, .0085), (.0150, .0105), (.0142, .0095)], (.031, -.104, .538), "NmSteel", seg=36); b.lathe([(.0146, .0088), (0, .0092)], (.031, -.104, .538), "NmPaper", seg=36)
b.grid([[Vector((.031 + r * math.cos(a), -.1134, .538 + r * math.sin(a))) for a in [math.radians(60 + 60 * q / 8) for q in range(9)]] for r in (.0085, .0125)], "NmGreen", lambda j, i: (0, 0), flip=True); b.box(-.0006, .0006, -.0004, .0004, -.002, .0105, "NmBlack", M=Matrix.Translation((.031, -.1140, .538)) @ Matrix.Rotation(math.radians(-68), 4, 'Y'))
key = [(0, -.118, .538), (-.012, -.134, .536), (-.040, -.150, .520), (-.066, -.158, .480), (-.083, -.158, .420), (-.088, -.155, .350), (-.083, -.154, .280), (-.072, -.158, .220), (-.060, -.160, .170)]
def cr(P, n):
    o = []; P = [Vector(p) for p in P]; Q = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    for k in range(1, len(Q) - 2):
        for t in [q / n for q in range(n)]: a, b_, c, d = Q[k - 1:k + 3]; o.append(.5 * ((2 * b_) + (c - a) * t + (2 * a - 5 * b_ + 4 * c - d) * t * t + (3 * b_ - a - 3 * c + d) * t ** 3))
    return o + [P[-1]]
h = cr(key, 18); b.tube(h, [.0078 + .0005 * (k % 2) for k in range(len(h))], "NmBlack", 18); b.tube([h[0], h[3], h[5]], [.0098, .0098, .009], "NmSteel", 20)
d = (h[-1] - h[-4]).normalized(); b.tube([h[-1] + d * x for x in (-.012, 0, .004, .012, .045, .050, .050)], [.0092, .0098, .0082, .0092, .0135, .0140, .0115], "NmBlack", 24)
b.grid([[Vector((.0757 * math.sin(a), -.09 - .0757 * math.cos(a), .190 + .150 * j / 6)) for a in [math.radians(-76 + 152 * i / 40) for i in range(41)]] for j in range(7)], "NmLabel", lambda j, i: (i / 40, j / 6))
b.box(-.030, .030, -.004, 0, .36, .50, "NmSteel", .0012); [b.screw(0, -.004, z, -1, .005, "NmSteel") for z in (.375, .485)]; b.box(-.018, .018, -.022, -.002, .425, .431, "NmSteel", .001)
for w in (.430,): b.tube([(.0775 * math.sin(a), -.09 - .0775 * math.cos(a), w) for a in [2 * PI * q / 56 for q in range(57)]], .0022, "NmSteel", 8, False)                                          # cinta
b.done("Extinguisher", False, 45)

# ------------------------------------------------------------------ estragos na parede
def hmap(n): im = bpy.data.images.load(f"{HD}/{n}.png"); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)
def relief(name, tex, w, h, cx, z0, nx, nz):
    H = hmap(tex + "_Height")[..., 0]; AL = hmap(tex + "_BaseColor")[..., 3]; s = H.shape[0]; H = sum(np.roll(np.roll(H, i, 0), j, 1) for i in (-3, 0, 3) for j in (-3, 0, 3)) / 9; soft = AL.copy()
    for k in (6, 12, 18): soft = sum(np.roll(np.roll(soft, i, 0), j, 1) for i in (-k, 0, k) for j in (-k, 0, k)) / 9
    near = soft > .02; b = B(); V = {}; mi = b.mi("Nm" + tex[2:]); smp = lambda a, u, v: float(a[min(s - 1, int(v * s)), min(s - 1, int(u * s))])
    def vert(i, j):
        if (i, j) not in V: u, v = i / nx, j / nz; q = smp(H, u, v) - .62; V[i, j] = b.bm.verts.new((cx - w / 2 + u * w, -(.0012 + (.0085 * q if q < 0 else .010 * q) + .0022 * min(1, smp(soft, u, v) * 1.6)), z0 + v * h))
        return V[i, j]
    for j in range(nz):
        for i in range(nx):
            if not near[int(j / nz * s):int((j + 1) / nz * s) + 1, int(i / nx * s):int((i + 1) / nx * s) + 1].any(): continue
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; f = b.bm.faces.new([vert(*k) for k in q]); f.smooth = True; f.material_index = mi
            for l, k in zip(f.loops, q): l[b.uv].uv = (k[0] / nx, k[1] / nz)
    return b.done(name)
relief("ClawMarks", "NhClaw", .46, .72, .05, .08, 130, 190); relief("WallCrack", "NhCrack", .78, 1.25, .17, -.10, 170, 290)
def solid(name, make, vox, amp, fr, paint):
    """volume → voxels → erosão por ruído; a face da frente fica com a tinta da parede"""
    t = bmesh.new(); make(t); bmesh.ops.recalc_face_normals(t, faces=t.faces[:]); me = bpy.data.meshes.new(name); t.to_mesh(me); t.free(); o = bpy.data.objects.new(name, me); COL.objects.link(o); m = o.modifiers.new("r", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = vox; bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o); t = bmesh.new(); t.from_mesh(me); t.normal_update()
    N = [v.normal.copy() for v in t.verts]
    for v, n in zip(t.verts, N):
        p = v.co; flat = paint and n.y < -.75 and p.y < -.010; v.co = p + n * ((.0012 * fbm(p, 30) + .0006) if flat else amp * (fbm(p + Vector((3, 1, 2)), fr, 5) - .25))
    t.normal_update(); b = B(); b.ms = (["NmPlasterPeel", "NmRubble", "NmBrick"] if paint else ["NmBrick"]); me = bpy.data.meshes.new("x"); t.to_mesh(me); t.free(); b.bm.from_mesh(me)
    for f in b.bm.faces:
        c = f.calc_center_median(); n = f.normal; f.smooth = True; k = max(range(3), key=lambda a: abs(n[a])); f.material_index = (0 if n.y < -.6 and c.y < -.010 else 1 if c.y < .006 else 2) if paint else 0; d = 2 if paint and f.material_index == 0 else 1
        for l in f.loops: q = l.vert.co; u, w = ((q.y, q.z), (q.x, q.z), (q.x, q.y))[k]; l[b.uv].uv = (u / d, w / d)
    return b.done(name, False, 50)
def bx(t, x0, x1, y0, y1, z0, z1, M=None):
    g = bmesh.ops.create_cube(t, size=1)["verts"]
    for v in g: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0))); v.co = M @ v.co if M else v.co
def chunk(sz, seed):
    q = random.Random(seed)
    def make(t):
        n = 40; r = [sz * .5 * (.80 + .22 * noise.noise(Vector((math.cos(2 * PI * i / n) * 1.6, math.sin(2 * PI * i / n) * 1.6, seed))) + .16 * noise.noise(Vector((math.cos(2 * PI * i / n) * 4.5, math.sin(2 * PI * i / n) * 4.5, seed + 9))) + q.uniform(-.04, .04)) for i in range(n)]; pt = lambda i, y, k: t.verts.new((math.cos(2 * PI * i / n) * r[i] * k, y, sz * .5 + math.sin(2 * PI * i / n) * r[i] * k)); a = [pt(i, -.015, 1) for i in range(n)]; c = [pt(i, .008, .96) for i in range(n)]; t.faces.new(a); t.faces.new(c[::-1]); [t.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n])) for i in range(n)]
        for row in range(int(sz / .068) + 1):                                                                            # fiadas de tijolo em amarração, com a junta funda
            z = .004 + row * .068
            for k in range(-3, 4):
                x = k * .200 + (row % 2) * .100
                if math.hypot(x, z + .03 - sz * .5) < sz * .40: bx(t, x - .094 + q.uniform(0, .012), x + .094 - q.uniform(0, .05), 0, .085 - q.uniform(0, .022), z, z + .058)
        bx(t, -sz * .26, sz * .26, 0, .060, sz * .25, sz * .75)
    return make
for c, sz, vx in (("A", .55, .0075), ("B", .35, .0055), ("C", .22, .0042)): solid("WallChunk_" + c, chunk(sz, ord(c)), vx, .008, 26, True)
solid("NhBit", lambda t: bx(t, -.5, .5, -.5, .5, -.5, .5), .045, .10, 3.2, False)                                          # cubo unitário mordido (a cena escala)

# ------------------------------------------------------------------ luz de emergência (origem no centro, 0,34 x 0,13 x 0,07; frente -Y)
b = B(); b.box(-.17, .17, .008, .035, -.065, .065, "NmEnamel", .004, 4); b.ring(-.168, .168, -.063, .063, [(0, .010), (0, -.006), (.002, -.010), (.007, -.012), (.011, -.010), (.0125, -.004)], "NmEnamel", .03); nx, nz = 84, 26
b.grid([[Vector((-.158 + .316 * i / nx, -.010 - .022 * (max(0, math.sin(PI * j / nz)) ** .45) * (max(0, min(1, i / 5, (nx - i) / 5)) ** .5) - .0012 * (i % 3 == 0), -.052 + .104 * j / nz)) for i in range(nx + 1)] for j in range(nz + 1)], "NmExitLamp", lambda j, i: (i / nx, j / nz)); [b.screw(s * .163, -.0118, 0, -1, .003, "NmSteel") for s in (1, -1)]; b.done("NhLampiao", False, 40)

for LOW in (False, True): leaf("Door_302", .905, 2.06, 1, "302"); leaf("Door_301", .960, 2.03, 1, "301"); leaf("Door_303", .960, 2.03, -1, "303", True); frame("Frame_Apt", .935, 2.10); frame("Frame_Neighbor", .99, 2.06)
LOW = False
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='EDGE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False)
tr = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons); print("HD OK", {o.name: tr(o) for o in OBS}); print("DIM", {o.name: tuple(round(x, 3) for x in o.dimensions) for o in OBS})
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 16; SC.cycles.use_denoising = True; SC.view_settings.view_transform = 'Standard'
    TX = {"NmDoor": "NhDoor", "NmFrame": "NhFrame", "NmSteel": "NhSteel", "NmBrass": "NhSteel", "NmBlack": "NhBlack", "NmRed": "NhRed", "NmEnamel": "NhEnamel", "NmGilt": "NhGilt", "NmPoster": "NhPoster", "NmNotes": "NhNotes", "NmSheet": "NhSheet", "NmPhotoA": "NhPhotoA", "NmPhotoB": "NhPhotoB", "NmPhotoC": "NhPhotoC", "NmClock": "NhClock", "NmLabel": "NhLabel", "NmClaw": "NhClaw", "NmCrack": "NhCrack", "NmRubble": "NhRubble", "NmPlasterPeel": "NhPlasterPeel"}
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]; p.inputs["Roughness"].default_value = .5; f = next((f"{HD}/{TX[n]}_BaseColor{e}" for e in (".png", ".jpg") if n in TX and os.path.exists(f"{HD}/{TX[n]}_BaseColor{e}")), None)
        if f:
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f); c = t.outputs[0]
            if n == "NmBrass": x = nt.nodes.new("ShaderNodeMix"); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; x.inputs[7].default_value = (.85, .6, .28, 1); nt.links.new(c, x.inputs[6]); c = x.outputs[2]
            nt.links.new(c, p.inputs["Base Color"]); [nt.links.new(t.outputs[1], p.inputs["Alpha"]) for _ in (1,) if n in ("NmClaw", "NmCrack")]; g = f"{HD}/{TX[n]}_Normal.png"
            if os.path.exists(g): q = nt.nodes.new("ShaderNodeTexImage"); q.image = bpy.data.images.load(g); q.image.colorspace_settings.name = 'Non-Color'; k = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(q.outputs[0], k.inputs[1]); nt.links.new(k.outputs[0], p.inputs["Normal"])
            if n in ("NmSteel", "NmBrass"): p.inputs["Metallic"].default_value = .9
        else: p.inputs["Base Color"].default_value = {"NmPaper": (.8, .77, .68, 1), "NmTape": (.6, .5, .3, 1), "NmGreen": (.1, .4, .12, 1), "NmBrick": (.3, .1, .07, 1)}.get(n, (.05, .05, .06, 1))
    w = bpy.data.worlds.new("w"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .55, .65, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .5; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; COL.objects.link(sun); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.lens = 60; cam.data.clip_start = .005; SC.render.resolution_x = SC.render.resolution_y = 560
    foc = {"Door_302#1": (-.83, 0, 0, .20, 1), "Door_302#2": (-.45, 0, .62, .17, 1), "Door_303#1": (-.88, 0, .3, .22, 1), "Frame_Apt#1": (-.5, 0, 2.1, .2, -1), "Door_302": (-.45, 0, 0, 1.1, 1)}
    for i, n in enumerate(("Door_302", "Door_302#1", "Door_302#2", "Door_303#1", "Frame_Apt#1", "MissingPoster", "MissingPosterTorn", "StickyNotes", "PaperSheet", "PaperBall", "PictureFrame_A", "PictureFrame_B", "WallClock", "Extinguisher", "ClawMarks", "WallCrack", "WallChunk_A", "WallChunk_C", "NhBit", "NhLampiao")):
        o = bpy.data.objects[n.split("#")[0]]; [setattr(q, "hide_render", q is not o) for q in OBS]; v = np.array([k.co[:] for k in o.data.vertices]); c = Vector((v.min(0) + v.max(0)) / 2); r = float(np.linalg.norm(v.max(0) - v.min(0))) / 2; sg = -1
        if n in foc: c = Vector(foc[n][:3]); r, sg = foc[n][3:]
        up = n in ("PaperSheet", "PaperBall"); d = Vector((.45, sg, .35 if not up else 1.3)).normalized(); d = (Vector((.5, 1, .35)).normalized() if n == "WallChunk_C" else d); cam.location = c + d * r * 3.4; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); l = (d + Vector((-1.1, 0, .55))).normalized(); sun.rotation_euler = l.to_track_quat('Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/hd_{i:02d}.png"; bpy.ops.render.render(write_still=True)
    print("PREV OK")
