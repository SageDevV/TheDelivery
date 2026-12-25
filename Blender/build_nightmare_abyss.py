"""Prólogo (Nightmare): a beira do abismo (2026-12-23). blender -b --python build_nightmare_abyss.py -- <saida.fbx> <texturas> [previas]
Corredor ARREBENTADO em camadas: revestimento (tinta/piso) quebra antes, tijolo sai em fiadas, concreto com agregado e ferragem torta.
Eixos: +Y = para fora (Unity -Z, o abismo), +Z = cima, origem no piso, no meio do corredor, no fim da construção. UV em metros (reboco 1 = 2 m, petróleo 1 = 1,2 m).
"""
import bpy, bmesh, sys, math, random, os, numpy as np
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index("--") + 1:]; FBX, SURF = A[:2]; PREV = A[2] if len(A) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection; MT = {}; OBS = []
W, H = 3.40, 5.30; DIV = {"NmPlasterPeel": 2, "NmPetrolPeel": 1.2}
def mat(n): MT.setdefault(n, bpy.data.materials.new(n)); return MT[n]
def noise(seed):                                    # ruído 1D/2D suave (valor, -1..1), várias oitavas
    q = random.Random(seed); T = [q.uniform(-1, 1) for _ in range(4096)]
    def n1(x, y=0.0):
        s = 0; a = .55; f = 1
        for o in range(4):
            X, Y = x * f + 37.1 * o, y * f + 11.7 * o; i, j = math.floor(X), math.floor(Y); u, v = X - i, Y - j; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v); h = lambda a_, b_: T[(a_ * 73 + b_ * 911) % 4096]
            s += a * ((h(i, j) * (1 - u) + h(i + 1, j) * u) * (1 - v) + (h(i, j + 1) * (1 - u) + h(i + 1, j + 1) * u) * v); a *= .55; f *= 2.1
        return s
    return n1
class B:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.ms = []
    def mi(s, m): s.ms.append(m) if m not in s.ms else None; return s.ms.index(m)
    def add(s, t, m, M=None, smooth=False):
        bmesh.ops.recalc_face_normals(t, faces=t.faces[:])
        if M is not None:
            bmesh.ops.transform(t, matrix=M, verts=t.verts[:])
        if t.calc_volume(signed=True) < 0: bmesh.ops.reverse_faces(t, faces=t.faces[:])      # face sempre para fora (o espelho das paredes invertia)
        me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); i = s.mi(m); d = DIV.get(m, 1)
        for f in s.bm.faces[n:]:
            f.material_index = i; f.smooth = smooth; f.normal_update(); k = max(range(3), key=lambda a: abs(f.normal[a]))
            for l in f.loops: c = l.vert.co; q = ((c.y, c.z), (c.x, c.y), (c.x, c.y))[k] if k != 1 else (c.x, c.z); l[s.uv].uv = (q[0] / d, q[1] / d)
    def box(s, x0, x1, y0, y1, z0, z1, m, bev=0.0, M=None):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0)))
        if bev: bmesh.ops.bevel(t, geom=t.edges[:], offset=bev, segments=1, profile=.5, affect='EDGES')
        s.add(t, m, M)
    def tube(s, pts, r, m, seg=8):
        t = bmesh.new(); pts = [Vector(p) for p in pts]; rings = []; up = Vector((.3, .2, 1)).normalized()
        for k, p in enumerate(pts):
            d = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized(); a = (up - d * up.dot(d)).normalized(); up = a; b = d.cross(a); rings.append([t.verts.new(p + (a * math.cos(2 * math.pi * j / seg) + b * math.sin(2 * math.pi * j / seg)) * r) for j in range(seg)])
        for r0, r1 in zip(rings, rings[1:]): [t.faces.new((r0[j], r0[(j + 1) % seg], r1[(j + 1) % seg], r1[j])) for j in range(seg)]
        t.faces.new(rings[0][::-1]); t.faces.new(rings[-1]); s.add(t, m, None, True)
    def plate(s, M, u0, u1, c0, c1, z0, z1, m, seed, rough=0.0, du=.035, K=1, r0=None):
        """placa: u ao longo da quebra, v entre as curvas c0(u) e c1(u), de z0 (face à vista) a z1; as pontas são faces de fratura"""
        n = max(2, int((u1 - u0) / du)); N = noise(seed); r0 = rough if r0 is None else r0; t = bmesh.new(); q = random.Random(seed); us = [u0 + (u1 - u0) * i / n + (q.uniform(-.3, .3) * du if 0 < i < n else 0) for i in range(n + 1)]; E = []; F = []
        for u in us:
            E.append([t.verts.new((u, c1(u) + (rough * N(u * 9, k * 1.7 + 3) if k else 0), z0 + (z1 - z0) * k / K)) for k in range(K + 1)]); F.append([t.verts.new((u, c0(u) + (r0 * N(u * 9 + 50, k * 1.7) if k else 0), z0 + (z1 - z0) * k / K)) for k in range(K + 1)])
        for i in range(n):
            t.faces.new((F[i][0], F[i + 1][0], E[i + 1][0], E[i][0])); t.faces.new((F[i][K], E[i][K], E[i + 1][K], F[i + 1][K]))
            for k in range(K): t.faces.new((E[i][k], E[i + 1][k], E[i + 1][k + 1], E[i][k + 1])); t.faces.new((F[i][k], F[i][k + 1], F[i + 1][k + 1], F[i + 1][k]))
        for i in (0, n): t.faces.new([E[i][k] for k in range(K + 1)] + [F[i][k] for k in range(K, -1, -1)])
        bmesh.ops.triangulate(t, faces=t.faces[:]); s.add(t, m, M)
    def done(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(mat(m)) for m in s.ms]; o = bpy.data.objects.new(name, me); COL.objects.link(o); OBS.append(o); return o

MF = Matrix.Identity(4)                                                                   # piso: u=x, v=y, z = 0 é a face de cima
MC = Matrix(((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, H), (0, 0, 0, 1)))                    # teto: a face à vista é a de baixo
def MW(sd): return Matrix(((0, 0, -sd, sd * W / 2), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))   # parede: u = altura, z local negativo = para dentro da parede
Z0 = lambda u: 0.0
def curve(seed, lo, amp, f=1.3, sign=1):                                                  # contorno da quebra: ondas largas + lascas
    n = noise(seed); return lambda u: sign * max(.02, lo + amp * (.5 + .75 * n(u * f + 5)) + .035 * n(u * 11 + 9))
def off(c, d, seed, amp, sign=1): n = noise(seed); return lambda u: c(u) + sign * (d + amp * (.5 + .5 * n(u * 2.6)))
def rebar(b, x, y, z, L, seed, sg=1, r=.0065):
    q = random.Random(seed); a = q.uniform(-.25, .25); dr = q.uniform(.15, 1.5); b.tube([(x + a * (L * k / 9) ** 1.5 + .012 * math.sin(k * 1.9 + seed), y + sg * L * k / 9 * (1 - .35 * min(dr, 1) * k / 9), z - dr * (L * k / 9) ** 2 * .9) for k in range(10)], r, "NmRust", 7)

def floor(b, e1, e0=None, sd=1):
    """e1/e0 = (folga, amplitude) da quebra de cada ponta; e0 None = encosta na construção"""
    y0 = 0 if e0 is None else e0[2]; y1 = e1[2] if len(e1) > 2 else 0; c = curve(sd, *e1[:2]); t1 = lambda u: y1 + c(u); k0 = Z0 if e0 is None else (lambda g: (lambda u: y0 - g(u)))(curve(sd + 1, *e0[:2]))
    b.plate(MF, -W / 2, W / 2, k0, t1, 0, -.035, "NmFloorDirty", sd + 2, .012, K=1, r0=0 if e0 is None else None)
    c1 = off(t1, .02, sd + 3, .17); c0 = Z0 if e0 is None else off(k0, .02, sd + 4, .17, -1); b.plate(MF, -W / 2, W / 2, c0, c1, -.035, -.25, "NmConcrete", sd + 5, .085, K=5, r0=0 if e0 is None else None)
    p1 = off(c1, -.10, sd + 6, -.10); p0 = Z0 if e0 is None else off(c0, -.10, sd + 7, -.10, -1); b.plate(MF, -W / 2, W / 2, p0, p1, -.25, -.275, "NmPlasterPeel", sd + 8, .01, r0=0 if e0 is None else None)
    q = random.Random(sd + 9)
    for i in range(11):
        x = -W / 2 + .16 + i * .31 + q.uniform(-.03, .03)
        for zz, pr in ((-.10, .8), (-.205, .55)):
            if q.random() < pr: rebar(b, x, c1(x) - .12, zz, q.uniform(.22, .75), sd * 31 + i)
            if e0 is not None and q.random() < pr: rebar(b, x, c0(x) + .12, zz, q.uniform(.2, .6), sd * 37 + i, -1)
def ceil(b, e1, e0=None, sd=60):
    y0 = 0 if e0 is None else e0[2]; y1 = e1[2] if len(e1) > 2 else 0; c = curve(sd, *e1[:2]); t1 = lambda u: y1 + c(u); k0 = Z0 if e0 is None else (lambda g: (lambda u: y0 - g(u)))(curve(sd + 1, *e0[:2])); z = None if e0 is None else None; r = 0 if e0 is None else None
    b.plate(MC, -W / 2, W / 2, k0, t1, 0, -.022, "NmPlasterPeel", sd + 2, .008, r0=r); c1 = off(t1, .02, sd + 3, .24); c0 = Z0 if e0 is None else off(k0, .02, sd + 4, .24, -1); b.plate(MC, -W / 2, W / 2, c0, c1, -.022, -.24, "NmConcrete", sd + 5, .085, K=5, r0=r); q = random.Random(sd + 9)
    for i in range(11):
        x = -W / 2 + .16 + i * .31 + q.uniform(-.03, .03)
        if q.random() < .7: rebar(b, x, c1(x) - .12, H + .12, q.uniform(.25, 1.0), sd * 31 + i)
        if e0 is not None and q.random() < .6: rebar(b, x, c0(x) + .12, H + .12, q.uniform(.25, .8), sd * 37 + i, -1)
def wall(b, sd, e1, e0=None, seed=100, h0=0.0, h1=H):
    M = MW(sd); y0 = 0 if e0 is None else e0[2]; y1 = e1[2] if len(e1) > 2 else 0; c = curve(seed, *e1[:2]); t1 = lambda u: y1 + c(u); k0 = Z0 if e0 is None else (lambda g: (lambda u: y0 - g(u)))(curve(seed + 1, *e0[:2])); r = 0 if e0 is None else None
    for a, z, m in ((h0, 1.2, "NmPetrolPeel"), (1.2, h1, "NmPlasterPeel")): b.plate(M, a, z, k0, t1, 0, -.02, m, seed + 2, .008, r0=r)
    b.plate(M, h0, h1, (lambda u: 0) if e0 is None else off(k0, -.12, seed + 3, -.10, -1), off(t1, -.12, seed + 4, -.10), -.165, -.185, "NmPlasterPeel", seed + 5, .01, r0=r)
    q = random.Random(seed + 6); bh = .066; n = int((h1 - h0) / bh)
    b.plate(M, h0, h1, (lambda u: 0) if e0 is None else (lambda u: k0(u) + .10), lambda u: t1(u) - .10, -.02, -.165, "NmConcrete", seed + 7, .02, K=2, r0=r)
    for i in range(n):                                                                    # fiadas de tijolo: o fim de cada uma é um tijolo inteiro ou partido
        z = h0 + i * bh; ends = [(t1(z + .03), 1)] + ([] if e0 is None else [(k0(z + .03), -1)])
        for e, sg in ends:
            ph = (.11 if i % 2 else 0) + q.uniform(-.004, .004); k = math.floor((e * sg + .09 - ph) / .22); f = ph + k * .22; ex = q.choice((.0, .0, .07, .12, .22)) if q.random() < .75 else -.11
            for j in range(3):
                a0, a1 = f - j * .22 + .004, f - j * .22 + .216
                if j == 0: a1 = a0 + max(.05, ex + .06 if ex >= 0 else .1)
                if e0 is None and a1 <= .02: continue
                a0 = max(a0, .0) if e0 is None else a0; y = sorted((a0 * sg, a1 * sg)); tw = q.uniform(-.05, .05) if j == 0 else 0
                b.box(z + .005, z + bh - .004, y[0], y[1], -.158 + q.uniform(-.003, .003), -.026, "NmBrick", .005, M @ Matrix.Translation((z, y[0], -.09)) @ Matrix.Rotation(tw, 4, 'X') @ Matrix.Translation((-z, -y[0], .09)))
def wood(b, x0, x1, y0, y1, z0, z1): b.box(x0, x1, y0, y1, z0, z1, "NmWood", .006)

# ---------- a beira: o corredor acaba aqui (uma peça por lado, para o corte de visão)
b = B(); floor(b, (.05, .52), sd=11); b.done("NmAbFloor")
b = B(); ceil(b, (.10, 1.10), sd=61); b.done("NmAbCeil")
b = B(); wall(b, -1, (.06, .95), seed=101); wood(b, -W / 2, -W / 2 + .022, 0, .31, 1.17, 1.23); b.done("NmAbWallL")
b = B(); wall(b, 1, (.10, .75), seed=141); wood(b, W / 2 - .022, W / 2, 0, .22, 1.17, 1.23); b.done("NmAbWallR")

# ---------- pedaços do corredor soltos no abismo: três cortes diferentes, origem no meio
def door(b, sd, y):
    x = sd * W / 2; a, c = sorted((x - sd * .05, x)); [wood(b, a, c, y + s * .50 - .05, y + s * .50 + .05, 0, 2.22) for s in (-1, 1)]; wood(b, a, c, y - .55, y + .55, 2.13, 2.23); a, c = sorted((x - sd * .018, x)); b.box(a, c, y - .45, y + .45, 0, 2.13, "NmWood", .004)
    for z0, z1 in ((.22, .95), (1.12, 1.95)): a, c = sorted((x - sd * .030, x - sd * .015)); b.box(a, c, y - .31, y + .31, z0, z1, "NmWood", .010)
    b.tube([(x - sd * .02, y + .37, 1.03), (x - sd * .07, y + .37, 1.03)], .012, "NmSteel"); b.tube([(x - sd * .07, y + .37, 1.03), (x - sd * .07, y + .25, 1.03)], .010, "NmSteel")
b = B(); L = 2.6; E = lambda lo, a: ((lo, a, L), (lo, a, -L))
floor(b, *E(.1, .9), sd=201); ceil(b, *E(.1, 1.3), sd=211); wall(b, -1, *E(.1, 1.1), seed=221); wall(b, 1, *E(.1, .9), seed=231); door(b, 1, .3); door(b, -1, -1.1); b.done("NmAbRoomA")
b = B(); L = 1.7; floor(b, *E(.1, 1.2), sd=301); wall(b, 1, *E(.05, 1.0), seed=321); wall(b, -1, *E(.05, .9), seed=331, h1=2.55); ceil(b, (.05, .7, .7), (.05, .9, -1.6), sd=311); door(b, 1, -.4); b.done("NmAbRoomB")
b = B(); L = .8; floor(b, *E(.05, .9), sd=401); wall(b, -1, *E(.05, .7), seed=421, h1=3.4); b.done("NmAbRoomC")

bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False)
print("ABYSS OK", {o.name: len(o.data.polygons) for o in OBS})
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 20; SC.cycles.use_denoising = True
    PL = {"NmWood": (.08, .045, .03), "NmRust": (.16, .07, .035), "NmSteel": (.4, .4, .4)}
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]; p.inputs["Roughness"].default_value = .8
        if n in PL: p.inputs["Base Color"].default_value = (*PL[n], 1); continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{SURF}/{n}_BaseColor.png")
        if n == "NmBrick": x = nt.nodes.new("ShaderNodeMix"); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; x.inputs[7].default_value = (.55, .20, .12, 1); nt.links.new(t.outputs[0], x.inputs[6]); nt.links.new(x.outputs[2], p.inputs["Base Color"])
        else: nt.links.new(t.outputs[0], p.inputs["Base Color"])
    w = bpy.data.worlds.new("w"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.4, .48, .62, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .45; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (-.8, .35, 0); COL.objects.link(sun)
    SC.render.resolution_x = 900; SC.render.resolution_y = 640; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.lens = 24; cam.data.clip_start = .01
    edge = {"NmAbFloor", "NmAbCeil", "NmAbWallL", "NmAbWallR"}
    for i, (names, at, to) in enumerate(((edge, (2.6, 6.5, 3.6), (0, 0, 2.2)), (edge, (.1, -.35, 1.65), (.1, .9, .1)), (edge, (-.4, 2.0, 1.5), (-1.7, .1, 1.1)), ({"NmAbRoomA"}, (5.5, 9, 5), (0, 0, 2.4)), ({"NmAbRoomB"}, (-6, 7, 6), (0, 0, 2)), ({"NmAbRoomC"}, (5, 5, 4), (0, 0, 1.3)))):
        for o in OBS: o.hide_render = o.name not in names
        cam.location = at; cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/abyss_{i}.png"; bpy.ops.render.render(write_still=True)
    print("PREV OK")
