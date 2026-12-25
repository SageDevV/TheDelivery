"""O olho no meio do crânio da criatura (2026-12-25). Executado pelo build_ritual_actors.py (WHO=stalker), depois dos clipes e antes de exportar.
A pele da testa é a mesma (UV e textura): a região é refinada, alisada, cortada numa fenda e ganha a beira das pálpebras (material 'EyeFlesh').
Em repouso o crânio é liso, como sempre foi. As formas: Incha (o globo empurra a pele e as pregas aparecem), Cima50/Cima100 e Baixo50/Baixo100
(as pálpebras giram em volta do globo; a de 50 mantém o arco). O globo é outro arquivo (build_stalker_eyeball.py); o centro sai em RitualEye.txt."""
import bpy, bmesh, math, numpy as np
from mathutils.bvhtree import BVHTree
from mathutils import Vector, Matrix

M = .77      # a escala do olho: as medidas abaixo são multiplicadas por ela
Z0, RB, HALF, LID, PUSH = 1.693, .0420, .0310, .0032, .0050   # altura na testa, raio do globo, meia largura da fenda, espessura da pálpebra, quanto o globo sai do crânio
UP, LOW = 37., 19.                                            # graus que cada pálpebra gira quando escancara

def sm(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)
def _h(i, j): return np.modf(np.abs(np.sin(i * 127.1 + j * 311.7) * 43758.5453))[0]
def noise(x, y):
    i, j = np.floor(x), np.floor(y); a, b = x - i, y - j; a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    return (_h(i, j) * (1 - a) + _h(i + 1, j) * a) * (1 - b) + (_h(i, j + 1) * (1 - a) + _h(i + 1, j + 1) * a) * b

def carve(me):
    tree = BVHTree.FromPolygons([v.co[:] for v in me.data.vertices], [p.vertices[:] for p in me.data.polygons]); hit = lambda x, z: tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0]
    G = [hit(x, z) for x in np.arange(-.060, .0601, .003) for z in np.arange(Z0 - .052, Z0 + .062, .003)]; G = np.array([h[:] for h in G if h and h.y < -.085]); P = np.array(hit(0, Z0)[:])
    # a inclinação da testa ali, e a superfície lisa (polinômio) por onde a pele refinada passa
    q = G[np.linalg.norm(G - P, axis=1) < .022]; dz = q[:, 2] - P[2]; c = np.linalg.lstsq(np.column_stack([np.ones(len(q)), q[:, 0], dz, q[:, 0] ** 2, dz ** 2]), q[:, 1], rcond=None)[0]; al = math.atan(c[2])
    n, U, X = M * np.array([0, -math.cos(al), math.sin(al)]), M * np.array([0, math.sin(al), math.cos(al)]), np.array([M, 0, 0]); loc = lambda p: np.column_stack([(p - P) @ X, (p - P) @ U, (p - P) @ n]) / M ** 2; lc = lambda p, ax: float((np.array(p[:]) - P) @ ax) / M ** 2
    L = loc(G); pw = [(i, j) for i in range(0, 7, 2) for j in range(7 - i)]; basis = lambda u, v: np.column_stack([(np.clip(u, -.08, .08) / .06) ** i * (np.clip(v, -.075, .085) / .06) ** j for i, j in pw]); wt = np.exp(-(L[:, 0] ** 2 + L[:, 1] ** 2) / .055 ** 2)
    co = np.linalg.lstsq(basis(L[:, 0], L[:, 1]) * wt[:, None], L[:, 2] * wt, rcond=None)[0]; fit = lambda u, v: basis(u, v) @ co; er = np.abs(fit(L[:, 0], L[:, 1]) - L[:, 2]) * M * 1000
    print('OLHO testa', np.round(P, 4), 'inclinação %.1f°' % math.degrees(al), 'erro da superfície: miolo %.2f mm, beira %.2f mm' % (er[wt > .6].mean(), er[(wt < .6) & (wt > .25)].mean()))
    slit = lambda u: -.0050 + .0060 * (u / HALF) ** 2          # a linha da fenda: uma curva para baixo, como um olho fechado
    r_ = lambda l: np.sqrt((l[:, 0] / .064) ** 2 + ((l[:, 1] - .004) / .056) ** 2)

    bm = bmesh.new(); bm.from_mesh(me.data); tag = bm.verts.layers.float_vector.new('olho'); dl = bm.verts.layers.deform.verify(); uvl = bm.loops.layers.uv.active; bm.verts.ensure_lookup_table(); W = lambda vs: loc(np.array([v.co[:] for v in vs]))
    def skin(vs, lim=.014): l = W(vs); return l, r_(l), abs(l[:, 2] - fit(l[:, 0], l[:, 1])) < lim
    for rad in (1.34, 1.16, 1.0):      # três passadas, cada uma num raio menor: de 10 mm para pouco mais de 1 mm
        vs = list(bm.verts); l, r, ok = skin(vs); inn = {v for v, a, b in zip(vs, r, ok) if a < rad and b}; bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.verts[0] in inn and e.verts[1] in inn], cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    vs = list(bm.verts); l, r, ok = skin(vs)
    for v, a, b, k in zip(vs, l, r, ok):
        if k and b < 1.3: w = float(1 - sm((b - .85) / .45)); a = a.copy(); a[2] += (fit(a[None, 0], a[None, 1])[0] - a[2]) * w; v.co = P + X * a[0] + U * a[1] + n * a[2]
    # a fenda: endireita a curva, corta no plano, entorta de volta
    vs = list(bm.verts); l, r, ok = skin(vs, .006); reg = [(v, a) for v, a, b, k in zip(vs, l, r, ok) if k and b < 1.15]; rs = {v for v, _ in reg}
    for v, a in reg: v.co = v.co - Vector(U * slit(np.clip(a[0], -.05, .05)))
    def cut(o, no, sel):
        fs = [f for f in bm.faces if all(v in rs for v in f.verts) and sel(W(f.verts))]; g = fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}); q = bmesh.ops.bisect_plane(bm, geom=g, dist=1e-5, plane_co=Vector(o), plane_no=Vector(no).normalized()); rs.update(x for x in q['geom_cut'] if isinstance(x, bmesh.types.BMVert)); return q['geom_cut']
    for s in (-1, 1): cut(P + X * s * HALF, X, lambda w: abs(w[:, 1]).min() < .004 and abs(w[:, 0] - s * HALF).max() < .006)
    cut(P, U, lambda w: w[:, 1].min() <= 1e-4 and w[:, 1].max() >= -1e-4 and abs(w[:, 0]).min() < HALF)
    bm.edges.ensure_lookup_table(); on = lambda v: abs(lc(v.co, U)) < 3e-5 and abs(lc(v.co, X)) < HALF + 3e-5
    rim = [e for e in bm.edges if e.verts[0] in rs and e.verts[1] in rs and on(e.verts[0]) and on(e.verts[1])]; rimset = set(rim); xs = sorted({round(lc(v.co, X), 5) for e in rim for v in e.verts}); vv = {v for e in rim for v in e.verts}; print('OLHO fenda', len(rim), 'arestas', len(vv), 'vértices de', xs[0], 'a', xs[-1], 'pontas', sum(1 for v in vv if sum(e in rimset for e in v.link_edges) == 1)); assert len(rim) > 20
    bmesh.ops.split_edges(bm, edges=rim); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    # quem é de cima e quem é de baixo
    hasr = [e for e in bm.edges if len(e.link_faces) == 1 and on(e.verts[0]) and on(e.verts[1])]; side_ = {}; es = {}
    for e in hasr:
        s = 1 if lc(np.mean([v.co[:] for v in e.link_faces[0].verts], axis=0), U) > 0 else -1; es[e] = s
        for v in e.verts: side_.setdefault(v, set()).add(s)
    corner = {v for v, s in side_.items() if len(s) > 1}; side_ = {v: (0 if v in corner else next(iter(s))) for v, s in side_.items()}
    for v in [v for v in bm.verts if v.is_valid and (v in rs or v in side_)]: a = lc(v.co, X); v.co = v.co + Vector(U * slit(np.clip(a, -.05, .05)))
    # a beira: vira para dentro e segue por baixo, encostada no globo
    C = P + n * (PUSH - RB); slot = len(me.data.materials); fl = bpy.data.materials.new('EyeFlesh'); me.data.materials.append(fl); bm.verts.ensure_lookup_table()
    ring = [e for e in hasr]; steps = 7; hd = me.vertex_groups['Head'].index
    for v in side_: v[tag] = (side_[v], 0, 0)
    prev = {(v, s): v for v in side_ for s in ((side_[v],) if side_[v] else (1, -1))}
    for k in range(1, steps + 1):
        nxt = {}
        for (v, s), p in prev.items(): w = bm.verts.new(v.co); w[tag] = (s, k / steps, 0); w[dl][hd] = 1.0; nxt[(v, s)] = w
        for e in ring:
            lp = next(l for l in e.link_faces[0].loops if l.edge == e); a, b = lp.link_loop_next.vert, lp.vert; s = es[e]; q = [prev[(a, s)], prev[(b, s)], nxt[(b, s)], nxt[(a, s)]]
            f = bm.faces.new(q); f.material_index = slot; f.smooth = True
            for lp in f.loops: src = a if lp.vert in (q[0], q[3]) else b; lp[uvl].uv = (lc(src.co, X) / HALF * .5 + .5, (k - (1 if lp.vert in q[:2] else 0)) / steps * .5 + (.5 if s > 0 else 0))
        prev = nxt
    for e in ring: e.smooth = False
    bm.normal_update(); return bm, dict(P=P, n=n, U=U, X=X, C=C, fit=fit, slit=slit, loc=loc, r_=r_, tag=tag, slot=slot)

def shape(me, bm, K):
    """Escreve a malha em repouso e as cinco formas."""
    P, n, U, X, C, fit, slit, loc, r_ = (K[k] for k in ('P', 'n', 'U', 'X', 'C', 'fit', 'slit', 'loc', 'r_')); bm.verts.ensure_lookup_table(); co = np.array([v.co[:] for v in bm.verts]); T = np.array([v[K['tag']][:] for v in bm.verts]); l = loc(co); u, v = l[:, 0], l[:, 1]; r = r_(l)
    skin = (abs(l[:, 2] - fit(u, v)) < .004) & (r < 1.0) | (T[:, 1] > 0) | (T[:, 0] != 0); lip = T[:, 1] > 0; rs = np.where(skin)[0]
    Cu = loc(C[None])[0]; e = (v - slit(u)); base = fit(u, v)
    # Incha: o globo com a pálpebra por cima, mais as pregas
    d2 = u * u + (v - Cu[1]) ** 2; sph = Cu[2] + np.sqrt(np.maximum((RB + LID) ** 2 - d2, 0)); k_ = .0045; h = np.clip(.5 + .5 * (sph - base) / k_, 0, 1); blob = base * (1 - h) + sph * h + k_ * h * (1 - h); blob = np.where(d2 < (RB + LID) ** 2 * .98, np.maximum(blob, base), base)
    out = 1 - sm((r - .55) / .40); lift = (blob - base) * out; e1 = e + .0012 * (noise(u * 160, v * 160) - .5) * 2
    along = np.clip(1 - (u / (HALF * 1.45)) ** 2, 0, 1); fold = np.zeros(len(u))
    for at, amp, wd in ((.0040, .0010, .0013), (.0105, .0021, .0030), (.0178, .0013, .0028), (.0250, .0008, .0026)): c = at * (.35 + .65 * along); fold += amp * np.exp(-((e1 - c) / wd) ** 2) * along ** .6      # pregas de cima
    for at, amp, wd in ((-.0036, .0009, .0012), (-.0095, .0018, .0027), (-.0160, .0010, .0026)): c = at * (.35 + .65 * along); fold += amp * np.exp(-((e1 - c) / wd) ** 2) * along ** .6
    ang = np.arctan2(e, np.abs(u) - HALF * .92); dc = np.hypot(np.abs(u) - HALF * .92, e); crow = (.5 + .5 * np.cos(ang * 11 + 3 * noise(u * 90 + 5, v * 90))) ** 3 * np.exp(-((dc - .011) / .008) ** 2) * (np.abs(u) > HALF * .8); fold += .0011 * crow      # pés de galinha
    fold += .00055 * noise(u * 420, v * 420) * np.exp(-(e / .02) ** 2) * along; lift = lift + fold * out
    need = np.where(d2 < (RB + LID) ** 2 * .98, sph - .0012 - (base + lift), 0); lift = lift + np.clip(need, 0, None) * (1 - sm((r - .93) / .07))      # em lugar nenhum a pele fica dentro do globo
    swell = base + lift
    print('OLHO globo fora do crânio liso na beira da região: %.2f mm' % (1000 * M * np.max(np.where((r > .93) & (r < 1.0) & skin & (T[:, 1] == 0), sph - LID - base, -1))))
    def lids(bul, up, lo):
        """bul 0..1 inchaço, up/lo 0..1 abertura -> posições no espaço do mundo"""
        w = base + (swell - base) * bul; q = np.column_stack([u, v, w]); cz = Cu[2] - (1 - bul) * (PUSH + .003); g = np.clip(1 - (u / HALF) ** 2, 0, 1) ** .62
        top = np.where(T[:, 0] != 0, T[:, 0] > 0, e > 0); topw = np.where(lip | (T[:, 0] != 0), 1, np.where(e > 0, 1 - sm(np.abs(e) / .046), 1 - sm(np.abs(e) / .036))); th = np.radians(np.where(top, UP * up, -LOW * lo)) * g * topw
        th = np.where(T[:, 0] == 0, np.where(lip | (np.abs(e) < 1e-6), 0, th), th)
        # a beira: k=0 na pele; arredonda, desce a espessura e corre por baixo da pálpebra
        k = T[:, 1]; s = T[:, 0]; rr = np.hypot(q[:, 1] - Cu[1], q[:, 2] - cz); a = np.arctan2(q[:, 1] - Cu[1], q[:, 2] - cz); inn = np.sqrt(np.maximum((RB + .0004) ** 2 - u * u, .02 ** 2)); prof = np.array([0, .10, .42, .85, 1, 1, 1, 1]); slide = np.array([0, -.0005, -.0010, -.0006, .0012, .0060, .0130, .0200]); kk = k * 7
        d = np.interp(kk, range(8), prof); sl = np.interp(kk, range(8), slide); sl = np.where(bul > .5, sl, np.maximum(sl, 0) + .0004 * np.minimum(kk, 1)); rr = np.where(lip, rr + (np.minimum(inn, rr) - rr) * d, rr); a = np.where(lip, a + s * sl / .042 * np.clip(g * 1.6, .15, 1) * (1 if up + lo > 0 or bul > .5 else 1), a) + th
        fat = np.where(lip, 0, np.sin(np.pi * np.clip(np.abs(e) / .030, 0, 1)) * .0026 * g * np.where(top, up, lo * .7)); rr = rr + fat      # a pele empurrada junta e engorda
        q[:, 1] = Cu[1] + np.sin(a) * rr; q[:, 2] = cz + np.cos(a) * rr; return P + q[:, :1] * X + q[:, 1:2] * U + q[:, 2:3] * n
    rest = lids(0, 0, 0); F = dict(Incha=lids(1, 0, 0)); F['Cima50'] = rest + lids(1, .5, 0) - F['Incha']; F['Cima100'] = rest + lids(1, 1, 0) - F['Incha']; F['Baixo50'] = rest + lids(1, 0, .5) - F['Incha']; F['Baixo100'] = rest + lids(1, 0, 1) - F['Incha']
    def gap(p): q = loc(p)[rs]; k = (T[rs, 1] == 0) & (q[:, 2] > Cu[2] + .010); return 1000 * M * float((np.linalg.norm(q[k] - Cu, axis=1) - RB * .985).min())
    print('OLHO folga entre a pele e o globo (mm):', {n: round(gap(p), 2) for n, p in (('fechado', lids(1, 0, 0)), ('meio', lids(1, .5, .5)), ('aberto', lids(1, 1, 1)))})
    for i in rs: bm.verts[i].co = rest[i]
    for v_ in bm.verts: pass
    bm.normal_update(); bm.verts.layers.float_vector.remove(K['tag']); bm.to_mesh(me.data); bm.free(); me.data.update()
    N = np.zeros(len(me.data.loops) * 3); me.data.corner_normals.foreach_get('vector', N); N = N.reshape(-1, 3); vi = np.zeros(len(me.data.loops), int); me.data.loops.foreach_get('vertex_index', vi); pr = np.repeat([p.material_index == K['slot'] for p in me.data.polygons], [p.loop_total for p in me.data.polygons])
    VN = np.zeros((len(rest), 3))
    for p in me.data.polygons:
        a, b, c = p.vertices[0], p.vertices[1], p.vertices[2]
        if skin[a] or skin[b] or skin[c]:
            fn = np.cross(rest[b] - rest[a], rest[c] - rest[a])
            for q in p.vertices:
                if p.material_index != K['slot'] or lip[q]: VN[q] += fn
    rk = {}
    for i in np.where((T[:, 0] != 0) & ~lip)[0]: rk.setdefault(tuple(np.round(rest[i], 5)), []).append(i)      # fechada, a fenda não pode aparecer: os dois lados têm a mesma normal
    for q in rk.values(): VN[q] = VN[q].sum(0)
    VN /= np.maximum(np.linalg.norm(VN, axis=1), 1e-12)[:, None]; w = np.where(skin, 1 - sm((r - .78) / .2), 0); w = np.where(lip | (T[:, 0] != 0), 1, w)[vi][:, None]; N = N * (1 - w) + VN[vi] * w; me.data.normals_split_custom_set((N / np.linalg.norm(N, axis=1)[:, None]).tolist())
    # a pele em volta do olho é só da cabeça: com um resto de pescoço ou mandíbula ela andava e o globo a atravessava
    gn = {g.index: g.name for g in me.vertex_groups}; hg = me.vertex_groups['Head']; worst = 0.
    for i in np.where(skin | (r < 1.15) & (abs(l[:, 2] - fit(u, v)) < .012))[0]:
        i = int(i); w = 1. if lip[i] or T[i, 0] != 0 else float(1 - sm((r[i] - .82) / .33)); ws = {g.group: g.weight for g in me.data.vertices[i].groups}; oth = 1 - ws.get(hg.index, 0) / max(1e-6, sum(ws.values())); worst = max(worst, oth if r[i] < .8 else 0)
        if w <= 0 or oth < 1e-4: continue
        for g, x in ws.items():
            if g != hg.index: me.vertex_groups[gn[g]].add([i], x * (1 - w), 'REPLACE')
        hg.add([i], ws.get(hg.index, 0) * (1 - w) + w, 'REPLACE')
    print('OLHO maior peso alheio à cabeça na pele do olho: %.2f' % worst)
    me.shape_key_add(name='Basis', from_mix=False)
    for name, p in F.items():
        kb = me.shape_key_add(name=name, from_mix=False); kb.slider_min = -1; kb.slider_max = 2; kb.value = 0.0      # o Blender cria a forma ligada: no FBX a testa viria aberta
        for i in rs: kb.data[i].co = p[i]
    print('OLHO', len(rs), 'vértices de', len(me.data.vertices), 'formas', list(F)); return F

def make(arm, me):
    bm, K = carve(me); shape(me, bm, K); return K

def bones(arm, K):
    """Três ossos sem animação, filhos da cabeça: o centro do globo, a frente e o alto. Deles saem o eixo e o tamanho no Unity."""
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones; n, U = K['n'] / M, K['U'] / M
    for name, at in (('Eye', K['C']), ('EyeFront', K['C'] + n * RB * M), ('EyeTop', K['C'] + U * RB * M)): b = eb.new(name); b.head = Vector(at); b.tail = Vector(at + n * .02); b.parent = eb['Head']; b.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
