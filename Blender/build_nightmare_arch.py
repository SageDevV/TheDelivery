"""Prólogo (Nightmare), realismo (2026-12-23): relevo do corredor. blender -b --python build_nightmare_arch.py -- <modelos escaneados> <saida.fbx> <pasta tex> <texturas do corredor> [previas]
Frente -Y (Unity +Z). Parede: origem na face de trás, no piso (pilar) ou na altura do eixo (canos). Teto: origem no teto, pendurado para -Z.
UV igual ao das paredes do NightmareFinishSetup: reboco 1 = 2 m, petróleo 1 = 1,2 m; resto em metros. Móveis e quadros de luz: Poly Haven (CC0).
"""
import bpy, bmesh, sys, os, math, random, shutil, numpy as np
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index("--") + 1:]; SCAN, FBX, TEX, SURF = A[:4]; PREV = A[4] if len(A) > 4 else None
os.makedirs(TEX, exist_ok=True); R = random.Random(7); bpy.ops.wm.read_factory_settings(use_empty=True); COL = bpy.context.scene.collection; MT = {}; OBS = []
DIV = {"NmPlaster": 2, "NmPlasterPeel": 2, "NmPetrol": 1.2, "NmPetrolPeel": 1.2}
def mat(n): MT.setdefault(n, bpy.data.materials.new(n)); return MT[n]
class B:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.ms = []
    def mi(s, m): s.ms.append(m) if m not in s.ms else None; return s.ms.index(m)
    def geom(s, fs, m, smooth=False):
        i = s.mi(m); d = DIV.get(m, 1)
        for f in fs:
            f.material_index = i; f.smooth = smooth; f.normal_update(); n = f.normal; k = max(range(3), key=lambda a: abs(n[a]))
            for l in f.loops: c = l.vert.co; l[s.uv].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k][0] / d, ((c.y, c.z), (c.x, c.z), (c.x, c.y))[k][1] / d
    def box(s, x0, x1, y0, y1, z0, z1, m, bev=0.0, M=None):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
        for v in t.verts: v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0)))
        if bev: bmesh.ops.bevel(t, geom=t.edges[:], offset=bev, segments=2, profile=.5, affect='EDGES')
        s.add(t, m, M)
    def add(s, t, m, M=None, smooth=False):
        if M: bmesh.ops.transform(t, matrix=M, verts=t.verts[:])
        me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); s.geom(s.bm.faces[n:], m, smooth)
    def tube(s, pts, r, m, seg=14, cap=True):
        """cano por pontos, UV: u ao longo, v em volta (metros)"""
        pts = [Vector(p) for p in pts]; i = s.mi(m); rings = []; L = 0; up = None
        for k, p in enumerate(pts):
            d = ((pts[min(k + 1, len(pts) - 1)] - p).normalized() + (p - pts[max(k - 1, 0)]).normalized()).normalized(); a = (up if up else (Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0)))); a = (a - d * a.dot(d)).normalized(); up = a; b = d.cross(a)
            L += (p - pts[k - 1]).length if k else 0; rings.append((L, [s.bm.verts.new(p + (a * math.cos(2 * math.pi * j / seg) + b * math.sin(2 * math.pi * j / seg)) * r) for j in range(seg)]))
        for (l0, r0), (l1, r1) in zip(rings, rings[1:]):
            for j in range(seg):
                f = s.bm.faces.new((r0[j], r0[(j + 1) % seg], r1[(j + 1) % seg], r1[j])); f.material_index = i; f.smooth = True
                for l, uv in zip(f.loops, ((l0, j), (l0, j + 1), (l1, j + 1), (l1, j))): l[s.uv].uv = (uv[0], uv[1] / seg * 2 * math.pi * r)
        if cap: s.geom([s.bm.faces.new(rings[0][1][::-1]), s.bm.faces.new(rings[-1][1])], m)
    def cyl(s, a, b, r, m, seg=20): s.tube([a, b], r, m, seg)
    def done(s, name, recalc=True):
        if recalc: bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(mat(m)) for m in s.ms]; o = bpy.data.objects.new(name, me); COL.objects.link(o); OBS.append(o); return o

def jag(t, amp, seed):                             # quinas lascadas: pequenos dentes para dentro
    q = random.Random(seed)
    for v in t.verts: v.co += Vector((q.uniform(-amp, amp), q.uniform(-amp, amp) * .5, q.uniform(-amp, amp)))
def column(b, w, d, z0, z1, m, seed):
    t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
    for v in t.verts: v.co = Vector((v.co.x * w, (v.co.y - .5) * d, z0 + (v.co.z + .5) * (z1 - z0)))
    ve = [e for e in t.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > .01]; bmesh.ops.bevel(t, geom=ve, offset=.012, segments=2, profile=.5, affect='EDGES')
    n = max(1, int((z1 - z0) / .16))
    for k in range(1, n): bmesh.ops.bisect_plane(t, geom=t.verts[:] + t.edges[:] + t.faces[:], plane_co=(0, 0, z0 + k * (z1 - z0) / n), plane_no=(0, 0, 1))
    q = random.Random(seed)
    for v in t.verts:
        if z0 + .01 < v.co.z < z1 - .01 and v.co.y < -d + .02 and abs(v.co.x) > w / 2 - .03 and q.random() < .35: v.co.x *= 1 - q.uniform(.01, .05); v.co.y += q.uniform(0, .012)
    b.add(t, m)
for i, (up, lo) in enumerate((("NmPlaster", "NmPetrol"), ("NmPlasterPeel", "NmPetrolPeel"))):
    b = B(); column(b, .44, .12, 1.2, 5.32, up, 3 + i); column(b, .44, .12, 0, 1.2, lo, 5 + i); b.box(-.25, .25, -.15, 0, 0, .16, lo, .012); b.box(-.235, .235, -.136, 0, 1.17, 1.23, "NmWood", .006); b.box(-.26, .26, -.17, 0, 5.02, 5.16, up, .015); b.done("NmPilaster" + "AB"[i])
    b = B(); t = bmesh.new(); bmesh.ops.create_cube(t, size=1)
    for v in t.verts: v.co = Vector((v.co.x * 3.48, v.co.y * .34, -.20 + v.co.z * .40))
    bmesh.ops.bevel(t, geom=[e for e in t.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > .1], offset=.015, segments=2, affect='EDGES')
    for k in range(1, 20): bmesh.ops.bisect_plane(t, geom=t.verts[:] + t.edges[:] + t.faces[:], plane_co=(-1.74 + k * .174, 0, 0), plane_no=(1, 0, 0))
    q = random.Random(20 + i); [setattr(v.co, "z", v.co.z + q.uniform(0, .022)) for v in t.verts if v.co.z < -.37 and q.random() < .4]; b.add(t, up); b.done("NmBeam" + "AB"[i])

# canos: 10 m, dois diâmetros, luvas a cada 2,5 m, abraçadeiras a cada 1,25 m
b = B()
for z, r, y in ((0, .057, -.25), (-.17, .030, -.22), (-.255, .017, -.205)):
    b.cyl((-5, y, z), (5, y, z), r, "NmPipe", 20 if r > .04 else 12)
    for x in (-3.75, -1.25, 1.25, 3.75):
        if r > .02: b.cyl((x - .06, y, z), (x + .06, y, z), r * 1.24, "NmPipe", 20); b.cyl((x - .072, y, z), (x - .056, y, z), r * 1.42, "NmPipe", 20); b.cyl((x + .056, y, z), (x + .072, y, z), r * 1.42, "NmPipe", 20)
for x in [-4.4 + k * 1.26 for k in range(8)]: b.box(x - .02, x + .02, -.012, 0, -.33, .12, "NmPipe", .002); b.box(x - .016, x + .016, -.32, -.008, .062, .072, "NmPipe", .001); b.box(x - .016, x + .016, -.316, -.308, -.075, .070, "NmPipe", .001); b.box(x - .016, x + .016, -.316, -.008, -.075, -.066, "NmPipe", .001); b.box(x - .012, x + .012, -.255, -.008, -.215, -.205, "NmPipe", .001); b.box(x - .012, x + .012, -.225, -.008, -.28, -.272, "NmPipe", .001)
b.done("NmPipes")
# descida com registro
b = B(); y = -.13; b.tube([(0, y, 5.32), (0, y, .30)], .045, "NmPipe", 18)
for z in (.30, 1.55, 2.9, 4.15): b.cyl((0, y, z - .012), (0, y, z + .012), .078, "NmPipe", 20); b.cyl((0, y, z + .016), (0, y, z + .040), .078, "NmPipe", 20); [b.cyl((.063 * math.cos(a), y + .063 * math.sin(a), z - .024), (.063 * math.cos(a), y + .063 * math.sin(a), z + .052), .006, "NmPipe", 6) for a in [k * math.pi / 3 for k in range(6)]]
b.cyl((0, y, .0), (0, y, .30), .045, "NmPipe", 18); b.cyl((0, y, 0), (0, y, .03), .085, "NmPipe", 20); b.cyl((0, y, 1.02), (0, y, 1.22), .066, "NmPipe", 20); b.cyl((0, y - .05, 1.12), (0, y - .19, 1.12), .014, "NmPipe", 10)
b.tube([(.10 * math.cos(a), y - .185, 1.12 + .10 * math.sin(a)) for a in [k * 2 * math.pi / 28 for k in range(29)]], .010, "NmRed", 10, False); [b.cyl((0, y - .185, 1.12), (.10 * math.cos(a), y - .185, 1.12 + .10 * math.sin(a)), .006, "NmRed", 8) for a in [k * 2 * math.pi / 5 for k in range(5)]]; b.cyl((0, y - .175, 1.12), (0, y - .20, 1.12), .02, "NmRed", 12)
for z in (.75, 2.2, 3.6): b.box(-.02, .02, -.19, 0, z - .012, z + .012, "NmPipe", .002)
b.done("NmRiser")

# luminária industrial: chapa dobrada aberta embaixo, dois tubos à vista, correntes de verdade e cabo
b = B(); L = 1.30; zt = -2.03
prof = [(-.055, zt), (.055, zt), (.062, zt - .045), (.165, zt - .10), (.165, zt - .112), (.158, zt - .112), (.158, zt - .104), (.052, zt - .052), (-.052, zt - .052), (-.158, zt - .104), (-.158, zt - .112), (-.165, zt - .112), (-.165, zt - .10), (-.062, zt - .045)]
t = bmesh.new(); r0 = [t.verts.new((-L / 2, p[0], p[1])) for p in prof]; r1 = [t.verts.new((L / 2, p[0], p[1])) for p in prof]; n = len(prof); [t.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k])) for k in range(n)]; t.faces.new(r0[::-1]); t.faces.new(r1); bmesh.ops.triangulate(t, faces=[f for f in t.faces if len(f.verts) > 4]); b.add(t, "NmEnamel")
for x in (-1, 1): b.box(x * L / 2 - .004, x * L / 2 + .004, -.165, .165, zt - .112, zt - .0, "NmEnamel"); [b.box(x * (L / 2 - .03) - .018, x * (L / 2 - .03) + .018, y - .018, y + .018, zt - .125, zt - .05, "NmBlack", .003) for y in (-.075, .075)]
for x in (-.45, .45):
    b.cyl((x, 0, -.03), (x, 0, 0), .05, "NmEnamel", 24); b.tube([(x + .012 * math.cos(a), 0, zt + .012 + .014 * math.sin(a)) for a in [k * math.pi / 5 for k in range(11)]], .0025, "NmSteel", 6, False)
    for k in range(58):
        z = -.045 - k * .0342; pt = [((.0075 * math.cos(a)), .0135 * math.sin(a) + (.0075 if math.sin(a) > 0 else -.0075)) for a in [q * math.pi / 5 for q in range(11)]]; b.tube([(x + (p[0] if k % 2 else 0), 0 if k % 2 else p[0], z + p[1]) for p in pt], .0023, "NmSteel", 5, False)
b.tube([(.02 * math.sin(k * .9), .02 + .012 * math.sin(k * .6), -k * .203) for k in range(11)], .005, "NmBlack", 8); b.done("NmFixture")
b = B()
for y in (-.075, .075): b.cyl((-L / 2 + .045, y, zt - .098), (L / 2 - .045, y, zt - .098), .016, "NmTube", 16)
b.done("NmTubes")

# grelha de ventilação com palhetas
b = B(); b.box(-.34, .34, -.03, 0, 0, .05, "NmPipe", .004); b.box(-.34, .34, -.03, 0, .43, .48, "NmPipe", .004); b.box(-.34, -.29, -.03, 0, .05, .43, "NmPipe", .004); b.box(.29, .34, -.03, 0, .05, .43, "NmPipe", .004); b.box(-.29, .29, -.004, 0, .05, .43, "NmBlack")
for k in range(11): M = Matrix.Translation((0, -.017, .075 + k * .033)) @ Matrix.Rotation(math.radians(-38), 4, 'X'); b.box(-.29, .29, -.015, .015, -.001, .001, "NmPipe", 0, M)
b.done("NmVent")
# cabos soltos: catenária entre dois pontos do teto, um arrebentado pendendo
b = B()
for w, sag, y, r in ((3.0, .75, 0, .011), (2.6, 1.15, .06, .008), (3.2, .45, -.05, .014)): b.tube([(-w / 2 + w * k / 28, y + .03 * math.sin(k * .5), -sag * (1 - (2 * k / 28 - 1) ** 2)) for k in range(29)], r, "NmBlack", 8)
b.tube([(.55 + .05 * math.sin(k * .35), .1 + .06 * math.sin(k * .22), -k * .085) for k in range(23)], .009, "NmBlack", 8)
for k in range(5): b.tube([(.55 + .05 * math.sin(22 * .35), .1 + .06 * math.sin(22 * .22), -1.87), (.55 + .05 * math.sin(22 * .35) + R.uniform(-.03, .03), .1 + .06 * math.sin(22 * .22) + R.uniform(-.03, .03), -1.95 - R.uniform(0, .03))], .0018, "NmCopper", 5)
b.done("NmCables")
# entulho de reboco ao pé da parede: placas finas irregulares + farelo
for i in range(3):
    b = B(); q = random.Random(40 + i)
    for k in range(95):
        big = k < 16; s = q.uniform(.05, .15) if big else q.uniform(.008, .035); n = q.randint(5, 8); th = q.uniform(.008, .022) if big else s * .5; t = bmesh.new(); an = sorted(q.uniform(0, 2 * math.pi) for _ in range(n))
        if min((an[(j + 1) % n] - an[j]) % (2 * math.pi) for j in range(n)) < .25 or max((an[(j + 1) % n] - an[j]) % (2 * math.pi) for j in range(n)) > 2.4: an = [j * 2 * math.pi / n for j in range(n)]
        rr = [s * q.uniform(.7, 1) for _ in an]; f = t.faces.new([t.verts.new((r_ * math.cos(a), r_ * math.sin(a), 0)) for r_, a in zip(rr, an)]); e = bmesh.ops.extrude_face_region(t, geom=[f]); [setattr(v, "co", Vector((v.co.x * .93, v.co.y * .93, th))) for v in e["geom"] if isinstance(v, bmesh.types.BMVert)]
        dy = min(.75, abs(q.gauss(0, .26))) + .03; M = Matrix.Translation((q.gauss(0, .45), -dy, th * .3 + (q.uniform(0, .05) if big and dy < .25 else 0))) @ Matrix.Rotation(q.uniform(0, 6.28), 4, 'Z') @ Matrix.Rotation(q.uniform(-.35, .35) if big else q.uniform(-.8, .8), 4, 'X'); b.add(t, "NmPlasterPeel" if q.random() < .75 else "NmRubble", M)
    b.done(f"NmRubble{'ABC'[i]}")
# escaneados
for d in ("painted_wooden_chair_02", "painted_wooden_bench", "painted_wooden_cabinet_02"):
    old = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f"{SCAN}/{d}/{d}.gltf"); new = [o for o in bpy.data.objects if o not in old]; me = [o for o in new if o.type == 'MESH']
    for o in me: o.data = o.data.copy(); o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in me]; bpy.context.view_layer.objects.active = me[0]
    if len(me) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; [bpy.data.objects.remove(x) for x in list(bpy.data.objects) if x not in old and x != o]; v = np.array([k.co[:] for k in o.data.vertices]); lo, hi = v.min(0), v.max(0); wall = d.startswith("utility")
    o.data.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -hi[1] if wall or "cabinet" in d or "bench" in d else -(lo[1] + hi[1]) / 2, -lo[2]))); n = "Nm_" + d; o.name = o.data.name = n; o.data.materials.clear(); o.data.materials.append(mat(n)); [setattr(p, "material_index", 0) for p in o.data.polygons]; OBS.append(o); print("SCAN OK", d, (hi - lo).round(2), len(o.data.polygons))
    im = bpy.data.images.load(f"{SCAN}/{d}/textures/{d}_arm_2k.jpg"); im.colorspace_settings.name = 'Non-Color'; im.scale(1024, 1024); a = np.empty(1024 * 1024 * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(-1, 4)
    for s, q in (("MS", np.column_stack((a[:, 2], a[:, 2], a[:, 2], 1 - a[:, 1]))), ("Occlusion", np.column_stack((a[:, 0],) * 3 + (np.ones(len(a)),)))): k = bpy.data.images.new(s, 1024, 1024, alpha=True); k.colorspace_settings.name = 'Non-Color'; k.alpha_mode = 'CHANNEL_PACKED'; k.pixels.foreach_set(q.astype(np.float32).ravel()); k.filepath_raw = f"{TEX}/{n}_{s}.png"; k.file_format = 'PNG'; k.save()
    for s, q in (("BaseColor", "diff"), ("Normal", "nor_gl")): shutil.copy(f"{SCAN}/{d}/textures/{d}_{q}_2k.jpg", f"{TEX}/{n}_{s}.jpg")
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in OBS]
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, bake_space_transform=True, use_mesh_modifiers=False)
print("ARCH OK", {o.name: len(o.data.polygons) for o in OBS})
if PREV:
    SC = bpy.context.scene; SC.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; SC.cycles.device = 'GPU'; SC.cycles.samples = 24; SC.cycles.use_denoising = True
    PL = {"NmWood": (.05, .03, .02), "NmRed": (.35, .02, .02), "NmEnamel": (.6, .6, .57), "NmBlack": (.02, .02, .02), "NmSteel": (.4, .4, .4), "NmTube": (1, 1, 1), "NmCopper": (.7, .3, .15), "NmRubble": (.35, .32, .28)}
    for n, m in MT.items():
        m.use_nodes = True; nt = m.node_tree; p = [k for k in nt.nodes if k.type == 'BSDF_PRINCIPLED'][0]; p.inputs["Roughness"].default_value = .6
        if n in PL: p.inputs["Base Color"].default_value = (*PL[n], 1); continue
        for f in (f"{SURF}/{n}_BaseColor.png", f"{TEX}/{n}_BaseColor.jpg"):
            if os.path.exists(f): t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f); nt.links.new(t.outputs[0], p.inputs["Base Color"])
    w = bpy.data.worlds.new("w"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .55, .65, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .6; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.7, .3, .4); COL.objects.link(sun)
    SC.render.resolution_x = SC.render.resolution_y = 480; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); COL.objects.link(cam); SC.camera = cam; cam.data.lens = 50; cam.data.clip_start = .01
    foc = {"NmPilasterB": (0, 0, .9, .75), "NmPipes": (0, -.1, -.1, .7), "NmRiser": (0, -.1, 1.2, .6), "NmFixture": (0, 0, -2.0, .7), "NmBeamB": (-.9, 0, -.2, .8)}
    for i, n in enumerate(("NmPilasterB", "NmBeamB", "NmPipes", "NmRiser", "NmFixture", "NmVent", "NmCables", "NmRubbleA", "Nm_painted_wooden_chair_02", "Nm_painted_wooden_cabinet_02")):
        o = bpy.data.objects[n]; [setattr(q, "hide_render", q is not o) for q in OBS]; bpy.data.objects["NmTubes"].hide_render = n != "NmFixture"; v = np.array([k.co[:] for k in o.data.vertices]); c = Vector((v.min(0) + v.max(0)) / 2); r = float(np.linalg.norm(v.max(0) - v.min(0))) / 2
        if n in foc: c = Vector(foc[n][:3]); r = foc[n][3]
        d = Vector((.45, -1, -.35 if n == "NmFixture" else .35)).normalized(); cam.location = c + d * r * 2.9; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); SC.render.filepath = f"{PREV}/arch_{i:02d}.png"; bpy.ops.render.render(write_still=True)
    print("PREV OK")
