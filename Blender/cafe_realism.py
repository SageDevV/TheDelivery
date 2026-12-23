"""Realismo das texturas do Ato 1 (2026-12-23). Mesma malha e mesma UV: assa texturas novas a partir das que já existem.
Para cada peça: cor original + variação grande, sujeira nas dobras (AO), quinas gastas, riscos; relevo por tipo de
superfície (veio da madeira, couro, trama, pintura, papel) somado ao normal original; brilho irregular (dedos, desgaste).

blender -b --python cafe_realism.py -- <saida> <Nome[,Nome...]>      peças
blender -b --python cafe_realism.py -- <saida> TILES                 piso de tábuas, parede, teto e tramas (numpy)
Saídas: <Nome>_BaseColorReal / _NormalReal / _MSReal (metal R, liso A) / _Occlusion .png
"""
import bpy, sys, os, glob, time
import numpy as np
A = sys.argv[sys.argv.index("--") + 1:]
OUT, NAMES = A[0], A[1].split(",")
ROOT = "C:/Users/sageo/Documents/TheDelivery/Assets/_Project"
os.makedirs(OUT, exist_ok=True)

# nome: (maior dimensão real em m, resolução da cor/normal, tipo do que NÃO é madeira nem metal preto)
ITEMS = {
    "CafeteriaCounter": (2.03, 4096, "paint"), "CafeteriaTable": (.89, 4096, "paint"), "CafeteriaChair": (.93, 2048, "paint"),
    "CafeteriaLamp": (.42, 2048, "metal"), "CafeteriaRug": (2.2, 4096, "weave"), "CafeteriaShelf_Horizontal": (.72, 2048, "paint"),
    "CafeteriaShelf_Vertical": (2.0, 4096, "paint"), "CafeteriaShelf_VerticalSmall": (1.7, 2048, "paint"),
    "FoodDisplay": (1.8, 4096, "paint"), "Sofa": (2.42, 4096, "leather"), "Laptop": (.40, 2048, "metal"),
    "Blender": (.40, 2048, "metal"), "CoffeeCup": (.12, 2048, "ceramic"), "CoffeeCup_02": (.11, 2048, "ceramic"),
    "Cafe/Counter": (0, 4096, "kit"), "Cafe/Tables": (0, 4096, "kit"), "Cafe/Walls": (0, 4096, "kit"), "Cafe/Study": (0, 4096, "kit"),
}

def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)
def lin(x): return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4)
def save(a, name):
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def load(path, size=None):
    im = bpy.data.images.load(path); im.colorspace_settings.name = 'Non-Color'
    if size and im.size[0] != size: im.scale(size, size)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)

# ---------------------------------------------------------------------------------------------- texturas que repetem
if NAMES == ["TILES"]:
    rng = np.random.default_rng(11)
    def fnoise(S, lo, hi, sx=1.0, sy=1.0, seed=0):      # ruído periódico por faixa de frequência (ciclos por imagem)
        r = np.random.default_rng(seed); f = np.fft.fft2(r.normal(size=(S, S)).astype(np.float32))
        ky = np.fft.fftfreq(S)[:, None] * S * sy; kx = np.fft.fftfreq(S)[None, :] * S * sx; k = np.sqrt(kx * kx + ky * ky)
        n = np.real(np.fft.ifft2(f * ((k >= lo) & (k <= hi)) / np.maximum(k, 1))).astype(np.float32)
        return n / n.std()
    def normal(h, px_m):                                # h em metros
        gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * px_m; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * px_m
        n = np.stack([-gx, -gy, np.ones_like(h)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5
    def ms(rough, metal=0.0):
        a = np.zeros(rough.shape + (4,), np.float32); a[..., :3] = metal; a[..., 3] = 1 - np.clip(rough, .04, 1); return a
    def g3(a): return np.repeat(np.clip(a, 0, 1)[..., None], 3, 2)

    # PISO: tábuas de 12 cm (2,4 m de lado), cada uma cortada de um ponto diferente da madeira original
    S, L_M = 4096, 2.4; pxm = S / L_M; T = f"{ROOT}/Textures"
    src = lin(load(f"{T}/CafeteriaFloor/CafeteriaFloor_BaseColor.jpg")[..., :3]); srcr = load(f"{T}/CafeteriaFloor/CafeteriaFloor_Roughness.jpg")[..., 0]
    srch = load(f"{T}/CafeteriaFloor/CafeteriaFloor_Height.jpg")[..., 0]
    sh, sw = src.shape[:2]; zoom = 1.35                 # px de saída por px da foto
    col = np.zeros((S, S, 3), np.float32); rg = np.zeros((S, S), np.float32); hh = np.zeros((S, S), np.float32); edge = np.ones((S, S), np.float32)
    rows = 20; ys = np.round(np.linspace(0, S, rows + 1)).astype(int)
    def samp(a, yy, xx):
        y0 = np.floor(yy).astype(int); x0 = np.floor(xx).astype(int); fy = (yy - y0); fx = (xx - x0)
        if a.ndim == 3: fy = fy[..., None]; fx = fx[..., None]
        g = lambda i, j: a[i % sh, j % sw]
        return (g(y0, x0) * (1 - fy) + g(y0 + 1, x0) * fy) * (1 - fx) + (g(y0, x0 + 1) * (1 - fy) + g(y0 + 1, x0 + 1) * fy) * fx
    for r in range(rows):
        cuts = np.sort((rng.uniform(0, S) + np.array([0, rng.uniform(.38, .62)]) * S) % S).astype(int)
        for i in range(2):
            x0, x1 = cuts[i], cuts[(i + 1) % 2] + (S if i == 1 else 0)
            yy, xx = np.mgrid[ys[r]:ys[r + 1], x0:x1].astype(np.float32); oy, ox = rng.uniform(0, sh), rng.uniform(0, sw)
            sg = 1 if rng.random() < .5 else -1
            py, pxs = (yy - ys[r]) / zoom + oy, sg * (xx - x0) / zoom + ox; ix = np.arange(x0, x1) % S; sl = np.ix_(np.arange(ys[r], ys[r + 1]), ix)
            tint = np.exp(rng.normal(0, .17)) * np.array([1 + rng.normal(0, .035), 1, 1 - rng.normal(0, .045)], np.float32)
            col[sl] = samp(src, py, pxs) * tint; rg[sl] = samp(srcr, py, pxs) + rng.normal(0, .03)
            tilt = rng.normal(0, .0005) * ((yy - ys[r]) / (ys[r + 1] - ys[r]) - .5)
            hh[sl] = samp(srch, py, pxs) * .0005 + rng.normal(0, .00025) + tilt
            d = np.minimum(np.minimum(yy - ys[r], ys[r + 1] - 1 - yy), np.minimum(xx - x0, x1 - 1 - xx)) / pxm; edge[sl] = d
    gap = np.clip(1 - edge / .0011, 0, 1); bev = np.clip(1 - edge / .0032, 0, 1)
    hh -= gap * .0020 + bev ** 2 * .0009
    wear = np.clip(fnoise(S, 1, 7, seed=3) * .5 + fnoise(S, 7, 40, seed=4) * .22 + .1, 0, 1)     # verniz gasto pela passagem
    fine = fnoise(S, 60, 900, .12, 1.0, seed=5)
    scr = np.clip(fnoise(S, 40, 700, .05, 1.0, seed=6) - 2.6, 0, 1) * np.clip(fnoise(S, 1, 8, seed=7), 0, 1)
    scr = np.maximum(scr, np.clip(fnoise(S, 40, 700, 1.0, .06, seed=8) - 3.0, 0, 1) * np.clip(fnoise(S, 1, 8, seed=9), 0, 1))
    col *= (1 + .07 * fine[..., None]); col *= (1 + .10 * np.clip(fnoise(S, 1, 9, seed=10), -2, 2))[..., None]
    col = col * (1 - .22 * wear[..., None]) + col.mean((0, 1)) * 1.35 * .22 * wear[..., None]
    col += scr[..., None] * .035; col *= (1 - .88 * gap - .30 * bev * (1 - gap))[..., None]
    rough = np.clip(.40 + (rg - rg.mean()) * .5 + wear * .09 + scr * .2 + fine * .015 + gap * .4 + fnoise(S, 2, 30, seed=12) * .03, .26, .95)
    hh += fine * .00002 - scr * .00008
    save(srgb(col), "CafeteriaFloor_BaseColorReal"); save(normal(hh, pxm), "CafeteriaFloor_NormalReal"); save(ms(rough)[::2, ::2], "CafeteriaFloor_MSReal")
    save(g3(1 - .75 * gap - .25 * bev)[::2, ::2], "CafeteriaFloor_Occlusion"); print("PISO", col.mean((0, 1)), "orig", src.mean((0, 1)), "rug", rough.mean())

    # PAREDE: rugosidade da foto (antes ia num JPG sem alfa, que não valia nada) + AO da altura + manchas grandes
    b = lin(load(f"{T}/CafeteriaWall/CafeteriaWall_BaseColor.jpg", 4096)[..., :3]); r = load(f"{T}/CafeteriaWall/CafeteriaWall_Roughness.jpg", 2048)[..., 0]
    h = load(f"{T}/CafeteriaWall/CafeteriaWall_Height.png", 2048)[..., 0]; print("altura", np.percentile(h, [1, 50, 99]))
    def blur(a, s):
        k = np.fft.fftfreq(a.shape[0]); g = np.exp(-2 * (np.pi * s) ** 2 * (k[:, None] ** 2 + k[None, :] ** 2)); return np.real(np.fft.ifft2(np.fft.fft2(a) * g)).astype(np.float32)
    hn = (h - np.percentile(h, 1)) / (np.percentile(h, 99) - np.percentile(h, 1)); ao = np.clip(1 - np.clip(blur(hn, 14) - hn, 0, 1) * 1.6 - np.clip(blur(hn, 50) - hn, 0, 1) * .7, .25, 1)
    m = fnoise(4096, 1, 6, seed=21); aob = np.repeat(np.repeat(ao, 2, 0), 2, 1)
    b *= (1 + .07 * np.clip(m, -2, 2))[..., None] * (.62 + .38 * aob)[..., None]
    save(srgb(b), "CafeteriaWall_BaseColorReal"); save(ms(np.clip(r * .9 + .08, .45, 1)), "CafeteriaWall_MSReal"); save(g3(ao), "CafeteriaWall_Occlusion")

    # TETO: só junta o que já vinha na pasta (metal era 0,37 fixo: madeira refletindo como lata)
    r = load(f"{T}/CafeteriaCeiling/CafeteriaCeiling_Roughness.jpg")[..., 0]; save(ms(np.clip(r * .9 + .15, .4, 1)), "CafeteriaCeiling_MSReal")

    # tramas pequenas para o detalhe da URP
    S = 512; yy, xx = np.mgrid[0:S, 0:S] / S * 2 * np.pi * 32
    w = np.where(((xx // np.pi + yy // np.pi) % 2) < 1, np.abs(np.sin(xx)), np.abs(np.sin(yy))); save(normal((w + .15 * fnoise(S, 20, 200, seed=31)) * .0012, S / .5), "Canvas_DetailNormal")
    v = fnoise(S, 10, 230, seed=32) * .35 - np.clip(fnoise(S, 20, 250, .05, 1, seed=33) - 2, 0, 1) - np.clip(fnoise(S, 20, 250, 1, .05, seed=34) - 2, 0, 1)
    save(normal(v * .00025, S / .5), "Micro_DetailNormal")
    print("TILES OK"); sys.exit(0)

# ---------------------------------------------------------------------------------------------- peças
def find(p):
    f = [x for e in ("png", "jpg", "exr") for x in glob.glob(f"{p}.{e}")]; return f[0] if f else None

for NAME in NAMES:
    t0 = time.time(); size, RES, kind = ITEMS[NAME]; kit = kind == "kit"; short = NAME.split("/")[-1]
    tag = "Cafe" + short if kit else short
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f"{ROOT}/Models/{NAME}.fbx", use_anim=False)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.render.bake.margin = 12
    pr = bpy.context.preferences.addons["cycles"].preferences
    try:
        pr.compute_device_type = 'CUDA'; pr.get_devices()
        for d in pr.devices: d.use = True
        sc.cycles.device = 'GPU'
    except Exception as e: print("CPU", e)
    ms_ = [o for o in bpy.data.objects if o.type == 'MESH']
    for i, o in enumerate(ms_):
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.hide_render = o.hide_viewport = False; o.hide_set(False)
    bpy.ops.object.select_all(action='DESELECT')
    for o in ms_: o.select_set(True)
    b = ms_[0]; bpy.context.view_layer.objects.active = b; bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if len(ms_) > 1:                                    # peças do kit nascem no mesmo ponto: separa para o AO não misturar
        for i, o in enumerate(ms_): o.location = ((i % 8) * 6.0, (i // 8) * 6.0, 0)
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False); bpy.ops.object.join(); b = bpy.context.view_layer.objects.active
    d = max(b.dimensions); k = 1.0 if kit else size / d
    if abs(k - 1) > .02: b.scale = (k, k, k); bpy.ops.object.transform_apply(scale=True)
    print(f"[{tag}] dims {tuple(round(x, 2) for x in b.dimensions)} escala {k:.4f} polis {len(b.data.polygons)} uv {[u.name for u in b.data.uv_layers]}")

    if short == "CafeteriaChair":                       # a malha vem facetada; o normal da Meshy foi feito para ela lisa
        bpy.ops.mesh.customdata_custom_splitnormals_clear(); bpy.ops.object.shade_smooth_by_angle(angle=1.05)
    mat = bpy.data.materials.new("R"); b.data.materials.clear(); b.data.materials.append(mat); mat.use_nodes = True
    b.data.polygons.foreach_set("material_index", np.zeros(len(b.data.polygons), np.int32))
    nt = mat.node_tree; nt.nodes.clear(); L = nt.links.new
    def node(t, **kw):
        n = nt.nodes.new(t)
        for a, v in kw.items(): setattr(n, a, v)
        return n
    def put(s, v):
        if isinstance(v, bpy.types.NodeSocket): L(v, s)
        else: s.default_value = v
    def M(op, a, c=0.0, clamp=False):
        n = node("ShaderNodeMath", operation=op, use_clamp=clamp); put(n.inputs[0], a); put(n.inputs[1], c); return n.outputs[0]
    def ss(x, lo, hi):
        n = node("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); put(n.inputs[0], x); n.inputs[1].default_value = lo; n.inputs[2].default_value = hi; return n.outputs[0]
    def inv(a): return M('SUBTRACT', 1.0, a)
    def mul(*a):
        r = a[0]
        for x in a[1:]: r = M('MULTIPLY', r, x)
        return r
    def lerp(a, c, t): return M('ADD', mul(a, inv(t)), mul(c, t))
    def ridge(x): return inv(M('ABSOLUTE', M('SUBTRACT', M('MULTIPLY', x, 2.0), 1.0)))
    pos = node("ShaderNodeTexCoord").outputs["Object"]
    def noise(s, det=4, rough=.55, dist=0.0):
        n = node("ShaderNodeTexNoise"); v = pos
        if isinstance(s, tuple):
            mp = node("ShaderNodeMapping"); L(pos, mp.inputs[0]); mp.inputs["Scale"].default_value = s; v = mp.outputs[0]; s = 1.0
        L(v, n.inputs["Vector"]); n.inputs["Scale"].default_value = s; n.inputs["Detail"].default_value = det; n.inputs["Roughness"].default_value = rough; n.inputs["Distortion"].default_value = dist; return n.outputs[0]
    def mixc(t, a, c, mode='MIX'):
        n = node("ShaderNodeMix", data_type='RGBA', blend_type=mode); put(n.inputs[0], t)
        put(n.inputs[6], a if isinstance(a, bpy.types.NodeSocket) else (*a, 1)); put(n.inputs[7], c if isinstance(c, bpy.types.NodeSocket) else (*c, 1)); return n.outputs[2]
    base = f"{ROOT}/Models/{NAME}_textures/" if kit else f"{ROOT}/Textures/{short}/{short}_"
    fn = dict(c="base_color", n="normal", r="roughness", m="metallic") if kit else dict(c="BaseColor", n="Normal", r="Roughness", m="Metallic")
    def img(key):
        p = find(base + fn[key])
        if not p: return None
        t = node("ShaderNodeTexImage"); t.image = bpy.data.images.load(p)
        if key != 'c': t.image.colorspace_settings.name = 'Non-Color'
        return t.outputs[0]
    tex = img('c'); r0 = img('r') or .5; m0 = 0.0 if kind in ('weave', 'leather') else (img('m') or 0.0)
    hs = node("ShaderNodeSeparateColor", mode='HSV'); L(tex, hs.inputs[0]); Hh, Ss, Vv = hs.outputs[:3]
    wood = mul(ss(Hh, .015, .04), inv(ss(Hh, .115, .15)), ss(Ss, .38, .55), ss(Vv, .02, .06))
    if short in ("CafeteriaShelf_Vertical", "CafeteriaCounter", "FoodDisplay"): wood = mul(ss(Hh, .01, .03), inv(ss(Hh, .13, .17)), ss(Ss, .16, .3), ss(Vv, .015, .04))
    if kind in ("weave", "leather", "ceramic", "metal"): wood = M('MULTIPLY', wood, 0.0)
    black = mul(inv(ss(Vv, .02, .06)), inv(wood)) if kind in ("paint", "kit") else 0.0
    def ao(dist, n=16):
        a = node("ShaderNodeAmbientOcclusion", samples=n); a.inputs["Distance"].default_value = dist; return a.outputs[1]
    small = kind == "ceramic"; aoW, aoF = ao(.02 if small else .15), ao(.006 if small else .03)
    cav = inv(ss(aoF, .35, .95))
    bv = node("ShaderNodeBevel", samples=8); bv.inputs["Radius"].default_value = .0012 if small else .004
    ge = node("ShaderNodeNewGeometry"); dt = node("ShaderNodeVectorMath", operation='DOT_PRODUCT'); L(bv.outputs[0], dt.inputs[0]); L(ge.outputs["Normal"], dt.inputs[1])
    edge = mul(ss(inv(dt.outputs["Value"]), .02, .14), ss(aoF, .55, .9))
    wear = mul(edge, ss(noise(38, 5, .65), .42, .60))
    big, mid = noise(1.7, 5, .6), noise(9, 5, .62)
    smudge = ss(noise(14, 4, .6, 1.2), .45, .68)
    scr = mul(M('MAXIMUM', M('POWER', ridge(noise((420, 14, 14), 2, .4, .3)), 40.0), M('POWER', ridge(noise((14, 420, 14), 2, .4, .3)), 40.0)), ss(noise(6, 2), .5, .66))
    lum = node("ShaderNodeRGBToBW"); L(tex, lum.inputs[0]); lum = M('POWER', lum.outputs[0], .5)

    # cor
    f = M('ADD', .80, M('MULTIPLY', M('ADD', big, mid), .40 / 1.0))                 # média ≈ 1,2 × 0,83
    amt = {"kit": .55, "ceramic": .25, "metal": .3, "weave": .9, "leather": .8}.get(kind, .8)
    cc = node("ShaderNodeCombineColor"); ff = M('ADD', 1 - amt, M('MULTIPLY', M('SUBTRACT', f, .20), amt))
    for i, wv in enumerate((1.0, 1.0, 1.0)): L(ff, cc.inputs[i])
    col = mixc(1.0, tex, cc.outputs[0], 'MULTIPLY')
    col = mixc(mul(wood, ss(mid, .52, .74), .40), col, mixc(1.0, col, (.55, .47, .40), 'MULTIPLY'))    # manchas escuras na madeira
    col = mixc(mul(wood, wear, .75), col, (.50, .33, .19)); col = mixc(mul(wood, scr, .45), col, (.46, .30, .17))
    if kind in ("paint", "kit"): col = mixc(mul(black, wear, .12 if kit else .55), col, (.17, .16, .15))                 # pintura preta lascada
    if kind == "leather":
        col = mixc(mul(wear, .55), col, (.16, .125, .095)); col = mixc(mul(ss(big, .5, .7), .35), col, (.085, .065, .05))
    if kind == "weave": col = mixc(mul(ss(mid, .5, .75), .35), col, mixc(1.0, col, (.5, .45, .4), 'MULTIPLY'))
    col = mixc(mul(cav, .30 if kind in ("kit", "ceramic", "metal") else .62), col, mixc(1.0, col, (.22, .17, .13), 'MULTIPLY'))
    rings = 0.0
    if short == "CafeteriaTable":                                                                       # marcas de copo no tampo
        sp = node("ShaderNodeSeparateXYZ"); L(pos, sp.inputs[0]); up = node("ShaderNodeSeparateXYZ"); L(ge.outputs["Normal"], up.inputs[0])
        bb = np.array([v[:] for v in b.bound_box]); c0 = (bb.max(0) + bb.min(0)) / 2; hv = (bb.max(0) - bb.min(0)) / 2
        for (rx, ry, rr, a) in ((.42, -.35, .036, .8), (-.55, .28, .040, .6), (.05, .62, .033, .5), (.50, -.22, .036, .45)):
            dx, dy = M('SUBTRACT', sp.outputs[0], float(c0[0] + rx * hv[0])), M('SUBTRACT', sp.outputs[1], float(c0[1] + ry * hv[1]))
            dist = M('SQRT', M('ADD', mul(dx, dx), mul(dy, dy))); g = mul(inv(ss(M('ABSOLUTE', M('SUBTRACT', dist, rr)), .0008, .0032)), ss(noise(24, 3), .36, .56), a)
            rings = M('MAXIMUM', rings, g)
        rings = mul(rings, ss(up.outputs[2], .8, .95), wood); col = mixc(mul(rings, .6), col, mixc(1.0, col, (.38, .28, .2), 'MULTIPLY'))

    # relevo (m)
    H = mul(noise(700, 2), .00004 if small else .00005)
    H = M('ADD', H, mul(wood, lum, .0011)); H = M('ADD', H, mul(wood, noise(60, 4), .00025)); H = M('SUBTRACT', H, mul(scr, M('MAXIMUM', wood, .3), .00012)); H = M('SUBTRACT', H, mul(wear, .00022))
    if kind == "leather":
        vo = node("ShaderNodeTexVoronoi", feature='DISTANCE_TO_EDGE'); L(pos, vo.inputs["Vector"]); vo.inputs["Scale"].default_value = 230
        H = M('ADD', H, mul(ss(vo.outputs[0], 0, .25), .00035)); H = M('SUBTRACT', H, mul(M('POWER', ridge(noise(13, 3, .5, 1.5)), 14.0), .0011))
    if kind == "weave": H = M('ADD', H, mul(lum, .0040)); H = M('ADD', H, mul(noise(330, 3, .7), .0011))
    if kind == "kit": H = M('ADD', H, mul(noise(260, 3), .00010))
    bp = node("ShaderNodeBump"); bp.inputs["Strength"].default_value = 1.0; bp.inputs["Distance"].default_value = 1.0; L(H, bp.inputs["Height"])
    nimg = img('n')
    if nimg is not None: nm = node("ShaderNodeNormalMap"); L(nimg, nm.inputs[1]); L(nm.outputs[0], bp.inputs["Normal"])

    # rugosidade
    R = M('ADD', r0, mul(M('SUBTRACT', mid, .5), .22)); R = M('ADD', R, mul(smudge, .08))
    if kind in ("paint", "kit"): R = lerp(R, M("ADD", .56 if kit else .40, mul(M('SUBTRACT', mid, .5), .3)), mul(wood, .6)); R = lerp(R, .30, mul(wood, inv(smudge), .25))
    if kind == "leather": R = lerp(R, M('ADD', .42, mul(mid, .22)), .7); R = lerp(R, .32, mul(wear, .6))
    if kind == "weave": R = lerp(R, .92, .8)
    if small: R = lerp(R, M('ADD', .14, mul(smudge, .16)), .75)
    R = M('ADD', R, mul(scr, .12)); R = M('ADD', R, mul(cav, .15)); R = M('ADD', R, mul(rings, -.15)) if short == "CafeteriaTable" else R

    out = node("ShaderNodeOutputMaterial"); em = node("ShaderNodeEmission"); bs = node("ShaderNodeBsdfPrincipled"); L(bp.outputs[0], bs.inputs["Normal"])
    for o in bpy.data.objects: o.select_set(o == b)
    def bake(sock, res, samples):
        im = bpy.data.images.new("bk", res, res, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
        tn = node("ShaderNodeTexImage"); tn.image = im
        for n in nt.nodes: n.select = False
        tn.select = True; nt.nodes.active = tn; sc.cycles.samples = samples
        if sock is None: L(bs.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
        else: put(em.inputs[0], sock); L(em.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='EMIT')
        a = np.empty(res * res * 4, np.float32); im.pixels.foreach_get(a); nt.nodes.remove(tn); bpy.data.images.remove(im); return a.reshape(res, res, 4)
    c = bake(col, RES, 4)[..., :3]; save(srgb(c), tag + "_BaseColorReal")
    save(bake(None, RES, 4)[..., :3], tag + "_NormalReal")
    q = node("ShaderNodeCombineColor"); put(q.inputs[0], m0); put(q.inputs[1], R); L(aoW, q.inputs[2])
    p = bake(q.outputs[0], 2048, 16); a4 = np.zeros((2048, 2048, 4), np.float32); a4[..., :3] = p[..., :1]; a4[..., 3] = 1 - np.clip(p[..., 1], .05, 1)
    save(a4, tag + "_MSReal"); o_ = np.clip(p[..., 2:3], 0, 1); save(np.repeat(o_, 3, 2), tag + "_Occlusion")
    u = o_[..., 0] > .02
    print(f"[{tag}] OK {time.time() - t0:.0f} s | cor {np.round(c[c.sum(-1) > .001].mean(0), 3) if (c.sum(-1) > .001).any() else 0} | liso {a4[..., 3][u].mean():.2f} | metal {a4[..., 0][u].mean():.2f} | AO {o_[..., 0][u].mean():.2f}", flush=True)
print("CAFE OK")
