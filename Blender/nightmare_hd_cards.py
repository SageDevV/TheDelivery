"""Prólogo (Nightmare), alta definição: tudo que é IMPRESSO ou escrito (cartaz da Helena, post-its, folha de caderno, fotos dos quadros,
mostrador do relógio, rótulo do extintor). blender -b --python nightmare_hd_cards.py -- <retratos> <saida>
Texto em vetor renderizado em 2K, papel com fibra, dobra e mancha; foto de fotocópia com retícula. Retratos: nightmare_hd_portraits.py.
"""
import bpy, sys, os, math, numpy as np
RET, OUT = sys.argv[sys.argv.index("--") + 1:][:2]; F = "C:/Windows/Fonts/"; bpy.ops.wm.read_factory_settings(use_empty=True); SC = bpy.context.scene; TMP = RET + "/_t.png"
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
def fn(h, w, lo, hi, seed, sx=1., sy=1.):
    n = max(h, w); f = np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n)).astype(np.float32)); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None] * sy, k[None, :] * sx); r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return (r / r.std())[:h, :w]
def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def load(p, w=None, h=None):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'
    if w: im.scale(w, h)
    W, H = im.size; a = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(H, W, 4)
def save(a, name, W=2048, H=2048):
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a; im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(px, 0, 1).ravel())
    if (w, h) != (W, H): im.scale(W, H)
    im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im); print("salvo", name)
SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 12; SC.render.film_transparent = True; SC.view_settings.view_transform = 'Raw'
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); SC.collection.objects.link(cam); SC.camera = cam; cam.data.type = 'ORTHO'; cam.location = (0, 0, 5)
def layer(w, h, items, px=2048):
    """items: (texto, x, y, tamanho, fonte, cor, giro, alinhamento) em metros, origem no centro; ou ('#rect', x0, y0, x1, y1, cor)"""
    obs = []
    for it in items:
        if it[0] == '#rect': _, x0, y0, x1, y1, c = it; me = bpy.data.meshes.new("r"); me.from_pydata([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], [], [(0, 1, 2, 3)]); o = bpy.data.objects.new("r", me)
        else:
            s, x, y, sz, fo, c, rot, al = (list(it) + [0, 'CENTER'])[:8] if len(it) < 8 else it; cu = bpy.data.curves.new("t", 'FONT'); cu.body = s; cu.size = sz; cu.font = bpy.data.fonts.load(F + fo, check_existing=True); cu.align_x = al; cu.align_y = 'CENTER'; o = bpy.data.objects.new("t", cu); o.location = (x, y, .01); o.rotation_euler = (0, 0, math.radians(rot))
        m = bpy.data.materials.new("m"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (*c, 1); q = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(e.outputs[0], q.inputs[0]); o.data.materials.append(m); SC.collection.objects.link(o); obs.append(o)
    r = SC.render; r.resolution_x, r.resolution_y = (int(px * w / h), px) if h >= w else (px, int(px * h / w)); cam.data.ortho_scale = max(w, h); r.filepath = TMP; r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; bpy.ops.render.render(write_still=True); [bpy.data.objects.remove(o) for o in obs]; a = load(TMP); al = a[..., 3:]; return np.where(al > 0, a[..., :3], 0), al
def paper(h, w, tone, seed, stain=.5, folds=()):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32); x /= w; y /= h; g = fn(h, w, 60, 900, seed) * .012 + fn(h, w, 3, 40, seed + 1) * .018; st = step(fn(h, w, 1, 9, seed + 2), .55, 2.2); ring = step(fn(h, w, 1, 9, seed + 2), .45, .62) * (1 - step(fn(h, w, 1, 9, seed + 2), .62, .85)); ed = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)); e = 1 - step(ed + fn(h, w, 2, 40, seed + 3) * .008, 0, .05)
    c = np.array(tone, np.float32)[None, None] * (1 + g)[..., None]; dk = np.array([.80, .68, .48], np.float32); m = np.clip(st * .55 + ring * .5 + e * .55, 0, 1) * stain; c = c * (1 - m[..., None] * (1 - dk))
    for ax, p in folds: d = np.abs((x if ax == 'x' else y) - p + fn(h, w, 1, 12, seed + 5) * .0012); c = c * (1 - .28 * np.exp(-(d / .0016) ** 2) - .06 * np.exp(-(d / .012) ** 2))[..., None] + (.05 * np.exp(-((d - .003) / .0015) ** 2))[..., None]
    return c
def put(base, rgb, al, seed, wear=.35):
    h, w = al.shape[:2]; a = al[..., 0] * (1 - wear * step(fn(h, w, 30, 700, seed), .3, 1.8)); return base * (1 - a[..., None]) + rgb * a[..., None]
def ink(name, w, h): return (.09, .09, .10)
BK, RD, BL = (.07, .07, .08), (.66, .06, .05), (.09, .13, .42)

# ---- o cartaz: mesmo texto de antes, foto de verdade em fotocópia
W, H = .21, .297; info = [("Helena M., 31 anos", .0135, "arialbd.ttf"), ("moradora do 405", .0118, "arial.ttf"), None, ("Vista pela última vez em 09/11,", .0098, "arial.ttf"), ("voltando do trabalho à noite.", .0098, "arial.ttf"), None, ("Qualquer informação:", .0098, "arial.ttf"), ("portaria ou 190", .0125, "arialbd.ttf")]
it = [("DESAPARECIDA", 0, H / 2 - .031, .0265, "impact.ttf", RD), ('#rect', -.0585, .0015, .0585, .1085, BK)]
for i, l in enumerate(info):
    if l: it.append((l[0], 0, -.0155 - i * .0148, l[1], l[2], BK))
c, a = layer(W, H, it, 2896); h, w = a.shape[:2]; p = paper(h, w, (.90, .87, .79), 11, .75, (('y', .5), ('x', .5))); p = put(p, c, a, 20)
def portrait(n, px, bg, bright=1.): q = load(f"{RET}/{n}.png", px, px); return q[..., :3] * q[..., 3:] * bright + bg * (1 - q[..., 3:])
x0, x1, y0, y1 = [int(v) for v in ((W / 2 - .055) / W * w, (W / 2 + .055) / W * w, (H / 2 + .005) / H * h, (H / 2 + .105) / H * h)]; fw, fh = x1 - x0, y1 - y0
big = int(fw * 1.25); q = portrait("NPC6", big, .62, .92)[:, ::-1]; oy = int(big * .30); ox = (big - fw) // 2 - int(big * .02); q = q[oy - int(big * .02):oy - int(big * .02) + fh, ox:ox + fw]
if q.shape[0] < fh: q = np.pad(q, ((0, fh - q.shape[0]), (0, 0), (0, 0)), mode='edge')
l = q @ np.array([.3, .59, .11], np.float32); l = np.clip((l - .5) * 1.35 + .52, 0, 1); yy, xx = np.mgrid[0:fh, 0:fw].astype(np.float32); T = 7.5; dot = (np.cos((xx + yy) * math.pi / T) * np.cos((xx - yy) * math.pi / T)) * .5 + .5; ht = step(l + (dot - .5) * .62 + fn(fh, fw, 100, 1000, 31) * .03, .40, .62); banda = 1 - .10 * step(fn(fh, fw, 1, 14, 32, 40., 1.), .4, 1.6)
p[y0:y1, x0:x1] = (.10 + .72 * (ht * .55 + l * .45) * banda)[..., None] * np.array([1., .985, .95], np.float32); save(p, "NhPoster_BaseColor")
# ---- post-its (atlas 3 x 2), letra de mão
notes = [((.96, .86, .30), [("PROVA", BL), ("SEXTA!", BL)]), ((.95, .50, .66), [("cap. 7", BL), ("rever", BL)]), ((.96, .86, .30), [("não", BL), ("dormir", BL)]), ((.96, .86, .30), [("f'(x) = ?", BL), ("x² + 1", BL)]), ((.95, .50, .66), [("ACORDA", RD), ("ACORDA", RD)]), ((.96, .86, .30), [("302", BL), ("302 302", BL)])]
it = []; s = .076
for i, (_, ls) in enumerate(notes):
    cx, cy = (i % 3 - 1) * s, (.5 - i // 3) * s
    for k, (t, c) in enumerate(ls): it.append((t, cx + (.002 if k else -.003), cy + .014 - k * .025, .0185 if len(t) < 7 else .0155, "segoeprb.ttf" if c == RD else "segoepr.ttf", c, (4, -3, 5, 2, -6, 3)[i] + k * 2, 'CENTER'))
c, a = layer(3 * s, 2 * s, it); h, w = a.shape[:2]; p = np.zeros((h, w, 3), np.float32)
for i, (t, _) in enumerate(notes): a0, a1 = h - h // 2 * (i // 3 + 1), h - h // 2 * (i // 3); b0, b1 = w * (i % 3) // 3, w * (i % 3 + 1) // 3; q = paper(a1 - a0, b1 - b0, t, 60 + i * 7, .28); gy = np.linspace(0, 1, a1 - a0)[:, None, None]; p[a0:a1, b0:b1] = q * (1 - .10 * step(gy, .72, 1.))
save(put(p, c, a, 90, .25), "NhNotes_BaseColor")
# ---- folha de caderno: a letra vai ficando torta
it = [('#rect', -.105, y - .00022, .105, y + .00022, (.50, .64, .80)) for y in [.118 - i * .0082 for i in range(31)]] + [('#rect', -.0752, -.1485, -.0745, .1485, (.80, .30, .30))]
for i, t in enumerate(["Cap. 7 - Integrais", "f(x) = x²   F(x) = x³/3", "revisar exercícios 4 a 9", "prova sexta", "não dormir na cafeteria", "não dormir", "não dormir", "o corredor de novo", "não olhar para trás", "acorda acorda acorda acorda"]): it.append((t, -.069 + (.0 if i < 5 else (i - 4) * .0022), .1215 - i * .0164, .0088 + max(0, i - 4) * .0007, "segoepr.ttf", BL if i < 9 else RD, 0 if i < 4 else (i - 3) * (-1) ** i * .7, 'LEFT'))
for k in range(3): it.append(("ACORDA", -.02 + k * .013, -.062 - k * .026, .021 + k * .004, "segoeprb.ttf", RD, 7 - k * 9, 'CENTER'))
c, a = layer(.21, .297, it, 2048); h, w = a.shape[:2]; p = put(paper(h, w, (.90, .89, .84), 120, .9, (('y', .34), ('y', .67))), c, a, 121, .3); y, x = np.mgrid[0:h, 0:w].astype(np.float32); x = x / w * .21; y = y / h * .297
for i in range(11): p[np.hypot(x - .009, y - (.018 + i * .0261)) < .0028] = .05
save(p, "NhSheet_BaseColor", 1024, 2048)
# ---- fotos dos quadros: sépia, granulada, rosto riscado até o papel
def photo(name, w, h, people, seed):
    H_ = 1400; W_ = int(H_ * w / h); y, x = np.mgrid[0:H_, 0:W_].astype(np.float32); u, v = x / W_, y / H_; l = .50 - .30 * np.hypot(u - .5, v - .6) + fn(H_, W_, 1, 5, seed) * .05; faces = []
    for (n, cx, sc, up, fl) in people:
        s = int(H_ * sc); q = load(f"{RET}/{n}.png", s, s); q = q[:, ::-1] if fl else q; X = int(cx * W_ - s / 2); Y = int(up * H_); xa, xb = max(0, X), min(W_, X + s); ya, yb = max(0, Y), min(H_, Y + s); r = q[ya - Y:yb - Y, xa - X:xb - X]; g = r[..., :3] @ np.array([.3, .59, .11], np.float32); al = r[..., 3]; l[ya:yb, xa:xb] = l[ya:yb, xa:xb] * (1 - al) + (g * .74 + .10) * al; faces.append((X + s * .505, Y + s * .575, s * .098))
    l = sum(np.roll(np.roll(l, i, 0), j, 1) for i in (-2, 0, 2) for j in (-2, 0, 2)) / 9; l = np.clip(l + fn(H_, W_, 200, 1000, seed + 1) * .030, 0, 1); l = l * .80 + .12; fade = step(fn(H_, W_, 1, 6, seed + 2), .4, 2.) * .22; l = l * (1 - fade) + .74 * fade; c = srgb(np.clip(l[..., None], 0, 1) ** 2.0 * np.array([1., .80, .56], np.float32)); q = np.random.default_rng(seed); m = np.zeros((H_, W_), np.float32)
    for (fx, fy, fr) in faces:
        for k in range(34):
            an = q.normal(.7, .30) if k % 3 else q.normal(-.8, .25); L = fr * q.uniform(1.1, 2.0); ox, oy = q.normal(0, fr * .42, 2); dx, dy = math.cos(an), math.sin(an); X, Y = x - fx - ox, y - fy - oy; t = np.clip(X * dx + Y * dy, -L, L); d = np.hypot(X - dx * t, Y - dy * t + np.sin(t / fr * 2 + k) * fr * .05); wd = q.uniform(1.2, 4.6) * (1 - .6 * np.abs(t) / L); m = np.maximum(m, 1 - step(d, wd * .6, wd * 1.3))
    m = np.clip(m * (1.05 - .3 * step(fn(H_, W_, 60, 400, seed + 5), .4, 1.6)), 0, 1)[..., None]; c = c * (1 - m) + np.array([.87, .84, .78], np.float32) * (1 + fn(H_, W_, 80, 600, seed + 6) * .04)[..., None] * m; e = np.minimum(np.minimum(u, 1 - u) * w / h, np.minimum(v, 1 - v)); c = c * (.72 + .28 * step(e + fn(H_, W_, 2, 30, seed + 7) * .006, 0, .07))[..., None]; save(c, name, 1024 if h >= w else 2048, 1024)
photo("NhPhotoA_BaseColor", .29, .39, [("NPC2", .5, 1.02, -.10, False)], 201); photo("NhPhotoB_BaseColor", .43, .31, [("NPC5", .24, .98, -.05, False), ("NPC9", .76, .92, -.08, True), ("NPC3", .5, .84, -.16, False)], 221); photo("NhPhotoC_BaseColor", .23, .33, [("NPC10", .33, .92, -.02, False), ("NPC11", .68, .88, -.09, True)], 241)
# ---- mostrador do relógio (sem ponteiros)
R = .148; it = []
for k in range(60): a_ = math.radians(k * 6); it.append(("|", 0, 0, .001, "arial.ttf", BK)) if False else None
for k, t in enumerate(["12", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"]): a_ = math.radians(90 - k * 30); it.append((t, .108 * math.cos(a_), .108 * math.sin(a_) - .001, .029, "georgiab.ttf", BK))
it.append(("Porto Sereno", 0, .047, .0125, "georgiai.ttf", BK)); it.append(("INDÚSTRIA BRASILEIRA", 0, -.058, .0062, "arial.ttf", BK)); c, a = layer(2 * R, 2 * R, it); n = a.shape[0]; y, x = np.mgrid[0:n, 0:n].astype(np.float32); x = (x / n - .5) * 2 * R; y = (y / n - .5) * 2 * R; r = np.hypot(x, y); th = np.degrees(np.arctan2(x, y)) % 360; k = np.round(th / 6); off = np.abs(th - k * 6) * np.pi / 180 * r; big = (k % 5 == 0); tk = ((r > np.where(big, .126, .131)) & (r < .138) & (off < np.where(big, .0017, .0006)))[..., None].astype(np.float32); p = paper(n, n, (.86, .82, .70), 300, .9); p = put(put(p, c, a, 301, .4), np.array(BK, np.float32), tk, 302, .4); gh = step(fn(n, n, 1, 7, 303), .1, 2.) * .16; p = p * (1 - gh[..., None] * np.array([.6, .8, 1.], np.float32)); an = np.abs((th - 47 + 180) % 360 - 180) * np.pi / 180 * r; p *= (1 - .16 * np.exp(-(an / .004) ** 2) * (r < .085))[..., None]   # a sombra de um ponteiro que não está ali
save(p, "NhClock_BaseColor")
# ---- rótulo do extintor (0,20 x 0,15)
wh = (.90, .90, .86); it = [('#rect', -.1, .045, .1, .075, RD), ("EXTINTOR DE INCÊNDIO", 0, .0595, .0135, "arialbd.ttf", wh), ("PÓ QUÍMICO ABC  6 kg", 0, .034, .0115, "arialbd.ttf", BK)]
for i, t in enumerate(["1  Puxe a trava", "2  Aponte para a base do fogo", "3  Aperte o gatilho"]): it.append((t, -.088, .016 - i * .0135, .0085, "arial.ttf", BK, 0, 'LEFT'))
it += [('#rect', -.09, -.0275, .09, -.0268, BK), ("Cond. Edifício Porto Sereno, 118", -.088, -.0365, .0068, "arial.ttf", BK, 0, 'LEFT'), ("Inspeção vencida", -.088, -.0475, .0078, "arialbd.ttf", RD, 0, 'LEFT'), ("3º andar", -.088, -.0590, .0068, "arial.ttf", BK, 0, 'LEFT'), ('#rect', .040, -.066, .088, -.0335, BK), ('#rect', .0415, -.0645, .0865, -.035, wh), ("ABC", .064, -.050, .0185, "impact.ttf", RD)]
c, a = layer(.2, .15, it); h, w = a.shape[:2]; save(put(paper(h, w, (.88, .87, .82), 330, .8), c, a, 331, .35), "NhLabel_BaseColor", 2048, 1024); print("OK CARDS")
