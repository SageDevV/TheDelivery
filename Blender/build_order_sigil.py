"""O Receptor, símbolo da ordem (2026-12-24, escolhido pelo usuário), pintado em sangue no piso do ritual: a estrela invertida vira aparelho.
Uso: blender -b --factory-startup -P build_order_sigil.py -- <pasta de saída>      (PX=1024 para prévia)
Desenho em unidades do vetor (y para baixo, o mesmo de Docs/OrderSigil): estrela R = 400, dial r = 350, antenas até 506, terra até 545."""
import bpy, sys, os, math
import numpy as np
OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True); N = int(os.environ.get('PX', 4096)); L = 7.8; K = .00692
ax = (((np.arange(N) + .5) / N - .5) * L).astype(np.float32); rs = np.random.default_rng(66); T = rs.random((512, 512)).astype(np.float32); H = np.zeros((N, N), np.float32)
def save(name, a, srgb=True):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a; im.pixels.foreach_set(px[::-1].ravel()); im.filepath_raw = f'{OUT}/{name}.png'; im.file_format = 'PNG'; im.save()
def vn(u, v, s=0):
    iu, iv = np.floor(u).astype(int), np.floor(v).astype(int); fu, fv = (u - iu).astype(np.float32), (v - iv).astype(np.float32); fu = fu * fu * (3 - 2 * fu); fv = fv * fv * (3 - 2 * fv); g = lambda a, b: T[(b + s * 37) % 512, (a + s * 91) % 512]
    return (g(iu, iv) * (1 - fu) + g(iu + 1, iv) * fu) * (1 - fv) + (g(iu, iv + 1) * (1 - fu) + g(iu + 1, iv + 1) * fu) * fv
def fb(u, v, s=0, o=4): return sum(vn(u * 2 ** k, v * 2 ** k, s + k) * .5 ** (k + 1) for k in range(o)) / (1 - .5 ** o)
def win(x0, x1, y0, y1):   # recorte em metros → índices, X e Y (linha 0 = topo, Y para cima)
    i0, i1 = [int(np.clip((q / L + .5) * N, 0, N)) for q in (x0, x1)]; j0, j1 = [int(np.clip((.5 - q / L) * N, 0, N)) for q in (y1, y0)]
    if i1 - i0 < 2 or j1 - j0 < 2: return None
    X, Y = np.meshgrid(ax[i0:i1], -ax[j0:j1]); return (slice(j0, j1), slice(i0, i1)), X, Y
def lay(sl, t, s, ln_, wf, seed, wet=1.0, dab=(1.5, 2.5)):
    """t = metros andados, s = metros para o lado, wf(t) = meia largura. Pinceladas com ponta carregada, que secam em cerdas até a próxima começar por cima."""
    h = H[sl].ravel(); t, s = t.ravel(), s.ravel(); r = np.random.default_rng(seed); t0 = 0.0; wm = max(wf(0.), wf(ln_))
    while t0 < ln_:
        ln = min(r.uniform(*dab), ln_ - t0 + .02); ix = np.nonzero((t > t0 - wm * 1.6) & (t < t0 + ln + wm * 1.2) & (np.abs(s) < wm * 2.4))[0]; q = t[ix] - t0; tt = t[ix]; c = min(1, wm / .09); o = r.uniform(-.018, .018) * c; tilt = r.uniform(-.02, .02); g = r.uniform(.88, 1.14); w = wf(np.clip(tt, 0, ln_))
        z = s[ix] - o - tilt * q + ((vn(tt * 1.3, tt * 0 + seed, seed) - .5) * .07 + (fb(tt * 5, tt * 0 + 3, seed + 1, 3) - .5) * .03) * c; ww = w * g * (.84 + .34 * vn(tt * 2.3, tt * 0 + 7, seed + 2)); cap = np.where(q < 0, q / (ww * 1.25), np.where(q > ln, (q - ln) / ww, 0)); e = np.clip(1 - np.hypot(z / ww, cap), 0, 1)
        ld = np.clip(1 - q / (ln * 1.06), 0, 1); hair = vn(z * 150, q * 1.1, seed + 3) * .6 + vn(z * 430, q * 2.2, seed + 4) * .4; k = np.clip((ld * .9 + e * .45 - .14 + .22 * np.exp(-(q / .13) ** 2) + (fb(tt * 9, z * 9, seed + 5) - .5) * .55) * wet, 0, 1.3)
        ink = np.clip((k - hair * .95 + .25) * 4, 0, 1) * np.clip(e * 9 - fb(tt * 34, z * 34, seed + 6) * 2.2, 0, 1); h[ix] = np.maximum(h[ix], ink * (.30 + .70 * np.clip(k, 0, 1))); t0 += ln * r.uniform(.80, .93)
    H[sl] = h.reshape(H[sl].shape)
def V(p): return np.array((p[0] * K, -p[1] * K))
def line(a, b, w, seed, w1=None, wet=1.0, dab=(1.5, 2.5), halo=0.0):
    a, b = V(a), V(b); d = b - a; l = float(np.hypot(*d)); d = d / l; w0, w1 = w * K / 2, (w1 if w1 is not None else w) * K / 2; m = max(w0, w1) * 3 + halo * K + .05; g = win(min(a[0], b[0]) - m, max(a[0], b[0]) + m, min(a[1], b[1]) - m, max(a[1], b[1]) + m)
    if g is None: return
    sl, X, Y = g; t = (X - a[0]) * d[0] + (Y - a[1]) * d[1]; s = -(X - a[0]) * d[1] + (Y - a[1]) * d[0]; wf = lambda q: w0 + (w1 - w0) * (q / l)
    if halo: clean(sl, X, Y, np.hypot(s, np.maximum(0, np.maximum(-t, t - l))) - wf(np.clip(t, 0, l)) - halo * K)
    lay(sl, t, s, l, wf, seed, wet, dab)
def clean(sl, X, Y, d): H[sl] *= np.clip((d + (fb(X * 9, Y * 9, 88) - .5) * .05) * 60 + .5, 0, 1)   # quem pintou deixou o vão: a linha de cima passa sem encostar
def pool(x, y, r, seed, sx=1.0, rot=0.0, k=1.0):
    m = r * 2.2 * max(1, sx); g = win(x - m, x + m, y - m, y + m)
    if g is None: return
    sl, X, Y = g; xx, yy = X - x, Y - y; c, s = math.cos(rot), math.sin(rot); u, v = (xx * c + yy * s) / sx, -xx * s + yy * c; q = np.hypot(u, v) / r; q = q + ((fb(xx * 5 + seed, yy * 5 + 9, seed, 4) - .5) * 1.3 + (fb(xx * 26 + 3, yy * 26 + seed, seed + 7, 3) - .5) * .35) * min(1, r * 9); H[sl] = np.maximum(H[sl], np.clip((1 - q) * r * 60, 0, 1) * (.75 + .25 * np.clip((1 - q) * 3, 0, 1)) * k)
def dot(p, r, seed): q = V(p); pool(q[0], q[1], r * K * 1.12, seed)

P = [(400 * math.sin(math.radians(72 * i)), 400 * math.cos(math.radians(72 * i))) for i in range(5)]; mix = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t); pol = lambda r, a: (r * math.sin(a), r * math.cos(a))
# o dial: aberto em cima, entre as antenas
sl, X, Y = win(-L / 2, L / 2, -L / 2, L / 2); A0 = 2 * math.pi * .4 - .17; ang = np.arctan2(X, -Y); rad = np.hypot(X, Y); R0 = 350 * K; lay(sl, (ang + A0) * R0, rad - R0 - .02 * np.sin(ang * 3 + 1), 2 * A0 * R0, lambda q: 24 * K / 2 * (1.0 + 0 * q), 31); del ang, rad
for i in range(61):
    a = -(2 * math.pi * .4 - .20) + 2 * (2 * math.pi * .4 - .20) * i / 60
    if min(abs((a - k * 2 * math.pi / 5 + math.pi) % (2 * math.pi) - math.pi) for k in (0, 1, 4)) < .10: continue
    line(pol(374, a), pol(414 if i % 5 == 0 else 392, a), 13 if i % 5 == 0 else 9, 100 + i, 9 if i % 5 == 0 else 6, dab=(3, 4))
line(mix(P[2], P[4], .035), P[4], 27, 3); line(mix(P[3], P[1], .035), P[1], 27, 6)
# a linha horizontal: o sinal que vira chuvisco
q = np.random.default_rng(77); n = 46; pts = []
for i in range(n + 1): t = i / n; e = max(0, 1 - abs(t - .5) / .30) ** .8; m = mix(P[4], P[1], t); pts.append((m[0], m[1] + (1 if i % 2 else -1) * (.35 + .65 * q.random()) * 62 * e))
g = win(P[4][0] * K, P[1][0] * K, -P[1][1] * K - .5, -P[1][1] * K + .5); clean(g[0], g[1], g[2], np.abs(g[2] + P[1][1] * K) - np.maximum(.10, .50 * np.clip(1 - np.abs(g[1]) / (.62 * P[1][0] * K), 0, 1) ** .8))
i = 0
while i < n:   # nos trechos retos, uma pincelada só
    j = i + 1
    while j < n and abs(pts[j][1] - P[1][1]) < 2 and abs(pts[j + 1][1] - P[1][1]) < 2: j += 1
    line(pts[i], pts[j], 17, 200 + i, 13, 1.1, dab=(.8, 1.4)); i = j
# as antenas em V, telescópicas, da ponta de baixo para fora
for e, sd in ((P[3], 11), (P[2], 21)):
    f = lambda t: mix(P[0], e, t); line(f(0), f(1.06), 38, sd, 20, 0, halo=11)
    for a, b, w in ((0, .37, 38), (.35, .67, 31), (.65, .94, 24), (.92, 1.14, 16), (1.12, 1.25, 10)): line(f(a), f(b), w, sd + int(a * 9), w * .9, 1.08)
    d = (e[1] - P[0][1], -(e[0] - P[0][0])); l = math.hypot(*d); d = (d[0] / l, d[1] / l)
    for t, w in ((.36, 27), (.66, 22), (.93, 17)): c = f(t); line((c[0] - d[0] * w, c[1] - d[1] * w), (c[0] + d[0] * w, c[1] + d[1] * w), 12, sd + int(t * 50), dab=(3, 4))
    dot(f(1.265), 15, sd + 2)
# a tela que se apaga: moldura, a linha e o ponto
hx, hy, cy = 85, 62, -22; path = []
for k in range(73): a = k / 72 * 2 * math.pi; c, s = math.cos(a), math.sin(a); p = 4.6; r = (abs(c) ** p + abs(s) ** p) ** (-1 / p); path.append((hx * r * c, cy + hy * r * s))
g = win(-hx * K - .12, hx * K + .12, -(cy + hy) * K - .12, -(cy - hy) * K + .12); d = ((np.abs(g[1]) / ((hx + 16) * K)) ** 4.6 + (np.abs(g[2] + cy * K) / ((hy + 16) * K)) ** 4.6) ** (1 / 4.6); clean(*g, (d - 1) * .5)
for k in range(0, 72, 18): [line(path[k + m], path[k + m + 1], 16, 300 + k, dab=(3, 4)) for m in range(18)]
line((-68, cy), (0, cy), 4, 340, 13, 1.1); line((68, cy), (0, cy), 4, 341, 13, 1.1); dot((0, cy), 21, 342); dot(P[0], 26, 343); dot(P[1], 19, 344); dot(P[4], 19, 345)
line(P[0], (0, 474), 21, 350, 19, 1.1); [line((-x, y), (x, y), w, 351 + x, w * .9, 1.1) for x, y, w in ((96, 479, 21), (62, 513, 18), (28, 545, 15))]
for i in range(380):   # respingos: a maioria perto dos traços, esticados para fora
    g_ = rs.random(); r = R0 + rs.normal(0, .34) if g_ < .5 else rs.random() ** .5 * 3.1; t = rs.random() * 6.283; pool(r * math.sin(t), r * math.cos(t), .004 + .018 * rs.random() ** 3.2, i % 60, 1 + 1.6 * rs.random() ** 3, math.pi / 2 - t)
for x, y, r, sd in ((-.95, -.35, .10, 52), (1.02, .55, .07, 53), (-.2, -1.75, .08, 54), (1.6, -1.1, .06, 55)): pool(x, y, r, sd)
# alguém foi arrastado dali para o fundo da sala: duas faixas largas, quase secas, a partir do alto da tela
keep = H.copy(); H[:] = 0; sl, X, Y = win(-1.2, 1.2, .6, 3.9)
for o, sd in ((-.13, 71), (.15, 73)): lay(sl, Y - .72, X - o - .10 * np.sin(Y * 1.1), 2.9, lambda q: .12 + 0 * q, sd, .52, (4, 5))
H[sl] *= np.clip((3.45 - Y - .35 * vn(X * 22, X * 0 + 2, 77)) / 1.1, 0, 1) * .9; H = np.maximum(keep, H); del keep
X, Y = np.meshgrid(ax, -ax); A = np.clip(H * 2.4, 0, 1); thick = np.clip(H + (fb(X * 14 + 50, Y * 14 + 50, 9) - .5) * .5 * (H > 0), 0, 1); old = fb(X * 1.1 + 20, Y * 1.1 + 20, 17); wetk = np.clip(thick * 1.25 - old * .55, 0, 1)[..., None]
dry, fresh, edge = np.array([.110, .011, .008], np.float32), np.array([.285, .004, .005], np.float32), np.array([.040, .006, .005], np.float32); rgb = dry * (1 - wetk) + fresh * wetk; rim = np.clip(1 - np.abs(A - .55) * 3, 0, 1)[..., None]; rgb = rgb * (1 - rim * .5) + edge * rim * .5; rgb = rgb * (.82 + .36 * fb(X * 60 + 80, Y * 60 + 80, 23)[..., None])
out = np.zeros((N, N, 4), np.float32); out[..., :3] = np.clip(rgb, 0, 1) ** (1 / 1.25); out[..., 3] = A; save('OrderPentagram_Base', out); hh = thick * A; q_ = N / 4096; gx = np.gradient(hh, axis=1) * 2.6 * q_; gy = -np.gradient(hh, axis=0) * 2.6 * q_; n = np.dstack([-gx, -gy, np.ones_like(gx)]); n /= np.linalg.norm(n, axis=2, keepdims=True); save('OrderPentagram_Normal', n[::2, ::2] * .5 + .5, False)
mk = np.zeros((N // 2, N // 2, 4), np.float32); mk[..., 1] = 1; mk[..., 3] = (.34 + .58 * wetk[..., 0])[::2, ::2]; save('OrderPentagram_Mask', mk, False)
pv = np.ones((N // 4, N // 4, 4), np.float32); a4 = A[::4, ::4, None]; pv[..., :3] = .42 * (1 - a4) + out[::4, ::4, :3] * a4; save('_previa', pv); # piso (RitualStone.shader): R espessura, G contorno macio (o limiar se decide na foto do concreto), B o que o concreto bebeu em volta, A velho
def blur(a, r, n=3):
    for _ in range(n):
        for ax_ in (0, 1): c = np.cumsum(np.pad(a, [(r + 1, r) if k == ax_ else (0, 0) for k in (0, 1)], mode='edge'), axis=ax_, dtype=np.float64); a = ((c[2 * r + 1:] - c[:-2 * r - 1]) if ax_ == 0 else (c[:, 2 * r + 1:] - c[:, :-2 * r - 1])).astype(np.float32) / (2 * r + 1)
    return a
bo = np.zeros((N, N, 4), np.float32); bo[..., 0] = np.clip(blur(H, max(1, N // 4096), 1), 0, 1); bo[..., 1] = blur(A, max(1, 3 * N // 4096)); bo[..., 2] = blur(A, max(1, 11 * N // 4096)); bo[..., 3] = np.clip(old * 1.1 - .05, 0, 1); save('RitualBlood', bo, False)
print('sangue cobre %.1f%%' % (A.mean() * 100)); print('PRONTO')
