"""ATO 6 — texturas fotográficas (2026-12-01). Pedido: "Melhore o realismo das texturas de forma geral desse ato".

Fontes: imagens geradas na Meshy (text-to-image nano-banana-2) em <pasta_raw>. Para cada uma:
  1. recorta a área útil (sem moldura/faixas de pintura),
  2. deixa CONTÍNUA (tileable): padrões regulares (tijolo, telha, telha de zinco, tábua, piso, bloquete) são recortados
     num múltiplo do período achado por autocorrelação e as bordas são costuradas numa faixa estreita; texturas
     naturais (asfalto, terra, reboco...) usam o cruzamento com a cópia deslocada em meia volta,
  3. grava <nome>_base.png (cor), <nome>_normal.png (relevo pela luminância) e <nome>_mask.png
     (R = metal 0, A = suavidade do URP Lit), 1024².
Terreno: <nome>_terrain.png com o alfa = suavidade baixa (o Terrain/Lit do URP lê a suavidade no alfa do difuso).
Uso: blender -b --python make_photo_textures.py -- <pasta_raw> <pasta_saida>
"""
import bpy, sys, os
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
RAW, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)
N = 1024

# nome: (crop u0,v0,u1,v1 em fração; padrão regular?; força do relevo; suavidade base; terreno?)
SPEC = {
    "asphalt":   ((0.06, 0.04, 0.44, 0.96), False, 2.0, 0.42, False),
    "grass":     ((0.07, 0.07, 0.93, 0.93), False, 2.5, 0.10, True),
    "forest":    ((0.02, 0.02, 0.98, 0.98), False, 3.0, 0.12, True),
    "dirt":      ((0.02, 0.02, 0.98, 0.98), False, 2.5, 0.08, True),
    "plaster":   ((0.02, 0.02, 0.98, 0.98), False, 1.5, 0.22, False),
    "whitewash": ((0.02, 0.02, 0.98, 0.98), False, 2.0, 0.18, False),
    "taipa":     ((0.02, 0.02, 0.62, 0.98), False, 3.0, 0.06, False),   # sem as varas da direita
    "concrete":  ((0.02, 0.02, 0.98, 0.98), False, 2.0, 0.16, False),
    "bark":      ((0.02, 0.02, 0.98, 0.98), False, 4.0, 0.06, False),
    "brick":     ((0.01, 0.01, 0.99, 0.99), True, 3.0, 0.12, False),
    "rooftile":  ((0.01, 0.01, 0.99, 0.99), True, 3.5, 0.20, False),
    "tin":       ((0.01, 0.01, 0.99, 0.99), True, 3.0, 0.42, False),
    "wood":      ((0.01, 0.01, 0.99, 0.99), True, 3.0, 0.18, False),
    "floortile": ((0.01, 0.01, 0.99, 0.99), True, 2.0, 0.32, False),
    "pavers":    ((0.01, 0.01, 0.99, 0.99), True, 2.5, 0.22, False),
}


def load(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, im.channels)
    bpy.data.images.remove(im)
    if a.shape[2] == 3: a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    return a   # linhas de baixo para cima, sRGB (valores do arquivo)


def save(path, a):
    h, w = a.shape[:2]
    if a.shape[2] == 3: a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels = np.clip(a, 0, 1).astype(np.float32).ravel()
    im.filepath_raw = path; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)


def resize(a, w, h):
    H, W = a.shape[:2]
    ys = (np.arange(h) + 0.5) * H / h - 0.5; xs = (np.arange(w) + 0.5) * W / w - 0.5
    y0 = np.clip(np.floor(ys).astype(int), 0, H - 1); x0 = np.clip(np.floor(xs).astype(int), 0, W - 1)
    y1 = np.clip(y0 + 1, 0, H - 1); x1 = np.clip(x0 + 1, 0, W - 1)
    fy = np.clip(ys - y0, 0, 1)[:, None, None]; fx = np.clip(xs - x0, 0, 1)[None, :, None]
    top = a[y0][:, x0] * (1 - fx) + a[y0][:, x1] * fx
    bot = a[y1][:, x0] * (1 - fx) + a[y1][:, x1] * fx
    return top * (1 - fy) + bot * fy


def period(gray, axis):
    """Período dominante (px) do padrão ao longo de 'axis' por autocorrelação da média das linhas."""
    prof = gray.mean(axis=1 - axis)
    prof = prof - prof.mean()
    n = len(prof)
    f = np.fft.rfft(prof, 2 * n); ac = np.fft.irfft(f * np.conj(f))[:n]
    ac /= ac[0] + 1e-9
    lo, hi = max(12, n // 40), n // 2
    k = lo + int(np.argmax(ac[lo:hi]))
    return k, ac[k]


def seam_blend(a, band, prx, pry):
    """O recorte tem período inteiro: perto da borda direita/de cima a imagem se aproxima, aos poucos, da coluna/linha
    que vem UM PERÍODO antes do começo (a[:, p-b+i]), que é o que continua na coluna 0 depois da volta."""
    h, w = a.shape[:2]
    out = a.copy()
    if prx:
        b = min(band, prx - 1)
        for i in range(b):
            t = 0.5 - 0.5 * np.cos(np.pi * (i + 1) / b)
            out[:, w - b + i] = out[:, w - b + i] * (1 - t) + a[:, prx - b + i] * t
    else:
        out = offset_blend(out, axes=(1,))
    src = out.copy()
    if pry:
        b = min(band, pry - 1)
        for i in range(b):
            t = 0.5 - 0.5 * np.cos(np.pi * (i + 1) / b)
            out[h - b + i] = out[h - b + i] * (1 - t) + src[pry - b + i] * t
    else:
        out = offset_blend(out, axes=(0,))
    return out


def offset_blend(a, axes=(0, 1)):
    """Cruzamento com a cópia deslocada meia volta: as bordas viram o miolo contínuo do original."""
    h, w = a.shape[:2]
    sh = a
    if 0 in axes: sh = np.roll(sh, h // 2, 0)
    if 1 in axes: sh = np.roll(sh, w // 2, 1)
    def ramp(n, on):
        if not on: return np.ones(n, np.float32)
        x = (np.arange(n) + 0.5) / n
        d = np.minimum(x, 1 - x) * 2           # 0 na borda, 1 no meio
        return np.clip((d - 0.0) / 0.45, 0, 1) ** 1.5
    m = (ramp(h, 0 in axes)[:, None] * ramp(w, 1 in axes)[None, :])[..., None]
    # mistura por "altura": onde a luminância do original é maior ele ganha (menos fantasma que a média)
    lum = a[..., :3].mean(2, keepdims=True); lum2 = sh[..., :3].mean(2, keepdims=True)
    m = np.clip(m + (lum - lum2) * 0.8 * m * (1 - m) * 4, 0, 1)
    return a * m + sh * (1 - m)


def blur(x, r):
    if r < 1: return x
    k = np.ones(2 * r + 1, np.float32) / (2 * r + 1)
    p = np.pad(x, ((r, r), (r, r)), mode='wrap')
    p = np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 1, p)
    p = np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 0, p)
    return p


for name, (crop, regular, strength, smooth, terrain) in SPEC.items():
    src = os.path.join(RAW, name + ".png")
    if not os.path.exists(src): print("FALTA", name); continue
    a = load(src)
    H, W = a.shape[:2]
    u0, v0, u1, v1 = crop
    a = a[int(v0 * H):int(v1 * H), int(u0 * W):int(u1 * W)]
    if regular:
        g = a[..., :3].mean(2)
        px, qx = period(g, 1); py, qy = period(g, 0)
        w = a.shape[1]; h = a.shape[0]
        cw = (w // px) * px if qx > 0.15 else w
        ch = (h // py) * py if qy > 0.15 else h
        a = a[(h - ch) // 2:(h - ch) // 2 + ch, (w - cw) // 2:(w - cw) // 2 + cw]
        a = resize(a, N, N)
        prx = int(round(px * N / cw)) if qx > 0.15 else 0
        pry = int(round(py * N / ch)) if qy > 0.15 else 0
        a = seam_blend(a, 28, prx, pry)
        print(f"TEX {name}: período {px}px/{py}px (corr {qx:.2f}/{qy:.2f}), recorte {cw}x{ch}")
    else:
        a = resize(a, N, N)
        a = offset_blend(a)
        print(f"TEX {name}: contínua por cruzamento")
    rgb = a[..., :3]
    # equaliza a luz (tira gradiente de iluminação de grande escala)
    lum = rgb.mean(2)
    low = blur(lum, 96)
    rgb = rgb * (lum.mean() / np.maximum(low, 1e-3))[..., None] ** 0.85
    rgb = np.clip(rgb, 0, 1)
    save(os.path.join(OUT, f"{name}_base.png"), rgb)
    # relevo: luminância passa-alta (linear)
    lin = np.power(rgb, 2.2).mean(2)
    hgt = lin - blur(lin, 24)
    gy, gx = np.gradient(blur(hgt, 1) * strength * 6.0)
    nrm = np.stack([-gx, -gy, np.ones_like(gx)], -1); nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    save(os.path.join(OUT, f"{name}_normal.png"), nrm * 0.5 + 0.5)
    # suavidade: frestas/rejunte (escuros) mais ásperos
    hs = (hgt - hgt.min()) / (np.ptp(hgt) + 1e-6)
    sm = np.clip(smooth * (0.55 + 0.9 * hs), 0, 1)
    mask = np.stack([np.zeros_like(sm), np.ones_like(sm), np.zeros_like(sm), sm], -1)
    save(os.path.join(OUT, f"{name}_mask.png"), mask)
    if terrain:
        t = np.concatenate([rgb, np.full(rgb.shape[:2] + (1,), 0.05, np.float32)], 2)
        save(os.path.join(OUT, f"{name}_terrain.png"), t)
print("PHOTO OK")
