"""Final do pesadelo: as TVs de tubo (Poly Haven Television_01 e television_02, CC0) e o pentagrama de sangue.
Uso: blender -b -P build_wake_props.py -- <pasta das TVs em gltf> <pasta de saída>
TVs: marca apagada, quinas chanfradas, a tela vira um material próprio com UV 0-1 (chuvisco). Pentagrama: pincelado por conta própria."""
import bpy, sys, os, math
import numpy as np
SRC, OUT = sys.argv[sys.argv.index('--') + 1:][:2]; os.makedirs(OUT, exist_ok=True)
def save(name, a, srgb=True):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a; im.pixels.foreach_set(px[::-1].ravel()); im.filepath_raw = f'{OUT}/{name}.png'; im.file_format = 'PNG'; im.save()
def load(p):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)[::-1].copy()

# ---------------- as TVs
bpy.ops.wm.read_factory_settings(use_empty=True); outs = []
for a, nm, scr, wipe in (('Television_01', 'WakeTvA', (.036, .356, .712, .950), [(.370, .467, .690, .7175), (.499, .522, .750, .832), (.831, .862, .046, .117)]), ('television_02', 'WakeTvB', (.684, 1.0, 0, .238), [(.268, .284, .445, .525)])):
    bpy.ops.import_scene.gltf(filepath=f'{SRC}/{a}/model.gltf'); o = next(x for x in bpy.context.selected_objects if x.type == 'MESH'); me = o.data; o.name = nm; me.name = nm
    d = load(f'{SRC}/{a}/textures/{a}_diff_2k.jpg'); N = d.shape[0]
    for x0, x1, y0, y1 in wipe:   # a marca some: a cor do contorno preenche, com o grão da vizinhança
        i0, i1, j0, j1 = [int(v * N) for v in (x0, x1, y0, y1)]; edge = np.concatenate([d[j0, i0:i1], d[j1, i0:i1], d[j0:j1, i0], d[j0:j1, i1]]); c = np.median(edge[:, :3], 0); g = np.random.default_rng(3).normal(0, .012, (j1 - j0, i1 - i0, 1)); d[j0:j1, i0:i1, :3] = np.clip(c + g, 0, 1)
    save(nm + '_Base', d[..., :3]); arm = load(f'{SRC}/{a}/textures/{a}_arm_2k.jpg'); m = np.zeros_like(arm); m[..., 0] = arm[..., 2]; m[..., 1] = arm[..., 0]; m[..., 3] = 1 - arm[..., 1]; save(nm + '_Mask', m, False); save(nm + '_Normal', load(f'{SRC}/{a}/textures/{a}_nor_gl_2k.jpg')[..., :3], False)
    # a tela
    uv = me.uv_layers[0].data; body = me.materials[0]; body.name = nm + '_Body'; s = bpy.data.materials.new('WakeTvScreen'); me.materials.append(s); pick = []
    for p in me.polygons:
        u = sum(uv[l].uv.x for l in p.loop_indices) / len(p.loop_indices); v = 1 - sum(uv[l].uv.y for l in p.loop_indices) / len(p.loop_indices)
        if scr[0] < u < scr[1] and scr[2] < v < scr[3] and abs(p.normal.y) > .6: pick.append(p)
    link = {}   # só o vidro: o maior grupo de faces ligadas entre si
    for p in pick:
        for i in p.vertices: link.setdefault(i, []).append(p)
    left = {p.index: p for p in pick}; best = []
    while left:
        st = [left.pop(next(iter(left)))]; grp = []
        while st:
            q = st.pop(); grp.append(q)
            for i in q.vertices:
                for r in link[i]:
                    if r.index in left: st.append(left.pop(r.index))
        if sum(p.area for p in grp) > sum(p.area for p in best): best = grp
    pick = best
    big = max(p.area for p in pick); print(nm, 'faces da tela', len(pick), 'normal', tuple(round(c, 2) for c in max(pick, key=lambda p: p.area).normal), 'maior', round(big, 4)); vs = [me.vertices[i].co for p in pick for i in p.vertices]
    x0, x1, z0, z1 = min(v.x for v in vs), max(v.x for v in vs), min(v.z for v in vs), max(v.z for v in vs); print('  tela', [round(q, 3) for q in (x0, x1, z0, z1)], 'y', round(min(v.y for v in vs), 3), round(max(v.y for v in vs), 3))
    for p in pick:
        p.material_index = 1
        for l in p.loop_indices: c = me.vertices[me.loops[l].vertex_index].co; uv[l].uv = ((c.x - x0) / (x1 - x0), (c.z - z0) / (z1 - z0))
    bpy.context.view_layer.objects.active = o; b = o.modifiers.new('b', 'BEVEL'); b.width = .0022; b.segments = 3; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(32); b.harden_normals = True; b.use_clamp_overlap = True
    for p in me.polygons: p.use_smooth = True
    bpy.ops.object.modifier_apply(modifier='b'); print('  triângulos', sum(len(p.vertices) - 2 for p in o.data.polygons)); outs.append(o)
bpy.ops.object.select_all(action='DESELECT')
for o in outs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=f'{OUT}/WakeTvs.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=True, use_tspace=False)

if os.environ.get("SO_TV"): sys.exit()
# ---------------- o pentagrama: 6,8 m de lado,  4096 px (o que demora: ~4 min; SO_TV=1 pula)
N = int(os.environ.get("PX", 4096)); L = 6.8; rs = np.random.default_rng(66); ax = ((np.arange(N) + .5) / N - .5) * L; X, Y = np.meshgrid(ax.astype(np.float32), ax[::-1].astype(np.float32))
T = rs.random((512, 512)).astype(np.float32)
def vn(u, v, s=0):
    iu, iv = np.floor(u).astype(int), np.floor(v).astype(int); fu, fv = u - iu, v - iv; fu = fu * fu * (3 - 2 * fu); fv = fv * fv * (3 - 2 * fv); g = lambda a, b: T[(b + s * 37) % 512, (a + s * 91) % 512]
    return (g(iu, iv) * (1 - fu) + g(iu + 1, iv) * fu) * (1 - fv) + (g(iu, iv + 1) * (1 - fu) + g(iu + 1, iv + 1) * fu) * fv
def fb(u, v, s=0, o=4): return sum(vn(u * 2 ** k, v * 2 ** k, s + k) * .5 ** (k + 1) for k in range(o)) / (1 - .5 ** o)
H = np.zeros((N, N), np.float32); SM = np.zeros((N, N), np.float32)
def brush(t, s, len_, w, seed, wet=1.0, dab=(1.5, 2.5)):
    """t = metros andados, s = metros para o lado. Pinceladas de ~1,2 m, cada uma com ponta redonda e carregada, que secam em cerdas até a próxima começar por cima."""
    h = H.ravel(); t, s = t.ravel(), s.ravel(); r = np.random.default_rng(seed); t0 = 0.0
    while t0 < len_:
        ln = min(r.uniform(*dab), len_ - t0 + .1); ix = np.nonzero((t > t0 - w * 1.6) & (t < t0 + ln + .18) & (np.abs(s) < w * 2.4))[0]; q = t[ix] - t0; tt = t[ix]; o = r.uniform(-.018, .018); tilt = r.uniform(-.02, .02); g = r.uniform(.86, 1.16)
        z = s[ix] - o - tilt * q + (vn(tt * 1.3, tt * 0 + seed, seed) - .5) * .09 + (fb(tt * 5, tt * 0 + 3, seed + 1, 3) - .5) * .03; ww = w * g * (.80 + .42 * vn(tt * 2.3, tt * 0 + 7, seed + 2)); cap = np.where(q < 0, q / (ww * 1.25), 0); e = np.clip(1 - np.hypot(z / ww, cap), 0, 1)
        ld = np.clip(1 - q / (ln * 1.06), 0, 1); hair = vn(z * 150, q * 1.1, seed + 3) * .6 + vn(z * 430, q * 2.2, seed + 4) * .4; k = np.clip((ld * 1.0 + e * .45 - .22 + .22 * np.exp(-(q / .13) ** 2) + (fb(tt * 9, z * 9, seed + 5) - .5) * .55) * wet, 0, 1.3)
        ink = np.clip((k - hair * .95 + .22) * 4, 0, 1) * np.clip(e * 9 - fb(tt * 34, z * 34, seed + 6) * 2.2, 0, 1); h[ix] = np.maximum(h[ix], ink * (.30 + .70 * np.clip(k, 0, 1))); t0 += ln * r.uniform(.80, .93)
R0 = 2.62; P = [(R0 * math.sin(math.radians(72 * i + 180)), R0 * math.cos(math.radians(72 * i + 180))) for i in range(5)]
for i in range(5):
    a, b = np.array(P[i * 2 % 5]), np.array(P[(i * 2 + 2) % 5]); d = b - a; l = np.hypot(*d); d /= l; a = a - d * .10; brush((X - a[0]) * d[0] + (Y - a[1]) * d[1], -(X - a[0]) * d[1] + (Y - a[1]) * d[0], l + .22, .085 + .015 * (i % 3), i * 3 + 1, 1.05)
ang = (np.arctan2(X, Y) + math.pi); rad = np.hypot(X, Y); brush(ang * 2.78, rad - 2.78 - .03 * np.sin(ang * 3 + 1), 2.78 * 2 * math.pi + .1, .10, 31, 1.0)
def pool(x, y, r, seed, sx=1.0, rot=0.0, k=1.0):
    global H
    m = r * 2.2 * max(1, sx); i0, i1 = [int(np.clip((x + q * m) / L + .5, 0, 1) * N) for q in (-1, 1)]; j0, j1 = [int(np.clip(.5 - (y + q * m) / L, 0, 1) * N) for q in (1, -1)]
    if i1 - i0 < 2 or j1 - j0 < 2: return
    xx, yy = X[j0:j1, i0:i1] - x, Y[j0:j1, i0:i1] - y; c, s = math.cos(rot), math.sin(rot); u, v = (xx * c + yy * s) / sx, -xx * s + yy * c; q = np.hypot(u, v) / r; q = q + ((fb(xx * 5 + seed, yy * 5 + 9, seed, 4) - .5) * 1.5 + (fb(xx * 26 + 3, yy * 26 + seed, seed + 7, 3) - .5) * .35) * min(1, r * 9); H[j0:j1, i0:i1] = np.maximum(H[j0:j1, i0:i1], np.clip((1 - q) * r * 60, 0, 1) * (.75 + .25 * np.clip((1 - q) * 3, 0, 1)) * k)
for i, (x, y) in enumerate(P): pool(x * 1.01, y * 1.01, .13 + .05 * rs.random(), i + 40)
pool(.05, -.02, .34, 51); pool(-.24, .16, .15, 52); pool(.31, -.22, .10, 53)
for i in range(420):   # respingos: a maioria perto dos traços, esticados para fora
    g = rs.random(); r = 2.78 + rs.normal(0, .30) if g < .55 else rs.random() ** .5 * 2.9; t = rs.random() * 6.283; pool(r * math.sin(t), r * math.cos(t), .004 + .020 * rs.random() ** 3.2, i % 60, 1 + 1.6 * rs.random() ** 3, math.pi / 2 - t)
# alguém foi arrastado do centro para o fundo da sala: duas faixas largas, quase secas
keep_ = H.copy(); H[:] = 0
for o_, sd in ((-.13, 71), (.15, 73)): brush(Y - .1, X - o_ - .10 * np.sin(Y * 1.1), 3.4, .13, sd, .60, (4, 5))
H = np.maximum(keep_, H * np.clip((3.32 - Y - .35 * vn(X * 22, X * 0 + 2, 77)) / .9, 0, 1).astype(np.float32))
A = np.clip(H * 2.4, 0, 1); thick = np.clip(H + (fb(X * 14 + 50, Y * 14 + 50, 9) - .5) * .5 * (H > 0), 0, 1); old = fb(X * 1.1 + 20, Y * 1.1 + 20, 17); wetk = np.clip(thick * 1.25 - old * .55, 0, 1)[..., None]
dry, fresh, edge = np.array([.110, .011, .008]), np.array([.285, .004, .005]), np.array([.040, .006, .005]); rgb = dry * (1 - wetk) + fresh * wetk; rim = np.clip(1 - np.abs(A - .55) * 3, 0, 1)[..., None]; rgb = rgb * (1 - rim * .5) + edge * rim * .5; rgb = rgb * (.82 + .36 * fb(X * 60 + 80, Y * 60 + 80, 23)[..., None])
out = np.zeros((N, N, 4), np.float32); lin = np.clip(rgb, 0, 1); out[..., :3] = lin ** (1 / 1.25); out[..., 3] = A; save('WakePentagram_Base', out)
hh = thick * A; gx = np.gradient(hh, axis=1) * 2.6; gy = -np.gradient(hh, axis=0) * 2.6; n = np.dstack([-gx, -gy, np.ones_like(gx)]); n /= np.linalg.norm(n, axis=2, keepdims=True); save('WakePentagram_Normal', n[::2, ::2] * .5 + .5, False)
mk = np.zeros((N // 2, N // 2, 4), np.float32); mk[..., 1] = 1; mk[..., 3] = (.34 + .58 * wetk[..., 0])[::2, ::2]; save('WakePentagram_Mask', mk, False); print('sangue cobre %.1f%%' % (A.mean() * 100)); print('PRONTO')
