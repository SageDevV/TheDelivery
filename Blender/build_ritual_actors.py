"""O final do Prólogo (a telecinese): a criatura e a Clear, com DEDOS articulados (a Meshy não dá) e os clipes autorais.
Uso: WHO=stalker|clear blender -b --factory-startup -P build_ritual_actors.py -- <fbx de origem> <saída.fbx> [pasta de prévias]
Eixos: +X = esquerda do personagem, -Y = frente, +Z = cima, metros. Giros: +rx inclina para a frente, +ry tomba para a esquerda, +rz vira para a esquerda.
O giro e a subida do corpo no mundo são do NightmareRitual (Unity); aqui só o corpo em volta do quadril."""
import bpy, sys, os, math
import numpy as np
from mathutils import Matrix, Vector, Quaternion
A = sys.argv[sys.argv.index('--') + 1:]; SRC, OUT = A[:2]; PREV = A[2] if len(A) > 2 else None; WHO = os.environ.get('WHO', 'clear'); FPS = 30
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=SRC); sc = bpy.context.scene; sc.render.fps = FPS
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); me = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
if me.data.shape_keys: me.shape_key_clear()
for o in (arm, me): o.animation_data_clear()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
for pb in arm.pose.bones: pb.matrix_basis = Matrix()
bpy.context.view_layer.update(); mw = me.matrix_world.copy(); me.parent = None; me.matrix_world = mw
bpy.ops.object.select_all(action='DESELECT')
for o in (arm, me): o.select_set(True)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
print(WHO, 'malha', [round(x, 2) for x in me.dimensions], 'cabeça', [round(x, 2) for x in arm.data.bones['Head'].head_local])

# ---------------------------------------------------------------- os dedos
if WHO == 'stalker':
    FING = dict(Index=[(-.588, -.088, .966), (-.605, -.095, .935), (-.617, -.102, .895), (-.612, -.105, .865), (-.605, -.107, .836)], Middle=[(-.590, -.068, .965), (-.609, -.068, .935), (-.623, -.069, .893), (-.620, -.071, .861), (-.610, -.074, .832)],
                Ring=[(-.586, -.045, .955), (-.603, -.034, .915), (-.606, -.031, .890), (-.601, -.036, .860), (-.597, -.041, .834)], Pinky=[(-.580, -.012, .945), (-.577, -.002, .905), (-.573, -.003, .882), (-.568, -.006, .865), (-.562, -.009, .852)],
                Thumb=[(-.500, -.110, 1.010), (-.504, -.120, .980), (-.509, -.127, .950), (-.511, -.132, .930), (-.505, -.137, .912)])
    F0, N0, REACH = (-.42, -.10, -.90), (.90, -.05, -.42), .024
else:
    FING = dict(Index=[(-.735, -.004, 1.321), (-.770, .000, 1.319), (-.795, .003, 1.319), (-.808, .004, 1.318), (-.822, .005, 1.317)], Middle=[(-.737, .015, 1.322), (-.775, .016, 1.321), (-.802, .016, 1.320), (-.817, .016, 1.319), (-.832, .016, 1.318)],
                Ring=[(-.735, .033, 1.320), (-.770, .033, 1.320), (-.795, .033, 1.320), (-.807, .032, 1.319), (-.820, .032, 1.317)], Pinky=[(-.725, .049, 1.316), (-.755, .051, 1.316), (-.775, .051, 1.316), (-.785, .051, 1.316), (-.797, .051, 1.316)],
                Thumb=[(-.688, -.014, 1.310), (-.712, -.022, 1.308), (-.732, -.027, 1.306), (-.742, -.029, 1.306), (-.757, -.031, 1.305)])
    F0, N0, REACH = (-1, 0, 0), (0, 0, -1), .016
ORDER = ['Index', 'Middle', 'Ring', 'Pinky', 'Thumb']
bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for sd, sg in (('Right', 1), ('Left', -1)):
    for f, pts in FING.items():
        par = eb[sd + 'Hand']
        for k in range(3):   # três falanges; a garra vai com a última
            b = eb.new(f'{sd}{f}{k + 1}'); a, c = pts[k], pts[k + 1 if k < 2 else 4]; b.head = (a[0] * sg, a[1], a[2]); b.tail = (c[0] * sg, c[1], c[2]); b.parent = par; par = b
bpy.ops.object.mode_set(mode='OBJECT')
V = np.array([v.co[:] for v in me.data.vertices]); vg = {g.name: g for g in me.vertex_groups}
for sd, sg in (('Right', 1), ('Left', -1)):
    gi = vg[sd + 'Hand'].index; idx = [v.index for v in me.data.vertices if any(g.group == gi and g.weight > .05 for g in v.groups)]; n = 0
    for f in FING:
        for k in range(3): vg[f'{sd}{f}{k + 1}'] = me.vertex_groups.new(name=f'{sd}{f}{k + 1}')
    for i in idx:
        p = V[i] * (sg, 1, 1); best = None
        for f, pts in FING.items():
            q = np.array(pts); L = 0.0
            for k in range(4):
                a, d = q[k], q[k + 1] - q[k]; l = np.linalg.norm(d); t = (p - a) @ d / l / l
                if k == 0 and t < -.35: L += l; continue
                tc = np.clip(t, 0 if k else -.35, 1 if k < 3 else 1.6); dist = np.linalg.norm(p - a - d * tc)
                if best is None or dist < best[0]: best = (dist, f, k, tc)
                L += l
        if best is None or best[0] > REACH: continue
        _, f, k, t = best; w0 = next((g.weight for g in me.data.vertices[i].groups if g.group == gi), 0); s = k + t   # 0 = nó do dedo; 1 e 2 = juntas
        sm = lambda x: float(np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))); j1, j2, j3 = sm((s + .35) / .7), sm((s - .72) / .56), sm((s - 1.72) / .56)
        ws = {sd + 'Hand': 1 - j1, f'{sd}{f}1': j1 * (1 - j2), f'{sd}{f}2': j1 * j2 * (1 - j3), f'{sd}{f}3': j1 * j2 * j3}; n += 1
        for g, w in ws.items(): vg[g].add([i], w * w0, 'REPLACE')
    print(sd, 'dedos:', n, 'vértices de', len(idx))
mod = next((m for m in me.modifiers if m.type == 'ARMATURE'), None) or me.modifiers.new('Armature', 'ARMATURE'); mod.object = arm; me.parent = arm

# ---------------------------------------------------------------- cinemática
B = arm.data.bones; HEAD = {b.name: np.array(b.head_local) for b in B}; REST = {b.name: np.array(b.matrix_local) for b in B}; PAR = {b.name: b.parent.name if b.parent else None for b in B}; NAMES = [b.name for b in B]
def nz(v): v = np.asarray(v, float); return v / max(1e-9, np.linalg.norm(v))
def rot(ax, deg): a = math.radians(deg); x, y, z = nz(ax); c, s = math.cos(a), math.sin(a); C = 1 - c; return np.array([[x*x*C+c, x*y*C-z*s, x*z*C+y*s], [y*x*C+z*s, y*y*C+c, y*z*C-x*s], [z*x*C-y*s, z*y*C+x*s, z*z*C+c]])
def eul(v): return rot((0, 0, 1), v[2]) @ rot((0, 1, 0), v[1]) @ rot((1, 0, 0), v[0])
def between(a, b):
    a, b = nz(a), nz(b); c = np.cross(a, b); d = float(a @ b); s = np.linalg.norm(c)
    if s < 1e-6: return np.eye(3) if d > 0 else rot(np.cross(a, (0, .3, 1)), 180)
    return rot(c, math.degrees(math.atan2(s, d)))
def frame(f, n): f = nz(f); n = np.asarray(n, float); n = nz(n - f * (n @ f)); return np.column_stack([f, n, np.cross(f, n)])
def ik(S, T, a, b, pole):
    d = T - S; L = np.clip(np.linalg.norm(d), abs(a - b) + .005, (a + b) * .999); u = nz(d); x = (a * a - b * b + L * L) / (2 * L); h = math.sqrt(max(0, a * a - x * x)); p = np.asarray(pole, float); p = nz(p - u * (p @ u)); return S + u * x + p * h, S + u * L
def solve(p):
    G, P = {}, {}
    def put(b, D=None, G_=None): q = PAR[b]; g0 = G[q] if q else np.eye(3); P[b] = P[q] + g0 @ (HEAD[b] - HEAD[q]) if q else HEAD[b] + p['hip']; G[b] = G_ if G_ is not None else g0 @ D if D is not None else g0
    put('Hips', eul(p['hrot']))
    for b, k in (('Spine02', .32), ('Spine01', .36), ('Spine', .32)): put(b, eul(np.asarray(p['spine']) * k))
    put('neck', eul(np.asarray(p['head']) * .4 + np.asarray(p['neck']))); put('Head', eul(np.asarray(p['head']) * .6)); put('head_end'); put('headfront')
    for sd, sg, o in (('Left', 1, 'l'), ('Right', -1, 'r')):
        sh, up, fo, ha = sd + 'Shoulder', sd + 'Arm', sd + 'ForeArm', sd + 'Hand'; put(sh, rot((0, 1, 0), -sg * p[o + 'sh'][0]) @ rot((0, 0, 1), -sg * p[o + 'sh'][1])); put(up); a, b = np.linalg.norm(HEAD[fo] - HEAD[up]), np.linalg.norm(HEAD[ha] - HEAD[fo])
        E, H = ik(P[up], np.asarray(p[o + 'h'], float), a, b, p[o + 'el']); G[up] = between(G[sh] @ (HEAD[fo] - HEAD[up]), E - P[up]) @ G[sh]; put(fo); Gf = between(G[up] @ (HEAD[ha] - HEAD[fo]), H - E) @ G[up]
        Gh = frame(p[o + 'f'], p[o + 'n']) @ frame(np.array(F0) * (-sg, 1, 1), np.array(N0) * (-sg, 1, 1)).T; ax = nz(H - E); r = Gh @ Gf.T; v = np.array([r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]]); tw = math.degrees(2 * math.atan2(float(v @ ax) / 2, 1 + np.trace(r)) ) if 1 + np.trace(r) > 1e-3 else 0
        G[fo] = rot(ax, np.clip(tw, -150, 150) * .55) @ Gf; put(ha, G_=Gh); fr = frame(p[o + 'f'], p[o + 'n']); f0 = np.array(F0) * (-sg, 1, 1); n0 = np.array(N0) * (-sg, 1, 1); cax = np.cross(nz(f0), nz(n0))
        for i, f in enumerate(ORDER):
            c = p[o + 'c'][i]; sp = p[o + 's'] * (1.2, .3, -.5, -1.4, 0)[i]; side = nz(n0)
            for k, q in enumerate((.42, .38, .20) if f != 'Thumb' else (.25, .40, .35)):
                ax_ = cax if f != 'Thumb' else nz(cax * .45 + nz(f0) * (.9 * -sg) * (1 if WHO == 'clear' else 1)); D = rot(ax_, c * q)
                if k == 0: D = rot(side, sp * sg) @ D
                put(f'{sd}{f}{k + 1}', D)
        th, sn, ft, to = sd + 'UpLeg', sd + 'Leg', sd + 'Foot', sd + 'ToeBase'; put(th); a, b = np.linalg.norm(HEAD[sn] - HEAD[th]), np.linalg.norm(HEAD[ft] - HEAD[sn])
        K, F = ik(P[th], np.asarray(p[o + 'k'], float), a, b, p[o + 'kn']); G[th] = between(G['Hips'] @ (HEAD[sn] - HEAD[th]), K - P[th]) @ G['Hips']; put(sn); G[sn] = between(G[th] @ (HEAD[ft] - HEAD[sn]), F - K) @ G[th]
        put(ft); toe0 = HEAD[to] - HEAD[ft]; fd = p[o + 'fd']; G[ft] = between(G[sn] @ toe0, fd) @ G[sn]; put(to)
    return G, P
GR = dict(Hips=.10, Spine02=.10, Spine01=.10, Spine=.10, neck=.075, Head=.085, head_end=.03, LeftShoulder=.08, RightShoulder=.08, LeftArm=.065, RightArm=.065)
def bake(name, fn, length, ground=False):
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act; n = int(round(length * FPS)); last = {}
    for b in NAMES: arm.pose.bones[b].rotation_mode = 'QUATERNION'
    low = 9
    for fr in range(n + 1):
        q0 = fn(fr / FPS); G, P = solve(q0); W = {}
        if ground:   # deitada: nada do tronco nem da cabeça passa do chão
            dz = max(0.0, max(r - P[b][2] for b, r in GR.items())); add(q0, "hip", (0, 0, dz)); G, P = solve(q0)
        low = min(low, min(q[2] for q in P.values()))
        for b in NAMES:
            M = np.eye(4); M[:3, :3] = G[b] @ REST[b][:3, :3]; M[:3, 3] = P[b]; W[b] = M; q = PAR[b]; base = W[q] @ np.linalg.inv(REST[q]) @ REST[b] if q else REST[b]; L = np.linalg.inv(base) @ M; pb = arm.pose.bones[b]; qt = Matrix(L[:3, :3].tolist()).to_quaternion().normalized()
            if b in last and last[b].dot(qt) < 0: qt.negate()
            last[b] = qt; pb.rotation_quaternion = qt; pb.keyframe_insert('rotation_quaternion', frame=fr)
            if not q: pb.location = L[:3, 3]; pb.keyframe_insert('location', frame=fr)
    act.use_fake_user = True; print(f'{name}: {length:.1f} s, ponto mais baixo {low:.2f} m'); CL.append((name, act, n)); return act
CL = []

# ---------------------------------------------------------------- curvas (PCHIP: passa pelas chaves sem balançar) e ruído contínuo
def curve(keys):
    ks = sorted(keys.items()); T = np.array([k for k, _ in ks], float); names = ks[0][1].keys(); D = {n: np.array([np.atleast_1d(np.asarray(p[n], float)) for _, p in ks]) for n in names}; S = {}
    for n, y in D.items():
        h = np.diff(T)[:, None]; d = np.diff(y, axis=0) / h; m = np.zeros_like(y)
        for i in range(1, len(T) - 1):
            a, b = d[i - 1], d[i]; w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; ok = a * b > 0; m[i] = np.where(ok, (w1 + w2) / (w1 / np.where(ok, a, 1) + w2 / np.where(ok, b, 1)), 0)
        S[n] = m
    def f(t):
        t = float(np.clip(t, T[0], T[-1])); i = int(np.clip(np.searchsorted(T, t, 'right') - 1, 0, len(T) - 2)); h = T[i + 1] - T[i]; x = (t - T[i]) / h; r = {}
        for n, y in D.items(): v = (1 + 2 * x) * (1 - x) ** 2 * y[i] + x * (1 - x) ** 2 * h * S[n][i] + x * x * (3 - 2 * x) * y[i + 1] + x * x * (x - 1) * h * S[n][i + 1]; r[n] = v if len(v) > 1 else float(v[0])
        return r
    return f
RN = np.random.default_rng(5).random(4096) * 2 - 1
def nse(t, s): t = t + s * 37.7; i = int(math.floor(t)); f = t - i; f = f * f * (3 - 2 * f); return RN[i % 4096] * (1 - f) + RN[(i + 1) % 4096] * f
def Pz(base, **k): q = dict(base); q.update(k); return q
def add(p, n, d): p[n] = np.asarray(p[n], float) + np.asarray(d, float)

# ---------------------------------------------------------------- a criatura: um clipe só (0 = a porta começa a abrir; 8,42 = o golpe do dedo)
if WHO == 'stalker':
    foot = dict(lk=(.13, -.06, .125), rk=(-.13, .12, .125), lkn=(.25, -1, 0), rkn=(-.25, -1, 0), lfd=(.2, -1, -.85), rfd=(-.25, -1, -.85))
    S0 = dict(hip=(0, .10, -.17), hrot=(20, 0, 0), spine=(40, 0, 0), neck=(0, 0, 0), head=(-42, 0, 0), lsh=(0, 10), rsh=(0, 10), lh=(.36, -.42, .50), rh=(-.36, -.40, .52), lel=(1, .7, .2), rel=(-1, .7, .2), lf=(-.12, -.35, -1), rf=(.12, -.35, -1), ln=(-1, 0, -.1), rn=(1, 0, -.1), lc=(10, 14, 18, 22, 5), rc=(10, 14, 18, 22, 5), ls=4, rs=4, **foot)
    look = Pz(S0, head=(-46, 16, 4), spine=(43, 3, 0)); tilt = Pz(S0, head=(-47, 30, 6), spine=(44, 5, 2), hip=(.02, .08, -.18))
    rise = Pz(tilt, rh=(-.34, -.66, .86), rel=(-1, .5, .35), rf=(.05, -.55, -.85), rn=(.35, .2, -.9), rc=(25, 34, 38, 42, 12), rsh=(9, 14), spine=(41, 3, 6), head=(-44, 24, 0))
    fwd = Pz(rise, rh=(-.20, -.90, 1.04), rel=(-1, .2, -.35), rf=(.08, -.95, -.32), rn=(.15, -.30, -.95), rc=(18, 40, 46, 50, 20), rsh=(12, 20), spine=(40, 0, 10), head=(-43, 14, -4))
    point = Pz(fwd, rh=(-.17, -.935, 1.02), rf=(.10, -1, -.06), rn=(.05, -.06, -1), rc=(-12, 196, 208, 214, 84), rs=0, head=(-45, 8, -6), hip=(0, .06, -.17))
    lift1 = Pz(point, rh=(-.16, -.92, 1.16), rf=(.09, -1, .16), rn=(.05, .16, -1), head=(-52, -6, -4), spine=(36, -2, 9), rsh=(16, 20))
    lift2 = Pz(lift1, rh=(-.15, -.90, 1.21), rf=(.08, -1, .24), rn=(.05, .24, -1), head=(-54, -22, -2), spine=(34, -4, 8))
    wind = Pz(lift2, rh=(-.24, -.60, 1.30), rf=(.12, -.82, .60), rn=(.05, .60, -.80), rc=(70, 196, 206, 212, 86), rel=(-1, .5, -.2), spine=(26, -4, -8), hip=(0, .16, -.13), rsh=(14, 2), head=(-46, -14, 6))
    flick = Pz(point, rh=(-.10, -1.02, .98), rf=(.06, -1, -.26), rn=(.04, -.26, -1), rc=(-16, 170, 188, 198, 70), spine=(50, 2, 18), hip=(-.01, -.03, -.20), rsh=(6, 30), head=(-54, 4, -14))
    after = Pz(flick, rh=(-.12, -.99, 1.00), rf=(.07, -1, -.16), rn=(.04, -.16, -1), spine=(47, 1, 15), head=(-52, 10, -12)); low = Pz(S0, head=(-46, -20, -4), rc=(0, 30, 34, 38, 10), rh=(-.34, -.50, .60))
    f = curve({0: S0, 1.3: look, 2.2: tilt, 3.05: rise, 3.75: fwd, 4.20: Pz(fwd, rc=(34, 110, 118, 124, 50)), 4.40: point, 4.9: Pz(point, rh=(-.17, -.93, 1.06), rf=(.10, -1, .02)), 5.7: lift1, 7.92: lift2, 8.22: wind, 8.31: Pz(wind, rh=(-.25, -.57, 1.32)), 8.45: flick, 8.62: Pz(flick, spine=(51, 2, 19)), 9.2: after, 11.2: Pz(after, rh=(-.14, -.95, 1.02), head=(-48, 24, -8)), 12.8: low, 15: low})
    def fn(t):
        p = f(t); br = math.sin(t * 2 * math.pi * .30); eff = float(np.interp(t, [4.3, 4.6, 7.8, 8.3, 9, 10], [0, 1, 1.6, 1.8, .5, 0])); add(p, 'spine', (1.6 * br + .8 * nse(t * .8, 1) + .5 * eff * nse(t * 9, 2), 1.2 * nse(t * .6, 3), 1.2 * nse(t * .5, 4))); add(p, 'head', (1.4 * nse(t * 1.1, 5) - br + .9 * eff * nse(t * 11, 6), 2.0 * nse(t * .7, 7) + 1.2 * eff * nse(t * 8, 16), 1.6 * nse(t * .9, 8))); add(p, 'hip', (.008 * nse(t * .5, 9), .008 * nse(t * .4, 10), .006 * br))
        add(p, 'rh', np.array([nse(t * 10, 11), nse(t * 9, 12), nse(t * 12, 13)]) * .0055 * eff + np.array([nse(t * .7, 14), 0, nse(t * .8, 15)]) * .008); add(p, 'lh', np.array([nse(t * .6, 17), nse(t * .5, 18), .5 * nse(t * .7, 19)]) * .016); add(p, 'lc', [6 * nse(t * 1.3, 20 + i) + 14 * eff * max(0, nse(t * 1.1, 30)) for i in range(5)]); add(p, 'rc', [0 if i == 0 and t > 4.2 else 3 * nse(t * 1.6, 40 + i) for i in range(5)]); return p
    bake('Telecinese', fn, 15.0); SHOTS = [('Telecinese', t) for t in (0, 1.3, 2.2, 3.05, 3.75, 4.4, 5.7, 7.5, 8.2, 8.33, 8.45, 9.2, 11.2, 13)]; EYES = [((-1.3, -1.5, 1.35), (-.12, -.85, 1.05)), ((.25, -3.4, .85), (0, 0, .95))]

# ---------------------------------------------------------------- a Clear
else:
    legs = dict(lk=(.10, .01, .125), rk=(-.10, .03, .125), lkn=(.05, -1, 0), rkn=(-.05, -1, 0), lfd=(.12, -1, -1.05), rfd=(-.12, -1, -1.05))
    S0 = dict(hip=(0, 0, -.01), hrot=(0, 0, 0), spine=(3, 0, 0), neck=(0, 0, 0), head=(4, 0, 0), lsh=(0, 0), rsh=(0, 0), lh=(.27, -.04, .87), rh=(-.27, -.04, .87), lel=(.5, 1, -.2), rel=(-.5, 1, -.2), lf=(0, -.12, -1), rf=(0, -.12, -1), ln=(-1, 0, 0), rn=(1, 0, 0), lc=(18, 22, 26, 30, 14), rc=(18, 22, 26, 30, 14), ls=2, rs=2, **legs)
    fear = Pz(S0, spine=(-9, 0, 0), hip=(0, .06, -.03), head=(-4, 0, 0), lh=(.17, -.36, 1.24), rh=(-.15, -.40, 1.18), lel=(1, .3, -.8), rel=(-1, .3, -.8), lf=(-.12, -.25, 1), rf=(.12, -.25, 1), ln=(.1, -1, -.2), rn=(-.1, -1, -.2), lc=(8, 8, 10, 14, 4), rc=(8, 8, 10, 14, 4), ls=9, rs=9, lsh=(8, 0), rsh=(8, 0))
    yank = Pz(fear, hip=(0, -.05, .03), hrot=(-10, 0, 0), spine=(-34, 0, 0), head=(-44, 4, 6), lh=(.44, -.02, 1.02), rh=(-.42, .02, .98), lel=(.6, .6, -1), rel=(-.6, .6, -1), lf=(.5, -.5, -.8), rf=(-.5, -.5, -.8), ln=(-.4, -.8, .2), rn=(.4, -.8, .2), lk=(.10, .10, .09), rk=(-.10, .16, .13), lfd=(.1, -.45, -1), rfd=(-.1, -.4, -1))
    hang = Pz(yank, hip=(0, 0, 0), hrot=(-7, 0, 0), spine=(-27, 2, 0), head=(-26, 5, 8), lh=(.61, .13, 1.27), rh=(-.60, .17, 1.20), lel=(.2, 1, -.6), rel=(-.2, 1, -.6), lf=(.85, .12, .22), rf=(-.85, .10, -.25), ln=(0, -1, .2), rn=(0, -1, .1), lc=(30, 14, 22, 8, 20), rc=(12, 34, 20, 30, 24), ls=10, rs=12, lk=(.13, .14, .17), rk=(-.10, .27, .30), lsh=(10, -8), rsh=(8, -8))
    throat = Pz(hang, spine=(-14, -5, 0), head=(-14, -8, -4), rh=(-.13, -.17, 1.27), rel=(-1, -.1, -.6), rf=(.75, .30, .50), rn=(.25, 1, 0), rc=(50, 58, 62, 66, 30), lk=(.12, -.10, .24), rk=(-.10, .20, .20)); torn = Pz(hang, spine=(-36, 3, 4), hrot=(-12, 0, 0), head=(-46, 0, -6), lh=(.66, .20, 1.38), rh=(-.66, .22, 1.34), lf=(.9, .15, .35), rf=(-.9, .15, .30), lc=(2, 0, 4, 0, 0), rc=(0, 4, 0, 6, 0), ls=15, rs=15, lk=(.17, .20, .21), rk=(-.15, .30, .27))
    f1 = curve({0: fear, .12: Pz(fear, spine=(-12, 0, 0)), .30: yank, .75: hang, 1.7: Pz(hang, head=(-8, -4, -6), lk=(.12, -.04, .20), rk=(-.10, .24, .22)), 2.35: throat, 2.9: Pz(throat, rh=(-.12, -.19, 1.29), head=(-20, 6, 2)), 3.3: hang, 4.1: torn, 5: torn})
    def lift(t):
        p = f1(t); k = min(1, t / .5); s = .6 + .4 * math.sin(t * 1.7); add(p, 'spine', (3 * k * nse(t * 1.6, 1) + 1.6 * k * nse(t * 9, 2), 4 * k * nse(t * 1.1, 3), 5 * k * nse(t * .9, 4))); add(p, 'head', (4 * k * nse(t * 1.8, 5) + 2 * k * nse(t * 10, 6), 4 * k * nse(t * 1.3, 7), 6 * k * nse(t * 1.5, 8)))
        for o, z in (('l', 0), ('r', 9)): add(p, o + 'h', np.array([nse(t * 7, 11 + z), nse(t * 6, 12 + z), nse(t * 8, 13 + z)]) * .012 * k); add(p, o + 'k', np.array([.02 * nse(t * 1.2, 14 + z), .11 * s * nse(t * 1.9, 15 + z), .05 * abs(nse(t * 1.9, 15 + z))]) * k); add(p, o + 'c', [9 * k * nse(t * 4, 50 + z + i) for i in range(5)])
        return p
    bake('Lift', lift, 5.0)
    e = lift(5.0); fold = Pz(torn, hip=(0, .10, .02), hrot=(8, 0, 0), spine=(44, 0, 0), head=(34, 0, 0), lh=(.24, -.58, 1.16), rh=(-.20, -.62, 1.06), lel=(1, .2, -.4), rel=(-1, .2, -.4), lf=(-.05, -1, .15), rf=(.05, -1, 0), ln=(0, -.1, -1), rn=(0, -.1, -1), lc=(14, 18, 24, 30, 8), rc=(20, 24, 24, 26, 8), ls=8, rs=8, lsh=(2, 20), rsh=(2, 20), lk=(.13, -.58, .50), rk=(-.11, -.52, .34), lkn=(.1, -.5, 1), rkn=(-.1, -.5, 1), lfd=(.05, -1, .1), rfd=(-.05, -1, -.3))
    fly = Pz(fold, hrot=(-38, 4, 0), hip=(0, .04, -.22), spine=(34, 3, 0), head=(26, 0, 6), lh=(.34, -.40, 1.22), rh=(-.30, -.48, 1.05), lk=(.17, -.66, .62), rk=(-.14, -.64, .40), lf=(.1, -1, .4), rf=(-.1, -1, .2))
    gnd = Pz(fly, hrot=(-82, 0, 0), hip=(0, 0, -.74), spine=(20, 0, 0), head=(22, 0, 0), lh=(.36, .02, .74), rh=(-.34, -.04, .66), lk=(.18, -.60, .60), rk=(-.16, -.66, .44), lel=(1, .3, 0), rel=(-1, .3, 0), lf=(.2, -.4, .9), rf=(-.2, -.5, .8), ln=(0, -1, -.3), rn=(0, -1, -.3), lfd=(.1, -.5, .8), rfd=(-.1, -.6, .8))
    bake('Throw', curve({0: e, .10: fold, .24: Pz(fold, hrot=(0, 2, 0)), .55: fly, .95: gnd}), .95)
    star = dict(hip=(0, 0, -.785), hrot=(-90, 0, 0), spine=(-3, 0, 0), neck=(0, 0, 0), head=(4, 0, 16), lsh=(0, 0), rsh=(0, 0), lh=(.645, .44, .045), rh=(-.65, .41, .045), lel=(.2, -.4, -1), rel=(-.2, -.4, -1), lf=(.95, .16, -.03), rf=(-.95, .10, -.03), ln=(0, 0, 1), rn=(0, .1, 1), lc=(26, 34, 40, 44, 16), rc=(22, 28, 38, 46, 20), ls=4, rs=5, lk=(.39, -.665, .065), rk=(-.42, -.645, .065), lkn=(.3, 0, 1), rkn=(-.3, 0, 1), lfd=(.55, -.25, .95), rfd=(-.65, -.2, .9))
    hit = Pz(star, hrot=(-93, 0, 0), hip=(0, 0, -.80), spine=(2, 0, 0), head=(-10, 0, 4), lh=(.52, .34, .50), rh=(-.50, .30, .44), lel=(1, .2, .2), rel=(-1, .2, .2), lf=(.6, .2, .8), rf=(-.6, .1, .8), ln=(-.2, -.8, .5), rn=(.2, -.8, .5), lk=(.22, -.70, .44), rk=(-.22, -.72, .30)); boun = Pz(star, hip=(0, .01, -.725), hrot=(-86, 2, 0), spine=(9, 0, 0), head=(16, 0, 8), lh=(.65, .43, .06), rh=(-.65, .40, .05), lk=(.30, -.73, .22), rk=(-.34, -.70, .10))
    BR = lambda t, r: .5 - .5 * math.cos(2 * math.pi * t * r)
    f3 = curve({0: gnd, .06: hit, .17: boun, .30: Pz(star, spine=(-5, 0, 0), head=(-6, 0, 12), lh=(.655, .44, .12), rh=(-.66, .41, .10), rk=(-.41, -.65, .12)), .42: Pz(star, rk=(-.42, -.645, .065), lk=(.38, -.67, .11), hip=(0, 0, -.77)), .56: star, 1.4: Pz(star, head=(2, 0, 24)), 2.4: star})
    def land(t): p = f3(t); k = np.clip((t - .7) / 1.2, 0, 1); add(p, 'spine', (-5.5 * k * BR(t - .4, .5), 0, 0)); return p
    bake('Land', land, 2.4, True)
    f4 = curve({0: star, 1.1: Pz(star, head=(8, 0, -6), rc=(36, 44, 50, 55, 26)), 2.3: Pz(star, head=(14, 0, -14), lh=(.63, .45, .06), lc=(12, 18, 22, 30, 10)), 3.2: Pz(star, head=(6, 0, 6)), 4: star})
    def lie(t): p = f4(t); add(p, 'spine', (-6 * BR(t, .5), 0, 0)); add(p, 'head', (3 * BR(t, .5), 0, 0)); return p
    bake('Lie', lie, 4.0, True)
    pin = Pz(star, ln=(0, .1, -1), rn=(0, .1, -1), lf=(.95, .16, .10), rf=(-.95, .10, .10), lh=(.64, .43, .055), rh=(-.645, .40, .055), lc=(46, 50, 56, 60, 26), rc=(52, 56, 58, 62, 30), ls=9, rs=9)
    arch = Pz(pin, hip=(0, .05, -.69), hrot=(-70, 0, 0), spine=(-58, 0, 0), head=(-22, 0, 0), lk=(.32, -.50, .075), rk=(-.35, -.46, .075), lkn=(.35, -.2, 1), rkn=(-.35, -.2, 1), lfd=(.25, -1, -.45), rfd=(-.3, -1, -.45), lc=(76, 80, 84, 88, 40), rc=(80, 84, 86, 90, 44)); half = Pz(pin, hip=(0, .02, -.75), hrot=(-80, 0, 0), spine=(-26, 6, 0), head=(-4, 0, 0), lk=(.35, -.58, .07), rk=(-.40, -.52, .07), lfd=(.4, -.9, .1), rfd=(-.5, -.8, 0))
    f5 = curve({0: pin, .35: Pz(pin, head=(20, 0, 0), spine=(8, 0, 0)), .9: half, 1.5: arch, 2.6: Pz(arch, hip=(0, .05, -.67), spine=(-66, 0, 0)), 3.2: half, 3.7: Pz(pin, head=(18, 0, 0), spine=(7, -6, 0), lk=(.33, -.56, .20)), 4.4: Pz(half, spine=(-20, -8, 0)), 5.1: Pz(arch, hip=(0, .05, -.68)), 6.5: Pz(arch, hip=(0, .05, -.65), hrot=(-66, 0, 0), spine=(-72, 0, 0)), 7.3: half, 8: pin})
    def scream(t):
        p = f5(t); k = math.sin(math.pi * min(1, t / .5) / 2) * math.sin(math.pi * min(1, (8 - t) / .5) / 2); add(p, 'spine', (3 * k * nse(t * 7, 1), 5 * k * nse(t * 2.2, 2), 4 * k * nse(t * 1.8, 3))); add(p, 'head', (7 * k * nse(t * 4, 4), 5 * k * nse(t * 3, 5), 34 * k * math.sin(t * 2 * math.pi * 1.25 + 1.2 * nse(t, 6)) * (.65 + .35 * nse(t * .9, 7)))); add(p, 'hrot', (0, 3 * k * nse(t * 3, 8), 3 * k * nse(t * 2, 9)))
        for o, z in (('l', 0), ('r', 9)): add(p, o + 'h', np.array([.02 * nse(t * 6, 20 + z), .03 * nse(t * 3, 21 + z), .02 * abs(nse(t * 5, 22 + z))]) * k); add(p, o + 'k', np.array([.02 * nse(t * 2, 23 + z), .05 * nse(t * 2.3, 24 + z), .05 * max(0, nse(t * 2.3, 25 + z))]) * k); add(p, o + 'c', [12 * k * nse(t * 3, 60 + z + i) for i in range(5)])
        return p
    bake('Scream', scream, 8.0, True)
    SHOTS = [('Lift', t) for t in (0, .3, .75, 2.5, 4.6)] + [('Throw', t) for t in (.1, .24, .55, .95)] + [('Land', t) for t in (.06, .17, .3, .56, 2)] + [('Lie', 2.3)] + [('Scream', t) for t in (.35, 1.5, 2.6, 3.7, 6.5)]; EYES = [((-3.0, -1.6, 1.0), (0, 0, .75)), ((0.001, 0, 4.2), (0, 0, 0))]

if PREV:
    os.makedirs(PREV, exist_ok=True); sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'MATCAP'; sc.display.shading.show_cavity = True; sc.render.resolution_x = 330; sc.render.resolution_y = 330; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 42
    bpy.ops.mesh.primitive_plane_add(size=8); fl = bpy.context.object; ac = {n: a for n, a, _ in CL}; i = 0
    for n, t in SHOTS:
        arm.animation_data.action = ac[n]; arm.animation_data.action_slot = ac[n].slots[0]; sc.frame_set(int(round(t * FPS)))
        for j, (eye, at) in enumerate(EYES): cam.location = eye; cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{PREV}/{j}_{i:02d}.png'; bpy.ops.render.render(write_still=True)
        i += 1
    bpy.data.objects.remove(fl)
arm.name = 'Armature'; me.name = 'char1'; bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); me.select_set(True); bpy.context.view_layer.objects.active = arm; arm.animation_data.action = CL[0][1]; sc.frame_set(0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_step=1.0, mesh_smooth_type='FACE', use_mesh_modifiers=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL'); print('FEITO', WHO)
