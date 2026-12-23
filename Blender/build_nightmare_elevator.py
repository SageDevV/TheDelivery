"""Prólogo (Nightmare), abertura no elevador (2026-12-23). blender -b --python build_nightmare_elevator.py -- TEX <fotos 2K> <saida das texturas>
   ou                                                                                            -- MODEL <saida.fbx> <texturas> [previas]
Fotos (Poly Haven, CC0): metal_plate, metal_plate_02, sapele_veneer, dirty_concrete.
Origem dos modelos: soleira do vão, no plano da parede do corredor. -Y = corredor, +Y = cabine (Unity: +Z local = corredor). UV em metros.
"""
import bpy, bmesh, sys, os, math, random, numpy as np
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index("--") + 1:]; JOB = A[0]
W, H = 1.10, 2.10            # vão das portas
CX, CY0, CY1, CH = .95, .23, 2.05, 2.42     # cabine: meia largura, frente, fundo, altura

if JOB == "TEX":
    SRC, OUT = A[1:3]; N = 2048; LUM = np.array([.2126, .7152, .0722], np.float32)
    def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
    def lin(x): x = np.asarray(x, np.float32); return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)
    def rgb(*c): return lin(np.array(c) / 255)
    def ph(n, m):
        im = bpy.data.images.load(f"{SRC}/{n}_{m}.jpg"); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)[..., :3]
    def save(a, name):
        if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
        h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a; im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
        im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
    def ms(rough, metal): a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal if np.isscalar(metal) else metal[..., None]; a[..., 3] = 1 - np.clip(rough, .04, 1); return a
    def fn(n, lo, hi, seed, sx=1., sy=1.):
        f = np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n)).astype(np.float32)); k = np.fft.fftfreq(n) * n; k = np.hypot(k[:, None] * sy, k[None, :] * sx); r = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return r / r.std()
    def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
    def boost(n, k): v = n * 2 - 1; v[..., :2] *= k; v /= np.linalg.norm(v, axis=2, keepdims=True); return v * .5 + .5
    def nrm(h, k): gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0); v = np.dstack((-gx * k, -gy * k, np.ones_like(h))); v /= np.linalg.norm(v, axis=2, keepdims=True); return (v * .5 + .5).astype(np.float32)
    # aço escovado: liso de verdade; o uso (dedos, escorrido, batidas) vem do mapa de desgaste próprio da cabine (JOB MODEL)
    r = ph("metal_plate_02", "rough")[..., 0]; brush = fn(N, 60, 1024, 1, 1., 30.) * .6 + fn(N, 8, 200, 21, 1., 40.) * .4; smud = step(fn(N, 2, 24, 2), .4, 2.4)
    scr = step(fn(N, 60, 1000, 4, 9., 1.) * step(fn(N, 1, 9, 5), .2, 1.6), 2.2, 3.4)
    save(srgb((1 + brush * .045 + scr * .15)[..., None] * rgb(189, 188, 184) * (1 - .06 * smud)[..., None]), "NmElSteel_BaseColor")
    save(ms(np.clip(.30 + (r - r.mean()) * .10 + brush * .035 + smud * .10 + scr * .12, .18, .7), 1.), "NmElSteel_MS"); save(nrm(brush * .5 - scr * 2, .08), "NmElSteel_Normal")
    # laminado de mogno (sapele escurecido, veio reto na vertical), verniz com casca de laranja
    c = lin(ph("sapele_veneer", "diff")); l = c @ LUM; l = l / l.mean(); peel = fn(N, 60, 180, 31); gr = fn(N, 20, 1024, 32, 1., 60.)
    save(srgb(np.clip(l, .4, 1.7)[..., None] ** 1.9 * rgb(98, 58, 40) * (1 + gr * .10)[..., None]), "NmElWood_BaseColor"); save(ms(np.clip(.27 + smud * .14 + gr * .03, .16, .8), 0.), "NmElWood_MS"); save(nrm(peel * .35 + gr * .25, .10), "NmElWood_Normal")
    # laminado creme amarelado (parte de cima): fundo quase liso, pintas finas, riscos
    sp = fn(N, 200, 1024, 41); mo = fn(N, 1, 12, 42); ln = step(fn(N, 80, 1000, 43, 1., 14.) * step(fn(N, 1, 7, 44), .5, 1.9), 2.2, 3.6)
    save(srgb(rgb(183, 173, 146) * (1 + sp * .035 + mo * .035)[..., None] * (1 - ln * .25)[..., None]), "NmElLam_BaseColor"); save(ms(np.clip(.36 + mo * .03 + smud * .12 + ln * .2, .2, .8), 0.), "NmElLam_MS"); save(nrm(sp * .3 + peel * .2 - ln * 1.5, .07), "NmElLam_Normal")
    # piso de borracha pastilhado (moeda): 0,512 m por repetição, passo 32 mm
    p = N // 16; yy, xx = np.mgrid[0:N, 0:N]; dx = (xx % p) - p / 2 + .5; dy = (yy % p) - p / 2 + .5; rr = np.hypot(dx, dy) / p; top = 1 - step(rr, .355, .395); ring = step(rr, .355, .37) * (1 - step(rr, .37, .40)); cid = np.random.default_rng(5).normal(size=(16, 16)).astype(np.float32)[(yy // p) % 16, (xx // p) % 16]; g1 = fn(N, 30, 900, 51); g2 = step(fn(N, 2, 30, 52), .1, 2.)
    save(srgb(rgb(44, 43, 42) * (1 + top * (.45 + cid * .10) + g1 * .10)[..., None] + (1 - top)[..., None] * (.25 + .75 * g2)[..., None] * rgb(74, 66, 54) * .55), "NmElFloor_BaseColor"); save(ms(np.clip(.72 - top * .26 + g2 * .1 + g1 * .03, .3, .98), 0.), "NmElFloor_MS"); save(nrm(top * 9 + g1 * .25, .16), "NmElFloor_Normal")
    # poço: 1 repetição = 1 andar (3 m de altura x 1,5 m): concreto, viga da laje, porta do andar com visor aceso
    n = 1024; c = lin(ph("dirty_concrete", "diff"))[::2, ::2][:n, :n]; y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n; x = (x - .5) * 1.5; z = y * 3
    sh = c / c.mean() * .16; slab = ((z > 2.62) & (z < 2.95))[..., None]; sh = np.where(slab, sh * 1.9, sh); door = (z < 2.1) & (abs(x) < .55); sh = np.where(door[..., None], rgb(96, 100, 98) * (.8 + .2 * c / c.mean()), sh)
    fr = ((z < 2.18) & (abs(x) < .62) & ~door) | (door & (abs(x) < .006)); sh = np.where(fr[..., None], .015, sh); gl = (abs(abs(x) - .27) < .055) & (z > .95) & (z < 1.85); em = gl * (.30 + .55 * step(z, 1.0, 1.75)) * (1 + .18 * fn(n, 2, 30, 61)) * (1 - .8 * ((np.abs((z * 7.7) % 1 - .5) > .47) | (np.abs(((abs(x) - .215) * 27) % 1 - .5) > .46))) + (door & (abs(x) < .004)) * .6 + ((abs(z - 2.1) < .008) & (abs(x) < .55)) * .5 + ((z < .012) & (abs(x) < .55)) * .8
    save(srgb(sh), "NmElShaft_BaseColor"); save(srgb(em[..., None].astype(np.float32) * np.array([1, .86, .62], np.float32)), "NmElShaft_Emission")
    # visor de LED: 4x4 células; 0-9, '-', seta para baixo, vazio
    F = ["01110 10001 10011 10101 11001 10001 01110", "00100 01100 00100 00100 00100 00100 01110", "01110 10001 00001 00110 01000 10000 11111", "11111 00010 00100 00010 00001 10001 01110", "00010 00110 01010 10010 11111 00010 00010", "11111 10000 11110 00001 00001 10001 01110", "00110 01000 10000 11110 10001 10001 01110", "11111 00001 00010 00100 01000 01000 01000", "01110 10001 10001 01110 10001 10001 01110", "01110 10001 10001 01111 00001 00010 01100", "00000 00000 00000 11111 00000 00000 00000", "00100 00100 00100 00100 10101 01110 00100"] + ["00000 " * 7] * 4
    at = np.zeros((1024, 1024), np.float32); yy, xx = np.mgrid[0:256, 0:256].astype(np.float32)
    for i, f in enumerate(F):
        cell = np.zeros((256, 256), np.float32)
        for a, row in enumerate(f.split()):
            for b, ch in enumerate(row): dd = np.hypot(xx - (128 + (b - 2) * 33), yy - (128 + (3 - a) * 33)); cell = np.maximum(cell, step(-dd, -14.5, -11.5) * (1. if ch == '1' else .035) + (np.exp(-(dd / 22) ** 2) * .10 if ch == '1' else 0))
        cy = 3 - i // 4; cx = i % 4; at[cy * 256:cy * 256 + 256, cx * 256:cx * 256 + 256] = cell
    save(srgb(np.clip(at, 0, 1)[..., None] * np.array([1, .06, .03], np.float32) + .0015), "NmElLed_BaseColor"); print("TEX OK"); sys.exit()

FBX, SURF = A[1:3]; PREV = A[3] if len(A) > 3 else None; bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection; MT = {}; OBS = []; q = random.Random(9)
def mat(n): MT.setdefault(n, bpy.data.materials.new(n)); return MT[n]
class B:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.ms = []
    def add(s, t, m, M=None, smooth=False):
        if M: bmesh.ops.transform(t, matrix=M, verts=t.verts[:])
        bmesh.ops.recalc_face_normals(t, faces=t.faces[:]); me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table()
        if m not in s.ms: s.ms.append(m)
        for f in s.bm.faces[n:]:
            f.material_index = s.ms.index(m); f.normal_update(); f.smooth = smooth and len(f.verts) == 4; k = max(range(3), key=lambda a: abs(f.normal[a]))
            for l in f.loops: c = l.vert.co; l[s.uv].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k]
    def box(s, x0, x1, y0, y1, z0, z1, m, bev=0., M=None):
        x0, x1 = sorted((x0, x1)); t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0)))
        if bev: bmesh.ops.bevel(t, geom=t.edges[:], offset=bev, segments=2, profile=.5, affect='EDGES')
        s.add(t, m, M)
    def cyl(s, a, b, r, m, seg=20):
        a, b = Vector(a), Vector(b); t = bmesh.new(); bmesh.ops.create_cone(t, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=(b - a).length); s.add(t, m, Matrix.Translation((a + b) / 2) @ (b - a).to_track_quat('Z', 'Y').to_matrix().to_4x4(), True)
    def text(s, tx, x, y, z, size, m, M=None):          # letra chata, virada para -Y; M reposiciona
        cu = bpy.data.curves.new("t", 'FONT'); cu.body = tx; cu.size = size; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.resolution_u = 3; cu.font = bpy.data.fonts.load("C:/Windows/Fonts/arialbd.ttf", check_existing=True); o = bpy.data.objects.new("t", cu); COL.objects.link(o); bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); t = bmesh.new(); t.from_mesh(me); bpy.data.objects.remove(o); T = (M or Matrix()) @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.pi / 2, 4, 'X'); n = (T.to_3x3() @ Vector((0, 0, 1)))
        bmesh.ops.transform(t, matrix=T, verts=t.verts[:]); fs = len(s.bm.faces); t.normal_update(); me2 = bpy.data.meshes.new("t2")
        for f in t.faces:
            if f.normal.dot(n) < 0: f.normal_flip()
        t.to_mesh(me2); t.free(); s.bm.from_mesh(me2); s.bm.faces.ensure_lookup_table(); s.ms.append(m) if m not in s.ms else None
        for f in s.bm.faces[fs:]: f.material_index = s.ms.index(m)
    def done(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(mat(m)) for m in s.ms]; o = bpy.data.objects.new(name, me); COL.objects.link(o); OBS.append(o); return o
ST, WD, BK, LM = "NmElSteel", "NmElWood", "NmElBlack", "NmElLam"

# batente do corredor: guarnição, forro do vão com as canaletas das folhas, soleira, visor e botoeira
b = B(); Y1 = CY0
for k in (-1, 1):
    b.box(k * W / 2, k * (W / 2 + .11), -.035, .012, 0, H, ST, .004)
    for y0, y1 in ((-.03, .012), (.055, .155), (.205, Y1 - .029)): b.box(k * W / 2, k * (W / 2 + .03), y0, y1, 0, H, ST)
    b.box(k * (W / 2 + .025), k * 1.3, .008, .014, 0, 2.9, BK); b.box(k * (W / 2 + .025), k * 1.3, .056, .154, 0, 2.9, BK)
b.box(-W / 2 - .11, W / 2 + .11, -.035, .012, H, H + .11, ST, .004); b.box(-W / 2, W / 2, .0, Y1 - .032, H - .002, H + .03, ST); b.box(-1.3, 1.3, .008, Y1 - .04, H + .03, 2.9, BK)
b.box(-W / 2, W / 2, -.03, .115, -.05, .004, ST, .002); b.box(-W / 2, W / 2, .13, Y1, -.05, .004, ST, .002); b.box(-W / 2, W / 2, .115, .13, -.05, -.02, BK)
for y in (.028, .178): b.box(-W / 2, W / 2, y - .006, y + .006, .0035, .0048, BK)
b.box(-.17, .17, -.055, -.005, H + .17, H + .33, ST, .006); b.box(-.145, .145, -.0565, -.05, H + .19, H + .31, BK)
b.box(W / 2 + .22, W / 2 + .34, -.012, 0, .98, 1.24, ST, .004)
for z in (1.05, 1.16): b.cyl((W / 2 + .28, -.010, z), (W / 2 + .28, -.020, z), .021, ST, 28); b.cyl((W / 2 + .28, -.018, z), (W / 2 + .28, -.0215, z), .012, BK, 24)
b.done("ElFrame")

# folhas com visor estreito: pavimento (y .012-.045) e cabine (y .162-.195)
def leaf(name, k, y0, y1):
    b = B(); a, c = .003, W / 2 + .018; vx0, vx1, z0, z1 = .215, .325, .95, 1.85; X = lambda x: k * x
    b.box(X(a), X(vx0), y0, y1, .008, H + .012, ST, .0025); b.box(X(vx1), X(c), y0, y1, .008, H + .012, ST, .0025); b.box(X(vx0 - .002), X(vx1 + .002), y0, y1, .008, z0, ST); b.box(X(vx0 - .002), X(vx1 + .002), y0, y1, z1, H + .012, ST)
    for y, e in ((y0, -.004), (y1, .004)):
        ya, yb = sorted((y, y + e))
        b.box(X(vx0 - .02), X(vx0 + .004), ya, yb, z0 - .02, z1 + .02, ST, .0015); b.box(X(vx1 - .004), X(vx1 + .02), ya, yb, z0 - .02, z1 + .02, ST, .0015); b.box(X(vx0), X(vx1), ya, yb, z0 - .02, z0 + .004, ST, .0015); b.box(X(vx0), X(vx1), ya, yb, z1 - .004, z1 + .02, ST, .0015)
    ym = (y0 + y1) / 2; b.box(X(vx0), X(vx1), ym - .003, ym + .003, z0, z1, "NmElGlass"); b.box(X(-.004) if k > 0 else X(-.004), X(a + .001), y0 + .006, y1 - .006, .01, H, BK)
    for j in range(1, 7):                    # arame do vidro
        z = z0 + (z1 - z0) * j / 7; b.box(X(vx0), X(vx1), ym - .0006, ym + .0006, z - .0006, z + .0006, BK)
    for j in range(1, 3): x = vx0 + (vx1 - vx0) * j / 3; b.box(X(x - .0006), X(x + .0006), ym - .0006, ym + .0006, z0, z1, BK)
    b.done(name)
for n, k in (("P", 1), ("N", -1)): leaf("ElLand" + n, k, .012, .045); leaf("ElCab" + n, k, .162, .195)

# cabine: laminado de mogno embaixo, creme em cima, faixa e frisos de aço, parafusos à vista, teto com alçapão
b = B(); T = .03; ZM0, ZM1, ZT = .855, .985, CH - .06; HX, HY0, HY1 = .235, .955, 1.285
b.box(-CX, CX, CY0, CY1, -.05, .004, "NmElFloor")
def screw(p, n): p = Vector(p); n = Vector(n); b.cyl(p, p + n * .0025, .0065, ST, 14); b.box(-.005, .005, -.0008, .0008, 0, .0004, BK, 0, Matrix.Translation(p + n * .0025) @ n.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(q.uniform(0, 3), 4, 'Z'))
for k in (-1, 1):
    b.box(k * CX, k * (CX + T), CY0, CY1 + T, -.05, CH, BK); b.box(k * W / 2, k * (CX + T), CY0 - .028, CY0, 0, CH, ST)
    for j in range(2):
        y0 = CY0 + .012 + j * .905; y1 = y0 + .893
        for z0, z1, m in ((.17, ZM0 - .006, WD), (ZM1 + .006, ZT, LM)):
            b.box(k * (CX - .014), k * CX, y0, y1, z0, z1, m, .003)
            for y in (y0 + .035, y1 - .035):
                for z in (z0 + .035, z1 - .035): screw((k * (CX - .014), y, z), (-k, 0, 0))
    b.box(k * (CX - .017), k * CX, CY0, CY1, ZM0, ZM1, ST, .002); b.box(k * (CX - .020), k * CX, CY0, CY1, .004, .16, ST, .003); b.box(k * (CX - .016), k * CX, CY0, CY1, ZT + .005, CH, ST)
    b.cyl((k * (CX - .06), CY0 + .14, .92), (k * (CX - .06), CY1 - .1, .92), .017, ST, 28)
    for y in (CY0 + .14, CY1 - .1): t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=20, v_segments=10, radius=.0172); b.add(t, ST, Matrix.Translation((k * (CX - .06), y, .92)), True)
    for y in (CY0 + .22, (CY0 + CY1) / 2, CY1 - .2): b.cyl((k * (CX - .06), y, .92), (k * (CX - .015), y, .92), .009, ST, 16); b.cyl((k * (CX - .021), y, .92), (k * (CX - .015), y, .92), .024, ST, 28)
b.box(-CX, CX, CY1, CY1 + T, -.05, CH, BK); b.box(-CX, CX, CY1 - .020, CY1, .004, .16, ST, .003); b.box(-CX, CX, CY1 - .016, CY1, ZT + .005, CH, ST); b.box(-W / 2 - .001, W / 2 + .001, CY0 - .028, CY0, H, CH, ST); b.box(-CX, CX, CY1 - .017, CY1, ZM0, ZM1, ST, .002)
for j in range(3):
    x = -CX + .008 + j * .6295
    for z0, z1, m in ((.17, ZM0 - .006, WD), (ZM1 + .006, ZT, LM)):
        b.box(x, x + .617, CY1 - .014, CY1, z0, z1, m, .003)
        for u in (x + .035, x + .582):
            for z in (z0 + .035, z1 - .035): screw((u, CY1 - .014, z), (0, -1, 0))
b.cyl((-CX + .14, CY1 - .06, .92), (CX - .14, CY1 - .06, .92), .017, ST, 28)
for x in (-.7, 0, .7): b.cyl((x, CY1 - .06, .92), (x, CY1 - .015, .92), .009, ST, 16); b.cyl((x, CY1 - .021, .92), (x, CY1 - .015, .92), .024, ST, 28)
for x in (-CX + .14, CX - .14): t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=20, v_segments=10, radius=.0172); b.add(t, ST, Matrix.Translation((x, CY1 - .06, .92)), True)
for z0, z1, m in ((CH - .02, CH, ST), (CH, CH + .05, BK)):          # teto com o vão do alçapão
    for a, c, d, e in ((-CX - T, CX + T, CY0, HY0), (-CX - T, CX + T, HY1, CY1 + T), (-CX - T, -HX, HY0, HY1), (HX, CX + T, HY0, HY1)): b.box(a, c, d, e, z0, z1, m)
for a, c, d, e in ((-HX - .022, -HX, HY0 - .022, HY1 + .022), (HX, HX + .022, HY0 - .022, HY1 + .022), (-HX, HX, HY0 - .022, HY0), (-HX, HX, HY1, HY1 + .022)): b.box(a, c, d, e, CH - .027, CH - .018, ST, .002)
for y in (.72, 1.52):                        # moldura das duas luminárias
    for a, c, d, e in ((-.66, -.62, y - .21, y + .21), (.62, .66, y - .21, y + .21), (-.62, .62, y - .21, y - .17), (-.62, .62, y + .17, y + .21)): b.box(a, c, d, e, CH - .045, CH - .018, ST, .003)
# aviso emoldurado na parede do fundo
z = 1.53; y = CY1 - .014; Rb = Matrix.Translation((0, 0, 0))
b.box(-.155, .155, y - .004, y, z - .215, z + .215, "NmElPaper"); [b.box(a, c, y - .011, y, d, e, ST, .002) for a, c, d, e in ((-.17, -.15, z - .23, z + .23), (.15, .17, z - .23, z + .23), (-.15, .15, z - .23, z - .21), (-.15, .15, z + .21, z + .23))]
for tx, dz, s in (("AVISO", .150, .062), ("ELEVADOR EM", .070, .034), ("MANUTENÇÃO", .028, .034), ("USE A ESCADA", -.042, .034), ("A Administração", -.150, .017)): b.text(tx, 0, y - .0046, z + dz, s, "NmElInk")
b.box(-.10, .10, y - .0045, y, z - .092, z - .090, "NmElInk")
# retorno da frente, lado oposto ao painel: interfone e placa
x0 = -(W / 2 + CX) / 2; R = Matrix.Translation((x0, CY0, 0)) @ Matrix.Rotation(math.pi, 4, 'Z')
b.box(-.075, .075, -.012, 0, 1.22, 1.44, ST, .003, R); [b.box(-.045, .045, -.0128, -.011, 1.345 + i * .012, 1.350 + i * .012, BK, 0, R) for i in range(6)]; b.cyl(R @ Vector((0, -.011, 1.275)), R @ Vector((0, -.020, 1.275)), .016, "NmElButton", 28); b.text("INTERFONE", 0, -.0125, 1.317, .013, BK, R)
b.box(-.085, .085, -.004, 0, 1.52, 1.75, "NmElPlate", .001, R)
for tx, dz, s in (("EM CASO", 1.705, .024), ("DE INCÊNDIO", 1.674, .020), ("NÃO USE", 1.630, .028), ("O ELEVADOR", 1.594, .020), ("USE A ESCADA", 1.550, .016)): b.text(tx, 0, -.0045, dz, s, BK, R)
b.done("ElCabin")
# alçapão (origem na dobradiça, borda de trás) com a grelha do ventilador; cabo rompido que desce por ele
b = B(); b.box(-HX + .004, HX - .004, -(HY1 - HY0) + .004, -.004, -.006, .002, ST, .001)
for k in range(11): b.box(-.13, .13, -.25 + k * .017, -.243 + k * .017, -.0068, -.004, BK)
for x in (-.2, .2): b.cyl((x, -.30, -.006), (x, -.30, -.012), .010, ST, 18)
b.done("ElHatch")
b = B(); rc = random.Random(4)
for c, (m, r, z1) in enumerate((("NmElCable", .0085, 1.18), (BK, .005, 1.62), ("NmElWire", .004, 1.78), (BK, .004, 1.50))):
    x, y = (.02, -.06, .10, .07)[c], (1.12, 1.05, 1.16, 1.20)[c]; P0 = Vector((x, y, CH + .045)); n = 26; ph = rc.uniform(0, 6); pts = [P0 + Vector((.05 * math.sin(ph + i * .16) * (i / n) + (.10 * (i / n) ** 2 if c else 0), .045 * math.cos(ph + i * .13) * (i / n), -(CH + .045 - z1) * i / n)) for i in range(n + 1)]
    for a, d in zip(pts, pts[1:]): b.cyl(a, d + (d - a) * .06, r, m, 12)
    if c == 0:
        for i in range(16):                  # fios abertos na ponta
            an = i * 6.283 / 16; p = pts[-1]; v = Vector((math.cos(an), math.sin(an), 0)); L = rc.uniform(.03, .10); a = p + v * .005; e = a + v * L * .5 + Vector((0, 0, -L * .7)); b.cyl(a, e, .0011, m, 5); b.cyl(e, e + v * L * .5 + Vector((0, 0, rc.uniform(-.3, .5) * L)), .0011, m, 5)
b.done("ElCable")
# luz de emergência sobre a porta, do lado de dentro
b = B(); b.box(-.135, .135, CY0, CY0 + .016, 2.20, 2.285, BK, .003); b.box(-.120, .120, CY0 + .014, CY0 + .034, 2.212, 2.273, "NmElEmerg", .006); b.done("ElEmerg")
# painel de comando no retorno da frente (lado +X), virado para dentro (+Y)
b = B(); x0 = (W / 2 + CX) / 2; R = Matrix.Translation((x0, CY0, 0)) @ Matrix.Rotation(math.pi, 4, 'Z'); b.box(-.135, .135, -.014, 0, .72, 1.86, ST, .004, R); b.box(-.105, .105, -.0155, -.012, 1.62, 1.80, BK, .002, R)
for i in range(14):
    x = -.045 if i % 2 == 0 else .045; z = .86 + (i // 2) * .083; b.cyl(R @ Vector((x, -.012, z)), R @ Vector((x, -.022, z)), .021, ST, 28); b.cyl(R @ Vector((x, -.021, z)), R @ Vector((x, -.0235, z)), .0165, "NmElButton", 24); b.text("T" if i == 0 else str(i), x, -.0242, z, .017, BK, R)
for x, m, tx in ((-.045, "NmElAlarm", "ALARME"), (.045, "NmElButton", "PORTA")): b.cyl(R @ Vector((x, -.012, .783)), R @ Vector((x, -.022, .783)), .021, ST, 28); b.cyl(R @ Vector((x, -.021, .783)), R @ Vector((x, -.0245, .783)), .0165, m, 24); b.text(tx, x, -.0146, .752, .011, BK, R)
b.box(-.09, .09, -.016, -.013, 1.50, 1.585, "NmElPlate", .001, R); b.text("CAPACIDADE", 0, -.0165, 1.566, .015, BK, R); b.text("6 PESSOAS", 0, -.0165, 1.545, .017, BK, R); b.text("420 kg", 0, -.0165, 1.522, .017, BK, R)
for x in (-.12, .12): [b.cyl(R @ Vector((x, -.013, z)), R @ Vector((x, -.0165, z)), .005, ST, 12) for z in (.735, 1.845)]
b.done("ElPanel")
# difusores: B despenca na batida (origem na dobradiça, borda de trás)
b = B(); b.box(-.62, .62, 1.35, 1.69, CH - .038, CH - .030, "NmElDiffuser", .002); b.done("ElLampA"); b = B(); b.box(-.62, .62, -.34, 0, -.008, 0, "NmElDiffuser", .002); b.done("ElLampB")
b = B(); [b.cyl((-.56, y, CH - .024), (.56, y, CH - .024), .008, "NmElTube", 12) for y in (.65, .79)]; b.done("ElTubes")
# estragos: cacos do difusor, poeira de reboco, parafusos
b = B()
for i in range(120):
    n = q.randint(3, 5); s = q.uniform(.012, .07) if i < 45 else q.uniform(.004, .014); t = bmesh.new(); an = sorted(k * 2 * math.pi / n + q.uniform(-.5, .5) for k in range(n)); f = t.faces.new([t.verts.new((s * q.uniform(.5, 1) * math.cos(a), s * q.uniform(.5, 1) * math.sin(a), 0)) for a in an]); e = bmesh.ops.extrude_face_region(t, geom=[f]); [setattr(v.co, "z", .003) for v in e["geom"] if isinstance(v, bmesh.types.BMVert)]
    x, y = q.gauss(0, .38), q.gauss(.75, .28); x = max(-.85, min(.85, x)); y = max(.3, min(1.9, y)); b.add(t, "NmElShard" if q.random() < .75 else "NmRubble", Matrix.Translation((x, y, .006 + q.uniform(0, .004))) @ Matrix.Rotation(q.uniform(0, 6.3), 4, 'Z') @ Matrix.Rotation(q.uniform(-.12, .12), 4, 'X'))
b.done("ElDebris")
b = B(); t = bmesh.new(); f = t.faces.new([t.verts.new(v) for v in ((-.5, -.35, 0), (.45, -.45, 0), (.55, .2, 0), (-.1, .5, 0))]); e = bmesh.ops.extrude_face_region(t, geom=[f]); [setattr(v.co, "z", .07) for v in e["geom"] if isinstance(v, bmesh.types.BMVert)]; b.add(t, "NmElShard"); b.done("ElChip")
# casca que veda a luz de fora
b = B(); [b.box(k * (CX + .06), k * (CX + .10), .06, CY1 + .10, -.1, CH + .12, BK) for k in (-1, 1)]; b.box(-CX - .1, CX + .1, CY1 + .06, CY1 + .10, -.1, CH + .12, BK); b.box(-CX - .1, CX + .1, .06, CY1 + .1, CH + .08, CH + .12, BK); b.box(-CX - .1, CX + .1, .06, CY1 + .1, -.12, -.06, BK); b.done("ElShell")

# ================= mapa de desgaste próprio (UV2 "Grime"): R oclusão, G sujeira, B gasto/polido, A marcas de sapato e riscos
GO = [o for o in OBS if o.name in ("ElFrame", "ElLandP", "ElLandN", "ElCabP", "ElCabN", "ElCabin", "ElPanel")]; SC = bpy.context.scene; SC.render.engine = 'CYCLES'
pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.use_denoising = False
for o in OBS: o.hide_render = o not in GO
bpy.ops.object.select_all(action='DESELECT')
for o in GO: o.select_set(True); u = o.data.uv_layers.new(name="Grime"); o.data.uv_layers.active = u
bpy.context.view_layer.objects.active = GO[0]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.0006); bpy.ops.object.mode_set(mode='OBJECT')
gm = bpy.data.materials.new("Grime"); gm.use_nodes = True; nt = gm.node_tree; nt.nodes.clear()
def nd(t, **k):
    n = nt.nodes.new(t)
    for a, v in k.items(): setattr(n, a, v)
    return n
def M(op, a, c=None, clamp=False):
    n = nd("ShaderNodeMath", operation=op, use_clamp=clamp)
    for i, v in enumerate((a, c)):
        if v is None: continue
        if isinstance(v, (int, float)): n.inputs[i].default_value = v
        else: nt.links.new(v, n.inputs[i])
    return n.outputs[0]
def SS(x, a, c): n = nd("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); nt.links.new(x, n.inputs[0]); n.inputs[1].default_value, n.inputs[2].default_value = (a, c) if a < c else (c, a); n.inputs[3].default_value, n.inputs[4].default_value = (0, 1) if a < c else (1, 0); return n.outputs[0]
geo = nd("ShaderNodeNewGeometry"); sx = nd("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], sx.inputs[0]); X, Y, Z = sx.outputs; sn = nd("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sn.inputs[0])
def NZ(s, det=6, off=0., rot=0.):
    mp = nd("ShaderNodeMapping"); nt.links.new(geo.outputs["Position"], mp.inputs[0]); mp.inputs["Scale"].default_value = s; mp.inputs["Location"].default_value = (off, off * 1.7, off * .6); mp.inputs["Rotation"].default_value = (rot, rot, 0); n = nd("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 1; n.inputs["Detail"].default_value = det; nt.links.new(mp.outputs[0], n.inputs["Vector"]); return n.outputs[0]
ao = nd("ShaderNodeAmbientOcclusion", samples=16); ao.inputs["Distance"].default_value = .16; AO = ao.outputs["AO"]; ao2 = nd("ShaderNodeAmbientOcclusion", samples=16); ao2.inputs["Distance"].default_value = .035
bv = nd("ShaderNodeBevel", samples=8); bv.inputs["Radius"].default_value = .004; dt = nd("ShaderNodeVectorMath", operation='DOT_PRODUCT'); nt.links.new(bv.outputs[0], dt.inputs[0]); nt.links.new(geo.outputs["Normal"], dt.inputs[1]); EDGE = SS(M('SUBTRACT', 1, dt.outputs["Value"]), .02, .22)
n6, n30 = NZ((5, 5, 5), 8), NZ((30, 30, 30), 6, 3.); FL = M('MULTIPLY', SS(sn.outputs[2], .8, .95), SS(Z, .03, .01)); WALL = M('SUBTRACT', 1, FL)
corner = M('MULTIPLY', SS(M('ADD', M('MULTIPLY', M('SUBTRACT', 1, AO), .7), M('MULTIPLY', M('SUBTRACT', 1, ao2.outputs["AO"]), .7)), .12, .85), SS(n6, .28, .62))
drip = M('MULTIPLY', M('MULTIPLY', SS(NZ((26, 26, .7), 4, 7.), .55, .74), SS(Z, 1.25, 2.4)), .75); low = M('MULTIPLY', M('MULTIPLY', SS(Z, .42, .02), SS(n6, .35, .7)), .6)
R2 = M('ADD', M('MULTIPLY', X, X), M('MULTIPLY', M('SUBTRACT', Y, .85), M('SUBTRACT', Y, .85))); traf = SS(M('ADD', R2, M('MULTIPLY', M('SUBTRACT', n6, .5), .5)), .75, .1)
fdirt = M('MULTIPLY', M('SUBTRACT', 1, M('MULTIPLY', traf, .7)), SS(n6, .3, .7)); DIRT = M('ADD', M('MULTIPLY', WALL, M('ADD', M('ADD', corner, drip), low)), M('MULTIPLY', FL, fdirt), True)
rail = M('MULTIPLY', M('MULTIPLY', SS(Z, .86, .90), SS(Z, .98, .94)), SS(AO, .75, 1.)); WEAR = M('ADD', M('MULTIPLY', EDGE, SS(n30, .42, .58)), M('ADD', M('MULTIPLY', rail, .5), M('MULTIPLY', FL, M('MULTIPLY', traf, .6))), True)
kick = M('MULTIPLY', SS(NZ((2.2, 2.2, 60), 3, 11.), .60, .70), M('MULTIPLY', SS(Z, .55, .25), SS(Z, .02, .05))); sc1 = M('MULTIPLY', M('MULTIPLY', SS(NZ((3, 3, 170), 2, 17., .5), .66, .70), SS(NZ((2, 2, 2), 2, 23.), .52, .62)), .6); smear = M('MULTIPLY', M('MULTIPLY', SS(NZ((7, 7, 5), 5, 29.), .52, .72), M('MULTIPLY', SS(Z, .85, 1.1), SS(Z, 1.65, 1.35))), .35); SCUF = M('ADD', M('ADD', kick, sc1), smear, True)
cb = nd("ShaderNodeCombineColor"); [nt.links.new(v, cb.inputs[i]) for i, v in enumerate((AO, DIRT, WEAR))]; em = nd("ShaderNodeEmission"); mo = nd("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], mo.inputs[0]); tg = nd("ShaderNodeTexImage"); nt.nodes.active = tg; keep = {o: [s.material for s in o.material_slots] for o in GO}
for o in GO:
    for s in o.material_slots: s.material = gm
GS = 4096; SC.cycles.samples = 24; SC.render.bake.margin = 6; res = []
for src in (cb.outputs[0], SCUF):
    [nt.links.remove(l) for l in list(em.inputs[0].links)]; nt.links.new(src, em.inputs[0]); im = bpy.data.images.new("g", GS, GS, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tg.image = im; bpy.ops.object.bake(type='EMIT'); a = np.empty(GS * GS * 4, np.float32); im.pixels.foreach_get(a); res.append(a.reshape(GS, GS, 4)); bpy.data.images.remove(im)
out = res[0]; out[..., 3] = res[1][..., 0]; im = bpy.data.images.new("NmElGrime", GS, GS, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.clip(out, 0, 1).ravel()); im.filepath_raw = f"{SURF}/NmElGrime.png"; im.file_format = 'PNG'; im.save(); print("GRIME", [round(float(out[..., i].mean()), 3) for i in range(4)])
for o in GO:
    for s, m in zip(o.material_slots, keep[o]): s.material = m
    o.data.uv_layers.active_index = 0
for o in OBS: o.hide_render = False

bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False); print("ELEV OK", {o.name: len(o.data.polygons) for o in OBS})
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 32; SC.cycles.use_denoising = True
    PL = {BK: (.02, .02, .02, .5, 0), "NmElGlass": (.6, .7, .7, .05, 0), "NmElButton": (.8, .78, .7, .4, 0), "NmElPaper": (.75, .7, .55, .8, 0), "NmElInk": (.05, .05, .05, .7, 0), "NmElCable": (.3, .29, .27, .5, .8), "NmElWire": (.5, .05, .03, .5, 0), "NmElAlarm": (.6, .03, .02, .4, 0), "NmElPlate": (.75, .72, .62, .4, .3), "NmElShard": (.8, .8, .78, .3, 0), "NmRubble": (.4, .38, .33, .9, 0)}
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]
        if n in ("NmElDiffuser", "NmElTube", "NmElEmerg"): p.inputs["Emission Color"].default_value = (1, .93, .8, 1); p.inputs["Emission Strength"].default_value = 5; continue
        if n in PL: c = PL[n]; p.inputs["Base Color"].default_value = (*c[:3], 1); p.inputs["Roughness"].default_value = c[3]; p.inputs["Metallic"].default_value = c[4]; continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{SURF}/{n}_BaseColor.png"); nt.links.new(t.outputs[0], p.inputs["Base Color"]); mt = 0 if n in (WD, LM, "NmElFloor") else 1; p.inputs["Metallic"].default_value = mt; uv = nt.nodes.new("ShaderNodeUVMap"); uv.uv_map = "Grime"; gi = nt.nodes.new("ShaderNodeTexImage"); gi.image = bpy.data.images.load(f"{SURF}/NmElGrime.png", check_existing=True); gi.image.colorspace_settings.name = 'Non-Color'; nt.links.new(uv.outputs[0], gi.inputs[0]); sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(gi.outputs[0], sp.inputs[0]); mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; nt.links.new(sp.outputs[1], mx.inputs[0]); nt.links.new(t.outputs[0], mx.inputs[6]); mx.inputs[7].default_value = (.045, .036, .026, 1); nt.links.new(mx.outputs[2], p.inputs["Base Color"])
        rg = nt.nodes.new("ShaderNodeTexImage"); rg.image = bpy.data.images.load(f"{SURF}/{n}_MS.png", check_existing=True); rg.image.colorspace_settings.name = 'Non-Color'; iv = nt.nodes.new("ShaderNodeMath"); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1; nt.links.new(rg.outputs[1], iv.inputs[1]); nt.links.new(iv.outputs[0], p.inputs["Roughness"])

    SC.render.resolution_x, SC.render.resolution_y = 960, 540; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.lens_unit = 'FOV'; cam.data.angle = math.radians(88); cam.data.clip_start = .01; bpy.data.objects["ElLampB"].location = (0, .89, CH - .030); bpy.data.objects["ElHatch"].location = (0, HY1, CH - .012); bpy.data.objects["ElChip"].hide_render = True; w = bpy.data.worlds.new("w"); SC.world = w
    lt = bpy.data.objects.new("l", bpy.data.lights.new("l", 'AREA')); COL.objects.link(lt); lt.data.energy = 25; lt.location = (0, -1.5, 2.6)
    for i, (p, d, op) in enumerate((((0, 1.75, 1.45), (.12, -1, -.05), 0), ((0, .5, 1.45), (.25, 1, -.12), 0), ((.35, 1.1, 1.5), (.5, -1, -.02), 0), ((0, -2.2, 1.5), (0, 1, -.05), .5), ((.15, 1.6, .25), (0, -1, .12), .5), ((0, 1.1, 1.5), (.02, .2, 1), 0))):
        for n, s in (("ElLandP", 1), ("ElLandN", -1), ("ElCabP", 1), ("ElCabN", -1)): bpy.data.objects[n].location.x = s * op
        bpy.data.objects["ElDebris"].hide_render = bpy.data.objects["ElCable"].hide_render = op == 0; bpy.data.objects["ElHatch"].rotation_euler = (-1.45 if op else 0, 0, 0); cam.location = p; cam.rotation_euler = Vector(d).to_track_quat('-Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/el_{i}.png"; bpy.ops.render.render(write_still=True)
    print("PREV OK")
