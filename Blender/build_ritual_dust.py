"""Poeira do desabamento e do baque: nuvem volumétrica marchada (sem foto, sem compra). Folha 4×4 de uma nuvem que se abre.
R = luz vinda de cima, G = da direita, B = da esquerda, A = opacidade. O shader DustPuff mistura os três pela direção da lâmpada.
Uso: blender -b --factory-startup -P build_ritual_dust.py -- <saída.png>"""
import bpy, sys, numpy as np
OUT = sys.argv[sys.argv.index('--') + 1]; C, S, F = 256, 40, 16; T = np.random.default_rng(4).random((64, 64, 64), np.float32)
def vn(x, y, z):
    i, j, k = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32), np.floor(z).astype(np.int32); a, b, c = x - i, y - j, z - k; a, b, c = a*a*(3-2*a), b*b*(3-2*b), c*c*(3-2*c); g = lambda p, q, r: T[(i+p) & 63, (j+q) & 63, (k+r) & 63]
    return ((g(0,0,0)*(1-a)+g(1,0,0)*a)*(1-b)+(g(0,1,0)*(1-a)+g(1,1,0)*a)*b)*(1-c)+((g(0,0,1)*(1-a)+g(1,0,1)*a)*(1-b)+(g(0,1,1)*(1-a)+g(1,1,1)*a)*b)*c
M = 96; ax = (np.arange(M, dtype=np.float32) + .5) / M * 2 - 1; X, Y, Z = np.meshgrid(ax, ax, ax[::2], indexing='ij')   # densidade em grade; x direita, y cima, z fundo
sheet = np.zeros((C * 4, C * 4, 4), np.float32)
def up(a, n):   # bicúbica simples por dobras de cosseno
    m = a.shape[0]; t = (np.arange(n) + .5) / n * m - .5; i = np.clip(np.floor(t).astype(int), 0, m - 2); f = np.clip(t - i, 0, 1).astype(np.float32); f = f*f*(3-2*f); a = a[i] * (1 - f)[:, None] + a[i + 1] * f[:, None]; return a[:, i] * (1 - f)[None] + a[:, i + 1] * f[None]
for f in range(F):
    e = f / (F - 1); r = .44 + .40 * e ** .6; q = np.sqrt(X * X + (Y * 1.06) ** 2 + Z * Z) / r; w = 2.2 + 1.0 * e; ox, oy = 3.1 + e * .5, 7.7 - e * 1.1
    px, py, pz = X * w + ox, Y * w + oy, Z * w + 1.3 + e * .8; wx = vn(px * .9 + 9, py * .9, pz * .9) - .5; n = vn(px + wx * 1.4, py + wx, pz) * .50 + vn(px * 2.1 + 5, py * 2.1 + wx * 1.5, pz * 2.1) * .26 + vn(px * 4.4, py * 4.4 + 3, pz * 4.4) * .15 + vn(px * 9.1, py * 9.1, pz * 9.1 + 7) * .09
    d = np.clip((1.10 - q) * 1.5 + (n - .52) * (3.0 + 1.0 * e) - .10 * e, 0, 1) * np.clip((1.02 - np.sqrt(X*X + Y*Y)) * 8, 0, 1); k = 9.0 * (1 - .55 * e); dz, dx = 4 / M, 2 / M
    def shade(a, axis, flip):
        c = np.flip(a, axis) if flip else a; c = np.cumsum(c, axis) - c * .5; c = np.flip(c, axis) if flip else c; return np.exp(-c * dx * k * .75) * .80 + np.exp(-c * dx * k * .18) * .20
    Tr = np.exp(-(np.cumsum(d, 2) - d) * dz * k); al = (1 - np.exp(-d * dz * k)) * Tr; A = al.sum(2); L = [(al * shade(d, 1, True)).sum(2), (al * shade(d, 0, True)).sum(2), (al * shade(d, 0, False)).sum(2)]
    A2 = np.clip(up(A, C), 0, 1); out = np.dstack([np.clip(up(l / np.maximum(A, .02), C), 0, 1) for l in L] + [A2 * (1 - .30 * e)]); g = out.transpose(1, 0, 2)[::-1]; r0, c0 = f // 4, f % 4; sheet[r0 * C:(r0 + 1) * C, c0 * C:(c0 + 1) * C] = g; print('quadro', f, round(float(A2.mean()), 3), flush=True)
im = bpy.data.images.new('d', C * 4, C * 4, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'STRAIGHT'; im.pixels.foreach_set(sheet[::-1].ravel()); im.filepath_raw = OUT; im.file_format = 'PNG'; im.save(); print('PRONTO')
