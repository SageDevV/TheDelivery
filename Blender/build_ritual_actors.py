"""O final do Prólogo (a telecinese): a criatura e a Clear, com DEDOS articulados (a Meshy não dá) e os clipes autorais.
Uso: WHO=stalker|clear blender -b --factory-startup -P build_ritual_actors.py -- <fbx de origem> <saída.fbx> [pasta de prévias]
Eixos: +X = esquerda do personagem, -Y = frente, +Z = cima, metros. Giros: +rx inclina para a frente, +ry tomba para a esquerda, +rz vira para a esquerda.
O giro e a subida do corpo no mundo são do NightmareRitual (Unity); aqui só o corpo em volta do quadril."""
import bpy, sys, os, math
import numpy as np
from mathutils import Matrix, Vector, Quaternion
A = sys.argv[sys.argv.index('--') + 1:]; SRC, OUT = A[:2]; PREV = A[2] if len(A) > 2 else None; WHO = os.environ.get('WHO', 'clear'); FPS = 60   # 60: o arremesso roda em câmera lenta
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
    FING = dict(Index=[(-.722, -.002, 1.321), (-.762, -.002, 1.319), (-.787, -.002, 1.318), (-.800, -.002, 1.317), (-.812, -.002, 1.316)], Middle=[(-.720, .0165, 1.322), (-.767, .0165, 1.321), (-.796, .0165, 1.319), (-.812, .0165, 1.318), (-.827, .0165, 1.317)],
                Ring=[(-.718, .034, 1.320), (-.760, .034, 1.320), (-.786, .034, 1.319), (-.801, .034, 1.318), (-.8145, .034, 1.317)], Pinky=[(-.711, .0515, 1.317), (-.744, .0525, 1.316), (-.765, .0525, 1.316), (-.779, .0525, 1.315), (-.791, .0525, 1.315)],
                Thumb=[(-.680, -.012, 1.309), (-.706, -.0225, 1.307), (-.727, -.0265, 1.306), (-.737, -.028, 1.305), (-.745, -.029, 1.305)])
    F0, N0, REACH = (-1, 0, 0), (0, 0, -1), .016
ORDER = ['Index', 'Middle', 'Ring', 'Pinky', 'Thumb']
# de que dedo é cada vértice: segue a pele a partir da ponta (por distância no ar, a parede de um dedo caía no vizinho e virava uma tábua)
NEIGH = {}
def skin_of(sd, sg):
    import heapq
    me_ = me.data; gi = next(g.index for g in me.vertex_groups if g.name == sd + 'Hand'); idx = [v.index for v in me_.vertices if any(g.group == gi and g.weight > .05 for g in v.groups)]; inn = set(idx); key, rep = {}, {}
    for i in idx: rep[i] = key.setdefault(tuple(round(c, 5) for c in me_.vertices[i].co), i)
    adj = {}; co = {i: np.array(me_.vertices[i].co[:]) * (sg, 1, 1) for i in idx}
    for e in me_.edges:
        a, b = e.vertices
        if a in inn and b in inn:
            a, b = rep[a], rep[b]; l = float(np.linalg.norm(co[a] - co[b])); adj.setdefault(a, []).append((b, l)); adj.setdefault(b, []).append((a, l))
    ln = {f: float(sum(np.linalg.norm(np.subtract(p[k + 1], p[k])) for k in range(4))) for f, p in FING.items()}; top = max(ln.values()); cost = {}
    for f, p in FING.items():
        tip = np.array(p[4]); s0 = min(rep.values(), key=lambda i: np.linalg.norm(co[i] - tip)); D = {}; h = [(top - ln[f], s0)]
        while h:
            d, i = heapq.heappop(h)
            if i in D: continue
            D[i] = d
            for j, l in adj.get(i, ()):
                if j not in D: heapq.heappush(h, (d + l, j))
        cost[f] = D
    ok = [i for i in idx if any(rep[i] in cost[f] for f in FING)]; Q = np.array([co[i] for i in ok]); lost = 0   # pele solta (nenhum caminho até uma ponta) acompanha a vizinha mais próxima
    for i in idx:
        if not any(rep[i] in cost[f] for f in FING): lost += 1; j = ok[int(np.argmin(np.linalg.norm(Q - co[i], axis=1)))]; rep[i] = rep[j]
    print(sd, 'pele solta:', lost)
    NEIGH[sd] = (rep, adj); return idx, co, {i: sorted((cost[f].get(rep[i], 9.), f) for f in FING) for i in idx}
SKIN = {sd: skin_of(sd, sg) for sd, sg in (('Right', 1), ('Left', -1))}
for f, pts in FING.items():   # o osso no meio do dedo: centro da fatia de pele em cada junta, média das duas mãos
    new = [np.array(pts[0], float)]; far = []
    for k in range(1, 5):
        c0 = np.array(pts[k], float); d = np.subtract(pts[k], pts[k - 1]); d = d / np.linalg.norm(d); cs = []
        for sd in SKIN:
            idx, co, own = SKIN[sd]; Q = np.array([co[i] for i in idx if own[i][0][1] == f]); m = abs((Q - c0) @ d) < (.007 if k < 4 else .004); m &= np.linalg.norm(Q - c0, axis=1) < .03
            if m.sum() > 5: q = Q[m]; mid = (q.min(0) + q.max(0)) / 2; cs.append(mid - d * ((mid - c0) @ d))
        c = np.mean(cs, 0) if cs else c0; far.append(float(np.linalg.norm(c - c0))); new.append(c0 + d * 0 + c)
        new[-1] = c
    print('centro', f, [round(x * 1000, 1) for x in far], 'mm'); FING[f] = [tuple(float(x) for x in p) for p in new]
# ---------------------------------------------------------------- as tranças (5 mechas de 4 ossos) e a mandíbula: a Meshy as deixou duras na cabeça
HAIR, HINGE = [], np.array([0, -.045, 1.662]); ss = lambda a, b, x: np.clip((x - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((x - a) / (b - a), 0, 1))
if WHO == 'stalker':
    V = np.array([v.co[:] for v in me.data.vertices]); key = {}; ED = [(i, key.setdefault(tuple(np.round(p, 5)), i)) for i, p in enumerate(V)] + [tuple(e.vertices) for e in me.data.edges]
    def isles(mask):
        p = list(range(len(V)))
        def f(a):
            while p[a] != a: p[a] = p[p[a]]; a = p[a]
            return a
        for a, b in ED:
            if mask[a] and mask[b]: p[f(a)] = f(b)
        return np.array([f(i) if mask[i] else -1 for i in range(len(V))])
    whole = isles(np.ones(len(V), bool)); ids, cnt = np.unique(whole, return_counts=True); main = ids[np.argmax(cnt)]; lock = np.zeros(len(V), bool); low = np.zeros(len(V), bool)
    for k in ids:
        m = whole == k; a, b = V[m].min(0), V[m].max(0)
        if k != main and a[2] < 1.45 and b[1] > .1: lock |= m
        if k != main and b[2] < 1.645 and b[1] < -.05: low |= m
    for zc in (1.60, 1.55, 1.50):   # as que nascem da própria cabeça: soltas do corpo abaixo do corte
        cut = isles((whole == main) & (V[:, 2] < zc) & (V[:, 2] > 1.0)); ids, cnt = np.unique(cut[cut >= 0], return_counts=True)
        for k in ids:
            m = cut == k
            if V[m][:, 2].min() > 1.2 and V[m][:, 1].mean() > .07: lock |= m
    top = (whole == main) & (V[:, 1] > .075) & (V[:, 2] > 1.56); lock |= top
    print('tranças', lock.sum(), 'vértices; dentes de baixo', low.sum(), '; ainda no corpo atrás:', ((whole == main) & (lock == 0) & (V[:, 1] > .12)).sum()); ZN = [1.655, 1.58, 1.50, 1.42, 1.335]; XC = [-.088, -.045, 0, .045, .088]
    for c, x in enumerate(XC): q = [next(p for w in (.022, .04, .07) for p in [V[lock & (abs(V[:, 0] - x) < .03) & (abs(V[:, 2] - z) < w)]] if len(p) > 5) for z in ZN]; HAIR.append([np.array([x, p[:, 1].mean(), z]) for p, z in zip(q, ZN)])
    print('mechas', [[round(float(n[1]), 3) for n in h] for h in HAIR])
bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
if WHO == 'stalker':
    b = eb.new('Jaw'); b.head = HINGE; b.tail = (0, -.106, 1.54); b.parent = eb['Head']
    for c, h in enumerate(HAIR):
        par = eb['Head']
        for k in range(4): b = eb.new(f'Hair{c}{k}'); b.head, b.tail = h[k], h[k + 1]; b.parent = par; par = b
for sd, sg in (('Right', 1), ('Left', -1)):
    for f, pts in FING.items():
        par = eb[sd + 'Hand']
        for k in range(3):   # três falanges; a garra vai com a última
            b = eb.new(f'{sd}{f}{k + 1}'); a, c = pts[k], pts[k + 1 if k < 2 else 4]; b.head = (a[0] * sg, a[1], a[2]); b.tail = (c[0] * sg, c[1], c[2]); b.parent = par; par = b
bpy.ops.object.mode_set(mode='OBJECT')
V = np.array([v.co[:] for v in me.data.vertices]); vg = {g.name: g for g in me.vertex_groups}
for sd, sg in (('Right', 1), ('Left', -1)):
    gi = vg[sd + 'Hand'].index; idx, co, own = SKIN[sd]; n = 0; WS = {}; sm = lambda x: float(np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1)))
    for f in FING:
        for k in range(3): vg[f'{sd}{f}{k + 1}'] = me.vertex_groups.new(name=f'{sd}{f}{k + 1}')
    for i in idx:
        p = co[i]; w0 = next((g.weight for g in me.data.vertices[i].groups if g.group == gi), 0); ws = {}; (c1, f1), (c2, f2) = own[i][:2]; b2 = .5 * (1 - sm((c2 - c1) / .012)); got = False
        for f, sh in ((f1, 1 - b2), (f2, b2)):   # na membrana os dois dedos dividem a pele
            if sh < .01: continue
            q = np.array(FING[f]); best = None
            for k in range(4):
                a, d = q[k], q[k + 1] - q[k]; l = np.linalg.norm(d); t = (p - a) @ d / l / l; tc = float(np.clip(t, 0 if k else -.6, 1 if k < 3 else 1.6)); dist = float(np.linalg.norm(p - a - d * tc))
                if best is None or dist < best[0]: best = (dist, k, tc)
            dist, k, t = best; s = k + t; near = 1 - sm((dist - REACH * .85) / (REACH * .6)) * (1 - sm((s - .45) / .4)); wd = .30
            j1, j2, j3 = sm((s + wd) / (2 * wd + .06)) * near, sm((s - .78) / .44), sm((s - 1.76) / .48); got |= j1 > .01
            for g, w in ((sd + 'Hand', 1 - j1), (f'{sd}{f}1', j1 * (1 - j2)), (f'{sd}{f}2', j1 * j2 * (1 - j3)), (f'{sd}{f}3', j1 * j2 * j3)): ws[g] = ws.get(g, 0) + w * sh
        n += got; WS[i] = (ws, w0, 1 - sm((s - .55) / .5))
    rep, adj = NEIGH[sd]; cur = {rep[i]: v for i, v in WS.items() if rep[i] == i}; cur.update({rep[i]: v for i, v in WS.items() if rep[i] not in cur})
    for _ in range(4):   # nos nós a pele cede junto: cada vértice puxa a média dos vizinhos (nas falanges não, para a junta continuar marcada)
        nxt = {}
        for i, (ws, w0, soft) in cur.items():
            nb = [cur[j][0] for j, _l in adj.get(i, ()) if j in cur]
            if not nb or soft < .02: nxt[i] = (ws, w0, soft); continue
            k_ = .6 * soft; keys = set(ws).union(*nb); nxt[i] = ({g: ws.get(g, 0) * (1 - k_) + k_ * sum(b.get(g, 0) for b in nb) / len(nb) for g in keys}, w0, soft)
        cur = nxt
    for i in WS:
        ws, w0, _s = cur[rep[i]]
        for g, w in ws.items():
            if w > .002 or g == sd + 'Hand': vg[g].add([i], w * WS[i][1], 'REPLACE')
    print(sd, 'dedos:', n, 'vértices de', len(idx))
# furos da malha original nas mãos (membrana entre os dedos): fechados com a pele em volta
def close_holes(lim=14):
    import bmesh
    names = {g.index: g.name for g in me.vertex_groups}; own_ = {v.index for v in me.data.vertices if any(g.weight > .05 and any(names[g.group].startswith(s + f) for s in ('Left', 'Right') for f in ('Hand', *FING)) for g in v.groups)}
    bm = bmesh.new(); bm.from_mesh(me.data); bm.verts.ensure_lookup_table(); pos = [tuple(round(c, 5) for c in v.co) for v in bm.verts]; uv = bm.loops.layers.uv.active; E, at = {}, {}
    for fc in bm.faces:
        vs = [v.index for v in fc.verts]
        for a, b in zip(vs, vs[1:] + vs[:1]): E.setdefault(frozenset((pos[a], pos[b])), []).append((a, b, fc))
    nx = {}
    for v in E.values():
        if len(v) == 1 and v[0][0] in own_ and v[0][1] in own_: a, b, fc = v[0]; nx.setdefault(pos[b], []).append((pos[a], b, fc))
    made = 0
    while nx:
        p0 = p = next(iter(nx)); loop, faces = [], []
        while p in nx and len(loop) <= lim:
            q, i, fc = nx[p].pop()
            if not nx[p]: del nx[p]
            loop.append(i); faces.append(fc); p = q
            if p == p0: break
        if p != p0 or not 3 <= len(loop) <= lim: continue
        for k in range(1, len(loop) - 1):
            tri = [bm.verts[loop[0]], bm.verts[loop[k]], bm.verts[loop[k + 1]]]
            if len({pos[v.index] for v in tri}) < 3: continue
            try: nf = bm.faces.new(tri)
            except ValueError: continue
            nf.smooth = True; nf.material_index = faces[0].material_index; made += 1
            if uv:
                for l in nf.loops:
                    o_ = next((m for m in l.vert.link_loops if m.face is not nf), None)
                    if o_: l[uv].uv = o_[uv].uv
    bm.to_mesh(me.data); bm.free(); me.data.update(); print('furos nas mãos: faces novas', made)
close_holes()
if WHO == 'stalker':
    gs = {n: me.vertex_groups.new(name=n) for n in ['Jaw'] + [f'Hair{c}{k}' for c in range(5) for k in range(4)]}; allg = list(me.vertex_groups)
    def put_w(i, ws):
        for g in list(me.data.vertices[i].groups): allg[g.group].remove([i])
        for n, w in ws.items():
            if w > .004: me.vertex_groups[n].add([i], float(w), 'REPLACE')
    for i in np.nonzero(lock)[0]:
        x, y, z = V[i]; s = float(np.interp(-z, [-q for q in ZN], range(5))); c = float(np.interp(x, XC, range(5))); c0 = min(3, int(c)); fc = ss(.15, .85, c - c0); hd = float(1 - ss(-.05, .75, s)) if z < 1.70 else 1.0; k = min(3, int(s)); f = s - k; ks = {}
        if f < .5 and k > 0: ks = {k - 1: .5 - f, k: .5 + f}
        elif f >= .5 and k < 3: ks = {k: 1.5 - f, k + 1: f - .5}
        else: ks = {k: 1.0}
        ws = {'Head': hd}
        for kk, wk in ks.items():
            for cc, wc in ((c0, 1 - fc), (c0 + 1, fc)): ws[f'Hair{cc}{kk}'] = (1 - hd) * wk * wc
        ws = dict(sorted(ws.items(), key=lambda q: -q[1])[:4]); t = sum(ws.values()); put_w(int(i), {n: w / t for n, w in ws.items()})
    nj = 0
    for i in np.nonzero((whole == main) & (lock == 0) & (V[:, 2] > 1.50) & (V[:, 1] < .02) | low)[0]:
        d = V[i] - HINGE; a = math.degrees(math.atan2(-d[2], -d[1])); w = 1.0 if low[i] else float(ss(10, 42, a) * (1 - ss(76, 100, a)) * ss(.010, .050, math.hypot(d[1], d[2])))
        if w < .01: continue
        nj += 1; ws = {allg[g.group].name: g.weight * (1 - w) for g in me.data.vertices[int(i)].groups}; ws['Jaw'] = w; put_w(int(i), ws)
    print('mandíbula', nj, 'vértices')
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
    if HAIR:
        put('Jaw', rot((1, 0, 0), p.get('jaw', 0)))
        for c in range(5):
            for k in range(4): put(f'Hair{c}{k}')
    for sd, sg, o in (('Left', 1, 'l'), ('Right', -1, 'r')):
        sh, up, fo, ha = sd + 'Shoulder', sd + 'Arm', sd + 'ForeArm', sd + 'Hand'; put(sh, rot((0, 1, 0), -sg * p[o + 'sh'][0]) @ rot((0, 0, 1), -sg * p[o + 'sh'][1])); put(up); a, b = np.linalg.norm(HEAD[fo] - HEAD[up]), np.linalg.norm(HEAD[ha] - HEAD[fo])
        E, H = ik(P[up], np.asarray(p[o + 'h'], float), a, b, p[o + 'el']); G[up] = between(G[sh] @ (HEAD[fo] - HEAD[up]), E - P[up]) @ G[sh]; put(fo); Gf = between(G[up] @ (HEAD[ha] - HEAD[fo]), H - E) @ G[up]
        Gh = frame(p[o + 'f'], p[o + 'n']) @ frame(np.array(F0) * (-sg, 1, 1), np.array(N0) * (-sg, 1, 1)).T; ax = nz(H - E); r = Gh @ Gf.T; v = np.array([r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]]); tw = math.degrees(2 * math.atan2(float(v @ ax) / 2, 1 + np.trace(r)) ) if 1 + np.trace(r) > 1e-3 else 0
        G[fo] = rot(ax, np.clip(tw, -150, 150) * .55) @ Gf; put(ha, G_=Gh); fr = frame(p[o + 'f'], p[o + 'n']); f0 = np.array(F0) * (-sg, 1, 1); n0 = np.array(N0) * (-sg, 1, 1); cax = np.cross(nz(f0), nz(n0)); u_ = HEAD[sd + 'Pinky1'] - HEAD[sd + 'Index1']; axu = np.cross(nz(f0), nz(u_ - nz(f0) * (u_ @ nz(f0))))   # o polegar cruza a palma, rumo ao mindinho
        for i, f in enumerate(ORDER):
            c = p[o + 'c'][i]; fl = float(np.clip(c / 170, 0, 1)); sp = p[o + 's'] * (1.2, .3, -.5, -1.4, 0)[i] * (1 - .75 * fl) + (-5, 0, 3, 8, 0)[i] * fl; side = nz(n0); kb = p.get(o + 'b', (0,) * 5)[i]   # abertos se separam; fechando, convergem
            for k, q in enumerate((.34, .42, .24) if f != 'Thumb' else (.25, .35, .40)):
                ax_ = cax if f != 'Thumb' else nz(cax * (.80, .40, .35)[k] + axu * (.50, .90, .90)[k]); D = rot(ax_, c * q + (kb if k == 0 else 0))
                if k == 0: D = rot(side, sp * sg) @ D
                put(f'{sd}{f}{k + 1}', D)
        th, sn, ft, to = sd + 'UpLeg', sd + 'Leg', sd + 'Foot', sd + 'ToeBase'; put(th); a, b = np.linalg.norm(HEAD[sn] - HEAD[th]), np.linalg.norm(HEAD[ft] - HEAD[sn])
        K, F = ik(P[th], np.asarray(p[o + 'k'], float), a, b, p[o + 'kn']); G[th] = between(G['Hips'] @ (HEAD[sn] - HEAD[th]), K - P[th]) @ G['Hips']; put(sn); G[sn] = between(G[th] @ (HEAD[ft] - HEAD[sn]), F - K) @ G[th]
        put(ft); toe0 = HEAD[to] - HEAD[ft]; fd = p[o + 'fd']; G[ft] = between(G[sn] @ toe0, fd) @ G[sn]; put(to)
    return G, P
GR = dict(Hips=.10, Spine02=.10, Spine01=.10, Spine=.10, neck=.075, Head=.085, head_end=.03, LeftShoulder=.08, RightShoulder=.08, LeftArm=.065, RightArm=.065)
class Hair:
    """Cada mecha é uma corrente com peso (Verlet): presa na cabeça, puxada de leve para a forma original e barrada pelas costas."""
    def __init__(s): s.x = None; s.L = [[np.linalg.norm(h[k + 1] - h[k]) for k in range(4)] for h in HAIR]
    def run(s, G, P, dt, sub=4):
        g, o = G['Head'], P['Head']; h = dt / sub; rest = lambda g, o: np.array([[o + g @ (n - HEAD['Head']) for n in c] for c in HAIR]); cap = [(P['Spine02'], P['Spine'], .118), (P['Spine'], P['neck'], .112), (P['LeftShoulder'], P['LeftArm'], .078), (P['RightShoulder'], P['RightArm'], .078)]
        if s.x is None: s.x = rest(g, o); s.v = np.zeros_like(s.x); s.g, s.o = g, o; [s.run(G, P, 1 / 60) for _ in range(60)]
        g0, o0 = s.g, s.o
        for i in range(1, sub + 1):
            f = i / sub; r = rest(g0 * (1 - f) + g * f, o0 * (1 - f) + o * f); old = s.x.copy(); s.v[:, 2:] += np.array([0, 0, -4.1]) * h; s.v *= math.exp(-h * 2.0); s.x = s.x + s.v * h; s.x[:, 0] = r[:, 0]
            for k, rate in ((1, 70), (2, 13), (3, 5), (4, 2.5)): s.x[:, k] += (r[:, k] - s.x[:, k]) * (1 - math.exp(-h * rate))
            for _ in range(3):
                for c in range(5):
                    for k in range(4):
                        d = s.x[c, k + 1] - s.x[c, k]; l = np.linalg.norm(d); e = d / max(l, 1e-6) * (l - s.L[c][k])
                        if k: s.x[c, k] += e * .35; s.x[c, k + 1] -= e * .65
                        else: s.x[c, 1] -= e
                    for k in range(1, 5):
                        for a, b, rr in cap:
                            q = b - a; m = s.x[c, k] - a - q * float(np.clip((s.x[c, k] - a) @ q / (q @ q), 0, 1)); l = np.linalg.norm(m)
                            if l < rr: s.x[c, k] += m / max(l, 1e-6) * (rr - l)
            s.v = (s.x - old) / h
        s.g, s.o = g, o
        for c in range(5):
            for k in range(4): n = f'Hair{c}{k}'; G[n] = between(g @ (HAIR[c][k + 1] - HAIR[c][k]), s.x[c, k + 1] - s.x[c, k]) @ g; P[n] = s.x[c, k]
class Hands:
    """O que a chave não desenha: cada dedo persegue a pose no seu tempo, fica para trás quando a mão acelera e passa do ponto quando ela para;
    o pulso arrasta; os dedos vizinhos vêm juntos; e com força (canal 'q') a mão treme de tensão."""
    WF, GAIN = np.array([25., 21., 18., 16., 22.]), dict(stalker=(95., 1.5), clear=(70., .8))[WHO]
    def __init__(s): s.t, s.m = 0., {}
    def run(s, p, dt):
        G, P = solve(p); s.t += dt
        for sd, o, sg in (('Left', 'l', 1), ('Right', 'r', -1)):
            H, E = P[sd + 'Hand'], P[sd + 'ForeArm']; f, n = nz(p[o + 'f']), np.asarray(p[o + 'n'], float); n = nz(n - f * (n @ f)); c = np.array(p[o + 'c'], float); q = float(p.get(o + 'q', 0)); z = 100 + 20 * sg
            c[1:4] = .80 * c[1:4] + .10 * (c[0:3] + c[2:5] * (1, 1, 0) + np.array([0, 0, c[2]])); m = s.m.get(o)
            if m is None: m = s.m[o] = dict(H=H, v=np.zeros(3), a=np.zeros(3), y=c.copy(), yv=np.zeros(5), w=np.zeros(3), wv=np.zeros(3))
            v = (H - m['H']) / dt; a = (v - m['v']) / dt; l = np.linalg.norm(a); a *= min(1, 130 / max(l, 1e-6)); m['a'] += (a - m['a']) * .55; m['H'], m['v'] = H, v; a = m['a']; w = Hands.WF * (1 + .5 * q); h = dt / 4
            tg = c + q * np.array([3.2 * nse(s.t * 10.5, z) + 4.0 * nse(s.t * 12.5, z + 1 + i) for i in range(5)])
            for _ in range(4):
                m['yv'] += (w * w * (tg - m['y']) - 2 * .58 * w * m['yv'] - Hands.GAIN[0] * float(a @ n) * np.array([1, 1.05, 1.1, 1.15, .6])) * h; m['y'] += m['yv'] * h
                m['wv'] += (330 * -m['w'] - 2 * .55 * 18.2 * m['wv'] - Hands.GAIN[1] * np.cross(f, a)) * h; m['w'] += m['wv'] * h
            k = float(p.get(o + 'pin', 0)); m['w'] *= 1 - k; m['wv'] *= 1 - k; m['y'] += (tg - m['y']) * k   # presa a alguma coisa: quem manda é o contato
            m['y'] = np.clip(m['y'], -34, 205); l = np.linalg.norm(m['w']); m['w'] *= min(1, .55 / max(l, 1e-6)); R = rot(m['w'], math.degrees(np.linalg.norm(m['w']))) if l > 1e-4 else np.eye(3); f, n = R @ f, R @ n
            fo = nz(H - E); an = math.degrees(math.acos(np.clip(fo @ f, -1, 1)))
            if an > 66: ax = np.cross(fo, f); D = rot(ax, 66 + (an - 66) * .35 - an); f, n = D @ f, D @ n   # pulso de gente não dobra mais que isso
            if WHO == 'clear' and H[2] < .16:   # rente ao chão a mão deita: os nós e a palma ficam por cima da pedra
                if H[2] < .030: p[o + 'h'] = np.asarray(p[o + 'h'], float) + np.array([0, 0, .030 - H[2]])
                low = (.017 - max(.030, H[2])) / .082
                if f[2] < low: g_ = nz(np.array([f[0], f[1], 0]) + 1e-5); f = g_ * math.sqrt(max(0, 1 - low * low)) + np.array([0, 0, low]); n = nz(n - f * (n @ f))
            p[o + 'f'], p[o + 'n'], p[o + 'c'] = f, n, m['y'].copy(); p[o + 's'] = p[o + 's'] + .035 * float(np.clip(np.abs(a @ np.cross(f, n)), 0, 100))
        if WHO == 'clear':   # a ponta do dedo não entra no piso
            for _ in range(5):
                G, P = solve(p); ok = True
                for sd, o, sg in (('Left', 'l', 1), ('Right', 'r', -1)):
                    if P[sd + 'Hand'][2] > .22: continue
                    for i, f in enumerate(ORDER):
                        b = f'{sd}{f}3'; e = np.array(FING[f][4]) * (sg * -1, 1, 1); tip = P[b] + G[b] @ (e - HEAD[b])
                        if tip[2] < .004: p[o + 'c'][i] += -9 if p[o + 'n'][2] < 0 else 9; ok = False
                if ok: break
        return p
def bake(name, fn, length, ground=False):
    hair = Hair() if HAIR else None; hands = Hands()
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act; n = int(round(length * FPS)); last = {}
    for b in NAMES: arm.pose.bones[b].rotation_mode = 'QUATERNION'
    low = 9
    for _ in range(40): hands.run(dict(fn(0)), 1 / FPS)
    for fr in range(n + 1):
        q0 = hands.run(dict(fn(fr / FPS)), 1 / FPS); G, P = solve(q0); W = {}
        if ground:   # deitada: nada do tronco nem da cabeça passa do chão
            dz = max(0.0, max(r - P[b][2] for b, r in GR.items())); add(q0, "hip", (0, 0, dz)); G, P = solve(q0)
        if hair: hair.run(G, P, 1 / FPS)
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

# ---------------------------------------------------------------- a criatura na porta (0 = a porta começa a abrir); o arremesso, com os dois já dentro da sala, está no ritual_throw.py
if WHO == 'stalker':
    foot = dict(lb=(0, 0, 0, 0, 0), rb=(0, 0, 0, 0, 0), lq=0., rq=0., lk=(.13, -.06, .125), rk=(-.13, .12, .125), lkn=(.25, -1, 0), rkn=(-.25, -1, 0), lfd=(.2, -1, -.85), rfd=(-.25, -1, -.85))
    S0 = dict(hip=(0, .10, -.17), hrot=(20, 0, 0), spine=(40, 0, 0), neck=(0, 0, 0), head=(-42, 0, 0), lsh=(0, 10), rsh=(0, 10), lh=(.36, -.42, .50), rh=(-.36, -.40, .52), lel=(1, .7, .2), rel=(-1, .7, .2), lf=(-.12, -.35, -1), rf=(.12, -.35, -1), ln=(-1, 0, -.1), rn=(1, 0, -.1), lc=(10, 14, 18, 22, 5), rc=(10, 14, 18, 22, 5), ls=4, rs=4, jaw=0, **foot)
    # A porta em metros reais (s para o lado, d para fora da sala, h altura) → este espaço: a criatura é 2,4x maior e está 2,05 m atrás do vão, 0,52 m abaixo do piso (NightmareRitual.Begin).
    Dr = lambda s, d, h: (s / 2.4, (d - 2.05) / 2.4, (h + .52) / 2.4)
    # A pega foi resolvida contra a moldura de verdade (vão 1,15 m, batente 19 cm, guarnição 10 cm): palma no batente, dedos por cima da guarnição e as garras presas atrás da borda dela.
    GRAB, S0 = 1.34, Pz(S0, lpin=0)
    grip = dict(lh=Dr(.546, .176, 2.06), lf=(-.017, -.792, .359), ln=(.95, -.229, -.208), lc=(47, 66, 57, 88, 128), lb=(53, 33, 35, -8, -36), ls=13, lel=(1, .55, -.35), lq=.12, lpin=1)
    wide = dict(lc=(-14, -10, -6, -4, -8), lb=(-16, -18, -18, -20, -14), ls=20)
    dark = Pz(S0, hip=(-.01, .09, -.16), spine=(34, -3, 4), head=(-36, -12, -4))
    coil = Pz(dark, hip=(-.03, .08, -.15), spine=(33, -8, 16), head=(-32, -22, -6), lsh=(4, 30), lh=Dr(.02, .60, 1.72), lf=(-.62, -.55, .10), ln=(.10, .25, -.96), lel=(1, .35, -.10), jaw=6, lc=(46, 54, 60, 66, 40), lb=(-10, -10, -12, -14, -8), ls=12)
    reach = Pz(coil, hip=(.00, .02, -.14), spine=(38, 0, 4), head=(-30, -10, -2), lsh=(12, 14), lh=Dr(.42, .24, 2.00), lf=(-.10, -.95, .20), ln=(.90, -.30, -.30), lel=(1, .55, -.20), **wide)
    hit = Pz(reach, hip=(.02, -.05, -.16), spine=(45, 3, -2), head=(-33, -2, 2), lsh=(10, 28), jaw=8, **grip)
    fall = Pz(hit, hip=(.045, -.135, -.205), spine=(53, 7, -10), head=(-36, 6, 7), lsh=(14, 34), rh=(-.33, -.46, .50), jaw=12)
    look = Pz(hit, hip=(.03, -.09, -.18), spine=(47, 5, -6), head=(-47, 14, 4), rh=(-.33, -.44, .56), jaw=13); tilt = Pz(look, hip=(.035, -.11, -.185), spine=(48, 6, -7), head=(-48, 28, 6))
    rise = Pz(tilt, jaw=12, rh=(-.19, -.72, .90), rel=(-1, .6, .35), rf=(.05, -.55, -.85), rn=(.35, .2, -.9), rc=(58, 66, 72, 76, 36), rb=(-14, -12, -12, -14, -8), rs=8, rq=.2, rsh=(9, 14), spine=(45, 3, 2), head=(-45, 22, 0))
    fwd = Pz(rise, rh=(-.09, -.93, 1.15), rel=(-1, .2, -.45), rf=(.08, -.95, -.32), rn=(.15, -.30, -.95), rc=(44, 62, 68, 70, 34), rb=(-24, -22, -22, -26, -14), rs=15, rq=.45, jaw=16, rsh=(12, 20), spine=(43, 0, 7), head=(-44, 13, -4))
    point = Pz(fwd, jaw=25, lq=.42, lc=(52, 72, 63, 94, 133), rh=(-.05, -.95, 1.21), rf=(.06, -1, -.16), rn=(.25, -.14, -.95), rc=(2, 128, 142, 150, 132), rb=(-6, -8, -6, -4, 0), rs=5, rq=.9, head=(-46, 7, -6), hip=(.02, -.125, -.18))
    lift1 = Pz(point, rh=(-.04, -.91, 1.31), rf=(.07, -1, .06), rn=(.30, .06, -.95), head=(-52, -6, -4), spine=(39, -2, 6), rsh=(16, 20))
    f = curve({0: dark, .62: Pz(dark, lh=Dr(.50, .95, 1.20), lsh=(4, 8), lc=(24, 30, 36, 42, 18)), 1.06: coil, 1.15: Pz(coil, lh=Dr(-.02, .62, 1.70)), 1.25: reach, GRAB: hit, 1.47: fall, 1.86: Pz(look, head=(-40, 6, 5)), 2.25: look, 2.55: tilt, 3.15: rise, 3.75: fwd, 4.12: Pz(fwd, rc=(30, 52, 56, 58, 24), rb=(-30, -28, -28, -32, -18), rs=18, rq=.8, jaw=18), 4.36: point, 4.9: Pz(point, rh=(-.04, -.93, 1.25), jaw=18), 5.7: lift1, 6.6: lift1})
    def fn(t):
        p = f(t); br = math.sin(t * 2 * math.pi * .30); eff = float(np.interp(t, [4.3, 4.6, 7.8, 8.3, 9, 10], [0, 1, 1.6, 1.8, .5, 0])); free = float(np.interp(t, [GRAB - .3, GRAB - .05], [1, 0])); jolt = math.exp(-max(0, t - GRAB) * 7) * (t >= GRAB)
        add(p, 'spine', (1.6 * br + .8 * nse(t * .8, 1) + .5 * eff * nse(t * 9, 2), 1.2 * nse(t * .6, 3), 1.2 * nse(t * .5, 4))); add(p, 'head', (1.4 * nse(t * 1.1, 5) - br + .9 * eff * nse(t * 11, 6) + 5 * jolt * math.sin((t - GRAB) * 38), 2.0 * nse(t * .7, 7) + 1.2 * eff * nse(t * 8, 16), 1.6 * nse(t * .9, 8) + 4 * jolt * math.sin((t - GRAB) * 31))); add(p, 'hip', (.008 * nse(t * .5, 9), .008 * nse(t * .4, 10), .006 * br))
        # presa na madeira, a mão não flutua: só a tensão corre pelos dedos, e eles afundam mais um pouco a cada aperto
        grab = 3.5 * float(np.interp(t, [1.9, 2.1, 2.5, 2.8], [0, 1, 1, .3])); add(p, 'rh', np.array([nse(t * 10, 11), nse(t * 9, 12), nse(t * 12, 13)]) * .0055 * eff + np.array([nse(t * .7, 14), 0, nse(t * .8, 15)]) * .008); add(p, 'lh', np.array([nse(t * .6, 17), nse(t * .5, 18), .5 * nse(t * .7, 19)]) * .016 * free)
        add(p, 'lc', [6 * free * nse(t * 1.3, 20 + i) + (1 - free) * (grab * (1, .8, .6, 1, .7)[i] + 2.2 * eff * max(0, nse(t * 1.1, 30))) for i in range(5)]); add(p, 'rc', [0 if i == 0 and t > 4.2 else 3 * nse(t * 1.6, 40 + i) for i in range(5)]); p['jaw'] = max(0, p['jaw'] + 2.2 * nse(t * 12, 61) * float(np.interp(p['jaw'], [6, 16], [0, 1])))
        p['lpin'] = float(np.interp(t, [GRAB - .03, GRAB + .08], [0, 1])); return p
    bake('Telecinese', fn, 6.6); SHOTS = [('Telecinese', t) for t in (0, 1.06, 1.25, 1.34, 1.47, 2.2, 3.15, 4.4, 5.6)]; EYES = [((-1.3, -1.5, 1.35), (-.12, -.85, 1.05)), ((.25, -3.4, .85), (0, 0, .95))]

# ---------------------------------------------------------------- a Clear
else:
    legs = dict(lb=(0, 0, 0, 0, 0), rb=(0, 0, 0, 0, 0), lq=0., rq=0., lk=(.10, .01, .125), rk=(-.10, .03, .125), lkn=(.05, -1, 0), rkn=(-.05, -1, 0), lfd=(.12, -1, -1.05), rfd=(-.12, -1, -1.05))
    S0 = dict(hip=(0, 0, -.01), hrot=(0, 0, 0), spine=(3, 0, 0), neck=(0, 0, 0), head=(4, 0, 0), lsh=(0, 0), rsh=(0, 0), lh=(.27, -.04, .87), rh=(-.27, -.04, .87), lel=(.5, 1, -.2), rel=(-.5, 1, -.2), lf=(0, -.12, -1), rf=(0, -.12, -1), ln=(-1, 0, 0), rn=(1, 0, 0), lc=(18, 22, 26, 30, 14), rc=(18, 22, 26, 30, 14), ls=2, rs=2, **legs)
    star = dict(hip=(0, 0, -.785), hrot=(-90, 0, 0), spine=(-3, 0, 0), neck=(0, 0, 0), head=(4, 0, 16), lsh=(0, 0), rsh=(0, 0), lh=(.645, .44, .045), rh=(-.65, .41, .045), lel=(.2, -.4, -1), rel=(-.2, -.4, -1), lf=(.95, .16, -.03), rf=(-.95, .10, -.03), ln=(0, 0, 1), rn=(0, .1, 1), lc=(26, 34, 40, 44, 16), rc=(22, 28, 38, 46, 20), ls=4, rs=5, lk=(.39, -.665, .065), rk=(-.42, -.645, .065), lkn=(.3, 0, 1), rkn=(-.3, 0, 1), lfd=(.55, -.25, .95), rfd=(-.65, -.2, .9))
    BR = lambda t, r: .5 - .5 * math.cos(2 * math.pi * t * r)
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
    SHOTS = [('Lie', 2.3)] + [('Scream', t) for t in (.35, 1.5, 2.6, 3.7, 6.5)]; EYES = [((-3.0, -1.6, 1.0), (0, 0, .75)), ((0.001, 0, 4.2), (0, 0, 0))]

exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'ritual_throw.py'), encoding='utf-8').read(), 'ritual_throw.py', 'exec'))

if PREV:
    os.makedirs(PREV, exist_ok=True); sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'MATCAP'; sc.display.shading.show_cavity = True; sc.render.resolution_x = 330; sc.render.resolution_y = 330; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 42
    bpy.ops.mesh.primitive_plane_add(size=8); fl = bpy.context.object; ac = {n: a for n, a, _ in CL}; i = 0
    for n, t in SHOTS:
        arm.animation_data.action = ac[n]; arm.animation_data.action_slot = ac[n].slots[0]; sc.frame_set(int(round(t * FPS)))
        for j, (eye, at) in enumerate(EYES): cam.location = eye; cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{PREV}/{j}_{i:02d}.png'; bpy.ops.render.render(write_still=True)
        i += 1
    bpy.data.objects.remove(fl)
if os.environ.get('CACHE'): bpy.ops.wm.save_as_mainfile(filepath=os.environ['CACHE'])
if WHO == 'stalker':   # o olho da testa: a pele se abre, os ossos dizem onde fica o globo
    exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'stalker_eye.py'), encoding='utf-8').read(), 'stalker_eye.py', 'exec')); K = make(arm, me); bones(arm, K)
arm.name = 'Armature'; me.name = 'char1'; bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); me.select_set(True); bpy.context.view_layer.objects.active = arm; arm.animation_data.action = CL[0][1]; sc.frame_set(0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_step=1.0, mesh_smooth_type='FACE', use_mesh_modifiers=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL'); print('FEITO', WHO)
