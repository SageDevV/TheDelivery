"""Cafeteria (Ato 1), 3ª rodada (2026-12-23): janela, sanca, tapete trançado, prateleira, plantas, cabideiro e bolo.
Fotos e modelos escaneados da Poly Haven (CC0). blender -b --python build_cafe_decor.py -- <fotos hi> <modelos hi3> <saida.fbx> <pasta tex> [previa]
Frente -Y (Unity: +Z), origem na parede/chão/teto conforme a peça. UV das peças de madeira/tecido em metros.
"""
import bpy, bmesh, sys, os, math, random, numpy as np
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index("--") + 1:]; HI, H3, FBX, TEX = A[:4]; PREV = A[4] if len(A) > 4 else None
os.makedirs(TEX, exist_ok=True); random.seed(11); RNG = np.random.default_rng(11); bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection
LUM = np.array([.2126, .7152, .0722], np.float32)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
def lin(x): x = np.asarray(x, np.float32); return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)
def load(p, size=None):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'
    if size and im.size[0] != size: im.scale(size, size)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def save(a, name, d=None):
    if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{d or TEX}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def ms(rough, metal=0.0): a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal; a[..., 3] = 1 - np.clip(rough, .05, 1); return a
def tint(c, tgt, g=1.0): m = c.mean((0, 1)); return (c / m) ** g * lin(np.array(tgt) / 255)
def fnoise(n, lo, hi, seed):
    f = np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n)).astype(np.float32)); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None], k[None, :])
    r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return r / r.std()
def nrm(h, px):                                   # altura (m) -> normal GL; px = metros por pixel
    gy, gx = np.gradient(h, px); n = np.dstack((-gx, -gy, np.ones_like(h))); n /= np.linalg.norm(n, axis=2, keepdims=True); return n * .5 + .5

# ---------------------------------------------------------------- texturas
def tex():
    c = lin(load(f"{HI}/oak_veneer_01_diff.jpg", 2048)[..., :3]); l = c @ LUM; gy, gx = np.abs(np.diff(l, axis=0)).mean(), np.abs(np.diff(l, axis=1)).mean(); vert = gx > gy
    T = (lambda a: np.swapaxes(a, 0, 1)) if vert else (lambda a: a)          # veio sempre no U
    save(srgb(tint(T(c), (74, 47, 31), 1.5)), "WoodDark_BaseColor"); n = T(load(f"{HI}/oak_veneer_01_nor_gl.jpg", 2048)[..., :3]).copy()
    if vert: n = n[..., [1, 0, 2]]
    save(n, "WoodDark_Normal"); r = T(load(f"{HI}/oak_veneer_01_rough.jpg", 2048)[..., 0]); save(ms(.48 + (r - r.mean()) * .8 + fnoise(2048, 2, 30, 1) * .02), "WoodDark_MS"); print("veio vertical", vert)
    lc = lin(load(f"{HI}/rough_linen_diff.jpg", 1024)[..., :3]); ln = load(f"{HI}/rough_linen_nor_gl.jpg", 1024)[..., :3]; save(ln, "Cloth_Normal")
    for nme, t in (("Rope", (176, 152, 112)), ("Scarf", (120, 32, 30)), ("Umbrella", (24, 29, 48))): save(srgb(tint(lc, t, 1.6)), nme + "_BaseColor")
    # tapete trançado redondo, 2,2 m: cordão de 3 pernas enrolado (2,2 cm por volta)
    N = 4096; px = 2.24 / N; y, x = np.mgrid[0:N, 0:N].astype(np.float32); x = (x + .5) * px - 1.12; y = (y + .5) * px - 1.12
    w = .022; th = np.arctan2(y, x); r = np.hypot(x, y) + fnoise(N, 2, 14, 3) * .0012; sp = r / w; ring = np.floor(sp); u = sp - ring; v = 2 * u - 1
    s = (ring + .5) * w * (th + np.pi) + ring * 2.399 * .02; pl = .026            # comprimento de cada perna da trança
    a = s / pl + np.abs(v) * .55 + (v > 0) * .5; k = np.floor(a); f = a - k; leg = np.sqrt(np.clip(1 - (2 * f - 1) ** 2, 0, 1))
    prof = np.sqrt(np.clip(1 - np.abs(v) ** 2.6, 0, 1)); fib = np.sin((f * 5 + np.abs(v) * 1.2) * 2 * np.pi) * .5 + .5
    h = prof * (.55 + .45 * leg) + .05 * fib * prof + fnoise(N, 400, 1500, 4) * .012; H = h * .0042
    rnd = lambda i, j, sd: np.modf(np.abs(np.sin(i * 12.9898 + j * 78.233 + sd) * 43758.5453))[0].astype(np.float32)
    var = rnd(ring + 60, k, .3) * .30 + rnd(ring + 60, k * 0, 1.7) * .16
    jute = lin(np.array((168, 136, 92)) / 255); dark = lin(np.array((62, 42, 31)) / 255); rust = lin(np.array((112, 58, 38)) / 255)
    R = ring[..., None]; band = np.zeros(ring.shape, np.int32)
    for lo, hi, b in ((0, 0, 1), (16, 17, 1), (19, 19, 2), (41, 41, 2), (43, 60, 1)): band[(ring >= lo) & (ring <= hi)] = b
    # borda da faixa entra perna sim, perna não (como a troca de fio de verdade)
    col = np.where(band[..., None] == 1, dark, np.where(band[..., None] == 2, rust, jute)).astype(np.float32)
    ao = np.clip(.30 + .70 * h, 0, 1); col = col * (.80 + var)[..., None] * (.45 + .55 * ao)[..., None] * (1 + fnoise(N, 300, 1600, 6) * .07)[..., None] * (1 + fnoise(N, 1, 6, 7) * .05)[..., None]
    save(srgb(col), "Rug_BaseColor"); q = lambda z: (z[::2, ::2] + z[1::2, ::2] + z[::2, 1::2] + z[1::2, 1::2]) / 4
    save(nrm(q(H), px * 2), "Rug_Normal"); save(ms(np.full((512, 512), .93, np.float32)), "Rug_MS"); save(q(q(ao)), "Rug_Occlusion")
    # modelos escaneados: cor (com recorte), normal, metal/brilho, oclusão
    def scan(d, base, out, alpha=False, sz=2048):
        p = f"{H3}/{d}/{base}"; c = load(f"{p}_diff_2k.jpg", sz); 
        if alpha: c[..., 3] = load(f"{p}_alpha_2k.jpg", sz)[..., 0]
        save(c, out + "_BaseColor"); save(load(f"{p}_nor_gl_2k.jpg", sz)[..., :3], out + "_Normal"); arm = load(f"{p}_arm_2k.jpg", 1024); save(ms(arm[..., 1], arm[..., 2:3]), out + "_MS"); save(arm[..., 0], out + "_Occlusion")
    scan("potted_plant_02", "potted_plant_02_leaves", "LeavesBig", True); scan("potted_plant_02", "potted_plant_02_pot", "PotBig"); scan("fern_02", "fern_02", "Fern", True); scan("planter_pot_clay", "planter_pot_clay", "PotClay", False, 1024)
    scan("potted_plant_04", "potted_plant_04", "Succulent", False, 1024); scan("carrot_cake", "carrot_cake", "Cake")
    for b in BOOKS: save(load(f"{H3}/decorative_book_set_01/{b}_2k.jpg", 1024)[..., :3], b + "_BaseColor")
    for k_ in ("book_hardcover_01", "book_softcover_01"): save(load(f"{H3}/decorative_book_set_01/{k_}_nor_gl_2k.jpg", 1024)[..., :3], k_ + "_Normal"); save(ms(load(f"{H3}/decorative_book_set_01/{k_}_roughness_2k.jpg", 1024)[..., 0]), k_ + "_MS")
    # teto: lambri de cedro (foto de 1,13 m), tom de madeira envernizada escura
    d = TEX + "/../../../Textures/CafeteriaCeiling"; c = lin(load(f"{H3}/japanese_cedar_planks/japanese_cedar_planks_diff_4k.jpg")[..., :3]); arm = load(f"{H3}/japanese_cedar_planks/japanese_cedar_planks_arm_4k.jpg", 2048)
    l = (c @ LUM)[..., None]; c = l + (c - l) * .80; save(srgb(tint(c, (126, 84, 52), 1.15)), "CafeteriaCeiling_BaseColorPhoto", d); save(load(f"{H3}/japanese_cedar_planks/japanese_cedar_planks_nor_gl_4k.jpg")[..., :3], "CafeteriaCeiling_NormalPhoto", d)
    save(ms(np.clip(arm[..., 1] * .6 + .38, .5, .95)), "CafeteriaCeiling_MSPhoto", d); save(arm[..., 0], "CafeteriaCeiling_OcclusionPhoto", d); print("teto rug", arm[..., 1].mean())
BOOKS = ["book_hardcover_01_cover02", "book_softcover_01_cover27", "book_hardcover_01_cover35", "book_softcover_01_cover40", "book_hardcover_01_cover51", "book_softcover_01_cover61", "book_hardcover_01_cover24", "book_softcover_01_cover14"]

# ---------------------------------------------------------------- geometria
MT = {}
def M(n):
    if n not in MT: MT[n] = bpy.data.materials.new(n)
    return MT[n]
PARTS = []
def reg(o): PARTS.append(o); return o
def mesh(name, verts, faces, uvs, mat, smooth=False):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); ul = me.uv_layers.new(name="UVMap"); ul.data.foreach_set("uv", np.asarray(uvs, np.float32).ravel()); me.materials.append(M(mat)); me.polygons.foreach_set("use_smooth", np.full(len(faces), smooth)); me.update()
    o = bpy.data.objects.new(name, me); COL.objects.link(o); return reg(o)
def boxuv(o, scale, grain):
    me = o.data; ul = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap"); off = (random.random(), random.random())
    for p in me.polygons:
        ax = max(range(3), key=lambda i: abs(p.normal[i])); pl = [i for i in range(3) if i != ax]; ua = grain if grain in pl else pl[0]; va = [i for i in pl if i != ua][0]
        for li in p.loop_indices: c = me.vertices[me.loops[li].vertex_index].co; ul.data[li].uv = (c[ua] / scale + off[0], c[va] / scale + off[1])
def box(x0, x1, y0, y1, z0, z1, mat="WoodDark", bev=.003, scale=1.83, grain=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); d = Vector((x1 - x0, y1 - y0, z1 - z0)); c = Vector((x0 + x1, y0 + y1, z0 + z1)) / 2
    for v in bm.verts: v.co = Vector((v.co.x * d.x, v.co.y * d.y, v.co.z * d.z)) + c
    if bev: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bev, min(d) * .45), segments=2, profile=.5, affect='EDGES')
    me = bpy.data.meshes.new("b"); bm.to_mesh(me); bm.free(); me.materials.append(M(mat)); o = bpy.data.objects.new("b", me); COL.objects.link(o)
    boxuv(o, scale, max(range(3), key=lambda i: d[i]) if grain is None else grain); return reg(o)
def lathe(prof, mat, seg=48, uvs=1.0, f=None, smooth=True):          # prof: [(r, z)]; f(theta, r, z) -> r
    V, F, U = [], [], []; n = len(prof); L = [0]
    for a, b in zip(prof, prof[1:]): L.append(L[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    rm = max(p[0] for p in prof)
    for i in range(seg):
        t = 2 * math.pi * i / seg
        for r, z in prof: rr = f(t, r, z) if f else r; V.append((math.cos(t) * rr, math.sin(t) * rr, z))
    for i in range(seg):
        for j in range(n - 1): a, b = i * n + j, ((i + 1) % seg) * n + j; F.append((a, b, b + 1, a + 1)); u0, u1 = i / seg * 2 * math.pi * rm / uvs, (i + 1) / seg * 2 * math.pi * rm / uvs; U += [(u0, L[j] / uvs), (u1, L[j] / uvs), (u1, L[j + 1] / uvs), (u0, L[j + 1] / uvs)]
    return mesh("l", V, F, U, mat, smooth)
def tube(pts, r, mat, seg=10, uvs=.27, rf=None):
    pts = [Vector(p) for p in pts]
    if 5 <= len(pts) <= 12 and not rf:             # curva suave (Catmull-Rom) em alças e ganchos
        e = [2 * pts[0] - pts[1]] + pts + [2 * pts[-1] - pts[-2]]; pts = [.5 * (2 * e[i] + (e[i + 1] - e[i - 1]) * t + (2 * e[i - 1] - 5 * e[i] + 4 * e[i + 1] - e[i + 2]) * t * t + (3 * e[i] - e[i - 1] - 3 * e[i + 1] + e[i + 2]) * t ** 3) for i in range(1, len(e) - 2) for t in (0, .25, .5, .75)] + [pts[-1]]
    V, F, U = [], [], []; up = Vector((.13, .21, .97)); s = 0; Ls = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = t.cross(up); a = a.normalized() if a.length > 1e-3 else Vector((1, 0, 0)); b = t.cross(a); rr = rf(i / (len(pts) - 1)) if rf else r
        if i: s += (p - pts[i - 1]).length
        Ls.append(s)
        for k in range(seg): q = 2 * math.pi * k / seg; V.append(tuple(p + (a * math.cos(q) + b * math.sin(q)) * rr))
    for i in range(len(pts) - 1):
        for k in range(seg): a, b = i * seg + k, i * seg + (k + 1) % seg; F.append((a, a + seg, b + seg, b)); c = 2 * math.pi * r; U += [(k / seg * c / uvs, Ls[i] / uvs), (k / seg * c / uvs, Ls[i + 1] / uvs), ((k + 1) / seg * c / uvs, Ls[i + 1] / uvs), ((k + 1) / seg * c / uvs, Ls[i] / uvs)]
    for e, rev in ((0, False), ((len(pts) - 1) * seg, True)): f_ = [e + k for k in range(seg)]; F.append(tuple(f_[::-1] if rev else f_)); U += [(0, 0)] * seg
    o = mesh("t", V, F, U, mat, True); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free(); return o
def xf(objs, m):
    for o in objs: o.data.transform(m)
def scanned(d, keep=None, mats=None, ratio=None):
    old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f"{H3}/{d}/{d}.fbx"); new = [o for o in bpy.data.objects if o not in old]; out = []
    for o in new:
        if o.type != 'MESH' or (keep and o.name.split(".")[0] not in keep): continue
        me = o.data.copy(); me.transform(o.matrix_world); q = bpy.data.objects.new(o.name, me); COL.objects.link(q)
        for i, m in enumerate(me.materials): me.materials[i] = M((mats or {}).get(m.name.split(".")[0], "S_" + m.name.split(".")[0]))
        r = (ratio or {}).get(o.name.split(".")[0])
        if r:
            md = q.modifiers.new("d", 'DECIMATE'); md.ratio = r; bpy.context.view_layer.objects.active = q; bpy.ops.object.select_all(action='DESELECT'); q.select_set(True); bpy.ops.object.modifier_apply(modifier="d")
        for l in me.uv_layers[1:]: me.uv_layers.remove(l)
        me.uv_layers[0].name = "UVMap"; out.append(reg(q))
    for o in new: bpy.data.objects.remove(o)
    return out
OBS = []
def done(name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS: o.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    if len(PARTS) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = o.data.name = name; o.data.uv_layers[0].name = "UVMap"; PARTS.clear(); OBS.append(o); print("PECA", name, [round(v, 3) for v in o.dimensions], len(o.data.polygons), [m.name for m in o.data.materials])

# janela: vão 3,00 x 0,91, parede de 15 cm; y = 0 é a face de dentro
W, H, D = 1.5, .91, .15
box(-W, W, 0, D, 0, .025); box(-W, W, 0, D, H - .025, H)
for s in (-1, 1): box(min(s * W, s * (W - .025)), max(s * W, s * (W - .025)), 0, D, .025, H - .025)
c = .075
box(-W - c, W + c, -.022, 0, H, H + c, bev=.005)
for s in (-1, 1): box(min(s * W, s * (W + c)), max(s * W, s * (W + c)), -.022, 0, -.0, H, bev=.005)
box(-W - c - .03, W + c + .03, -.048, .03, -.035, 0, bev=.008); box(-W - c, W + c, -.018, 0, -.105, -.035, bev=.004)
f0, f1 = .055, .095
box(-W + .025, W - .025, f0, f1, .025, .075); box(-W + .025, W - .025, f0, f1, H - .070, H - .025)
for x in (-W + .025, W - .070): box(x, x + .045, f0, f1, .075, H - .070)
for x in (-.5, .5): box(x - .03, x + .03, f0 - .006, f1 + .004, .075, H - .070)
for x in (-1.0, 0, 1.0): box(x - .012, x + .012, f0 + .006, f1 - .006, .075, H - .070, bev=.002)
for x in (-.53, .47): box(x + .012, x + .048, f0 - .022, f0 - .006, .36, .375, "MetalBlack", .002); box(x + .024, x + .036, f0 - .034, f0 - .020, .33, .41, "MetalBlack", .003)
for x in (-2.0, -.02, 1.96): box(x, x + .022, -.006, 0, .965, 1.04, "MetalBlack", .002); tube([(x + .011, 0, 1.002), (x + .011, -.098, 1.002)], .006, "MetalBlack", 10); tube([(x + .011, -.122 + .026 * math.cos(k), 1.002 + .026 * math.sin(k)) for k in np.linspace(0, 2 * math.pi, 17)], .004, "MetalBlack", 8)
done("CafeWindow")

# folha da porta (madeira e vidro); origem na dobradiça, na altura do pivô antigo (47,8 cm do piso)
Z0, Z1, WD, YC = -.468, 1.450, 1.055, -.040; a, b = YC - .021, YC + .021
box(.004, .114, a, b, Z0, Z1, bev=.004); box(WD - .110, WD, a, b, Z0, Z1, bev=.004); box(.114, WD - .110, a, b, Z1 - .115, Z1, bev=.004); box(.114, WD - .110, a, b, Z0, Z0 + .20, bev=.004); box(.114, WD - .110, a, b, .16, .27, bev=.004)
box(.114, WD - .110, YC - .009, YC + .009, Z0 + .20, .16, bev=0, grain=2); box(.16, WD - .156, YC - .016, YC + .016, Z0 + .246, .114, bev=.006, grain=2)
for y0, y1 in ((a + .004, YC - .004), (YC + .004, b - .004)):
    for q in ((.114, .126, .27, Z1 - .115), (WD - .122, WD - .110, .27, Z1 - .115), (.126, WD - .122, .27, .282), (.126, WD - .122, Z1 - .127, Z1 - .115)): box(q[0], q[1], y0, y1, q[2], q[3], bev=.003)
box(.114, WD - .110, YC - .003, YC + .003, .27, Z1 - .115, "CafeGlass", 0)
for sd, yy in ((-1, a), (1, b)):
    hx = WD - .055; box(hx - .021, hx + .021, min(yy, yy + sd * .004), max(yy, yy + sd * .004), .40, .62, "Brass", .002); tube([(hx, yy, .54), (hx, yy + sd * .045, .54), (hx - .012, yy + sd * .052, .54), (hx - .06, yy + sd * .052, .54), (hx - .115, yy + sd * .048, .538)], .0085, "Brass", 12)
    box(.16, WD - .156, min(yy, yy + sd * .0015), max(yy, yy + sd * .0015), Z0 + .02, Z0 + .17, "Brass", .0005)
done("CafeDoorLeaf")

# sanca do teto (perfil de 7 cm, cantos em meia-esquadria); origem no centro do teto
X, Y = 7.325 / 2, 11.003 / 2; P = [(0, -.085), (.010, -.085), (.014, -.072), (.020, -.066), (.030, -.050), (.048, -.030), (.062, -.022), (.066, -.014), (.078, -.010), (.078, 0)]
V, F, U = [], [], []; C = [(-X, -Y), (X, -Y), (X, Y), (-X, Y)]
for q in range(4):
    a, b = Vector(C[q]), Vector(C[(q + 1) % 4]); t = (b - a).normalized(); n = Vector((-t.y, t.x)); base = len(V); L = (b - a).length; l = 0
    for i, (d, z) in enumerate(P):
        if i: l += math.hypot(d - P[i - 1][0], z - P[i - 1][1])
        for e, pt in ((d, a + t * d + n * d), (L - d, b - t * d + n * d)): V.append((pt.x, pt.y, z))
    l = 0
    for i in range(len(P) - 1):
        g = math.hypot(P[i + 1][0] - P[i][0], P[i + 1][1] - P[i][1]); k = base + 2 * i; F.append((k, k + 1, k + 3, k + 2)); U += [(q * .37, l / 1.83), (q * .37 + L / 1.83, l / 1.83), (q * .37 + L / 1.83, (l + g) / 1.83), (q * .37, (l + g) / 1.83)]; l += g
o = mesh("sanca", V, F, U, "WoodDark", False)
for p in o.data.polygons:                          # normal para dentro da sala e para baixo
    if Vector((p.center.x, p.center.y, 0)).dot(p.normal) - p.normal.z < 0 and p.normal.z > 0: p.flip()
bm = bmesh.new(); bm.from_mesh(o.data)
for f in bm.faces:
    c_ = f.calc_center_median(); inward = Vector((-c_.x if abs(abs(c_.x) - X) < .09 else 0, -c_.y if abs(abs(c_.y) - Y) < .09 else 0, 0)).normalized() + Vector((0, 0, -1))
    if f.normal.dot(inward) < 0: f.normal_flip()
bm.to_mesh(o.data); bm.free(); done("CafeCrown")

# tapete (disco de 1,2 cm com borda arredondada; UV plana de cima)
prof = [(0, .012)] + [(r, .012) for r in np.linspace(.1, 1.085, 14)] + [(1.094, .0105), (1.100, .007), (1.101, .003), (1.099, 0)]
o = lathe(prof[::-1], "Rug", 128, f=lambda t, r, z: r + (.004 * math.sin(3 * t + 1) + .003 * math.sin(7 * t) if r > .5 else 0))
ul = o.data.uv_layers[0]
for l in o.data.loops: c_ = o.data.vertices[l.vertex_index].co; ul.data[l.index].uv = (c_.x / 2.24 + .5, c_.y / 2.24 + .5)
done("CafeRug")

# prateleira: tábua grossa, mãos-francesas de ferro, livros e suculentas escaneados
box(-.6, .6, -.215, -.002, 0, .032, bev=.004)
for x in (-.42, .42):
    box(x - .014, x + .014, -.185, 0, -.006, 0, "MetalBlack", .001); box(x - .014, x + .014, -.006, 0, -.16, 0, "MetalBlack", .001); tube([(x, -.165, -.005), (x, -.13, -.028), (x, -.075, -.072), (x, -.035, -.115), (x, -.004, -.145)], .005, "MetalBlack", 8)
bk = scanned("decorative_book_set_01", set(BOOKS)); px = -.10
def bb(o): v = np.array([q.co[:] for q in o.data.vertices]); return v.min(0), v.max(0)
bk.sort(key=lambda o: BOOKS.index(o.name.split(".")[0]))
for i, o in enumerate(bk[:6]):
    a, b = bb(o); s = random.uniform(.88, 1.0); o.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation(-Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, a[2])))); a, b = bb(o); w = b[0] - a[0]
    lean = math.radians(9) if i == 5 else 0; o.data.transform(Matrix.Translation((px + w / 2 + (.018 if lean else 0), -.10 + random.uniform(-.008, .004), .032)) @ Matrix.Rotation(-lean, 4, 'Y')); px += w + .0015
    if lean: a, b = bb(o); o.data.transform(Matrix.Translation((0, 0, .032 - a[2])))
z = .032
for i, o in enumerate(bk[6:]):                     # dois deitados
    a, b = bb(o); o.data.transform(Matrix.Translation(-Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)))); o.data.transform(Matrix.Rotation(random.uniform(-.12, .12), 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'X')); a, b = bb(o); o.data.transform(Matrix.Translation((.36, -.11, z - a[2]))); z += b[2] - a[2]
for x, s, rz, zz in ((-.36, .80, .4, .032), (.36, .52, 2.1, z)):
    g = scanned("potted_plant_04"); xf(g, Matrix.Translation((x, -.11, zz)) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Scale(s, 4))
    for o in g: o.data.materials[0] = M("Succulent")
done("WallShelf")

# samambaia pendurada em macramê; origem no gancho do teto
for o in scanned("planter_pot_clay"): o.data.materials[0] = M("PotClay"); o.data.transform(Matrix.Translation((0, 0, -.74)) @ Matrix.Scale(.85, 4))
lathe([(.098, -.578), (.002, -.578)], "PotBig", 24, .3)
for o in scanned("fern_02", {"fern_02_b", "fern_02_d"}):
    o.data.materials[0] = M("Fern"); big = o.name.startswith("fern_02_b"); a, b = bb(o); base = Vector((0, 0, 0)) if big else Vector((1, -1, 0))
    o.data.transform(Matrix.Translation(-base)); 
    for v in o.data.vertices:                      # frondes caem com o peso
        r = math.hypot(v.co.x, v.co.y); v.co.z -= 1.15 * max(0, r - .10) ** 1.7
    o.data.transform(Matrix.Translation((0, 0, -.585)) @ Matrix.Rotation(0 if big else 1.1, 4, 'Z') @ Matrix.Scale(.62 if big else .75, 4))
tube([(0, 0, 0), (0, 0, -.02), (.008, 0, -.032), (.010, 0, -.045), (0, 0, -.055), (-.009, 0, -.047)], .0025, "MetalBlack", 8); lathe([(.0, -.004), (.018, -.004), (.018, 0)], "MetalBlack", 16)
for i in range(4):
    t = i * math.pi / 2 + .4; d = Vector((math.cos(t), math.sin(t), 0)); q = [Vector((0, 0, -.052)) + d * .118 * (j / 10) ** 1.15 + Vector((0, 0, -.50 * j / 10)) for j in range(11)] + [d * .118 + Vector((0, 0, -.60)), d * .100 + Vector((0, 0, -.68)), d * .082 + Vector((0, 0, -.742)), d * .03 + Vector((0, 0, -.752)), Vector((0, 0, -.760))]
    tube(q, .0032, "Rope", 7)
tube([(0, 0, -.045), (0, 0, -.06), (0, 0, -.085)], .008, "Rope", 10); tube([(0, 0, -.752), (0, 0, -.775), (.003, 0, -.80), (.004, .003, -.90)], .009, "Rope", 10, rf=lambda k: .009 + .006 * k)
done("HangingPlant")

# planta do canto
g = scanned("potted_plant_02", mats={"potted_plant_02_pot": "PotBig", "potted_plant_02_leaves": "LeavesBig"}, ratio={"potted_plant_02_dirt": .12}); xf(g, Matrix.Scale(1.22, 4)); done("FloorPlant")

# cabideiro: base torneada, 6 ganchos curvos, guarda-chuva fechado (pano dobrado) e cachecol
lathe([(0, 0), (.195, 0), (.200, .006), (.198, .016), (.18, .024), (.06, .034), (.030, .050), (.024, .075), (.0185, .10)], "WoodDark", 48, 1.83)
lathe([(.0185, .10), (.0175, .85), (.0215, .87), (.0215, .89), (.0175, .91), (.0165, 1.66), (.022, 1.68), (.026, 1.70), (.020, 1.72), (.012, 1.735), (.021, 1.755), (.017, 1.775), (0, 1.782)], "WoodDark", 32, 1.83)
for i in range(6):
    t = i * math.pi / 3; d = Vector((math.cos(t), math.sin(t), 0)); hi = i % 2 == 0; z = 1.64 if hi else 1.52
    tube([d * .012 + Vector((0, 0, z)), d * .05 + Vector((0, 0, z - .012)), d * .095 + Vector((0, 0, z + .004)), d * .125 + Vector((0, 0, z + .045)), d * .130 + Vector((0, 0, z + .085))], .0075, "MetalBlack", 10, rf=lambda k: .008 - .002 * k); bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=.0125); bm.loops.layers.uv.new("UVMap"); me = bpy.data.meshes.new("s"); bm.to_mesh(me); bm.free(); me.materials.append(M("MetalBlack")); me.transform(Matrix.Translation(d * .130 + Vector((0, 0, z + .09)))); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); so = bpy.data.objects.new("s", me); COL.objects.link(so); reg(so)
s0 = len(PARTS)                                    # guarda-chuva pendurado no gancho em +X
pr = [(.0055, .02), (.013, .035), (.020, .12), (.027, .25), (.033, .40), (.037, .52), (.034, .60), (.022, .66), (.016, .675), (.010, .68)]
lathe(pr, "Umbrella", 96, .27, f=lambda t, r, z: r * (1 + .30 * abs(math.sin(4 * t + z * 5)) ** .7 * min(1, z / .15) - .16 + .05 * math.sin(3 * t + 9 * z)))
lathe([(.0262, .455), (.0405, .455), (.0415, .462), (.0415, .478), (.0405, .485), (.0262, .485)], "Umbrella", 32, .27); lathe([(0, -.015), (.003, -.012), (.0045, .02)], "MetalBlack", 12); lathe([(.0045, .66), (.0045, .80)], "MetalBlack", 12)
tube([(0, 0, .78), (0, 0, .84)] + [(-.034 + .034 * math.cos(k), 0, .84 + .036 * math.sin(k)) for k in np.linspace(.2, 3.3, 10)] + [(-.068, 0, .815)], .0095, "WoodDark", 12, 1.83)
xf(PARTS[s0:], Matrix.Translation((.142, 0, .752)) @ Matrix.Rotation(math.radians(2), 4, 'Y'))
def scarf(z_top, z_bot, off, sd):                  # pano: largura 17 cm amassada em 8 cm, com franja
    nu, nv = 40, 60; V, F, U = [], [], []
    for side in (1, -1):
        for j in range(nv + 1):
            zz = z_top + (z_bot - z_top) * j / nv; k = j / nv; wv = .035 + .018 * min(1, k * 2.5)
            for i in range(nu + 1):
                u = i / nu * 2 - 1; fold = .010 * math.sin(u * 7.5 + sd + k * 1.2) * min(1, .4 + k * 2) + .004 * math.sin(u * 15 + 3 * k); V.append((off[0] + u * wv + .004 * math.sin(6 * k + sd), off[1] + fold + side * .0022, zz - .006 * abs(u) * (1 - k)))
    st = (nu + 1) * (nv + 1)
    for s in (0, 1):
        for j in range(nv):
            for i in range(nu): a = s * st + j * (nu + 1) + i; q = (a, a + 1, a + nu + 2, a + nu + 1); F.append(q if s else q[::-1]); uu = [(i * .17 / nu / .27, j * (z_top - z_bot) / nv / .27), ((i + 1) * .17 / nu / .27, j * (z_top - z_bot) / nv / .27), ((i + 1) * .17 / nu / .27, (j + 1) * (z_top - z_bot) / nv / .27), (i * .17 / nu / .27, (j + 1) * (z_top - z_bot) / nv / .27)]; U += uu if s else uu[::-1]
    o = mesh("c", V, F, U, "Scarf", True)
    for i in range(18): u = i / 17 * 2 - 1; x = off[0] + u * .053 + .004 * math.sin(6 + sd); y = off[1] + .010 * math.sin(u * 7.5 + sd + 1.2); tube([(x, y, z_bot + .003), (x + random.uniform(-.003, .003), y, z_bot - .03), (x + random.uniform(-.006, .006), y + random.uniform(-.004, .004), z_bot - .055)], .0018, "Scarf", 5)
    return o
s0 = len(PARTS); scarf(1.545, .98, (0, .016), .3); scarf(1.545, 1.12, (.008, -.016), 2.0); tube([(-.030, .0, 1.545), (-.015, 0, 1.552), (0, 0, 1.553), (.015, 0, 1.552), (.036, 0, 1.545)], .019, "Scarf", 14, rf=lambda k: .019)
t = math.pi; xf(PARTS[s0:], Matrix.Translation((-.088, 0, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')); done("CoatRack")

# bolo escaneado no prato de pé
lathe([(0, 0), (.075, 0), (.078, .004), (.070, .010), (.022, .022), (.016, .040), (.016, .072), (.030, .086), (.150, .092), (.160, .098), (.161, .103), (.156, .104), (.146, .099), (0, .097)], "Ceramic", 64, .3)
g = scanned("carrot_cake"); xf(g, Matrix.Translation((0, 0, .097)) @ Matrix.Scale(1.08, 4))
for o in g: o.data.materials[0] = M("Cake")
done("CarrotCake")



# ---------------------------------------------------------------- balcão (mesmos nomes, origem e tamanho dos antigos)
def crisp(o, ang=.6):                              # quina viva em malha lisa: separa as arestas
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.split_edges(bm, edges=[e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > ang]); bm.to_mesh(o.data); bm.free(); return o
def turn(prof, mat, at=(0, 0, 0), rot=None, seg=48, f=None, uvs=.3): o = crisp(lathe(prof, mat, seg, uvs, f)); o.data.transform(Matrix.Translation(at) @ (rot or Matrix())); return o
RX = Matrix.Rotation(math.pi / 2, 4, 'X')          # eixo Z -> -Y (frente)
def label(s, at, size, mat, rot=None):
    cu = bpy.data.curves.new("t", 'FONT'); cu.body = s; cu.size = size; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.resolution_u = 4; t = bpy.data.objects.new("t", cu); COL.objects.link(t); me = bpy.data.meshes.new_from_object(t); bpy.data.objects.remove(t)
    me.materials.clear(); me.materials.append(M(mat)); me.transform(Matrix.Translation(at) @ (rot or Matrix()) @ RX); o = bpy.data.objects.new("l", me); COL.objects.link(o)
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    return reg(o)
CUP = [(0, .004), (.019, .004), (.020, 0), (.023, 0), (.024, .005), (.033, .018), (.039, .036), (.0415, .060), (.0410, .0615), (.0395, .060), (.037, .036), (.031, .020), (.021, .009), (0, .008)]
def cup(at, yaw, flip=False):
    s0 = len(PARTS); lathe(CUP, "Ceramic", 40, .3); tube([(.036, 0, .050), (.050, 0, .053), (.061, 0, .046), (.062, 0, .034), (.053, 0, .023), (.034, 0, .020)], .0042, "Ceramic", 10)
    xf(PARTS[s0:], Matrix.Translation(at) @ (Matrix.Translation((0, 0, .0615)) @ Matrix.Rotation(math.pi, 4, 'X') if flip else Matrix()) @ Matrix.Rotation(yaw, 4, 'Z'))
SAU = [(0, .003), (.030, .003), (.032, 0), (.036, 0), (.038, .003), (.062, .012), (.067, .0165), (.0665, .018), (.060, .0145), (.036, .0062), (.026, .0050), (0, .0050)]
for j, (n, sd) in enumerate(((3, .3), (2, 1.9))):   # pilhas de xícara sobre pires
    x = -.08 + j * .16; z = 0
    for i in range(4): turn(SAU, "Ceramic", (x + random.uniform(-.002, .002), random.uniform(-.002, .002), z), None, 56); z += .0062
    for i in range(n): cup((x + random.uniform(-.0015, .0015), random.uniform(-.0015, .0015), z + .001), sd + i * .9 + random.uniform(-.2, .2)); z += .040
done("CupStack")

# expresso de 2 grupos, inox escovado
box(-.36, .36, -.20, .25, .02, .075, "PlasticBlack", .008); [turn([(0, 0), (.018, 0), (.020, .02), (0, .02)], "PlasticBlack", (x, y, 0), None, 20) for x in (-.31, .31) for y in (-.15, .20)]
box(-.35, .35, -.05, .24, .075, .30, "Steel", .006); box(-.36, .36, -.23, .25, .30, .455, "Steel", .018)
for s in (-1, 1): box(min(s * .345, s * .365), max(s * .345, s * .365), -.21, .25, .03, .44, "PlasticBlack", .008)
box(-.335, .335, -.30, -.05, .055, .078, "Steel", .006); box(-.32, .32, -.288, -.06, .0775, .079, "MetalBlack", 0)
for i in range(27): box(-.318 + i * .024, -.312 + i * .024, -.288, -.06, .079, .083, "Chrome", .001)
for k in (-1, 1):
    x = k * .16; turn([(0, 0), (.043, 0), (.047, .004), (.047, .040), (.040, .052), (0, .052)], "Chrome", (x, -.165, .250), None, 40); turn([(0, 0), (.020, 0), (.034, .006), (.039, .012), (.039, .030), (0, .030)], "Chrome", (x, -.165, .222), None, 40)
    tube([(x, -.200, .238), (x, -.235, .237)], .0085, "Chrome", 14); tube([(x, -.232, .237), (x, -.250, .236), (x, -.300, .232), (x, -.345, .226), (x, -.352, .225)], .012, "PlasticBlack", 16, rf=lambda q: .0105 + .0045 * math.sin(q * 2.6) * (q < .97))
    for d in (-.012, .012): tube([(x, -.165, .226), (x + d, -.165, .214), (x + d, -.166, .200)], .0045, "Chrome", 10)
    turn([(0, .004), (.026, .004), (.026, .010), (.031, .010), (.033, .004), (.033, 0)][::-1], "Chrome", (x, -.2295, .385), RX, 36); turn([(.0259, .0045), (0, .0045)], "Paper", (x, -.2295, .385), RX, 36)
    for a in range(9): q = math.radians(-130 + a * 32.5); box(x + math.sin(q) * .020 - .0006, x + math.sin(q) * .020 + .0006, -.2345, -.2341, .385 + math.cos(q) * .020 - .0022, .385 + math.cos(q) * .020 + .0022, "PlasticBlack", 0)
    s0 = len(PARTS); box(-.0009, .0009, -.0012, -.0004, -.004, .019, "Red", 0); xf(PARTS[s0:], Matrix.Translation((x, -.2342, .385)) @ Matrix.Rotation(.7 * k, 4, 'Y'))
    for b in range(4): turn([(0, 0), (.0085, 0), (.0085, .004), (.007, .0055), (0, .0055)], "Chrome", (x - .036 + b * .024, -.2295, .330), RX, 20)
    turn([(0, 0), (.021, 0), (.022, .004), (.020, .022), (.016, .026), (0, .026)], "PlasticBlack", (k * .305, -.2295, .365), RX, 12); tube([(k * .305, -.215, .30), (k * .305, -.225, .285), (k * .312, -.245, .20), (k * .315, -.250, .115)], .0048, "Chrome", 12); tube([(k * .309, -.239, .225), (k * .3125, -.246, .17)], .008, "PlasticBlack", 12)
label("GRÃO DO PORTO", (0, -.2306, .385), .022, "PlasticBlack")
for y in (-.19, .22): tube([(-.33, y, .492), (.33, y, .492)], .004, "Chrome", 10); [tube([(x, y, .452), (x, y, .493)], .0035, "Chrome", 8) for x in (-.33, -.11, .11, .33)]
for x in (-.33, .33): tube([(x, -.19, .492), (x, .22, .492)], .004, "Chrome", 10)
for i in range(6):
    for j in range(3): cup((-.26 + i * .104 + random.uniform(-.004, .004), -.12 + j * .115, .4555), random.uniform(0, 6.2), True)
done("EspressoMachine")

# moedor: corpo inclinado, funil fumê com grãos de verdade
box(-.088, .088, -.115, .105, 0, .030, "MetalBlack", .008); box(-.072, .072, -.030, .098, .025, .325, "MetalBlack", .016); box(-.066, .066, -.075, -.02, .205, .318, "MetalBlack", .014)
turn([(0, 0), (.060, 0), (.062, .004), (.062, .022), (.058, .026), (0, .026)], "Steel", (0, .010, .325), None, 48)
turn([(.040, .350), (.042, .352), (.078, .425), (.0795, .505), (.0785, .505), (.077, .426), (.041, .354)], "SmokeGlass", (0, .010, 0), None, 48); turn([(0, .505), (.083, .505), (.084, .509), (.082, .520), (.03, .524), (.018, .526), (.017, .540), (0, .541)], "PlasticBlack", (0, .010, 0), None, 48)
turn([(0, .352), (.039, .356), (.074, .425), (.0745, .455), (0, .462)], "Beans", (0, .010, 0), None, 32)
for i in range(210):
    q = random.uniform(0, 6.283); hh = random.random(); 
    if i < 90: r, z = .071 * math.sqrt(hh), .461
    else: z = .372 + .086 * hh; r = min(.0745, .040 + .036 * (z - .354) / .071) - .002
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=1); bm.loops.layers.uv.new("UVMap"); me = bpy.data.meshes.new("g"); bm.to_mesh(me); bm.free(); me.materials.append(M("Beans")); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); me.transform(Matrix.Translation((math.cos(q) * r, .010 + math.sin(q) * r, z)) @ Matrix.Rotation(random.uniform(0, 6.3), 4, 'Z') @ Matrix.Rotation(random.uniform(-1.4, 1.4) if i < 90 else random.uniform(0, 6.3), 4, 'X') @ Matrix.Diagonal((.0042, .0060, .0033, 1))); so = bpy.data.objects.new("g", me); COL.objects.link(so); reg(so)
turn([(0, 0), (.024, 0), (.026, .003), (.026, .012), (.023, .016), (0, .016)], "Chrome", (0, -.075, .275), RX, 36); box(-.0015, .0015, -.0925, -.0905, .278, .297, "Red", 0)
turn([(.010, 0), (.012, .03), (.020, .055), (0, .055)], "MetalBlack", (0, -.070, .155), None, 24)
for x in (-.026, .026): tube([(x, -.028, .115), (x, -.095, .112), (x * .9, -.104, .116)], .0042, "Chrome", 10)
turn([(0, 0), (.040, 0), (.043, .003), (.043, .010), (.041, .011), (.039, .005), (0, .004)], "Steel", (0, -.065, .030), None, 36); label("GRÃO", (0, -.0755, .228), .016, "Paper")
done("Grinder")

# caixa: monitor num braço, maquininha com teclas
turn([(0, 0), (.085, 0), (.088, .003), (.087, .010), (.080, .014), (0, .015)], "MetalBlack", (0, .025, 0), None, 56); tube([(0, .040, .010), (0, .042, .08), (0, .040, .15), (0, .022, .215)], .013, "MetalBlack", 20)
s0 = len(PARTS); box(-.135, .135, -.004, .008, -.092, .092, "PlasticBlack", .0055); box(-.050, .050, .007, .018, -.045, .045, "PlasticBlack", .005); box(-.1275, .1275, -.0046, -.0040, -.0845, .0845, "Screen", 0)
ul = PARTS[-1].data.uv_layers[0]
for l in PARTS[-1].data.loops: c_ = PARTS[-1].data.vertices[l.vertex_index].co; ul.data[l.index].uv = (c_.x / .255 + .5, c_.z / .169 + .5)
turn([(0, 0), (.006, 0), (.006, .0008), (0, .0008)], "Chrome", (.112, .0082, .072), Matrix.Rotation(-math.pi / 2, 4, 'X'), 20); xf(PARTS[s0:], Matrix.Translation((0, .003, .235)) @ Matrix.Rotation(math.radians(-15), 4, 'X'))
tube([(0, .048, .012), (.02, .085, .004), (.05, .10, .004), (.09, .098, .004)], .0028, "PlasticBlack", 8)
s0 = len(PARTS); box(-.040, .040, -.080, .080, 0, .026, "PlasticBlack", .009); box(-.036, .036, .030, .078, .022, .034, "PlasticBlack", .007); box(-.0295, .0295, .036, .070, .0339, .0345, "Lcd", 0)
for r in range(5):
    for c_ in range(3): box(-.0295 + c_ * .0205, -.0120 + c_ * .0205, .012 - r * .0165, .0235 - r * .0165, .0255, .0285, ("KeyRed", "KeyYellow", "KeyGreen")[c_] if r == 4 else "Key", .0018)
box(-.026, .026, -.094, -.076, .010, .0125, "Card", .0008); xf(PARTS[s0:], Matrix.Translation((.22, .01, .004)) @ Matrix.Rotation(math.radians(5), 4, 'X') @ Matrix.Rotation(math.radians(-14), 4, 'Z'))
done("PosTerminal")

# caixinha: pote de vidro com moedas e notas
turn([(0, .004), (.036, .004), (.040, 0), (.043, .004), (.0455, .012), (.0455, .098), (.041, .110), (.0405, .122), (.043, .124), (.0425, .127), (.039, .126), (.0385, .110), (.0430, .096), (.0430, .012), (0, .008)], "JarGlass", (0, 0, 0), None, 48)
for i in range(46):
    r = .030 * math.sqrt(random.random()); q = random.uniform(0, 6.28); turn([(0, 0), (.0118, 0), (.0122, .0004), (.0122, .0016), (.0118, .0020), (0, .0020)], random.choice(("Brass", "Brass", "Chrome")), (math.cos(q) * r, math.sin(q) * r, .010 + i * .00075), Matrix.Rotation(random.uniform(-.5, .5), 4, 'X') @ Matrix.Rotation(random.uniform(-.5, .5), 4, 'Y'), 16)
for i, m_ in enumerate(("NoteBlue", "NoteGreen", "NotePink")):
    V, F, U = [], [], []; q = i * 2.1; 
    for a in range(9):
        for b in range(9): u, v = a / 8 - .5, b / 8; V.append((u * .034, .006 * math.sin(u * 7 + v * 5 + i) + .010 * v, .035 + v * .105))
    for a in range(8):
        for b in range(8): k = a * 9 + b; F.append((k, k + 9, k + 10, k + 1)); U += [(a / 8, b / 8), ((a + 1) / 8, b / 8), ((a + 1) / 8, (b + 1) / 8), (a / 8, (b + 1) / 8)]
    o = mesh("n", V, F, U, m_, True); k = o.data.copy(); k.flip_normals(); k.transform(Matrix.Translation((0, .0003, 0))); p2 = bpy.data.objects.new("n2", k); COL.objects.link(p2); reg(p2); xf(PARTS[-2:], Matrix.Rotation(q, 4, 'Z') @ Matrix.Translation((0, .006, 0)) @ Matrix.Rotation(.12 * (i - 1), 4, 'Y'))
V, F, U = [], [], []
for a in range(17): q = -math.pi / 2 + (a / 16 - .5) * 1.75; [V.append((math.cos(q) * .0459, math.sin(q) * .0459, z)) for z in (.036, .082)]
for a in range(16): F.append((2 * a, 2 * a + 2, 2 * a + 3, 2 * a + 1)); U += [(a / 16, 0), ((a + 1) / 16, 0), ((a + 1) / 16, 1), (a / 16, 1)]
mesh("rot", V, F, U, "TipLabel", True); done("TipCan")

# porta-guardanapo de inox com papel de verdade
for s in (-1, 1): box(-.072, .072, min(s * .034, s * .037), max(s * .034, s * .037), .004, .092, "Steel", .001)
box(-.076, .076, -.042, .042, 0, .006, "Steel", .002); tube([(-.066, -.0355, .090), (-.066, -.0355, .104), (0, -.0355, .108), (.066, -.0355, .104), (.066, -.0355, .090)], .0022, "Chrome", 8)
for i in range(34): y = -.031 + i * .00185; j = random.uniform(-.0012, .0012); box(-.065 + j, .065 + j, y, y + .0011, .007, .112 + random.uniform(-.0015, .0020) + (.010 if i == 20 else 0), "Paper", 0)
done("NapkinBox")

# leiteira de inox com bico e alça
def spout(t, r, z): d = math.cos(t); return r + max(0, d) ** 14 * .020 * max(0, (z - .075) / .045) ** 1.5
turn([(0, 0), (.040, 0), (.043, .003), (.044, .02), (.041, .055), (.034, .085), (.034, .105), (.037, .120), (.0355, .120), (.0325, .105), (.0325, .086), (.039, .055), (.042, .02), (0, .006)], "Chrome", (0, 0, 0), None, 72, spout); tube([(-.033, 0, .106), (-.050, 0, .110), (-.066, 0, .098), (-.070, 0, .070), (-.063, 0, .044), (-.042, 0, .034)], .0048, "Chrome", 12); done("MilkPitcher")

# pão de queijo: cesto de palha enrolada, papel e pãezinhos irregulares
turn([(0, .006), (.110, .006)][::-1], "Rope", (0, 0, 0), None, 40, None, .27)
for i in range(7): R_ = .112 + .0035 * i; tube([(math.cos(q) * R_, math.sin(q) * R_, .007 + i * .0098) for q in np.linspace(0, 2 * math.pi, 57)], .0062, "Rope", 9)
for i in range(120): q = i / 120 * 2 * math.pi; z = (i % 6) * .0098 + .012; R_ = .112 + .0035 * (z / .0098) + .0055; tube([(math.cos(q) * R_, math.sin(q) * R_, z - .006), (math.cos(q + .02) * (R_ + .0022), math.sin(q + .02) * (R_ + .0022), z), (math.cos(q + .04) * R_, math.sin(q + .04) * R_, z + .006)], .0016, "Rope", 5)
turn([(.114, .062), (.108, .035), (.09, .018), (0, .014)], "Paper", (0, 0, 0), None, 64, lambda t, r, z: r * (1 + .02 * math.sin(11 * t)) if z > .02 else r)
from mathutils import noise as NO
for i, (x, y, z) in enumerate([(math.cos(k * 1.0472) * .066, math.sin(k * 1.0472) * .066, .044) for k in range(6)] + [(0, 0, .046)] + [(math.cos(k * 2.0944 + .5) * .037, math.sin(k * 2.0944 + .5) * .037, .086) for k in range(3)]):
    bm = bmesh.new(); bm.loops.layers.uv.new("UVMap"); bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=22, radius=1, calc_uvs=True); o_ = Vector((i * 3.1, 1.7, i))
    for v in bm.verts: n_ = NO.noise(v.co * 1.3 + o_) * .10 + NO.noise(v.co * 4 + o_) * .030 - max(0, .05 - abs(NO.noise(v.co * 2.2 + o_ * 2))) * .9 * max(0, v.co.z); v.co *= 1 + n_; v.co.z = max(v.co.z, -.72) * .80
    me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free(); me.uv_layers[0].name = "UVMap"; me.materials.append(M("CheeseBread")); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); me.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(i * 1.3, 4, 'Z') @ Matrix.Rotation(random.uniform(-.25, .25), 4, 'X') @ Matrix.Scale(random.uniform(.0315, .0350), 4)); so = bpy.data.objects.new("p", me); COL.objects.link(so); reg(so)
done("PaoDeQueijo")

# pendente: cúpula de metal esmaltado, soquete de latão, lâmpada; origem = altura da luz
turn([(.020, .160), (.030, .150), (.050, .143), (.085, .128), (.125, .095), (.155, .050), (.168, .010), (.172, .008), (.172, .002), (.168, .000)][::-1], "MetalBlack", (0, 0, 0), None, 72); turn([(.018, .156), (.030, .146), (.050, .139), (.085, .124), (.123, .092), (.152, .048), (.165, .008), (.168, .000)], "LampInside", (0, 0, 0), None, 72)
turn([(.0, .085), (.017, .085), (.019, .090), (.019, .150), (.021, .156), (.021, .185), (.016, .195), (.006, .205), (0, .206)], "Brass", (0, 0, 0), None, 32); turn([(0, .010), (.012, .012), (.025, .020), (.031, .034), (.031, .046), (.025, .062), (.017, .076), (.0165, .088), (0, .088)], "Bulb", (0, 0, 0), None, 32)
tube([(0, 0, .20), (0, 0, .36), (0, 0, .515)], .0032, "PlasticBlack", 8); turn([(0, .500), (.048, .500), (.052, .505), (.052, .518), (0, .518)], "MetalBlack", (0, 0, 0), None, 36); done("CafePendant")

def tex_bar():
    n = 1024; b = np.random.default_rng(3).normal(size=(n, 1)).astype(np.float32) * np.ones((1, n), np.float32); b = b + fnoise(n, 1, 6, 8) * .3; sm = fnoise(n, 2, 24, 9)
    save(srgb(lin(np.array((186, 184, 178)) / 255) * (1 + b[..., None] * .025 + sm[..., None] * .03)), "Steel_BaseColor"); save(nrm(b * .000004, .3 / n), "Steel_Normal"); save(ms(.34 + b * .02 + np.clip(sm, 0, 3) * .05, 1.0), "Steel_MS")
    a, c = fnoise(n, 2, 12, 21), fnoise(n, 20, 160, 22); t = np.clip(.5 + a * .22 + c * .10, 0, 1)[..., None]; yy = np.linspace(0, 1, n)[:, None, None]
    top = np.clip((yy - .45) * 1.6, 0, 1) * np.clip(t * 1.5, 0, 1); col = lin(np.array((232, 200, 128)) / 255) * (1 - top) + lin(np.array((186, 116, 48)) / 255) * top; col = np.where((c > 1.7)[..., None], col * .55, col); save(srgb(col), "CheeseBread_BaseColor"); save(nrm((a * .3 + c * .2) * .0012, .1 / n), "CheeseBread_Normal"); save(ms(.62 + c * .05), "CheeseBread_MS")
    W_, H_ = 512, 340; s = np.zeros((H_, W_, 3), np.float32) + np.array((.09, .11, .13)); R2 = np.random.default_rng(5)
    s[-34:, :] = (.42, .22, .12); s[14:-46, 340:498] = (.16, .19, .22)
    pal = [(.55, .35, .20), (.65, .52, .30), (.30, .42, .34), (.48, .28, .26)]
    for r in range(3):
        for k in range(4): y0, x0 = 22 + r * 92, 14 + k * 80; s[y0:y0 + 80, x0:x0 + 70] = pal[(r * 3 + k) % 4]; s[y0 + 8:y0 + 15, x0 + 8:x0 + 8 + int(R2.integers(25, 52))] = (.92, .90, .84)
    for r in range(8): y0 = 270 - r * 20; s[y0:y0 + 6, 350:350 + int(R2.integers(50, 95))] = (.75, .76, .76); s[y0:y0 + 6, 462:488] = (.75, .76, .76)
    s[22:56, 350:488] = (.24, .55, .32); save(s, "Screen_BaseColor")
    # etiqueta da caixinha: caneta em papel kraft
    cu = bpy.data.curves.new("k", 'FONT'); cu.body = "CAIXINHA\nobrigado! :)"; cu.size = .30; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.space_line = .95; fp = "C:/Windows/Fonts/Inkfree.ttf"
    if os.path.exists(fp): cu.font = bpy.data.fonts.load(fp)
    t_ = bpy.data.objects.new("k", cu); COL.objects.link(t_); SC = bpy.context.scene; SC.render.engine = 'CYCLES'; SC.cycles.samples = 16; SC.cycles.device = 'CPU'; m = bpy.data.materials.new("k"); m.use_nodes = True; m.node_tree.nodes.clear(); e = m.node_tree.nodes.new("ShaderNodeEmission"); u = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); m.node_tree.links.new(e.outputs[0], u.inputs[0]); cu.materials.append(m)
    cm = bpy.data.objects.new("kc", bpy.data.cameras.new("kc")); cm.data.type = 'ORTHO'; cm.data.ortho_scale = 1.75; cm.location = (0, 0, 2); COL.objects.link(cm); old = SC.camera; SC.camera = cm; hid = [(o, o.hide_render) for o in OBS]; [setattr(o, "hide_render", True) for o in OBS]
    SC.render.film_transparent = True; SC.render.resolution_x, SC.render.resolution_y = 1024, 586; SC.view_settings.view_transform = 'Raw'; SC.render.filepath = f"{TEX}/_k.png"; bpy.ops.render.render(write_still=True); ink = load(f"{TEX}/_k.png")[..., 3]; os.remove(f"{TEX}/_k.png")
    [setattr(o, "hide_render", h) for o, h in hid]; SC.render.film_transparent = False; bpy.data.objects.remove(t_); bpy.data.objects.remove(cm); SC.camera = old
    g = fnoise(1024, 3, 200, 31)[:586]; g2 = fnoise(1024, 60, 400, 32)[:586]; pap = lin(np.array((196, 160, 112)) / 255) * (1 + g[..., None] * .05 + g2[..., None] * .05); k = np.clip(ink * (.88 + g2 * .10), 0, 1)[..., None]; save(srgb(pap * (1 - k) + lin(np.array((34, 26, 24)) / 255) * k), "TipLabel_BaseColor")
    print("BAR TEX OK")
tex_bar()
if not os.environ.get("SEMTEX"): tex()
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False)
ONLY = os.environ.get("SO", "").split()
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr_ = bpy.context.preferences.addons["cycles"].preferences; pr_.compute_device_type = 'CUDA'; pr_.get_devices(); [setattr(d, "use", True) for d in pr_.devices]; SC.cycles.device = 'GPU'
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]; n = n.removeprefix("S_"); f = f"{TEX}/{n}_BaseColor.png"
        PL = {"LampInside": (.8, .75, .65, 0, .5), "Bulb": (1, .8, .5, 0, .3), "PlasticBlack": (.03, .03, .032, 0, .4), "Chrome": (.75, .75, .76, 1, .12), "Red": (.6, .04, .03, 0, .4), "Paper": (.78, .75, .68, 0, .9), "SmokeGlass": (.10, .07, .05, 0, .08), "Beans": (.075, .032, .016, 0, .38), "Lcd": (.30, .42, .34, 0, .2), "Key": (.35, .35, .36, 0, .5), "KeyRed": (.6, .06, .05, 0, .5), "KeyYellow": (.75, .55, .06, 0, .5), "KeyGreen": (.07, .42, .12, 0, .5), "Card": (.08, .16, .42, 0, .3), "JarGlass": (.8, .85, .85, 0, .05), "NoteBlue": (.24, .42, .55, 0, .85), "NoteGreen": (.38, .48, .26, 0, .85), "NotePink": (.58, .36, .34, 0, .85), "Brass": (.62, .47, .24, 1, .35), "Ceramic": (.8, .78, .73, 0, .25)}
        if n in PL: q = PL[n]; p.inputs["Base Color"].default_value = (*q[:3], 1); p.inputs["Metallic"].default_value = q[3]; p.inputs["Roughness"].default_value = q[4]
        if "Glass" in n: p.inputs["Alpha"].default_value = .2
        if n in PL: continue
        if n == "Steel": p.inputs["Metallic"].default_value = 1
        if n == "MetalBlack": p.inputs["Base Color"].default_value = (.02, .02, .022, 1); p.inputs["Roughness"].default_value = .5
        if os.path.exists(f):
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f, check_existing=False); nt.links.new(t.outputs[0], p.inputs["Base Color"])
            if n in ("Fern", "LeavesBig"): nt.links.new(t.outputs[1], p.inputs["Alpha"])
        g_ = f"{TEX}/{'Cloth' if n in ('Rope', 'Scarf', 'Umbrella') else n[:17] if n.startswith('book') else n}_Normal.png"
        if os.path.exists(g_): t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(g_, check_existing=False); t.image.colorspace_settings.name = 'Non-Color'; k = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs[0], k.inputs[1]); nt.links.new(k.outputs[0], p.inputs["Normal"])
        p.inputs["Roughness"].default_value = .6
    w = bpy.data.worlds.new("w"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .6, .7, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .6; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; sun.data.angle = .1; sun.rotation_euler = (.7, .3, .4); COL.objects.link(sun)
    SC.render.film_transparent = False; SC.cycles.device = "GPU"; SC.cycles.samples = 32; SC.cycles.use_denoising = True; SC.render.resolution_x = SC.render.resolution_y = 640; SC.view_settings.view_transform = 'AgX'; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.clip_start = .01
    for o in OBS:
        for q in OBS: q.hide_render = q is not o
        v = np.array([k.co[:] for k in o.data.vertices]); c = Vector((v.min(0) + v.max(0)) / 2); R_ = float(np.linalg.norm(v.max(0) - v.min(0))) / 2; d = Vector((.35, -1, .30)).normalized() if o.name != "CafeRug" else Vector((0, -.6, 1)).normalized()
        if o.name == "CafeCrown" or (ONLY and o.name not in ONLY): continue
        cam.data.lens = 50; cam.location = c + d * R_ * 2.9; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/dec_{o.name}.png"; bpy.ops.render.render(write_still=True)
print("DECOR OK")
