"""Realismo dos NPCs (2026-12-20). Pedido: pele com microdetalhe, rosto legível no close (olhos com reflexo, lábios,
oclusão em volta dos olhos), roupa com materiais distintos, AO, tudo sem trocar malha nem rig.

Os atlas da Meshy picotam o rosto em vários pedaços de UV, então as regiões são decididas em 3D (posição real no
"quadro do rosto": centro da cabeça, frente, lado, cima) e assadas de volta na UV original. Mesmo FBX, mesmo rig.

Uso: blender -b --python npc_realism.py -- inspect <Nome> <saida>
     blender -b --python npc_realism.py -- make    <Nome> <saida>     (lê Blender/npc_realism/<Nome>.json)
     blender -b --python npc_realism.py -- tiles   -    <saida>        (poros e tom de pele, compartilhados)
Saídas do make em <saida>/: <Nome>_BaseColorReal.png (4096), _MSReal.png, _Occlusion.png, _DetailMask.png (2048),
mais máscaras de conferência (dbg_*.png).
"""
import bpy, sys, os, json, math
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
MODE, NAME, OUT = argv[0], argv[1], argv[2]
os.makedirs(OUT, exist_ok=True)
ROOT = "C:/Users/sageo/Documents/TheDelivery/Assets/_Project"
CFG_DIR = "C:/Users/sageo/Documents/TheDelivery/Blender/npc_realism"


def save_img(arr, path, alpha=False, noncolor=True):
    """arr: HxWx(1|3|4) float 0..1, linha 0 = baixo (convenção do Blender)."""
    h, w = arr.shape[:2]
    if arr.ndim == 2:
        arr = arr[..., None]
    c = arr.shape[2]
    px = np.ones((h, w, 4), dtype=np.float32)
    if c == 1:
        px[..., :3] = arr
    else:
        px[..., :c] = arr[..., :c]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=False)
    if noncolor:
        im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel())
    im.filepath_raw = path; im.file_format = 'PNG'
    if not alpha:
        im.alpha_mode = 'NONE'
    im.save()
    bpy.data.images.remove(im)


def load_img(path, size=None, noncolor=True):
    im = bpy.data.images.load(path)
    if noncolor:
        im.colorspace_settings.name = 'Non-Color'
    if size and (im.size[0] != size):
        im.scale(size, size)
    w, h = im.size
    px = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    return px.reshape(h, w, 4)


def wrap_grad(hm):
    gx = (np.roll(hm, -1, 1) - np.roll(hm, 1, 1)) * 0.5
    gy = (np.roll(hm, -1, 0) - np.roll(hm, 1, 0)) * 0.5
    return gx, gy


# ------------------------------------------------------------------ texturas compartilhadas (poros e tom)
if MODE == "tiles":
    rng = np.random.default_rng(7)
    S = 1024
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    h = np.zeros((S, S), np.float32)
    # poros: covinhas gaussianas espalhadas (com borda envolvente para repetir sem emenda)
    n = 5200
    cx = rng.uniform(0, S, n); cy = rng.uniform(0, S, n); rr = rng.uniform(1.1, 2.6, n); dd = rng.uniform(0.5, 1.0, n)
    for x0, y0, r0, d0 in zip(cx, cy, rr, dd):
        x1, x2 = int(x0 - 4 * r0), int(x0 + 4 * r0) + 1
        y1, y2 = int(y0 - 4 * r0), int(y0 + 4 * r0) + 1
        ix = np.arange(x1, x2) % S; iy = np.arange(y1, y2) % S
        gx, gy = np.meshgrid(np.arange(x1, x2) - x0, np.arange(y1, y2) - y0)
        h[np.ix_(iy, ix)] -= d0 * np.exp(-(gx * gx + gy * gy) / (2 * r0 * r0))
    # microrrelevo da pele: ruído fino + rugas finas cruzadas (baixo contraste), tudo periódico em S
    def pnoise(freq, amp):
        out = np.zeros((S, S), np.float32)
        for _ in range(6):
            kx, ky = rng.integers(-freq, freq + 1, 2)
            ph = rng.uniform(0, 2 * np.pi)
            out += np.cos(2 * np.pi * (kx * xx + ky * yy) / S + ph)
        return out * amp / 6
    for f, a in ((6, 0.10), (14, 0.07), (31, 0.05), (63, 0.04)):
        h += pnoise(f, a)
    fine = rng.normal(0, 1, (S, S)).astype(np.float32)
    fine = (fine + np.roll(fine, 1, 0) + np.roll(fine, 1, 1) + np.roll(np.roll(fine, 1, 0), 1, 1)) * 0.25
    h += fine * 0.06
    gx, gy = wrap_grad(h)
    k = 2.2
    nx, ny, nz = -gx * k, -gy * k, np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], -1)
    save_img(nrm, f"{OUT}/SkinPores_Normal.png")
    # tom: manchas suaves e capilares avermelhados, em torno do cinza neutro (×2 da URP: 0,5 sRGB = sem mudança)
    m = pnoise(3, 1.0) * 0.6 + pnoise(9, 1.0) * 0.4
    m = m / (np.abs(m).max() + 1e-6)
    red = np.clip(pnoise(17, 1.0), 0, None); red = red / (red.max() + 1e-6)
    base = 0.5 + m * 0.035
    col = np.stack([base + red * 0.018, base - red * 0.012, base - red * 0.01], -1)
    save_img(col, f"{OUT}/SkinMottle_Albedo.png", noncolor=False)
    print("TILES OK")
    sys.exit(0)

# ------------------------------------------------------------------ modelo
SRC = {
    "OldLadyAttendant": ("Models/OldLadyAttendant.fbx", "Textures/OldLadyAttendant/OldLadyAttendant"),
    "OldManDrinkingCoffee": ("Models/OldManDrinkingCoffee.fbx", "Textures/OldManDrinkingCoffee/OldManDrinkingCoffee"),
    "StudentPlaying": ("Models/StudentPlaying.fbx", "Textures/StudentPlaying/StudentPlaying"),
    "Marina": ("Models/Marina_Walking.fbx", "Textures/Marina/Marina"),
    "Andre": ("Models/Andre.fbx", "Textures/Andre/Andre"),
    "Neighbor": ("Animation/BreathingIdle.fbx", "Textures/Neighbor/Neighbor"),
    "Antagonist": ("Animation/StandardIdle.fbx", "Textures/Antagonist/Antagonist"),
    "Janitor": ("Animation/Janitor_Idle.fbx", "Textures/Janitor/Janitor"),
    "Shadow": ("Models/Shadow_Base.fbx", "Textures/Shadow/Shadow"),
}
fbx, texp = SRC[NAME]
TEXP = f"{ROOT}/{texp}"


def tex_file(suffix):
    for ext in (".png", ".jpg"):
        if os.path.exists(TEXP + suffix + ext):
            return TEXP + suffix + ext
    return None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f"{ROOT}/{fbx}", use_anim=False)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
bones = [b.name for b in arm.data.bones]


def find_bone(*keys, avoid=()):
    for k in keys:
        for b in bones:
            lb = b.lower()
            if k in lb and not any(a in lb for a in avoid):
                return b
    return None


bH = find_bone("head", avoid=("top", "end"))
bTop = find_bone("headtop", "head_end", "headend", "top_end")
bNeck = find_bone("neck")
bL = find_bone("lefthand", "hand_l", "l_hand", "left_hand")
bR = find_bone("righthand", "hand_r", "r_hand", "right_hand")
scale_fix = 1.0


def bpos(n):
    return arm.matrix_world @ arm.data.bones[n].head_local


# malha solta e com transformações aplicadas (coords de objeto = mundo, em metros)
mw = body.matrix_world.copy()
body.parent = None
body.matrix_world = mw
for mm in list(body.modifiers):
    body.modifiers.remove(mm)
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
dims = body.dimensions.copy()
K = 100.0 if dims.z < 0.1 else (0.01 if dims.z > 50 else 1.0)   # Meshy chega 100× menor
if K != 1.0:
    body.scale = (K, K, K); bpy.ops.object.transform_apply(scale=True)
    dims = body.dimensions.copy()
HEAD = bpos(bH) * K
TOP = bpos(bTop) * K
LH, RH = bpos(bL) * K, bpos(bR) * K
vco = np.empty(len(body.data.vertices) * 3, np.float32); body.data.vertices.foreach_get("co", vco); vco = vco.reshape(-1, 3)

# centro e raio da cabeça pelos vértices acima do pescoço
top_z = vco[:, 2].max()
hv = vco[vco[:, 2] > HEAD.z]
hc = np.array([np.median(hv[:, 0]), np.median(hv[:, 1]), (HEAD.z + top_z) * 0.5])
head_r = (top_z - HEAD.z) * 0.62
# frente: perpendicular ao eixo das mãos, no lado em que a cabeça avança mais (nariz)
ax = np.array([LH.x - RH.x, LH.y - RH.y, 0.0]); ax /= np.linalg.norm(ax)
perp = np.array([-ax[1], ax[0], 0.0])
near = vco[(np.linalg.norm(vco - hc, axis=1) < head_r * 1.4) & (vco[:, 2] > hc[2] - head_r * 0.9) & (vco[:, 2] < hc[2] + head_r * 0.2)]
reach = [((near - hc) @ d).max() for d in (perp, -perp)]
F = perp if reach[0] > reach[1] else -perp
# A Meshy exporta o personagem olhando para −Y no Blender; o "nariz mais longe" falha com coque ou capuz
F = np.array([0.0, -1.0, 0.0])
U = np.array([0, 0, 1.0])
Sd = np.cross(U, F)   # para a direita de quem olha o rosto de frente fica -Sd
print("OSSOS", bones)
print(f"CABECA centro {np.round(hc, 4)} raio {head_r:.4f} frente {np.round(F, 3)} lado {np.round(Sd, 3)} altura total {dims.z:.3f}")

if not body.data.materials:
    body.data.materials.append(bpy.data.materials.new(NAME))
mat = body.data.materials[0]
mat.use_nodes = True
nt = mat.node_tree
for n in list(nt.nodes):
    nt.nodes.remove(n)
N = nt.nodes.new; L = nt.links.new


def img_node(path, noncolor=False):
    t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(path)
    if noncolor:
        t.image.colorspace_settings.name = 'Non-Color'
    return t


scn = bpy.context.scene
scn.render.engine = 'CYCLES'
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = 'CUDA'
    prefs.get_devices()
    for d in prefs.devices:
        d.use = True
    scn.cycles.device = 'GPU'
    print("CYCLES GPU", [d.name for d in prefs.devices if d.use])
except Exception as e:
    scn.cycles.device = 'CPU'
    print("CYCLES CPU", e)

# ------------------------------------------------------------------ cobertura da UV, preenchimento e normal
def bake_cover(R):
    """Texels realmente cobertos pela UV (assado de emissão sem margem; alfa = cobertura)."""
    prev = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output]
    cim = bpy.data.images.new("cov", R, R, alpha=True, float_buffer=False)
    cim.generated_color = (0, 0, 0, 0)
    e = nt.nodes.new("ShaderNodeEmission"); o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(e.outputs[0], o.inputs[0]); o.is_active_output = True
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = cim
    for n in nt.nodes:
        n.select = False
    tn.select = True; nt.nodes.active = tn
    for ob in scn.objects:
        ob.select_set(False)
    body.select_set(True); bpy.context.view_layer.objects.active = body
    scn.cycles.samples = 1
    old_margin = scn.render.bake.margin
    scn.render.bake.margin = 0
    bpy.ops.object.bake(type='EMIT')
    scn.render.bake.margin = old_margin
    cv = np.empty(R * R * 4, np.float32); cim.pixels.foreach_get(cv)
    for n in (e, o, tn):
        nt.nodes.remove(n)
    bpy.data.images.remove(cim)
    for n in prev:
        n.is_active_output = True
    cov = cv.reshape(R, R, 4)[..., 3] > 0.5
    print(f"COBERTURA {R}: {100 * cov.mean():.1f}% do atlas")
    return cov


def edge_dist(cov, band):
    dist = np.zeros(cov.shape, np.float32)
    cur = cov.copy()
    for i in range(1, band + 1):
        er = cur & np.roll(cur, 1, 0) & np.roll(cur, -1, 0) & np.roll(cur, 1, 1) & np.roll(cur, -1, 1)
        dist[cur & ~er] = i
        cur = er
    dist[cur] = band + 1
    return dist


def push_pull(arr, w):
    """Preenche os texels fora das ilhas (w = 0) com a cor das ilhas vizinhas, por pirâmide. Sem isso o filtro
    bilinear e o mip puxam o fundo preto do atlas para dentro das emendas (pontinhos escuros nas mechas e nas
    costuras do rosto)."""
    arr = arr.astype(np.float32)
    if arr.ndim == 2:
        arr = arr[..., None]
    w = w.astype(np.float32)
    levels = [(arr * w[..., None], w)]
    while levels[-1][1].shape[0] > 1:
        a, ww = levels[-1]
        h2 = a.shape[0] // 2
        levels.append((a.reshape(h2, 2, h2, 2, -1).sum((1, 3)), ww.reshape(h2, 2, h2, 2).sum((1, 3))))
    a, ww = levels[-1]
    col = a / np.maximum(ww, 1e-6)[..., None]
    for a, ww in reversed(levels[:-1]):
        up = np.repeat(np.repeat(col, 2, 0), 2, 1)
        t = np.clip(ww, 0, 1)[..., None]
        col = (a / np.maximum(ww, 1e-6)[..., None]) * t + up * (1 - t)
    return col


def sm_(x, a, b):
    t = np.clip((x - a) / (b - a + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def build_normal(R, cov, relief=None, relief_mask=None):
    """Normal final em R: o da Meshy (se houver) puxado para o plano perto das bordas da UV e onde inclina demais
    (lixo da Meshy), mais o relevo opcional (altura em R) somado por UDN nas regiões pedidas."""
    flat = np.array([0, 0, 1.0], np.float32)
    src = tex_file("_Normal")
    band = 6
    fade = sm_(edge_dist(cov, band), 1.0, band)
    flat_frac = 0.0
    if src:
        n = load_img(src, R)[..., :3] * 2 - 1
        n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-6
        w = fade * sm_(n[..., 2], 0.15, 0.55)
        flat_frac = 100 * float(((1 - w) * cov).sum()) / max(1, int(cov.sum()))
        n = n * w[..., None] + flat * (1 - w[..., None])
    else:
        n = np.zeros((R, R, 3), np.float32); n[..., 2] = 1
    if relief is not None:
        gx, gy = wrap_grad(relief)
        m = relief_mask * fade
        n[..., 0] -= gx * m
        n[..., 1] -= gy * m
    n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-6
    n[~cov] = flat
    print(f"NORMAL {'da Meshy limpo' if src else 'gerado da textura'}: {flat_frac:.1f}% achatado na borda | relevo de tecido {'sim' if relief is not None else 'não'}")
    return n


if MODE == "clean":
    cov = bake_cover(2048)
    save_img(build_normal(2048, cov) * 0.5 + 0.5, f"{OUT}/{NAME}_NormalClean.png")
    print("CLEAN OK")
    sys.exit(0)

# ------------------------------------------------------------------ inspect: fotos do rosto com o material da Meshy
if MODE == "inspect":
    base = img_node(tex_file("_BaseColor"))
    bsdf = N("ShaderNodeBsdfPrincipled")
    L(base.outputs[0], bsdf.inputs["Base Color"])
    if tex_file("_Roughness"):
        rough = img_node(tex_file("_Roughness"), True); L(rough.outputs[0], bsdf.inputs["Roughness"])
    else:
        bsdf.inputs["Roughness"].default_value = 0.6
    if tex_file("_Normal"):
        nimg = img_node(tex_file("_Normal"), True)
        nmap = N("ShaderNodeNormalMap"); L(nimg.outputs[0], nmap.inputs["Color"]); L(nmap.outputs[0], bsdf.inputs["Normal"])
    out = N("ShaderNodeOutputMaterial"); L(bsdf.outputs[0], out.inputs[0])
    scn.cycles.samples = 32
    scn.render.resolution_x = scn.render.resolution_y = 1000
    w = bpy.data.worlds.new("w"); scn.world = w; w.color = (0.12, 0.12, 0.13)
    key = bpy.data.objects.new("k", bpy.data.lights.new("k", 'AREA')); key.data.energy = 25; key.data.size = 0.8
    scn.collection.objects.link(key)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); scn.collection.objects.link(cam); scn.camera = cam
    c = Vector(hc)
    Fv, Sv = Vector(F), Vector(Sd)
    # frente em ortográfica: pixel (px, py) → lado s = (px/1000 − 0,5)·esc, cima u = (0,5 − py/1000)·esc (relativos ao centro)
    esc = head_r * 2.6
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = esc
    cam.location = c + Fv * 1.0
    cam.rotation_euler = (-Fv).to_track_quat('-Z', 'Y').to_euler()
    key.location = c + (Fv + Vector((0, 0, 0.4))).normalized() * 0.9
    key.rotation_euler = (c - key.location).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = f"{OUT}/inspect_front_ortho.png"; bpy.ops.render.render(write_still=True)
    print(f"ORTHO escala {esc:.4f} (s = (px/1000-0.5)*esc, u = (0.5-py/1000)*esc; +s = lado {np.round(Sd,3)} na imagem à DIREITA? ver eixos)")
    zmin = float(vco[:, 2].min())
    cam.data.ortho_scale = (top_z - zmin) * 1.04
    cam.location = Vector((hc[0], hc[1], (top_z + zmin) * 0.5)) + Fv * 3.0
    key.location = cam.location + Vector((0, 0, 0.6)); key.data.size = 2.5; key.data.energy = 120
    key.rotation_euler = (Vector((hc[0], hc[1], (top_z + zmin) * 0.5)) - key.location).to_track_quat("-Z", "Y").to_euler()
    scn.render.filepath = f"{OUT}/inspect_body.png"; bpy.ops.render.render(write_still=True)
    key.data.size = 0.8; key.data.energy = 25
    cam.data.type = 'PERSP'; cam.data.lens = 85
    for nm, d in (("tq", (Fv + Sv * 0.8).normalized()), ("tq2", (Fv - Sv * 0.8).normalized())):
        cam.location = c + d * 0.75
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        key.location = c + (d + Vector((0, 0, 0.5))).normalized() * 0.9
        key.rotation_euler = (c - key.location).to_track_quat('-Z', 'Y').to_euler()
        scn.render.filepath = f"{OUT}/inspect_{nm}.png"; bpy.ops.render.render(write_still=True)
    print("INSPECT OK")
    sys.exit(0)

# ------------------------------------------------------------------ make: assa posições/pesos/AO e compõe os mapas
cfg = json.load(open(f"{CFG_DIR}/{NAME}.json", encoding="utf-8"))
RES = cfg.get("res", 2048)

# pesos: cabeça+pescoço (R) e mãos+dedos (G) como atributo de cor
vg = {g.index: g.name.lower() for g in body.vertex_groups}
headish = {i for i, n in vg.items() if ("head" in n or "neck" in n)}
handish = {i for i, n in vg.items() if ("hand" in n or any(f in n for f in ("thumb", "index", "middle", "ring", "pinky", "finger")))}
wcol = np.zeros((len(body.data.vertices), 4), np.float32); wcol[:, 3] = 1
for v in body.data.vertices:
    for g in v.groups:
        if g.group in headish:
            wcol[v.index, 0] += g.weight
        elif g.group in handish:
            wcol[v.index, 1] += g.weight
wcol = np.clip(wcol, 0, 1)
attr = body.data.color_attributes.new("rw", 'FLOAT_COLOR', 'POINT')
attr.data.foreach_set("color", wcol.ravel())

tc = N("ShaderNodeTexCoord")
geo = N("ShaderNodeNewGeometry")
out = N("ShaderNodeOutputMaterial")
emi = N("ShaderNodeEmission")
L(emi.outputs[0], out.inputs[0])
scn.cycles.samples = 1
scn.render.bake.margin = 12
scn.render.bake.margin_type = 'EXTEND'
for o in scn.objects:
    o.select_set(False)
body.select_set(True); bpy.context.view_layer.objects.active = body


def bake_to_array(kind, setup, samples=1, res=RES):
    im = bpy.data.images.new("b_" + kind, res, res, alpha=True, float_buffer=True)
    im.generated_color = (0, 0, 0, 0)
    im.colorspace_settings.name = 'Non-Color'
    tn = N("ShaderNodeTexImage"); tn.image = im
    for n in nt.nodes:
        n.select = False
    tn.select = True; nt.nodes.active = tn
    setup()
    scn.cycles.samples = samples
    bpy.ops.object.bake(type=kind)
    px = np.empty(res * res * 4, np.float32); im.pixels.foreach_get(px)
    nt.nodes.remove(tn); bpy.data.images.remove(im)
    print("BAKE", kind)
    return px.reshape(res, res, 4)


# posição no quadro do rosto, normalizada pelo raio da cabeça: R = lado, G = cima, B = frente (0,5 = centro, ±2 raios)
def setup_pos():
    sep = N("ShaderNodeVectorMath"); sep.operation = 'SUBTRACT'; sep.inputs[1].default_value = tuple(hc)
    L(geo.outputs["Position"], sep.inputs[0])
    outs = []
    for axv in (Sd, U, F):
        d = N("ShaderNodeVectorMath"); d.operation = 'DOT_PRODUCT'; d.inputs[1].default_value = tuple(axv)
        L(sep.outputs[0], d.inputs[0])
        m = N("ShaderNodeMath"); m.operation = 'MULTIPLY_ADD'; m.inputs[1].default_value = 0.25 / head_r; m.inputs[2].default_value = 0.5
        L(d.outputs["Value"], m.inputs[0]); outs.append(m)
    comb = N("ShaderNodeCombineXYZ")
    for i, m in enumerate(outs):
        L(m.outputs[0], comb.inputs[i])
    L(comb.outputs[0], emi.inputs["Color"])


def setup_nrm():
    d = N("ShaderNodeVectorMath"); d.operation = 'DOT_PRODUCT'; d.inputs[1].default_value = tuple(F)
    L(geo.outputs["Normal"], d.inputs[0])
    m = N("ShaderNodeMath"); m.operation = 'MULTIPLY_ADD'; m.inputs[1].default_value = 0.5; m.inputs[2].default_value = 0.5
    L(d.outputs["Value"], m.inputs[0])
    du = N("ShaderNodeVectorMath"); du.operation = 'DOT_PRODUCT'; du.inputs[1].default_value = (0, 0, 1)
    L(geo.outputs["Normal"], du.inputs[0])
    mu = N("ShaderNodeMath"); mu.operation = 'MULTIPLY_ADD'; mu.inputs[1].default_value = 0.5; mu.inputs[2].default_value = 0.5
    L(du.outputs["Value"], mu.inputs[0])
    comb = N("ShaderNodeCombineXYZ"); L(m.outputs[0], comb.inputs[0]); L(mu.outputs[0], comb.inputs[1])
    L(comb.outputs[0], emi.inputs["Color"])


def setup_w():
    a = N("ShaderNodeAttribute"); a.attribute_name = "rw"
    L(a.outputs["Color"], emi.inputs["Color"])


pos = bake_to_array("EMIT", setup_pos)
nrmF = bake_to_array("EMIT", setup_nrm)
wts = bake_to_array("EMIT", setup_w)
# AO: material difuso neutro
for n in list(nt.nodes):
    if n.type in ('EMISSION',):
        nt.nodes.remove(n)
dif = N("ShaderNodeBsdfDiffuse"); L(dif.outputs[0], out.inputs[0])
scn.world = bpy.data.worlds.new("w"); scn.world.color = (1, 1, 1)
scn.world.light_settings.distance = cfg.get("ao_dist", 0.22)
scn.render.bake.use_pass_direct = scn.render.bake.use_pass_indirect = True
ao = bake_to_array("AO", lambda: None, samples=cfg.get("ao_samples", 96))
cov0 = bake_cover(RES)          # cobertura real (sem margem), para preencher as emendas e medir a densidade
covered = pos[..., 3] > 0.5

s = (pos[..., 0] - 0.5) * 4.0      # em raios de cabeça
u = (pos[..., 1] - 0.5) * 4.0
f = (pos[..., 2] - 0.5) * 4.0
facing = nrmF[..., 0] * 2 - 1      # normal · frente
w_head, w_hand = wts[..., 0], wts[..., 1]

# ------------------------------------------------------------------ máscaras
alb4 = load_img(tex_file("_BaseColor"), noncolor=False)             # 4096, sRGB → linear pelo Blender
alb = load_img(tex_file("_BaseColor"), RES, noncolor=False)[..., :3]
rgh = load_img(tex_file("_Roughness"), RES)[..., 0] if tex_file("_Roughness") else None
met = load_img(tex_file("_Metallic"), RES)[..., 0] if tex_file("_Metallic") else np.zeros((RES, RES), np.float32)


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def blur(x, r):
    if r < 1:
        return x
    k = int(r)
    out = x.copy()
    for ax_ in (0, 1):
        acc = np.zeros_like(out)
        for d in range(-k, k + 1):
            acc += np.roll(out, d, ax_)
        out = acc / (2 * k + 1)
    return out


def ellipse(cs, cu, rs, ru, front_min=0.2):
    d = ((s - cs) / rs) ** 2 + ((u - cu) / ru) ** 2
    return (1 - smooth(d, 0.55, 1.0)) * smooth(facing, front_min - 0.15, front_min + 0.15) * smooth(f, 0.0, 0.35)


# cor de referência da pele: mediana dos texels da bochecha (frente do rosto, abaixo dos olhos)
eyes = cfg["eyes"]           # [[s, u], [s, u]] em raios
mouth = cfg["mouth"]         # [s, u]
eu = (eyes[0][1] + eyes[1][1]) * 0.5
cheek = covered & (w_head > 0.5) & (np.abs(s) > 0.25) & (np.abs(s) < 0.6) & (u < eu - 0.15) & (u > mouth[1]) & (facing > 0.3)
ref_px = alb[cheek]
if cfg.get("ref_top", 0) > 0:   # mechas de cabelo sobre a bochecha: fica só com os texels mais claros
    lq = ref_px @ np.array([0.2126, 0.7152, 0.0722])
    ref_px = ref_px[lq >= np.quantile(lq, cfg["ref_top"])]
ref = np.median(ref_px, axis=0)
print("PELE referência (linear)", np.round(ref, 3), "texels", int(cheek.sum()))
lum = alb @ np.array([0.2126, 0.7152, 0.0722])
chroma = alb / (lum[..., None] + 1e-4)
refc = ref / (ref @ np.array([0.2126, 0.7152, 0.0722]) + 1e-4)
cd = np.linalg.norm(chroma - refc, axis=-1)
ld = np.abs(np.log((lum + 1e-3) / (ref @ np.array([0.2126, 0.7152, 0.0722]) + 1e-3)))
skin_col = (1 - smooth(cd, cfg.get("skin_chroma", 0.18), cfg.get("skin_chroma", 0.18) * 2.2)) * (1 - smooth(ld, *cfg.get("skin_lum", [0.9, 1.6])))
warm = (alb[..., 0] - alb[..., 2]) / (lum + 1e-4)
refw = (ref[0] - ref[2]) / (ref @ np.array([0.2126, 0.7152, 0.0722]) + 1e-4)
skin_col *= smooth(warm, refw * 0.35, refw * 0.65)   # cabelo grisalho tem R ≈ B
region = np.clip(smooth(w_head, 0.35, 0.75) + smooth(w_hand, 0.35, 0.75), 0, 1)
skin = blur(skin_col * region * covered, 1)

eye_m = np.zeros_like(s)
socket = np.zeros_like(s)
for es, eu_ in eyes:
    eye_m = np.maximum(eye_m, ellipse(es, eu_, cfg.get("eye_rs", 0.13), cfg.get("eye_ru", 0.075), 0.1))
    socket = np.maximum(socket, ellipse(es, eu_ + 0.02, 0.24, 0.17, -0.2) * (1 - ellipse(es, eu_, 0.13, 0.075, -0.2) * 0.6))
lips = ellipse(mouth[0], mouth[1], cfg.get("mouth_rs", 0.2), cfg.get("mouth_ru", 0.07), 0.0)
lips *= smooth(alb[..., 0] / (lum + 1e-4), 1.05, 1.35)     # só onde a cor puxa para o vermelho
# zona T: testa acima dos olhos + dorso e ponta do nariz
tz = np.maximum(ellipse(0.0, eu + 0.42, 0.55, 0.22, 0.0), ellipse(0.0, (eu + mouth[1]) * 0.5 + 0.02, 0.1, (eu - mouth[1]) * 0.45, 0.2))
tz *= skin

# ------------------------------------------------------------------ mapas
if rgh is not None:
    smo = 1.0 - rgh
else:
    # sem mapa de rugosidade: tecido fosco com leve variação pela cor, sapato (perto do chão) mais liso
    smo = cfg.get("cloth_smooth", 0.28) + (alb @ np.array([0.2126, 0.7152, 0.0722]) - 0.3) * 0.08
    zw = hc[2] + u * head_r
    feet = 1 - smooth(zw, 0.08, 0.13)
    smo = smo * (1 - feet) + cfg.get("shoe_smooth", 0.45) * feet
sk = cfg.get("skin_smooth", 0.42)
skin_s = sk + tz * cfg.get("tzone_add", 0.14) + (np.random.default_rng(3).normal(0, 0.02, s.shape))
smo = smo * (1 - skin) + skin_s * skin
smo = smo * (1 - lips) + cfg.get("lips_smooth", 0.55) * lips
hair = smooth(w_head, 0.4, 0.8) * (1 - skin) * (1 - eye_m) * (1 - lips) * covered
smo = smo * (1 - hair) + cfg.get("hair_smooth", 0.36) * hair
smo = smo * (1 - eye_m) + cfg.get("eye_smooth", 0.9) * eye_m
for zone in cfg.get("zones", []):     # regiões de roupa por cor de referência: {"rgb":[...], "tol":0.08, "smooth":0.3, "metal":0}
    zc = np.array(zone["rgb"], np.float32)
    zm = (1 - smooth(np.linalg.norm(alb - zc, axis=-1), zone.get("tol", 0.06), zone.get("tol", 0.06) * 1.8)) * (1 - skin) * covered
    if "u_min" in zone:
        zm *= smooth(u, zone["u_min"] - 0.1, zone["u_min"] + 0.1)
    if "u_max" in zone:
        zm *= 1 - smooth(u, zone["u_max"] - 0.1, zone["u_max"] + 0.1)
    smo = smo * (1 - zm) + zone["smooth"] * zm
    met = met * (1 - zm) + zone.get("metal", 0.0) * zm
smo = np.clip(smo, 0.02, 0.96)
smo = push_pull(smo, cov0)[..., 0]
met = push_pull(met, cov0)[..., 0]

aoc = np.clip(ao[..., 0], 0, 1)
aoc = aoc ** cfg.get("ao_gamma", 1.3)
# força do AO por região: mechas de cabelo se sobrepõem (AO exagerado entre camadas); pele um pouco mais leve
ao_k = 1 - skin * (1 - cfg.get("ao_skin", 0.6)) - hair * (1 - cfg.get("ao_hair", 0.3))
aoc = 1 - (1 - aoc) * np.clip(ao_k, 0, 1)
# AO assado com alcance de ~20 cm escurece o rosto inteiro (nariz, cabelo e ombros "sombreiam" a bochecha); normaliza por
# região para que a superfície aberta fique em 1 e só os cantos (órbitas, narinas, dobras) escureçam
if cfg.get("ao_norm", 0.8) > 0:
    rest = np.clip(1 - skin - hair, 0, 1)
    refs = []
    for mk in (skin, hair, rest):
        sel = (mk > 0.5) & cov0
        refs.append(float(np.quantile(aoc[sel], cfg.get("ao_norm", 0.8))) if sel.sum() > 500 else 1.0)
    scale = skin * refs[0] + hair * refs[1] + rest * refs[2]
    aoc = np.clip(aoc / np.maximum(scale, 0.05), 0, 1)
    print("AO normalizado: referência pele %.2f, cabelo %.2f, roupa %.2f" % tuple(refs))
aoc *= 1 - socket * cfg.get("socket_dark", 0.35)
aoc = np.where(covered, aoc, 1.0)

save_img(np.dstack([met, met, met, smo]), f"{OUT}/{NAME}_MSReal.png", alpha=True)
save_img(aoc, f"{OUT}/{NAME}_Occlusion.png")
detail = np.clip(skin * (1 - eye_m) * (1 - lips * 0.7), 0, 1)
save_img(np.dstack([detail, detail, detail, detail]), f"{OUT}/{NAME}_DetailMask.png", alpha=True)

# densidade de textura no rosto → repetição dos poros com o mesmo tamanho real em todos os NPCs
P = (pos[..., :3] - 0.5) * 4.0 * head_r
dpx = 0.5 * (np.linalg.norm(np.roll(P, -1, 1) - P, axis=-1) + np.linalg.norm(np.roll(P, -1, 0) - P, axis=-1))
inner = cov0 & np.roll(cov0, -1, 1) & np.roll(cov0, -1, 0)
face_px = inner & (skin > 0.6) & (w_head > 0.5)
m_per_uv = float(np.median(dpx[face_px])) * RES if face_px.sum() > 200 else 0.0
PORE_TILE = cfg.get("pore_tile_m", 0.0)
tiling = (m_per_uv / PORE_TILE) if (PORE_TILE > 0 and m_per_uv > 0) else cfg.get("detail_tiling", 24.0)
print(f"DENSIDADE rosto: {m_per_uv:.3f} m por UV ({int(face_px.sum())} texels) → repetição dos poros {tiling:.1f}")
with open(f"{OUT}/{NAME}_detail.txt", "w") as fh:
    fh.write(f"{tiling:.1f} {cfg.get('detail_normal', 0.6)} {cfg.get('detail_albedo', 1.0)}\n")
del P, dpx, inner

# normal: o da Meshy limpo + relevo tirado da trama pintada (tecido, costura, cabelo); pele só se não houver normal
alb_f = push_pull(alb, cov0)
hl = np.log(alb_f @ np.array([0.2126, 0.7152, 0.0722], np.float32) + 0.02)
hp = np.clip(hl - blur(hl, cfg.get("relief_r", 3)), -0.5, 0.5)
cloth = covered * (1 - skin) * (1 - eye_m) * (1 - lips) * (1 - hair)
has_n = tex_file("_Normal") is not None
rmask = (cloth * cfg.get("fabric_relief", 0.7 if has_n else 1.0) + hair * cfg.get("hair_relief", 0.5)
         + skin * (1 - eye_m) * cfg.get("skin_relief", 0.0 if has_n else 0.3)) * cfg.get("relief_k", 3.0)
ncl = build_normal(RES, cov0, relief=hp, relief_mask=rmask)
save_img(ncl * 0.5 + 0.5, f"{OUT}/{NAME}_NormalClean.png")
del alb_f, hl, hp, ncl, pos, nrmF, wts, ao

# cor: sujeira nas dobras (AO multiplicado de leve) — a URP só aplica o mapa de AO na luz ambiente
H4 = alb4.shape[0]


def up4(arr):
    if arr.shape[0] == H4:
        return arr
    t = bpy.data.images.new("up", RES, RES, alpha=False, float_buffer=True)
    t.pixels.foreach_set(np.dstack([arr, arr, arr, np.ones_like(arr)]).astype(np.float32).ravel())
    t.scale(H4, H4)
    b = np.empty(H4 * H4 * 4, np.float32); t.pixels.foreach_get(b)
    bpy.data.images.remove(t)
    return b.reshape(H4, H4, 4)[..., 0].copy()


a4, s4, h4 = up4(aoc), up4(skin), up4(hair)
k_cloth, k_skin = cfg.get("grime_cloth", 0.35), cfg.get("grime_skin", 0.15)
kk = k_cloth * (1 - s4) + k_skin * s4
kk = kk * (1 - h4) + cfg.get("grime_hair", 0.05) * h4
col = alb4[..., :3] * (1 - kk[..., None] * (1 - a4[..., None]))
del a4, s4, h4, kk
cov4 = cov0 if H4 == RES else bake_cover(H4)
col = push_pull(np.clip(col, 0, 1), cov4)
im = bpy.data.images.new(f"{NAME}_BaseColorReal", H4, H4, alpha=True, float_buffer=False)
im.pixels.foreach_set(np.dstack([np.clip(col, 0, 1), np.ones((H4, H4, 1), np.float32)]).astype(np.float32).ravel())
im.filepath_raw = f"{OUT}/{NAME}_BaseColorReal.png"; im.file_format = 'PNG'; im.save()

for nm, arr in (("skin", skin), ("eyes", eye_m), ("lips", lips), ("tzone", tz), ("socket", socket), ("smooth", smo), ("ao", aoc), ("head", w_head), ("hair", hair)):
    save_img(arr, f"{OUT}/dbg_{nm}.png")
print("MAKE OK")
