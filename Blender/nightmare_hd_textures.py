"""Prólogo (Nightmare), alta definição (2026-12-24): superfícies em 4K com mapa de ALTURA e materiais de foto para o que era cor lisa.
blender -b --python nightmare_hd_textures.py -- <fotos 4K> <mapas de altura> <fotos 2K a> <fotos 2K b> <saida> <JOB>
JOB: BRASS | WOOD | WALL | PEEL | FLOOR | PLAIN | DAMAGE. Mesma receita (e sementes) do nightmare_photoreal.py: os mapas de brilho/oclusão 2K de lá continuam valendo.
Reboco e petróleo dividem relevo (é a mesma parede com outra tinta): um normal e uma altura para os dois.
"""
import bpy, sys, os, numpy as np
P4, PD, PA, PB, OUT, JOB = sys.argv[sys.argv.index("--") + 1:]; os.makedirs(OUT, exist_ok=True); S = 4096; H = 2048
LUM = np.array([.2126, .7152, .0722], np.float32)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
def lin(x): x = np.asarray(x, np.float32); return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)
def rgb(*c): return lin(np.array(c) / 255)
def load(p, size=None):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'
    if size and im.size[0] != size: im.scale(size, size)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def save(a, name, jpg=False):
    if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(px, 0, 1).ravel())
    im.filepath_raw = f"{OUT}/{name}.{'jpg' if jpg else 'png'}"; im.file_format = 'JPEG' if jpg else 'PNG'
    if jpg: im.save(quality=95)
    else: im.save()
    bpy.data.images.remove(im); print("salvo", name)
def fn(n, lo, hi, seed, sx=1., sy=1.):
    f = np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n)).astype(np.float32)); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None] * sy, k[None, :] * sx)
    r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return r / r.std()
def up(a): return (np.kron(a, np.ones((2, 2), np.float32)) + np.roll(np.kron(a, np.ones((2, 2), np.float32)), (1, 1), (0, 1))) * .5
def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def boost(n, k): v = n[..., :3] * 2 - 1; v[..., :2] *= k; v /= np.linalg.norm(v, axis=2, keepdims=True); return v * .5 + .5
def nrm(h, k): gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0); v = np.dstack((-gx * k, -gy * k, np.ones_like(h))); v /= np.linalg.norm(v, axis=2, keepdims=True); return (v * .5 + .5).astype(np.float32)
def ms(rough, metal=0.): a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal if np.isscalar(metal) else metal[..., None]; a[..., 3] = 1 - np.clip(rough, .04, 1); return a
def norm(h, a=.5, b=99.5): lo, hi = np.percentile(h[::4, ::4], (a, b)); return np.clip((h - lo) / (hi - lo), 0, 1).astype(np.float32)
def blur(a, k): return sum(np.roll(np.roll(a, i, 0), j, 1) for i in (-k, 0, k) for j in (-k, 0, k)) / 9
ph = lambda n, m: load(f"{P4}/{n}_{m}.jpg", S)

if JOB == "WALL":
    c = lin(ph("painted_plaster_wall", "diff")[..., :3]) @ LUM; c /= c.mean(); g = up(step(fn(2048, 1, 90, 5, 1., 9.), .5, 3.2))[..., None]
    for nm, t in (("Plaster", rgb(158, 166, 156)), ("Petrol", rgb(38, 66, 68))): save(srgb((c ** 2.0)[..., None] * t * (1 - .42 * g * np.array([.75, .95, 1.15], np.float32))), f"Nh{nm}_BaseColor", True)
    save(boost(ph("painted_plaster_wall", "nor_gl"), 1.5), "NhWall_Normal")
    h = norm(load(f"{PD}/painted_plaster_wall_disp.png", H)[..., 0]); und = fn(H, 1, 7, 77); save(np.clip(blur(h, 1) * .62 + .19 + und * .075, 0, 1), "NhWall_Height")
if JOB == "PEEL":
    c = lin(ph("peeling_painted_wall", "diff")[..., :3]); red = c[..., 0] / np.maximum(c[..., 1], 1e-3); paint = step(red, 1.25, 1.75)[..., None]; l = c @ LUM; pm = (l * paint[..., 0]).sum() / paint.sum(); lp = (l / pm)[..., None] ** 1.5
    g = up(step(fn(2048, 1, 90, 6, 1., 9.), .3, 3.0))[..., None]; pl = c * np.array([.95, 1., 1.02], np.float32) * .9
    for nm, t in (("PlasterPeel", rgb(134, 140, 130)), ("PetrolPeel", rgb(32, 55, 57))): save(srgb(((lp * t) * paint + pl * (1 - paint)) * (1 - .5 * g * np.array([.72, .95, 1.15], np.float32))), f"Nh{nm}_BaseColor", True)
    save(boost(ph("peeling_painted_wall", "nor_gl"), 1.35), "NhPeel_Normal")
    h = norm(load(f"{PD}/peeling_painted_wall_disp.png", H)[..., 0]); p2 = paint[::2, ::2, 0]; save(np.clip(blur(h, 1) * .58 + blur(p2, 1) * .30 + .06 + fn(H, 1, 6, 78) * .05, 0, 1), "NhPeel_Height")
if JOB == "FLOOR":
    c = lin(ph("terrazzo_tiles", "diff")[..., :3]); l = (c @ LUM)[..., None]; k = ((l + (c - l) * .22) / l.mean()) ** 1.35; ao = ph("terrazzo_tiles", "ao")[..., 0]; sc = up(step(fn(2048, 2, 60, 21), .4, 2.4))
    for nm, t, d in (("Floor", rgb(122, 121, 114), 0.), ("FloorDirty", rgb(84, 81, 74), .16)): save(srgb(k * t * (.5 + .5 * ao)[..., None] * (1 - (.3 + d) * sc)[..., None]), f"Nh{nm}_BaseColor", True)
    save(boost(ph("terrazzo_tiles", "nor_gl"), 1.3), "NhFloor_Normal"); h = norm(load(f"{PD}/terrazzo_tiles_disp.png", H)[..., 0], .2, 99.8); save(np.clip(blur(h, 1) * .8 + .1 + fn(H, 1, 5, 79) * .04, 0, 1), "NhFloor_Height")
if JOB == "PLAIN":          # 1 repetição = 1 m; cor neutra quando o material tinge
    N = 2048; q = lambda d, n, m: load(f"{d}/{n}_{m}.jpg", N)
    def chip(photo, d, seed, paint, lo, hi, name, rp=.42, under=(.62, .50, .46), nk=1.2):
        c = lin(q(d, photo, "diff")[..., :3]); l = c @ LUM; l /= l.mean(); r = q(d, photo, "rough")[..., 0]; n = q(d, photo, "nor_gl"); m = step(fn(N, 3, 220, seed) * .8 + fn(N, 1, 12, seed + 1) * .7 + (1 - l) * .5, lo, hi); mm = m[..., None]; gr = step(fn(N, 1, 40, seed + 2, 1., 4.), .2, 2.6)[..., None]
        edge = np.clip(blur(m, 2) - m, 0, 1)[..., None]; col = paint * (1 + fn(N, 40, 900, seed + 3) * .03 + fn(N, 1, 10, seed + 4) * .05)[..., None] * (1 - .38 * gr * np.array([.8, .95, 1.1], np.float32)) * (1 - edge * .8)
        save(srgb(col * (1 - mm) + c * np.array(under, np.float32) * mm), f"{name}_BaseColor"); save(ms(np.clip((rp + gr[..., 0] * .22 + fn(N, 20, 600, seed + 5) * .03) * (1 - m) + np.clip(r, .6, 1) * m, .15, 1), .0), f"{name}_MS")
        hh = blur(1 - m, 1) * 1.6 + fn(N, 60, 260, seed + 6) * .10; a = nrm(hh, .55) * 2 - 1; b = boost(n, nk) * 2 - 1; v = a.copy(); v[..., :2] += b[..., :2] * mm; v /= np.linalg.norm(v, axis=2, keepdims=True); save(v * .5 + .5, f"{name}_Normal")
    chip("rusty_metal_04", PB, 301, rgb(178, 178, 166), 1.55, 1.9, "NhEnamel", .40); chip("rusty_painted_metal", PB, 321, rgb(118, 22, 17), 1.45, 1.75, "NhRed", .34)
    # preto (borracha/baquelite): poeira e riscos
    d = step(fn(N, 1, 60, 341), .1, 2.4); s = step(fn(N, 60, 1000, 342, 9., 1.) * step(fn(N, 1, 9, 343), .2, 1.6), 2.2, 3.4); g = fn(N, 200, 1000, 344)
    save(srgb(rgb(27, 27, 28) * (1 + g * .08)[..., None] + (d * .035 + s * .05)[..., None] * np.array([1, .95, .86], np.float32)), "NhBlack_BaseColor"); save(ms(np.clip(.46 + d * .3 + g * .03, .2, 1)), "NhBlack_MS"); save(nrm(g * .25 - s * 1.5, .10), "NhBlack_Normal")
    # aço galvanizado gasto (metálico) e ferro enferrujado
    c = lin(q(PB, "rusty_metal_04", "diff")[..., :3]); l = c @ LUM; l /= l.mean(); ru = step(fn(N, 2, 120, 351) + (l - 1) * .5, 1.0, 1.9); sp = fn(N, 8, 60, 352); s = step(fn(N, 60, 1000, 353, 6., 1.) * step(fn(N, 1, 9, 354), .2, 1.6), 2.0, 3.4)
    save(srgb((rgb(150, 151, 150) * (1 + sp * .06 + s * .25)[..., None]) * (1 - ru)[..., None] + c * np.array([.7, .55, .5], np.float32) * ru[..., None]), "NhSteel_BaseColor"); save(ms(np.clip(.40 + sp * .05 - s * .1 + ru * .45, .15, 1), 1 - ru), "NhSteel_MS"); save(nrm(sp * .1 - s * .9 + ru * fn(N, 60, 500, 355) * .4, .2), "NhSteel_Normal")
    c = lin(q(P4, "rusty_metal_03", "diff")[..., :3]); save(srgb(c * np.array([.62, .46, .42], np.float32)), "NhRust_BaseColor"); save(ms(np.clip(q(P4, "rusty_metal_03", "rough")[..., 0], .55, 1), .25), "NhRust_MS"); save(boost(q(P4, "rusty_metal_03", "nor_gl"), 1.6), "NhRust_Normal")
    # reboco quebrado por dentro: concreto áspero claro com areia
    c = lin(load(f"{PA}/rough_concrete_diff_2k.jpg", N)[..., :3]); l = c @ LUM; l /= l.mean(); g = fn(N, 200, 1000, 361); save(srgb(rgb(150, 142, 128) * (l ** 1.4 * (1 + g * .07))[..., None]), "NhRubble_BaseColor"); save(ms(np.clip(.93 + g * .02, 0, 1)), "NhRubble_MS"); save(boost(load(f"{PA}/rough_concrete_nor_gl_2k.jpg", N), 1.9), "NhRubble_Normal")
    # talha dourada velha: douração gasta mostrando o bolo vermelho
    w = step(fn(N, 2, 200, 371) + fn(N, 1, 10, 372) * .6, .9, 1.6); g = fn(N, 80, 900, 373); save(srgb(rgb(150, 116, 58) * (1 + g * .06)[..., None] * (1 - w)[..., None] + rgb(70, 32, 22) * w[..., None]), "NhGilt_BaseColor"); save(ms(np.clip(.36 + g * .03 + w * .4, .2, 1), .85 * (1 - w)), "NhGilt_MS"); save(nrm(g * .2 - w * .8, .15), "NhGilt_Normal")
    # papel: fibra (cor quase branca, tinge) — usado como detalhe
    f = fn(N, 30, 500, 381, 1., 3.) * .5 + fn(N, 30, 500, 382, 3., 1.) * .5; save(nrm(f * .35 + fn(N, 2, 14, 383) * 2.2, .10), "NhPaper_Normal")
    # pele da criatura: poros e rugas finas (detalhe de normal)
    h = -np.abs(fn(1024, 24, 120, 391)) * .7 - np.abs(fn(1024, 90, 400, 392)) * .35; save(nrm(h, .8), "NhSkin_Normal"); h = fn(1024, 1, 2, 5) * 0; yy, xx = np.mgrid[0:1024, 0:1024] / 1024.; tw = np.maximum(np.abs(np.sin(xx * np.pi * 64)) * (np.sin(yy * np.pi * 128 + np.floor(xx * 64) * np.pi) * .35 + .65), 0).astype(np.float32); save(nrm(tw + fn(1024, 100, 500, 393) * .06, .9), "NhCloth_Normal")
if JOB == "WOOD":          # portas: folheado de sapele com verniz gasto; batente: esmalte creme lascado até a madeira. Veio na vertical (V), 1 repetição = 1 m
    N = 2048; EL = PA.replace("ph_ab", "ph_el"); q = lambda m: load(f"{EL}/sapele_veneer_{m}.jpg", N); c = lin(q("diff")[..., :3]); c /= c.reshape(-1, 3).mean(0); l = c @ LUM; hi = (l / np.maximum(blur(blur(l, 60), 25), 1e-3)); vn = q("nor_gl")
    fib = fn(N, 40, 1000, 601, 1., 26.); pore = step(fn(N, 60, 1000, 602, 1., 14.), 1.7, 2.8); band = fn(N, 3, 26, 603, 1., 12.); worn = step(fn(N, 2, 60, 604) + fn(N, 40, 700, 605, 1., 8.) * .45, 1.75, 3.2); scr = step(fn(N, 60, 1000, 606, 7., 1.) * step(fn(N, 1, 9, 607), .4, 1.8), 2.4, 3.6); dirt = step(fn(N, 1, 30, 608, 1., 2.), .2, 2.6)
    k = (hi ** 2.6 * (1 + fib * .10 + band * .13) * (1 - pore * .45))[..., None]; col = rgb(82, 49, 31) * k * (1 - .40 * dirt * 1.)[..., None]; bare = rgb(150, 104, 70) * k ** .6; m = np.clip(worn * .75 + scr * .7, 0, 1)[..., None]; save(srgb(col * (1 - m) + bare * np.array([.82, .74, .66], np.float32) * m), "NhDoor_BaseColor")
    save(ms(np.clip(.36 + fib * .02 + dirt * .22 + worn * .32 + pore * .2, .15, 1)), "NhDoor_MS"); a = nrm(fib * .10 - pore * .8 - scr * .8 - worn * .5, .20) * 2 - 1; b = boost(vn, 1.2) * 2 - 1; a[..., :2] += b[..., :2]; a /= np.linalg.norm(a, axis=2, keepdims=True); save(a * .5 + .5, "NhDoor_Normal")
    chp = step(fn(N, 5, 260, 621, 1.4, .7) * .75 + fn(N, 1, 12, 622) * .75, 1.55, 1.75); e = np.clip(blur(chp, 2) - chp, 0, 1)[..., None]; cr = step(-np.abs(fn(N, 14, 90, 623, 1., .35)) * 14 + step(fn(N, 1, 8, 624), .2, 1.4) * 1.2, .5, 1.1); g = step(fn(N, 1, 40, 625, 1., 4.), .1, 2.6)[..., None]; br = fn(N, 60, 900, 626, 1., 20.)
    pt = rgb(176, 168, 146) * (1 + br * .022 + fn(N, 1, 8, 627) * .05)[..., None] * (1 - .48 * g * np.array([.72, .95, 1.2], np.float32)) * (1 - .55 * cr)[..., None] * (1 - e * .8); w = bare * .62; cm = chp[..., None]; save(srgb(pt * (1 - cm) + w * cm), "NhFrame_BaseColor"); save(ms(np.clip(.44 + g[..., 0] * .25 + chp * .4 + br * .03, .15, 1)), "NhFrame_MS"); save(nrm(blur(1 - chp, 1) * 1.8 + br * .10 - cr * .8 + chp * fib * .15, .5), "NhFrame_Normal")
if JOB == "BRASS":         # latão velho: escurece em manchas suaves e fica polido onde a mão passa (sem ferrugem)
    N = 2048; tar = step(fn(N, 1, 14, 641) + fn(N, 20, 300, 642) * .30, .1, 2.4); br = fn(N, 80, 1000, 643, 1., 12.); s = step(fn(N, 60, 1000, 644, 6., 1.) * step(fn(N, 1, 9, 645), .2, 1.6), 2.2, 3.6); sp = step(fn(N, 60, 400, 646), 2.4, 3.2)
    save(srgb(rgb(186, 148, 82) * (1 + br * .035 + s * .18)[..., None] * (1 - tar[..., None] * np.array([.42, .50, .62], np.float32)) * (1 - sp * .4)[..., None]), "NhBrass_BaseColor"); save(ms(np.clip(.30 + tar * .24 + br * .03 - s * .05, .15, 1), 1 - tar * .15), "NhBrass_MS"); save(nrm(br * .10 - s * .7 - sp * .5, .18), "NhBrass_Normal")
if JOB == "DAMAGE":        # estragos: peças de relevo real (malha segue a altura) recortadas pelo alfa. RGBA cor + normal + altura
    def ragged(d, seed, n, k=.06): return d + fn(n, 4, 40, seed) * k + fn(n, 30, 200, seed + 1) * k * .35
    def finish(name, depth, alpha, inner, seed, n, paint=(134, 140, 130)):      # depth 0..1 (1 = fundo do sulco), inner 0..1 = reboco à mostra
        g = fn(n, 60, 500, seed + 7); gb = fn(n, 8, 60, seed + 8); h = np.clip(.62 - depth * .62 + g * .020 * inner + gb * .03 * inner, 0, 1); body = rgb(168, 158, 142) * (1 + g * .10 + gb * .12)[..., None]; deep = step(depth, .35, .9)[..., None]
        brick = rgb(104, 52, 38) * (1 + gb * .2)[..., None]; col = body * (1 - deep) + brick * .45 * deep; ao = 1 - .85 * step(depth - blur(depth, 14) * .55, .02, .6); rim = np.clip(blur(1 - inner, 5) * inner * 2, 0, 1)[..., None]; col = col * ao[..., None] * (1 - rim * .1)
        pt = rgb(*paint) * (1 + g * .03)[..., None]; col = col * inner[..., None] + pt * (1 - inner[..., None]); save(np.dstack((srgb(col), alpha)), f"{name}_BaseColor"); save(nrm(h, 22. * n / 1024), f"{name}_Normal"); save(h, f"{name}_Height"); save(ms(np.clip(.9 + g * .03, 0, 1)), f"{name}_MS")
    n = 1024; y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n; Y = 1 - y
    # garras (0,46 x 0,72 m): quatro sulcos que mordem, abrem e saem, com placas de tinta arrancadas na borda
    dep = np.zeros((n, n), np.float32); out = np.full((n, n), -1., np.float32); wob = fn(n, 1, 5, 501) * .006
    for i, (x0, y0, y1, w, dp) in enumerate(((.17, .10, .80, .024, .75), (.36, .04, .93, .031, 1.), (.555, .07, .97, .033, 1.), (.755, .16, .86, .025, .8))):
        t = np.clip((Y - y0) / (y1 - y0), 0, 1); cx = x0 + .11 * t + .02 * np.sin(t * 2.4 + i) + wob; wd = w * (np.sin(np.pi * np.clip(t, 0, 1) ** .62) * .85 + .15) * (1 + fn(n, 3, 40, 510 + i, 40., 1.) * .16); inside = (Y > y0) & (Y < y1); dd = 1 - np.abs(x - cx) / np.maximum(wd, 1e-4); dd = np.where(inside, dd, -1.); d2 = ragged(dd, 520 + i, n, .22)
        dep = np.maximum(dep, step(d2, 0, .85) * dp * (.55 + .45 * np.sin(np.pi * t ** .6))); fl = ragged(1 - np.abs(x - cx) / (wd * (1.55 + .75 * step(fn(n, 2, 14, 530 + i), .2, 1.1)) + .003), 540 + i, n, .20); out = np.maximum(out, np.where((Y > y0 - .01) & (Y < y1 + .01), fl, -1.))
    finish("NhClaw", dep, (step(out, .02, .10)).astype(np.float32), step(out, .02, .06), 550, n)
    # rachadura (0,60 x 1,05 m): passeio aleatório com ramos, borda lascada e reboco caído em alguns pontos
    q = np.random.default_rng(77); best = np.full((n, n), 9., np.float32)
    def walk(px, py, a, L, w, lev):
        global best
        pts = [(px, py)]
        for k in range(int(L / .012)): a += q.normal(0, .34); a = a * .86 + walk.a0 * .14 if lev == 0 else a; px += np.cos(a) * .012 * 1.75; py += np.sin(a) * .012; pts.append((px, py))
        N_ = len(pts)
        for k, (u, v) in enumerate(pts):
            ww = w * (1 - .75 * k / N_) * q.uniform(.6, 1.45); r = int(n * .07); i0, j0 = int(v * n), int(u * n)
            if not (r < i0 < n - r and r < j0 < n - r): continue
            sl = np.s_[i0 - r:i0 + r, j0 - r:j0 + r]; u0, v0 = pts[max(k - 1, 0)]; X, Y_ = (x[sl] - u0) * .571, y[sl] - v0; ex, ey = (u - u0) * .571, v - v0; tt = np.clip((X * ex + Y_ * ey) / max(ex * ex + ey * ey, 1e-9), 0, 1); dd = np.hypot(X - ex * tt, Y_ - ey * tt) / ww; best[sl] = np.minimum(best[sl], dd)
            if lev < 3 and k > 4 and q.random() < (.055 if lev == 0 else .06): walk(u, v, a + q.choice((-1, 1)) * q.uniform(.6, 1.3), L * q.uniform(.22, .5), w * .6, lev + 1)
    walk.a0 = 1.52; walk(.46, .09, 1.5, .82, .0062, 0); dd = 1 - best; dd = ragged(dd, 560, n, .30); chips = step(fn(n, 3, 16, 570), .9, 1.5) * step(2.9 - best * .32, 0, 2.2); o2 = np.maximum(ragged(1 - best / 1.75, 572, n, .22), chips * .9 - .35 + fn(n, 10, 90, 574) * .1)
    finish("NhCrack", np.maximum(step(dd, 0, .8), .20 * step(o2, .05, .5)), step(o2, .02, .10).astype(np.float32), step(o2, .02, .06), 580, n)
print("OK", JOB)
