"""O equipamento da ordem na sala do ritual (2026-12-24): tecnomancia analógica. Tudo por script, 0 créditos.
Uso: blender -b --factory-startup -P build_ritual_tech.py -- <saida.fbx> <pasta das texturas> <marca.png do Receptor> [previa.png]      (PX=1024 rápido)
Racks de 19": frente em -Y, chão em z=0, 0,60 x 0,52 x 1,98 m. Módulos assados uma vez e repetidos nos dois racks (mesma UV).
Materiais no FBX: TechBaked0..2 (três atlas) + TechValve, TechScope, TechMeter, TechPilot (shader TheDelivery/RitualDial, UV 0-1)."""
import bpy, bmesh, sys, os, math, random
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import realistic_kit as K
A = sys.argv[sys.argv.index('--') + 1:]; FBX, TEX, MARK = A[:3]; PREV = A[3] if len(A) > 3 else None; PX = int(os.environ.get('PX', 4096)); q = random.Random(4); K.reset_scene(); K.WEAR_R = .0034; K.AO_D = .05; box = K.box
def cyl(x, y, z, r, depth, mat, axis='Z', verts=16, bevel=0.0): return K.cyl(x, y, z, r, depth, mat, axis, verts if verts <= 6 else max(28, verts * 2), bevel)   # alta definição: nada de botão facetado
_prof = K._photo_profile
def prof_(*a): p = _prof(*a); return p and dict(p, moss=0.0, scale=p['scale'] * 2.4 if not isinstance(p['scale'], tuple) else p['scale'], bump_d=min(p['bump_d'], .0012), bump_s=p['bump_s'] * .5)
K._photo_profile = prof_
if os.environ.get('GPU'): pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in pr.devices]; bpy.context.scene.cycles.device = 'GPU'
M = K.material
paint = M('RackPaintGreen', (.080, .102, .088), .50, .0, dirt=.55, wear=.55, wear_color=(.30, .30, .29), ground_dirt=.30, streaks=.25); black = M('RackPaintBlack', (.022, .022, .024), .46, 0, dirt=.35, wear=.5, wear_color=(.26, .26, .26)); alu = M('RackPaintAlu', (.30, .30, .285), .40, .80, dirt=.6, wear=.2, streaks=.3); steel = M('RackPaintSteel', (.24, .24, .235), .38, .90, dirt=.5, wear=.3, wear_color=(.42, .42, .40))
bak = M('RackBakelite', (.018, .014, .012), .30, 0, dirt=.3, wear=.2, wear_color=(.10, .07, .05)); ivory = M('RackIvoryKnob', (.50, .43, .30), .42, 0, dirt=.5); copper = M('RackCopper', (.56, .22, .10), .32, 1, dirt=.5); cer = M('RackCeramicBrown', (.16, .060, .028), .16, 0, dirt=.35); white = M('RackCeramicWhite', (.62, .60, .55), .22, 0, dirt=.45); tape = M('RackTapeOil', (.035, .018, .011), .24, 0); ink = M('RackInkFade', (.50, .47, .38), .7, 0); inkd = M('RackInkGap', (.012, .012, .012), .8, 0); horn = M('HornPaint', (.20, .205, .19), .55, 0, dirt=.6, wear=.6, wear_color=(.20, .11, .07), rust=.12, streaks=.5); cords = [M('RackCordRubberRed', (.16, .012, .010), .55, 0), M('RackCordRubberBlk', (.012, .012, .013), .55, 0), M('RackCordRubberYel', (.32, .20, .03), .55, 0)]
GLOW = {}
def glow(n): GLOW.setdefault(n, bpy.data.materials.new(n)); return GLOW[n]
MODS = {}; EM = {}
def grab(name, glow_=False):   # tudo o que foi criado desde a última vez vira um objeto
    objs = [o for o in K.PARTS]; K.PARTS.clear(); base = [o for o in objs if o.data.materials[0].name not in GLOW]; em = [o for o in objs if o.data.materials[0].name in GLOW]
    for lst, d in ((base, MODS), (em, EM)):
        if not lst: continue
        o = K.orient(K.join(lst, name + ('_em' if d is EM else ''))); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38)); w = o.modifiers.new('w', 'WEIGHTED_NORMAL'); w.keep_sharp = True; bpy.ops.object.modifier_apply(modifier='w'); d[name] = o
def mesh(name, verts, faces, uvs, m):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); u = me.uv_layers.new(name='UVMap')
    if uvs: [setattr(u.data[l], 'uv', uvs[me.loops[l].vertex_index]) for l in range(len(me.loops))]
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return K._finish(ob, m)
def lathe(prof, n, m, at=(0, 0, 0), axis='Z'):
    n = n if n <= 6 else max(24, n * 2)
    v, f, uv = [], [], []; H = len(prof); z0, z1 = prof[0][1], prof[-1][1]
    for j, (r, z) in enumerate(prof):
        for i in range(n + 1):
            a = i / n * 2 * math.pi; p = (r * math.cos(a), r * math.sin(a), z); p = p if axis == 'Z' else (p[0], -p[2], p[1]); v.append(tuple(p[k] + at[k] for k in range(3))); uv.append((i / n, (z - z0) / ((z1 - z0) or 1)))
    for j in range(H - 1):
        for i in range(n): a = j * (n + 1) + i; f.append((a, a + 1, a + n + 2, a + n + 1))
    return mesh('l', v, f, uv, m)
def tube(p, r, m, n=8):
    v, f = [], []; up = np.array((.3, .2, 1.)); p = [np.array(x, float) for x in p]
    for i, c in enumerate(p):
        d = p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)]; d /= np.linalg.norm(d) + 1e-9; s = np.cross(d, up); s /= np.linalg.norm(s) + 1e-9; t = np.cross(s, d); rr = r[i] if isinstance(r, (list, tuple)) else r; v += [tuple(c + (s * math.cos(a) + t * math.sin(a)) * rr) for a in [k / n * 2 * math.pi for k in range(n)]]
    for i in range(len(p) - 1):
        for k in range(n): a = i * n + k; b = i * n + (k + 1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(range(n))[::-1]); f.append(tuple(range(len(v) - n, len(v)))); return mesh('t', v, f, None, m)
def quad(x, z, w, h, y, m): return mesh('q', [(x - w / 2, y, z - h / 2), (x + w / 2, y, z - h / 2), (x + w / 2, y, z + h / 2), (x - w / 2, y, z + h / 2)], [(0, 1, 2, 3)], [(0, 0), (1, 0), (1, 1), (0, 1)], m)
def label(s, x, z, size, m=None, align='CENTER'): return K.text(s, x, -.0016, z, size, m or ink, rot=(math.pi / 2, 0, 0), extrude=.0002, align=align)
def screws(h):
    for x in (-.224, .224):
        for z in (.022, h - .022): cyl(x, -.003, z, .0065, .006, steel, 'Y', 12, .001); box(x - .005, x + .005, -.0066, -.0058, z - .0008, z + .0008, inkd)
def plate(h, m, holes=()): box(-.241, .241, 0, .006, .002, h - .002, m, .0012); screws(h)
def knob(x, z, r=.016, m=bak, turn=None):
    a = q.uniform(-2.2, 2.2) if turn is None else turn; cyl(x, -.003, z, r * 1.35, .005, m, 'Y', 28, .001); cyl(x, -.016, z, r, .024, m, 'Y', 20, .002); s, c = math.sin(a), math.cos(a); tube([(x + s * r * .25, -.0285, z + c * r * .25), (x + s * r * .92, -.0285, z + c * r * .92)], .0011, ivory, 4)
    for k in range(11): b = -2.4 + 4.8 * k / 10; tube([(x + math.sin(b) * r * 1.6, -.0008, z + math.cos(b) * r * 1.6), (x + math.sin(b) * r * 1.85, -.0008, z + math.cos(b) * r * 1.85)], .0006, ink, 4)
def lamp(x, z, r=.007): cyl(x, -.004, z, r * 1.5, .008, steel, 'Y', 16, .001); lathe([(r, 0), (r, .006), (r * .8, .010), (r * .4, .0122), (.0002, .013)], 14, glow('TechPilot'), (x, -.007, z), 'Y')
def toggle(x, z, up=True): cyl(x, -.003, z, .0085, .006, steel, 'Y', 6); tube([(x, -.004, z), (x, -.026, z + (.012 if up else -.012))], [.0028, .0042], steel, 10)

# ------------------------------------------------ módulos (frente em y = 0, base em z = 0)
h = .30; plate(h, black)   # fonte
for i in range(9): z = .075 + i * .0165; box(-.19, .06, -.007, .001, z, z + .0065, black, .002); box(-.188, .058, -.0012, .0002, z - .0062, z - .0004, inkd)
label('FONTE  +300 V', -.19, .245, .017, align='LEFT'); label('ALTA TENSÃO', .135, .205, .013); toggle(.105, .165); toggle(.165, .165, False); [lathe([(.0002, .020), (.010, .020), (.0115, .018), (.0115, .002), (.014, .0), (.014, -.001)][::-1], 16, bak, (x, -.001, .095), 'Y') for x in (.095, .135, .175)]; label('FUSÍVEIS', .135, .062, .010); lamp(.135, .235, .009); tube([(-.21, -.004, .262), (-.21, -.040, .262), (-.21, -.040, .038), (-.21, -.004, .038)], .006, steel, 10); grab('Fonte')

h = .46; plate(h, alu)   # gravador de rolo
for x in (-.118, .118): cyl(x, -.004, .300, .030, .010, steel, 'Y', 32, .002); cyl(x, -.022, .300, .0045, .050, steel, 'Y', 12)
box(-.085, .085, -.040, 0, .098, .160, black, .006); [cyl(x, -.030, .184, .011, .046, steel, 'Y', 20, .002) for x in (-.105, .105)]; [cyl(x, -.024, .150, .007, .046, steel, 'Y', 16, .001) for x in (-.150, .150)]; box(-.060, -.030, -.044, -.038, .110, .150, steel, .002); box(-.015, .015, -.044, -.038, .110, .150, steel, .002); box(.030, .060, -.044, -.038, .110, .150, steel, .002)
def ribbon(p, w=.0063): v = []; [v.extend([(x, -.036 - w / 2 + .010, z), (x, -.036 + w / 2 + .010, z)]) for x, z in p]; return mesh('r', v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(p) - 1)] + [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(len(p) - 1)], None, tape)
ribbon([(-.196, .270), (-.158, .150), (-.150, .1425), (-.140, .146), (-.112, .176), (-.095, .164), (.095, .164), (.112, .176), (.140, .146), (.150, .1425), (.158, .150), (.196, .270)])
for i, (x, s) in enumerate(((-.17, 'GRAVA'), (-.085, 'VOLTA'), (0, 'PARA'), (.085, 'TOCA'), (.17, 'AVANÇA'))): box(x - .026, x + .026, -.016, 0, .036, .060, ivory if i != 0 else cords[0], .003); label(s, x, .023, .0085, inkd)
label('FITA MAGNÉTICA  19 cm/s', 0, .438, .013, inkd); lamp(-.20, .100); grab('Gravador')

h = .36   # gaveta das válvulas: aberta, com grade de barras
for a in ((-.241, .241, 0, .006, .002, .040), (-.241, .241, 0, .006, .320, .358), (-.241, -.205, 0, .006, .040, .320), (.205, .241, 0, .006, .040, .320)): box(*a, paint, .0012)
box(-.206, .206, .004, .30, .034, .042, steel); box(-.206, .206, .29, .30, .04, .32, black); box(-.206, .206, .004, .30, .318, .324, black); box(-.210, -.204, .004, .30, .04, .32, black); box(.204, .210, .004, .30, .04, .32, black); screws(h); label('VÁLVULAS DE SAÍDA', 0, .339, .012); label('NÃO DESLIGAR', 0, .021, .013)
VX = [(-.158, .075, 1.0), (-.082, .095, 1.12), (0, .070, 1.22), (.082, .095, 1.12), (.158, .075, 1.0)]
for x, y, s in VX:
    lathe([(.0002, .042), (.026 * s, .042), (.026 * s, .066), (.022 * s, .070)][::1], 20, bak, (x, y, 0)); z = .068
    lathe([(.020 * s, z), (.026 * s, z + .012 * s), (.0275 * s, z + .05 * s), (.0275 * s, z + .100 * s), (.025 * s, z + .122 * s), (.018 * s, z + .138 * s), (.0085 * s, z + .146 * s), (.0002, z + .147 * s)], 26, glow('TechValve'), (x, y, 0)); lathe([(.0085, z + .144 * s), (.0085, z + .160 * s), (.0002, z + .161 * s)], 14, steel, (x, y, 0))
cyl(-.10, .215, .115, .040, .14, cer, 'Z', 24, .004); box(.03, .16, .17, .28, .042, .190, black, .006)
for z in (.095, .15, .205, .26): tube([(-.206, -.004, z), (.206, -.004, z)], .0032, steel, 8)
grab('Valvulas')

h = .34; plate(h, paint)   # osciloscópio
lathe([(.112, 0), (.112, .012), (.104, .020), (.096, .020), (.092, .006), (.092, -.003)], 48, black, (-.095, 0, .185), 'Y'); d = [(0, 0)] + [(math.cos(i / 40 * 2 * math.pi), math.sin(i / 40 * 2 * math.pi)) for i in range(40)]; mesh('s', [(-.095 + a * .0935, -.0045 - .004 * (1 - math.hypot(a, b)), .185 + b * .0935) for a, b in d], [(0, 1 + i, 1 + (i + 1) % 40) for i in range(40)], [(a * .5 + .5, b * .5 + .5) for a, b in d], glow('TechScope'))
for i, (x, z, s) in enumerate(((.075, .275, 'BRILHO'), (.160, .275, 'FOCO'), (.075, .195, 'VARREDURA'), (.160, .195, 'GANHO'), (.075, .115, 'SINCRONIA'), (.160, .115, 'SINTONIA'))): knob(x, z, .0165 if i < 4 else .022); label(s, x, z - .040, .0085)
label('SINAL', -.095, .318, .014); [(cyl(x, -.006, .038, .010, .014, copper, 'Y', 16, .001), cyl(x, -.014, .038, .0045, .010, inkd, 'Y', 10)) for x in (-.18, -.13, -.06, -.01)]; label('ENTRADA', -.155, .060, .0085); label('TERRA', -.035, .060, .0085); lamp(.205, .038); grab('Osciloscopio')

h = .22; plate(h, black)   # ponteiros
for x, s in ((-.15, 'PORTADORA'), (0, 'SINAL'), (.15, 'RETORNO')): box(x - .062, x + .062, -.014, 0, .080, .184, bak, .006); quad(x, .137, .104, .078, -.0146, glow('TechMeter')); label(s, x, .066, .0095); knob(x, .034, .012)
label('PRESENÇA', 0, .202, .011); grab('Ponteiros')

h = .16; plate(h, alu)   # painel de ligação, com os cabinhos
jk = [(-.198 + i * .036, z) for z in (.108, .062) for i in range(12)]; [(cyl(x, -.003, z, .0095, .006, steel, 'Y', 14, .001), cyl(x, -.0062, z, .005, .001, inkd, 'Y', 10)) for x, z in jk]
for i, (a, b) in enumerate(((0, 17), (3, 13), (5, 22), (8, 19), (10, 14), (2, 20), (7, 23))):
    a, b = jk[a], jk[b]; sg = .07 + .05 * q.random(); of = .060 + .05 * q.random(); pt = []
    for k in range(21): t = k / 20; e = math.sin(math.pi * t); pt.append((a[0] + (b[0] - a[0]) * t, -.014 - of * min(1, e * 1.5), a[1] + (b[1] - a[1]) * t - sg * e))
    m = cords[i % 3]; tube([(a[0], -.004, a[1])] + pt + [(b[0], -.004, b[1])], .0034, m, 8); [cyl(p[0], -.016, p[1], .0062, .024, bak if i % 2 else m, 'Y', 12, .001) for p in (a, b)]
label('LIGAÇÃO', 0, .142, .010, inkd); grab('Ligacao')

W, D, Z = .30, .52, 1.98   # o armário
for x in (-1, 1):
    for y in (0, D): box(min(x * W, x * (W - .034)), max(x * W, x * (W - .034)), y + (.0 if y == 0 else -.034), y + (.034 if y == 0 else 0), .076, Z - .036, steel, .003)
    box(min(x * (W - .003), x * (W - .012)), max(x * (W - .003), x * (W - .012)), .03, D - .03, .06, Z - .03, paint, .002); [cyl(x * (W - .017), .007, .08 + i * .0445, .0032, .002, inkd, 'Y', 6) for i in range(42)]
box(-W, W, 0, D, Z - .035, Z, paint, .006); box(-W, W, 0, D, .03, .075, paint, .006); box(-W + .01, W - .01, D - .02, D - .014, .06, Z - .03, black); [cyl(x, y, .015, .022, .03, bak, 'Z', 14, .003) for x in (-.25, .25) for y in (.05, .47)]
[box(-.2 + i * .05, -.17 + i * .05, .1, .42, Z - .0005, Z + .0012, inkd) for i in range(9)]; [tube([(x, .10, Z), (x, .10, Z + .035), (x, .42, Z + .035), (x, .42, Z)], .007, steel, 8) for x in (-.23, .23)]; grab('Armario')

R = .113   # o rolo: duas abas de alumínio com três janelas e a fita no meio; gira em Y
def flange(y):
    v, f = [], []; ro, ri = [.0215, .034, .098, R], None; n = 60
    for r in ro: v += [(r * math.cos(i / n * 2 * math.pi), y, r * math.sin(i / n * 2 * math.pi)) for i in range(n)]
    for j in range(3):
        for i in range(n):
            if j == 1 and (i % 20) < 14: continue
            a, b = j * n + i, j * n + (i + 1) % n; f.append((a, b, b + n, a + n))
    o = mesh('f', v, f, None, alu); bpy.context.view_layer.objects.active = o; md = o.modifiers.new('s', 'SOLIDIFY'); md.thickness = .0014; md.offset = 0; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.modifier_apply(modifier='s')
flange(-.0055); flange(.0055); lathe([(.0215, -.004), (.084, -.004), (.084, .004), (.0215, .004)], 48, tape, (0, 0, 0), 'Y'); lathe([(.0050, -.007), (.0215, -.007), (.0215, .007), (.0050, .007)], 30, bak, (0, 0, 0), 'Y'); grab('Rolo')

# ------------------------------------------------ antena em V (os chifres do Receptor), espinha de peixe, corneta, terminal
lathe([(.055, 0), (.055, .010), (.046, .026), (.024, .036), (.0002, .038)], 24, bak)
for s in (-1, 1):
    d = np.array((s * math.sin(.33), 0, math.cos(.33))); o = np.array((s * .016, 0, .030)); f = lambda t: tuple(o + d * t); lathe([(.0002, -.012), (.009, -.008), (.012, 0), (.009, .008), (.0002, .012)], 12, steel, tuple(o)); [tube([f(a), f(b)], r, steel, 7) for a, b, r in ((0, .24, .0070), (.23, .46, .0056), (.45, .67, .0043), (.66, .86, .0031))]; [lathe([(.0002, -.011), (.008, -.007), (.0105, 0), (.008, .007), (.0002, .011)], 10, steel, f(.868))]
grab('Antena_V')
tube([(0, 0, 0), (0, 0, .95)], .013, steel, 9); tube([(-.62, 0, .90), (.62, 0, .90)], .011, steel, 8)
for i in range(8): x = -.58 + i * .166; w = .46 - .035 * i; tube([(x, -w, .915), (x, w, .915)], .0062, alu, 7); box(x - .012, x + .012, -.012, .012, .898, .924, bak, .002)
box(-.04, .04, -.02, .02, .86, .935, bak, .004); grab('Antena_F')
prof = [(.030 + .185 * (t ** 2.6) + .035 * t, .02 + .30 * t) for t in [i / 15 for i in range(16)]]; lathe(prof + [(.256, .322), (.258, .327), (.252, .330), (.246, .325)] + [(r - .006, z + .003) for r, z in prof[::-1]] + [(.0002, .024)], 44, horn, (0, 0, 0), 'Y'); lathe([(.0002, .235), (.030, .235), (.052, .20), (.056, .12), (.050, .05)], 28, horn, (0, 0, 0), 'Y')
lathe([(.0002, -.115), (.055, -.115), (.062, -.108), (.062, -.02), (.050, .0), (.034, .022)], 28, horn, (0, 0, 0), 'Y'); [box(min(s * .068, s * .062), max(s * .068, s * .062), .02, .20, -.018, .018, steel, .002) for s in (-1, 1)]; box(-.068, .068, .194, .202, -.018, .018, steel, .002); box(-.05, .05, .20, .212, -.075, .075, steel, .004); grab('Corneta')
box(-.085, .085, -.085, .085, 0, .010, steel, .003); [cyl(x, y, .013, .009, .010, steel, 'Z', 6) for x in (-.065, .065) for y in (-.065, .065)]; pr = [(.040, .010)]
for i in range(4): z = .016 + i * .024; pr += [(.030, z), (.048, z + .006), (.050, z + .010), (.030, z + .017)]
lathe(pr + [(.024, .118), (.0002, .119)], 32, white); cyl(0, 0, .135, .0085, .045, copper, 'Z', 14); cyl(0, 0, .126, .017, .009, copper, 'Z', 6, .001); cyl(0, 0, .147, .015, .008, copper, 'Z', 6, .001)
for a in (.5, 1.5, 2.6, 3.7, 4.7, 5.7): lathe([(.0095, 0), (.017, 0), (.017, .0026), (.0095, .0026)], 16, copper, (0, 0, .131 + a * .0016)); tube([(math.cos(a) * .015, math.sin(a) * .015, .134), (math.cos(a) * .040, math.sin(a) * .040, .132), (math.cos(a) * .060, math.sin(a) * .060, .118)], [.004, .0055, .0075], copper, 8)
grab('Terminal')

objs = list(MODS.values())
for i, o in enumerate(objs): o.location = (i * 2.2, 0, 0)
for o in objs: o.location = (0, 0, 0)
def load(n): im = bpy.data.images.load(f'{TEX}/_bake/{n}.png', check_existing=False); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)
def save(n, a): h, w = a.shape[:2]; im = bpy.data.images.new(n, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); im.filepath_raw = f'{TEX}/{n}.png'; im.file_format = 'PNG'; im.save()
for g, names in enumerate((('Armario', 'Corneta', 'Antena_V', 'Antena_F'), ('Fonte', 'Valvulas', 'Ligacao', 'Terminal'), ('Gravador', 'Osciloscopio', 'Ponteiros', 'Rolo'))):   # três atlas: o texto do painel sai legível
    ob = [MODS[n] for n in names]; rest = [o for o in list(MODS.values()) + list(EM.values()) if o not in ob]; [setattr(o, 'hide_render', True) for o in rest]; K.unwrap(ob, .0022);
    if os.environ.get('NOBAKE'): K.collapse_materials(ob, f'TechBaked{g}'); [setattr(o, 'hide_render', False) for o in rest]; continue   # só a malha: os atlas já estão assados
    bpy.context.scene.render.bake.margin = max(2, int(PX * .001)); K.bake_all(ob, TEX + '/_bake', PX)
    sc = bpy.context.scene; sc.cycles.samples = 24; sc.world = sc.world or bpy.data.worlds.new('w'); sc.world.light_settings.distance = .09; ai = bpy.data.images.new('ao', PX // 2, PX // 2); ai.colorspace_settings.name = 'Non-Color'
    for mt in {x for o in ob for x in o.data.materials}: tn = mt.node_tree.nodes.get('__bake'); tn.image = ai; mt.node_tree.nodes.active = tn
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in ob]; bpy.context.view_layer.objects.active = ob[0]; bpy.ops.object.bake(type='AO'); ai.filepath_raw = f'{TEX}/_bake/ao.png'; ai.file_format = 'PNG'; ai.save(); [setattr(o, 'hide_render', False) for o in rest]
    b = load('base_color'); b[..., 3] = 1; save(f'RitualTech{g}_Base', b); save(f'RitualTech{g}_Normal', load('normal')); r, m, ao = load('roughness'), load('metallic'), load('ao'); k = np.ones_like(ao); k[..., 0] = m[::2, ::2, 0]; k[..., 1] = ao[..., 0]; k[..., 2] = 0; k[..., 3] = 1 - np.clip(r[::2, ::2, 0], .05, 1); save(f'RitualTech{g}_Mask', k); K.collapse_materials(ob, f'TechBaked{g}'); print('atlas', g, names, flush=True); 
    if PREV:
        for f in ('base_color', 'roughness', 'metallic', 'normal'): os.replace(f'{TEX}/_bake/{f}.png', f'{TEX}/_bake/{f}{g}.png')
# a marca da ordem estampada com molde: tinta falhada
im = bpy.data.images.load(os.path.abspath(MARK)); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); mk = a.reshape(h, w, 4)[..., 0]; save('OrderSigil_Mark', np.dstack([mk] * 3 + [np.ones_like(mk)]))
def fn(n, lo, hi, sd): f = np.fft.fft2(np.random.default_rng(sd).normal(size=(n, n))); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None], k[None]); r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))); return r / r.std()
bl = mk.copy(); [bl.__iadd__(np.roll(mk, s, ax)) for ax in (0, 1) for s in (-3, -2, -1, 1, 2, 3)]; bl /= 13; al = np.clip((bl - .42 + fn(w, 30, 300, 3) * .05) * 6, 0, 1) * np.clip(1.25 - np.clip(fn(w, 4, 60, 5) * .5 + fn(w, 60, 500, 6) * .45, 0, 9), 0, 1); st = np.ones((h, w, 4)); st[..., :3] = np.array((.55, .045, .035)); st[..., 3] = al; save('OrderSigil_Stencil', st)

def rack(name, order):
    z = .078; parts = [MODS['Armario'].copy()]; parts[0].data = parts[0].data.copy(); info = []
    for n, hh in order:
        for src in (MODS.get(n), EM.get(n)):
            if src is None: continue
            c = src.copy(); c.data = src.data.copy(); c.location = (0, .004, z); parts.append(c)
        if n == 'Gravador': info += [(x, .300 + z) for x in (-.118, .118)]
        info_h = z; z += hh
    for c in parts: bpy.context.collection.objects.link(c)
    bpy.ops.object.select_all(action='DESELECT'); [c.select_set(True) for c in parts]; bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join(); o = bpy.context.active_object; o.name = o.data.name = name; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); print(name, 'topo', round(z, 3), 'rolos', info, 'tri', sum(len(p.vertices) - 2 for p in o.data.polygons), [m.name for m in o.data.materials]); return o
HH = dict(Fonte=.30, Gravador=.46, Valvulas=.36, Osciloscopio=.34, Ponteiros=.22, Ligacao=.16); ra = rack('Rack_A', [(n, HH[n]) for n in ('Fonte', 'Gravador', 'Ligacao', 'Valvulas', 'Osciloscopio', 'Ponteiros')]); rb = rack('Rack_B', [(n, HH[n]) for n in ('Fonte', 'Valvulas', 'Ligacao', 'Osciloscopio', 'Gravador', 'Ponteiros')])
out = [ra, rb] + [MODS[n] for n in ('Rolo', 'Antena_V', 'Antena_F', 'Corneta', 'Terminal')]; print({o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in out})
for o in list(bpy.data.objects):
    if o not in out: bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in out]; bpy.context.view_layer.objects.active = ra; bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True)
if PREV:
    def setup(g):
     m = bpy.data.materials[f'TechBaked{g}']; m.use_nodes = True; nt = m.node_tree; p = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
     def tx(f, cs): t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{TEX}/_bake/{f}{g}.png', check_existing=False); t.image.colorspace_settings.name = cs; return t.outputs[0]
     nt.links.new(tx('base_color', 'sRGB'), p.inputs['Base Color']); nt.links.new(tx('roughness', 'Non-Color'), p.inputs['Roughness']); nt.links.new(tx('metallic', 'Non-Color'), p.inputs['Metallic']); nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tx('normal', 'Non-Color'), nm.inputs['Color']); nt.links.new(nm.outputs[0], p.inputs['Normal'])
    [setup(g) for g in range(3)]
    for n, c, s in (('TechValve', (1, .30, .06), 3), ('TechScope', (.1, 1, .35), 1.5), ('TechMeter', (1, .72, .36), 1.2), ('TechPilot', (1, .05, .02), 6)): g = GLOW[n]; g.use_nodes = True; bs = [x for x in g.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'][0]; bs.inputs['Emission Color'].default_value = (*c, 1); bs.inputs['Emission Strength'].default_value = s; bs.inputs['Base Color'].default_value = (.02, .02, .02, 1)
    rb.location = (.75, 0, 0); at = dict(Rolo=(-.118, -.045 + .004, .678), Antena_V=(1.55, .1, .0), Antena_F=(2.6, .4, 0), Corneta=(1.6, .1, 1.45), Terminal=(1.42, -.35, 0))
    for n, l in at.items(): MODS[n].location = l
    r2 = MODS['Rolo'].copy(); r2.location = (.118, -.041, .678); bpy.context.collection.objects.link(r2)
    sc = bpy.context.scene; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 46; cam.location = (.40, -3.5, 1.15); cam.rotation_euler = (math.radians(86), 0, math.radians(-8))
    for loc, e, c in (((-1.5, -2.2, 2.6), 90, (.75, .87, 1)), ((3, -2.4, 1.2), 50, (1, .75, .5)), ((.5, -3, .4), 14, (.8, .9, 1))): l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA')); l.data.energy = e; l.data.size = .8; l.data.color = c; l.location = loc; l.rotation_euler = (np.array((0, 0, 0))); sc.collection.objects.link(l); t = l.constraints.new('TRACK_TO'); t.target = ra; t.track_axis = 'TRACK_NEGATIVE_Z'; t.up_axis = 'UP_Y'
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 40; sc.cycles.max_bounces = 4; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1500, 1700; sc.view_settings.view_transform = 'AgX'; sc.world = sc.world or bpy.data.worlds.new('w'); sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print('PRONTO')
