"""O Casulo (2026-12-25): o receptáculo do Deus da ordem, suspenso sobre o Receptor. Uma crisálida de fita magnética, VAZIA (decisão do usuário: nenhum corpo dentro; é a consciência das vítimas que chega pelos cabos). 0 créditos.
Uso: blender -b --factory-startup -P build_ritual_cocoon.py -- <saida.fbx> <mapa.png> <veias.txt> [previa.png]
Origem no nó de cima, corpo para -Z (3,1 m), frente em -Y, metros. Cada tira segue a geodésica do corpo (relação de Clairaut: r·cos = constante), como fita esticada.
UV0 = (través 0-1, metros ao longo). UV1 = (volta 0-1, altura 0-1) para o mapa. UV2 = (tipo + oclusão, camada 0-1). UV3 = (soltura, semente).
Tipos: 0 membrana, 1 óxido, 2 verso preto, 3 aço, 4 latão, 5 porcelana, 6 borracha, 7 fita opaca (longe do mapa). Mapa: R = camadas/16, G = altura da camada de cima (borrada)."""
import bpy, sys, os, math
import numpy as np
A = sys.argv[sys.argv.index('--') + 1:]; FBX, MAP, VEINS = A[:3]; PREV = A[3] if len(A) > 3 else None
bpy.ops.wm.read_factory_settings(use_empty=True); rs = np.random.default_rng(405); L = 3.10; TAU = 2 * math.pi; NT, NZ = 512, 1024; HMAX = .030
def U(a, b): return float(rs.uniform(a, b))
def sm(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)

# ------------------------------------------------------------------ a forma: uma crisálida, larga embaixo e terminando em ponta, torta como coisa que cresceu sozinha; nenhum volume pode lembrar gente
Z = -np.arange(NZ) / (NZ - 1) * L; T = np.arange(NT) / NT * TAU
kz = [0, .10, .28, .55, .95, 1.40, 1.85, 2.22, 2.52, 2.76, 2.93, 3.04, 3.10]; kr = [.050, .060, .108, .200, .325, .425, .492, .505, .440, .325, .210, .115, .012]
def spline(x, y, q):   # Catmull-Rom monotônico o bastante
    x, y = np.array(x), np.array(y); m = np.gradient(y, x); i = np.clip(np.searchsorted(x, q) - 1, 0, len(x) - 2); h = x[i + 1] - x[i]; t = (q - x[i]) / h
    return (2 * t**3 - 3 * t**2 + 1) * y[i] + (t**3 - 2 * t**2 + t) * h * m[i] + (-2 * t**3 + 3 * t**2) * y[i + 1] + (t**3 - t**2) * h * m[i + 1]
base = spline(kz, kr, -Z); G = np.repeat(base[None], NT, 0)
def ang(a, b): return (a - b + math.pi) % TAU - math.pi
def bulge(th, z, amp, wt, wz): G[:] += amp * np.exp(-(ang(T, th) / wt)**2)[:, None] * np.exp(-((Z - z) / wz)**2)[None]
for th, z, amp, wt, wz in [(.6, -1.75, .045, 1.5, .55), (3.6, -2.15, .040, 1.4, .50), (2.2, -1.15, .030, 1.3, .40), (5.1, -1.45, .026, 1.2, .45)]: bulge(th, z, amp, wt, wz)
for k in range(34): bulge(U(0, TAU), -U(.4, 2.9), U(-.018, .020), U(.30, .8), U(.08, .26))
CINCH = [-.60, -1.66, -2.56]
for c in CINCH: G *= (1 - .11 * np.exp(-((Z - c) / .055)**2))[None]
G *= np.where(Z > -.12, 1, 1)[None]
def samp(g, th, z):
    a = (np.asarray(th) % TAU) / TAU * NT; b = np.clip(-np.asarray(z) / L, 0, 1) * (NZ - 1); i = np.floor(a).astype(int); j = np.minimum(np.floor(b).astype(int), NZ - 2); f, h = a - i, b - j; i0, i1 = i % NT, (i + 1) % NT
    return (g[i0, j] * (1 - f) + g[i1, j] * f) * (1 - h) + (g[i0, j + 1] * (1 - f) + g[i1, j + 1] * f) * h
def pos(th, z, r): return np.stack([np.cos(th) * r, np.sin(th) * r, np.asarray(z) * np.ones_like(th)], -1)
def nrm(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def normal(g, th, z):
    e, f = .02, .012; a = pos(th + e, z, samp(g, th + e, z)) - pos(th - e, z, samp(g, th - e, z)); b = pos(th, z - f, samp(g, th, z - f)) - pos(th, z + f, samp(g, th, z + f)); n = nrm(np.cross(b, a)); o = np.stack([np.cos(th), np.sin(th), 0 * th], -1); return np.where((n * o).sum(-1, keepdims=True) < 0, -n, n)

V, F, U0, U1, U2, U3 = [], [], [], [], [], []; nv = 0
def add(v, f, u0, u1, kind, ao, h, sway, seed):
    global nv
    n = len(v); V.append(v); F.append(np.asarray(f) + nv); U0.append(u0); U1.append(u1); a = np.broadcast_to(np.asarray(ao, float), n); U2.append(np.stack([kind + .05 + .9 * np.clip(a, 0, 1), np.broadcast_to(np.asarray(h, float), n)], -1)); U3.append(np.stack([np.broadcast_to(np.asarray(sway, float), n), np.full(n, seed)], -1)); nv += n
def gridfaces(n, m, wrap=False):   # n fileiras, m colunas
    i, j = np.meshgrid(np.arange(n - 1), np.arange(m if wrap else m - 1), indexing='ij'); a = i * m + j; b = i * m + (j + 1) % m; return np.stack([a, b, b + m, a + m], -1).reshape(-1, 4)

# ------------------------------------------------------------------ a membrana
mz, mt = 260, 168; zz = -np.linspace(0, 1, mz)**.97 * L; tt = np.arange(mt + 1) / mt * TAU; ZZ, TT = np.meshgrid(zz, tt, indexing='ij'); w = .0035 * np.sin(TT * 9 + ZZ * 21 + 2 * np.sin(ZZ * 7)) * np.sin(ZZ * 34 + np.sin(TT * 3) * 3)
R = np.maximum(samp(G, TT, ZZ) - .006 + w, .004); add(pos(TT.ravel(), ZZ.ravel(), R.ravel()), gridfaces(mz, mt + 1), np.stack([TT.ravel() * .5, -ZZ.ravel()], -1), np.stack([TT.ravel() / TAU, -ZZ.ravel() / L], -1), 0, 1, 0, 0, .5)

# ------------------------------------------------------------------ as fitas
PX = 2048; cover = np.zeros((PX, PX), np.uint8); topH = np.zeros((PX, PX), np.float32); total = 0.0
def geo(c, th0, z0, up, length, ds=.018, wob=0.0):
    n = int(length / ds); th, z = np.empty(n), np.empty(n); t, q, s = th0, z0, (1 if up else -1); f1, f2 = U(0, 9), U(.6, 1.6)
    for i in range(n):
        th[i], z[i] = t, q; r = float(samp(G, t, q)); cc = c * (1 + wob * math.sin(i * ds * f2 + f1)); co = min(1.0, cc / max(r, 1e-3))
        if co >= .9995: s = -1 if q > -1.9 else 1; co = .999   # a volta natural perto das pontas
        si = math.sqrt(1 - co * co); g = float(samp(G, t, q - .01) - samp(G, t, q + .01)) / .02; t += co * ds / max(r, .03); q += s * si * ds / math.sqrt(1 + g * g)
        if q > -.05: q, s = -.05, -1
        if q < -L + .006: q, s = -L + .006, 1
    return th, z
def taut(r, n=40):   # esticada: passa por cima dos vales
    r0 = r.copy()
    for _ in range(n): r = np.maximum(r0, np.concatenate([[r[0]], (r[:-2] + r[2:]) / 2, [r[-1]]]))
    return r
def ribbon(th, z, r, w, h, kind, seed, across, twist, sway=0.0, off=None, op=1.0):
    global total
    P = pos(th, z, r); 
    if off is not None: P = P + off
    t = nrm(np.gradient(P, axis=0)); n = normal(G, th, z); n = nrm(n - (n * t).sum(-1, keepdims=True) * t); b = np.cross(n, t); a = twist * np.sin(np.arange(len(th)) * .05 + seed * 40)
    b2 = b * np.cos(a)[:, None] + n * np.sin(a)[:, None]; m = across + 1; k = np.linspace(-.5, .5, m); v = P[:, None] + b2[:, None] * (k * w)[None, :, None] + n[:, None] * ((.25 - k**2) * w * .05)[None, :, None]; s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); total += s[-1]
    vt = np.arctan2(v[..., 1], v[..., 0]) / TAU; ref = th[:, None] / TAU; vt = vt + np.round(ref - vt); add(v.reshape(-1, 3), gridfaces(len(th), m), np.stack([np.tile(k + .5, len(th)), np.repeat(s, m)], -1), np.stack([vt.ravel(), np.clip(-v[..., 2].ravel() / L, 0, 1)], -1), kind, op, h, np.repeat(np.broadcast_to(sway, len(th)), m), seed)
    if off is None or np.ndim(sway) == 0:   # no mapa (por posição: volta e altura): quantas camadas a luz atravessa aqui
        q = np.linspace(0, len(th) - 1, max(3, int(s[-1] / .0010))); C = np.stack([np.interp(q, np.arange(len(th)), P[:, k_]) for k_ in range(3)], -1); B = np.stack([np.interp(q, np.arange(len(th)), b[:, k_]) for k_ in range(3)], -1); o = np.arange(-w / 2, w / 2, .0010); Q = C[:, None] + B[:, None] * o[None, :, None]; X = np.arctan2(Q[..., 1], Q[..., 0]) / TAU; Y = Q[..., 2] / -L; ix = np.unique((np.floor(X * PX).astype(int) % PX) * PX + np.clip((Y * PX).astype(int), 0, PX - 1)); cover.ravel()[ix] += 1; topH.ravel()[ix] = np.maximum(topH.ravel()[ix], h)

SURF = G; N = 330; WID = [.0127, .019, .0254, .0254, .038, .0508]
def lay(i, g, h, late=False, pole=False):
    w = WID[rs.integers(0, len(WID))] if not late else WID[rs.integers(0, 4)]; c = .035 + .50 * .86 * rs.beta(1.7, 1.15) if not pole else U(.07, .20); z0 = -U(.25, 2.9); r0 = float(samp(G, 0, z0)); c = min(c, r0 * .985); th, z = geo(c, U(0, TAU), z0, rs.random() < .5, U(1.1, 3.6) if not late else U(.9, 2.2), wob=U(0, .10)); r = taut(samp(g, th, z)) + h * HMAX + .001
    kind = 1 if rs.random() < .60 else 2; off = None; sway = 0.0; tw = math.radians(U(0, 7))
    if late and rs.random() < .45:   # um trecho que se soltou e pende
        n = len(th); a, m = int(U(.1, .5) * n), int(U(.25, .5) * n); e = np.zeros(n); e[a:a + m] = np.sin(np.linspace(0, math.pi, len(e[a:a + m])))**2; amp = U(.03, .13); o = np.stack([np.cos(th), np.sin(th), 0 * th], -1); off = o * (e * amp)[:, None] + np.array([0, 0, -1.]) * (e * amp * U(.6, 1.6))[:, None]; sway = e
    ribbon(th, z, r, w, h, kind, U(0, 1), 3 if w > .03 else 2, tw, sway, off)
def strap(h, late=False):   # atravessa o fundo de um lado ao outro, sem dar a volta no polo: é o que fecha a ponta de baixo
    a = U(0, TAU); c = U(-.24, .24); zt = -U(2.15, 2.72); n = 260; y = np.linspace(-.62, .62, n); x = c + .03 * np.sin(y * U(2, 5) + a); th = np.arctan2(y * math.cos(a) + x * math.sin(a), x * math.cos(a) - y * math.sin(a)); rho = np.hypot(x, y); zz_ = np.linspace(-1.9, -L + .001, 1500); z = np.empty(n)
    for i in range(n): rr = samp(G, np.full(1500, th[i]), zz_); k = np.nonzero(rr >= rho[i])[0]; z[i] = zz_[k[-1]] if len(k) else 9
    z = np.where(z < 5, np.convolve(np.pad(z, 4, mode="edge"), np.ones(9) / 9, "valid"), z)
    ok = z < zt; i0, i1 = np.argmax(ok), n - np.argmax(ok[::-1])
    if i1 - i0 < 30 or not ok[i0:i1].all(): return
    th, z, rho = np.unwrap(th[i0:i1]), z[i0:i1], rho[i0:i1]; n_ = normal(G, th, np.clip(z, -L + .03, 0)); off = n_ * (h * HMAX + .0012)[None] if np.ndim(h) else n_ * (h * HMAX + .0012); ribbon(th, z, np.maximum(rho, 1e-4), WID[rs.integers(1, len(WID))], h, 1 if rs.random() < .6 else 2, U(0, 1), 3, math.radians(U(0, 5)), 0.0, off)
for i in range(N):
    lay(i, G, .02 + .62 * i / N, pole=i % 11 == 0)
    if i % 6 == 0: strap(.02 + .62 * i / N)
under = topH.copy()

# ------------------------------------------------------------------ tubos: cabos, cintas de aço, conectores
def tube(P, r, kind, sides, seed, ao=1.0, h=1.0, sway=0.0, close=False):
    P = np.asarray(P, float); n = len(P); r = np.broadcast_to(np.asarray(r, float), n); t = nrm(np.gradient(P, axis=0)); up = np.array([.31, .22, .92]); x = nrm(np.cross(t, up)); y = np.cross(t, x); a = np.arange(sides + 1) / sides * TAU
    v = P[:, None] + (x[:, None] * np.cos(a)[None, :, None] + y[:, None] * np.sin(a)[None, :, None]) * r[:, None, None]; s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); th = np.arctan2(v[..., 1], v[..., 0]) / TAU % 1
    add(v.reshape(-1, 3), gridfaces(n, sides + 1), np.stack([np.tile(a / TAU, n), np.repeat(s, sides + 1)], -1), np.stack([th.ravel(), np.clip(-v[..., 2].ravel() / L, 0, 1)], -1), kind, ao, h, np.repeat(np.broadcast_to(sway, n), sides + 1), seed)
def lathe(prof, at, ax, kind, n, seed, ao=1.0):
    ax = np.array(ax, float); ax /= np.linalg.norm(ax); x = np.cross(ax, [.3, .5, .8]); x /= np.linalg.norm(x); y = np.cross(ax, x); a = np.arange(n + 1) / n * TAU; pr = []
    for (r0, d0), (r1, d1) in zip(prof[:-1], prof[1:]): pr += [(r0, d0), (r1, d1)]   # quina viva: cada trecho com a sua normal
    pr = np.array(pr); v = np.array(at)[None, None] + ax[None, None] * pr[:, 1][:, None, None] + (x[None] * np.cos(a)[:, None] + y[None] * np.sin(a)[:, None])[None] * pr[:, 0][:, None, None]; f = gridfaces(len(pr), n + 1); f = f[(f[:, 0] // (n + 1)) % 2 == 0]; th = np.arctan2(v[..., 1], v[..., 0]) / TAU % 1
    add(v.reshape(-1, 3), f, np.stack([np.tile(a / TAU, len(pr)), np.repeat(pr[:, 1], n + 1)], -1), np.stack([th.ravel(), np.clip(-v[..., 2].ravel() / L, 0, 1)], -1), kind, ao, 1.0, 0, seed)

# as veias: cada cabo chega do alto, encosta no corpo, corre em volta e morre num conector. Vai para o txt: quem desenha é o sistema de cabos da sala.
G2 = G.copy(); veins = []; plugs = []
def bump(th, z, h, rad):
    for t, q in zip(th, z):
        r = float(samp(G, t, q)); j = int(np.clip(-q / L, 0, 1) * (NZ - 1)); dj = int(rad * 2.4 / (L / NZ)) + 1; di = int(rad * 2.4 / max(r, .05) / (TAU / NT)) + 1; J = np.clip(np.arange(j - dj, j + dj + 1), 0, NZ - 1); I = np.arange(int(t / TAU * NT) - di, int(t / TAU * NT) + di + 1); d = np.hypot((I[:, None] * TAU / NT - t) * r, (Z[J][None] - q)) / rad; H = h * np.clip(1.25 - .55 * d, 0, 1); I = I % NT; G2[np.ix_(I, J)] = np.maximum(G2[np.ix_(I, J)], G[np.ix_(I, J)] + H)
tries = 0
while len(veins) < 24 and tries < 900:
    tries += 1; k = len(veins); rad = U(.0075, .0150); zs = -U(.30, .85); c = U(.05, .20); th, z = geo(c, k / 24 * TAU + U(-.12, .12), zs, False, U(.45, 1.95), ds=.02, wob=.06)
    if z[-1] < -2.85 or z[-1] > -.7: continue
    end = pos(np.array([th[-1]]), np.array([z[-1]]), samp(G, th[-1:], z[-1:]))[0]
    if any(np.linalg.norm(end - p[0]) < .20 for p in plugs) or any(abs(z[-1] - c_) < .09 for c_ in CINCH): continue
    m = len(th); r = taut(samp(G, th, z), 60); lift = np.zeros(m); e = 11; lift[-e:] = .086 * sm(np.linspace(0, 1.12, e + 1)[1:]); P = pos(th, z, r + HMAX * .66 + rad + lift); n = normal(G, th[-1:], z[-1:])[0]; ax = nrm(n + np.array([0, 0, .25])); foot = end + n * (HMAX * .55); last = foot + ax * .062; prev = P[-1]; top = last + ax * .052; dr = nrm(P[-1] - P[-3]); q_ = np.linspace(0, 1, 9)[1:, None]; c1 = prev + dr * .040; c2 = top + ax * .004; P = np.concatenate([P, (1 - q_)**3 * prev + 3 * (1 - q_)**2 * q_ * c1 + 3 * (1 - q_) * q_**2 * c2 + q_**3 * last])
    bump(th[:-6], z[:-6], HMAX * .62 + 2 * rad, rad); veins.append((rad, P)); plugs.append((foot, ax, rad))
for i, (p, ax, rad) in enumerate(plugs):
    s = U(.92, 1.12); lathe([(.001, -.02), (.040 * s, -.02), (.041 * s, .004), (.037 * s, .010), (.030 * s, .012), (.030 * s, .017), (.034 * s, .019), (.034 * s, .024), (.025 * s, .027), (.001, .027)], p, ax, 5, 28, U(0, 1)); lathe([(.021, .024), (.021, .034), (.0185, .036), (.0185, .044), (.0145, .046), (.001, .046)], p, ax, 4, 24, U(0, 1)); lathe([(.0135, .044), (.0145, .050), (rad * 1.55, .068), (rad * 1.25, .086), (rad * .9, .088)], p, ax, 6, 20, U(0, 1))
    for b in range(4): a = b * math.pi / 2 + .5; x = np.cross(ax, [.3, .5, .8]); x /= np.linalg.norm(x); y = np.cross(ax, x); q = p + (x * math.cos(a) + y * math.sin(a)) * .034 * s; lathe([(.0045, .008), (.0045, .0135), (.003, .0150), (.0003, .0150)], q, ax, 3, 8, U(0, 1))
    u, v_ = int((math.atan2(p[1], p[0]) / TAU % 1) * PX), int(-p[2] / L * PX); r = float(samp(G, math.atan2(p[1], p[0]), p[2])); X, Y = np.meshgrid(np.arange(-120, 121), np.arange(-60, 61), indexing='ij'); d = np.hypot(X / PX * TAU * r, Y / PX * L); near = d < .062; ix = ((u + X[near]) % PX, np.clip(v_ + Y[near], 0, PX - 1)); cover[ix] = np.minimum(cover[ix], np.where(d[near] < .050, 1, 2))   # em volta do conector a pele fica fina: ali ela brilha mais

# as fitas de cima, por cima dos cabos
for i in range(74):
    lay(i, G2, .66 + .34 * i / 74, True)
    if i % 7 == 0: strap(.66 + .30 * i / 74)
# cintas de cabo de aço nas três cinturas, e o olhal de cima
for c in CINCH:
    for k in range(3): a = np.linspace(0, TAU, 97); zc = c + (k - 1) * .0135 + .006 * np.sin(a * 2 + k + c * 9) + .010 * np.sin(a + c); tube(pos(a, zc, samp(G2, a, zc) * .35 + taut(np.tile(samp(G2, a, zc), 3), 30)[97:194] * .65 + .030), .0052, 3, 8, U(0, 1))
    for a0 in (U(0, TAU),): p = pos(np.array([a0]), np.array([c]), samp(G2, np.array([a0]), np.array([c])) + .034)[0]; n = nrm(p * [1, 1, 0]); t = np.cross([0, 0, 1.], n); [lathe([(.001, 0), (.0085, 0), (.0085, .030), (.001, .030)], p + t * o - [0, 0, .015], (0, 0, 1), 3, 6, .4) for o in (-.012, .012)]
a = np.linspace(0, TAU * 9, 9 * 40); tube(pos(a, -.03 - a / a[-1] * .20, samp(G, a, -.03 - a / a[-1] * .20) + .012), .0058, 3, 8, .3)
lathe([(.001, .05), (.060, .05), (.066, .044), (.066, .020), (.060, .014), (.040, .012), (.040, -.03), (.001, -.03)], (0, 0, 0), (0, 0, 1), 3, 40, .7); a = np.linspace(0, TAU, 41); tube(np.stack([np.sin(a) * .045, 0 * a, .085 + np.cos(a) * .045], -1), .0095, 3, 12, .6)
for k in range(5): b = math.pi / 2 + k * TAU / 5; c, s = math.cos(b), math.sin(b); a = np.linspace(0, TAU, 25); tube(np.stack([c * (.070 + .016 * np.cos(a)), s * (.070 + .016 * np.cos(a)), .032 + .016 * np.sin(a)], -1), .0042, 3, 8, .2)

# ------------------------------------------------------------------ o que pende: pontas de fita, enroscadas pela memória do rolo
for i in range(46):
    lo = i < 30; z0 = -U(2.35, 3.02) if lo else -U(.9, 2.3); th0 = U(0, TAU);
    ln = U(.18, .95) if lo else U(.12, .5); ln = min(ln, 3.98 + z0); r0 = float(samp(G2, th0, z0)); n0 = normal(G2, np.array([th0]), np.array([z0]))[0]; p0 = pos(np.array([th0]), np.array([z0]), np.array([r0]))[0] + n0 * .018; m = max(8, int(ln / .012)); s = np.linspace(0, ln, m); w = WID[rs.integers(0, 3)]
    out = n0 * [1, 1, 0]; curl = U(0, 1)**2 * .030; ph, fq = U(0, TAU), U(8, 22); g = 1 - np.exp(-s * 9); P = p0 + out * (g * U(.01, .05))[:, None] + np.array([0, 0, -1.]) * (s - g * .03)[:, None] + np.stack([np.cos(s * fq + ph), np.sin(s * fq + ph), 0 * s], -1) * (curl * sm(s / ln))[:, None] + rs.normal(0, 1, 3) * [.05, .05, 0] * (s / ln)[:, None]**2
    t = nrm(np.gradient(P, axis=0)); a = ph + s * U(-4, 4); sd = nrm(np.cross(t, np.stack([np.cos(a), np.sin(a), 0 * a], -1))); k = np.linspace(-.5, .5, 3); v = P[:, None] + sd[:, None] * (k * w)[None, :, None]
    add(v.reshape(-1, 3), gridfaces(m, 3), np.stack([np.tile(k + .5, m), np.repeat(s, 3)], -1), np.zeros((m * 3, 2)), 7, .9, 1, np.repeat((s / ln)**1.5 * .9 + .02, 3), U(0, 1)); total += ln

# ------------------------------------------------------------------ malha, mapa e veias
v = np.concatenate(V); f = np.concatenate(F); me = bpy.data.meshes.new('Casulo'); me.from_pydata([], [], []); me.vertices.add(len(v)); me.vertices.foreach_set('co', v.astype(np.float32).ravel()); me.loops.add(len(f) * 4); me.loops.foreach_set('vertex_index', f.ravel().astype(np.int32)); me.polygons.add(len(f)); me.polygons.foreach_set('loop_start', np.arange(0, len(f) * 4, 4, dtype=np.int32)); me.update(calc_edges=True); me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
for n, u in (('UVMap', U0), ('Mapa', U1), ('Tipo', U2), ('Solta', U3)): l = me.uv_layers.new(name=n); l.data.foreach_set('uv', np.concatenate(u)[f.ravel()].astype(np.float32).ravel())
# normais para fora: a geometria é aberta (tiras), então vale a direção do corpo
me.update(); ob = bpy.data.objects.new('Casulo', me); bpy.context.collection.objects.link(ob); ob.data.materials.append(bpy.data.materials.new('Cocoon'))
print(f'{len(f) * 2} triângulos, {len(v)} vértices, {total:.0f} m de fita, {len(veins)} cabos em {tries} tentativas; caixa', v.min(0).round(3), v.max(0).round(3)); print('camadas: média %.2f, sem fita %.1f%%, uma só %.1f%%, 6 ou mais %.1f%%' % (cover[:, 60:].mean(), (cover[:, 60:] == 0).mean() * 100, (cover[:, 60:] == 1).mean() * 100, (cover[:, 60:] >= 6).mean() * 100))
def blur(a, n):
    for _ in range(n):
        a = (np.roll(a, 1, 0) + a * 2 + np.roll(a, -1, 0)) / 4; b = np.pad(a, ((0, 0), (1, 1)), mode='edge'); a = (b[:, :-2] + 2 * b[:, 1:-1] + b[:, 2:]) / 4
    return a
c = blur(cover.astype(np.float32), 1) / 16; h = blur(topH, 9); px = np.ones((PX, PX, 4), np.float32); px[..., 0] = np.clip(c, 0, 1).T; px[..., 1] = np.clip(h, 0, 1).T; px[..., 2] = 0
im = bpy.data.images.new('m', PX, PX, alpha=False, float_buffer=False); im.colorspace_settings.name = 'Non-Color'; im.pixels.foreach_set(px.ravel()); im.filepath_raw = os.path.abspath(MAP); im.file_format = 'PNG'; im.save()   # v = altura (0 em cima do casulo)
with open(VEINS, 'w') as o:
    o.write('caixa ' + ' '.join('%.4f' % x for x in list(v.min(0)) + list(v.max(0))) + '\n')
    for r, P in veins: o.write('veia %.4f ' % r + ' '.join('%.4f %.4f %.4f' % tuple(p) for p in P) + '\n')
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_tspace=False)
if PREV:
    for r, P in veins: s0 = nv; V.clear(); F.clear(); U0.clear(); U1.clear(); U2.clear(); U3.clear(); nv = 0; tube(P, r, 6, 10, 0); q = bpy.data.meshes.new('v'); q.from_pydata(V[0].tolist(), [], F[0].tolist()); q.polygons.foreach_set('use_smooth', np.ones(len(F[0]), bool)); o = bpy.data.objects.new('v', q); bpy.context.collection.objects.link(o)
    from mathutils import Vector
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.show_cavity = True; sc.display.shading.cavity_type = 'BOTH'; sc.display.shading.show_shadows = True; sc.render.resolution_x = 760; sc.render.resolution_y = 1400; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 60; cam.data.sensor_fit = 'VERTICAL'
    for k, (p, t, l) in enumerate([((0, -9.0, -1.9), (0, 0, -1.9), 50), ((9, 0, -1.9), (0, 0, -1.9), 50), ((-.9, -2.0, -4.6), (0, 0, -2.6), 32), ((.6, -1.6, -1.6), (0, -.3, -1.7), 45)]): cam.data.lens = l; cam.location = p; cam.rotation_euler = (Vector(t) - Vector(p)).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_start = .02; sc.render.filepath = PREV.replace('.png', f'_{k}.png'); bpy.ops.render.render(write_still=True)
