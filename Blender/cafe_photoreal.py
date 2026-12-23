"""Ato 1, 2ª rodada (2026-12-23): piso, parede, mesa e cortina a partir de FOTOS ESCANEADAS (Poly Haven, CC0).
blender -b --python cafe_photoreal.py -- <pasta das fotos> <saida> FLOOR|WALL|TABLE|CURTAIN
Fotos: medieval_red_brick, wood_floor, oak_veneer_01 (4K), wood_table_worn, rough_linen (2K): _diff/_nor_gl/_rough/_ao/_disp.jpg
"""
import bpy, sys, numpy as np
A = sys.argv[sys.argv.index("--") + 1:]; SRC, OUT, JOB = A
ROOT = "C:/Users/sageo/Documents/TheDelivery/Assets"
CUR = ROOT + "/GeniusCrate_Games/Bedroom_Set/Texture Maps/Bedroom_Set/Curtain/CurtainB/Curtain_B_"

def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055).astype(np.float32)
def lin(x): x = np.asarray(x, np.float32); return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).astype(np.float32)
def load(p, size=None):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'
    if size and im.size[0] != size: im.scale(size, size)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def ph(n, m, size=None): return load(f"{SRC}/{n}_{m}.jpg", size)
def save(a, name):
    if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def ms(rough, metal=0.0): a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal; a[..., 3] = 1 - np.clip(rough, .05, 1); return a
def fnoise(S, lo, hi, sx=1., sy=1., seed=0):
    f = np.fft.fft2(np.random.default_rng(seed).normal(size=(S, S)).astype(np.float32))
    ky = np.fft.fftfreq(S)[:, None] * S * sy; kx = np.fft.fftfreq(S)[None, :] * S * sx; k = np.sqrt(kx * kx + ky * ky)
    n = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32); return n / n.std()
def blur(a, s):
    k = np.fft.fftfreq(a.shape[0]); g = np.exp(-2 * (np.pi * s) ** 2 * (k[:, None] ** 2 + k[None, :] ** 2)); return np.real(np.fft.ifft2(np.fft.fft2(a) * g)).astype(np.float32)
def half(a): return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
def macro(name, seed, amp, S=1024):      # mancha grande (detalhe da URP, LINEAR, 0,5 = neutro): quebra a repetição
    n = fnoise(S, 1, 5, seed=seed) * .6 + fnoise(S, 4, 22, seed=seed + 1) * .35 + fnoise(S, 20, 90, seed=seed + 2) * .12
    save(np.clip(.5 + amp * np.clip(n, -2.2, 2.2), .2, .8), name)
LUM = np.array([.2126, .7152, .0722], np.float32)

if JOB == "FLOOR":                       # foto de 1,7 m; tábuas giradas para correr no mesmo sentido de antes
    T = lambda a: np.swapaxes(a, 0, 1)
    c = lin(T(ph("wood_floor", "diff"))[..., :3]); m = c.mean((0, 1)); tgt = lin(np.array([112, 78, 53]) / 255)
    col = (c / m) ** 1.35 * tgt; ao = T(ph("wood_floor", "ao"))[..., 0]; r = T(ph("wood_floor", "rough"))[..., 0]
    n = T(ph("wood_floor", "nor_gl"))[..., :3].copy(); n = n[..., [1, 0, 2]]
    g = fnoise(4096, 2, 40, seed=5)
    rough = np.clip(.46 + (r - r.mean()) * 1.1 + g * .025, .28, .9)
    save(srgb(col * (.6 + .4 * ao)[..., None]), "CafeteriaFloor_BaseColorPhoto"); save(n, "CafeteriaFloor_NormalPhoto"); save(ms(half(rough)), "CafeteriaFloor_MSPhoto"); save(half(ao), "CafeteriaFloor_OcclusionPhoto")
    macro("CafeteriaFloor_Macro", 40, .075); print("PISO OK cor", m, "->", col.mean((0, 1)), "rug", r.mean())

if JOB == "WALL":
    c = lin(ph("medieval_red_brick", "diff")[..., :3]); m = c.mean((0, 1)); l = (c @ LUM)[..., None]
    col = np.clip(l + (c - l) * 1.12, 0, 1) * .80; ao = ph("medieval_red_brick", "ao")[..., 0]; r = ph("medieval_red_brick", "rough")[..., 0]
    save(srgb(col * (.55 + .45 * ao)[..., None]), "CafeteriaWall_BaseColorPhoto"); save(ph("medieval_red_brick", "nor_gl")[..., :3], "CafeteriaWall_NormalPhoto")
    save(ms(half(np.clip(r, .5, 1))), "CafeteriaWall_MSPhoto"); save(half(ao), "CafeteriaWall_OcclusionPhoto"); macro("CafeteriaWall_Macro", 50, .085); print("PAREDE OK cor", m, "rug", r.mean())

if JOB == "CURTAIN":                     # o mapa antigo trazia luz pintada; agora linho de verdade + sombra só nas dobras
    S = 4096; o = load(CUR + "BaseColor.png", S)[..., :3]; h = load(CUR + "Height.png", 1024)[..., 0]
    sat = o.max(2) - o.min(2); fab = np.clip((blur(half(half(sat)), 1.5) - .05) / .06, 0, 1); fab = np.kron(fab, np.ones((4, 4), np.float32))
    hn = (h - np.percentile(h, 2)) / max(np.percentile(h, 98) - np.percentile(h, 2), 1e-3); fold = np.clip(1 - np.clip(blur(hn, 10) - hn, 0, 1) * 1.1 - np.clip(blur(hn, 28) - hn, 0, 1) * .5, .45, 1)
    fold = np.kron(fold, np.ones((4, 4), np.float32)); fold = blur(fold, 3)
    L_ = lin(ph("rough_linen", "diff", 1024)[..., :3]) @ LUM; L_ = np.tile((L_ / L_.mean()) ** 2.2, (4, 4))
    yy = np.linspace(0, 1, S, dtype=np.float32)[:, None]
    dirt = np.clip(fnoise(S, 2, 14, seed=61) * .5 + (0.22 - yy) * 3, 0, 1) * np.clip(1 - yy * 2.2, 0, 1)
    col = lin(np.array([212, 197, 168]) / 255) * (L_ * (.72 + .28 * fold) * (1 + .02 * fnoise(S, 2, 60, 1, 6, seed=60)))[..., None]
    col *= (1 - .22 * dirt[..., None] * np.array([.7, .95, 1.2], np.float32)); rod = lin(o) * .8
    save(srgb(col * fab[..., None] + rod * (1 - fab[..., None])), "CafeCurtain_BaseColor"); R = .93 * fab + .38 * (1 - fab); M_ = .85 * (1 - fab)
    a = ms(half(R)); a[..., :3] = half(M_)[..., None]; save(a, "CafeCurtain_MS"); save(half(fold), "CafeCurtain_Occlusion")
    save(ph("rough_linen", "nor_gl", 1024)[..., :3], "Linen_DetailNormal"); print("CORTINA OK tecido", fab.mean(), "altura", h.min(), h.max())

if JOB == "TABLE":
    W, H_ = .809, .895; S = 4096; pxm = S / H_; rng = np.random.default_rng(7)
    # tampo: 8 réguas coladas de carvalho, tingidas, com verniz gasto (imagem quadrada = largura x comprimento)
    c = lin(ph("oak_veneer_01", "diff")[..., :3]); c = (c / c.mean((0, 1))); q = 4096 / 1.83
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32); X, Y = xx / S * W, yy / S * H_
    col = np.zeros((S, S, 3), np.float32); hh = np.zeros((S, S), np.float32); gap = np.zeros((S, S), np.float32); bw = W / 8; tint_t = lin(np.array([150, 103, 66]) / 255)
    for b in range(8):
        x0, x1 = round(b * S / 8), round((b + 1) * S / 8); ox, oy = rng.uniform(0, 4096, 2); fl = rng.choice([-1, 1])
        sx = ((X[:, x0:x1] - b * bw) * fl * q + ox) % 4096; sy = (Y[:, x0:x1] * q + oy) % 4096
        ix, iy = sx.astype(int), sy.astype(int); fx, fy = (sx - ix)[..., None], (sy - iy)[..., None]; j, k = (ix + 1) % 4096, (iy + 1) % 4096; ix %= 4096; iy %= 4096
        s = (c[iy, ix] * (1 - fx) + c[iy, j] * fx) * (1 - fy) + (c[k, ix] * (1 - fx) + c[k, j] * fx) * fy
        col[:, x0:x1] = s ** 1.9 * tint_t * np.exp(rng.normal(0, .13)) * np.array([1 + rng.normal(0, .03), 1, 1 - rng.normal(0, .05)], np.float32)
        d = np.minimum(X[:, x0:x1] - b * bw, (b + 1) * bw - X[:, x0:x1]); gap[:, x0:x1] = np.clip(1 - d / .0007, 0, 1); hh[:, x0:x1] = rng.normal(0, .00005)
    wt = lin(ph("wood_table_worn", "diff", 2048)[..., :3]) @ LUM; wr = ph("wood_table_worn", "rough", 2048)[..., 0]; wd = ph("wood_table_worn", "disp", 2048)[..., 0]
    iy, ix = (Y / .55 * 2048).astype(int) % 2048, (X / .55 * 2048).astype(int) % 2048
    wl = (wt / blur(wt, 200))[iy, ix]; col *= np.clip(wl, .35, 2.0)[..., None] ** .55
    lum = col @ LUM; lum = lum / lum.mean(); worn = np.clip(fnoise(S, 1, 6, seed=71) * .5 + fnoise(S, 6, 40, seed=72) * .2 + .05, 0, 1)
    cen = 1 - np.clip(np.minimum(np.minimum(X, W - X), np.minimum(Y, H_ - Y)) / .05, 0, 1); worn = np.clip(worn + cen * .35, 0, 1)      # borda onde os braços apoiam
    col = col * (1 - .25 * worn[..., None]) + (col.mean((0, 1)) * 1.45) * .25 * worn[..., None]
    rings = np.zeros((S, S), np.float32); pale = rings.copy(); nz = fnoise(S, 2, 30, seed=73)
    for (rx, ry, rr, a, p) in ((.22, .30, .036, .9, 0), (.245, .325, .036, .5, 0), (.70, .68, .034, .7, 0), (.60, .18, .039, .6, 1), (.33, .80, .035, .5, 1)):
        dd = np.hypot(X - rx * W, Y - ry * H_); g = np.exp(-((dd - rr) / .0011) ** 2) * np.clip(.55 + .35 * nz, 0, 1) * a
        if p: pale = np.maximum(pale, g)
        else: rings = np.maximum(rings, g)
    col *= (1 - .5 * rings - .75 * gap)[..., None]; col += (pale * .06)[..., None]
    scr = np.zeros((S, S), np.float32)
    for i in range(70):
        x, y, t, L = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(0, np.pi), rng.uniform(80, 700); kk = rng.normal(0, .0009); n = int(L); u = np.arange(n); th = t + kk * u
        px = (x + np.cumsum(np.cos(th))).astype(int); py = (y + np.cumsum(np.sin(th))).astype(int); ok = (px >= 0) & (px < S - 1) & (py >= 0) & (py < S); f = np.sin(np.pi * u / n) * rng.uniform(.2, .8)
        scr[py[ok], px[ok]] = f[ok]; scr[py[ok], px[ok] + 1] = f[ok] * .5
    col += scr[..., None] * .045
    rough = np.clip(.42 + (wr - wr.mean())[iy, ix] * .18 + worn * .04 + scr * .15 + gap * .3 - rings * .08 + fnoise(S, 3, 25, seed=74) * .025, .22, .85)
    hh += -gap * .0005 + np.clip(lum, .4, 1.6) * .00006 + (wd - wd.mean())[iy, ix] * .0002 - scr * .00005
    save(srgb(col), "tampo_previa")
    def fimg(a, n):
        im = bpy.data.images.new(n, S, S, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; p = np.ones((S, S, 4), np.float32); p[..., :3] = a if a.ndim == 3 else a[..., None]; im.pixels.foreach_set(p.ravel()); return im
    imgs = {}
    bpy.ops.wm.read_factory_settings(use_empty=True); imgs["c"] = fimg(col, "c"); imgs["r"] = fimg(rough, "r"); imgs["h"] = fimg(hh * 1000, "h")
    bpy.ops.import_scene.fbx(filepath=ROOT + "/_Project/Models/CafeteriaTable.fbx", use_anim=False); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.render.bake.margin = 16
    pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices()
    for d in pr.devices: d.use = True
    sc.cycles.device = 'GPU'
    b = [o for o in bpy.data.objects if o.type == 'MESH'][0]; mw = b.matrix_world.copy(); b.parent = None; b.matrix_world = mw
    bpy.ops.object.select_all(action='DESELECT'); b.select_set(True); bpy.context.view_layer.objects.active = b; bpy.ops.object.make_single_user(object=True, obdata=True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    D = b.dimensions; b.scale = (W / D.x, H_ / D.y, 1.0455); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bb = np.array([v[:] for v in b.bound_box]); lo, hi = bb.min(0), bb.max(0); print("mesa", hi - lo)
    mt = bpy.data.materials.new("T"); b.data.materials.clear(); b.data.materials.append(mt); mt.use_nodes = True; b.data.polygons.foreach_set("material_index", np.zeros(len(b.data.polygons), np.int32))
    nt = mt.node_tree; nt.nodes.clear()
    def N(t, **k):
        n = nt.nodes.new(t)
        for a, v in k.items(): setattr(n, a, v)
        return n
    def put(s, v): nt.links.new(v, s) if isinstance(v, bpy.types.NodeSocket) else setattr(s, "default_value", v)
    def M(op, a, c=0.): n = N("ShaderNodeMath", operation=op); put(n.inputs[0], a); put(n.inputs[1], c); return n.outputs[0]
    def ss(x, l, h): n = N("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); put(n.inputs[0], x); n.inputs[1].default_value = l; n.inputs[2].default_value = h; return n.outputs[0]
    def mix(t, a, c): n = N("ShaderNodeMix", data_type='RGBA'); put(n.inputs[0], t); put(n.inputs[6], a if isinstance(a, bpy.types.NodeSocket) else (*a, 1)); put(n.inputs[7], c if isinstance(c, bpy.types.NodeSocket) else (*c, 1)); return n.outputs[2]
    ob = N("ShaderNodeTexCoord").outputs["Object"]; sp = N("ShaderNodeSeparateXYZ"); nt.links.new(ob, sp.inputs[0]); dn = M('SUBTRACT', float(hi[2]), sp.outputs[2])
    cb = N("ShaderNodeCombineXYZ"); put(cb.inputs[0], M('DIVIDE', M('ADD', M('SUBTRACT', sp.outputs[0], float(lo[0])), dn), W)); put(cb.inputs[1], M('DIVIDE', M('ADD', M('SUBTRACT', sp.outputs[1], float(lo[1])), dn), H_))
    def I(k): t = N("ShaderNodeTexImage", image=imgs[k]); nt.links.new(cb.outputs[0], t.inputs[0]); return t.outputs[0]
    old = N("ShaderNodeTexImage", image=bpy.data.images.load(ROOT + "/_Project/Textures/CafeteriaTable/CafeteriaTable_BaseColor.jpg")); old.image.colorspace_settings.name = 'Non-Color'
    wood = ss(N("ShaderNodeRGBToBW").outputs[0], .2, .3); nt.links.new(old.outputs[0], [n for n in nt.nodes if n.type == 'RGBTOBW'][0].inputs[0])
    def noise(s, d=4): n = N("ShaderNodeTexNoise"); nt.links.new(ob, n.inputs["Vector"]); n.inputs["Scale"].default_value = s; n.inputs["Detail"].default_value = d; return n.outputs[0]
    def AO(d): a = N("ShaderNodeAmbientOcclusion", samples=16); a.inputs["Distance"].default_value = d; return a.outputs[1]
    aoW, aoF = AO(.15), AO(.02); bv = N("ShaderNodeBevel", samples=8); bv.inputs["Radius"].default_value = .003; ge = N("ShaderNodeNewGeometry"); dt = N("ShaderNodeVectorMath", operation='DOT_PRODUCT'); nt.links.new(bv.outputs[0], dt.inputs[0]); nt.links.new(ge.outputs["Normal"], dt.inputs[1])
    edge = M('MULTIPLY', ss(M('SUBTRACT', 1., dt.outputs["Value"]), .03, .16), ss(noise(45), .48, .62)); big = noise(6)
    leg = mix(M('MULTIPLY', edge, .7), mix(ss(big, .3, .75), (.012, .012, .013), (.028, .026, .025)), (.16, .15, .14))
    woodc = mix(M('MULTIPLY', edge, .45), I("c"), (.42, .26, .14)); C = mix(wood, leg, woodc); C = mix(M('MULTIPLY', M('SUBTRACT', 1., ss(aoF, .3, .9)), .5), C, (.02, .014, .01))
    R = M('ADD', M('MULTIPLY', I("r"), wood), M('MULTIPLY', M('ADD', .42, M('MULTIPLY', big, .22)), M('SUBTRACT', 1., wood)))
    hgt = M('ADD', M('MULTIPLY', I("h"), M('MULTIPLY', wood, .001)), M('MULTIPLY', noise(420, 2), M('MULTIPLY', M('SUBTRACT', 1., wood), .00012))); bp = N("ShaderNodeBump"); bp.inputs["Strength"].default_value = 1; bp.inputs["Distance"].default_value = 1; nt.links.new(hgt, bp.inputs["Height"])
    out = N("ShaderNodeOutputMaterial"); em = N("ShaderNodeEmission"); bs = N("ShaderNodeBsdfPrincipled"); nt.links.new(bp.outputs[0], bs.inputs["Normal"])
    def bake(sock, res, spp):
        im = bpy.data.images.new("bk", res, res, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tn = N("ShaderNodeTexImage", image=im)
        for n in nt.nodes: n.select = False
        tn.select = True; nt.nodes.active = tn; sc.cycles.samples = spp
        if sock is None: nt.links.new(bs.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
        else: put(em.inputs[0], sock); nt.links.new(em.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='EMIT')
        a = np.empty(res * res * 4, np.float32); im.pixels.foreach_get(a); nt.nodes.remove(tn); bpy.data.images.remove(im); return a.reshape(res, res, 4)
    save(srgb(bake(C, S, 8)[..., :3]), "CafeteriaTable_BaseColorPhoto"); save(bake(None, S, 4)[..., :3], "CafeteriaTable_NormalPhoto")
    qn = N("ShaderNodeCombineColor"); put(qn.inputs[0], R); nt.links.new(aoW, qn.inputs[1]); p = bake(qn.outputs[0], 2048, 16); save(ms(p[..., 0]), "CafeteriaTable_MSPhoto"); save(p[..., 1], "CafeteriaTable_OcclusionPhoto"); print("MESA OK")
