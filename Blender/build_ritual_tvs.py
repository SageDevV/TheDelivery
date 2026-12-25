"""As TVs da sala do ritual em alta definição (2026-12-24): seis aparelhos próprios, sem marca real, com cinescópio curvo e traseira completa.
Uso: blender -b --factory-startup -P build_ritual_tvs.py -- <pasta de saída> <veneer_diff.jpg> [previa.png]      (PX=1024 rápido; GPU=1)
Frente em -Y, base em z = 0, centrado em x e y. Três atlas (dois aparelhos em cada). Slot 0 = carcaça, slot 1 = vidro (UV 0-1).
Classe larga .60 x .457 x .47 (T0 madeira, T1 plástico, T2 monitor de estúdio); pequena .40 x .411 x .35 (T3 portátil, T4 cubo, T5 cinescópio nu, só no topo)."""
import bpy, bmesh, sys, os, math, random
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import realistic_kit as K
A = sys.argv[sys.argv.index('--') + 1:]; OUT, VENEER = A[:2]; PREV = A[2] if len(A) > 2 else None; PX = int(os.environ.get('PX', 4096)); q = random.Random(7); K.reset_scene(); K.WEAR_R = .0032; K.AO_D = .045; box, cyl = K.box, K.cyl; os.makedirs(OUT, exist_ok=True)
if os.environ.get('GPU'):
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in pr.devices]; bpy.context.scene.cycles.device = 'GPU'
im = bpy.data.images.load(VENEER); im.colorspace_settings.name = 'sRGB'; K._PHOTO_CACHE['veneer'] = im; K._PHOTO_MEAN_LIN['veneer'] = .055; old = K._photo_profile
def prof(name, base, rough, metal, wood, rust, emission):
    n = name.lower()
    if n.startswith('veneer'): return dict(photo='veneer', scale=1.15, detail=1.0, rgb=.80, bump_s=.16, bump_d=.0012, moss=0, ao_min=.25)
    p = old(name, base, rough, metal, wood, rust, emission)
    if p: p = dict(p, moss=0.0, scale=p['scale'] * 2.6, bump_d=min(p['bump_d'], .0012), bump_s=p['bump_s'] * .45)   # objeto de meio metro: grão fino
    return p
K._photo_profile = prof; M = K.material
veneer = M('VeneerRosewood', (.115, .046, .022), .34, 0, dirt=.8, wear=.55, wear_color=(.26, .15, .075), color_var=.05); black = M('ShellBlack', (.020, .019, .019), .46, 0, dirt=.6, wear=.4, wear_color=(.085, .082, .078)); brown = M('ShellBrown', (.055, .036, .024), .42, 0, dirt=.7, wear=.5, wear_color=(.15, .115, .085)); grey = M('ShellGrey', (.20, .195, .18), .50, 0, dirt=.9, wear=.35, wear_color=(.32, .31, .29), streaks=.2); cream = M('ShellCream', (.47, .385, .235), .40, 0, dirt=.95, wear=.45, wear_color=(.60, .53, .38), streaks=.25)
hammer = M('HammerPaint', (.095, .115, .120), .44, .15, dirt=.7, wear=.7, wear_color=(.34, .34, .33), streaks=.2); chrome = M('ChromeTrim', (.55, .54, .52), .20, 1.0, dirt=.55); steel = M('SteelDull', (.30, .295, .28), .40, .9, dirt=.6); mask = M('MaskBlack', (.0085, .0085, .009), .62, 0, dirt=.2); gap = M('GapInk', (.004, .004, .004), .9, 0); ivory = M('IvoryInkFade', (.52, .47, .36), .6, 0); red = M('RedInkFade', (.42, .035, .022), .5, 0); cloth = M('GrilleClothRope', (.115, .085, .050), .85, 0, dirt=.6); gold = M('BrassTrim', (.50, .33, .12), .30, 1.0, dirt=.6)
label_ = M('PaperLabel', (.55, .49, .36), .8, 0, dirt=.5); bak = M('BakeliteDark', (.014, .011, .010), .26, 0, dirt=.35, wear=.35, wear_color=(.08, .06, .045)); glassb = M('ShellFunnel', (.030, .032, .034), .30, 0, dirt=.5); dag = M('SootDag', (.012, .012, .013), .8, 0, dirt=.3); copper = M('CopperCoil', (.42, .15, .06), .34, 1, dirt=.4); wires = [M('CordRed', (.20, .014, .010), .5), M('CordWhite', (.42, .40, .34), .5), M('CordBlack', (.012, .012, .012), .5)]
SMALL = set()
def fin(me, m, small=False):
    o = bpy.data.objects.new('p', me); bpy.context.collection.objects.link(o); K._finish(o, m); small and SMALL.add(o); return o
def small(fn):
    n = len(K.PARTS); fn(); SMALL.update(K.PARTS[n:])
def mesh(v, f, m, uv=None):
    me = bpy.data.meshes.new('m'); me.from_pydata([tuple(map(float, x)) for x in v], [], f); me.update(); return fin(me, m)
def rr(w, h, r, n=24, cx=0., cz=0., pw=2.):   # retângulo de cantos redondos, 4n pontos, anti-horário visto de frente (-Y)
    o = []; r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    for k, (sx, sz) in enumerate(((1, -1), (1, 1), (-1, 1), (-1, -1))):
        a0 = -math.pi / 2 + k * math.pi / 2
        for i in range(n): a = a0 + math.pi / 2 * i / (n - 1); c, s = math.cos(a), math.sin(a); o.append((cx + sx * (w / 2 - r) + r * c, cz + sz * (h / 2 - r) + r * s))
    return o
def loft(loops, m, cap0=False, cap1=False, flip=False):   # loops: lista de (pontos xz, y)
    v = []; f = []; n = len(loops[0][0])
    for pts, y in loops: v += [(x, y if np.isscalar(y) else y[i], z) for i, (x, z) in enumerate(pts)]
    for j in range(len(loops) - 1):
        for i in range(n): a, b = j * n + i, j * n + (i + 1) % n; f.append((a, b, b + n, a + n) if not flip else (a, a + n, b + n, b))
    if cap0: f.append(tuple(range(n)) if flip else tuple(range(n))[::-1])
    if cap1: f.append(tuple(range(len(v) - n, len(v)))[::1 if not flip else -1])
    return mesh(v, f, m)
def lathe(prof, n, m, at=(0, 0, 0), axis='Y', ribs=0, depth=0.):
    v, f = [], []; H = len(prof)
    for r, z, *k in prof:
        for i in range(n): a = i / n * 2 * math.pi; e = r * (1 - depth * (k[0] if k else 0) * (.5 - .5 * math.cos(a * ribs)) ** .6) if ribs else r; p = (e * math.cos(a), e * math.sin(a), z); p = p if axis == 'Z' else (p[0], -p[2], p[1]) if axis == 'Y' else (p[2], p[0], p[1]); v.append(tuple(p[k_] + at[k_] for k_ in range(3)))
    for j in range(H - 1):
        for i in range(n): a, b = j * n + i, j * n + (i + 1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(range(len(v) - n, len(v)))); return mesh(v, f, m)
def tube(p, r, m, n=10):
    v, f = [], []; up = np.array((.31, .22, 1.)); p = [np.array(x, float) for x in p]
    for i, c in enumerate(p):
        d = p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)]; d /= np.linalg.norm(d) + 1e-9; s = np.cross(d, up); s /= np.linalg.norm(s) + 1e-9; t = np.cross(s, d); e = r[i] if isinstance(r, (list, tuple)) else r; v += [tuple(c + (s * math.cos(a) + t * math.sin(a)) * e) for a in [k / n * 2 * math.pi for k in range(n)]]
    for i in range(len(p) - 1):
        for k in range(n): a = i * n + k; b = i * n + (k + 1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(range(n))[::-1]); f.append(tuple(range(len(v) - n, len(v)))); return mesh(v, f, m)
def spl(pts, k=8):   # Catmull-Rom
    p = [np.array(x, float) for x in pts]; p = [2 * p[0] - p[1]] + p + [2 * p[-1] - p[-2]]; o = []
    for i in range(1, len(p) - 2):
        for j in range(k): t = j / k; o.append(.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t * t + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    return o + [p[-2]]
def label(s, x, z, size, y, m=ivory, ex=.0002): return small(lambda: K.text(s, x, y, z, size, m, rot=(math.pi / 2, 0, 0), extrude=ex))
def screw(x, y, z, r=.0042, back=False):
    s = 1 if back else -1; small(lambda: (cyl(x, y + s * .0008, z, r, .0022, steel, 'Y', 18, .0005), box(x - r * .75, x + r * .75, min(y + s * .0016, y + s * .0021), max(y + s * .0016, y + s * .0021), z - .0005, z + .0005, gap)))
def dial(x, z, r, y, m, d=.020, ribs=36, ptr=ivory, turn=None, skirt=True):
    a = q.uniform(-2.3, 2.3) if turn is None else turn; pr = ([(r * 1.32, 0), (r * 1.32, .0022), (r * 1.26, .0034), (r * 1.02, .0040)] if skirt else [(r, 0)]) + [(r, .0045, 1), (r * .985, d * .88, 1), (r * .93, d, .5), (r * .80, d + .0008), (r * .74, d - .0006), (r * .2, d - .0002)]
    small(lambda: (lathe(pr, max(72, ribs * 3), m, (x, y, z), 'Y', ribs, .055), tube([(x + math.sin(a) * r * .28, y - d - .0006, z + math.cos(a) * r * .28), (x + math.sin(a) * r * .90, y - d - .0004, z + math.cos(a) * r * .90)], .0009, ptr, 6)))
def ticks(x, z, r0, r1, y, n, m=ivory, a0=-2.4, a1=2.4, big=1): small(lambda: [tube([(x + math.sin(b) * r0, y, z + math.cos(b) * r0), (x + math.sin(b) * (r1 if i % big == 0 else (r0 + r1) / 2), y, z + math.cos(b) * (r1 if i % big == 0 else (r0 + r1) / 2))], .00045, m, 4) for i, b in enumerate(a0 + (a1 - a0) * i / (n - 1) for i in range(n))])
def cordstub(x, y, z, r=.0036, m=None): tube(spl([(x, y - .005, z), (x, y + .018, z), (x + .008, y + .034, z - .02), (x + .012, y + .036, z - .06), (x - .01, y + .030, max(.006, z - .13)), (x - .06, y + .034, .006)]), r, m or wires[2], 10); small(lambda: lathe([(r * 2.1, 0), (r * 2.0, -.008), (r * 1.4, -.018)][::1], 20, bak, (x, y, z)))
GL = {}; RECT = {}
def screen(name, w, h, cx, cz, y, bulge=.017, r=.030, ring=16):
    """O vidro: anéis concêntricos, face abaulada como cinescópio."""
    v, f, uv = [], [], []; n = 96
    for j in range(ring + 1):
        t = 1 - j / ring
        for i, (x, z) in enumerate(rr(w, h, r, 24)):
            if j == ring: x = z = 0.
            X, Z = x * t, z * t; X, Z = (X, Z) if j else (x, z); v.append((cx + X, y - bulge * (1 - (abs(2 * X / w) ** 2.2 + abs(2 * Z / h) ** 2.2) / 2) + .0 , cz + Z)); uv.append((X / w + .5, Z / h + .5))
            if j == ring: break
    for j in range(ring - 1):
        for i in range(n): a, b = j * n + i, j * n + (i + 1) % n; f.append((a, b, b + n, a + n))
    a = (ring - 1) * n; [f.append((a + i, a + (i + 1) % n, len(v) - 1)) for i in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); u = me.uv_layers.new(name='UVMap'); [setattr(u.data[l], 'uv', uv[me.loops[l].vertex_index]) for l in range(len(me.loops))]; RECT[name] = (w, h, cx, cz, y); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); me.materials.append(bpy.data.materials.get('WakeTvScreen') or bpy.data.materials.new('WakeTvScreen')); [setattr(p, 'use_smooth', True) for p in me.polygons]; GL[name] = o
def bezel(w, h, cx, cz, y0, rings, m, r=.030):   # molduras: cada anel (folga, y, raio extra)
    loft([(rr(w + 2 * g, h + 2 * g, r + e, 24, cx, cz), y0 + y) for g, y, e in rings], m)
def face(W, H, cx, cz, hw, hh, hcx, hcz, y, m, r=.012, hr=.034):   # chapa com o buraco da tela
    loft([(rr(W, H, r, 24, cx, cz), y + .004), (rr(W - .002, H - .002, r, 24, cx, cz), y + .0008), (rr(W - .006, H - .006, r, 24, cx, cz), y), (rr(hw + .003, hh + .003, hr, 24, hcx, hcz), y), (rr(hw, hh, hr, 24, hcx, hcz), y + .0014)], m)
def vents(x0, x1, y0, y1, z, n, m=gap, along='X', rib=None):   # aletas em relevo com o vão escuro no meio
    st = (y1 - y0) / n if along == 'X' else (x1 - x0) / n; box(x0, x1, y0, y1, z - .001, z + .0002, m)
    small(lambda: [box(*((x0, x1, y0 + i * st, y0 + i * st + st * .52) if along == 'X' else (x0 + i * st, x0 + i * st + st * .52, y0, y1)), z - .001, z + .0022, rib, .0007) for i in range(n)])
def bvents(x0, x1, z0, z1, y, n, rib, vertical=False):   # na traseira
    st = ((x1 - x0) if vertical else (z1 - z0)) / n; box(x0, x1, y - .0002, y + .001, z0, z1, gap)
    small(lambda: [box(*((x0 + i * st, x0 + i * st + st * .5) if vertical else (x0, x1)), y - .001, y + .0024, *((z0, z1) if vertical else (z0 + i * st, z0 + i * st + st * .5)), rib, .0007) for i in range(n)])
def holes(x0, x1, z0, z1, y, d, m, r=None):   # tela perfurada: cada furo com borda
    r = r or d * .30; nx, nz = int((x1 - x0) / d), int((z1 - z0) / d); box(x0 - .003, x1 + .003, y - .0002, y + .001, z0 - .003, z1 + .003, m, .0008)
    small(lambda: [cyl(x0 + (i + .5 + .5 * (j % 2) * .999) * (x1 - x0) / (nx + .5), y - .0003, z0 + (j + .5) * (z1 - z0) / nz, r, .0006, gap, 'Y', 8) for i in range(nx) for j in range(nz)])
def hump(w, h, z, y0, y1, m, w1, h1, dz=0.):   # a corcunda do cinescópio na traseira
    loft([(rr(w, h, .020, 24, 0, z), y0), (rr(w * .985, h * .985, .024, 24, 0, z), y0 + .004), (rr(w * .80 + w1 * .20, h * .80 + h1 * .20, .032, 24, 0, z + dz * .2), y0 + (y1 - y0) * .40), (rr(w1 * 1.08, h1 * 1.06, .036, 24, 0, z + dz), y1 - .012), (rr(w1, h1, .034, 24, 0, z + dz), y1 - .003), (rr(w1 - .012, h1 - .012, .030, 24, 0, z + dz), y1)], m, cap1=True)
def terminals(x, y, z):
    box(x - .036, x + .036, y - .001, y + .004, z - .011, z + .011, bak, .001); small(lambda: [(cyl(x + s, y + .006, z, .0042, .005, gold, 'Y', 16, .0006), box(x + s - .0036, x + s + .0036, y + .0082, y + .0088, z - .0005, z + .0005, gap)) for s in (-.026, -.010, .010, .026)]); 
def sticker(x, z, w, h, y): 
    box(x - w / 2, x + w / 2, y - .0002, y + .0005, z - h / 2, z + h / 2, label_); small(lambda: [box(x - w * .42, x - w * .42 + w * q.uniform(.4, .84), y + .0004, y + .0007, z + h * .32 - i * h * .13, z + h * .32 - i * h * .13 + .0011, gap) for i in range(6)])
def feet(w, d, m=bak, h=.010): [lathe([(.013, 0), (.015, .003), (.015, h)], 20, m, (x, y, 0), 'Z') for x in (-w / 2 + .05, w / 2 - .05) for y in (-d / 2 + .05, d / 2 - .06)]
MODS = {}
def grab(name):
    objs = list(K.PARTS); K.PARTS.clear()
    for o in objs:
        at = o.data.attributes.new('small', 'INT', 'FACE'); at.data.foreach_set('value', np.full(len(o.data.polygons), int(o in SMALL), np.int32))
    SMALL.clear(); o = K.orient(K.join(objs, name)); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.00002); bpy.ops.object.mode_set(mode='OBJECT'); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(34)); wn = o.modifiers.new('wn', 'WEIGHTED_NORMAL'); wn.keep_sharp = True; wn.weight = 80; bpy.ops.object.modifier_apply(modifier='wn'); MODS[name] = o; print(name, 'tri', sum(len(p.vertices) - 2 for p in o.data.polygons), [round(v, 3) for v in o.dimensions])

# ================================================================ T0: madeira, anos 70
W, H, D = .600, .457, .470; F = -D / 2; t = .017; sw, sh, sx, sz = .372, .292, -.083, .236
box(-W / 2, W / 2, F + .004, D / 2 - .075, H - t, H, veneer, .0035, 3); box(-W / 2, W / 2, F + .004, D / 2 - .075, .012, .012 + t, veneer, .0035, 3); [box(min(s * W / 2, s * (W / 2 - t)), max(s * W / 2, s * (W / 2 - t)), F + .004, D / 2 - .075, .012, H, veneer, .0035, 3) for s in (-1, 1)]
box(-W / 2 + .010, W / 2 - .010, F + .020, D / 2 - .080, .02, H - .010, black)
loft([(rr(W - .004, H - .016, .006, 24, 0, H / 2 + .006), F + .006), (rr(W - .004, H - .016, .006, 24, 0, H / 2 + .006), F), (rr(W - .010, H - .022, .006, 24, 0, H / 2 + .006), F - .002), (rr(W - .022, H - .034, .006, 24, 0, H / 2 + .006), F - .002), (rr(W - .026, H - .038, .006, 24, 0, H / 2 + .006), F + .002)], chrome)   # friso cromado
face(W - .026, H - .038, 0, H / 2 + .006, sw + .052, sh + .052, sx, sz, F + .002, brown, .006, .050); bezel(sw, sh, sx, sz, F, [(.026, .0034, .020), (.024, -.0012, .019), (.019, -.0016, .017), (.016, .0010, .014)], chrome); bezel(sw, sh, sx, sz, F, [(.016, .0010, .014), (.010, .0050, .009), (.002, .0170, .001), (-.004, .0210, -.002)], mask); screen('T0', sw, sh, sx, sz, F + .0215)
px = .208; loft([(rr(.142, .372, .008, 24, px, H / 2 + .006), F + .0025), (rr(.142, .372, .008, 24, px, H / 2 + .006), F - .0010), (rr(.138, .368, .007, 24, px, H / 2 + .006), F - .0018)], black, cap1=True, flip=False); yp = F - .0018
for z, n, big in ((.352, 13, 1), (.258, 28, 3)):
    small(lambda: lathe([(.041, 0), (.041, .0012), (.038, .0020), (.037, .0012)], 72, chrome, (px, yp, z))); dial(px, z, .026, yp - .0008, bak, .024, 40, chrome); ticks(px, z, .0325, .0360, yp - .0016, n, ivory, -2.7, 2.7, big)
    small(lambda: [K.text(str(2 + i) if big == 1 else str(14 + i * 7), px + math.sin(b) * .0465, yp - .0004, z + math.cos(b) * .0465, .0078 if big == 1 else .0062, ivory, rot=(math.pi / 2, 0, 0), extrude=.0002) for i, b in ((i, -2.7 + 5.4 * i / (12 if big == 1 else 9)) for i in range(13 if big == 1 else 10))])
[dial(px - .045 + i * .030, .190, .0090, yp, chrome, .012, 24, gap, None, False) for i in range(4)]; [label(s, px - .045 + i * .030, .1755, .0062, yp - .0002) for i, s in enumerate(('LIGA', 'TOM', 'LUZ', 'COR'))]
box(px - .062, px + .062, yp - .0004, yp + .001, .062, .166, cloth); small(lambda: [box(px - .062, px + .062, yp - .0058, yp + .0005, .0655 + i * .0098, .0655 + i * .0098 + .0052, black, .0014) for i in range(11)]); small(lambda: [box(x - .0015, x + .0015, yp - .0064, yp, .060, .168, chrome, .0007) for x in (px - .062, px + .062)])
label('Televéu', px, .418, .017, yp - .0010, chrome, .0008); small(lambda: box(px - .04, px + .04, yp - .0008, yp, .4055, .4065, chrome)); feet(W, D); yb = D / 2 - .075
loft([(rr(W - .030, H - .044, .008, 24, 0, H / 2 + .006), yb - .010), (rr(W - .030, H - .044, .008, 24, 0, H / 2 + .006), yb + .001), (rr(W - .036, H - .050, .008, 24, 0, H / 2 + .006), yb + .003)], brown, cap1=True); hump(.36, .30, .250, yb + .002, D / 2, brown, .19, .17, -.01); bvents(-.262, -.196, .09, .37, yb + .003, 22, brown); bvents(.196, .262, .20, .37, yb + .003, 14, brown); bvents(-.08, .08, .315, .372, yb + .0325, 6, brown); terminals(.225, yb + .003, .160); sticker(.228, .112, .066, .046, yb + .003); [screw(x, yb + .003, z, .0045, True) for x in (-.27, 0, .27) for z in (.040, .424)]; cordstub(-.225, yb + .003, .060); label_txt = None; grab('T0')

# ================================================================ T1: plástico, anos 80
sw, sh, sx, sz = .392, .306, -.080, .248; G = brown
loft([(rr(W - .010, H - .012, .016, 24, 0, H / 2 + .006), F + .000), (rr(W, H - .004, .020, 24, 0, H / 2 + .004), F + .007), (rr(W, H - .004, .020, 24, 0, H / 2 + .004), F + .085), (rr(W - .006, H - .010, .019, 24, 0, H / 2 + .004), F + .086), (rr(W - .006, H - .010, .019, 24, 0, H / 2 + .004), F + .090), (rr(W, H - .004, .020, 24, 0, H / 2 + .004), F + .091), (rr(W - .012, H - .014, .022, 24, 0, H / 2 + .002), D / 2 - .110), (rr(W - .030, H - .040, .024, 24, 0, H / 2 - .004), D / 2 - .100)], grey, cap1=True)
face(W - .010, H - .012, 0, H / 2 + .006, sw + .044, sh + .044, sx, sz, F - .0036, grey, .016, .046); bezel(sw, sh, sx, sz, F, [(.022, -.0022, .016), (.020, .0010, .015), (.010, .0050, .009), (.002, .0160, .001), (-.004, .0205, -.002)], mask); screen('T1', sw, sh, sx, sz, F + .0210, .015, .026); y1 = F - .0036; px = .214
loft([(rr(.120, .330, .008, 24, px, .250), y1 + .0005), (rr(.120, .330, .008, 24, px, .250), y1 - .0010), (rr(.116, .326, .007, 24, px, .250), y1 - .0016)], black, cap1=True); y2 = y1 - .0016
small(lambda: [(box(px - .044, px - .012, y2 - .0060, y2, .384 - i * .0205, .384 - i * .0205 + .0135, bak if i else red, .0022, 3), K.text(str(i + 1), px + .004, y2 - .0002, .391 - i * .0205, .0080, ivory, rot=(math.pi / 2, 0, 0), extrude=.0002), cyl(px + .026, y2 - .0014, .391 - i * .0205, .0024, .003, red if i == 2 else ivory, 'Y', 14, .0006)) for i in range(8)])
[dial(px - .030 + i * .030, .206, .0095, y2, grey, .010, 28, gap, None, False) for i in range(3)]; [label(s, px - .030 + i * .030, .1885, .0060, y2 - .0002) for i, s in enumerate(('SOM', 'LUZ', 'COR'))]; holes(px - .048, px + .048, .096, .178, y2, .0072, black)
box(-.274, .110, y1 - .0022, y1 + .001, .024, .072, grey, .0016); small(lambda: (box(-.110, -.050, y1 - .0040, y1, .0285, .0325, grey, .001), box(-.2745, .1105, y1 - .0004, y1 + .001, .0225, .0735, gap))); label('Vigília', -.225, .048, .017, y1 - .0024, chrome, .0006); label('20 · SÓLIDO', -.160, .0465, .0072, y1 - .0024); small(lambda: cyl(.085, y1 - .0032, .048, .0035, .004, red, 'Y', 16, .001))
feet(W, D); yb = D / 2 - .100; hump(.40, .32, .238, yb - .001, D / 2, grey, .17, .15, -.012); vents(-.20, .20, F + .16, F + .30, H - .0022, 14, gap, 'X', grey); bvents(-.270, -.212, .09, .35, yb, 20, grey); bvents(.212, .270, .20, .35, yb, 12, grey); terminals(.236, yb, .160); sticker(.236, .108, .062, .05, yb); [screw(x, yb, z, .0045, True) for x in (-.265, .265) for z in (.040, .412)]; cordstub(-.235, yb, .062); grab('T1')

# ================================================================ T2: monitor de estúdio, o que a ordem usa
sw, sh, sx, sz = .400, .300, 0, .272
loft([(rr(W, H - .010, .005, 24, 0, H / 2 + .005), F + .010), (rr(W, H - .010, .005, 24, 0, H / 2 + .005), D / 2 - .045), (rr(W - .006, H - .016, .005, 24, 0, H / 2 + .005), D / 2 - .042)], hammer, cap1=True)
face(W - .002, H - .012, 0, H / 2 + .005, sw + .034, sh + .034, sx, sz, F + .006, hammer, .004, .040); bezel(sw, sh, sx, sz, F, [(.017, .0074, .011), (.016, .0010, .010), (.011, .0002, .008), (.008, .0030, .006), (.001, .0190, .000), (-.004, .0230, -.002)], mask); screen('T2', sw, sh, sx, sz, F + .0235, .014, .024); y1 = F + .006
for s in (-1, 1): tube(spl([(s * .268, y1 + .002, .145), (s * .268, y1 - .022, .145), (s * .268, y1 - .034, .160), (s * .268, y1 - .034, .270), (s * .268, y1 - .034, .380), (s * .268, y1 - .022, .395), (s * .268, y1 + .002, .395)], 6), .0062, chrome, 16); small(lambda: [lathe([(.012, 0), (.012, .003), (.008, .005)], 24, steel, (s * .268, y1, z)) for z in (.145, .395)])
[dial(-.225 + i * .050, .070, .0115, y1, bak, .015, 30) for i in range(7)]; [(label(s, -.225 + i * .050, .043, .0066, y1 - .0002), ticks(-.225 + i * .050, .070, .0165, .0190, y1 - .0002, 11)) for i, s in enumerate(('BRILHO', 'CONTR.', 'FOCO', 'VERT.', 'HORIZ.', 'FASE', 'GANHO'))]
small(lambda: [(cyl(.150 + i * .030, y1 - .0015, .070, .0062, .005, steel, 'Y', 6), tube([(.150 + i * .030, y1 - .003, .070), (.150 + i * .030, y1 - .020, .078 if i % 2 else .062)], [.0022, .0034], chrome, 12), K.text(s, .150 + i * .030, y1 - .0002, .043, .0060, ivory, rot=(math.pi / 2, 0, 0), extrude=.0002)) for i, s in enumerate(('A', 'B', 'SINC'))]); small(lambda: lathe([(.0065, 0), (.0065, .003), (.0050, .006), (.0015, .0074)], 20, red, (.255, y1, .070)))
box(-.10, .10, y1 - .0006, y1 + .001, .436, .4475, label_); label('MONITOR DE SINAL', 0, .4417, .0082, y1 - .0008, gap); label('Sintonal', -.235, .4425, .012, y1 - .0004, chrome, .0006); [screw(x, y1, z) for x in (-.288, .288) for z in (.022, .225, .440)]; feet(W, D, bak, .010)
for s in (-1, 1): small(lambda: [box(min(s * (W / 2 - .001), s * (W / 2 + .0004)), max(s * (W / 2 - .001), s * (W / 2 + .0004)), -.12 + i * .020, -.12 + i * .020 + .008, .12 + (i % 2) * .0, .34, gap) for i in range(13)])
vents(-.21, .21, -.13, .11, H - .0002, 18, gap, 'X', hammer); yb = D / 2 - .042; hump(.30, .26, .262, yb - .001, D / 2, hammer, .16, .15); small(lambda: [(lathe([(.0095, 0), (.0095, .004), (.0060, .0045), (.0060, .012), (.0045, .012)], 24, steel, (-.18 + i * .045, yb + .0, .075), 'Y')) for i in range(0)]); small(lambda: [(cyl(-.20 + i * .045, yb + .005, .075, .0085, .010, chrome, 'Y', 24, .001), cyl(-.20 + i * .045, yb + .0102, .075, .0035, .002, gap, 'Y', 12)) for i in range(6)]); sticker(.225, .11, .07, .05, yb); cordstub(.12, yb, .07); [screw(x, yb, z, .0045, True) for x in (-.28, .28) for z in (.03, .43)]; grab('T2')

# ================================================================ T3: portátil creme, alça deitada
W, H, D = .400, .411, .350; F = -D / 2; sw, sh, sx, sz = .272, .216, -.034, .262
def body(m, W1, H1, r, back): loft([(rr(W1 - .016, H1 - .030, r, 24, 0, H1 / 2 - .004), F + .000), (rr(W1 - .004, H1 - .018, r + .006, 24, 0, H1 / 2 - .004), F + .006), (rr(W1, H1 - .014, r + .008, 24, 0, H1 / 2 - .004), F + .018), (rr(W1, H1 - .014, r + .008, 24, 0, H1 / 2 - .004), F + .100), (rr(W1 - .005, H1 - .019, r + .006, 24, 0, H1 / 2 - .004), F + .101), (rr(W1 - .005, H1 - .019, r + .006, 24, 0, H1 / 2 - .004), F + .104), (rr(W1, H1 - .014, r + .008, 24, 0, H1 / 2 - .004), F + .105), (rr(W1 - .016, H1 - .030, r + .012, 24, 0, H1 / 2 - .006), back - .030), (rr(W1 - .060, H1 - .080, r + .020, 24, 0, H1 / 2 - .010), back)], m, cap1=True)
body(cream, W, H, .034, D / 2 - .070); face(W - .016, H - .030, 0, H / 2 - .004, sw + .050, sh + .050, sx, sz, F - .0038, cream, .034, .052); bezel(sw, sh, sx, sz, F, [(.025, -.0024, .020), (.024, -.0062, .020), (.020, -.0068, .018), (.016, -.0040, .014)], chrome); bezel(sw, sh, sx, sz, F, [(.016, -.0040, .014), (.008, .0030, .007), (.001, .0130, .001), (-.004, .0170, -.002)], mask); screen('T3', sw, sh, sx, sz, F + .0175, .016, .030); y1 = F - .0038
dial(.156, .318, .0190, y1, brown, .020, 34, ivory); ticks(.156, .318, .0268, .0300, y1 - .0002, 12, brown); dial(.156, .254, .0125, y1, brown, .015, 26, ivory); dial(.156, .208, .0125, y1, brown, .015, 26, ivory); label('CANAL', .156, .283, .0062, y1 - .0002, brown); label('SOM', .156, .232, .0058, y1 - .0002, brown); label('LUZ', .156, .186, .0058, y1 - .0002, brown)
small(lambda: [box(-.166 + i * .0085, -.166 + i * .0085 + .0040, y1 - .0002, y1 + .0014, .046, .108, gap) for i in range(26)]); small(lambda: [box(-.168 + i * .0085, -.168 + i * .0085 + .0024, y1 - .0024, y1 + .0005, .044, .110, cream, .0009) for i in range(27)]); label('Televéu', .118, .092, .0145, y1 - .0004, gold, .0007); label('PORTÁTIL 12', .118, .070, .0062, y1 - .0002, brown); feet(W, D, bak, .012)
tube(spl([(-.135, .03, .396), (-.135, -.045, .3985), (-.115, -.062, .3985), (0, -.066, .3985), (.115, -.062, .3985), (.135, -.045, .3985), (.135, .03, .396)], 7), .0078, brown, 16); small(lambda: [lathe([(.013, -.007), (.013, .007)], 24, chrome, (s * .135 , .03, .394), 'X') for s in (-1, 1)])
yb = D / 2 - .070; hump(.250, .220, .235, yb - .012, D / 2, cream, .125, .115); bvents(-.150, -.122, .11, .30, yb - .004, 14, cream); bvents(.122, .150, .11, .30, yb - .004, 14, cream); sticker(.0, .092, .07, .040, yb); [screw(x, yb, z, .004, True) for x in (-.120, .120) for z in (.075, .330)]; cordstub(-.12, yb, .070); grab('T3')

# ================================================================ T4: cubo preto, anos 90
sw, sh, sx, sz = .318, .244, 0, .258
body(black, W, H, .016, D / 2 - .080); face(W - .016, H - .030, 0, H / 2 - .004, sw + .030, sh + .030, sx, sz, F - .0036, black, .016, .034); bezel(sw, sh, sx, sz, F, [(.015, -.0022, .010), (.010, .0020, .008), (.001, .0130, .001), (-.004, .0170, -.002)], mask); screen('T4', sw, sh, sx, sz, F + .0175, .012, .020); y1 = F - .0036
loft([(rr(.350, .066, .010, 24, 0, .068), y1 + .0004), (rr(.350, .066, .010, 24, 0, .068), y1 - .0014), (rr(.346, .062, .009, 24, 0, .068), y1 - .0022)], black, cap1=True); y2 = y1 - .0022; small(lambda: [box(x + i * .0062, x + i * .0062 + .0030, y2 - .0002, y2 + .001, .046, .090, gap) for x in (-.164, .096) for i in range(12)]); small(lambda: [box(x - .0014 + i * .0062, x - .0014 + i * .0062 + .0028, y2 - .0016, y2 + .0005, .044, .092, black, .0008) for x in (-.1645, .0955) for i in range(13)])
small(lambda: [(box(-.062 + i * .026, -.062 + i * .026 + .018, y2 - .0034, y2, .064, .073, grey if i < 4 else red, .0016, 3), K.text(s, -.053 + i * .026, y2 - .0002, .056, .0052, ivory, rot=(math.pi / 2, 0, 0), extrude=.0002)) for i, s in enumerate(('CH-', 'CH+', 'V-', 'V+', 'I/O'))]); label('Vigília', 0, .0865, .0095, y2 - .0003, chrome, .0005); small(lambda: cyl(.082, y2 - .0012, .068, .0024, .003, red, 'Y', 14, .0006)); feet(W, D, bak, .012)
yb = D / 2 - .080; hump(.270, .236, .238, yb - .012, D / 2, black, .12, .11); vents(-.13, .13, -.05, .055, H - .0135, 11, gap, 'X', black); bvents(-.150, -.126, .10, .30, yb - .004, 14, black); bvents(.126, .150, .10, .30, yb - .004, 14, black); sticker(.0, .090, .08, .040, yb); [screw(x, yb, z, .004, True) for x in (-.120, .120) for z in (.075, .330)]; cordstub(.12, yb, .070); grab('T4')

# ================================================================ T5: cinescópio nu num caixilho de aço, com a bobina e o pescoço à mostra
sw, sh, sx, sz = .330, .262, 0, .198; n = 24
box(-.175, .175, F + .02, D / 2 - .03, .0, .012, steel, .0016); [box(min(s * .188, s * .174), max(s * .188, s * .174), F + .030, F + .046, .0, .350, steel, .001) for s in (-1, 1)]; box(-.188, .188, F + .030, F + .046, .338, .350, steel, .001)
loft([(rr(sw + .004, sh + .004, .034, n, 0, sz), F + .0195), (rr(sw + .016, sh + .016, .040, n, 0, sz), F + .0230), (rr(sw + .018, sh + .018, .040, n, 0, sz), F + .036)], glassb); loft([(rr(sw + .020, sh + .020, .041, n, 0, sz), F + .034), (rr(sw + .024, sh + .024, .043, n, 0, sz), F + .035), (rr(sw + .024, sh + .024, .043, n, 0, sz), F + .052), (rr(sw + .018, sh + .018, .040, n, 0, sz), F + .053)], steel); screen('T5', sw, sh, sx, sz, F + .0195, .017, .032)
fun = [(1, .052, .040), (.96, .080, .040), (.84, .115, .045), (.66, .150, .05), (.45, .180, .05), (.27, .203, .04), (.17, .218, .027)]; loft([(rr((sw + .017) * k, (sh + .017) * k, min(r, (sh * k) / 2), n, 0, sz), F + y) for k, y, r in fun], dag)
lathe([(.031, -.216), (.024, -.232), (.0148, -.246), (.0145, -.330), (.0132, -.336)], 40, glassb, (0, F, sz)); lathe([(.052, -.196), (.056, -.200), (.050, -.226), (.036, -.246), (.022, -.252)], 48, bak, (0, F, sz)); small(lambda: [tube([(math.cos(a) * r0, F + y0, sz + math.sin(a) * r0) for a, r0, y0 in ((k / 40 * 6.2832, .0555 - .0125 * j / 9, .2015 + .0045 * j) for k in range(41))], .0017, copper, 8) for j in range(10)]); small(lambda: lathe([(.0165, -.268), (.0175, -.270), (.0175, -.284), (.0165, -.286)], 32, steel, (0, F, sz))); lathe([(.0170, -.326), (.0205, -.328), (.0205, -.344), (.006, -.346)], 28, bak, (0, F, sz)); box(-.042, .042, F + .3315, F + .3345, sz - .040, sz + .032, M('BoardPlanInk', (.20, .13, .045), .5), .0005)
small(lambda: [cyl(q.uniform(-.034, .034), F + .3370, sz + q.uniform(-.034, .026), .0035, .008, q.choice([bak, ivory, copper]), 'Y', 10, .0006) for _ in range(12)]); [tube(spl([(x0, F + .338, sz - .036), (x0 * 1.4, F + .345, sz - .080), (x1, F + .300, sz - .150), (x1 * 1.2, F + .24, .030), (x1, F + .16, .016)], 8), .0022, m, 8) for x0, x1, m in ((-.026, -.09, wires[0]), (-.010, -.03, wires[1]), (.008, .05, wires[2]), (.026, .10, wires[0]))]; tube(spl([(.09, F + .108, sz + .115), (.115, F + .130, sz + .140), (.150, F + .19, sz + .05), (.135, F + .25, .10), (.10, F + .27, .035)], 9), .0034, wires[0], 10); small(lambda: lathe([(.017, -.004), (.016, .004), (.006, .010)], 28, bak, (.09, F + .108, sz + .108), 'Z'))
box(.055, .150, F + .19, F + .285, .012, .070, M('TransfPaint', (.05, .055, .06), .5, .3, dirt=.6, wear=.4), .003); small(lambda: [box(.050, .155, F + .195 + i * .0085, F + .195 + i * .0085 + .003, .016, .066, steel) for i in range(10)]); small(lambda: [cyl(-.12 + i * .035, F + .245, .034, .012, .044, q.choice([bak, brown, steel]), 'Z', 26, .002) for i in range(4)]); [screw(s * .181, F + .030, z) for s in (-1, 1) for z in (.03, .32)]; grab('T5')

# ================================================================ atlas, relevo e as três distâncias
def load(p): im = bpy.data.images.load(p, check_existing=False); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def save(n, a): h, w = a.shape[:2]; im = bpy.data.images.new(n, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); im.filepath_raw = f'{OUT}/{n}.png'; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
for g, names in enumerate((('T0', 'T3'), ('T1', 'T4'), ('T2', 'T5'))):
    ob = [MODS[n] for n in names]; ob[1].location = (3, 0, 0); others = [o for o in list(MODS.values()) + list(GL.values()) if o not in ob]; [setattr(o, 'hide_render', True) for o in others]; bpy.context.view_layer.update(); K.unwrap(ob, .0022)
    if os.environ.get("NOBAKE"): ob[1].location = (0, 0, 0); [setattr(o, "hide_render", False) for o in others]; continue
    bpy.context.scene.render.bake.margin = max(2, int(PX * .0010)); tmp = f'{OUT}/_bake{g}'; K.bake_all(ob, tmp, PX)
    sc = bpy.context.scene; sc.cycles.samples = 24; mats = {m for o in ob for m in o.data.materials}; ai = bpy.data.images.new('ao', PX // 2, PX // 2); ai.colorspace_settings.name = 'Non-Color'
    sc.world = sc.world or bpy.data.worlds.new('w'); sc.world.light_settings.distance = .10
    for m in mats: tn = m.node_tree.nodes.get('__bake'); tn.image = ai; m.node_tree.nodes.active = tn
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in ob]; bpy.context.view_layer.objects.active = ob[0]; bpy.ops.object.bake(type='AO'); ai.filepath_raw = f'{tmp}/ao.png'; ai.file_format = 'PNG'; ai.save(); [setattr(o, 'hide_render', False) for o in others]
    b = load(f'{tmp}/base_color.png'); b[..., 3] = 1; save(f'RitualTv{g}_Base', b); save(f'RitualTv{g}_Normal', load(f'{tmp}/normal.png')); r, me, ao = (load(f'{tmp}/{n}.png') for n in ('roughness', 'metallic', 'ao')); k = np.ones_like(ao); k[..., 0] = me[::2, ::2, 0]; k[..., 1] = ao[..., 0]; k[..., 2] = 0; k[..., 3] = 1 - np.clip(r[::2, ::2, 0], .05, 1); save(f'RitualTv{g}_Mask', k); ob[1].location = (0, 0, 0); print('atlas', g, names)
K.collapse_materials(list(MODS.values()), 'TvBody'); out = []
for n, o in MODS.items():   # Glow: quanto a tela alcança cada pedaço da moldura (RitualProp.shader acende por ali)
    w, h, cx, cz, y = RECT[n]; me = o.data; base = me.uv_layers.active.name; gl = me.uv_layers.new(name='Glow'); co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); vi = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); nn = np.empty(len(me.polygons) * 3, np.float32); me.polygons.foreach_get('normal', nn); nn = nn.reshape(-1, 3); lt = np.empty(len(me.polygons), int); me.polygons.foreach_get('loop_total', lt); N = np.repeat(nn, lt, 0)
    p = co[vi]; X, Z = p[:, 0] - cx, p[:, 2] - cz; ox, oz = np.maximum(np.abs(X) - w / 2 + .02, 0) * np.sign(X), np.maximum(np.abs(Z) - h / 2 + .02, 0) * np.sign(Z); l = np.hypot(ox, oz) + 1e-5; d = np.maximum(l - .02, 0); face = np.clip(-(N[:, 0] * ox + N[:, 2] * oz) / l, 0, 1) + .10 * np.clip(-N[:, 1], 0, 1); g = np.clip(face * np.exp(-d / .012), 0, 1) * (p[:, 1] < y + .012) * (l > .004); uv = np.zeros((len(g), 2), np.float32); uv[:, 0] = g; gl.data.foreach_set('uv', uv.ravel()); me.uv_layers[base].active = True; print(n, 'clarão', round(float(g.max()), 2))
def tri(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def lod(n, suf, drop, body_t, glass_ratio):
    o = MODS[n].copy(); o.data = MODS[n].data.copy(); bpy.context.collection.objects.link(o); g = GL[n].copy(); g.data = GL[n].data.copy(); bpy.context.collection.objects.link(g); bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True)
    if drop: bm = bmesh.new(); bm.from_mesh(o.data); l = bm.faces.layers.int.get('small'); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[l]], context='FACES'); bm.to_mesh(o.data); bm.free()
    if body_t and tri(o) > body_t: d = o.modifiers.new('d', 'DECIMATE'); d.ratio = body_t / tri(o); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
    if glass_ratio < 1: bpy.context.view_layer.objects.active = g; d = g.modifiers.new('d', 'DECIMATE'); d.ratio = glass_ratio; bpy.ops.object.modifier_apply(modifier='d')
    bpy.context.view_layer.objects.active = o; g.select_set(True); bpy.ops.object.join(); o.name = o.data.name = n + suf; [o.data.attributes.remove(a) for a in list(o.data.attributes) if a.name == 'small']; out.append(o); return o
for n in MODS: a = [lod(n, s, *v) for s, v in (('_L0', (False, 0, 1)), ('_L1', (False, 5200, .22)), ('_L2', (True, 900, .035)))]; print(n, [tri(o) for o in a])
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in out]; bpy.context.view_layer.objects.active = out[0]; bpy.ops.export_scene.fbx(filepath=f'{OUT}/RitualTvs.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True)
if PREV:
    for o in list(MODS.values()) + list(GL.values()): o.hide_render = True
    sc = bpy.context.scene; mm = []
    for g in range(3):
        m = bpy.data.materials.new(f'pv{g}'); m.use_nodes = True; nt = m.node_tree; p = [x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'][0]
        def tx(f, cs, g=g, nt=nt): t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{OUT}/_bake{g}/{f}.png', check_existing=False); t.image.colorspace_settings.name = cs; return t.outputs[0]
        nt.links.new(tx('base_color', 'sRGB'), p.inputs['Base Color']); nt.links.new(tx('roughness', 'Non-Color'), p.inputs['Roughness']); nt.links.new(tx('metallic', 'Non-Color'), p.inputs['Metallic']); nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tx('normal', 'Non-Color'), nm.inputs['Color']); nt.links.new(nm.outputs[0], p.inputs['Normal']); mm.append(m)
    gm = bpy.data.materials['WakeTvScreen']; gm.use_nodes = True; p = [x for x in gm.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'][0]; p.inputs['Base Color'].default_value = (.012, .014, .014, 1); p.inputs['Roughness'].default_value = .06
    for o in out: o.hide_render = True
    G = {'T0': 0, 'T3': 0, 'T1': 1, 'T4': 1, 'T2': 2, 'T5': 2}
    for i, n in enumerate(('T0', 'T1', 'T2', 'T3', 'T4', 'T5')):
        for back in (0, 1):
            o = bpy.data.objects[n + '_L0'].copy(); o.data = o.data.copy(); o.data.materials[0] = mm[G[n]]; o.hide_render = False; bpy.context.collection.objects.link(o); o.location = ((i % 3) * .78 - .78, 0, (1 - i // 3) * .60 + (1 - back) * 1.3); o.rotation_euler = (0, 0, math.radians(28 if not back else 205))
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50; cam.location = (0, -5.6, 1.45); cam.rotation_euler = (math.radians(89), 0, 0)
    for loc, e, c, s in (((-2.6, -3.2, 3.4), 150, (.80, .90, 1), 1.2), ((3.2, -2.4, 1.0), 70, (1, .78, .55), .8), ((0, -4, .2), 20, (1, 1, 1), 2)): l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA')); l.data.energy = e; l.data.size = s; l.data.color = c; l.location = loc; sc.collection.objects.link(l); t = l.constraints.new('TRACK_TO'); e_ = bpy.data.objects.get('alvo') or bpy.data.objects.new('alvo', None); e_.location = (0, 0, 1.2); e_.name in sc.collection.objects or sc.collection.objects.link(e_); t.target = e_; t.track_axis = 'TRACK_NEGATIVE_Z'; t.up_axis = 'UP_Y'
    sc.cycles.samples = 48; sc.cycles.max_bounces = 4; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 2000, 2000; sc.view_settings.view_transform = 'AgX'; sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print('PRONTO')
