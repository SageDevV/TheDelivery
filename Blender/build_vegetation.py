"""ATO 6 — A ESTRADA (2026-12-01): vegetação de Mata Atlântica / restinga por script (0 créditos).

Pedido do usuário: "Está muito vazio o cenário, precisa ter uma vegetação densa que cobre todas as áreas laterais".

Espécies (Z para cima, origem na base; Unity: Y para cima):
  MataA   árvore de copa larga 12 m (ingá/amendoeira)        LOD0 ~1,2k tri / LOD1 ~150 tri
  MataB   árvore de mata secundária 8 m, copa baixa e densa
  MataC   emergente alta 16 m, tronco reto, copa no alto
  PalmA/B coqueiros 9 m e 12 m (tronco inclinado com anéis, 14 folhas arqueadas, cachos de coco)
  Banana  touceira de bananeira (4 pseudocaules, folhas rasgadas)
  ShrubA/B/C  arbustos de restinga (domo 1,6 m / maciço 2,6 m / rasteiro espalhado)
  GrassA/B    touceiras de capim (malha de detalhe do terreno)
  Fern        samambaia (malha de detalhe)

Texturas (numpy, sem bake): FoliageAtlas.png (RGBA, recorte por alfa) e Bark.png / Bark_normal.png.
Folhas são "cartões" com normais apontando para FORA da copa (luz macia, sem cartão preto de costas).
Uso: blender --background --python build_vegetation.py -- <saida.fbx> <pasta_texturas> [<previa.png>|-]
"""
import bpy, bmesh, sys, math, os, random
import numpy as np
from mathutils import Vector, Matrix, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
PREVIEW = argv[2] if len(argv) > 2 and argv[2] != "-" else None
PHOTO = argv[3] if len(argv) > 3 else None     # pasta com as folhas/casca fotográficas (Meshy text-to-image, fundo removido)
os.makedirs(TEX_DIR, exist_ok=True)
rng = np.random.default_rng(7)
random.seed(7)

# ============================================================ texturas
A = 2048
atlas = np.zeros((A, A, 4), np.float32)          # linhas = v (0 = embaixo)


def srgb2lin(c): return np.power(np.clip(c, 0, 1), 2.2)


def draw_leaf(img, x0, y0, w, h, cx, cy, length, width, ang, col, rib=0.55, tip=0.8, droop=0.0, torn=0.0):
    """Folha elíptica pontuda na região (x0,y0,w,h) da imagem, começando em (cx,cy) px e indo na direção ang."""
    d = np.array([math.cos(ang), math.sin(ang)]); n = np.array([-d[1], d[0]])
    ex = abs(d[0]) * length + width; ey = abs(d[1]) * length + width
    bx0 = int(max(x0, min(cx, cx + d[0] * length) - width - 2)); bx1 = int(min(x0 + w, max(cx, cx + d[0] * length) + width + 2))
    by0 = int(max(y0, min(cy, cy + d[1] * length) - width - 2)); by1 = int(min(y0 + h, max(cy, cy + d[1] * length) + width + 2))
    if bx1 <= bx0 or by1 <= by0: return
    ys, xs = np.mgrid[by0:by1, bx0:bx1].astype(np.float32)
    px, py = xs - cx, ys - cy
    s = (px * d[0] + py * d[1]) / length
    t = px * n[0] + py * n[1]
    t = t - droop * length * s * s                            # folha curva
    prof = width * np.power(np.clip(np.sin(np.pi * np.clip(s, 0, 1) ** tip), 0, 1), 0.85)
    inside = (s >= 0) & (s <= 1) & (np.abs(t) <= prof)
    if torn > 0:   # rasgos perpendiculares à nervura (bananeira)
        slit = np.sin(s * 60.0 + (t > 0) * 1.7) > (1.0 - torn)
        inside &= ~(slit & (np.abs(t) > prof * 0.18))
    if not inside.any(): return
    tt = np.abs(t) / np.maximum(prof, 1e-3)
    shade = 0.82 + 0.25 * (1 - tt) - 0.10 * s                 # mais claro no meio
    vein = (np.abs(np.sin((s * 9.0 - tt * 2.2) * np.pi)) < 0.10) * 0.06
    midrib = (np.abs(t) < max(0.9, width * 0.05)) * 0.18
    c = np.array(col, np.float32)[None, None, :] * (shade - vein + midrib * 0.6)[..., None]
    c = np.clip(c, 0, 1)
    region = img[by0:by1, bx0:bx1]
    m = inside[..., None]
    region[..., :3] = np.where(m, c, region[..., :3])
    region[..., 3] = np.where(inside, 1.0, region[..., 3])


def draw_line(img, x0, y0, w, h, p, q, r0, r1, col):
    """Galho/raque: segmento grosso de p a q (px), raio r0→r1."""
    p = np.array(p, np.float32); q = np.array(q, np.float32)
    bx0 = int(max(x0, min(p[0], q[0]) - r0 - 2)); bx1 = int(min(x0 + w, max(p[0], q[0]) + r0 + 2))
    by0 = int(max(y0, min(p[1], q[1]) - r0 - 2)); by1 = int(min(y0 + h, max(p[1], q[1]) + r0 + 2))
    if bx1 <= bx0 or by1 <= by0: return
    ys, xs = np.mgrid[by0:by1, bx0:bx1].astype(np.float32)
    pq = q - p; L2 = max(float(pq @ pq), 1e-3)
    s = np.clip(((xs - p[0]) * pq[0] + (ys - p[1]) * pq[1]) / L2, 0, 1)
    dx = xs - (p[0] + pq[0] * s); dy = ys - (p[1] + pq[1] * s)
    inside = dx * dx + dy * dy <= (r0 + (r1 - r0) * s) ** 2
    region = img[by0:by1, bx0:bx1]
    region[..., :3] = np.where(inside[..., None], np.array(col, np.float32)[None, None, :], region[..., :3])
    region[..., 3] = np.where(inside, 1.0, region[..., 3])


GREENS = [(0.13, 0.24, 0.07), (0.17, 0.29, 0.09), (0.10, 0.20, 0.07), (0.21, 0.32, 0.11), (0.25, 0.33, 0.12), (0.15, 0.27, 0.10)]


def leaf_cluster(x0, y0, w, h, n_leaves, lmin, lmax, wid, greens, twig=(0.20, 0.14, 0.09)):
    """Galho folhoso visto de frente: gravetos saindo da base central e folhas em volta (borda irregular)."""
    cx, cy = x0 + w / 2, y0 + h / 2
    base = (cx, y0 + h * 0.06)
    tips = []
    for k in range(9):
        a = math.radians(25 + 130 * k / 8 + rng.uniform(-8, 8))
        L = h * rng.uniform(0.30, 0.44)
        tip = (cx + math.cos(a) * L * 0.9, base[1] + math.sin(a) * L + h * 0.12)
        draw_line(atlas, x0, y0, w, h, base, tip, 7, 2.5, twig); tips.append(tip)
    for i in range(n_leaves):
        # folhas concentradas num disco (borda irregular = silhueta de copa)
        r = (w * 0.47) * math.sqrt(rng.uniform(0.02, 1.0))
        a = rng.uniform(0, 2 * math.pi)
        px, py = cx + r * math.cos(a), cy + 0.12 * h + r * math.sin(a) * 0.92
        if py < y0 + h * 0.18 and abs(px - cx) < w * 0.1: continue
        ang = math.atan2(py - base[1], px - base[0]) + rng.uniform(-0.9, 0.9)
        g = np.array(greens[rng.integers(len(greens))]) * rng.uniform(0.8, 1.15)
        draw_leaf(atlas, x0, y0, w, h, px, py, rng.uniform(lmin, lmax), wid * rng.uniform(0.8, 1.2), ang, g, droop=rng.uniform(-0.15, 0.15))


# A: folhas largas de árvore (u 0-.5, v .5-1)
leaf_cluster(0, 1024, 1024, 1024, 460, 70, 125, 24, GREENS)
# B: arbusto de restinga — folhas menores, mais grossas e escuras (u .5-1, v .5-1)
leaf_cluster(1024, 1024, 1024, 1024, 820, 40, 75, 15, [(0.10, 0.19, 0.07), (0.14, 0.23, 0.08), (0.18, 0.27, 0.10), (0.12, 0.17, 0.08)])

# C: folha de coqueiro (u 0-.25, v 0-.5): raque no meio, folíolos para os dois lados
x0, y0, w, h = 0, 0, 512, 1024
draw_line(atlas, x0, y0, w, h, (256, 4), (256, 1018), 9, 3, (0.33, 0.30, 0.15))
for i in range(48):
    v = 40 + i * 20.0
    s = v / 1024
    L = 236 * math.sin(math.pi * min(1, 0.15 + s * 0.95)) ** 0.7
    for side in (-1, 1):
        ang = math.radians(90 - side * (55 - 20 * s)) + rng.uniform(-0.05, 0.05)
        col = np.array((0.24, 0.32, 0.11)) * rng.uniform(0.82, 1.12)
        if rng.uniform() < 0.07: col = np.array((0.40, 0.33, 0.15))   # folíolo seco
        draw_leaf(atlas, x0, y0, w, h, 256 + side * 4, v, L, 6.0, ang, col, tip=0.6,
                  droop=side * 0.10)
# D: folha de bananeira (u .25-.5, v 0-.5), rasgada
x0 = 512
draw_leaf(atlas, x0, 0, 512, 1024, 768, 6, 1010, 225, math.pi / 2, (0.24, 0.38, 0.12), tip=0.9, torn=0.11)
draw_line(atlas, x0, 0, 512, 1024, (768, 6), (768, 1000), 8, 2, (0.42, 0.46, 0.22))
# E: capim (u .5-.75, v 0-.5)
x0 = 1024
for i in range(64):
    bx = x0 + rng.uniform(70, 442); top = rng.uniform(560, 1015)
    lean = rng.uniform(-0.5, 0.5)
    col = np.array([(0.22, 0.30, 0.11), (0.30, 0.33, 0.14), (0.40, 0.37, 0.19), (0.17, 0.26, 0.09)][rng.integers(4)]) * rng.uniform(0.85, 1.1)
    draw_leaf(atlas, x0, 0, 512, 1024, bx, 0, top, rng.uniform(5, 9), math.pi / 2 + lean * 0.35, col, tip=0.35, droop=lean * 0.25)
# F: samambaia (u .75-1, v 0-.5)
x0 = 1536
draw_line(atlas, x0, 0, 512, 1024, (256 + x0, 4), (256 + x0, 1010), 5, 1.5, (0.20, 0.24, 0.10))
for i in range(34):
    v = 50 + i * 28.0; s = v / 1024
    L = 210 * math.sin(math.pi * min(1, 0.1 + s)) ** 0.8
    for side in (-1, 1):
        ang = (math.radians(20) if side > 0 else math.radians(160)) + math.radians(18) * (side)
        draw_leaf(atlas, x0, 0, 512, 1024, x0 + 256, v, L, 9, ang, np.array((0.15, 0.28, 0.09)) * rng.uniform(0.85, 1.1), tip=0.7)

# ---- versão fotográfica (2026-12-01, "melhore o realismo das texturas"): troca cada região do atlas pela foto
def load_rgba(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, im.channels); bpy.data.images.remove(im)
    if a.shape[2] == 3: a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    return a


def fit(a, w, h):
    """Recorta no centro para a proporção w:h e reamostra (vizinho mais próximo com média 2x2)."""
    H, W = a.shape[:2]
    if W / H > w / h:
        cw = int(H * w / h); a = a[:, (W - cw) // 2:(W - cw) // 2 + cw]
    else:
        ch = int(W * h / w); a = a[(H - ch) // 2:(H - ch) // 2 + ch]
    H, W = a.shape[:2]
    yi = ((np.arange(h) + 0.5) * H / h).astype(int); xi = ((np.arange(w) + 0.5) * W / w).astype(int)
    out = a[yi][:, xi]
    out[..., :3] *= out[..., 3:4] > 0.02      # nada de cor do fundo
    return out


if PHOTO:
    for fname, (x0, y0, w, h) in {"leaf_broad": (0, 1024, 1024, 1024), "leaf_shrub": (1024, 1024, 1024, 1024),
                                  "leaf_palm2": (0, 0, 512, 1024), "leaf_banana": (512, 0, 512, 1024),
                                  "leaf_grass": (1024, 0, 512, 1024), "leaf_fern": (1536, 0, 512, 1024)}.items():
        src = os.path.join(PHOTO, fname + ".png")
        if not os.path.exists(src): print("FOTO? " + fname); continue
        reg = fit(load_rgba(src), w, h)
        reg[..., 3] = np.clip((reg[..., 3] - 0.35) / 0.3, 0, 1)            # recorte firme
        atlas[y0:y0 + h, x0:x0 + w] = reg
    print("ATLAS fotográfico")

# sangria de cor para o filtro bilinear/mipmap não trazer preto nas bordas recortadas


def bleed(img, it=12):
    rgb = img[..., :3].copy(); a = img[..., 3] > 0.5
    filled = a.copy()
    for _ in range(it):
        acc = np.zeros_like(rgb); cnt = np.zeros(a.shape, np.float32)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(np.roll(rgb, dy, 0), dx, 1); fm = np.roll(np.roll(filled, dy, 0), dx, 1)
            acc += sh * fm[..., None]; cnt += fm
        new = (~filled) & (cnt > 0)
        rgb[new] = acc[new] / cnt[new][..., None]; filled |= new
    rgb[~filled] = (0.12, 0.18, 0.07)
    img[..., :3] = rgb


bleed(atlas)


def save_png(path, arr, srgb_already=True):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=arr.shape[2] == 4)
    a4 = arr if arr.shape[2] == 4 else np.concatenate([arr, np.ones((h, w, 1), np.float32)], 2)
    im.pixels = a4.astype(np.float32).ravel()
    im.filepath_raw = path; im.file_format = 'PNG'; im.save()
    return im


atlas_img = save_png(os.path.join(TEX_DIR, "FoliageAtlas.png"), atlas)

# casca: metade esquerda = casca de árvore (fissuras verticais), metade direita = tronco de coqueiro (anéis)
B = 1024
yy, xx = np.mgrid[0:B, 0:B].astype(np.float32)


def fbm(x, y, oct=5):
    acc = np.zeros_like(x); amp = 0.5; f = 1.0
    for o in range(oct):
        ph = rng.uniform(0, 100, 4)
        acc += amp * (np.sin(x * f * 0.05 + ph[0] + np.sin(y * f * 0.031 + ph[1]) * 1.7) * np.cos(y * f * 0.043 + ph[2] + np.sin(x * f * 0.027 + ph[3])))
        amp *= 0.5; f *= 2.03
    return acc


hgt = np.zeros((B, B), np.float32)
left = xx < 512
fiss = np.abs(np.sin(xx * 0.11 + fbm(xx * 0.3, yy * 0.08) * 3.0)) ** 0.35
hgt = np.where(left, fiss * 0.8 + fbm(xx, yy) * 0.25, 0)
rings = (np.abs(np.sin(yy * 0.115 + fbm(xx * 0.5, yy * 0.2) * 0.6)) ** 6)
hgt = np.where(left, hgt, 0.55 - rings * 0.5 + fbm(xx * 2, yy * 0.4) * 0.12)
barkc = np.zeros((B, B, 3), np.float32)
dark = np.array((0.16, 0.12, 0.09)); light = np.array((0.36, 0.30, 0.23)); lichen = np.array((0.42, 0.43, 0.33))
t = np.clip(hgt, 0, 1)[..., None]
bark_tree = dark + (light - dark) * t
lich = (fbm(xx * 0.7 + 40, yy * 0.7) > 0.32)[..., None]
bark_tree = np.where(lich, bark_tree * 0.6 + lichen * 0.4, bark_tree)
palm = np.array((0.34, 0.31, 0.27)) * (0.75 + 0.35 * t) - rings[..., None] * 0.12
barkc = np.where(left[..., None], bark_tree, palm)
if PHOTO and os.path.exists(os.path.join(PHOTO, "bark.png")):
    ph = fit(load_rgba(os.path.join(PHOTO, "bark.png")), 512, 1024)[..., :3]
    ph = np.concatenate([ph, ph], 0)[::2]                                    # 512x1024 -> 512x1024 (mantém)
    photo_bark = np.zeros((B, B, 3), np.float32)
    photo_bark[:, :512] = fit(load_rgba(os.path.join(PHOTO, "bark.png")), 512, 1024)[..., :3]
    # tronco de coqueiro: a mesma casca, mais cinza e lisa, com os anéis das folhas caídas
    grey = photo_bark[:, :512].mean(2, keepdims=True)
    photo_bark[:, 512:] = (grey * 0.55 + np.array((0.36, 0.33, 0.29)) * 0.55) * (1 - rings[:, 512:, None] * 0.35)
    barkc = photo_bark
    lum = barkc.mean(2); hgt = np.clip((lum - lum.mean()) * 3 + 0.5, 0, 1)
save_png(os.path.join(TEX_DIR, "Bark.png"), np.clip(barkc, 0, 1))
gy, gx = np.gradient(hgt * 6.0)
nrm = np.stack([-gx, -gy, np.ones_like(gx)], -1); nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
save_png(os.path.join(TEX_DIR, "Bark_normal.png"), nrm * 0.5 + 0.5)

# ============================================================ geometria
for ob in list(bpy.data.objects): bpy.data.objects.remove(ob, do_unlink=True)
mat_bark = bpy.data.materials.new("Bark"); mat_leaf = bpy.data.materials.new("Foliage")
for m, img in ((mat_bark, None), (mat_leaf, atlas_img)):
    m.use_nodes = True
    if img is not None:
        nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
bark_img = bpy.data.images.load(os.path.join(TEX_DIR, "Bark.png"))
nt = mat_bark.node_tree; tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bark_img
nt.links.new(tex.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
BARK, LEAF = 0, 1
R_A = (0.0, 0.5, 0.5, 1.0); R_B = (0.5, 0.5, 1.0, 1.0); R_C = (0.0, 0.0, 0.25, 0.5); R_D = (0.25, 0.0, 0.5, 0.5); R_E = (0.5, 0.0, 0.75, 0.5); R_F = (0.75, 0.0, 1.0, 0.5)


class Builder:
    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap"); self.face_normals = []

    def face(self, pts, uvs, mat, nrm=None):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs); f.material_index = mat
        for l, uv in zip(f.loops, uvs): l[self.uv].uv = uv
        f.smooth = True
        self.face_normals.append(nrm)   # mesma ordem das faces criadas (o to_mesh preserva)
        return f

    def tube(self, path, radii, sides, u0=0.0, u1=0.5, vscale=0.5):
        """Tubo afinando ao longo de path (lista de Vector), casca na faixa u0..u1 da textura."""
        rings = []
        acc = 0.0
        for i, p in enumerate(path):
            tng = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            ref = Vector((1, 0, 0)) if abs(tng.x) < 0.9 else Vector((0, 1, 0))
            a = tng.cross(ref).normalized(); b = tng.cross(a)
            if i > 0: acc += (p - path[i - 1]).length
            rings.append([(p + (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * radii[i], acc) for k in range(sides + 1)])
        for i in range(len(rings) - 1):
            for k in range(sides):
                p00, v0 = rings[i][k]; p01, _ = rings[i][k + 1]; p10, v1 = rings[i + 1][k]; p11, _ = rings[i + 1][k + 1]
                ua = u0 + (u1 - u0) * k / sides; ub = u0 + (u1 - u0) * (k + 1) / sides
                self.face([p00, p01, p11, p10], [(ua, v0 * vscale), (ub, v0 * vscale), (ub, v1 * vscale), (ua, v1 * vscale)], BARK)

    def card(self, c, right, up, w, h, region, centre, bend=0.35, upmix=0.25):
        """Cartão de folhas (quad) com normais apontando para fora de 'centre' (copa)."""
        u0, v0, u1, v1 = region
        pts = [c - right * w / 2 - up * h / 2, c + right * w / 2 - up * h / 2, c + right * w / 2 + up * h / 2, c - right * w / 2 + up * h / 2]
        uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        fn = right.cross(up).normalized()
        nrm = []
        for p in pts:
            o = (p - centre); o = o.normalized() if o.length > 1e-4 else Vector((0, 0, 1))
            n = (o * (1 - bend) + fn * bend * (1 if fn.dot(o) >= 0 else -1) + Vector((0, 0, 1)) * upmix).normalized()
            nrm.append(n)
        self.face(pts, uvs, LEAF, nrm)

    def strip(self, rows, region, centre=None, normals_up=0.0):
        """Faixa (folha de palmeira/bananeira/capim): rows = lista de (lista de pontos através, v)."""
        u0, v0, u1, v1 = region
        n_across = len(rows[0][0])
        for i in range(len(rows) - 1):
            for k in range(n_across - 1):
                a, va = rows[i]; b, vb = rows[i + 1]
                ua = u0 + (u1 - u0) * k / (n_across - 1); ub = u0 + (u1 - u0) * (k + 1) / (n_across - 1)
                pts = [a[k], a[k + 1], b[k + 1], b[k]]
                uvs = [(ua, v0 + (v1 - v0) * va), (ub, v0 + (v1 - v0) * va), (ub, v0 + (v1 - v0) * vb), (ua, v0 + (v1 - v0) * vb)]
                nrm = None
                if centre is not None or normals_up > 0:
                    nrm = []
                    fn = (pts[1] - pts[0]).cross(pts[3] - pts[0]).normalized()
                    for p in pts:
                        o = (p - centre).normalized() if centre is not None else fn
                        nrm.append((o * (1 - normals_up) + Vector((0, 0, 1)) * normals_up).normalized())
                self.face(pts, uvs, LEAF, nrm)

    def finish(self):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        me.materials.append(mat_bark); me.materials.append(mat_leaf)
        # normais personalizadas: as faces de folhas recebem as normais "da copa"; o resto fica suave
        me.update()
        if any(n is not None for n in self.face_normals):
            final = []
            for poly, n in zip(me.polygons, self.face_normals):
                for j, li in enumerate(range(poly.loop_start, poly.loop_start + poly.loop_total)):
                    final.append(tuple(n[j]) if n is not None else tuple(me.vertices[me.loops[li].vertex_index].normal))
            me.normals_split_custom_set(final)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def rand_dir_up(bias=0.4):
    v = Vector((rng.normal(), rng.normal(), abs(rng.normal()) * bias + rng.normal() * (1 - bias)))
    return v.normalized()


def canopy(bd, centre, rx, rz, n, size, region, lod=0):
    for i in range(n):
        # mais cartões na casca externa da copa
        d = Vector((rng.normal(), rng.normal(), rng.normal())).normalized()
        r = rng.uniform(0.35, 1.0) ** 0.5
        c = centre + Vector((d.x * rx * r, d.y * rx * r, d.z * rz * r))
        nrm = (c - centre).normalized() if (c - centre).length > 0.05 else Vector((0, 0, 1))
        nrm = (nrm + Vector((rng.normal() * 0.6, rng.normal() * 0.6, rng.normal() * 0.6 + 0.3))).normalized()
        ref = Vector((0, 0, 1)) if abs(nrm.z) < 0.95 else Vector((1, 0, 0))
        right = ref.cross(nrm).normalized(); up = nrm.cross(right).normalized()
        roll = rng.uniform(0, 2 * math.pi); q = Quaternion(nrm, roll)
        s = size * rng.uniform(0.8, 1.2)
        bd.card(c, q @ right, q @ up, s, s, region, centre)


def branch_path(a, b, lift, segs):
    pts = []
    for i in range(segs + 1):
        t = i / segs
        p = a.lerp(b, t) + Vector((0, 0, lift * math.sin(math.pi * t) * 0.5))
        pts.append(p)
    return pts


def broadleaf(name, H, trunk_frac, crown_r, n_clusters, cards, card_size, trunk_r, lod, seed, region=R_A, flat=0.62):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    sides = 8 if lod == 0 else 5
    top = H * trunk_frac
    lean = Vector((rng.normal() * 0.04 * H, rng.normal() * 0.04 * H, 0))
    segs = 7 if lod == 0 else 3
    path = [Vector((0, 0, 0)) + lean * (i / segs) ** 2 + Vector((0, 0, top * i / segs)) + Vector((rng.normal() * 0.05, rng.normal() * 0.05, 0)) * (i > 0) for i in range(segs + 1)]
    radii = [trunk_r * (1.55 if i == 0 else 1.0) * (1 - 0.45 * i / segs) for i in range(segs + 1)]
    bd.tube(path, radii, sides)
    crown_c = path[-1] + Vector((0, 0, (H - top) * 0.45))
    centres = []
    for k in range(n_clusters):
        a = 2 * math.pi * k / n_clusters + rng.uniform(-0.4, 0.4)
        rr = crown_r * rng.uniform(0.45, 0.85)
        c = crown_c + Vector((math.cos(a) * rr, math.sin(a) * rr, rng.uniform(-0.25, 0.35) * (H - top)))
        centres.append(c)
        if lod == 0 or k % 2 == 0:
            st = path[-1] - Vector((0, 0, rng.uniform(0, top * 0.25)))
            bp = branch_path(st, c, 0.8, 4 if lod == 0 else 2)
            bd.tube(bp, [trunk_r * 0.55 * (1 - 0.7 * i / (len(bp) - 1)) for i in range(len(bp))], 5 if lod == 0 else 4)
    centres.append(crown_c + Vector((0, 0, (H - top) * 0.3)))
    for c in centres:
        canopy(bd, c, crown_r * 0.5, crown_r * 0.5 * flat, cards if lod == 0 else max(3, cards // 4), card_size * (1 if lod == 0 else 1.7), region)
    return bd.finish()


def palm(name, H, lean_deg, lod, seed):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    segs = 10 if lod == 0 else 4
    az = rng.uniform(0, 2 * math.pi); lean = math.radians(lean_deg)
    path = []
    for i in range(segs + 1):
        t = i / segs
        off = math.sin(lean) * H * (t ** 1.6) * 0.6
        path.append(Vector((math.cos(az) * off, math.sin(az) * off, H * t)))
    radii = [0.17 * (1.6 if i == 0 else 1.0) * (1 - 0.25 * i / segs) for i in range(segs + 1)]
    bd.tube(path, radii, 8 if lod == 0 else 5, 0.5, 1.0, vscale=0.35)
    topp = path[-1]
    # coroa: 14 folhas arqueadas, das novas (para cima) às velhas (caídas)
    nf = 14 if lod == 0 else 8
    for k in range(nf):
        a = 2 * math.pi * k / nf + rng.uniform(-0.2, 0.2)
        elev = math.radians(rng.uniform(-35, 55))
        L = rng.uniform(4.0, 5.2); n = 8 if lod == 0 else 4
        d = Vector((math.cos(a) * math.cos(elev), math.sin(a) * math.cos(elev), math.sin(elev)))
        side = Vector((-math.sin(a), math.cos(a), 0))
        rows = []
        p = topp.copy(); dirv = d.copy()
        for i in range(n + 1):
            t = i / n
            half = 0.85 * math.sin(math.pi * min(1, 0.12 + t * 0.95)) ** 0.7
            fold = 0.22 * half
            up = dirv.cross(side).normalized()
            if up.z < 0: up = -up
            rows.append(([p - side * half - up * fold, p + up * 0.02, p + side * half - up * fold] if lod == 0 else [p - side * half, p + side * half], t))
            p = p + dirv * (L / n)
            dirv = (dirv + Vector((0, 0, -0.22 - 0.1 * t))).normalized()   # a folha cai com o peso
        bd.strip(rows, R_C, centre=topp - Vector((0, 0, 0.6)), normals_up=0.15)
    if lod == 0:   # cocos
        for k in range(7):
            a = rng.uniform(0, 2 * math.pi); c = topp + Vector((math.cos(a) * 0.28, math.sin(a) * 0.28, -0.35 - rng.uniform(0, 0.25)))
            bd.tube([c - Vector((0, 0, 0.12)), c, c + Vector((0, 0, 0.12))], [0.03, 0.13, 0.03], 6, 0.52, 0.6)
    return bd.finish()


def banana(name, lod, seed):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    for s in range(4):
        a = rng.uniform(0, 2 * math.pi); base = Vector((math.cos(a) * 0.35 * s / 3, math.sin(a) * 0.35 * s / 3, 0))
        hgt = rng.uniform(1.9, 3.0) * (1 if s else 1.1)
        top = base + Vector((rng.normal() * 0.1, rng.normal() * 0.1, hgt))
        bd.tube([base, base.lerp(top, 0.5), top], [0.12, 0.10, 0.08], 6 if lod == 0 else 4, 0.52, 0.62)
        for k in range(6 if lod == 0 else 3):
            az = rng.uniform(0, 2 * math.pi); elev = math.radians(rng.uniform(15, 60))
            L = rng.uniform(1.6, 2.3); n = 6 if lod == 0 else 3
            dirv = Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))
            side = Vector((-math.sin(az), math.cos(az), 0))
            p = top.copy(); rows = []
            for i in range(n + 1):
                t = i / n; half = 0.32 * math.sin(math.pi * min(1, 0.08 + t)) ** 0.5
                rows.append(([p - side * half, p + side * half], t))
                p = p + dirv * (L / n); dirv = (dirv + Vector((0, 0, -0.35))).normalized()
            bd.strip(rows, R_D, centre=top - Vector((0, 0, 0.8)), normals_up=0.2)
    return bd.finish()


def shrub(name, w, h, n, size, lod, seed):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    if lod == 0:
        for k in range(5):
            a = rng.uniform(0, 2 * math.pi)
            tip = Vector((math.cos(a) * w * 0.3, math.sin(a) * w * 0.3, h * rng.uniform(0.4, 0.75)))
            bd.tube([Vector((0, 0, 0)), tip * 0.5, tip], [0.035, 0.025, 0.012], 4)
    canopy(bd, Vector((0, 0, h * 0.55)), w * 0.5, h * 0.45, n if lod == 0 else max(4, n // 4), size * (1 if lod == 0 else 1.6), R_B)
    return bd.finish()


def grass(name, h, n, seed, region=R_E, width=0.9):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    for k in range(n):
        a = math.pi * k / n + rng.uniform(-0.2, 0.2)
        side = Vector((math.cos(a), math.sin(a), 0))
        outward = Vector((-side.y, side.x, 0)) * rng.uniform(-0.15, 0.15)
        hh = h * rng.uniform(0.75, 1.15)
        rows = [([-side * width / 2, side * width / 2], 0.0),
                ([-side * width * 0.55 + outward * 0.5 + Vector((0, 0, hh * 0.5)), side * width * 0.55 + outward * 0.5 + Vector((0, 0, hh * 0.5))], 0.5),
                ([-side * width * 0.6 + outward * 1.5 + Vector((0, 0, hh)), side * width * 0.6 + outward * 1.5 + Vector((0, 0, hh))], 1.0)]
        bd.strip(rows, region, normals_up=0.75)
    return bd.finish()


def fern(name, seed):
    global rng
    rng = np.random.default_rng(seed)
    bd = Builder(name)
    for k in range(9):
        a = 2 * math.pi * k / 9 + rng.uniform(-0.2, 0.2); elev = math.radians(rng.uniform(35, 65))
        dirv = Vector((math.cos(a) * math.cos(elev), math.sin(a) * math.cos(elev), math.sin(elev)))
        side = Vector((-math.sin(a), math.cos(a), 0)); p = Vector((0, 0, 0.02)); rows = []
        L = rng.uniform(0.8, 1.15)
        for i in range(5):
            t = i / 4; half = 0.2 * math.sin(math.pi * min(1, 0.1 + t)) ** 0.6
            rows.append(([p - side * half, p + side * half], t))
            p = p + dirv * (L / 4); dirv = (dirv + Vector((0, 0, -0.45))).normalized()
        bd.strip(rows, R_F, normals_up=0.6)
    return bd.finish()


objs = []
for lod in (0, 1):
    objs.append(broadleaf(f"MataA_LOD{lod}", 12.0, 0.45, 7.0, 6, 26, 2.4, 0.30, lod, 11))
    objs.append(broadleaf(f"MataB_LOD{lod}", 8.0, 0.30, 4.6, 5, 22, 1.9, 0.18, lod, 23, flat=0.8))
    objs.append(broadleaf(f"MataC_LOD{lod}", 16.0, 0.62, 6.5, 5, 26, 2.5, 0.36, lod, 37, flat=0.55))
    objs.append(palm(f"PalmA_LOD{lod}", 9.0, 14, lod, 41))
    objs.append(palm(f"PalmB_LOD{lod}", 12.5, 22, lod, 43))
    objs.append(banana(f"Banana_LOD{lod}", lod, 47))
    objs.append(shrub(f"ShrubA_LOD{lod}", 1.8, 1.6, 26, 1.1, lod, 53))
    objs.append(shrub(f"ShrubB_LOD{lod}", 3.2, 2.7, 40, 1.5, lod, 59))
    objs.append(shrub(f"ShrubC_LOD{lod}", 2.6, 0.9, 22, 1.0, lod, 61))
objs.append(grass("GrassA", 1.0, 6, 71))
objs.append(grass("GrassB", 1.4, 8, 73, width=1.2))
objs.append(fern("Fern", 79))

for o in objs:
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"VEG {o.name}: {tris} tri, alt {o.dimensions.z:.1f} m, larg {max(o.dimensions.x, o.dimensions.y):.1f} m")

# espalha só para a prévia (o FBX sai com cada objeto na origem)
if PREVIEW:
    import copy
    xs = 0.0
    show = [o for o in objs if o.name.endswith("LOD0") or not "_LOD" in o.name]
    placed = []
    for o in show:
        o.location.x = xs + max(o.dimensions.x, 1.5) / 2; xs += max(o.dimensions.x, 1.5) + 1.0; placed.append(o)
    for o in objs:
        if o not in placed: o.hide_render = True
    for m in (mat_leaf,):
        m.blend_method = 'CLIP' if hasattr(m, "blend_method") else None
    scn = bpy.context.scene
    scn.render.engine = 'CYCLES'; scn.cycles.samples = 24; scn.cycles.device = 'CPU'
    scn.render.resolution_x, scn.render.resolution_y = 1800, 700
    world = bpy.data.worlds.new("W"); world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1); world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scn.world = world
    sun = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", 'SUN')); sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(30)); scn.collection.objects.link(sun)
    gp = bpy.data.meshes.new("Chao"); gp.from_pydata([(-5, -30, 0), (xs + 5, -30, 0), (xs + 5, 30, 0), (-5, 30, 0)], [], [(0, 1, 2, 3)])
    go = bpy.data.objects.new("Chao", gp); scn.collection.objects.link(go)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scn.collection.objects.link(cam); scn.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = xs + 4
    cam.location = (xs / 2, -60, 8.5); cam.rotation_euler = (math.radians(88), 0, 0)
    scn.render.filepath = PREVIEW; bpy.ops.render.render(write_still=True)
    for o in objs: o.location = (0, 0, 0); o.hide_render = False

bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='OFF', use_mesh_modifiers=False, path_mode='STRIP', embed_textures=False, bake_space_transform=True)
print("FBX OK", OUT_FBX)
