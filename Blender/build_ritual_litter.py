"""O que sobra pelo chão da sala do ritual (2026-12-24): vidro de cinescópio, válvulas, parafusos, componentes, ferramentas, a bacia e a trincha do sangue, folhas.
Uso: blender -b --factory-startup -P build_ritual_litter.py -- <pasta de saída> [previa.png]      (PX, GPU)
Tudo apoiado em z = 0. Materiais: LitterBaked (atlas), RitualPaper (folhas, UV por quadrante da textura 2x2)."""
import bpy, bmesh, sys, os, math, random
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import realistic_kit as K
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; PREV = A[1] if len(A) > 1 else None; PX = int(os.environ.get('PX', 2048)); q = random.Random(11); K.reset_scene(); K.WEAR_R = .0016; K.AO_D = .02; box, cyl, M = K.box, K.cyl, K.material; _p = K._photo_profile
def prof(*a): p = _p(*a); return p and dict(p, moss=0.0, scale=p['scale'] * 5 if not isinstance(p['scale'], tuple) else p['scale'], bump_d=.0005, bump_s=p['bump_s'] * .5)
K._photo_profile = prof
if os.environ.get('GPU'): pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in pr.devices]; bpy.context.scene.cycles.device = 'GPU'
glass = M('DarkGlassCrt', (.022, .026, .026), .07, 0); edge = M('GlassEdge', (.13, .20, .185), .12, 0); clear = M('GlassValve', (.055, .060, .060), .06, 0); getter = M('GetterChrome', (.42, .41, .40), .16, 1); bak = M('BakeliteDark', (.016, .012, .010), .28, 0, dirt=.5, wear=.4, wear_color=(.08, .06, .045)); steel = M('SteelDull', (.32, .31, .29), .36, 1, dirt=.5, rust=.25); brass = M('BrassPin', (.48, .32, .12), .30, 1, dirt=.4); wood = M('HandleWood', (.17, .085, .036), .5, 0, dirt=.6, wood=True); red = M('HandleRedInk', (.24, .020, .014), .22, 0, dirt=.3); enamel = M('EnamelPorcelain', (.56, .55, .49), .16, 0, dirt=.7, wear=.85, wear_color=(.055, .030, .020)); blood = M('BloodWater', (.060, .0022, .0022), .06, 0); clot = M('BloodDryInk', (.050, .0050, .0038), .55, 0); hair = M('BristleRope', (.070, .012, .008), .7, 0); cer = M('CompCeramic', (.42, .27, .12), .35, 0); bands = [M('Band%dInk' % i, c, .4) for i, c in enumerate(((.5, .33, .02), (.12, .03, .16), (.36, .05, .02), (.02, .02, .02)))]; can = M('CapFilm', (.025, .045, .11), .30, 0, dirt=.3); alu = M('AluDull', (.45, .45, .44), .34, 1, dirt=.4)
def fin(v, f, m): me = bpy.data.meshes.new('m'); me.from_pydata([tuple(map(float, p)) for p in v], [], f); me.update(); o = bpy.data.objects.new('p', me); bpy.context.collection.objects.link(o); return K._finish(o, m)
def lathe(prof, n, m, at=(0, 0, 0), axis='Z', open_=False):
    v = []; f = []; 
    for r, z in prof:
        for i in range(n): a = i / n * 2 * math.pi; p = (r * math.cos(a), r * math.sin(a), z); p = p if axis == 'Z' else (p[0], z, p[1]) if axis == 'Y' else (z, p[0], p[1]); v.append(tuple(p[k] + at[k] for k in range(3)))
    for j in range(len(prof) - 1):
        for i in range(n): a, b = j * n + i, j * n + (i + 1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(range(n))[::-1]); f.append(tuple(range(len(v) - n, len(v)))); return fin(v, f, m)
def tube(p, r, m, n=8):
    p = [np.array(x, float) for x in p]; v, f = [], []; s0 = None
    for i, c in enumerate(p):
        d = p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)]; d /= np.linalg.norm(d) + 1e-9; s = np.cross(d, (.3, .2, 1)) if s0 is None else s0 - d * np.dot(s0, d); s /= np.linalg.norm(s) + 1e-9; s0 = s; t = np.cross(s, d); e = r[i] if isinstance(r, (list, tuple)) else r; v += [tuple(c + (s * math.cos(k / n * 6.2832) + t * math.sin(k / n * 6.2832)) * e) for k in range(n)]
    for i in range(len(p) - 1):
        for k in range(n): a, b = i * n + k, i * n + (k + 1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(range(n))[::-1]); f.append(tuple(range(len(v) - n, len(v)))); return fin(v, f, m)
OBJ = {}
def grab(name, smooth=40):
    objs = list(K.PARTS); K.PARTS.clear(); o = K.orient(K.join(objs, name)); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); lo = min(v.co.z for v in o.data.vertices)
    for v in o.data.vertices: v.co.z -= lo + .0004
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth)); OBJ[name] = o
def turn(rx, ry=0):   # deita as peças feitas de pé
    from mathutils import Matrix
    R = Matrix.Rotation(rx, 4, 'X') @ Matrix.Rotation(ry, 4, 'Y'); [o.data.transform(o.matrix_world) or setattr(o, 'matrix_world', Matrix()) or o.data.transform(R) for o in K.PARTS]
def shard(name, r, k, sd):   # vidro grosso, curvo, borda de fratura
    g = random.Random(sd); n = g.randint(4, 6); an = sorted(g.uniform(0, 6.283) for _ in range(n)); an = [a + i * .02 for i, a in enumerate(an)]; P = [(r * g.uniform(.55, 1.1) * math.cos(i / n * 6.283 + g.uniform(-.35, .35)), r * g.uniform(.35, .9) * math.sin(i / n * 6.283 + g.uniform(-.35, .35))) for i in range(n)]; ring = []
    for i in range(n):
        a, b = P[i], P[(i + 1) % n]; bow = g.uniform(-.10, .12)
        for t in range(10): t /= 10; e = 4 * t * (1 - t) * bow; ring.append((a[0] + (b[0] - a[0]) * t + (b[1] - a[1]) * e + g.uniform(-.0006, .0006), a[1] + (b[1] - a[1]) * t - (b[0] - a[0]) * e + g.uniform(-.0006, .0006)))
    m = len(ring); H = 3; z = lambda x, y: -k * (x * x + y * y); v = [(x * s / H, y * s / H, z(x * s / H, y * s / H)) for s in range(1, H + 1) for x, y in ring] + [(0, 0, 0)]; f = [((s - 1) * m + i, s * m + i, s * m + (i + 1) % m, (s - 1) * m + (i + 1) % m) for s in range(1, H) for i in range(m)] + [(H * m, i, (i + 1) % m) for i in range(m)]; th = .0065; fin(v, f, glass); fin([(a, b, c - th) for a, b, c in v], [x[::-1] for x in f], glass)
    e = [(x, y, z(x, y)) for x, y in ring] + [(x * 1.004 + g.uniform(-.0008, .0008), y * 1.004, z(x, y) - th * .5) for x, y in ring] + [(x, y, z(x, y) - th) for x, y in ring]; fin(e, [(j * m + i, (j + 1) * m + i, (j + 1) * m + (i + 1) % m, j * m + (i + 1) % m) for j in range(2) for i in range(m)], edge); grab(name, 25)
shard('Shard_A', .085, 1.1, 3); shard('Shard_B', .055, 1.1, 4); shard('Shard_C', .038, 1.1, 5); shard('Shard_D', .022, 1.2, 6); shard('Shard_E', .012, 1.2, 7)
def valve(name, h, broken):
    lathe([(.0002, -.016), (.0135, -.016), (.0145, -.0145), (.0145, 0), (.0135, .002)], 40, bak); [cyl(.0085 * math.cos(a), .0085 * math.sin(a), -.021, .0011, .012, brass, 'Z', 10, .0003) for a in [i / 8 * 6.283 for i in range(8)]]
    if broken:
        n = 48; v = []; g = random.Random(2)
        for j in range(6): v += [((.0132) * math.cos(i / n * 6.283), .0132 * math.sin(i / n * 6.283), .002 + j / 5 * (.016 + .011 * math.sin(i * .9) * math.sin(i * .37) + g.uniform(0, .004) * (j == 5))) for i in range(n)]
        fin(v, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(5) for i in range(n)], clear); fin([(x * .93, y * .93, z) for x, y, z in v], [((j + 1) * n + i, (j + 1) * n + (i + 1) % n, j * n + (i + 1) % n, j * n + i) for j in range(5) for i in range(n)], clear); cyl(0, 0, .018, .0062, .026, steel, 'Z', 24, .0006); [tube([(s * .008, 0, 0), (s * .009, .001, .02), (s * .007, .002, .041)], .0006, steel, 6) for s in (-1, 1)]
    else: t = lambda k: k / 12 * math.pi / 2; lathe([(.0132, .001), (.0132, h - .013)], 48, clear); lathe([(.0132 * math.cos(t(k)), h - .013 + .011 * math.sin(t(k))) for k in range(12)] + [(.0016, h - .0015), (.0008, h + .003)], 48, getter)
    turn(math.pi / 2 - .02); grab(name)
valve('Valve_A', .062, False); valve('Valve_B', .048, False); valve('Valve_C', .05, True)
lathe([(.0002, 0), (.0028, 0), (.0042, .0009), (.0042, .0018), (.0018, .0026), (.0018, .0028)] + [(.0019 if i % 2 else .0014, .003 + i * .0007) for i in range(22)] + [(.0003, .0205)], 18, steel); box(-.0034, .0034, -.0004, .0004, -.0002, .0008, bak); turn(math.pi / 2 + .12); grab('Screw')
cyl(0, 0, .0018, .0050, .0036, steel, 'Z', 6, .0004); cyl(0, 0, .0037, .0024, .0004, bak, 'Z', 20); grab('Nut'); lathe([(.0028, 0), (.0062, 0), (.0062, .0011), (.0028, .0011)], 28, steel); grab('Washer')
lathe([(.0006, -.0075), (.0030, -.0070), (.0034, -.0055), (.0029, -.0038), (.0029, .0038), (.0034, .0055), (.0030, .0070), (.0006, .0075)], 24, cer, (0, 0, .0034), 'X'); [lathe([(.00295, x), (.00305, x + .0002), (.00305, x + .0012), (.00295, x + .0014)], 24, bands[i], (0, 0, .0034), 'X') for i, x in enumerate((-.0036, -.0014, .0008, .0028))]; [tube([(s * .007, 0, .0034), (s * .016, .001 * s, .0036), (s * .022, .004, .002), (s * .031, .007 * s, .0008)], .00042, steel, 6) for s in (-1, 1)]; grab('Resistor')
lathe([(.0002, -.016), (.0076, -.016), (.0082, -.0150), (.0082, -.0125), (.0074, -.0118), (.0074, -.0108), (.0082, -.0100), (.0082, .0155), (.0074, .0162), (.0002, .0156)], 36, can, (0, 0, .0083), 'X'); [tube([(-.016, s * .0028, .0083), (-.024, s * .003, .0075), (-.036, s * .0065, .0012)], .00045, steel, 6) for s in (-1, 1)]; grab('Capacitor')
lathe([(.0002, 0), (.013, 0), (.0135, .0008), (.0122, .0135), (.0105, .0150), (.0002, .0146)], 48, bak); box(-.0006, .0006, .003, .0115, .0142, .0154, M('KnobIvoryInk', (.5, .45, .34), .5)); grab('Knob')
lathe([(.0002, -.0155), (.0030, -.0155), (.0033, -.0150), (.0033, -.0095), (.0029, -.0092)], 24, alu, (0, 0, .0034), 'X'); lathe([(.0029, -.0094), (.0029, .0094)], 24, clear, (0, 0, .0034), 'X'); lathe([(.0029, .0092), (.0033, .0095), (.0033, .0150), (.0030, .0155), (.0002, .0155)], 24, alu, (0, 0, .0034), 'X'); grab('Fuse')
n = 60; rp = lambda i: 1 - .10 * (.5 - .5 * math.cos(i / n * 6.283 * 6)) ** .7; pr = [(.0002, -.052), (.010, -.052), (.0132, -.048), (.0138, -.030), (.0125, -.012), (.0132, .010), (.0120, .036), (.0085, .046), (.0002, .047)]; v = []
for r, z in pr: v += [(z, r * rp(i) * math.cos(i / n * 6.283), r * rp(i) * math.sin(i / n * 6.283)) for i in range(n)]
fin(v, [(j * n + i, (j + 1) * n + i, (j + 1) * n + (i + 1) % n, j * n + (i + 1) % n) for j in range(len(pr) - 1) for i in range(n)], red); lathe([(.0062, .044), (.0062, .049), (.0031, .050), (.0031, .150), (.0036, .160)], 24, steel, (0, 0, 0), 'X'); box(.158, .172, -.0042, .0042, -.0006, .0006, steel, .0002); grab('Screwdriver')
lathe([(.0002, -.075), (.011, -.075), (.0128, -.070), (.0118, -.045), (.0100, -.010), (.0125, .018), (.0125, .026), (.0060, .030)], 40, wood, (0, 0, 0), 'X'); lathe([(.0060, .028), (.0060, .034), (.0072, .036), (.0072, .100), (.0050, .104), (.0030, .106), (.0030, .128), (.0004, .142)], 32, steel, (0, 0, 0), 'X'); tube([(-.074, 0, 0), (-.095, .002, -.002), (-.12, .012, -.008), (-.15, .035, -.0095), (-.165, .07, -.0095)], .0030, bands[3], 12); grab('SolderIron')
# a bacia esmaltada, o sangue que sobrou e a trincha
lathe([(.0002, .003), (.082, .003), (.092, .005), (.120, .040), (.139, .078), (.146, .0815), (.151, .0835), (.1535, .0815), (.1520, .0785), (.1450, .0760), (.126, .038), (.097, .0015), (.090, 0), (.0002, 0)][::-1], 120, enamel); v = [(0, 0, .030)]; R_ = lambda i: .1115 + .0012 * math.sin(i * .6); v += [(R_(i) * s * math.cos(i / 96 * 6.283), R_(i) * s * math.sin(i / 96 * 6.283), .030 + (.0016 if s == 1 else 0)) for s in (.5, .97, 1) for i in range(96)]; fin(v, [(0, 1 + i, 1 + (i + 1) % 96) for i in range(96)] + [(1 + j * 96 + i, 97 + j * 96 + i, 97 + j * 96 + (i + 1) % 96, 1 + j * 96 + (i + 1) % 96) for j in range(2) for i in range(96)], blood)
v = []; H_ = lambda i: .030 + .012 + .016 * max(0, math.sin(i * .21) * math.sin(i * .083 + 1)) + .003 * math.sin(i * 1.3)   # a marca de onde o sangue já esteve
for s in (0, .5, 1): v += [((.1115 + (H_(i) - .030) * s * .55) * .9965 * math.cos(i / 96 * 6.283), (.1115 + (H_(i) - .030) * s * .55) * .9965 * math.sin(i / 96 * 6.283), .0302 + (H_(i) - .030) * s) for i in range(96)]
fin(v, [(j * 96 + (i + 1) % 96, (j + 1) * 96 + (i + 1) % 96, (j + 1) * 96 + i, j * 96 + i) for j in range(2) for i in range(96)], clot); grab('Basin', 50)
lathe([(.0002, -.13), (.0085, -.13), (.0105, -.122), (.0085, -.095), (.0075, -.060), (.0110, -.022), (.0165, -.004), (.0165, 0)], 40, wood, (0, 0, 0), 'X'); box(-.002, .030, -.026, .026, -.0095, .0095, alu, .003, 3); [cyl(x, y, .0098, .0016, .0012, brass, 'Z', 12) for x in (.006, .022) for y in (-.018, 0, .018)]
for i in range(260): y = q.uniform(-.024, .024); z = q.uniform(-.008, .008); l = q.uniform(.040, .052); dy = y * .25 + q.uniform(-.003, .003); tube([(.028, y, z), (.028 + l * .5, y + dy * .4, z * .9 - .001), (.028 + l, y + dy, z * .45 - .0035)], [.0009, .0008, .0004], hair if i % 4 else clot, 4)
grab('Brush')
ob = list(OBJ.values()); 
for i, o in enumerate(ob): o.location = (i * .6, 0, 0)
K.unwrap(ob, .0025); bpy.context.scene.render.bake.margin = max(2, int(PX * .001)); K.bake_all(ob, OUT + '/_bakel', PX); K.collapse_materials(ob, 'LitterBaked')
def load(n): im = bpy.data.images.load(f'{OUT}/_bakel/{n}.png', check_existing=False); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)
def save(n, a): h, w = a.shape[:2]; im = bpy.data.images.new(n, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); im.filepath_raw = f'{OUT}/{n}.png'; im.file_format = 'PNG'; im.save()
b = load('base_color'); b[..., 3] = 1; save('RitualLitter_Base', b); save('RitualLitter_Normal', load('normal')); r, m = load('roughness'), load('metallic'); k = np.ones_like(r); k[..., 0] = m[..., 0]; k[..., 1] = 1; k[..., 2] = 0; k[..., 3] = 1 - np.clip(r[..., 0], .04, 1); save('RitualLitter_Mask', k)
# as folhas: A5 com cantos que levantam, vincos
pm = bpy.data.materials.new('RitualPaper')
for i in range(4):
    g = np.random.default_rng(i + 3); nx, ny = 22, 30; W, H = .148, .210; c = g.normal(0, 1, (4,)); v, f, uv = [], [], []
    for y in range(ny + 1):
        for x in range(nx + 1): a, b_ = x / nx, y / ny; X, Y = a * 2 - 1, b_ * 2 - 1; z = .0012 + .020 * max(0, X * (1 if c[0] > 0 else -1) * .7 + Y * (1 if c[1] > 0 else -1) * .7 - .62) ** 1.6 + .012 * max(0, -X * (1 if c[0] > 0 else -1) * .8 + Y * .6 - .8) ** 1.5 + .0016 * math.sin(X * 3 + c[2]) * math.sin(Y * 2.4 + c[3]) + .0016 * (1 - min(1, abs(Y - .02) / .10)) ** 2; v.append((X * W / 2, Y * H / 2, z)); uv.append(((a * .985 + .0075 + i % 2) / 2, (b_ * .985 + .0075 + 1 - i // 2) / 2))
    lo = min(p[2] for p in v) - .0007; v = [(a, b_, c_ - lo) for a, b_, c_ in v]   # nenhuma parte da folha afunda no chão
    f = [(y * (nx + 1) + x, y * (nx + 1) + x + 1, (y + 1) * (nx + 1) + x + 1, (y + 1) * (nx + 1) + x) for y in range(ny) for x in range(nx)]; me = bpy.data.meshes.new(f'Paper_{i}'); me.from_pydata(v, [], f); u = me.uv_layers.new(name='UVMap'); [setattr(u.data[l], 'uv', uv[me.loops[l].vertex_index]) for l in range(len(me.loops))]; me.materials.append(pm); [setattr(p, 'use_smooth', True) for p in me.polygons]; o = bpy.data.objects.new(f'Paper_{i}', me); bpy.context.collection.objects.link(o); ob.append(o)
for o in ob: o.location = (0, 0, 0)
print({o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in ob}); bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in ob]; bpy.context.view_layer.objects.active = ob[0]; bpy.ops.export_scene.fbx(filepath=f'{OUT}/RitualLitter.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True)
if PREV:
    m = bpy.data.materials['LitterBaked']; m.use_nodes = True; nt = m.node_tree; p = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
    def tx(f, cs, nt=nt): t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f, check_existing=False); t.image.colorspace_settings.name = cs; return t.outputs[0]
    B = f'{OUT}/_bakel/'; nt.links.new(tx(B + 'base_color.png', 'sRGB'), p.inputs['Base Color']); nt.links.new(tx(B + 'roughness.png', 'Non-Color'), p.inputs['Roughness']); nt.links.new(tx(B + 'metallic.png', 'Non-Color'), p.inputs['Metallic']); nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tx(B + 'normal.png', 'Non-Color'), nm.inputs['Color']); nt.links.new(nm.outputs[0], p.inputs['Normal'])
    pm.use_nodes = True; p = [n for n in pm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]; os.path.exists(OUT + '/RitualPaper_Base.png') and pm.node_tree.links.new(tx(OUT + '/RitualPaper_Base.png', 'sRGB', pm.node_tree), p.inputs['Base Color'])
    pos = dict(Basin=(-.18, .16), Brush=(.09, .02), Shard_A=(.26, .20), Shard_B=(.40, .22), Shard_C=(.36, .10), Shard_D=(.46, .13), Shard_E=(.49, .08), Valve_A=(-.02, -.05), Valve_B=(.04, -.05), Valve_C=(.10, -.06), Screw=(.16, -.05), Nut=(.18, -.07), Washer=(.20, -.05), Resistor=(.25, -.05), Capacitor=(.32, -.05), Knob=(.38, -.05), Fuse=(.43, -.05), Screwdriver=(-.22, -.06), SolderIron=(-.30, .0), Paper_0=(-.42, .20), Paper_1=(-.44, -.04), Paper_2=(.58, .20), Paper_3=(.60, -.03))
    for o in ob: x, y = pos[o.name]; o.location = (x, y, 0)
    me = bpy.data.meshes.new('f'); me.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl = bpy.data.objects.new('f', me); bpy.context.collection.objects.link(fl); fm = bpy.data.materials.new('fm'); fm.use_nodes = True; [n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0].inputs['Base Color'].default_value = (.09, .085, .08, 1); me.materials.append(fm)
    sc = bpy.context.scene; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 52; cam.location = (.08, -.92, .80); cam.rotation_euler = (math.radians(50), 0, 0)
    from mathutils import Vector
    for loc, e, c, s in (((-.8, .9, .9), 14, (.75, .87, 1), .5), ((1.0, .3, .7), 8, (1, .75, .5), .3)): l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA')); l.data.energy = e; l.data.size = s; l.data.color = c; l.location = loc; sc.collection.objects.link(l); l.rotation_euler = (Vector((0, 0, 0)) - l.location).to_track_quat('-Z', 'Y').to_euler()
    sc.cycles.samples = 48; sc.cycles.max_bounces = 5; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1900, 1000; sc.view_settings.view_transform = 'AgX'; sc.render.filepath = PREV; bpy.ops.render.render(write_still=True)
print('PRONTO')
