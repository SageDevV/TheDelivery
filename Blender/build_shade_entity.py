"""A ENTIDADE DAS SOMBRAS (pesadelo): corpo do LeninCharred deformado até outro ser - mais alto, braços e dedos longos,
sem rosto nenhum (cabeça lisa) - com captura de movimento já existente no projeto (só rotações).
Uso: blender -b -P build_shade_entity.py -- <raiz do projeto> <fbx de saída> [pasta de prévias]"""
import mathutils.bvhtree
import bpy, sys, math
from mathutils import Vector, Matrix, Quaternion
a = sys.argv[sys.argv.index('--') + 1:]; ROOT, OUT = a[0], a[1]; PREV = a[2] if len(a) > 2 else None; import os
M = ROOT + '/Assets/_Project/Models/'
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.fps = 30
def imp(p):
    old = set(bpy.data.objects); acts = set(bpy.data.actions); bpy.ops.import_scene.fbx(filepath=p); new = [o for o in bpy.data.objects if o not in old]
    return next(o for o in new if o.type == 'ARMATURE'), [o for o in new if o.type == 'MESH'], [x for x in bpy.data.actions if x not in acts]
arm, ms, _ = imp(M + 'Act7/LeninCharred/LeninCharred.fbx'); me = ms[0]; arm.animation_data_clear()
for o in list(sc.objects):
    o.select_set(o in (arm, me))
bpy.context.view_layer.objects.active = arm
for pb in arm.pose.bones: pb.matrix_basis = Matrix()
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me.matrix_world = Matrix(); mesh = me.data
lo = min(v.co.z for v in mesh.vertices); hi = max(v.co.z for v in mesh.vertices); print('altura', hi - lo)
B = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.data.bones}
for n in ('Hips', 'Spine', 'neck', 'Head', 'head_end', 'headfront', 'LeftArm', 'LeftForeArm', 'LeftHand'): print(n, [round(c, 3) for c in B[n][0]])
hipz, neckz, headz = B['Hips'][0].z, B['neck'][0].z, B['Head'][0].z; armx, handx = abs(B['LeftArm'][0].x), abs(B['LeftHand'][0].x)

# ---- malha mais densa e lisa
bpy.context.view_layer.objects.active = me
mod = me.modifiers.new('weld', 'WELD'); mod.merge_threshold = 0.0004; bpy.ops.object.modifier_move_to_index(modifier='weld', index=0); bpy.ops.object.modifier_apply(modifier='weld')
mod = me.modifiers.new('sub', 'SUBSURF'); mod.levels = 1; mod.boundary_smooth = 'PRESERVE_CORNERS'; bpy.ops.object.modifier_move_to_index(modifier='sub', index=0); bpy.ops.object.modifier_apply(modifier='sub'); mesh = me.data
for p in mesh.polygons: p.use_smooth = True
print('triângulos', sum(len(p.vertices) - 2 for p in mesh.polygons))

# ---- ossos novos: 3 por dedo (garras que abrem e fecham) e 7 tiras no casaco (física no jogo). No espaço de repouso original
def ss(e0, e1, x):
    t = max(0, min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)
import bmesh
bm = bmesh.new(); bm.from_mesh(mesh); bm.verts.ensure_lookup_table(); comp = {}; comps = []
for v in bm.verts:
    if v.index in comp: continue
    st = [v]; comp[v.index] = len(comps); c = []
    while st:
        q = st.pop(); c.append(q.index)
        for e in q.link_edges:
            o = e.other_vert(q)
            if o.index not in comp: comp[o.index] = len(comps); st.append(o)
    comps.append(c)
bm.free(); comps = [c for c in comps if len(c) > 1000 and min(mesh.vertices[i].co.z for i in c) > 0.5]; coat = set(max(comps, key=len)); print('casaco', len(coat), 'vértices')
HB = {sd: B[('Left' if sd > 0 else 'Right') + 'Hand'][0] for sd in (1, -1)}
FING = {'Thumb': [(.045, -.095, -.012), (.078, -.113, -.016), (.100, -.123, -.020), (.128, -.133, -.024)], 'Index': [(.100, -.088, .018), (.140, -.087, .012), (.168, -.096, .004), (.196, -.106, -.004)], 'Middle': [(.104, -.058, .016), (.142, -.057, .016), (.172, -.060, .010), (.206, -.069, -.007)], 'Ring': [(.104, -.029, .004), (.142, -.028, .009), (.172, -.028, .000), (.204, -.031, -.016)], 'Pinky': [(.100, -.001, .002), (.136, .002, -.008), (.160, .005, -.022), (.186, .009, -.028)]}
def fpt(sd, p): return Vector((HB[sd].x + sd * p[0], -0.0 + p[1], HB[sd].z + p[2]))
back = [(-132, 'A'), (-92, 'B'), (-46, 'C'), (0, 'D'), (46, 'E'), (92, 'F'), (132, 'G')]; HEM = [1.06, 0.90, 0.75, 0.60]; CH = {}
cv = [mesh.vertices[i] for i in coat if mesh.vertices[i].co.z < 1.12]; angof = lambda c: math.degrees(math.atan2(c.x, c.y + 0.02))
for an, n in back:
    pts = []
    for z in HEM:
        q = [v.co for v in cv if abs(v.co.z - z) < 0.06 and abs((angof(v.co) - an + 180) % 360 - 180) < 26]
        if not q: break
        pts.append(sum(q, Vector()) / len(q))
    if len(pts) >= 3: CH[n] = (an, pts)
    print('tira', n, len(pts))
CH = {}   # sem casaco, sem tiras
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
def nb(name, h, t, par):
    b = eb.new(name); b.head = h; b.tail = t; b.parent = eb[par]; b.use_connect = False; B[name] = (Vector(h), Vector(t))
for sd, side in ((1, 'Left'), (-1, 'Right')):
    for fn, pp in FING.items():
        P = [fpt(sd, p) for p in pp]
        for k in range(3): nb(f'{side}{fn}{k + 1}', P[k], P[k + 1], side + 'Hand' if k == 0 else f'{side}{fn}{k}')
for n, (an, pts) in CH.items():
    for k in range(len(pts) - 1): nb(f'Coat{n}{k + 1}', pts[k], pts[k + 1], 'Hips' if k == 0 else f'Coat{n}{k}')
bpy.ops.object.mode_set(mode='OBJECT'); VG = {b.name: (me.vertex_groups.get(b.name) or me.vertex_groups.new(name=b.name)) for b in arm.data.bones}; gname = {g.index: g.name for g in me.vertex_groups}
def seg(p, a, b):
    ab = b - a; t = max(0, min(1, (p - a).dot(ab) / ab.length_squared)); return (p - (a + ab * t)).length, t
def setw(v, w):
    for g in [g.group for g in v.groups]: me.vertex_groups[g].remove([v.index])
    s = sum(w.values()) or 1
    for n, x in sorted(w.items(), key=lambda q: -q[1])[:4]:
        if x / s > 0.004: VG[n].add([v.index], x / s, 'REPLACE')
nf = 0
for v in mesh.vertices:
    c = v.co; sd = 1 if c.x > 0 else -1; e = abs(c.x) - abs(HB[sd].x)
    if e > 0.03 and v.index not in coat:
        side = 'Left' if sd > 0 else 'Right'; best = None
        for fn, pp in FING.items():
            P = [fpt(sd, p) for p in pp]; ds = [seg(c, P[k], P[k + 1]) for k in range(3)]; d = min(x[0] for x in ds)
            if best is None or d < best[0]: best = (d, fn, P)
        d, fn, P = best; ax = [abs(p.x) - abs(HB[sd].x) for p in P]; th = fn == 'Thumb'; m = .006 if th else .009
        if th and c.y > -0.088: continue
        k0 = ss(ax[0] - m, ax[0] + m, e); k1 = ss(ax[1] - m, ax[1] + m, e); k2 = ss(ax[2] - m, ax[2] + m, e)
        if k0 <= 0: continue
        setw(v, {side + 'Hand': 1 - k0, f'{side}{fn}1': k0 * (1 - k1), f'{side}{fn}2': k0 * k1 * (1 - k2), f'{side}{fn}3': k0 * k1 * k2}); nf += 1
    elif v.index in coat and c.z < 1.10 and CH:
        old = {gname[g.group]: g.weight for g in v.groups}; so = sum(old.values()) or 1; k = ss(1.10, 0.98, c.z); an = angof(c); near = sorted(CH.items(), key=lambda q: abs(q[1][0] - an))[:2]; d0, d1 = [abs(q[1][0] - an) for q in near]; a0 = d1 / max(d0 + d1, 1e-3) if abs(near[0][1][0] - near[1][1][0]) >= max(d0, d1) else 1.0; w = {n: x / so * (1 - k) for n, x in old.items()}
        for (n, (ca, pts)), aw in zip(near, (a0, 1 - a0)):
            L = len(pts) - 1; ks = [1.0] + [ss(pts[j].z + .05, pts[j].z - .05, c.z) for j in range(1, L)] + [0.0]
            for j in range(L): w[f'Coat{n}{j + 1}'] = w.get(f'Coat{n}{j + 1}', 0) + k * aw * (ks[j] - (ks[j + 1] if j + 1 < L else 0))
        setw(v, {n: max(0, x) for n, x in w.items()})
print('dedos', nf, 'vértices')

H0 = [v for v in mesh.vertices if v.co.z > headz and abs(v.co.x) < 0.12]
front = min(v.co.y for v in H0); print("frente da cabeça", front, "cabeça", headz, hi)

# ---- proporções: tudo o que muda a malha muda os ossos do mesmo jeito
def f(p):
    x, y, z = p; s = 1 if x >= 0 else -1; ax = abs(x)
    if ax > armx:
        r = min(ax, handx) - armx; e = max(0, ax - handx); knuck = max(0, e - 0.075)
        ax = armx + r * 1.16 + e + knuck * 1.18
    if z < hipz: nz = hipz * 1.13 - (hipz - z) * 1.13
    else: nz = hipz * 1.13 + (z - hipz) * 1.06
    if z > neckz: nz += 0.030 * ss(neckz, headz + 0.02, z)
    if z > headz + 0.02 and ax < 0.2: pass
    if hipz < z < neckz and ax < armx: ax *= 1 - 0.10 * ss(neckz - 0.05, hipz + 0.15, z)   # cintura
    return Vector((s * ax, y, nz))
for v in mesh.vertices: v.co = f(v.co)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
for b in arm.data.edit_bones: b.use_connect = False
for b in arm.data.edit_bones:
    h, t = B[b.name]; roll = b.matrix.copy(); nh, nt = f(h), f(t); d = (t - h).normalized(); b.head = nh; b.tail = nh + d * max(0.02, (nt - nh).length); m = roll.copy(); m.translation = nh; b.matrix = m
bpy.ops.object.mode_set(mode='OBJECT')

# ---- gente, mas sem rosto (pedido de 2026-12-24): a cabeça é um ovo liso, sem olhos, nariz, boca ou orelhas; o corpo é humano, só um pouco comprido demais
hz2 = arm.data.bones['Head'].head_local.z; top = max(v.co.z for v in mesh.vertices); hx = arm.data.bones['Head'].head_local.x
C = Vector((hx, front + 0.098, hz2 + 0.112)); print('novo: cabeça', hz2, 'topo', top, 'centro', C)
def egg(d):
    a = .076 * (1 - .20 * max(0, -d.z)); b = .096 * (1 - .10 * max(0, -d.z)); return 1 / math.sqrt((d.x / a) ** 2 + (d.y / b) ** 2 + (d.z / .128) ** 2)
for v in mesh.vertices:
    p = v.co
    if v.index in coat or abs(p.x - hx) > .16: continue
    k = max(ss(hz2 - .015, hz2 + .045, p.z), ss(front + .085, front + .055, p.y) * ss(hz2 - .14, hz2 - .10, p.z))   # o queixo antigo entra no ovo
    if k > 0: d = p - C; d = d.normalized() if d.length > 1e-5 else Vector((0, 0, 1)); v.co = p.lerp(C + d * egg(d), k)
# sem casaco (a silhueta é a do corpo): o que ele escondia aberto - costas, avesso das mangas - é fechado, e o degrau do ombro, alisado
bmc = bmesh.new(); bmc.from_mesh(mesh); bmc.verts.ensure_lookup_table(); bmesh.ops.delete(bmc, geom=[bmc.verts[i] for i in coat], context='VERTS'); coat = set()
for _ in range(2):
    fill = bmesh.ops.holes_fill(bmc, edges=[e for e in bmc.edges if e.is_boundary], sides=0)['faces']; bmesh.ops.triangulate(bmc, faces=fill)
arms = [v for v in bmc.verts if .15 < abs(v.co.x - hx) < .56 and v.co.z > 1.2]
for _ in range(12): bmesh.ops.smooth_vert(bmc, verts=arms, factor=.5, use_axis_x=False, use_axis_y=True, use_axis_z=True)
for v in arms:   # o que o alisamento comeu do braço volta: músculo até o cotovelo
    ax = abs(v.co.x); sn = "Left" if v.co.x > 0 else "Right"; q0, q1, q2 = [arm.data.bones[sn + n].head_local for n in ("Arm", "ForeArm", "Hand")]
    if ax > abs(q0.x): a0, a1 = (q0, q1) if ax < abs(q1.x) else (q1, q2); c = a0.lerp(a1, (ax - abs(a0.x)) / (abs(a1.x) - abs(a0.x))); g = 1 + .42 * ss(abs(q0.x), abs(q0.x) + .07, ax) * ss(.56, .40, ax); v.co.y = c.y + (v.co.y - c.y) * g; v.co.z = c.z + (v.co.z - c.z) * g
# mãos e braços passam a um palmo da câmera: mais malha ali, arredondada, para a silhueta não mostrar retas
near_ = [f for f in bmc.faces if all(abs(v.co.x - hx) > .17 and v.co.z > 1.1 for v in f.verts)]; print('mãos e braços:', len(near_), 'faces')
bmesh.ops.subdivide_edges(bmc, edges=list({e for f in near_ for e in f.edges}), cuts=1, smooth=1.0, use_grid_fill=True); bmc.verts.ensure_lookup_table()
hands = [v for v in bmc.verts if abs(v.co.x - hx) > .17 and v.co.z > 1.1]; bmesh.ops.smooth_vert(bmc, verts=hands, factor=.35, use_axis_x=True, use_axis_y=True, use_axis_z=True); bmesh.ops.triangulate(bmc, faces=[f for f in bmc.faces if len(f.verts) > 4])
print('fechado:', len(fill), 'faces; bordas abertas', sum(e.is_boundary for e in bmc.edges)); bmc.to_mesh(mesh); bmc.free()
# a pele entre os dedos era de um dedo só e esticava em ponta quando a mão abria: os pesos das mãos correm pela malha até virarem transição
import numpy as np
wx = abs(arm.data.bones['LeftHand'].head_local.x) - .03; reg = [v.index for v in mesh.vertices if abs(v.co.x) > wx and v.co.z > 1.1]; pos = {i: k for k, i in enumerate(reg)}; gs = sorted({g.group for i in reg for g in mesh.vertices[i].groups}); gp = {g: k for k, g in enumerate(gs)}
wm = np.zeros((len(reg), len(gs)))
for k, i in enumerate(reg):
    for g in mesh.vertices[i].groups: wm[k, gp[g.group]] = g.weight
ed = np.array([(pos[e.vertices[0]], pos[e.vertices[1]]) for e in mesh.edges if e.vertices[0] in pos and e.vertices[1] in pos]); deg = np.bincount(ed.ravel(), minlength=len(reg)).clip(1)[:, None]
move = np.array([ss(wx, wx + .05, abs(mesh.vertices[i].co.x)) for i in reg])[:, None]
for _ in range(26): s = np.zeros_like(wm); np.add.at(s, ed[:, 0], wm[ed[:, 1]]); np.add.at(s, ed[:, 1], wm[ed[:, 0]]); wm += (s / deg - wm) * .5 * move
top4 = np.sort(wm, axis=1)[:, -4][:, None]; wm = np.where(wm >= np.maximum(top4, 1e-3), wm, 0); wm /= wm.sum(1, keepdims=True).clip(1e-6); print('pesos das mãos:', len(reg), 'vértices,', len(gs), 'ossos')
for k, i in enumerate(reg):
    for g in [g.group for g in mesh.vertices[i].groups]: me.vertex_groups[g].remove([i])
    for j in np.nonzero(wm[k])[0]: me.vertex_groups[gs[j]].add([i], float(wm[k, j]), 'REPLACE')
for p in mesh.polygons: p.use_smooth = True
mesh.update(); col = mesh.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
for v in mesh.vertices:
    z = v.co.z; col.data[v.index].color = (ss(0.30, 0.0, z), ss(hz2 - .16, hz2 - .12, z) * ss(.20, .15, abs(v.co.x - hx)), ss(1.0, .5, z), 1 - .88 * ss(abs(arm.data.bones["LeftForeArm"].head_local.x) * .8, abs(arm.data.bones["LeftHand"].head_local.x), abs(v.co.x)))   # A = quanta fumaça a borda solta: os dedos ficam nítidos

# ---- movimento: rotações locais das capturas
rest = {b.name: b.matrix_local.to_3x3() for b in arm.data.bones}
def bake(name, src, action, f0, f1, step=1.0, fix=None, hipscale=1.13):
    sa = src; sa.animation_data.action = action
    try:
        if action.slots: sa.animation_data.action_slot = action.slots[0]
    except Exception as e: print('slot', e)
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act; n = 0; x = f0; hb = None
    order = [b.name for b in arm.data.bones]; srest = {b.name: (sa.matrix_world @ b.matrix_local).to_3x3().normalized() for b in sa.data.bones}
    while x <= f1 + 1e-4:
        sc.frame_set(int(x), subframe=x - int(x)); dg = bpy.context.evaluated_depsgraph_get(); W = {pb.name: (sa.matrix_world @ pb.matrix) for pb in sa.evaluated_get(dg).pose.bones}
        want = {}
        for b in order: want[b] = (W[b].to_3x3().normalized() @ srest[b].inverted()) @ rest[b].normalized() if b in W else want[arm.data.bones[b].parent.name] @ (rest[arm.data.bones[b].parent.name].normalized().inverted() @ rest[b].normalized())   # delta em espaço do mundo
        if fix: fix(n, want)
        for b in order:
            pb = arm.pose.bones[b]; par = arm.data.bones[b].parent; pb.rotation_mode = 'QUATERNION'
            if par: loc = (rest[par.name].inverted() @ rest[b]).inverted() @ (want[par.name].inverted() @ want[b])
            else: loc = rest[b].inverted() @ want[b]
            pb.rotation_quaternion = loc.to_quaternion(); pb.keyframe_insert('rotation_quaternion', frame=n)
        hp = W['Hips'].translation; hb = hb or hp.copy(); d = Vector((0, 0, hp.z * hipscale - arm.data.bones['Hips'].head_local.z)); pb = arm.pose.bones['Hips']; pb.location = rest['Hips'].inverted() @ d; pb.keyframe_insert('location', frame=n); n += 1; x += step
    act.use_fake_user = True; print('CLIPE', name, n, 'quadros'); return act
def turn(want, names, axis, deg):
    q = Matrix.Rotation(math.radians(deg), 3, axis)
    for n in names: want[n] = q @ want[n]
src, sm = None, []
srun, rm, ra = imp(M + 'Stalker/Stalker_Run.fbx')
clips = {}
clips["Run"] = bake('Run', srun, ra[0], 1, 20)
# ==== atuação própria. Alvos de mãos e pés com cinemática inversa (apoio de verdade), corpo por ângulos, dedos por curvatura. x = lado esquerdo, -y = frente, z = cima; tempo em segundos
J0 = {b.name: b.head_local.copy() for b in arm.data.bones}; PAR = {b.name: (b.parent.name if b.parent else None) for b in arm.data.bones}; ORD = [b.name for b in arm.data.bones]; R0 = {b: rest[b].normalized() for b in ORD}
Rx = lambda d: Matrix.Rotation(math.radians(d), 3, 'X'); Ry = lambda d: Matrix.Rotation(math.radians(d), 3, 'Y'); Rz = lambda d: Matrix.Rotation(math.radians(d), 3, 'Z')
def frame3(d, p):
    y = Vector(d).normalized(); z = Vector(p); z = z - y * z.dot(y)
    if z.length < 1e-5: z = y.orthogonal()
    z.normalize(); return Matrix((y.cross(z), y, z)).transposed()
BASE = dict(hip=(0, 0, 1.13), hrot=(0, 0, 0), spine=(0, 0, 0), head=(0, 0, 0), neck=(.5,), shrug=(0, 0), lh=(.30, -.05, .95), rh=(.30, -.05, .95), hs=(0,), lel=(.4, 1, -.2), rel=(.4, 1, -.2), lhd=(.1, -.2, -1), rhd=(.1, -.2, -1), lpa=(-1, 0, 0), rpa=(-1, 0, 0), lcu=(5, 18, 14, 0), rcu=(5, 18, 14, 0), lf=(.12, 0, .10), rf=(.12, .02, .10), lkn=(.15, -1, 0), rkn=(.15, -1, 0), lfo=(0,), rfo=(0,), shake=(0, 0, 0))
# hip pos | hrot = inclina p/ frente, tomba, gira | spine idem (total das 3) | head = absoluto (inclina, tomba, gira) | lh/rh = punho (x sempre p/ fora) | hs = 1: mãos medidas a partir da cabeça | lel = p/ onde aponta o cotovelo | lhd/lpa = direção dos dedos/palma | lcu = base, meio, ponta, abre | lf = tornozelo | shake = tremor cabeça, mãos, dedos
def K(prev=None, **k):
    o = dict(prev or BASE)
    for n, v in k.items():
        if n in ('h', 'el', 'hd', 'pa', 'cu', 'f', 'kn', 'fo'): o['l' + n] = v; o['r' + n] = v
        else: o[n] = v if isinstance(v, tuple) else (v,)
    return o
LAG = dict(spine=.012, head=.022, lcu=.030, rcu=.036, lhd=.016, rhd=.020, shrug=.01)
def curve(keys, ch, t):
    ks = sorted(keys); val = lambda i: keys[ks[i]][ch]
    if t <= ks[0]: return val(0)
    if t >= ks[-1]: return val(-1)
    i = next(j for j in range(len(ks) - 1) if ks[j] <= t < ks[j + 1]); t0, t1 = ks[i], ks[i + 1]; h = t1 - t0; u = (t - t0) / h; a, b = val(i), val(i + 1); out = []
    for c in range(len(a)):
        def tan(j):
            if j <= 0 or j >= len(ks) - 1: return 0.0
            p, q, r = val(j - 1)[c], val(j)[c], val(j + 1)[c]; d0 = (q - p) / (ks[j] - ks[j - 1]); d1 = (r - q) / (ks[j + 1] - ks[j])
            return 0.0 if d0 * d1 <= 0 else 2 * d0 * d1 / (d0 + d1)     # monótona: sem deslize fantasma nas pausas; o excesso é desenhado nas chaves
        m0, m1 = tan(i) * h, tan(i + 1) * h; u2, u3 = u * u, u * u * u; out.append((2 * u3 - 3 * u2 + 1) * a[c] + (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) * b[c] + (u3 - u2) * m1)
    return tuple(out)
def ik(S, T, a, b, pole):
    d = T - S; L = min(max(d.length, abs(a - b) + 1e-3), (a + b) * 0.998); u = d.normalized(); T = S + u * L; ca = (a * a + L * L - b * b) / (2 * a * L); p = pole - u * pole.dot(u); p = p.normalized() if p.length > 1e-4 else u.orthogonal().normalized(); return S + u * a * ca + p * a * math.sqrt(max(0, 1 - ca * ca)), T, p
def lerpR(a, b, k): return a.to_quaternion().slerp(b.to_quaternion(), k).to_matrix()
def solve(k, t):
    n = lambda f, s: math.sin(t * f * 6.283 + s) * .6 + math.sin(t * f * 6.283 * 1.73 + s * 2.1) * .4; sh = k['shake']; D, P = {}, {}
    def put(b, d): D[b] = d; p = PAR[b]; P[b] = (P[p] + D[p] @ (J0[b] - J0[p])) if p else Vector(k['hip'])
    E = lambda e: Rz(e[2]) @ Ry(e[1]) @ Rx(e[0]); put('Hips', E(k['hrot'])); s = k['spine']
    for i, b in enumerate(('Spine02', 'Spine01', 'Spine')): w = (.28, .62, 1.0)[i]; put(b, D['Hips'] @ E((s[0] * w, s[1] * w, s[2] * w)))
    H = E((k['head'][0] + sh[0] * n(9, 1), k['head'][1] + sh[0] * n(11, 4) * 1.3, k['head'][2] + sh[0] * n(8, 2))); put('neck', lerpR(D['Spine'], H, k['neck'][0])); put('Head', H)
    for b in ('head_end', 'headfront'): put(b, H)
    for sd, sn, c in ((1, 'Left', 'l'), (-1, 'Right', 'r')):
        m = lambda v: Vector((v[0] * sd, v[1], v[2])); hs = k['hs'][0]; T = m(k[c + 'h']); T = T.lerp(P['Head'] + T, hs) if hs else T; T += Vector((n(13, 1 + sd), n(12, 2 + sd), n(14, 3 + sd))) * sh[1] * .01
        A, F, W = sn + 'Arm', sn + 'ForeArm', sn + 'Hand'; put(sn + 'Shoulder', D['Spine'] @ Ry(-sd * k['shrug'][0]) @ Rz(-sd * k['shrug'][1])); S0 = P[sn + 'Shoulder'] + D[sn + 'Shoulder'] @ (J0[A] - J0[sn + 'Shoulder'])
        a, b = (J0[F] - J0[A]).length, (J0[W] - J0[F]).length; El, T, p = ik(S0, T, a, b, m(k[c + 'el'])); nr = (J0[F] - J0[A]).normalized().cross(Vector((0, 1, 0)))
        for bn, q0, q1 in ((A, S0, El), (F, El, T)):
            u = q1 - q0; r0 = (J0[F] - J0[A]) if bn == A else (J0[W] - J0[F]); put(bn, frame3(u, (El - S0).normalized().cross(p)) @ frame3(r0, nr).inverted())
        hd = frame3(m(k[c + 'hd']), m(k[c + 'pa'])) @ frame3((sd, 0, 0), (0, 0, -1)).inverted()
        rel = (D[F].inverted() @ hd).to_quaternion(); ax = (J0[W] - J0[F]).normalized(); tw = 2 * math.atan2(Vector((rel.x, rel.y, rel.z)).dot(ax), rel.w); tw = (tw + math.pi) % (2 * math.pi) - math.pi; D[F] = D[F] @ Matrix.Rotation(tw * .55, 3, ax); put(W, hd)
        cu = k[c + 'cu']
        for i, fn in enumerate(('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')):
            z = sh[2] * n(7 + i * 1.3, i * 1.9 + sd); g = (1.6, .9, 1.0, 1.05, 1.15)[i]; sp = cu[3] * (1.4, .8, .1, -.6, -1.3)[i]; th = i == 0
            d1 = D[W] @ Rz(-sd * sp) @ Ry(sd * (cu[0] * (.4 if th else g) + z)); put(f'{sn}{fn}1', d1); d2 = d1 @ Ry(sd * (cu[1] * (.6 if th else 1) + z)); put(f'{sn}{fn}2', d2); put(f'{sn}{fn}3', d2 @ Ry(sd * (cu[2] * (.7 if th else 1) + z)))
        U, L_, Fo = sn + 'UpLeg', sn + 'Leg', sn + 'Foot'; S1 = P['Hips'] + D['Hips'] @ (J0[U] - J0['Hips']); a, b = (J0[L_] - J0[U]).length, (J0[Fo] - J0[L_]).length; Kn, T, p = ik(S1, m(k[c + 'f']), a, b, m(k[c + 'kn'])); nr = (J0[Fo] - J0[U]).normalized().cross(Vector((0, -1, 0)))
        put(U, frame3(Kn - S1, (T - S1).normalized().cross(p)) @ frame3(J0[L_] - J0[U], nr).inverted()); put(L_, frame3(T - Kn, (T - S1).normalized().cross(p)) @ frame3(J0[Fo] - J0[L_], nr).inverted())
        yaw = math.degrees(math.atan2(p.x, -p.y)) * .7 if abs(p.y) + abs(p.x) > .1 else 0; put(Fo, Rz(yaw) @ Rx(k[c + 'fo'][0])); put(sn + 'ToeBase', Rz(yaw) @ Rx(k[c + 'fo'][0] * (.2 if k[c + 'fo'][0] > 0 else 1)))
    for b in ORD:
        if b not in D: put(b, D[PAR[b]])
    return D, P
FPS2 = 60
def play(name, keys, length):
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act
    for i in range(int(round(length * FPS2)) + 1):
        t = i / FPS2; D, P = solve({c: curve(keys, c, t - LAG.get(c, 0)) for c in BASE}, t); fr = i * 30 / FPS2
        for b in ORD:
            pb = arm.pose.bones[b]; par = PAR[b]; w = D[b] @ R0[b]; pb.rotation_mode = 'QUATERNION'; loc = (rest[par].inverted() @ rest[b]).inverted() @ ((D[par] @ R0[par]).inverted() @ w) if par else rest[b].inverted() @ w; q = loc.to_quaternion()
            if i and q.dot(pb.rotation_quaternion) < 0: q.negate()
            pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=fr)
        pb = arm.pose.bones['Hips']; pb.location = rest['Hips'].inverted() @ (Vector(k0(keys, t)) - J0['Hips']); pb.keyframe_insert('location', frame=fr)
    act.use_fake_user = True; print('CLIPE', name, '%.2fs' % length, 'cabeça no fim', [round(c, 2) for c in P['Head']]); return act
def k0(keys, t): return curve(keys, 'hip', t)

MOURN = bool(os.environ.get("MOURN"))
if MOURN: exec(open(ROOT + "/Blender/build_shade_mourner.py", encoding="utf-8").read())
# ---- 1a. "Rise": caída para um lado, como pendurada; a cabeça sobe em três estalos e o corpo dá o primeiro passo, que o clarão corta
r0 = K(hip=(.03, .03, 1.03), hrot=(6, 5, 0), spine=(34, -16, 12), head=(62, -30, 10), neck=.55, lh=(.30, -.16, .72), rh=(.20, -.30, .60), el=(.5, 1, .2), hd=(.05, -.1, -1), pa=(-1, .3, 0), cu=(8, 24, 20, 2), lf=(.13, .06, .10), rf=(.10, -.08, .10), kn=(.05, -1, 0), shake=(.5, .3, 2))
r1 = K(r0, hip=(.035, .03, 1.015), spine=(37, -18, 13), head=(65, -33, 11))
c1 = K(r1, hip=(.02, .03, 1.03), spine=(27, -8, 6), head=(30, -38, 8), shrug=(10, 0), cu=(-6, 34, 26, 10))
c2 = K(c1, spine=(22, 2, -4), head=(6, -16, 0), rh=(.26, -.22, .66), shrug=(4, 0), shake=(1.5, 1, 5)); c3 = K(c2, spine=(16, 6, -8), head=(-6, 27, -4), shrug=(14, 0), cu=(-16, 48, 40, 16), lh=(.40, -.08, .78), rh=(.36, -.16, .74))
c4 = K(c3, head=(-7, 24, -4), cu=(-18, 52, 44, 18)); st = K(c4, hip=(-.04, -.34, .96), hrot=(16, -6, -10), spine=(26, -8, 14), head=(-4, 18, 0), lf=(.13, .06, .16), lfo=(40,), rf=(.10, -.62, .10), rh=(.42, -.10, .86), lh=(.36, -.52, .92), cu=(-10, 40, 34, 18))
clips['Rise'] = play('Rise', {0: r0, .55: r1, 1.05: r0, 1.12: c1, 1.32: c1, 1.38: c2, 1.56: c2, 1.62: c3, 1.90: c4, 2.16: st, 2.4: st}, 2.4)

# ---- 1b. "Stalk": anda quebrada, corpo torcendo, a cabeça parada no lugar olhando para ela; os braços abrem como se não tivessem fim
s0 = K(hip=(-.05, 0, .98), hrot=(12, -7, -14), spine=(24, 10, 18), head=(-4, 20, 0), neck=.6, lh=(.36, -.40, .84), rh=(.40, .06, .80), lel=(.8, .8, .2), rel=(.8, .8, .2), hd=(.1, -.3, -1), pa=(-1, 0, 0), cu=(-10, 42, 36, 14), lf=(.12, .34, .15), lfo=(38,), rf=(.10, -.28, .10), rkn=(.1, -1, 0), lkn=(-.2, -1, 0), shake=(1.2, 1, 6))
s1 = K(s0, hip=(.05, -.36, .90), hrot=(16, 9, 16), spine=(30, -14, -20), lf=(.15, -.72, .10), lfo=(0,), rf=(.10, -.28, .13), rfo=(24,), lh=(.52, -.62, 1.02), rh=(.50, -.36, .86), lhd=(.4, -.7, -.3), head=(-6, 22, 0)); s1b = K(s1, hip=(.055, -.40, .885), spine=(31, -16, -21))
s2 = K(s1, hip=(-.05, -.86, .93), hrot=(14, -9, -18), spine=(20, 14, 20), rf=(.13, -1.22, .10), rfo=(0,), lf=(.15, -.72, .14), lfo=(28,), lh=(.70, -1.02, 1.42), rh=(.72, -1.10, 1.30), el=(.6, .6, -1), hd=(.45, -.45, .75), pa=(-.2, -1, 0), cu=(-18, 40, 34, 22), head=(-8, -14, 0)); s2b = K(s2, hip=(-.055, -.90, .92), cu=(-22, 50, 44, 24), head=(-8, -19, 0))
s3 = K(s2b, hip=(0, -1.22, .84), hrot=(34, 0, 0), spine=(34, 0, 0), head=(-16, -8, 0), lf=(.15, -1.55, .10), lfo=(0,), lh=(.66, -1.62, 1.36), rh=(.66, -1.62, 1.40), hd=(.1, -.75, .6), cu=(-14, 30, 24, 26))
clips['Stalk'] = play('Stalk', {0: s0, .10: s0, .24: s1, .46: s1b, .60: s2, .86: s2b, 1.02: s3, 1.2: s3}, 1.2)

# ---- bote comum: salto, mãos que batem nas bordas da visão, garras que arrastam, cabeça que se debate, e puxa para dentro
up = K(hip=(0, -.55, .95), hrot=(42, 0, 0), spine=(22, 0, 0), head=(-22, 10, 0), neck=.35, hs=1, lh=(.62, -.30, .18), rh=(.66, -.22, .10), el=(.9, .3, -.6), hd=(.35, -.55, .75), pa=(0, -1, -.1), cu=(-22, 12, 8, 30), lf=(.14, .10, .22), lfo=(50,), rf=(.13, .38, .36), rfo=(70,), shrug=(10, -10), shake=(1, 0, 2))
slam = K(up, hip=(0, -.85, 1.05), hrot=(34, 0, 0), spine=(26, 0, 0), head=(-14, -14, 0), lh=(.43, -.08, .15), rh=(.45, -.05, .11), el=(1, .2, -.9), hd=(-.16, -.45, .88), pa=(-.12, -1, -.25), cu=(-16, 8, 4, 28), lf=(.14, .05, .35), rf=(.13, .30, .45))
hit = K(slam, head=(-20, 8, 5), lh=(.40, -.13, .11), rh=(.42, -.10, .07), cu=(-2, 26, 20, 22), shrug=(16, -6), shake=(3, 1, 4))
t1 = K(hit, head=(-8, -24, -9), spine=(24, 5, 5), lh=(.37, -.16, .07), rh=(.40, -.12, .05), hd=(-.34, -.55, .74), cu=(6, 44, 38, 16), shake=(4, 1.5, 5)); t2 = K(t1, head=(-18, 25, 9), spine=(28, -6, -6), rh=(.36, -.16, .01), lh=(.35, -.17, .03)); t3 = K(t2, head=(-6, -20, -7), spine=(24, 6, 5), lh=(.32, -.16, -.03), rh=(.33, -.15, -.05), hd=(-.50, -.62, .52), cu=(12, 54, 48, 12)); t4 = K(t3, head=(-16, 14, 4), spine=(30, 0, 0), lh=(.30, -.10, -.08), rh=(.31, -.09, -.10)); pull = K(t4, head=(-24, 4, 0), lh=(.42, -.12, -.10), rh=(.42, -.12, -.12), el=(1, .8, -.3), hrot=(44, 0, 0), spine=(34, 0, 0), shake=(1, 0, 2))
def strike(at): return {at + .10: up, at + .20: slam, at + .245: hit, at + .34: t1, at + .43: t2, at + .52: t3, at + .62: t4, at + .76: pull, at + .90: pull}
# na fuga ela não solta: leva a cabeça da Clear até a parede oposta (bate em at+.46) e a esfrega ali, torcendo devagar a cabeça lisa colada ao rosto
w0 = K(t1, head=(4, 20, 6), spine=(34, -4, -8), lh=(.34, -.14, .08), rh=(.30, -.20, .04), shrug=(22, -8), shake=(5, 2, 6))
w1 = K(w0, head=(-10, -10, -4), spine=(28, 4, 4), lh=(.35, -.17, .10), rh=(.37, -.14, .06), hd=(-.30, -.45, .84), cu=(2, 34, 28, 22), shake=(1.5, .6, 5))
w2 = K(w1, head=(-12, -42, -8), lh=(.33, -.20, .13), rh=(.35, -.17, .12), hd=(-.48, -.40, .78), cu=(8, 46, 40, 16), shake=(2, .8, 7)); w3 = K(w2, head=(-14, -52, -9), lh=(.31, -.21, .14), rh=(.33, -.18, .13), cu=(14, 54, 48, 12))
def drag(at): return {at + .10: up, at + .20: slam, at + .245: hit, at + .34: t1, at + .46: w0, at + .58: w1, at + .74: w2, at + 1.10: w3, at + 1.18: t3, at + 1.27: t4, at + 1.40: pull, at + 1.50: pull}

# ---- 1c. "Pounce": de quatro no chão, cotovelos acima das costas, cabeça erguida; encolhe e salta
q0 = K(hip=(0, .10, .66), hrot=(66, 0, 4), spine=(14, 0, -6), head=(-6, 26, 0), neck=.7, lh=(.46, -.62, .09), rh=(.40, -.80, .09), el=(1, .25, 1.1), hd=(.25, -1, -.05), pa=(0, -.05, -1), cu=(-12, 26, 18, 26), lf=(.26, -.02, .13), rf=(.24, .26, .15), fo=(28,), kn=(1, -.9, .5), shrug=(16, 0), shake=(1.4, .3, 5))
q1 = K(q0, hip=(0, .06, .64), head=(-10, -18, 0), spine=(16, 0, 7), rh=(.40, -.80, .09), lh=(.38, -.92, .09)); q2 = K(q1, hip=(0, .20, .50), hrot=(60, 0, 0), spine=(20, 0, 0), head=(-14, -8, 0), kn=(1, -.7, .7), cu=(-4, 40, 30, 24), shrug=(24, 0))
go = K(q2, hip=(0, -.20, .78), hrot=(56, 0, 0), spine=(4, 0, 0), head=(-26, 0, 0), hs=0, lh=(.52, -.92, .55), rh=(.54, -.80, .40), el=(1, .2, .2), hd=(.3, -.8, .3), pa=(0, -.6, -.7), cu=(-20, 10, 6, 30), lfo=(45,), rfo=(55,), kn=(.5, -1, 0))
clips['Pounce'] = play('Pounce', {**{0: q0, .12: q0, .19: q1, .30: q1, .40: q2, .47: go}, **strike(.42)}, 1.32)

def flip(k):
    o = {}
    for n, v in k.items():
        m = {"l": "r", "r": "l"}.get(n[0], n[0]) + n[1:] if n[0] in "lr" else n; o[m] = (-v[0],) + v[1:] if n == "hip" else (v[0], -v[1], -v[2]) if n in ("hrot", "spine", "head") else v
    return o
# ---- 2. "Emerge": dentro da parede; a mão sai primeiro e procura, a cabeça vem torta, o ombro, e o salto
e0 = K(hip=(0, .10, 1.00), hrot=(4, 0, -30), spine=(10, 14, -16), head=(10, 40, 20), neck=.5, lh=(.10, -.30, 1.20), rh=(.30, .05, 1.00), el=(.7, .5, -.8), hd=(.1, -.9, .4), pa=(-.3, -.5, -.8), cu=(10, 40, 30, 6), lf=(.12, -.05, .10), rf=(.12, .25, .12), shake=(1, .5, 6))
e1 = K(e0, hip=(0, -.05, .98), hrot=(10, 6, 24), spine=(16, 12, 20), lh=(.34, -.66, 1.42), lhd=(.5, -.5, .6), lpa=(0, -1, -.4), lcu=(-24, 14, 8, 30), head=(4, 44, 10)); e2 = K(e1, hip=(0, -.22, .94), hrot=(18, 0, -14), spine=(20, -8, -18), rh=(.40, -.62, 1.30), rhd=(.5, -.5, .6), rpa=(0, -1, -.4), rcu=(-20, 30, 24, 28), lcu=(0, 46, 40, 20), head=(-6, -22, 0), rf=(.14, -.28, .10)); e3 = K(e2, hip=(0, -.14, .82), hrot=(28, 0, 0), spine=(24, 0, 0), head=(-12, -14, 0), shrug=(18, 0), cu=(-6, 44, 36, 24))
clips['Emerge'] = play('Emerge', {**{t: flip(k) for t, k in {0: e0, .04: e0, .12: e1, .19: e1, .28: e2, .37: e3}.items()}, **drag(.36)}, 1.86)

# ---- 3. "Loom": depois da queda. De quatro sobre a Clear caída (a câmera fica em LC, no chão, olhando 60° para cima): a cabeça lisa pende, torce aos estalos,
# desce até quase encostar; uma mão vem e os dedos se fecham sobre o rosto dela; recua um nada e cai em cima
LC = Vector((0, -.80, .26)); LA = Vector((0, .5, .866)); at_ = lambda d, x=0, up=0: tuple(LC + LA * d + Vector((x, -.866 * up, .5 * up)))
m0 = K(hip=(.02, .24, .60), hrot=(50, 0, 0), spine=(14, 0, 0), head=(58, 0, 0), neck=.6, lh=(.40, -.84, .07), rh=(.37, -.78, .07), el=(1, .45, .5), hd=(.2, -1, -.05), pa=(0, 0, -1), cu=(-6, 14, 10, 24), lf=(.32, .30, .12), rf=(.29, .46, .12), fo=(26,), kn=(1, -.8, .5), shrug=(10, 0), shake=(.5, 0, 2))
m1 = K(m0, head=(58, 0, 40), hip=(.01, .23, .59)); m1b = K(m1, head=(59, 0, 43))
m2 = K(m1, hip=(-.01, .20, .56), hrot=(58, 0, 0), spine=(17, 0, 0), head=(62, 0, -50), shrug=(20, 0), shake=(1.2, 0, 4)); m2b = K(m2, head=(62, 0, -54), hip=(-.01, .195, .555))
m3 = K(m2, hip=(0, .16, .53), hrot=(68, 0, 0), spine=(20, 0, 0), head=(60, 0, 60), shrug=(28, 0), rh=at_(.34, .30, -.02), rhd=(-.55, -.70, .35), rpa=(-.45, -.40, -.80), rcu=(-24, 8, 6, 32), rel=(1, .6, .6), shake=(2, .4, 6))
m4 = K(m3, hip=(0, .13, .52), hrot=(72, 0, 0), spine=(22, 0, 0), head=(60, 0, 65), rh=at_(.27, .25, -.05), rcu=(-16, 14, 10, 34), shake=(3, .5, 8)); m4b = K(m4, rh=at_(.21, .17, -.05), rcu=(4, 36, 30, 30), head=(60, 0, 68))
m5 = K(m4b, hip=(0, .26, .66), hrot=(48, 0, 0), spine=(10, 0, 0), head=(42, 0, 20), rh=at_(.40, .32, .05), rcu=(-24, 10, 6, 30), shake=(1, 0, 3))
m6 = K(m5, hip=(0, .06, .50), hrot=(78, 0, 0), spine=(26, 0, 0), head=(60, 0, -8), rh=at_(.20, .24, .02), lh=at_(.22, .24, 0), lhd=(-.45, -.75, .40), lpa=(-.4, -.42, -.80), lcu=(4, 40, 34, 22), rhd=(-.45, -.75, .40), rpa=(-.4, -.42, -.80), rcu=(4, 40, 34, 22), shake=(4, 1.5, 6))
clips['Loom'] = play('Loom', {0: m0, .30: m0, .37: m1, .72: m1b, .79: m2, 1.12: m2b, 1.24: m3, 1.52: m4, 1.80: m4b, 1.90: m5, 1.99: m5, 2.09: m6, 2.4: m6}, 2.4)

for o in [srun] + sm + rm: o.hide_render = True; o.hide_viewport = True

if PREV:
    mat = bpy.data.materials.new('k'); mat.use_nodes = True; b = mat.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (.35, .35, .35, 1); b.inputs['Roughness'].default_value = .6
    mesh.materials.clear(); mesh.materials.append(mat); w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.06, .06, .07, 1)
    l = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); l.data.energy = 3; l.rotation_euler = (math.radians(50), 0, math.radians(35)); sc.collection.objects.link(l)
    fl = bpy.data.meshes.new('fl'); fl.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)]); flo = bpy.data.objects.new('fl', fl); sc.collection.objects.link(flo); fl.materials.append(mat)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = .05; cam.data.sensor_fit = 'VERTICAL'; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 480; sc.render.resolution_y = 270
    def shot(n, eye, at, fov): cam.location = eye; cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); cam.data.angle_y = math.radians(fov); sc.render.filepath = f'{PREV}/{n}.png'; bpy.ops.render.render(write_still=True)
    i = 0; Z = Vector((0, 0, 0))
    if os.environ.get("LOOM"):
        blk = bpy.data.materials.new("blk"); blk.use_nodes = True; nt = blk.node_tree; nt.nodes.clear(); em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (0, 0, 0, 1); nt.links.new(em.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs[0]); mesh.materials.clear(); mesh.materials.append(blk); w.node_tree.nodes["Background"].inputs[0].default_value = (.3, .33, .36, 1)
        arm.animation_data.action = clips["Loom"]; arm.animation_data.action_slot = clips["Loom"].slots[0]
        for t in (.1, .37, .6, .79, 1.0, 1.24, 1.4, 1.52, 1.7, 1.8, 1.95, 2.09):
            x = t * 30; sc.frame_set(int(x), subframe=x - int(x)); bpy.context.view_layer.update(); hd = arm.matrix_world @ arm.pose.bones["Head"].head; print("LOOM %.2f" % t, "cabeca", [round(c, 2) for c in hd], "dist", round((hd - LC).dot(LA), 2))
            aim = (hd + Vector((0, 0, .03)) - LC).normalized() * .8 + LA * .2; shot(f"p{i:02d}", LC, LC + aim, 62); i += 1
        arm.animation_data.action = clips["Emerge"]; arm.animation_data.action_slot = clips["Emerge"].slots[0]
        for t in (.56, .605, .70, .82, .94, 1.10, 1.28, 1.46, 1.54, 1.63, 1.70, 1.76):
            x = t * 30; sc.frame_set(int(x), subframe=x - int(x)); bpy.context.view_layer.update(); hd = arm.matrix_world @ arm.pose.bones["Head"].head; pr = max(0, min(1, (t - .56) / .9)) ** 1.35; eye = hd - Vector((0, .32 + .26 * (1 - pr), -.11)); shot(f"p{i:02d}", eye, eye + Vector((0, 1, 0)), 62); i += 1
        sys.exit()
    for nm, ts, leap in (('Rise', (0, .55, 1.12, 1.38, 1.62, 1.9, 2.2), None), ('Stalk', (0, .24, .46, .60, .86, 1.02, 1.2), None), ('Pounce', (0, .30, .40, .47, .54, .62, .665, .76, .85, .94, 1.04, 1.2), .47), ('Emerge', (0, .08, .12, .20, .28, .37, .48, .56, .61, .70, .79, .98), .41)):
        arm.animation_data.action = clips[nm]
        try: arm.animation_data.action_slot = clips[nm].slots[0]
        except Exception: pass
        for t in ts:
            arm.location = Z; x = t * 30; sc.frame_set(int(x), subframe=x - int(x)); bpy.context.view_layer.update(); hd = arm.matrix_world @ arm.pose.bones['Head'].head
            shot(f'p{i:02d}', (3.2, hd.y * .5 - 2.6, 1.3), (0, hd.y * .5 - .2, .95), 40); i += 1
            eye = Vector((0, -4.2 if nm == 'Rise' else -3.6 if nm == 'Stalk' else -3.0, 1.62))
            if leap:
                u = max(0, min(1, (t - leap) / .15)); u = u * u * (2.2 - 1.2 * u); pr = max(0, min(1, (t - leap - .15) / .42)) ** 1.35; goal = eye + Vector((0, .38 + .26 * (1 - pr), -.11)); arm.location = (goal - hd) * u; bpy.context.view_layer.update()
            shot(f'p{i:02d}', eye, eye + Vector((0, 1, 0 if leap else -.12)), 60); i += 1
    arm.location = Z; mesh.materials.clear()
bpy.ops.object.select_all(action='DESELECT')
for o in [srun] + sm + rm: bpy.data.objects.remove(o, do_unlink=True)
for x in list(bpy.data.actions):
    if x not in clips.values(): bpy.data.actions.remove(x)
arm.name = 'ShadeEntity'; me.name = 'ShadeBody'; arm.select_set(True); me.select_set(True); bpy.context.view_layer.objects.active = arm; arm.animation_data.action = clips["Run"]
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_step=0.5, mesh_smooth_type='FACE', colors_type='LINEAR', use_mesh_modifiers=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL')
print('FEITO')
