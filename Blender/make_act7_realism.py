"""ATO 7 — passe de realismo das texturas (2026-12-08). Pedido: "Preciso que seja revisto o realismo nas texturas dessa cena".

Gera em <saida>:
  Act7Facade_{A,B,C,D}_base.png / _normal.png
      Mesmo atlas (mesmas UVs) das fachadas BCG, mas a parede lisa de CG vira reboco fotográfico de periferia
      (A ocre desbotado, C cimento cru, D caiação encardida; B mantém o tijolo), com escorrido de chuva sob
      peitoris e platibanda, umidade subindo da base e manchas grandes. Janelas, portas e grades ficam iguais.
  Act7MacroGrime.png
      Detalhe "x2" do URP Lit (0,5 sRGB = neutro): manchas grandes contínuas (tileable) que quebram a repetição
      de piso, muro e calçada quando usado com tiling baixo.
  Act7MacroGrime_normal.png   (relevo suave do mesmo campo, para o _DetailNormalMap)
Uso: blender -b --factory-startup --python make_act7_realism.py -- <pasta_bcg_textures> <pasta_photo> <saida>
"""
import bpy, sys, os
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
BCG, PHOTO, OUT = argv[0], argv[1], argv[2]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1].copy()   # linha 0 = topo
    bpy.data.images.remove(im)
    return a


def save(path, a):
    h, w = a.shape[:2]
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels = np.clip(a[::-1], 0, 1).ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def noise(h, w, scale, seed, octaves=4):
    """Ruído contínuo (tileable) por FFT: soma de oitavas de ruído branco filtrado.
    scale ≈ quantas manchas cabem na largura da imagem na oitava mais grossa."""
    r = np.random.default_rng(seed)
    acc = np.zeros((h, w), np.float32); amp = 1.0; tot = 0.0
    fy = np.fft.fftfreq(h)[:, None] * h; fx = np.fft.fftfreq(w)[None, :] * w   # ciclos por imagem
    for o in range(octaves):
        s = scale * (2 ** o)
        g = np.exp(-0.5 * (fy ** 2 + fx ** 2) / (s * 0.5) ** 2)
        f = np.fft.ifft2(np.fft.fft2(r.standard_normal((h, w))) * g).real
        f = (f - f.mean()) / (f.std() + 1e-6)
        acc += f * amp; tot += amp; amp *= 0.5
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-6)


def blur(x, r):
    """Desfoque gaussiano circular (FFT) — para máscaras."""
    h, w = x.shape
    fy = np.fft.fftfreq(h)[:, None]; fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2 * (np.pi * r) ** 2 * (fy ** 2 + fx ** 2))
    return np.fft.ifft2(np.fft.fft2(x) * g).real.astype(np.float32)


def tile(tex, h, w, size):
    """Repete a textura (já contínua) reduzida a size×size px sobre h×w."""
    t = tex[..., :3]
    th, tw = t.shape[:2]
    ys = (np.arange(h) % size) * th // size
    xs = (np.arange(w) % size) * tw // size
    return t[ys][:, xs]


def lum(c):
    return c[..., 0] * 0.299 + c[..., 1] * 0.587 + c[..., 2] * 0.114


def height_to_normal(hm, strength):
    dy = np.roll(hm, -1, 0) - np.roll(hm, 1, 0)
    dx = np.roll(hm, -1, 1) - np.roll(hm, 1, 1)
    n = np.stack([-dx * strength, dy * strength, np.ones_like(hm)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


# ------------------------------------------------------------------ fachadas

plaster = load(f"{PHOTO}/plaster_base.png")
whitewash = load(f"{PHOTO}/whitewash_base.png")
concrete = load(f"{PHOTO}/concrete_base.png")
plaster_n = load(f"{PHOTO}/plaster_normal.png")
concrete_n = load(f"{PHOTO}/concrete_normal.png")

# variante: (textura de parede, normal, cor média alvo sRGB, força do relevo, intensidade da sujeira)
VARIANTS = {
    "A": (plaster, plaster_n, (0.66, 0.56, 0.42), 1.0, 1.0, 1.25),   # reboco pintado ocre desbotado
    "B": (None, None, None, 0.0, 0.85, 1.0),                         # tijolo aparente: mantém, só suja
    "C": (concrete, concrete_n, (0.44, 0.44, 0.42), 1.0, 0.8, 1.1),  # cimento cru (reboco sem pintura)
    "D": (plaster, plaster_n, (0.72, 0.71, 0.66), 0.9, 1.15, 0.8),   # pintura clara encardida
}

for v, (wall_tex, wall_n, target, nstr, dirt, contrast) in VARIANTS.items():
    alb = load(f"{BCG}/BCG_Facade_Albedo_{v}.png")
    nrm = load(f"{BCG}/BCG_Facade_Normal_{v}.png")
    H, W = alb.shape[:2]
    rgb = alb[..., :3].copy()
    L = lum(rgb)

    # cor de referência da parede: faixa entre a 2ª e a 3ª fileira de janelas (y 0,36–0,39)
    band = rgb[int(H * 0.36):int(H * 0.39)].reshape(-1, 3)
    ref = np.median(band, 0)
    dist = np.linalg.norm(rgb - ref, axis=-1)
    tol = 0.16 if v == "B" else 0.07
    wall = (dist < tol).astype(np.float32)
    # só nas faixas de alvenaria (não no telhado, nem nas vitrines/portas do térreo)
    rows = np.zeros(H, np.float32)
    for a, b in [(0.080, 0.112), (0.125, 0.522), (0.598, 0.634), (0.735, 0.745), (0.870, 0.877)]:
        rows[int(H * a):int(H * b)] = 1
    wall *= rows[:, None]
    # retângulos das janelas do atlas (8 vãos de 128 px): persianas cinzas têm o tom da parede e não podem virar reboco
    for y0, y1, x0, x1 in [(0.138, 0.230, 6, 122), (0.263, 0.355, 6, 122), (0.401, 0.471, 30, 98)]:
        for bay in range(8):
            wall[int(H * y0):int(H * y1), bay * 128 + x0:bay * 128 + x1] = 0
    wall_soft = np.clip(blur(wall, 1.2), 0, 1)

    # janela/abertura = escura em relação à parede
    opening = (L < lum(ref[None, None, :])[0, 0] * 0.62).astype(np.float32) * (1 - wall)

    out = rgb.copy()
    if wall_tex is not None:
        t = tile(wall_tex, H, W, 320)
        tl = lum(t)
        t = t / (t.reshape(-1, 3).mean(0) + 1e-6)                       # normaliza a cor e mantém o contraste
        t = 1 + (t - 1) * contrast
        big = noise(H, W, 9, seed=ord(v))                              # variação de pintura (retoques, desbotado)
        tint = np.array(target, np.float32)[None, None, :] * (0.86 + 0.28 * big[..., None])
        new_wall = np.clip(t * tint, 0, 1)
        out = out * (1 - wall_soft[..., None]) + new_wall * wall_soft[..., None]

    # ---- escorrido de chuva: nasce na borda de baixo de cada abertura e na platibanda, desce pela parede
    src = np.zeros((H, W), np.float32)
    above = np.roll(opening, 3, 0)
    src = np.maximum(src, above * wall)
    src[int(H * 0.125):int(H * 0.131)] = 1.0
    src[int(H * 0.598):int(H * 0.603)] = 0.8
    colw = noise(1, W, 40, seed=11 + ord(v), octaves=3)[0]               # alguns pingos escorrem mais
    colw = np.clip((colw - 0.25) * 1.6, 0.15, 1.0)
    streak = np.zeros((H, W), np.float32)
    decay = 0.982 + 0.014 * colw
    prev = np.zeros(W, np.float32)
    for y in range(H):
        prev = np.maximum(src[y] * colw, prev * decay) * (0.15 + 0.85 * wall[y])
        streak[y] = prev
    streak = blur(streak, 0.8) * (0.55 + 0.45 * noise(H, W, 120, seed=5, octaves=3))

    # ---- umidade subindo da base de cada pavimento térreo e manchas grandes
    y = np.arange(H, dtype=np.float32)[:, None] / H
    damp = np.clip(1 - (0.522 - y) / 0.05, 0, 1) * (y < 0.522) + np.clip(1 - (0.634 - y) / 0.03, 0, 1) * (y < 0.634) * (y > 0.598)
    blotch = np.clip((noise(H, W, 14, seed=3 + ord(v)) - 0.45) * 2.4, 0, 1)
    soot = np.clip(streak * 0.95 + damp * 0.45 * (0.6 + 0.4 * blotch) + blotch * 0.22, 0, 1) * dirt
    grime_col = np.array([0.20, 0.18, 0.14], np.float32)
    k = (soot * wall_soft)[..., None] * 0.85
    out = out * (1 - k) + out * grime_col[None, None, :] * 2.2 * k
    # aberturas também ficam um pouco foscas/sujas (vidro sem brilho de catálogo)
    out = out * (1 - 0.12 * opening[..., None] * blotch[..., None])

    # ---- normal: relevo do reboco só na parede, sobre a normal original
    if wall_n is not None:
        tn = tile(wall_n, H, W, 320) * 2 - 1
        on = nrm[..., :3] * 2 - 1
        mixn = on + np.concatenate([tn[..., :2] * nstr * wall_soft[..., None], np.zeros((H, W, 1), np.float32)], -1)
        mixn /= np.linalg.norm(mixn, axis=-1, keepdims=True) + 1e-6
        nrm_out = mixn * 0.5 + 0.5
    else:
        nrm_out = nrm[..., :3]

    save(f"{OUT}/Act7Facade_{v}_base.png", out)
    save(f"{OUT}/Act7Facade_{v}_normal.png", nrm_out)
    print("FACHADA", v, "ref", np.round(ref, 3), "parede", round(float(wall.mean()), 3))

# ------------------------------------------------------------------ macro sujeira (detalhe x2)

N = 1024
a = noise(N, N, 5, seed=21, octaves=5)
b = noise(N, N, 18, seed=22, octaves=4)
c = noise(N, N, 60, seed=23, octaves=3)
stain = np.clip((a - 0.52) * 3.0, 0, 1)                  # manchas grandes escuras (umidade, óleo)
light = np.clip((b - 0.62) * 3.0, 0, 1)                  # áreas lavadas/desbotadas
v = 0.5 - 0.17 * stain + 0.06 * light + (c - 0.5) * 0.06
macro = np.stack([v * 1.00, v * 0.985, v * 0.955], -1)  # a sujeira puxa levemente para o marrom
save(f"{OUT}/Act7MacroGrime.png", macro)
save(f"{OUT}/Act7MacroGrime_normal.png", height_to_normal(stain * 0.6 + c * 0.4, 6.0))
print("MACRO ok", float(v.min()), float(v.max()), float(v.mean()))
