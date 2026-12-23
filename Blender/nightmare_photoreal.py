"""Prólogo (Nightmare), realismo (2026-12-23): revestimentos do corredor a partir de FOTOS ESCANEADAS (Poly Haven, CC0).
blender -b --python nightmare_photoreal.py -- <pasta das fotos 4K> <saida> <JOB>
JOB: WALL (reboco pintado limpo + verde-petróleo limpo) | PEEL (tinta descascada, as duas cores) | FLOOR (granilite) | METAL | DECAL (poças e escorridos)
Fotos: painted_plaster_wall 2 m, peeling_painted_wall 1,8 m, terrazzo_tiles 2 m, rusty_metal_03.
"""
import bpy, sys, os, numpy as np
SRC, OUT, JOB = sys.argv[sys.argv.index("--") + 1:]; os.makedirs(OUT, exist_ok=True); S = 2048
LUM = np.array([.2126, .7152, .0722], np.float32)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
def lin(x): x = np.asarray(x, np.float32); return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)
def rgb(*c): return lin(np.array(c) / 255)
def ph(n, m, size=S):
    im = bpy.data.images.load(f"{SRC}/{n}_{m}.jpg"); im.colorspace_settings.name = 'Non-Color'
    if im.size[0] != size: im.scale(size, size)
    a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(size, size, 4)
def save(a, name):
    if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def ms(rough, metal=0.0): a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal if np.isscalar(metal) else metal[..., None]; a[..., 3] = 1 - np.clip(rough, .04, 1); return a
def fnoise(n, lo, hi, seed, sx=1., sy=1.):
    f = np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n)).astype(np.float32)); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None] * sy, k[None, :] * sx)
    r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return r / r.std()
def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def boost(n, k): v = n * 2 - 1; v[..., :2] *= k; v /= np.linalg.norm(v, axis=2, keepdims=True); return v * .5 + .5
def macro(name, seed, amp):
    n = fnoise(1024, 1, 5, seed) * .6 + fnoise(1024, 4, 22, seed + 1) * .35 + fnoise(1024, 20, 90, seed + 2) * .12; save(np.clip(.5 + amp * np.clip(n, -2.2, 2.2), .15, .8), name)

if JOB == "WALL":
    c = lin(ph("painted_plaster_wall", "diff")[..., :3]) @ LUM; r = ph("painted_plaster_wall", "rough")[..., 0]; ao = ph("painted_plaster_wall", "ao")[..., 0]; n = ph("painted_plaster_wall", "nor_gl")[..., :3]
    l = (c / c.mean())[..., None] ** 2.0; grime = step(fnoise(S, 1, 90, 5, 1., 9.), .5, 3.2)[..., None]
    for nm, tgt, rg in (("NmPlaster", rgb(158, 166, 156), .72), ("NmPetrol", rgb(38, 66, 68), .36)):
        col = l * tgt * (1 - .42 * grime * np.array([.75, .95, 1.15], np.float32)); save(srgb(col), nm + "_BaseColor"); save(boost(n.copy(), 1.5), nm + "_Normal")
        save(ms(np.clip(rg + (r - r.mean()) * 1.2 + grime[..., 0] * .22 + fnoise(S, 3, 60, 9) * .03, .22, .95)), nm + "_MS"); save(ao, nm + "_Occlusion")
    macro("NmWall_Macro", 50, .11); print("OK WALL")
if JOB == "PEEL":
    c = lin(ph("peeling_painted_wall", "diff")[..., :3]); r = ph("peeling_painted_wall", "rough")[..., 0]; ao = ph("peeling_painted_wall", "ao")[..., 0]; n = ph("peeling_painted_wall", "nor_gl")[..., :3]
    red = c[..., 0] / np.maximum(c[..., 1], 1e-3); paint = step(red, 1.25, 1.75)[..., None]; l = c @ LUM; pm = (l * paint[..., 0]).sum() / paint.sum(); lp = (l / pm)[..., None] ** 1.5
    grime = step(fnoise(S, 1, 90, 6, 1., 9.), .3, 3.0)[..., None]; plaster = c * np.array([.95, 1.0, 1.02], np.float32) * .9
    for nm, tgt, rg in (("NmPlasterPeel", rgb(134, 140, 130), .70), ("NmPetrolPeel", rgb(32, 55, 57), .34)):
        col = (lp * tgt) * paint + plaster * (1 - paint); col *= 1 - .5 * grime * np.array([.72, .95, 1.15], np.float32); save(srgb(col), nm + "_BaseColor"); save(boost(n.copy(), 1.35), nm + "_Normal")
        save(ms(np.clip(rg * paint[..., 0] + .92 * (1 - paint[..., 0]) + grime[..., 0] * .2 + fnoise(S, 3, 60, 10) * .03, .22, .97)), nm + "_MS"); save(ao, nm + "_Occlusion")
    print("OK PEEL tinta", paint.mean())
if JOB == "FLOOR":
    c = lin(ph("terrazzo_tiles", "diff")[..., :3]); l = (c @ LUM)[..., None]; g = (l + (c - l) * .22) / l.mean(); r = ph("terrazzo_tiles", "rough")[..., 0]; ao = ph("terrazzo_tiles", "ao")[..., 0]; n = ph("terrazzo_tiles", "nor_gl")[..., :3]
    scuff = step(fnoise(S, 2, 60, 21), .4, 2.4)
    for nm, tgt, d in (("NmFloor", rgb(122, 121, 114), .0), ("NmFloorDirty", rgb(84, 81, 74), .16)):
        save(srgb(g ** 1.35 * tgt * (.5 + .5 * ao)[..., None] * (1 - (.3 + d) * scuff)[..., None]), nm + "_BaseColor"); save(boost(n.copy(), 1.3), nm + "_Normal"); save(ms(np.clip(.27 + d + (r - r.mean()) * .9 + scuff * .3 + fnoise(S, 3, 80, 22) * .035, .14, .9)), nm + "_MS"); save(ao, nm + "_Occlusion")
    macro("NmFloor_Macro", 60, .13); print("OK FLOOR rug", r.mean())
if JOB == "METAL":
    c = lin(ph("rusty_metal_03", "diff")[..., :3]); l = c @ LUM; r = ph("rusty_metal_03", "rough")[..., 0]; n = ph("rusty_metal_03", "nor_gl")[..., :3]
    m = step(fnoise(S, 2, 50, 31) + (l / l.mean() - 1) * -.8, .35, .75); mm = m[..., None]                  # 1 = ferrugem aparente
    pc = (1 + fnoise(S, 2, 30, 33) * .05)[..., None] * rgb(96, 104, 98)
    save(srgb(pc * (1 - mm) + (l[..., None] * .55 + c * .45) * np.array([.62, .50, .48], np.float32) * mm), "NmPipe_BaseColor"); f = np.dstack((np.full_like(l, .5), np.full_like(l, .5), np.ones_like(l))); save(boost(f * (1 - mm) + n * mm, 1.2), "NmPipe_Normal"); save(ms(.45 * (1 - m) + np.clip(r, .6, 1) * m), "NmPipe_MS"); save(np.ones((64, 64), np.float32), "NmPipe_Occlusion"); print("OK METAL")
if JOB == "DECAL":
    N = 1024; y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N * 2 - 1
    for i in range(3):                      # poças: contorno irregular, borda fina e úmida
        d = 1 - np.hypot(x, y) ** 1.6 * 1.25 + fnoise(N, 1, 6, 70 + i) * .20 + fnoise(N, 6, 40, 80 + i) * .05; edge = np.clip((1 - np.maximum(abs(x), abs(y))) * 6, 0, 1); core = step(d, .34, .44) * edge; damp = step(d, .05, .40) * edge
        a = np.zeros((N, N, 4), np.float32); a[..., :3] = srgb(rgb(16, 17, 17)); a[..., 3] = np.maximum(core * .72, damp * .42); save(a, f"NmPuddle{i}_BaseColor"); save(ms(.55 * (1 - core) + .05 * core), f"NmPuddle{i}_MS")
    for i in range(3):                      # escorridos: nascem no alto (v = 1) e somem para baixo
        Y = (y + 1) / 2; col = np.abs(fnoise(N, 2, 60, 90 + i, 1, 30)); col = step(col, .5, 2.2); ln = .35 + .6 * step(fnoise(N, 1, 14, 95 + i, 1, 60), -1, 1.5)
        body = step(Y, 1 - ln - .25, 1 - ln + .45) * (.35 + .65 * col) * (.8 + .2 * fnoise(N, 8, 200, 99 + i)); top = step(Y, .80, 1.0) * .55; e = step(1 - abs(x), 0, .35) * step(1 - Y, 0, .012)
        a = np.zeros((N, N, 4), np.float32); mix = step(fnoise(N, 1, 8, 110 + i), -1, 1)[..., None]; a[..., :3] = srgb(rgb(44, 34, 22) * mix + rgb(24, 26, 22) * (1 - mix)); a[..., 3] = np.clip(np.maximum(body, top) * e, 0, 1) * .78; save(a, f"NmDrip{i}_BaseColor"); save(ms(np.full((N, N), .5, np.float32) + .3 * (1 - col)), f"NmDrip{i}_MS")
    print("OK DECAL")
