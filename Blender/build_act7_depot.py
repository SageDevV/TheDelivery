"""ATO 7 — DEPÓSITO / FERRO-VELHO LOTE 04 (2026-12-10): kit de pátio de sucata organizado por setores, modelado por
script e assado em Cycles PBR via realistic_kit.py (desgaste PBR; escrita sempre como TINTA GASTA rente à face).

Quatro packs a 2048 (texel coerente e memória sob controle — o bake 4K do bar foi morto por falta de RAM):
  cont  -> Act7DepotContainers: 3 contêineres 20' (azul / vermelho / verde, cada um com marcação própria),
           caçamba de entulho (laranja) e caçamba de sucata (amarela).
  mach  -> Act7DepotMachines: 3 pilhas de carros prensados (cores e alturas diferentes), empilhadeira,
           balança rodoviária (plataforma + muretas zebradas + rampas) e guarita da balança com painel de LED.
  bays  -> Act7DepotBays: conteúdo das 4 baias de triagem (ferro, alumínio em fardos, cobre, sucata mista),
           as 4 placas das baias e o letreiro principal do ferro-velho.
  props -> Act7DepotProps: 2 estantes porta-palete carregadas (diferentes), parede de pneus, bancada com painel de
           ferramentas, guincho girafa com motor, gaiola de cilindros, refletor de parede, luminária de galpão, placas.

Nível 2 (2026-12-11, level design):
  heap  -> Act7DepotHeap: monte de sucata 12 x 11 x 4,4 m (~90 peças assentadas) + guindaste de eletroímã sobre esteiras.
  rows1 -> Act7DepotRows1: fileiras de prensados A (12 m) e B (12 m, fardo encostado).
  rows2 -> Act7DepotRows2: fileiras C (8 m, fardo encostado) e D (16 m).
  yard  -> Act7DepotYard: contêiner 40' marrom, contêiner 20' aberto (abrigo: colchão, velas, lona), 3 cercas (zinco, paletes, alambrado).
  extra -> Act7DepotExtras: carroça de catador, palete de motores, palete de baterias, pilha de rodas, radiadores, bobinas de cabo.

Convenção: origem no centro da BASE; frente para -Y do Blender (= +Z local no Unity). Peças de parede têm o fundo em +Y.
Uso: blender -b --python Blender/build_act7_depot.py -- <cont|mach|bays|props|heap|rows1|rows2|yard|extra> <saida.fbx> <pasta_texturas> [pasta_previa] [preview_only]
"""
import bpy, bmesh, sys, math, os, random
from mathutils import Vector, Matrix, noise

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
PACK, OUT_FBX, TEX_DIR = argv[0], argv[1], argv[2]
PREV_DIR = argv[3] if len(argv) > 3 else None
random.seed({"cont": 4101, "mach": 4102, "bays": 4103, "props": 4104, "heap": 4105, "rows1": 4106, "rows2": 4107, "yard": 4108, "extra": 4109}[PACK])
K.reset_scene()

BAHN = "C:/Windows/Fonts/bahnschrift.ttf"
STENCIL = "C:/Windows/Fonts/impact.ttf"
FRONT = (math.pi / 2, 0, 0)


def lin(c):
    return tuple(x ** 2.2 for x in c)


# ------------------------------------------------------------------ primitivas
def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)


def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0, seg=2):
    return box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat, bevel=bevel, seg=seg)


def cyl(x, y, z, r, d, mat, axis='Z', verts=20, bevel=0.0):
    return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts, bevel=bevel)


def tube(a, b, r, mat, verts=12):
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    o = cyl(0, 0, 0, r, L, mat, verts=verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Translation((0, 0, L / 2))
    return o


def sphere(x, y, z, r, mat, seg=16, rings=10, sz=1.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=r, location=(x, y, z))
    ob = bpy.context.active_object
    ob.scale = (1, 1, sz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return K._finish(ob, mat)


def torus(x, y, z, R, r, mat, seg=24, mseg=8, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=mseg, location=(x, y, z), rotation=rot)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)


def lathe(pts, mat, x=0.0, y=0.0, z=0.0, verts=18, cap_bottom=True, cap_top=True, double=False):
    """Sólido de revolução: pts = [(raio, altura), ...]; percorrido de baixo para cima = normais para fora.
    double=True: casca aberta visível dos dois lados (cúpulas, redes)."""
    if double:
        a = lathe(pts, mat, x, y, z, verts, False, False)
        b = lathe(list(reversed(pts)), mat, x, y, z, verts, False, False)
        return K.join([a, b], "lathe2")
    me = bpy.data.meshes.new("lathe")
    bm = bmesh.new()
    rings = []
    for (r, h) in pts:
        ring = []
        for i in range(verts):
            a = 2 * math.pi * i / verts
            ring.append(bm.verts.new((x + max(r, 1e-4) * math.cos(a), y + max(r, 1e-4) * math.sin(a), z + h)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(verts):
            j = (i + 1) % verts
            bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
    if cap_bottom:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top:
        bm.faces.new(rings[-1])
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(ob)
    return K._finish(ob, mat)


def move(objs, off):
    for o in objs:
        o.matrix_world = Matrix.Translation(Vector(off)) @ o.matrix_world
    return objs


def xform(objs, M):
    for o in objs:
        o.matrix_world = M @ o.matrix_world
    return objs


def rotz(objs, deg, pivot=(0, 0, 0)):
    p = Vector(pivot)
    return xform(objs, Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, 'Z') @ Matrix.Translation(-p))


def sign_text(s, cx, cz, maxw, maxh, mat, y=-0.0006, font=BAHN, size=0.2):
    bpy.ops.object.text_add(location=(0, 0, 0), rotation=FRONT)
    ob = bpy.context.active_object
    try:
        ob.data.font = bpy.data.fonts.load(font, check_existing=True)
    except Exception as e:
        print("fonte?", e)
    ob.data.body = s
    ob.data.size = size
    ob.data.extrude = 0.0
    ob.data.align_x = 'CENTER'
    ob.data.align_y = 'CENTER'
    ob.data.space_line = 1.08
    ob.data.resolution_u = 4
    bpy.ops.object.convert(target='MESH')
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    xs = [v.co.x for v in ob.data.vertices]
    zs = [v.co.z for v in ob.data.vertices]
    k = min(maxw / max(1e-4, max(xs) - min(xs)), maxh / max(1e-4, max(zs) - min(zs)))
    mx, mz = (max(xs) + min(xs)) / 2, (max(zs) + min(zs)) / 2
    for v in ob.data.vertices:
        v.co = Vector(((v.co.x - mx) * k + cx, y, (v.co.z - mz) * k + cz))
    return K._finish(ob, mat)


_ERODE = [0]


def painted(s, cx, cz, maxw, maxh, mat, y=-0.0006, font=BAHN, erode=0.40):
    """Tinta rente à face (lida de -Y), ERODIDA por ruído: escrita parcial, gasta — nunca letra 3D nítida."""
    from mathutils import noise
    ob = sign_text(s, cx, cz, maxw, maxh, mat, y=y, font=font)
    _ERODE[0] += 1
    off = Vector((_ERODE[0] * 13.7, 0.0, _ERODE[0] * 5.3))
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    sc = 9.0 / max(0.03, maxh)
    kill = []
    for f in bm.faces:
        c = f.calc_center_median()
        n = noise.noise(Vector((c.x * sc, 0.0, c.z * sc)) + off) * 0.7 + noise.noise(Vector((c.x * sc * 4, 0.0, c.z * sc * 4)) + off) * 0.45
        if n > 0.5 - erode:
            kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob



# ------------------------------------------------------------------ geometria extra
def bm_obj(bm, mat, name="m"):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return K._finish(ob, mat)


def prism(pts, axis, a0, a1, mat):
    """Sólido fechado: polígono pts no plano perpendicular a 'axis' extrudado de a0 a a1.
    axis 'Y': pts=(x,z); 'X': pts=(y,z); 'Z': pts=(x,y). Normais recalculadas para fora."""
    bm = bmesh.new()

    def P(u, v, w):
        if axis == 'Y':
            return (u, w, v)
        if axis == 'X':
            return (w, u, v)
        return (u, v, w)
    b = [bm.verts.new(P(u, v, a0)) for (u, v) in pts]
    t = [bm.verts.new(P(u, v, a1)) for (u, v) in pts]
    bm.faces.new(b)
    bm.faces.new(list(reversed(t)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((b[i], b[j], t[j], t[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm_obj(bm, mat, "prism")


def heightfield(x0, x1, y0, y1, hfun, mat, nx=26, ny=22):
    """Monte (folha com normais para cima) z = hfun(x, y); bordas devem cair a ~0."""
    bm = bmesh.new()
    V = [[bm.verts.new((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, 0.0)) for i in range(nx + 1)] for j in range(ny + 1)]
    for row in V:
        for v in row:
            v.co.z = max(0.0, hfun(v.co.x, v.co.y))
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((V[j][i], V[j][i + 1], V[j + 1][i + 1], V[j + 1][i]))
    return bm_obj(bm, mat, "mound")


def jitter(ob, amp, scale=1.6, seed=0.0, zmul=1.0, subdiv=0):
    """Amassa a malha com ruído (chapas tortas, fardos, carros prensados)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    if subdiv:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=subdiv, use_grid_fill=True)
    off = Vector((seed * 7.1, seed * 3.3, seed * 5.7))
    for v in bm.verts:
        p = v.co * scale + off
        v.co.x += noise.noise(p) * amp
        v.co.y += noise.noise(p + Vector((19.1, 0, 0))) * amp
        v.co.z += noise.noise(p + Vector((0, 23.7, 0))) * amp * zmul
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def wrap_y(ob, fn):
    """Leva os vértices de uma pintura (plano y) para a superfície y = fn(x) (tinta acompanhando a corrugação)."""
    for v in ob.data.vertices:
        v.co.y = fn(v.co.x)
    ob.data.update()
    return ob


def painted_back(s, cx, cz, maxw, maxh, mat, y, font=BAHN, erode=0.40):
    """Pintura lida de +Y (face traseira): pinta de frente e gira 180° em Z."""
    ob = painted(s, -cx, cz, maxw, maxh, mat, y=-y, font=font, erode=erode)
    rotz([ob], 180)
    return ob


def painted_top(s, cx, cy, z, maxw, maxh, mat, font=BAHN, erode=0.40, yaw=0.0):
    """Pintura no chão/tampo (lida de cima, topo do texto para +Y)."""
    ob = painted(s, 0, 0, maxw, maxh, mat, y=0.0, font=font, erode=erode)
    xform([ob], Matrix.Rotation(math.radians(-90), 4, 'X'))
    rotz([ob], yaw)
    move([ob], (cx, cy, z))
    return ob


def sqtube(a, b, w, mat):
    """Tubo de seção quadrada (perfil metálico) entre a e b."""
    return tube(a, b, w * 0.7071, mat, verts=4)


def pallet(x, y, z, mat=None, yaw=0.0):
    """Palete PBR 1,20 x 1,00 x 0,144 (tábuas + blocos), base em z."""
    m = mat or M['wood']
    P = []
    for i in range(7):
        xx = -0.55 + i * (1.10 / 6)
        P += [box(xx - 0.05, xx + 0.05, -0.50, 0.50, 0.122, 0.144, m)]
    for yy in (-0.44, 0.0, 0.44):
        P += [box(-0.60, 0.60, yy - 0.05, yy + 0.05, 0.100, 0.122, m)]
        for xx in (-0.55, 0.0, 0.55):
            P += [box(xx - 0.05, xx + 0.05, yy - 0.05, yy + 0.05, 0.022, 0.100, m)]
    for xx in (-0.55, 0.0, 0.55):
        P += [box(xx - 0.05, xx + 0.05, -0.50, 0.50, 0.0, 0.022, m)]
    rotz(P, yaw)
    return move(P, (x, y, z))


def sack(x, y, z, w=0.62, d=0.42, h=0.15, mat=None, yaw=0.0, seed=0):
    """Saco de ráfia cheio (estufado)."""
    ob = box(-w / 2, w / 2, -d / 2, d / 2, 0, h, mat or M['raffia'], bevel=0.05, seg=3)
    jitter(ob, 0.012, 6.0, seed, subdiv=1)
    rotz([ob], yaw)
    move([ob], (x, y, z))
    return ob


def tire(x, y, z, mat_rim=None, R=0.21, r=0.105, rot=(0, 0, 0)):
    P = [torus(0, 0, 0, R, r, M['rubber'], seg=22, mseg=8)]
    if mat_rim is not None:
        P += [cyl(0, 0, 0, R - 0.02, 0.16, mat_rim, verts=18)]
    xform(P, Matrix.Rotation(rot[0], 4, 'X') @ Matrix.Rotation(rot[1], 4, 'Y') @ Matrix.Rotation(rot[2], 4, 'Z'))
    return move(P, (x, y, z))


def drum(x, y, z, mat, h=0.88, r=0.29):
    """Tambor de 200 L: corpo por torno com 2 frisos de rolamento e bordas (chime), tampa com bujão."""
    q = 0.012
    pts = [(r - 0.01, 0.0), (r + 0.004, 0.012), (r, 0.03), (r, h * 0.33 - q), (r + 0.012, h * 0.33), (r, h * 0.33 + q),
           (r, h * 0.66 - q), (r + 0.012, h * 0.66), (r, h * 0.66 + q), (r, h - 0.03), (r + 0.004, h - 0.012), (r - 0.01, h)]
    P = [lathe(pts, mat, x, y, z, verts=26)]
    P += [cyl(x + r * 0.5, y, z + h + 0.004, 0.03, 0.012, M['steel'], verts=10)]
    return P


# ------------------------------------------------------------------ materiais
def mats():
    M = {}

    def m(key, name, col, **kw):
        M[key] = K.material("Dep" + name, lin(col), **kw)
    cont = dict(rough=0.55, metal=0.55, dirt=0.45, ground_dirt=0.55, rust=0.42, streaks=0.60, color_var=0.18)
    m('cont_blue', 'ContBlue', (0.10, 0.24, 0.42), **cont)
    m('cont_red', 'ContRed', (0.44, 0.10, 0.07), **cont)
    m('cont_green', 'ContGreen', (0.12, 0.29, 0.17), **cont)
    m('steel', 'SteelDark', (0.12, 0.12, 0.13), rough=0.50, metal=0.85, dirt=0.35, rust=0.35, wear=0.30, wear_color=lin((0.45, 0.45, 0.45)))
    m('rust', 'RustHeavy', (0.30, 0.15, 0.07), rough=0.85, metal=0.40, dirt=0.40, rust=0.85, color_var=0.35, bump=0.25, bump_scale=120.0)
    m('rust_light', 'RustLight', (0.38, 0.31, 0.25), rough=0.70, metal=0.60, dirt=0.40, rust=0.55, color_var=0.30)
    m('galv', 'Galvanized', (0.55, 0.56, 0.55), rough=0.45, metal=0.90, dirt=0.40, rust=0.15, streaks=0.30, color_var=0.20)
    paint = dict(rough=0.50, metal=0.35, dirt=0.45, ground_dirt=0.55, rust=0.40, streaks=0.35, color_var=0.14)
    m('orange', 'PaintOrange', (0.80, 0.30, 0.05), **paint)
    m('yellow', 'PaintYellow', (0.85, 0.62, 0.07), **paint)
    m('red', 'PaintRed', (0.55, 0.07, 0.05), **paint)
    m('blue', 'PaintBlue', (0.08, 0.20, 0.48), **paint)
    m('black', 'PaintBlack', (0.05, 0.05, 0.05), rough=0.55, metal=0.30, dirt=0.30, rust=0.20)
    m('forklift', 'ForkliftYellow', (0.86, 0.60, 0.05), rough=0.45, metal=0.35, dirt=0.50, ground_dirt=0.60, rust=0.20, wear=0.45, wear_color=lin((0.30, 0.30, 0.30)), streaks=0.30)
    M['car'] = []
    for i, c in enumerate([(0.80, 0.80, 0.78), (0.55, 0.56, 0.58), (0.50, 0.06, 0.05), (0.08, 0.16, 0.38), (0.62, 0.55, 0.40),
                           (0.10, 0.28, 0.16), (0.06, 0.06, 0.07), (0.70, 0.52, 0.10), (0.30, 0.10, 0.22)]):
        M['car'].append(K.material(f"DepCarPaint{i}", lin(c), rough=0.45, metal=0.45, dirt=0.55, ground_dirt=0.5, rust=0.60, wear=0.50,
                                   wear_color=lin((0.30, 0.18, 0.10)), streaks=0.40, color_var=0.20))
    m('glass_crush', 'GlassCrushed', (0.09, 0.12, 0.11), rough=0.25, dirt=0.45, color_var=0.35)
    m('rubber', 'Rubber', (0.045, 0.045, 0.045), rough=0.88, dirt=0.45, bump=0.20, bump_scale=200.0)
    m('concrete', 'Concrete', (0.48, 0.47, 0.44), rough=0.90, dirt=0.45, ground_dirt=0.60, color_var=0.20, bump=0.15, bump_scale=60.0)
    m('rubble', 'Rubble', (0.42, 0.38, 0.33), rough=0.95, dirt=0.50, color_var=0.45, bump=0.60, bump_scale=40.0)
    m('brick', 'BrickBroken', (0.52, 0.24, 0.14), rough=0.90, dirt=0.40, color_var=0.30)
    m('wood', 'PalletWood', (0.55, 0.42, 0.27), rough=0.80, wood=True, dirt=0.45, ground_dirt=0.40, color_var=0.20)
    m('wood_dark', 'WoodOld', (0.30, 0.22, 0.14), rough=0.85, wood=True, dirt=0.50, color_var=0.25)
    m('copper', 'Copper', (0.72, 0.38, 0.20), rough=0.35, metal=1.0, dirt=0.35, color_var=0.25)
    m('copper_dull', 'CopperDull', (0.50, 0.28, 0.16), rough=0.55, metal=0.90, dirt=0.50, color_var=0.30)
    m('alu', 'AluBale', (0.66, 0.67, 0.69), rough=0.45, metal=0.85, dirt=0.40, color_var=0.45, bump=0.50, bump_scale=90.0)
    m('raffia', 'Raffia', (0.80, 0.78, 0.72), rough=0.90, dirt=0.45, ground_dirt=0.50, color_var=0.12, bump=0.15, bump_scale=300.0)
    m('enamel', 'EnamelWhite', (0.82, 0.81, 0.77), rough=0.35, metal=0.20, dirt=0.50, ground_dirt=0.50, rust=0.35, streaks=0.35, wear=0.30, wear_color=lin((0.30, 0.28, 0.25)))
    m('inox', 'Inox', (0.60, 0.61, 0.62), rough=0.35, metal=1.0, dirt=0.35, streaks=0.20)
    m('plastic_gray', 'PlasticGray', (0.35, 0.36, 0.37), rough=0.50, dirt=0.35)
    m('plastic_black', 'PlasticBlack', (0.04, 0.04, 0.045), rough=0.45, dirt=0.30)
    m('plaster', 'PlasterWhite', (0.76, 0.74, 0.68), rough=0.90, dirt=0.45, ground_dirt=0.65, streaks=0.50, color_var=0.15)
    m('cardboard', 'Cardboard', (0.52, 0.40, 0.25), rough=0.88, dirt=0.30, color_var=0.15)
    m('film', 'StretchFilm', (0.55, 0.58, 0.58), rough=0.20, dirt=0.30, color_var=0.20)
    m('drum_blue', 'DrumBlue', (0.06, 0.18, 0.45), rough=0.45, metal=0.50, dirt=0.40, rust=0.30, streaks=0.25)
    m('drum_yellow', 'DrumYellow', (0.80, 0.58, 0.06), rough=0.45, metal=0.50, dirt=0.40, rust=0.30, streaks=0.25)
    m('cyl_green', 'CylGreen', (0.07, 0.30, 0.14), rough=0.40, metal=0.50, dirt=0.40, rust=0.20, wear=0.35, wear_color=lin((0.4, 0.4, 0.4)))
    m('cyl_maroon', 'CylMaroon', (0.33, 0.06, 0.07), rough=0.40, metal=0.50, dirt=0.40, rust=0.20, wear=0.35, wear_color=lin((0.4, 0.4, 0.4)))
    ink = dict(rough=0.85, dirt=0.35, color_var=0.25)
    m('ink_black', 'InkBlack', (0.05, 0.05, 0.05), **ink)
    m('ink_white', 'InkWhite', (0.85, 0.84, 0.80), **ink)
    m('ink_red', 'InkRed', (0.58, 0.07, 0.05), **ink)
    m('ink_yellow', 'InkYellow', (0.88, 0.68, 0.10), **ink)
    sheet = dict(rough=0.55, metal=0.30, dirt=0.45, rust=0.30, streaks=0.45, color_var=0.15)
    m('sheet_white', 'SheetWhite', (0.80, 0.79, 0.74), **sheet)
    m('sheet_yellow', 'SheetYellow', (0.86, 0.66, 0.08), **sheet)
    m('sheet_blue', 'SheetBlue', (0.07, 0.22, 0.52), **sheet)
    m('glass_dark', 'GlassDark', (0.04, 0.05, 0.055), rough=0.08, dirt=0.30, streaks=0.30)
    m('led_red', 'LedRed', (0.30, 0.02, 0.02), rough=0.20, emission=lin((1.0, 0.10, 0.05)), emission_strength=3.0)
    m('lamp', 'LampWarm', (0.95, 0.88, 0.70), rough=0.20, emission=lin((1.0, 0.85, 0.60)), emission_strength=5.0)
    m('lamp_cool', 'LampCool', (0.90, 0.93, 1.0), rough=0.20, emission=lin((0.85, 0.92, 1.0)), emission_strength=5.0)
    m('beacon', 'BeaconOrange', (0.90, 0.40, 0.05), rough=0.20, emission=lin((1.0, 0.45, 0.05)), emission_strength=0.6)
    m('checker', 'CheckerPlate', (0.30, 0.30, 0.31), rough=0.45, metal=0.90, dirt=0.50, ground_dirt=0.60, rust=0.35, bump=0.45, bump_scale=160.0)
    m('seat', 'SeatVinyl', (0.06, 0.06, 0.06), rough=0.50, dirt=0.35)
    m('hazard_y', 'HazardYellow', (0.85, 0.66, 0.08), rough=0.70, dirt=0.55, ground_dirt=0.60, color_var=0.25)
    m('hazard_k', 'HazardBlack', (0.05, 0.05, 0.05), rough=0.70, dirt=0.50, color_var=0.20)
    m('chips', 'CanChips', (0.55, 0.08, 0.06), rough=0.40, metal=0.6)
    m('chips_b', 'CanChipsBlue', (0.08, 0.20, 0.55), rough=0.40, metal=0.6)
    m('chips_g', 'CanChipsGreen', (0.08, 0.40, 0.15), rough=0.40, metal=0.6)
    m('masonite', 'Masonite', (0.42, 0.30, 0.18), rough=0.80, dirt=0.40, color_var=0.15)
    m('cloth', 'Rag', (0.35, 0.30, 0.25), rough=0.95, dirt=0.60, color_var=0.30)
    m('oil', 'OilBlack', (0.02, 0.02, 0.02), rough=0.10)
    return M


M = mats()


# ================================================================== CONTÊINERES & CAÇAMBAS
CL, CW, CH = 6.06, 2.44, 2.59


def corr_profile(u0, u1, out, inn, period=0.278):
    """Pontos (u, v) de uma chapa corrugada trapezoidal de u0 a u1 (v = out nas cristas, inn nos vales)."""
    pts = []
    u = u0
    while u < u1 - 1e-6:
        for du, v in ((0.0, out), (0.10, out), (0.139, inn), (0.239, inn)):
            if u + du <= u1:
                pts.append((u + du, v))
        u += period
    pts.append((u1, out))
    return pts


def corr_fn(out, inn, u0, period=0.278):
    def f(u):
        t = (u - u0) % period
        if t < 0.10:
            return out
        if t < 0.139:
            return out + (inn - out) * (t - 0.10) / 0.039
        if t < 0.239:
            return inn
        return inn + (out - inn) * (t - 0.239) / 0.039
    return f


def corr_wall_y(x0, x1, yout, sgn, z0, z1, mat):
    """Parede longa corrugada no plano y (sgn = -1 lado -Y, +1 lado +Y)."""
    inn = yout - sgn * 0.036
    prof = corr_profile(x0, x1, yout, inn)
    back = [(u, v - sgn * 0.004) for (u, v) in reversed(prof)]
    return prism(prof + back, 'Z', z0, z1, mat)


def corr_wall_x(y0, y1, xout, sgn, z0, z1, mat):
    inn = xout - sgn * 0.036
    prof = corr_profile(y0, y1, xout, inn)
    pts = [(v, u) for (u, v) in prof] + [(v - sgn * 0.004, u) for (u, v) in reversed(prof)]
    return prism(pts, 'Z', z0, z1, mat)


def container(d, name, mat, brand, code, seed):
    """Contêiner marítimo 20' (6,06 x 2,44 x 2,59): longarinas, colunas de canto com cantoneiras, paredes corrugadas,
    teto, portas no +X com 4 barras de travamento, marcação de armador gasta nos dois lados e na porta."""
    random.seed(seed)
    P = []
    hx, hy = CL / 2, CW / 2
    # chassi: longarinas inferiores/superiores e travessas das cabeceiras
    for sy in (-1, 1):
        P += [box(-hx, hx, sy * hy - 0.08 * sy, sy * hy, 0.0, 0.16, mat)]
        P += [box(-hx, hx, sy * hy - 0.08 * sy, sy * hy, CH - 0.11, CH, mat)]
    for sx in (-1, 1):
        P += [box(sx * hx - 0.10 * sx, sx * hx, -hy, hy, 0.0, 0.18, mat)]
        P += [box(sx * hx - 0.12 * sx, sx * hx, -hy, hy, CH - 0.20, CH, mat)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            P += [box(sx * hx - 0.16 * sx, sx * hx, sy * hy - 0.16 * sy, sy * hy, 0.0, CH, mat)]
            for zz in (0.0, CH - 0.118):
                P += [box(sx * hx - 0.18 * sx - 0.002 * sx, sx * hx + 0.002 * sx, sy * hy - 0.162 * sy, sy * hy + 0.002 * sy, zz, zz + 0.118, M['steel'])]
    # paredes laterais corrugadas (entre as colunas)
    P += [corr_wall_y(-hx + 0.16, hx - 0.16, -hy + 0.002, -1, 0.16, CH - 0.11, mat)]
    P += [corr_wall_y(-hx + 0.16, hx - 0.16, hy - 0.002, 1, 0.16, CH - 0.11, mat)]
    # cabeceira cega (-X) e teto
    P += [corr_wall_x(-hy + 0.16, hy - 0.16, -hx + 0.002, -1, 0.18, CH - 0.20, mat)]
    P += [box(-hx + 0.1, hx - 0.1, -hy + 0.05, hy - 0.05, CH - 0.06, CH - 0.02, mat)]
    for i in range(9):
        xx = -hx + 0.5 + i * (CL - 1.0) / 8
        P += [box(xx - 0.05, xx + 0.05, -hy + 0.05, hy - 0.05, CH - 0.03, CH - 0.005, mat)]
    # portas (+X): duas folhas com painéis corrugados verticais, 4 barras de travamento, alças e dobradiças
    xd = hx - 0.004
    for sy in (-1, 1):
        ya, yb = (0.0, sy * (hy - 0.16))
        P += [box(xd - 0.05, xd, min(ya, yb), max(ya, yb), 0.18, CH - 0.20, mat)]
        P += [corr_wall_x(min(ya, yb) + 0.06, max(ya, yb) - 0.06, xd + 0.02, 1, 0.30, CH - 0.32, mat)]
        for yy in (sy * 0.30, sy * 0.82):
            P += [tube((xd + 0.06, yy, 0.22), (xd + 0.06, yy, CH - 0.24), 0.017, M['steel'], verts=8)]
            P += [box(xd + 0.02, xd + 0.10, yy - 0.04, yy + 0.04, 0.20, 0.27, M['steel'])]
            P += [box(xd + 0.02, xd + 0.10, yy - 0.04, yy + 0.04, CH - 0.31, CH - 0.24, M['steel'])]
            P += [tube((xd + 0.06, yy, 1.18), (xd + 0.16, yy + sy * 0.03, 1.02), 0.012, M['steel'], verts=6)]
            P += [box(xd + 0.03, xd + 0.08, yy - 0.025, yy + 0.025, 1.05, 1.32, M['steel'])]
        for zz in (0.55, 1.30, 2.05):
            P += [cyl(xd + 0.03, sy * (hy - 0.17), zz, 0.03, 0.14, M['steel'], verts=10)]
    # marcação gasta: armador grande, código BIC, tara (lado -Y e lado +Y)
    fy_m = corr_fn(-hy + 0.002, -hy + 0.038, -hx + 0.16)
    fy_p = corr_fn(hy - 0.002, hy - 0.038, -hx + 0.16)
    for side in (-1, 1):
        t1 = painted(brand, -0.55, 1.55, 3.6, 0.62, M['ink_white'], y=0.0, font=STENCIL, erode=0.36)
        t2 = painted(code, 1.6, 2.15, 1.7, 0.16, M['ink_white'], y=0.0, erode=0.30)
        t3 = painted("MAX GROSS 30.480 KG\nTARE  2.230 KG", 2.05, 0.75, 1.0, 0.20, M['ink_white'], y=0.0, erode=0.30)
        if side == 1:
            rotz([t1, t2, t3], 180)
            bpy.context.view_layer.update()
            for t in (t1, t2, t3):
                t.data.transform(t.matrix_world)
                t.matrix_world = Matrix.Identity(4)
                wrap_y(t, lambda x: fy_p(x) + 0.0025)
        else:
            for t in (t1, t2, t3):
                wrap_y(t, lambda x: fy_m(x) - 0.0025)
        P += [t1, t2, t3]
    door_txt = painted(code + "\n22G1", 0.0, 0.0, 0.42, 0.20, M['ink_white'], y=0.0, erode=0.30)
    xform([door_txt], Matrix.Rotation(math.radians(90), 4, 'Z'))
    move([door_txt], (0.0, -0.56, 2.05))
    bpy.context.view_layer.update()
    door_txt.data.transform(door_txt.matrix_world)
    door_txt.matrix_world = Matrix.Identity(4)
    fdoor = corr_fn(xd + 0.02, xd - 0.016, -(hy - 0.16) + 0.06)
    for v in door_txt.data.vertices:
        v.co.x = fdoor(v.co.y) + 0.0025
    door_txt.data.update()
    P += [door_txt]
    # base no z=0, comprimento em X
    d[name] = P


def cacamba(d, name, mat, filling, seed):
    """Caçamba estacionária brasileira (fundo 2,6 m / boca 3,7 m / 1,8 m / 1,2 m): chapas laterais trapezoidais com
    nervuras, cabeceiras inclinadas, aro de topo, sapatas, olhais de içamento; 'DISK ENTULHO' gasto nos dois lados."""
    random.seed(seed)
    P = []
    b, t, w, h = 1.30, 1.85, 0.90, 1.22
    for sy in (-1, 1):
        P += [prism([(-b, 0.10), (b, 0.10), (t, h), (-t, h)], 'Y', sy * w - 0.025 * sy, sy * w, mat)]
        for xx in (-1.08, 1.08):
            xt = xx * (1 + 0.42 * 0.5)
            P += [prism([(xx - 0.04, 0.10), (xx + 0.04, 0.10), (xt + 0.04, h - 0.06), (xt - 0.04, h - 0.06)], 'Y', sy * w, sy * w + 0.045 * sy, mat)]
    for sx in (-1, 1):
        P += [prism([(sx * b, 0.10), (sx * (b - 0.025), 0.10), (sx * (t - 0.025), h), (sx * t, h)], 'Y', -w, w, mat)]
        for yy in (-0.55, 0.0, 0.55):
            P += [prism([(sx * b, 0.12), (sx * (b + 0.045), 0.12), (sx * (t + 0.045), h - 0.05), (sx * t, h - 0.05)], 'Y', yy - 0.035, yy + 0.035, mat)]
        for sy in (-1, 1):
            P += [torus(sx * 1.55, sy * (w + 0.06), 0.92, 0.07, 0.018, M['steel'], seg=14, mseg=6, rot=(math.pi / 2, 0, 0))]
    P += [box(-b, b, -w, w, 0.08, 0.11, mat)]
    for yy in (-0.62, 0.62):
        P += [box(-b - 0.05, b + 0.05, yy - 0.07, yy + 0.07, 0.0, 0.10, M['steel'])]
    for sy in (-1, 1):
        P += [box(-t - 0.03, t + 0.03, sy * w - 0.04, sy * w + 0.05, h - 0.06, h + 0.03, mat, bevel=0.01)]
    for sx in (-1, 1):
        P += [box(sx * t - 0.05, sx * t + 0.04, -w - 0.04, w + 0.05, h - 0.06, h + 0.03, mat, bevel=0.01)]
    for sy in (-1, 1):
        y = sy * (w + 0.046)
        a = painted("DISK ENTULHO", 0.0, 0.80, 1.85, 0.30, M['ink_black'], y=-(w + 0.001), font=STENCIL, erode=0.34)
        c = painted("3222-0404 · 24 H", 0.0, 0.45, 1.5, 0.16, M['ink_black'], y=-(w + 0.001), erode=0.34)
        if sy == 1:
            rotz([a, c], 180)
        P += [a, c]
    # carga
    if filling == "entulho":
        P += [heightfield(-1.55, 1.55, -0.85, 0.85, lambda x, y: 1.12 + 0.30 * (1 - (x / 1.6) ** 2) * (1 - (y / 0.9) ** 2) + 0.12 * noise.noise(Vector((x * 1.8, y * 1.8, 3.1))), M['rubble'], 20, 12)]
        for i in range(26):
            x, y = random.uniform(-1.3, 1.3), random.uniform(-0.7, 0.7)
            z = 1.12 + 0.30 * (1 - (x / 1.6) ** 2) * (1 - (y / 0.9) ** 2)
            o = box(-0.10, 0.10, -0.05, 0.05, -0.045, 0.045, M['brick'] if i % 3 else M['concrete'])
            xform([o], Matrix.Rotation(random.uniform(-0.8, 0.8), 4, 'X') @ Matrix.Rotation(random.uniform(0, 6.3), 4, 'Z'))
            P += move([o], (x, y, z))
        for i in range(4):
            x = random.uniform(-1.0, 1.0)
            P += [box(-0.05, 0.05, -0.012, 0.012, -0.7, 0.7, M['wood_dark'])]
            xform([P[-1]], Matrix.Rotation(random.uniform(0.5, 1.2), 4, 'Y') @ Matrix.Rotation(random.uniform(0, 3), 4, 'Z'))
            move([P[-1]], (x, random.uniform(-0.5, 0.5), 1.35))
    else:
        P += [heightfield(-1.55, 1.55, -0.85, 0.85, lambda x, y: 0.95 + 0.18 * noise.noise(Vector((x * 1.5, y * 1.5, 7.7))), M['rust'], 18, 10)]
        for i in range(16):
            ln = random.uniform(1.2, 2.6)
            o = box(-ln / 2, ln / 2, -0.06, 0.06, -0.012, 0.012, M['wood'] if i % 2 else M['wood_dark'])
            xform([o], Matrix.Rotation(random.uniform(-0.35, 0.35), 4, 'Y') @ Matrix.Rotation(random.uniform(-0.5, 0.5), 4, 'Z'))
            P += move([o], (random.uniform(-0.6, 0.6), random.uniform(-0.6, 0.6), 1.05 + i * 0.012))
        for i in range(8):
            a = Vector((random.uniform(-1.4, 0.0), random.uniform(-0.7, 0.7), random.uniform(0.95, 1.2)))
            bvec = a + Vector((random.uniform(1.2, 2.2), random.uniform(-0.4, 0.4), random.uniform(0.0, 0.4)))
            P += [tube(a, bvec, random.uniform(0.02, 0.04), M['rust_light'], verts=8)]
        P += [box(-0.45, 0.45, -0.02, 0.02, 0.0, 1.0, M['wood'])]
        xform([P[-1]], Matrix.Rotation(-0.5, 4, 'Y'))
        move([P[-1]], (1.2, 0.3, 0.9))
    d[name] = P


def build_cont(d):
    container(d, "DP_Container20A", M['cont_blue'], "PORTOMAR", "PMRU 204417 3", 1)
    container(d, "DP_Container20B", M['cont_red'], "SUL-ATLÂNTICA", "SATU 881250 6", 2)
    container(d, "DP_Container20C", M['cont_green'], "LOTE 04", "FVLU 000413 1", 3)
    cacamba(d, "DP_CacambaEntulho", M['orange'], "entulho", 11)
    cacamba(d, "DP_CacambaSucata", M['yellow'], "sucata", 12)


# ================================================================== MÁQUINAS, BALANÇA, PRENSADOS
def crushed_slab(paint, seed, L=3.9, W=1.72, H=0.40):
    random.seed(seed)
    P = []
    H = random.uniform(0.34, 0.48)
    body = box(-L / 2, L / 2, -W / 2, W / 2, -H / 2, H / 2, paint)
    jitter(body, 0.06, 1.2, seed, zmul=0.8, subdiv=6)
    jitter(body, 0.028, 5.0, seed + 0.5, zmul=1.0)
    for v in body.data.vertices:
        k = abs(v.co.x) / (L / 2)
        v.co.z *= 1.0 - 0.30 * k ** 3
        if v.co.z > 0:
            v.co.z += 0.05 * noise.noise(Vector((v.co.x * 2.2, v.co.y * 2.2, seed)))
    body.data.update()
    P += [body]
    # faixa de vidro moído / colunas amassadas (irregular, não um adesivo)
    band = box(-L * 0.26, L * 0.20, -W / 2 - 0.02, W / 2 + 0.02, -0.04, 0.10, M['glass_crush'])
    jitter(band, 0.035, 4.0, seed + 1, subdiv=4)
    P += [band]
    for k in range(5):
        cx = random.uniform(-L * 0.2, L * 0.15)
        P += [box(cx - 0.03, cx + 0.03, -W / 2 - 0.025, W / 2 + 0.025, -0.05, 0.11, paint)]
        xform([P[-1]], Matrix.Translation((cx, 0, 0)) @ Matrix.Rotation(random.uniform(-0.5, 0.5), 4, 'Y') @ Matrix.Translation((-cx, 0, 0)))
    # rebarbas de chapa rasgada nas bordas
    for k in range(6):
        fl = box(-0.18, 0.18, -0.006, 0.006, -0.08, 0.08, paint)
        jitter(fl, 0.03, 6.0, seed + k, subdiv=2)
        sy = random.choice((-1, 1))
        xform([fl], Matrix.Rotation(random.uniform(-0.6, 0.6), 4, 'X') @ Matrix.Rotation(random.uniform(-0.4, 0.4), 4, 'Z'))
        P += move([fl], (random.uniform(-L * 0.45, L * 0.45), sy * (W / 2 + 0.01), random.uniform(-H * 0.3, H * 0.3)))
    # escapamento e longarina enferrujados aparecendo por baixo
    P += [tube((-L * 0.45, 0.35, -H / 2 + 0.02), (L * 0.40, 0.42, -H / 2 + 0.03), 0.028, M['rust'], verts=8)]
    P += [box(-L * 0.42, L * 0.42, -W / 2 + 0.08, -W / 2 + 0.16, -H / 2 - 0.01, -H / 2 + 0.06, M['rust'])]
    for sx in (-1, 1):
        P += [cyl(sx * L * 0.33, -W / 2 + 0.03, -0.05, 0.27, 0.10, M['rubber'], axis='Y', verts=18)]
        P += [cyl(sx * L * 0.33, -W / 2 - 0.005, -0.05, 0.17, 0.04, M['rust_light'], axis='Y', verts=14)]
    P += [box(L / 2 - 0.06, L / 2 + 0.03, -W / 2 + 0.05, W / 2 - 0.05, -0.12, 0.02, M['plastic_black'])]
    for sy in (-1, 1):
        P += [box(L / 2 - 0.02, L / 2 + 0.035, sy * (W / 2 - 0.25) - 0.12, sy * (W / 2 - 0.25) + 0.12, 0.02, 0.09, M['chips'])]
    for o in P:
        o.matrix_world = Matrix.Translation((0, 0, H / 2)) @ o.matrix_world
    return P, H


def crushed_stack(d, name, n, seed):
    """Pilha de carros prensados (fardos de lataria com faixa de vidro moído, rodas esmagadas, para-choques)."""
    random.seed(seed)
    P, z = [], 0.0
    cols = list(range(len(M['car'])))
    random.shuffle(cols)
    for i in range(n):
        s, hh = crushed_slab(M['car'][cols[i % len(cols)]], seed * 10 + i)
        ang = random.uniform(-5, 5) + (180 if random.random() < 0.5 else 0)
        rotz(s, ang)
        tilt = Matrix.Rotation(math.radians(random.uniform(-2.5, 2.5)), 4, 'X')
        xform(s, tilt)
        move(s, (random.uniform(-0.10, 0.10), random.uniform(-0.08, 0.08), z))
        P += s
        z += hh * 0.93
    d[name] = P


def forklift(d):
    """Empilhadeira a gás 2,5 t (garfos para -Y, abaixados), cabine aberta com santo-antônio, cilindro de GLP,
    giroflex, contrapeso com '2,5 T' gasto."""
    P = []
    Y = M['forklift']
    P += [box(-0.55, 0.55, -0.62, 0.90, 0.16, 0.55, Y, bevel=0.03)]
    P += [box(-0.58, 0.58, 0.55, 1.06, 0.16, 1.02, Y, bevel=0.08, seg=3)]
    P += [box(-0.50, 0.50, -0.20, 0.60, 0.55, 0.92, Y, bevel=0.04)]
    P += [box(-0.26, 0.26, 0.05, 0.45, 0.92, 1.02, M['seat'], bevel=0.03)]
    P += [box(-0.24, 0.24, 0.40, 0.50, 1.00, 1.42, M['seat'], bevel=0.04)]
    P += [box(-0.26, 0.26, -0.60, -0.36, 0.55, 1.20, M['black'], bevel=0.02)]
    st = torus(0, 0, 0, 0.17, 0.016, M['plastic_black'], seg=20, mseg=6)
    xform([st], Matrix.Rotation(math.radians(55), 4, 'X'))
    P += move([st], (0, -0.30, 1.32))
    P += [tube((0, -0.42, 1.15), (0, -0.30, 1.32), 0.02, M['black'], verts=8)]
    for lv in (-0.10, 0.0, 0.10):
        P += [tube((lv, -0.50, 1.10), (lv, -0.58, 1.32), 0.008, M['black'], verts=6)]
        P += [sphere(lv, -0.58, 1.33, 0.02, M['plastic_black'], seg=8, rings=6)]
    for sx in (-1, 1):
        P += [tube((sx * 0.50, -0.55, 0.55), (sx * 0.50, -0.45, 2.10), 0.035, M['black'], verts=8)]
        P += [tube((sx * 0.50, 0.80, 1.00), (sx * 0.50, 0.70, 2.10), 0.035, M['black'], verts=8)]
        P += [box(sx * 0.50 - 0.03, sx * 0.50 + 0.03, -0.48, 0.73, 2.07, 2.13, M['black'])]
    for i in range(7):
        yy = -0.45 + i * (1.15 / 6)
        P += [box(-0.50, 0.50, yy - 0.015, yy + 0.015, 2.09, 2.12, M['black'])]
    P += [cyl(0, 0.60, 2.17, 0.06, 0.09, M['beacon'], verts=14)]
    for sx in (-1, 1):
        P += [box(sx * 0.50 - 0.06, sx * 0.50 + 0.06, -0.52, -0.46, 1.86, 1.96, M['black'])]
        P += [box(sx * 0.50 - 0.045, sx * 0.50 + 0.045, -0.525, -0.52, 1.875, 1.945, M['lamp_cool'])]
    # mastro, carro e garfos
    for sx in (-1, 1):
        P += [box(sx * 0.38 - 0.05, sx * 0.38 + 0.05, -0.86, -0.72, 0.08, 2.25, M['black'])]
        P += [box(sx * 0.29 - 0.04, sx * 0.29 + 0.04, -0.90, -0.80, 0.12, 2.20, M['steel'])]
    for zz in (0.25, 1.20, 2.18):
        P += [box(-0.42, 0.42, -0.86, -0.76, zz - 0.04, zz + 0.04, M['black'])]
    P += [tube((0, -0.78, 0.15), (0, -0.78, 1.70), 0.05, M['black'], verts=12)]
    P += [tube((0, -0.78, 1.70), (0, -0.78, 2.15), 0.032, M['inox'], verts=12)]
    for sx in (-1, 1):
        for zz in (1.9, 2.15):
            P += [torus(sx * 0.12, -0.80, zz, 0.06, 0.012, M['steel'], seg=12, mseg=5, rot=(0, math.pi / 2, 0))]
    P += [box(-0.52, 0.52, -1.00, -0.92, 0.10, 0.62, M['black'])]
    for xx in (-0.45, -0.25, -0.05, 0.15, 0.35):
        P += [box(xx - 0.015, xx + 0.015, -0.98, -0.94, 0.62, 1.20, M['black'])]
    P += [box(-0.50, 0.50, -0.98, -0.94, 1.17, 1.21, M['black'])]
    for sx in (-1, 1):
        P += [box(sx * 0.27 - 0.05, sx * 0.27 + 0.05, -1.05, -1.00, 0.05, 0.66, M['steel'])]
        P += [prism([(-2.12, 0.035), (-1.00, 0.035), (-1.00, 0.10), (-1.98, 0.085), (-2.12, 0.05)], 'X', sx * 0.27 - 0.05, sx * 0.27 + 0.05, M['steel'])]
    # rodas
    for sx in (-1, 1):
        P += [cyl(sx * 0.63, -0.55, 0.33, 0.33, 0.24, M['rubber'], axis='X', verts=24, bevel=0.03)]
        P += [cyl(sx * 0.66, -0.55, 0.33, 0.19, 0.22, M['red'], axis='X', verts=18)]
        P += [cyl(sx * 0.60, 0.78, 0.25, 0.25, 0.20, M['rubber'], axis='X', verts=22, bevel=0.03)]
        P += [cyl(sx * 0.62, 0.78, 0.25, 0.14, 0.19, M['red'], axis='X', verts=16)]
        P += [box(sx * 0.52, sx * 0.80, -0.88, -0.22, 0.62, 0.66, Y)]
    # GLP no contrapeso
    P += [cyl(0, 1.12, 1.24, 0.16, 0.78, M['galv'], axis='X', verts=20, bevel=0.04)]
    for sx in (-1, 1):
        P += [box(sx * 0.30 - 0.02, sx * 0.30 + 0.02, 0.98, 1.24, 1.02, 1.12, M['black'])]
    P += [cyl(0.42, 1.12, 1.24, 0.03, 0.06, M['inox'], axis='X', verts=10)]
    P.append(painted_back("2,5 T", 0.0, 0.62, 0.40, 0.14, M['ink_black'], y=1.065, font=STENCIL, erode=0.25))
    d['DP_Forklift'] = P


def weighbridge(d):
    """Balança rodoviária 60 t: plataforma de chapa xadrez 3,2 x 9 m (topo +0,10), cantoneira de borda, muretas de
    concreto com zebrado amarelo/preto, rampas nas cabeceiras e tampas das células de carga; 'BALANÇA 60 T' no piso."""
    P = []
    P += [box(-1.60, 1.60, -4.50, 4.50, 0.0, 0.10, M['checker'], bevel=0.008)]
    for sx in (-1, 1):
        P += [box(sx * 1.60 - 0.05, sx * 1.60, -4.50, 4.50, 0.085, 0.108, M['steel'])]
        P += [box(sx * 1.62, sx * 1.92, -4.60, 4.60, 0.0, 0.22, M['concrete'], bevel=0.02)]
        n = 0
        y = -4.60
        while y < 4.60 - 1e-3:
            y1 = min(4.60, y + 0.40)
            P += [box(sx * 1.621, sx * 1.919, y, y1, 0.22, 0.2215, M['hazard_y'] if n % 2 == 0 else M['hazard_k'])]
            xin = sx * 1.6195
            P += [box(xin - 0.0008, xin + 0.0008, y, y1, 0.10, 0.22, M['hazard_y'] if n % 2 == 0 else M['hazard_k'])]
            y = y1
            n += 1
    for sy in (-1, 1):
        P += [prism([(sy * 4.50, 0.0), (sy * 5.30, 0.0), (sy * 4.50, 0.10)], 'X', -1.60, 1.60, M['concrete'])]
        P += [box(-1.60, 1.60, sy * 4.50 - 0.03, sy * 4.50 + 0.03, 0.085, 0.104, M['steel'])]
        for sx in (-1, 1):
            P += [box(sx * 1.05 - 0.22, sx * 1.05 + 0.22, sy * 3.85 - 0.22, sy * 3.85 + 0.22, 0.10, 0.106, M['steel'], bevel=0.004)]
    P += [painted_top("BALANÇA 60 T", 0.0, -2.2, 0.1015, 2.6, 0.42, M['ink_yellow'], font=STENCIL, erode=0.42)]
    P += [painted_top("PARE", 0.0, 3.4, 0.1015, 1.6, 0.48, M['ink_white'], font=STENCIL, erode=0.45)]
    d['DP_Weighbridge'] = P


def scale_kiosk(d):
    """Guarita da balança (2,6 x 2,2 m): alvenaria rebocada e encardida, janelão para a plataforma (-Y), porta no +X,
    laje com beiral, ar-condicionado velho, refletor e painel de LED vermelho no poste ('00000 KG')."""
    P = []
    W2, D2, H = 1.30, 1.10, 2.50
    P += [box(-W2 - 0.12, W2 + 0.12, -D2 - 0.12, D2 + 0.12, 0.0, 0.15, M['concrete'], bevel=0.01)]
    pl = M['plaster']
    P += [box(-W2, W2, D2 - 0.15, D2, 0.15, H, pl)]
    P += [box(-W2, -W2 + 0.15, -D2, D2, 0.15, H, pl)]
    P += [box(W2 - 0.15, W2, 0.40, D2, 0.15, H, pl)]
    P += [box(W2 - 0.15, W2, -D2, -0.55, 0.15, H, pl)]
    P += [box(W2 - 0.15, W2, -0.55, 0.40, 2.12, H, pl)]
    P += [box(W2 - 0.12, W2 - 0.02, -0.52, 0.37, 0.16, 2.10, M['blue'], bevel=0.006)]
    P += [cyl(W2 - 0.005, 0.25, 1.05, 0.03, 0.03, M['inox'], axis='X', verts=10)]
    P += [box(-W2, W2, -D2, -D2 + 0.15, 0.15, 1.00, pl)]
    P += [box(-W2, W2, -D2, -D2 + 0.15, 2.10, H, pl)]
    for xx in (-W2 + 0.075, W2 - 0.075):
        P += [box(xx - 0.075, xx + 0.075, -D2, -D2 + 0.15, 1.0, 2.1, pl)]
    P += [box(-W2 + 0.15, W2 - 0.15, -D2 + 0.05, -D2 + 0.07, 1.0, 2.1, M['glass_dark'])]
    for xx in (-W2 + 0.17, 0.0, W2 - 0.17):
        P += [box(xx - 0.025, xx + 0.025, -D2 + 0.02, -D2 + 0.08, 1.0, 2.1, M['galv'])]
    for zz in (1.02, 2.08):
        P += [box(-W2 + 0.15, W2 - 0.15, -D2 + 0.02, -D2 + 0.08, zz - 0.025, zz + 0.025, M['galv'])]
    P += [box(-W2 - 0.05, W2 + 0.05, -D2 - 0.06, -D2, 0.96, 1.00, M['concrete'])]
    P += [box(-W2 - 0.25, W2 + 0.25, -D2 - 0.30, D2 + 0.25, H, H + 0.14, M['concrete'], bevel=0.01)]
    P += [box(-W2 - 0.30, -W2, 0.10, 0.80, 1.65, 2.05, M['enamel'], bevel=0.02)]
    for i in range(6):
        P += [box(-W2 - 0.305, -W2 - 0.30, 0.15 + i * 0.105, 0.20 + i * 0.105, 1.70, 2.00, M['steel'])]
    P += [box(W2, W2 + 0.12, 0.55, 0.90, 1.30, 1.75, M['galv'], bevel=0.01)]
    P += [tube((W2 + 0.06, 0.72, 1.30), (W2 + 0.06, 0.72, 0.15), 0.015, M['plastic_gray'], verts=8)]
    P += [box(W2 + 0.0, W2 + 0.10, -0.20, 0.10, 2.20, 2.30, M['galv'])]
    P += [box(W2 + 0.03, W2 + 0.10, -0.15, 0.05, 2.15, 2.20, M['lamp'])]
    P.append(painted("BALANÇA", 0.0, 2.30, 1.70, 0.26, M['ink_red'], y=-D2 - 0.0008, font=STENCIL, erode=0.36))
    P.append(painted("PESAGEM · SUCATA", 0.0, 0.62, 1.70, 0.16, M['ink_black'], y=-D2 - 0.0008, erode=0.40))
    # painel de LED no poste (lado -X da janela, voltado para a plataforma)
    P += [tube((-W2 - 0.55, -D2 - 0.25, 0.0), (-W2 - 0.55, -D2 - 0.25, 2.05), 0.04, M['galv'], verts=12)]
    P += [box(-W2 - 1.05, -W2 - 0.05, -D2 - 0.32, -D2 - 0.18, 2.02, 2.42, M['black'], bevel=0.01)]
    P += [box(-W2 - 0.98, -W2 - 0.12, -D2 - 0.325, -D2 - 0.32, 2.07, 2.37, M['glass_dark'])]
    P.append(painted("00000 KG", -W2 - 0.55, 2.22, 0.78, 0.17, M['led_red'], y=-D2 - 0.3265, font=BAHN, erode=0.05))
    d['DP_ScaleKiosk'] = P


def build_mach(d):
    crushed_stack(d, "DP_CrushedStackA", 5, 21)
    crushed_stack(d, "DP_CrushedStackB", 4, 22)
    crushed_stack(d, "DP_CrushedStackC", 3, 23)
    forklift(d)
    weighbridge(d)
    scale_kiosk(d)


# ================================================================== BAIAS DE TRIAGEM
BW, BD = 2.45, 2.10     # meia-largura (X) e meia-profundidade (Y) da carga de uma baia


def bay_h(hmax, seed, back=0.65):
    """Monte encostado no fundo (+Y), caindo para a boca da baia (-Y) e para as laterais."""
    off = Vector((seed * 3.1, seed * 1.7, 0))

    def f(x, y):
        ex = max(0.0, 1.0 - (abs(x) / BW) ** 4)
        fy = (y + BD) / (2 * BD)
        ey = max(0.0, min(1.0, (y + BD) / 0.6)) * max(0.0, min(1.0, (BD - y) / 0.15 + 0.4))
        return hmax * ex * ey * ((1 - back) + back * fy) + 0.12 * hmax * noise.noise(Vector((x * 1.3, y * 1.3, 0)) + off) * ex * ey
    return f


def fill_ferro(d):
    """Baia do FERRO: monte de sucata ferrosa com vergalhões, tubos, perfis I, cantoneiras, chapas e aros."""
    random.seed(31)
    h = bay_h(1.15, 31)
    P = [heightfield(-BW, BW, -BD, BD, h, M['rust'], 30, 24)]
    for i in range(70):
        x, y = random.uniform(-BW * 0.85, BW * 0.85), random.uniform(-BD * 0.8, BD * 0.9)
        z = h(x, y)
        kind = random.random()
        yaw = random.uniform(0, math.pi)
        L = random.uniform(1.0, 3.0)
        a = Vector((x - math.cos(yaw) * L / 2, y - math.sin(yaw) * L / 2, 0))
        b = Vector((x + math.cos(yaw) * L / 2, y + math.sin(yaw) * L / 2, 0))
        for v in (a, b):
            v.x = max(-BW, min(BW, v.x))
            v.y = max(-BD, min(BD, v.y))
            v.z = h(v.x, v.y) + 0.02
        if kind < 0.40:
            P += [tube(a, b, random.uniform(0.008, 0.016), M['rust'], verts=6)]
        elif kind < 0.62:
            P += [tube(a + Vector((0, 0, 0.05)), b + Vector((0, 0, 0.05)), random.uniform(0.035, 0.07), random.choice([M['rust'], M['rust_light'], M['steel']]), verts=10)]
        elif kind < 0.78:
            o = [box(-L / 2, L / 2, -0.06, 0.06, 0.0, 0.012, M['rust']), box(-L / 2, L / 2, -0.06, 0.06, 0.148, 0.16, M['rust']),
                 box(-L / 2, L / 2, -0.006, 0.006, 0.0, 0.16, M['rust'])]
            xform(o, Matrix.Rotation(random.uniform(-0.3, 0.3), 4, 'Y') @ Matrix.Rotation(random.uniform(-1.4, 1.4), 4, 'X'))
            rotz(o, math.degrees(yaw))
            P += move(o, (x, y, z))
        elif kind < 0.92:
            o = box(-0.5, 0.5, -0.4, 0.4, -0.004, 0.004, random.choice([M['rust'], M['rust_light']]))
            jitter(o, 0.04, 2.0, i, subdiv=2)
            xform([o], Matrix.Rotation(random.uniform(-0.6, 0.6), 4, 'X') @ Matrix.Rotation(random.uniform(-0.5, 0.5), 4, 'Y'))
            rotz([o], math.degrees(yaw))
            P += move([o], (x, y, z + 0.05))
        else:
            P += [torus(x, y, z + 0.05, 0.25, 0.025, M['rust_light'], seg=18, mseg=6, rot=(random.uniform(-0.5, 0.5), random.uniform(-0.5, 0.5), 0))]
    d['DP_FillFerro'] = P


def fill_aluminio(d):
    """Baia do ALUMÍNIO: fardos de latinha prensada (com lascas coloridas dos rótulos) em 2 camadas no fundo,
    fardos soltos na frente e 2 big bags de ráfia transbordando de latas."""
    random.seed(32)
    P = []
    chips = [M['chips'], M['chips_b'], M['chips_g'], M['ink_yellow'], M['ink_white']]

    def bale(x, y, z, yaw, s):
        o = box(-0.40, 0.40, -0.30, 0.30, 0.0, 0.52, M['alu'], bevel=0.02)
        jitter(o, 0.022, 4.0, s, subdiv=2)
        Q = [o]
        for k in range(18):
            side = random.choice([(0, -0.305), (0, 0.305), (-0.405, 0), (0.405, 0)])
            cx = side[0] if side[0] else random.uniform(-0.35, 0.35)
            cy = side[1] if side[1] else random.uniform(-0.25, 0.25)
            hx_, hy_ = (0.004, 0.035) if side[0] else (0.035, 0.004)
            c = box(-hx_, hx_, -hy_, hy_, -0.02, 0.02, random.choice(chips))
            Q += move([c], (cx, cy, random.uniform(0.05, 0.47)))
        for zz in (0.12, 0.40):
            Q += [box(-0.41, 0.41, -0.31, 0.31, zz - 0.008, zz + 0.008, M['steel'])]
        rotz(Q, yaw)
        return move(Q, (x, y, z))
    for layer in range(2):
        for i in range(5):
            P += bale(-1.90 + i * 0.95, 1.65, layer * 0.53, random.uniform(-4, 4), i + layer * 10)
    for i in range(4):
        P += bale(-1.70 + i * 1.05, 0.95, 0.0, random.uniform(-6, 6), 40 + i)
    P += bale(-0.4, 1.65, 1.06, 12.0, 77)
    for (x, y) in ((-1.55, -1.05), (1.45, -1.15)):
        bag = box(-0.45, 0.45, -0.45, 0.45, 0.0, 0.92, M['raffia'], bevel=0.08, seg=3)
        jitter(bag, 0.035, 2.5, x, subdiv=2)
        P += move([bag], (x, y, 0))
        for sx in (-1, 1):
            for sy in (-1, 1):
                P += [torus(x + sx * 0.36, y + sy * 0.36, 0.98, 0.07, 0.012, M['raffia'], seg=10, mseg=4, rot=(math.pi / 2, 0, math.atan2(sy, sx)))]
        for k in range(30):
            cx, cy = x + random.uniform(-0.38, 0.38), y + random.uniform(-0.38, 0.38)
            c = cyl(0, 0, 0, 0.033, random.uniform(0.05, 0.11), random.choice([M['alu'], M['alu'], M['chips'], M['chips_b']]), verts=10)
            jitter(c, 0.008, 20.0, k)
            xform([c], Matrix.Rotation(random.uniform(0, 3), 4, 'X') @ Matrix.Rotation(random.uniform(0, 6), 4, 'Z'))
            P += move([c], (cx, cy, 0.93 + random.uniform(0, 0.10)))
    for k in range(25):
        c = cyl(0, 0, 0, 0.033, random.uniform(0.04, 0.10), random.choice([M['alu'], M['chips'], M['chips_g']]), verts=10)
        jitter(c, 0.008, 20.0, k + 99)
        xform([c], Matrix.Rotation(math.pi / 2, 4, 'X') @ Matrix.Rotation(random.uniform(0, 6), 4, 'Z'))
        P += move([c], (random.uniform(-2.2, 2.2), random.uniform(-1.9, 0.5), 0.033))
    d['DP_FillAluminio'] = P


def fill_cobre(d):
    """Baia do COBRE: bobina de cabo em carretel de madeira, rolos de fio esmaltado em palete, estatores de motor,
    feixes de fio descascado e um montinho de sucata misturada no fundo."""
    random.seed(33)
    P = [heightfield(-BW, BW, 0.2, BD, lambda x, y: 0.55 * max(0, 1 - (abs(x) / BW) ** 4) * max(0, min(1, (y - 0.2) / 0.8)) * max(0.0, min(1.0, (BD - y) / 0.2 + 0.3)) + 0.06 * noise.noise(Vector((x * 2, y * 2, 5))), M['rust_light'], 24, 12)]
    # carretel grande em pé, eixo em X
    for sx in (-1, 1):
        P += [cyl(-1.55 + sx * 0.30, 1.30, 0.60, 0.60, 0.05, M['wood'], axis='X', verts=24)]
    P += [cyl(-1.55, 1.30, 0.60, 0.42, 0.55, M['copper_dull'], axis='X', verts=24)]
    for k in range(5):
        P += [torus(-1.55 - 0.24 + k * 0.12, 1.30, 0.60, 0.42, 0.018, M['copper'], seg=24, mseg=5, rot=(0, math.pi / 2, 0))]
    # palete com rolos de fio
    P += pallet(0.10, 1.10, 0.0)
    for (x, y, z) in ((-0.20, 0.85, 0.144), (0.40, 0.85, 0.144), (-0.20, 1.35, 0.144), (0.40, 1.35, 0.144), (0.10, 1.10, 0.31), (-0.20, 0.85, 0.31)):
        P += [torus(x, y, z + 0.08, 0.20, 0.08, M['copper'], seg=22, mseg=8)]
    # palete com estatores
    P += pallet(1.55, 0.95, 0.0, yaw=90)
    for k in range(9):
        x, y = 1.55 + random.uniform(-0.35, 0.35), 0.95 + random.uniform(-0.45, 0.45)
        z = 0.144 + (k // 4) * 0.20
        P += [cyl(x, y, z + 0.09, 0.16, 0.18, M['steel'], verts=18)]
        P += [cyl(x, y, z + 0.09, 0.12, 0.20, M['copper_dull'], verts=16)]
    # feixes de fio descascado no chão
    for b in range(3):
        cx, cy = -0.9 + b * 0.9, -1.0 - b * 0.25
        for k in range(14):
            a = Vector((cx - 0.8, cy + random.uniform(-0.12, 0.12), 0.02 + random.uniform(0, 0.06)))
            bvec = Vector((cx + 0.8, cy + random.uniform(-0.12, 0.12), 0.02 + random.uniform(0, 0.06)))
            P += [tube(a, bvec, 0.006, M['copper'], verts=5)]
        for t in (-0.5, 0.5):
            P += [torus(cx + t, cy, 0.05, 0.10, 0.012, M['black'], seg=12, mseg=4, rot=(0, math.pi / 2, 0))]
    d['DP_FillCobre'] = P


def fill_mista(d):
    """Baia da SUCATA MISTA: linha branca (geladeiras, máquina de lavar, fogão, micro-ondas), quadro de bicicleta,
    porta de carro, radiadores e TV de tubo sobre um monte baixo de ferro miúdo."""
    random.seed(34)
    h = bay_h(0.55, 34, back=0.8)
    P = [heightfield(-BW, BW, -BD, BD, h, M['rust'], 26, 20)]
    E = M['enamel']
    # geladeira em pé no fundo-esquerdo
    g = [box(-0.32, 0.32, -0.34, 0.34, 0.0, 1.62, E, bevel=0.03), box(-0.31, 0.31, -0.345, -0.34, 1.10, 1.11, M['steel']),
         box(0.22, 0.25, -0.38, -0.345, 1.20, 1.45, M['inox'])]
    rotz(g, 8)
    P += move(g, (-1.80, 1.55, 0.0))
    # geladeira deitada
    g2 = [box(-0.80, 0.80, -0.32, 0.32, 0.0, 0.66, E, bevel=0.03), box(0.10, 0.11, -0.32, 0.32, 0.0, 0.66, M['steel'])]
    rotz(g2, -14)
    P += move(g2, (-0.35, 1.45, h(-0.35, 1.45) * 0.6))
    # máquina de lavar
    w = [box(-0.30, 0.30, -0.30, 0.30, 0.0, 0.86, E, bevel=0.02), torus(0, -0.305, 0.45, 0.17, 0.025, M['galv'], seg=20, mseg=6, rot=(math.pi / 2, 0, 0)),
         cyl(0, -0.30, 0.45, 0.16, 0.01, M['glass_crush'], axis='Y', verts=20), box(-0.28, 0.28, -0.31, -0.25, 0.74, 0.84, M['plastic_gray'])]
    rotz(w, -20)
    P += move(w, (1.20, 1.40, 0.0))
    # fogão
    f = [box(-0.27, 0.27, -0.30, 0.30, 0.0, 0.84, E, bevel=0.02), box(-0.22, 0.22, -0.305, -0.30, 0.15, 0.60, M['glass_crush'])]
    for (bx, by) in ((-0.12, -0.12), (0.12, -0.12), (-0.12, 0.12), (0.12, 0.12)):
        f += [cyl(bx, by, 0.85, 0.06, 0.02, M['black'], verts=12)]
    for k in range(4):
        f += [cyl(-0.18 + k * 0.12, -0.31, 0.72, 0.022, 0.03, M['black'], axis='Y', verts=10)]
    xform(f, Matrix.Rotation(math.radians(-12), 4, 'X'))
    rotz(f, 25)
    P += move(f, (0.30, 0.55, 0.05))
    # micro-ondas e TV de tubo
    P += move(rotz([box(-0.25, 0.25, -0.18, 0.18, 0.0, 0.30, M['plastic_black'], bevel=0.01), box(-0.20, 0.10, -0.185, -0.18, 0.05, 0.25, M['glass_crush'])], -30), (2.00, 0.20, 0.0))
    P += move(rotz([box(-0.28, 0.28, -0.25, 0.25, 0.0, 0.45, M['plastic_gray'], bevel=0.03), box(-0.22, 0.22, -0.255, -0.25, 0.06, 0.38, M['glass_crush'])], 160), (-1.30, -0.40, 0.0))
    # quadro de bicicleta encostado
    pts = [Vector((0, 0, 0.35)), Vector((0.55, 0, 0.35)), Vector((0.45, 0, 0.80)), Vector((0.0, 0, 0.75))]
    bike = [tube(pts[0], pts[1], 0.015, M['red']), tube(pts[1], pts[2], 0.018, M['red']), tube(pts[2], pts[3], 0.016, M['red']), tube(pts[3], pts[0], 0.018, M['red']),
            tube(pts[1], pts[1] + Vector((0.40, 0, -0.10)), 0.012, M['red']), torus(0.95, 0, 0.30, 0.30, 0.012, M['galv'], seg=24, mseg=5, rot=(math.pi / 2, 0, 0))]
    xform(bike, Matrix.Rotation(math.radians(-70), 4, 'X'))
    rotz(bike, 15)
    P += move(bike, (-0.90, -1.45, 0.05))
    # porta de carro encostada + radiadores
    door = box(-0.55, 0.55, -0.03, 0.03, 0.0, 0.95, M['car'][3], bevel=0.02)
    jitter(door, 0.02, 3.0, 5, subdiv=2)
    win = box(-0.45, 0.35, -0.035, 0.035, 0.62, 0.92, M['glass_crush'])
    dd = [door, win]
    xform(dd, Matrix.Rotation(math.radians(18), 4, 'X'))
    P += move(dd, (1.60, -0.80, 0.0))
    for k in range(2):
        r = [box(-0.35, 0.35, -0.04, 0.04, 0.0, 0.45, M['copper_dull'])]
        for j in range(8):
            r += [box(-0.33 + j * 0.09, -0.31 + j * 0.09, -0.045, 0.045, 0.02, 0.43, M['rust_light'])]
        rotz(r, 40 + k * 70)
        P += move(r, (0.20 + k * 0.6, -1.40 + k * 0.3, 0.02))
    d['DP_FillMista'] = P


def bay_label(d, name, text):
    """Placa de chapa amarela da baia (1,8 x 0,6) com o material em preto, gasta."""
    P = [box(-0.90, 0.90, -0.006, 0.0, 0.0, 0.60, M['sheet_yellow'], bevel=0.003)]
    for sx in (-1, 1):
        for sz in (0.08, 0.52):
            P += [cyl(sx * 0.84, -0.0065, sz, 0.012, 0.004, M['steel'], axis='Y', verts=8)]
    P.append(painted(text, 0, 0.30, 1.55, 0.36, M['ink_black'], y=-0.0068, font=STENCIL, erode=0.30))
    d[name] = P


def main_sign(d):
    """Letreiro principal pintado em chapa caiada (6,0 x 1,6): nome do ferro-velho e o que ele compra."""
    P = [box(-3.0, 3.0, -0.008, 0.0, 0.0, 1.60, M['sheet_white'], bevel=0.004)]
    for xx in (-2.0, -1.0, 0.0, 1.0, 2.0):
        P += [box(xx - 0.01, xx + 0.01, -0.0095, -0.008, 0.0, 1.60, M['steel'])]
    for sx in (-1, 1):
        for sz in (0.12, 1.48):
            P += [cyl(sx * 2.92, -0.0095, sz, 0.015, 0.004, M['steel'], axis='Y', verts=8)]
    P.append(painted("FERRO-VELHO LOTE 04", 0, 1.12, 5.4, 0.56, M['ink_red'], y=-0.0098, font=STENCIL, erode=0.34))
    P.append(painted("COMPRA E VENDA DE SUCATA\nCOBRE · ALUMÍNIO · FERRO · BATERIA", 0, 0.45, 5.0, 0.52, M['ink_black'], y=-0.0098, erode=0.38))
    d['DP_SignMain'] = P


def build_bays(d):
    fill_ferro(d)
    fill_aluminio(d)
    fill_cobre(d)
    fill_mista(d)
    bay_label(d, "DP_LabelFerro", "FERRO")
    bay_label(d, "DP_LabelAluminio", "ALUMÍNIO")
    bay_label(d, "DP_LabelCobre", "COBRE")
    bay_label(d, "DP_LabelMista", "SUCATA MISTA")
    main_sign(d)


# ================================================================== PROPS (expedição, oficina, iluminação)
def pallet_rack(d, name, variant):
    """Estante porta-palete 2,8 x 1,1 x 3,0 m (montantes azuis contraventados, longarinas laranja), 3 níveis carregados.
    A: sacaria de ráfia, caixas filmadas, big bag. B: tambores, caixas plásticas com peças, mangueiras enroladas."""
    random.seed(40 + variant)
    P = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            P += [box(sx * 1.40 - 0.04, sx * 1.40 + 0.04, sy * 0.50 - 0.035, sy * 0.50 + 0.035, 0.0, 3.0, M['blue'])]
            P += [box(sx * 1.40 - 0.08, sx * 1.40 + 0.08, sy * 0.50 - 0.07, sy * 0.50 + 0.07, 0.0, 0.01, M['steel'])]
        z = 0.15
        k = 0
        while z < 2.8:
            P += [sqtube((sx * 1.40, -0.47, z), (sx * 1.40, 0.47, z), 0.03, M['blue'])]
            z2 = min(2.9, z + 0.6)
            ya, yb = (-0.47, 0.47) if k % 2 == 0 else (0.47, -0.47)
            P += [sqtube((sx * 1.40, ya, z), (sx * 1.40, yb, z2), 0.025, M['blue'])]
            z = z2
            k += 1
    levels = (1.25, 2.40)
    for zl in levels:
        for sy in (-1, 1):
            P += [box(-1.36, 1.36, sy * 0.50 - 0.025, sy * 0.50 + 0.025, zl - 0.10, zl, M['orange'], bevel=0.005)]
    P.append(painted("CARGA MÁX 1000 KG POR NÍVEL", 0.0, 1.20, 1.4, 0.05, M['ink_black'], y=-0.5255, erode=0.25))
    bases = (0.0,) + levels
    for li, zb in enumerate(bases):
        for px in (-0.68, 0.68):
            P += pallet(px, 0.0, zb, yaw=90 if variant else 0)
            top = zb + 0.144
            if variant == 0:
                if li == 0:
                    for layer in range(5):
                        for (dx, dy, yw) in ((-0.22, -0.25, 0), (0.22, -0.25, 0), (-0.22, 0.25, 0), (0.22, 0.25, 0)):
                            P += [sack(px + dx, dy, top + layer * 0.145, 0.42, 0.58, 0.15, yaw=(90 if layer % 2 else 0) + random.uniform(-6, 6), seed=layer * 4 + dx)]
                elif li == 1:
                    if px < 0:
                        for (dx, dy) in ((-0.28, -0.24), (0.28, -0.24), (-0.28, 0.24), (0.28, 0.24)):
                            for kk in range(2):
                                P += [box(px + dx - 0.26, px + dx + 0.26, dy - 0.22, dy + 0.22, top + kk * 0.36, top + kk * 0.36 + 0.35, M['cardboard'], bevel=0.005)]
                    else:
                        film = box(px - 0.57, px + 0.57, -0.48, 0.48, top, top + 0.74, M['film'], bevel=0.03, seg=2)
                        jitter(film, 0.008, 5.0, 9, subdiv=1)
                        P += [film]
                else:
                    if px < 0:
                        bag = box(-0.46, 0.46, -0.44, 0.44, 0.0, 0.68, M['raffia'], bevel=0.08, seg=3)
                        jitter(bag, 0.03, 2.5, li, subdiv=2)
                        P += move([bag], (px, 0, top))
                    else:
                        for kk in range(3):
                            P += [box(px - 0.45 + kk * 0.05, px + 0.30, -0.35, 0.35, top + kk * 0.2, top + kk * 0.2 + 0.19, M['cardboard'], bevel=0.005)]
            else:
                if li == 0:
                    for (dx, dy) in ((-0.30, -0.25), (0.30, -0.25), (-0.30, 0.25), (0.30, 0.25)):
                        P += drum(px + dx, dy, top, M['drum_blue'] if (dx > 0) == (px > 0) else M['drum_yellow'], h=0.88, r=0.28)
                elif li == 1:
                    for (dx, dy) in ((-0.30, -0.22), (0.30, -0.22), (-0.30, 0.24), (0.30, 0.24)):
                        P += [box(px + dx - 0.27, px + dx + 0.27, dy - 0.20, dy + 0.20, top, top + 0.30, M['plastic_gray'], bevel=0.01)]
                        P += [box(px + dx - 0.24, px + dx + 0.24, dy - 0.17, dy + 0.17, top + 0.03, top + 0.305, M['black'])]
                        for kk in range(3):
                            P += [cyl(px + dx + random.uniform(-0.15, 0.15), dy + random.uniform(-0.1, 0.1), top + 0.30, random.uniform(0.04, 0.08), 0.08, M['steel'], verts=10)]
                else:
                    for kk in range(4):
                        P += [torus(px + random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), top + 0.05 + kk * 0.07, 0.33, 0.035, M['rubber'], seg=24, mseg=6)]
    d[name] = P


def tire_wall(d):
    """Parede de pneus usados (3 colunas de alturas diferentes + 2 encostados), cobertura de esconderijo na oficina."""
    random.seed(50)
    P = []
    for (x, n) in ((-0.78, 8), (0.0, 7), (0.78, 5)):
        for k in range(n):
            P += tire(x + random.uniform(-0.04, 0.04), random.uniform(-0.04, 0.04), 0.105 + k * 0.205, M['galv'] if random.random() < 0.25 else None)
    for (x, yaw) in ((-0.45, 8), (0.55, -12)):
        P += tire(x, -0.46, 0.33, M['rust_light'], rot=(math.radians(78), 0, math.radians(yaw)))
    d['DP_TireWall'] = P


def workbench(d):
    """Bancada de oficina 2,4 m (estrutura de cantoneira, tampo de madeira encardido) com morsa, esmeril, caixa de
    ferramentas e peças; painel de ferramentas na parede com silhuetas pintadas; prateleira com latas. Fundo em +Y."""
    random.seed(51)
    P = []
    for sx in (-1, 1):
        for yy in (-0.33, 0.30):
            P += [box(sx * 1.17 - 0.025, sx * 1.17 + 0.025, yy - 0.025, yy + 0.025, 0.0, 0.86, M['steel'])]
    P += [box(-1.20, 1.20, -0.37, 0.36, 0.86, 0.92, M['wood_dark'], bevel=0.008)]
    P += [box(-1.15, 1.15, -0.33, 0.30, 0.20, 0.23, M['steel'])]
    P += [box(-0.95, -0.55, -0.25, 0.10, 0.23, 0.43, M['black'], bevel=0.01)]
    P += [box(-0.40, -0.05, -0.20, 0.15, 0.23, 0.41, M['black'], bevel=0.01)]
    P += drum(0.65, 0.0, 0.23, M['drum_blue'], h=0.42, r=0.16)
    # morsa
    P += [box(0.72, 0.92, -0.30, -0.12, 0.92, 0.98, M['blue'])]
    P += [box(0.74, 0.90, -0.37, -0.25, 0.98, 1.10, M['blue'])]
    P += [box(0.74, 0.90, -0.20, -0.12, 0.98, 1.10, M['blue'])]
    P += [tube((0.82, -0.45, 1.02), (0.82, -0.30, 1.02), 0.012, M['inox'], verts=8)]
    P += [tube((0.74, -0.46, 1.02), (0.90, -0.46, 1.02), 0.008, M['inox'], verts=6)]
    # esmeril
    P += [cyl(-0.70, -0.05, 1.04, 0.07, 0.20, M['plastic_gray'], axis='X', verts=16)]
    for sx in (-1, 1):
        P += [cyl(-0.70 + sx * 0.15, -0.05, 1.04, 0.09, 0.03, M['concrete'], axis='X', verts=18)]
        P += [cyl(-0.70 + sx * 0.16, -0.05, 1.06, 0.10, 0.045, M['plastic_gray'], axis='X', verts=18)]
    P += [box(-0.80, -0.60, -0.12, 0.02, 0.92, 0.96, M['plastic_gray'])]
    # caixa de ferramentas vermelha
    P += [box(-0.25, 0.25, -0.05, 0.17, 0.92, 1.14, M['red'], bevel=0.008)]
    P += [tube((-0.15, 0.06, 1.14), (0.15, 0.06, 1.14), 0.01, M['black'], verts=6)]
    # trapo e lata de óleo
    rag = sphere(0.25, -0.22, 0.93, 0.10, M['cloth'], seg=10, rings=6, sz=0.3)
    jitter(rag, 0.02, 8.0, 3)
    P += [rag]
    P += [cyl(0.45, -0.20, 0.99, 0.05, 0.14, M['yellow'], verts=14)]
    # painel de ferramentas (masonite) na parede
    P += [box(-1.20, 1.20, 0.37, 0.39, 0.95, 2.10, M['masonite'])]
    tools = []
    for i in range(7):
        L = 0.14 + i * 0.03
        tools += [box(-1.05 + i * 0.07, -1.03 + i * 0.07, 0.355, 0.37, 1.85 - L, 1.85, M['inox'])]
    for i in range(5):
        tools += [cyl(-0.45 + i * 0.07, 0.36, 1.62, 0.012, 0.22, M['red'] if i % 2 else M['yellow'], verts=8)]
    tools += [box(0.10, 0.13, 0.355, 0.37, 1.30, 1.62, M['wood']), box(0.04, 0.19, 0.35, 0.37, 1.62, 1.68, M['steel'])]
    tools += [box(0.35, 0.75, 0.358, 0.368, 1.40, 1.55, M['steel']), box(0.75, 0.86, 0.355, 0.37, 1.38, 1.57, M['wood_dark'])]
    tools += [torus(-0.9, 0.36, 1.25, 0.12, 0.015, M['black'], seg=14, mseg=5, rot=(math.pi / 2, 0, 0))]
    P += tools
    P += [box(-1.20, 1.20, 0.10, 0.39, 2.20, 2.23, M['wood_dark'])]
    for i in range(7):
        P += [cyl(-1.0 + i * 0.32, 0.25, 2.23 + 0.09, 0.08 if i % 3 else 0.11, 0.18 if i % 3 else 0.22, random.choice([M['red'], M['blue'], M['galv'], M['yellow']]), verts=14)]
    d['DP_Workbench'] = P


def engine_hoist(d):
    """Guincho girafa vermelho com motor 4 cilindros pendurado na corrente, bandeja de óleo embaixo."""
    P = []
    R = M['red']
    for sx in (-1, 1):
        P += [box(sx * 0.42 - 0.04, sx * 0.42 + 0.04, -1.40, 0.30, 0.06, 0.14, R)]
        for yy in (-1.35, 0.25):
            P += [cyl(sx * 0.42, yy, 0.04, 0.04, 0.035, M['black'], axis='X', verts=12)]
    P += [box(-0.46, 0.46, 0.22, 0.30, 0.06, 0.14, R)]
    P += [box(-0.05, 0.05, 0.20, 0.30, 0.14, 1.55, R)]
    P += [sqtube((0, 0.25, 1.45), (0, -1.05, 2.05), 0.085, R)]
    P += [tube((0, 0.18, 0.45), (0, -0.30, 1.62), 0.04, M['black'], verts=10)]
    P += [tube((0, -0.30, 1.62), (0, -0.42, 1.74), 0.022, M['inox'], verts=10)]
    P += [box(-0.06, 0.06, 0.08, 0.20, 0.30, 0.42, M['black'])]
    P += [tube((0.0, 0.14, 0.40), (0.0, 0.45, 0.62), 0.012, M['black'], verts=6)]
    for k in range(9):
        z = 1.98 - k * 0.075
        P += [torus(0, -1.05, z, 0.03, 0.008, M['steel'], seg=8, mseg=4, rot=((math.pi / 2, 0, 0) if k % 2 else (0, math.pi / 2, 0)))]
    P += [torus(0, -1.05, 1.28, 0.05, 0.012, M['steel'], seg=10, mseg=4, rot=(math.pi / 2, 0, 0))]
    eng = []
    eng += [box(-0.22, 0.22, -0.30, 0.30, 0.0, 0.34, M['steel'], bevel=0.02)]
    eng += [box(-0.18, 0.18, -0.28, 0.28, 0.34, 0.46, M['rust_light'], bevel=0.015)]
    eng += [box(-0.12, 0.12, -0.26, 0.26, 0.46, 0.53, M['red'], bevel=0.02)]
    for k in range(4):
        eng += [cyl(0.0, -0.19 + k * 0.127, 0.56, 0.012, 0.06, M['plastic_black'], verts=8)]
    eng += [cyl(0.0, -0.32, 0.18, 0.11, 0.04, M['black'], axis='Y', verts=20)]
    eng += [box(-0.18, 0.18, -0.25, 0.25, -0.12, 0.0, M['black'], bevel=0.01)]
    for k in range(4):
        eng += [tube((0.22, -0.19 + k * 0.127, 0.30), (0.32, -0.10 + k * 0.06, 0.16), 0.022, M['rust'], verts=8)]
    P += move(eng, (0, -1.05, 0.72))
    P += [box(-0.45, 0.45, -1.40, -0.70, 0.0, 0.04, M['steel'])]
    P += [box(-0.38, 0.30, -1.30, -0.80, 0.04, 0.042, M['oil'])]
    d['DP_EngineHoist'] = P


def gas_cage(d):
    """Gaiola de cilindros de oxicorte (2 de oxigênio verdes + 1 de acetileno bordô) com tela, telhadinho e placa."""
    P = []
    G = M['galv']
    xs, ys, H = 0.60, 0.30, 1.75
    for sx in (-1, 1):
        for sy in (-1, 1):
            P += [box(sx * xs - 0.025, sx * xs + 0.025, sy * ys - 0.025, sy * ys + 0.025, 0.0, H, G)]
    for zz in (0.05, 0.90, H - 0.03):
        for sy in (-1, 1):
            P += [box(-xs, xs, sy * ys - 0.015, sy * ys + 0.015, zz - 0.015, zz + 0.015, G)]
        for sx in (-1, 1):
            P += [box(sx * xs - 0.015, sx * xs + 0.015, -ys, ys, zz - 0.015, zz + 0.015, G)]
    for i in range(13):
        x = -xs + 0.05 + i * (2 * xs - 0.1) / 12
        for sy in (-1, 1):
            P += [box(x - 0.003, x + 0.003, sy * ys - 0.003, sy * ys + 0.003, 0.05, H - 0.03, G)]
    for i in range(6):
        y = -ys + 0.05 + i * (2 * ys - 0.1) / 5
        for sx in (-1, 1):
            P += [box(sx * xs - 0.003, sx * xs + 0.003, y - 0.003, y + 0.003, 0.05, H - 0.03, G)]
    for zz in (0.35, 0.65, 1.20, 1.50):
        for sy in (-1, 1):
            P += [box(-xs, xs, sy * ys - 0.003, sy * ys + 0.003, zz - 0.003, zz + 0.003, G)]
    P += [prism([(-xs - 0.08, H), (xs + 0.08, H), (xs + 0.08, H + 0.10), (-xs - 0.08, H + 0.03)], 'Y', -ys - 0.12, ys + 0.12, G)]
    for (x, m) in ((-0.33, M['cyl_green']), (0.0, M['cyl_green']), (0.33, M['cyl_maroon'])):
        P += [lathe([(0.11, 0.02), (0.115, 0.05), (0.115, 1.30), (0.10, 1.40), (0.06, 1.46), (0.035, 1.48)], m, x, 0.02, 0.0, verts=20)]
        P += [lathe([(0.05, 1.47), (0.055, 1.50), (0.055, 1.60), (0.03, 1.64)], M['steel'], x, 0.02, 0.0, verts=12)]
    P += [tube((-xs, -0.05, 1.10), (xs, -0.05, 1.10), 0.006, M['steel'], verts=5)]
    P += [box(-0.25, 0.25, -ys - 0.02, -ys - 0.014, 1.00, 1.30, M['sheet_white'])]
    P.append(painted("INFLAMÁVEL\nNÃO FUME", 0, 1.15, 0.44, 0.24, M['ink_red'], y=-ys - 0.0205, font=STENCIL, erode=0.25))
    d['DP_GasCage'] = P


def wall_flood(d):
    """Refletor de parede (fundo em +Y): placa, braço em U e corpo inclinado 35° para baixo com vidro aceso."""
    P = [box(-0.10, 0.10, -0.012, 0.0, -0.10, 0.10, M['black'])]
    P += [box(-0.02, 0.02, -0.20, -0.012, -0.02, 0.02, M['black'])]
    body = [box(-0.18, 0.18, -0.07, 0.07, -0.13, 0.13, M['black'], bevel=0.01),
            box(-0.155, 0.155, -0.075, -0.07, -0.11, 0.11, M['lamp_cool'])]
    for k in range(5):
        body += [box(-0.17 + k * 0.085, -0.16 + k * 0.085, 0.07, 0.10, -0.12, 0.12, M['black'])]
    for sx in (-1, 1):
        P += [box(sx * 0.20 - 0.01, sx * 0.20 + 0.01, -0.28, -0.18, -0.02, 0.02, M['black'])]
    xform(body, Matrix.Rotation(math.radians(-35), 4, 'X'))
    P += move(body, (0, -0.25, -0.04))
    d['DP_WallFlood'] = P


def shed_lamp(d):
    """Luminária industrial de galpão (origem no forro): haste, cúpula esmaltada e lâmpada acesa."""
    P = [box(-0.06, 0.06, -0.06, 0.06, -0.02, 0.0, M['black'])]
    P += [tube((0, 0, -0.02), (0, 0, -0.55), 0.012, M['galv'], verts=8)]
    P += [lathe([(0.05, -0.55), (0.08, -0.60), (0.20, -0.70), (0.30, -0.78), (0.34, -0.82)], M['enamel'], verts=24, cap_bottom=False, cap_top=False, double=True)]
    P += [sphere(0, 0, -0.74, 0.07, M['lamp'], seg=14, rings=8)]
    d['DP_ShedLamp'] = P


def plaque(d, name, text, w, h, film, ink, font=BAHN, erode=0.30):
    P = [box(-w / 2, w / 2, -0.004, 0.0, 0.0, h, film, bevel=0.002)]
    for sx in (-1, 1):
        for sz in (0.12, 0.88):
            P += [cyl(sx * (w / 2 - 0.025), -0.0045, h * sz, 0.007, 0.003, M['steel'], axis='Y', verts=8)]
    P.append(painted(text, 0, h / 2, w * 0.84, h * 0.72, ink, y=-0.0048, font=font, erode=erode))
    d[name] = P


def build_props(d):
    pallet_rack(d, "DP_PalletRackA", 0)
    pallet_rack(d, "DP_PalletRackB", 1)
    tire_wall(d)
    workbench(d)
    engine_hoist(d)
    gas_cage(d)
    wall_flood(d)
    shed_lamp(d)
    plaque(d, "DP_SignEPI", "USO\nOBRIGATÓRIO\nDE EPI", 0.60, 0.80, M['sheet_blue'], M['ink_white'])
    plaque(d, "DP_SignForklift", "CUIDADO\nEMPILHADEIRA", 0.70, 0.45, M['sheet_yellow'], M['ink_black'], font=STENCIL)
    plaque(d, "DP_SignPesagem", "TODO CAMINHÃO\nPASSA NA BALANÇA", 0.80, 0.45, M['sheet_white'], M['ink_black'])




# ================================================================== NÍVEL 2 (2026-12-11): level design do pátio
# Monte de sucata central + guindaste de eletroímã (marco visual, bloqueia a reta entrada→portão), fileiras de
# prensados (labirinto leste), contêiner 40' e contêiner aberto (abrigo / esconderijo), cercas improvisadas e
# peças únicas de composição (carroça de catador, motores, baterias, rodas, radiadores, bobinas de cabo).
def mats2():
    def m(key, name, col, **kw):
        M[key] = K.material("Dep" + name, lin(col), **kw)
    cont = dict(rough=0.55, metal=0.55, dirt=0.45, ground_dirt=0.55, rust=0.50, streaks=0.60, color_var=0.18)
    m('cont_brown', 'ContBrown', (0.30, 0.15, 0.08), **cont)
    m('cont_white', 'ContWhite', (0.70, 0.70, 0.66), **cont)
    # forro interno do contêiner-abrigo: tinta original encardida de fumaça de vela, umidade e ferrugem — não reflete
    # o isqueiro a meio metro como a chapa branca externa
    m('cont_in', 'ContInterior', (0.20, 0.18, 0.15), rough=0.88, metal=0.25, dirt=0.75, ground_dirt=0.70, rust=0.60, streaks=0.70, color_var=0.30)
    m('tarp_blue', 'TarpBlue', (0.06, 0.20, 0.50), rough=0.60, dirt=0.50, ground_dirt=0.5, color_var=0.20, streaks=0.4)
    m('foam', 'FoamDirty', (0.55, 0.50, 0.38), rough=0.95, dirt=0.65, color_var=0.30)
    m('blanket', 'BlanketRed', (0.36, 0.08, 0.08), rough=0.95, dirt=0.55, color_var=0.25, bump=0.2, bump_scale=300.0)
    m('crane', 'CraneYellow', (0.85, 0.58, 0.06), rough=0.45, metal=0.35, dirt=0.55, ground_dirt=0.65, rust=0.35,
      wear=0.40, wear_color=lin((0.28, 0.26, 0.24)), streaks=0.45)
    m('track', 'TrackSteel', (0.16, 0.15, 0.14), rough=0.70, metal=0.80, dirt=0.65, ground_dirt=0.80, rust=0.60, bump=0.35, bump_scale=140.0)
    m('battery', 'BatteryCase', (0.06, 0.06, 0.065), rough=0.55, dirt=0.45, color_var=0.15)
    m('acid', 'AcidStain', (0.26, 0.28, 0.16), rough=0.30, dirt=0.40, color_var=0.40)
    m('pole', 'EucalyptusPole', (0.36, 0.28, 0.20), rough=0.85, wood=True, dirt=0.50, ground_dirt=0.70, color_var=0.30)
    m('paper', 'PaperOld', (0.78, 0.74, 0.64), rough=0.9, dirt=0.5, color_var=0.2)
    m('candle', 'CandleWax', (0.85, 0.82, 0.70), rough=0.6, dirt=0.3)
    m('pet', 'PetBottle', (0.35, 0.55, 0.45), rough=0.25, dirt=0.4, color_var=0.4)
    m('ply', 'Plywood', (0.58, 0.46, 0.32), rough=0.85, wood=True, dirt=0.55, ground_dirt=0.6, streaks=0.4, color_var=0.25)


mats2()


def drop_flat(ob, eps=0.003):
    """Apaga as faces rentes ao chão de um heightfield (senão brigam com o piso do Unity)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    kill = [f for f in bm.faces if all(v.co.z <= eps for v in f.verts)]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def place_on_normal(objs, x, y, z, n, spin):
    """Assenta as peças (construídas deitadas na origem) no ponto (x, y, z) alinhadas à normal n, com giro 'spin'."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(n).normalized())
    return xform(objs, Matrix.Translation((x, y, z)) @ q.to_matrix().to_4x4() @ Matrix.Rotation(spin, 4, 'Z'))


def beam(a, b, w, h, mat):
    """Viga de seção retangular w x h de a até b (w na horizontal)."""
    a, b = Vector(a), Vector(b)
    dv = b - a
    L = dv.length
    o = box(-w / 2, w / 2, -h / 2, h / 2, 0, L, mat)
    zax = dv.normalized()
    xax = zax.cross(Vector((0, 0, 1)))
    if xax.length < 1e-4:
        xax = Vector((1, 0, 0))
    xax.normalize()
    yax = zax.cross(xax)
    R = Matrix((xax, yax, zax)).transposed().to_4x4()
    o.matrix_world = Matrix.Translation(a) @ R
    return o


# ------------------------------------------------------------------ monte de sucata
def heap_h(x, y):
    h = 0.0
    for (cx, cy, a, sx, sy) in ((-0.6, 0.4, 3.6, 3.2, 2.9), (2.7, -1.5, 2.4, 2.1, 2.3), (-3.3, -2.1, 1.7, 2.0, 1.8), (1.2, 2.9, 2.0, 2.5, 1.7)):
        h += a * math.exp(-(((x - cx) / sx) ** 2 + ((y - cy) / sy) ** 2))
    h += 0.32 * noise.noise(Vector((x * 0.45, y * 0.45, 7.0))) + 0.14 * noise.noise(Vector((x * 1.5, y * 1.5, 10.0)))
    r = math.sqrt((x / 6.0) ** 2 + (y / 5.5) ** 2)
    fall = max(0.0, min(1.0, (1.0 - r) / 0.28))
    return min(4.4, max(0.0, h - 0.08)) * fall


def heap_n(x, y):
    e = 0.15
    dx = (heap_h(x + e, y) - heap_h(x - e, y)) / (2 * e)
    dy = (heap_h(x, y + e) - heap_h(x, y - e)) / (2 * e)
    return Vector((-dx, -dy, 1.0)).normalized()


def scrap_piece(kind, seed):
    """Peça de sucata deitada na origem (base ~z 0)."""
    random.seed(seed)
    P = []
    if kind == 'ibeam':
        L = random.uniform(1.6, 3.2)
        mt = random.choice((M['rust'], M['rust_light'], M['steel']))
        P += [box(-L / 2, L / 2, -0.09, 0.09, 0.0, 0.015, mt), box(-L / 2, L / 2, -0.09, 0.09, 0.185, 0.2, mt), box(-L / 2, L / 2, -0.006, 0.006, 0.015, 0.185, mt)]
    elif kind == 'angle':
        L = random.uniform(1.2, 2.6)
        mt = random.choice((M['rust'], M['rust_light']))
        P += [box(-L / 2, L / 2, -0.05, 0.05, 0.0, 0.008, mt), box(-L / 2, L / 2, -0.05, -0.042, 0.0, 0.1, mt)]
    elif kind == 'sheet':
        w, h = random.uniform(0.8, 1.6), random.uniform(0.6, 1.2)
        mt = random.choice((M['sheet_white'], M['sheet_blue'], M['sheet_yellow'], M['rust'], M['galv'], random.choice(M['car'])))
        o = box(-w / 2, w / 2, -h / 2, h / 2, 0.0, 0.012, mt)
        jitter(o, 0.07, 1.4, seed, subdiv=4)
        P += [o]
    elif kind == 'tire':
        P += tire(0, 0, 0.1, random.choice((None, M['rust_light'])), R=random.uniform(0.22, 0.3), r=0.1)
    elif kind == 'drum':
        dr = drum(0, 0, 0, random.choice((M['drum_blue'], M['drum_yellow'], M['rust'])))
        xform(dr, Matrix.Translation((0, 0, 0.29)) @ Matrix.Rotation(math.radians(90), 4, 'X') @ Matrix.Translation((0, 0, -0.44)))
        for o in dr:
            jitter(o, 0.025, 3.0, seed)
        P += dr
    elif kind == 'door':
        mt = random.choice(M['car'])
        o = box(-0.55, 0.55, -0.45, 0.45, 0.0, 0.09, mt)
        jitter(o, 0.03, 2.0, seed, subdiv=2)
        P += [o, box(-0.45, 0.25, -0.05, 0.38, 0.088, 0.095, M['glass_crush'])]
    elif kind == 'fridge':
        o = box(-0.75, 0.75, -0.31, 0.31, 0.0, 0.62, M['enamel'], bevel=0.03)
        jitter(o, 0.025, 2.0, seed, subdiv=2)
        P += [o, box(0.2, 0.24, -0.33, -0.31, 0.1, 0.5, M['inox'])]
    elif kind == 'washer':
        o = box(-0.3, 0.3, -0.3, 0.3, 0.0, 0.85, M['enamel'], bevel=0.02)
        jitter(o, 0.02, 2.5, seed, subdiv=2)
        P += [o, cyl(0, -0.305, 0.5, 0.2, 0.02, M['inox'], axis='Y', verts=20), cyl(0, -0.31, 0.5, 0.15, 0.02, M['glass_dark'], axis='Y', verts=20)]
        xform(P, Matrix.Rotation(math.radians(random.choice((0, 90))), 4, 'Y'))
    elif kind == 'pipe':
        L = random.uniform(1.5, 3.0)
        P += [tube((-L / 2, 0, 0.06), (L / 2, 0, 0.06), random.uniform(0.04, 0.09), random.choice((M['rust'], M['galv'], M['rust_light'])), verts=10)]
    elif kind == 'rebar':
        L = random.uniform(1.8, 3.0)
        for k in range(6):
            yy = random.uniform(-0.08, 0.08)
            P += [tube((-L / 2, yy, 0.02 + k * 0.012), (L / 2, yy + random.uniform(-0.1, 0.1), 0.02 + random.uniform(0, 0.25)), 0.008, M['rust'], verts=6)]
    elif kind == 'bike':
        for sx in (-0.5, 0.5):
            P += [torus(sx, 0, 0.0, 0.32, 0.015, M['rubber'], seg=24, mseg=6)]
        P += [tube((-0.5, 0, 0), (0.05, 0, 0.0), 0.015, M['red'], verts=6), tube((0.05, 0, 0), (0.5, 0, 0), 0.015, M['red'], verts=6),
              tube((0.05, 0, 0), (-0.2, 0, 0.0), 0.015, M['red'], verts=6)]
        xform(P, Matrix.Translation((0, 0, 0.05)))
    return P


def scrap_heap(d):
    """Monte de sucata 12 x 11 x 4,4 m: base de ferragem enferrujada (relevo) com ~90 peças assentadas pela normal
    (vigas, chapas pintadas, pneus, tambores, portas de carro, geladeira, máquina de lavar, canos, vergalhão, bicicleta)."""
    random.seed(77)
    P = []
    mound = heightfield(-6.0, 6.0, -5.5, 5.5, heap_h, M['rust'], nx=56, ny=50)
    jitter(mound, 0.10, 0.9, 3.0, zmul=0.6)
    jitter(mound, 0.06, 3.5, 4.0, zmul=1.0)
    for v in mound.data.vertices:
        if v.co.z < 0.02:
            v.co.z = 0.0
    mound.data.update()
    P += [drop_flat(mound)]
    # camada de terra/entulho na saia do monte
    skirt = heightfield(-6.3, 6.3, -5.8, 5.8, lambda x, y: min(0.35, heap_h(x * 0.93, y * 0.93) * 0.35) - 0.02, M['rubble'], nx=40, ny=36)
    P += [drop_flat(skirt)]
    kinds = ['ibeam'] * 24 + ['angle'] * 20 + ['sheet'] * 80 + ['tire'] * 14 + ['drum'] * 9 + ['door'] * 14 + ['fridge'] * 3 + \
            ['washer'] * 3 + ['pipe'] * 22 + ['rebar'] * 12 + ['bike'] * 3
    random.shuffle(kinds)
    placed = 0
    tries = 0
    while placed < len(kinds) and tries < 2000:
        tries += 1
        x, y = random.uniform(-5.6, 5.6), random.uniform(-5.1, 5.1)
        h = heap_h(x, y)
        if h < 0.10:
            continue
        kind = kinds[placed]
        parts = scrap_piece(kind, 500 + placed)
        n = heap_n(x, y)
        n = (n + Vector((random.uniform(-0.25, 0.25), random.uniform(-0.25, 0.25), 0))).normalized()
        sink = {'drum': 0.14, 'fridge': 0.16, 'washer': 0.18, 'tire': 0.06, 'sheet': random.uniform(0.0, 0.08)}.get(kind, random.uniform(0.02, 0.12))
        if kind in ('sheet', 'ibeam', 'pipe', 'angle') and random.random() < 0.35:   # espetados, saindo do monte
            n = (n + Vector((random.uniform(-1, 1), random.uniform(-1, 1), 0)) * 1.4).normalized()
        place_on_normal(parts, x, y, h - sink, n, random.uniform(0, math.tau))
        P += parts
        placed += 1
    # peças na base (o que escorregou do monte)
    for k in range(20):
        a = random.uniform(0, math.tau)
        rr = random.uniform(0.95, 1.08)
        x, y = 6.0 * rr * math.cos(a), 5.5 * rr * math.sin(a)
        parts = scrap_piece(random.choice(('sheet', 'pipe', 'tire', 'angle')), 900 + k)
        place_on_normal(parts, x, y, 0.0, (0, 0, 1), random.uniform(0, math.tau))
        P += parts
    d['DP_ScrapHeap'] = P


# ------------------------------------------------------------------ guindaste de eletroímã
def magnet_crane(d):
    """Manipulador de sucata sobre esteiras com eletroímã (lança para -Y): esteiras, casa de máquinas com contrapeso
    zebrado, cabine elevada, lança + braço com cilindros, ímã de 1,5 m pendurado em correntes, sucata grudada."""
    random.seed(88)
    P = []
    C, ST, TR = M['crane'], M['steel'], M['track']
    # esteiras (perfil estádio extrudado em Y) + garras + roletes + roda motriz
    for sy in (-1, 1):
        y0, y1 = sy * 0.95, sy * 1.55
        prof = [(1.75 + 0.45 * math.cos(a), 0.45 + 0.45 * math.sin(a)) for a in [math.radians(t) for t in range(-90, 91, 15)]]
        prof += [(-1.75 + 0.45 * math.cos(a), 0.45 + 0.45 * math.sin(a)) for a in [math.radians(t) for t in range(90, 271, 15)]]
        P += [prism(prof, 'Y', min(y0, y1), max(y0, y1), TR)]
        for i in range(17):
            xx = -1.75 + i * 0.22
            P += [box(xx - 0.035, xx + 0.035, min(y0, y1), max(y0, y1), 0.9, 0.94, TR)]
        yo = sy * 1.56
        P += [box(-1.6, 1.6, yo - 0.01 * sy, yo + 0.01 * sy, 0.32, 0.62, ST)]
        for i in range(5):
            P += [cyl(-1.3 + i * 0.65, yo + 0.02 * sy, 0.2, 0.11, 0.05, ST, axis='Y', verts=14)]
        P += [cyl(1.75, yo + 0.02 * sy, 0.45, 0.30, 0.06, ST, axis='Y', verts=18)]
    # chassi central e giro
    P += [box(-1.1, 1.1, -0.95, 0.95, 0.45, 1.0, C)]
    P += [cyl(0, 0, 1.1, 1.0, 0.2, ST, verts=28)]
    # casa de máquinas + grades + contrapeso zebrado
    P += [box(-1.6, 1.6, -1.0, 1.9, 1.2, 2.6, C, bevel=0.03)]
    for sx in (-1, 1):
        for i in range(6):
            P += [box(sx * 1.6 - 0.005 * sx, sx * 1.6 + 0.012 * sx, 0.6 + i * 0.18, 0.68 + i * 0.18, 1.55, 2.25, ST)]
    P += [box(-1.6, 1.6, 1.9, 2.5, 1.2, 2.45, ST, bevel=0.03)]
    for i in range(12):
        xx = -1.6 + i * (3.2 / 12)
        P += [box(xx, xx + 3.2 / 12, 2.5, 2.512, 1.3, 2.35, M['hazard_y'] if i % 2 == 0 else M['hazard_k'])]
    t = painted("LOTE 04", 0.0, 0.0, 1.4, 0.32, M['ink_black'], y=0.0, font=STENCIL, erode=0.35)
    xform([t], Matrix.Rotation(math.radians(90), 4, 'Z'))
    move([t], (1.612, 0.6, 2.0))
    P += [t]
    t2 = painted("MH-02", 0.0, 0.0, 0.9, 0.25, M['ink_black'], y=0.0, font=STENCIL, erode=0.30)
    xform([t2], Matrix.Rotation(math.radians(-90), 4, 'Z'))
    move([t2], (-1.612, 0.6, 2.0))
    P += [t2]
    # escape com chapéu
    P += [tube((-1.1, 1.35, 2.6), (-1.1, 1.35, 3.5), 0.06, M['rust'], verts=10), cyl(-1.1, 1.35, 3.52, 0.09, 0.03, M['rust'], verts=10)]
    # cabine elevada (pedestal + cabine envidraçada + grade de proteção + giroflex)
    P += [box(0.55, 1.45, -1.0, -0.2, 2.6, 3.6, C)]
    cx0, cx1, cy0, cy1, cz0, cz1 = 0.45, 1.55, -1.3, 0.15, 3.6, 5.1
    P += [box(cx0, cx1, cy0, cy1, cz0, cz0 + 0.35, C), box(cx0, cx1, cy0, cy1, cz1 - 0.12, cz1, C)]
    for (px, py) in ((cx0, cy0), (cx1, cy0), (cx0, cy1), (cx1, cy1)):
        P += [box(px - 0.05, px + 0.05, py - 0.05, py + 0.05, cz0, cz1, C)]
    P += [box(cx0 + 0.05, cx1 - 0.05, cy0 + 0.01, cy0 + 0.03, cz0 + 0.35, cz1 - 0.12, M['glass_dark'])]
    P += [box(cx0 + 0.05, cx1 - 0.05, cy1 - 0.03, cy1 - 0.01, cz0 + 0.35, cz1 - 0.12, M['glass_dark'])]
    for px in (cx0, cx1):
        P += [box(px - 0.01, px + 0.01, cy0 + 0.05, cy1 - 0.05, cz0 + 0.35, cz1 - 0.12, M['glass_dark'])]
    P += [tube((cx0 + 0.3, cy0 - 0.01, cz0 + 0.5), (cx0 + 0.6, cy0 - 0.01, cz0 + 1.0), 0.008, M['plastic_black'], verts=6)]
    for i in range(5):
        xx = cx0 + 0.1 + i * 0.22
        P += [tube((xx, cy0 - 0.05, cz1 + 0.12), (xx, cy1 + 0.02, cz1 + 0.12), 0.018, ST, verts=6)]
    for px in (cx0 + 0.05, cx1 - 0.05):
        P += [tube((px, cy0 - 0.05, cz1), (px, cy0 - 0.05, cz1 + 0.12), 0.02, ST, verts=6), tube((px, cy1, cz1), (px, cy1, cz1 + 0.12), 0.02, ST, verts=6)]
    P += [cyl(1.0, -0.6, cz1 + 0.24, 0.07, 0.12, M['beacon'], verts=12), cyl(1.0, -0.6, cz1 + 0.17, 0.08, 0.02, M['plastic_black'], verts=12)]
    # escada e corrimãos
    for yy in (-0.05, 0.35):
        P += [tube((1.68, yy, 1.0), (1.68, yy, 3.6), 0.018, ST, verts=6)]
    for i in range(9):
        P += [tube((1.68, -0.05, 1.2 + i * 0.28), (1.68, 0.35, 1.2 + i * 0.28), 0.012, ST, verts=6)]
    for (a, b) in (((-1.5, -0.9, 3.25), (0.4, -0.9, 3.25)), ((-1.5, -0.9, 3.25), (-1.5, 1.8, 3.25)), ((-1.5, 1.8, 3.25), (1.5, 1.8, 3.25))):
        P += [tube(a, b, 0.018, M['hazard_y'], verts=6)]
    for (x, y) in ((-1.5, -0.9), (-1.5, 0.5), (-1.5, 1.8), (0.0, 1.8), (1.5, 1.8)):
        P += [tube((x, y, 2.6), (x, y, 3.25), 0.016, M['hazard_y'], verts=6)]
    # lança + braço + cilindros
    piv = Vector((-0.3, -0.9, 2.3))
    tip = Vector((-0.3, -5.2, 7.2))
    P += [beam(piv, tip, 0.46, 0.56, C)]
    P += [box(-0.55, -0.05, -1.25, -0.6, 1.9, 2.6, C)]
    for sx in (-0.18, 0.18):
        a = Vector((-0.3 + sx, -1.15, 1.75))
        b = Vector((-0.3 + sx, -2.85, 4.4))
        mid = a.lerp(b, 0.55)
        P += [tube(a, mid, 0.11, C, verts=12), tube(mid, b, 0.06, M['inox'], verts=10)]
    stick_top = Vector((-0.3, -4.75, 7.85))
    stick_tip = Vector((-0.3, -7.6, 4.5))
    P += [beam(stick_top, stick_tip, 0.4, 0.46, C)]
    P += [cyl(-0.3, -5.2, 7.2, 0.16, 0.62, ST, axis='X', verts=14)]
    a = Vector((-0.3, -2.9, 4.95))
    b = Vector((-0.3, -4.7, 7.95))
    P += [box(-0.42, -0.18, -3.0, -2.8, 4.6, 5.0, C)]
    mid = a.lerp(b, 0.6)
    P += [tube(a, mid, 0.1, C, verts=12), tube(mid, b, 0.055, M['inox'], verts=10)]
    # mangueiras ao longo da lança
    for off in (-0.12, 0.12):
        P += [tube(piv + Vector((off, 0, 0.32)), tip + Vector((off, 0.2, 0.3)), 0.025, M['plastic_black'], verts=6)]
    # ímã: gancho, 3 correntes, disco, caixa de ligação, cabo de força e sucata grudada embaixo
    hook = stick_tip + Vector((0, 0, -0.9))
    P += [tube(stick_tip, hook, 0.03, ST, verts=6), box(hook.x - 0.12, hook.x + 0.12, hook.y - 0.08, hook.y + 0.08, hook.z - 0.2, hook.z, ST)]
    mz = hook.z - 1.25
    for k in range(3):
        an = k * math.tau / 3
        e = Vector((hook.x + 0.55 * math.cos(an), hook.y + 0.55 * math.sin(an), mz + 0.18))
        P += [tube(hook + Vector((0, 0, -0.2)), e, 0.022, ST, verts=6)]
    P += [cyl(hook.x, hook.y, mz, 0.76, 0.34, M['steel'], verts=36, bevel=0.02), cyl(hook.x, hook.y, mz + 0.19, 0.6, 0.06, C, verts=30)]
    P += [box(hook.x - 0.15, hook.x + 0.15, hook.y - 0.12, hook.y + 0.12, mz + 0.22, mz + 0.38, ST)]
    cab = [hook + Vector((0.1, 0.05, -0.3)), stick_tip + Vector((0.25, 0.4, 0.3)), stick_top + Vector((0.25, 0.3, -0.4))]
    P += [tube(Vector((hook.x + 0.1, hook.y, mz + 0.3)), cab[1], 0.025, M['rubber'], verts=6), tube(cab[1], cab[2], 0.025, M['rubber'], verts=6)]
    for k in range(5):
        parts = scrap_piece(random.choice(('sheet', 'angle', 'pipe')), 1200 + k)
        xform(parts, Matrix.Rotation(random.uniform(-0.6, 0.6), 4, 'X') @ Matrix.Rotation(random.uniform(0, 3), 4, 'Z'))
        move(parts, (hook.x + random.uniform(-0.4, 0.4), hook.y + random.uniform(-0.4, 0.4), mz - 0.35 - random.uniform(0, 0.25)))
        P += parts
    d['DP_MagnetCrane'] = P


# ------------------------------------------------------------------ fileiras de prensados
def car_row(d, name, counts, seed, lean_end=None):
    """Muro de carros prensados: pilhas lado a lado em X (4,05 m), 4–6 fardos cada, cores e alturas próprias;
    fardo encostado na ponta (lean_end = +1/-1) e rodas soltas na base."""
    random.seed(seed)
    P = []
    pitch = 4.05
    n = len(counts)
    x0 = -pitch * (n - 1) / 2
    cols = list(range(len(M['car'])))
    for si, cnt in enumerate(counts):
        random.shuffle(cols)
        z = 0.0
        cx = x0 + si * pitch + random.uniform(-0.12, 0.12)
        for i in range(cnt):
            s, hh = crushed_slab(M['car'][cols[i % len(cols)]], seed * 100 + si * 10 + i)
            rotz(s, random.uniform(-4, 4) + (180 if random.random() < 0.5 else 0))
            xform(s, Matrix.Rotation(math.radians(random.uniform(-2.5, 2.5)), 4, 'X'))
            move(s, (cx + random.uniform(-0.15, 0.15), random.uniform(-0.10, 0.10), z))
            P += s
            z += hh * 0.93
    if lean_end:
        s, hh = crushed_slab(M['car'][cols[0]], seed * 100 + 99)
        th = math.radians(36)
        xform(s, Matrix.Rotation(th * lean_end, 4, 'Y'))
        xend = lean_end * (x0 + (n - 1) * pitch + pitch / 2) if lean_end > 0 else (x0 - pitch / 2)
        move(s, (xend + lean_end * (3.9 / 2 * math.cos(th) - 0.35), 0.0, 3.9 / 2 * math.sin(th) - 0.05))
        P += s
    for k in range(random.randint(2, 3)):
        P += tire(random.uniform(x0, -x0), random.choice((-1, 1)) * random.uniform(1.05, 1.3), 0.1, M['rust_light'], R=0.24, r=0.1)
    d[name] = P


# ------------------------------------------------------------------ contêiner genérico (40', portas abertas)
def container2(d, name, mat, brand, code, iso, seed, L, open_doors=False, interior=False):
    random.seed(seed)
    P = []
    hx, hy = L / 2, CW / 2
    for sy in (-1, 1):
        P += [box(-hx, hx, sy * hy - 0.08 * sy, sy * hy, 0.0, 0.16, mat)]
        P += [box(-hx, hx, sy * hy - 0.08 * sy, sy * hy, CH - 0.11, CH, mat)]
    for sx in (-1, 1):
        P += [box(sx * hx - 0.10 * sx, sx * hx, -hy, hy, 0.0, 0.18, mat)]
        P += [box(sx * hx - 0.12 * sx, sx * hx, -hy, hy, CH - 0.20, CH, mat)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            P += [box(sx * hx - 0.16 * sx, sx * hx, sy * hy - 0.16 * sy, sy * hy, 0.0, CH, mat)]
            for zz in (0.0, CH - 0.118):
                P += [box(sx * hx - 0.18 * sx - 0.002 * sx, sx * hx + 0.002 * sx, sy * hy - 0.162 * sy, sy * hy + 0.002 * sy, zz, zz + 0.118, M['steel'])]
    P += [corr_wall_y(-hx + 0.16, hx - 0.16, -hy + 0.002, -1, 0.16, CH - 0.11, mat)]
    P += [corr_wall_y(-hx + 0.16, hx - 0.16, hy - 0.002, 1, 0.16, CH - 0.11, mat)]
    P += [corr_wall_x(-hy + 0.16, hy - 0.16, -hx + 0.002, -1, 0.18, CH - 0.20, mat)]
    P += [box(-hx + 0.1, hx - 0.1, -hy + 0.05, hy - 0.05, CH - 0.06, CH - 0.02, mat)]
    nrib = int(L / 0.7)
    for i in range(nrib + 1):
        xx = -hx + 0.5 + i * (L - 1.0) / nrib
        P += [box(xx - 0.05, xx + 0.05, -hy + 0.05, hy - 0.05, CH - 0.03, CH - 0.005, mat)]
    if L > 8:   # 40': recorte de pescoço de ganso no piso e travessas visíveis
        for i in range(10):
            xx = -hx + 0.6 + i * (L - 1.2) / 9
            P += [box(xx - 0.04, xx + 0.04, -hy + 0.08, hy - 0.08, 0.02, 0.12, M['steel'])]
    xd = hx - 0.004
    for sy in (-1, 1):
        ya, yb = (0.0, sy * (hy - 0.16))
        leaf = [box(xd - 0.05, xd, min(ya, yb), max(ya, yb), 0.18, CH - 0.20, mat)]
        leaf += [corr_wall_x(min(ya, yb) + 0.06, max(ya, yb) - 0.06, xd + 0.02, 1, 0.30, CH - 0.32, mat)]
        if open_doors:   # face interna da folha (fica à mostra quando aberta)
            leaf += [corr_wall_x(min(ya, yb) + 0.06, max(ya, yb) - 0.06, xd - 0.07, -1, 0.30, CH - 0.32, mat)]
        for yy in (sy * 0.30, sy * 0.82):
            leaf += [tube((xd + 0.06, yy, 0.22), (xd + 0.06, yy, CH - 0.24), 0.017, M['steel'], verts=8)]
            leaf += [box(xd + 0.02, xd + 0.10, yy - 0.04, yy + 0.04, 0.20, 0.27, M['steel'])]
            leaf += [box(xd + 0.02, xd + 0.10, yy - 0.04, yy + 0.04, CH - 0.31, CH - 0.24, M['steel'])]
            leaf += [tube((xd + 0.06, yy, 1.18), (xd + 0.16, yy + sy * 0.03, 1.02), 0.012, M['steel'], verts=6)]
        for zz in (0.55, 1.30, 2.05):
            leaf += [cyl(xd + 0.03, sy * (hy - 0.17), zz, 0.03, 0.14, M['steel'], verts=10)]
        if open_doors:
            ang = sy * (100 if sy > 0 else 112)
            rotz(leaf, ang, pivot=(xd + 0.03, sy * (hy - 0.10), 0))
        P += leaf
    fy_m = corr_fn(-hy + 0.002, -hy + 0.038, -hx + 0.16)
    fy_p = corr_fn(hy - 0.002, hy - 0.038, -hx + 0.16)
    for side in (-1, 1):
        t1 = painted(brand, -L * 0.09, 1.55, min(3.6, L * 0.5), 0.62, M['ink_white'], y=0.0, font=STENCIL, erode=0.36)
        t2 = painted(code, L * 0.26, 2.15, 1.7, 0.16, M['ink_white'], y=0.0, erode=0.30)
        t3 = painted("MAX GROSS 30.480 KG\nTARE  " + ("3.750" if L > 8 else "2.230") + " KG", L * 0.34, 0.75, 1.0, 0.20, M['ink_white'], y=0.0, erode=0.30)
        if side == 1:
            rotz([t1, t2, t3], 180)
            bpy.context.view_layer.update()
            for t in (t1, t2, t3):
                t.data.transform(t.matrix_world)
                t.matrix_world = Matrix.Identity(4)
                wrap_y(t, lambda x: fy_p(x) + 0.0025)
        else:
            for t in (t1, t2, t3):
                wrap_y(t, lambda x: fy_m(x) - 0.0025)
        P += [t1, t2, t3]
    if not open_doors:
        door_txt = painted(code + "\n" + iso, 0.0, 0.0, 0.42, 0.20, M['ink_white'], y=0.0, erode=0.30)
        xform([door_txt], Matrix.Rotation(math.radians(90), 4, 'Z'))
        move([door_txt], (0.0, -0.56, 2.05))
        bpy.context.view_layer.update()
        door_txt.data.transform(door_txt.matrix_world)
        door_txt.matrix_world = Matrix.Identity(4)
        fdoor = corr_fn(xd + 0.02, xd - 0.016, -(hy - 0.16) + 0.06)
        for v in door_txt.data.vertices:
            v.co.x = fdoor(v.co.y) + 0.0025
        door_txt.data.update()
        P += [door_txt]
    if interior:
        # abrigo improvisado: piso de compensado, papelão, colchão com cobertor, caixote-mesa com tocos de vela,
        # sacos, garrafas PET, lona azul pendurada separando o fundo (o esconderijo fica atrás dela)
        P += [box(-hx + 0.16, hx - 0.06, -hy + 0.05, hy - 0.05, 0.16, 0.185, M['ply'])]
        # paredes e teto por dentro com o forro encardido (corrugado, 4 cm para dentro da chapa)
        P += [corr_wall_y(-hx + 0.16, hx - 0.16, -hy + 0.046, -1, 0.185, CH - 0.11, M['cont_in'])]
        P += [corr_wall_y(-hx + 0.16, hx - 0.16, hy - 0.046, 1, 0.185, CH - 0.11, M['cont_in'])]
        P += [corr_wall_x(-hy + 0.16, hy - 0.16, -hx + 0.046, -1, 0.185, CH - 0.20, M['cont_in'])]
        P += [box(-hx + 0.05, hx - 0.06, -hy + 0.05, hy - 0.05, CH - 0.072, CH - 0.064, M['cont_in'])]
        for k in range(4):
            cb = box(-0.5, 0.5, -0.35, 0.35, 0.0, 0.008, M['cardboard'])
            jitter(cb, 0.01, 3.0, 40 + k)
            rotz([cb], random.uniform(-25, 25))
            P += move([cb], (random.uniform(-0.5, 1.6), random.uniform(-0.6, 0.6), 0.186))
        mat_ = box(-hx + 0.25, -hx + 2.15, hy - 1.0, hy - 0.12, 0.186, 0.33, M['foam'], bevel=0.03, seg=2)
        jitter(mat_, 0.02, 3.0, 5, subdiv=2)
        P += [mat_]
        bl = box(-hx + 0.9, -hx + 2.1, hy - 1.05, hy - 0.08, 0.33, 0.36, M['blanket'])
        jitter(bl, 0.04, 2.5, 6, subdiv=4)
        P += [bl]
        P += [box(-hx + 0.32, -hx + 0.75, hy - 0.85, hy - 0.35, 0.33, 0.45, M['cloth'], bevel=0.04)]
        P += [box(-hx + 2.35, -hx + 2.85, -hy + 0.25, -hy + 0.65, 0.186, 0.56, M['wood_dark'])]
        for k, (dx, dy, h) in enumerate(((0.08, 0.05, 0.07), (0.18, 0.12, 0.04), (0.3, 0.02, 0.1))):
            P += [cyl(-hx + 2.4 + dx, -hy + 0.35 + dy, 0.56 + h / 2, 0.018, h, M['candle'], verts=8)]
        P += [lathe([(0.04, 0.0), (0.043, 0.005), (0.043, 0.11), (0.04, 0.115)], M['rust_light'], -hx + 2.75, -hy + 0.55, 0.56, verts=12)]
        for k in range(3):
            P += [sack(-hx + 3.4 + k * 0.7, hy - 0.4, 0.186, w=0.6, d=0.45, h=0.35, yaw=random.uniform(-20, 20), seed=70 + k)]
        for k in range(5):
            bt = lathe([(0.035, 0.0), (0.04, 0.02), (0.04, 0.2), (0.014, 0.27), (0.012, 0.3)], M['pet'], 0, 0, 0, verts=10)
            xform([bt], Matrix.Rotation(math.radians(90 if k % 2 else 0), 4, 'X'))
            P += move([bt], (-hx + 3.1 + random.uniform(0, 0.8), -hy + 0.3 + random.uniform(0, 0.5), 0.2 + (0.04 if k % 2 else 0)))
        tarp = box(-0.03, 0.03, -hy + 0.12, hy - 0.95, 0.30, CH - 0.25, M['tarp_blue'])
        jitter(tarp, 0.06, 1.8, 9, subdiv=5)
        P += move([tarp], (-hx + 3.05, 0, 0))
        P += [tube((-hx + 3.05, -hy + 0.1, CH - 0.24), (-hx + 3.05, hy - 0.1, CH - 0.24), 0.008, M['steel'], verts=6)]
    d[name] = P


# ------------------------------------------------------------------ cercas improvisadas (4 m)
def fence(d, name, variant, seed):
    """Cerca de 4,0 x ~2,3 m, comprimento em X, frente -Y: A = chapas de zinco + tábua 'CUIDADO CÃO';
    B = paletes em pé amarrados + lona rasgada; C = alambrado com sombrite rasgado."""
    random.seed(seed)
    P = []
    posts = (-2.0, 0.0, 2.0)
    if variant == 'C':
        for x in posts:
            P += [cyl(x, 0.0, 1.2, 0.035, 2.4, M['galv'], verts=10)]
        for z in (0.1, 2.3):
            P += [tube((-2.0, 0, z), (2.0, 0, z), 0.022, M['galv'], verts=8)]
        for i in range(41):
            x = -2.0 + i * 0.1
            P += [box(x - 0.003, x + 0.003, -0.025, -0.019, 0.1, 2.3, M['galv'])]
        for j in range(23):
            z = 0.1 + j * 0.1
            P += [box(-2.0, 2.0, -0.031, -0.025, z - 0.003, z + 0.003, M['galv'])]
        for z in (2.36, 2.46):
            P += [tube((-2.0, -0.03, z), (2.0, -0.03, z), 0.004, M['rust_light'], verts=5)]
        sb = box(-1.95, 0.7, -0.05, -0.044, 0.1, 1.45, M['plastic_black'])
        jitter(sb, 0.03, 2.0, seed, subdiv=14)
        bm = bmesh.new()
        bm.from_mesh(sb.data)
        kill = [f for f in bm.faces if noise.noise(f.calc_center_median() * 2.0 + Vector((seed, 0, 0))) * 0.8 + noise.noise(f.calc_center_median() * 9.0 + Vector((0, seed, 0))) * 0.35 > 0.30]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
        bm.to_mesh(sb.data)
        bm.free()
        P += [sb]
    else:
        for x in posts:
            p = cyl(0, 0, 1.2, 0.065, 2.4, M['pole'], verts=10)
            xform([p], Matrix.Rotation(math.radians(random.uniform(-2.5, 2.5)), 4, 'X') @ Matrix.Rotation(math.radians(random.uniform(-2, 2)), 4, 'Y'))
            P += move([p], (x, 0.07, 0))
        for z in (0.35, 1.2, 2.0):
            P += [box(-2.05, 2.05, -0.0, 0.05, z - 0.045, z + 0.045, M['wood_dark'])]
    if variant == 'A':
        x = -2.0
        k = 0
        while x < 2.0 - 0.05:
            w = random.uniform(0.85, 1.1)
            x1 = min(2.0, x + w)
            if k == 2:
                pl = box(x + 0.02, x1 - 0.02, -0.035, -0.012, 0.15, 1.95, M['ply'])
                jitter(pl, 0.01, 2.0, seed + k)
                P += [pl]
                P += [painted("CUIDADO\nCÃO", (x + x1) / 2, 1.25, (x1 - x) * 0.8, 0.6, M['ink_red'], y=-0.0365, erode=0.22)]
            else:
                top = random.uniform(2.0, 2.3)
                sh = corr_wall_y(x, x1, -0.012, -1, random.uniform(0.0, 0.12), top, random.choice((M['galv'], M['rust_light'], M['rust'], M['galv'])))
                jitter(sh, 0.02, 1.2, seed + k)
                xform([sh], Matrix.Translation(((x + x1) / 2, 0, 0)) @ Matrix.Rotation(math.radians(random.uniform(-2.5, 2.5)), 4, 'Y') @ Matrix.Translation((-(x + x1) / 2, 0, 0)))
                P += [sh]
            if x1 >= 2.0:
                break
            x = x1 - 0.06
            k += 1
        for i in range(10):
            P += [cyl(random.uniform(-1.9, 1.9), -0.05, random.choice((0.35, 1.2, 2.0)), 0.012, 0.02, M['steel'], axis='Y', verts=6)]
    elif variant == 'B':
        for i, x in enumerate((-1.4, 0.0, 1.4)):
            pp = pallet(0, 0, 0, M['wood'] if i != 1 else M['wood_dark'])
            xform(pp, Matrix.Rotation(math.radians(90), 4, 'X'))
            xform(pp, Matrix.Rotation(math.radians(random.uniform(-3, 3)), 4, 'Y'))
            P += move(pp, (x, -0.02, 0.5 + random.uniform(0.0, 0.08)))
            for z in (0.35, 0.9):
                P += [torus(x + 0.62, -0.03, z, 0.05, 0.006, M['rust'], seg=10, mseg=4, rot=(math.pi / 2, 0, 0))]
        tp = box(-1.2, 1.7, -0.26, -0.2, 0.6, 2.25, M['tarp_blue'])
        jitter(tp, 0.08, 1.6, seed, subdiv=14)
        bm = bmesh.new()
        bm.from_mesh(tp.data)
        kill = [f for f in bm.faces if noise.noise(f.calc_center_median() * 1.6 + Vector((0, seed, 0))) * 0.8 + noise.noise(f.calc_center_median() * 8.0 + Vector((seed, 0, 0))) * 0.35 > 0.30]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
        bm.to_mesh(tp.data)
        bm.free()
        P += [tp]
    d[name] = P


# ------------------------------------------------------------------ peças únicas de composição
def catador_cart(d):
    """Carroça de catador: 2 rodas de carro, caixa de tábuas, varais com travessa e pé de apoio, carregada de papelão
    prensado e saco de PET; 'DEUS É FIEL' pintado à mão e gasto na lateral."""
    random.seed(91)
    P = []
    for sy in (-1, 1):
        P += tire(0.15, sy * 0.72, 0.31, M['rust_light'], R=0.24, r=0.09, rot=(math.pi / 2, 0, 0))
    P += [box(-0.1, 0.4, -0.7, 0.7, 0.28, 0.34, M['steel'])]
    P += [box(-1.05, 1.05, -0.62, 0.62, 0.55, 0.6, M['wood'])]
    for i in range(5):
        xx = -1.0 + i * 0.5
        P += [box(xx - 0.04, xx + 0.04, -0.62, 0.62, 0.45, 0.55, M['wood_dark'])]
    for sy in (-1, 1):
        for z in (0.68, 0.86, 1.04):
            P += [box(-1.05, 1.05, sy * 0.62 - 0.02 * sy, sy * 0.62, z - 0.07, z + 0.07, M['wood'])]
    for z in (0.68, 0.86, 1.04):
        P += [box(-1.07, -1.05, -0.62, 0.62, z - 0.07, z + 0.07, M['wood'])]
    for sy in (-1, 1):
        P += [box(1.0, 2.2, sy * 0.5 - 0.035, sy * 0.5 + 0.035, 0.52, 0.6, M['wood_dark'])]
    P += [tube((2.15, -0.5, 0.56), (2.15, 0.5, 0.56), 0.025, M['wood_dark'], verts=8)]
    P += [tube((1.9, 0.0, 0.56), (1.9, 0.0, 0.0), 0.03, M['wood_dark'], verts=8)]
    P += [painted("DEUS É FIEL", -0.05, 0.86, 1.6, 0.26, M['ink_red'], y=-0.6215, erode=0.28)]
    for k in range(4):
        b = box(-0.42, 0.42, -0.3, 0.3, 0.0, 0.22, M['cardboard'])
        jitter(b, 0.02, 3.0, 20 + k, subdiv=1)
        rotz([b], random.uniform(-10, 10))
        P += move([b], (-0.5 + (k % 2) * 0.8 + random.uniform(-0.05, 0.05), -0.15 + random.uniform(-0.05, 0.05), 0.6 + (k // 2) * 0.22))
        P += [box(-0.5 + (k % 2) * 0.8 - 0.43, -0.5 + (k % 2) * 0.8 + 0.43, -0.16 - 0.012, -0.16 + 0.012, 0.6 + (k // 2) * 0.22 + 0.08, 0.6 + (k // 2) * 0.22 + 0.1, M['plastic_black'])]
    bag = box(-0.4, 0.4, -0.3, 0.3, 0.0, 0.9, M['raffia'], bevel=0.12, seg=3)
    jitter(bag, 0.05, 2.0, 33, subdiv=2)
    P += move([bag], (0.55, 0.28, 0.6))
    for k in range(6):
        bt = lathe([(0.04, 0.0), (0.045, 0.02), (0.045, 0.22), (0.015, 0.3), (0.013, 0.33)], M['pet'], 0, 0, 0, verts=10)
        xform([bt], Matrix.Rotation(random.uniform(0.3, 1.4), 4, 'X') @ Matrix.Rotation(random.uniform(0, 6), 4, 'Z'))
        P += move([bt], (0.55 + random.uniform(-0.25, 0.25), 0.28 + random.uniform(-0.2, 0.2), 1.42 + random.uniform(-0.05, 0.08)))
    d['DP_CatadorCart'] = P


def engine_block(x, y, z, mat, seed, yaw=0.0, cover=None):
    random.seed(seed)
    P = [box(-0.33, 0.33, -0.22, 0.22, 0.0, 0.42, mat, bevel=0.015)]
    P += [box(-0.36, 0.36, -0.2, 0.2, -0.16, 0.0, M['steel'], bevel=0.02)]
    P += [box(-0.32, 0.32, -0.19, 0.19, 0.42, 0.55, mat, bevel=0.01)]
    P += [box(-0.30, 0.30, -0.15, 0.15, 0.55, 0.64, cover or M['red'], bevel=0.02)]
    for i in range(4):
        P += [tube((-0.24 + i * 0.16, -0.19, 0.48), (-0.24 + i * 0.16, -0.34, 0.36), 0.03, M['rust'], verts=8)]
    P += [tube((-0.24, -0.34, 0.36), (0.3, -0.34, 0.36), 0.035, M['rust'], verts=8)]
    P += [cyl(0.36, -0.05, 0.12, 0.11, 0.05, M['steel'], axis='X', verts=18), cyl(0.38, 0.1, 0.36, 0.07, 0.04, M['steel'], axis='X', verts=16)]
    P += [box(0.35, 0.38, -0.2, 0.2, 0.05, 0.5, M['plastic_black'])]
    P += [lathe([(0.0, 0.0), (0.2, 0.0), (0.2, 0.08), (0.12, 0.3), (0.08, 0.5), (0.0, 0.5)], mat, verts=16)]
    xform(P[-1:], Matrix.Translation((-0.33, 0, 0.2)) @ Matrix.Rotation(math.radians(-90), 4, 'Y'))
    rotz(P, yaw)
    return move(P, (x, y, z))


def engine_pile(d):
    """Palete com dois motores (um com tampa vermelha, outro tombado) + câmbio solto e mancha de óleo."""
    P = pallet(0, 0, 0)
    P += engine_block(-0.05, 0.0, 0.30, M['rust_light'], 1, yaw=8)
    eb = engine_block(0, 0, 0, M['steel'], 2, cover=M['blue'])
    xform(eb, Matrix.Rotation(math.radians(88), 4, 'X'))
    P += move(eb, (1.15, 0.55, 0.26))
    gb = lathe([(0.0, 0.0), (0.24, 0.0), (0.24, 0.06), (0.16, 0.25), (0.11, 0.55), (0.06, 0.7), (0.0, 0.7)], M['alu'], verts=18)
    xform([gb], Matrix.Rotation(math.radians(90), 4, 'Y') @ Matrix.Rotation(math.radians(20), 4, 'X'))
    P += move([gb], (-1.2, -0.35, 0.22))
    oil = heightfield(-0.9, 0.9, -0.7, 0.7, lambda x, y: 0.004 * max(0.0, 1.0 - math.hypot(x / 0.9, y / 0.7) + 0.2 * noise.noise(Vector((x * 3, y * 3, 2.0)))) / 1.2, M['oil'], nx=14, ny=12)
    P += move([drop_flat(oil, 0.0003)], (0.4, 0.2, 0.003))
    d['DP_EnginePile'] = P


def battery_pallet(d):
    """Palete de baterias velhas em 3 camadas (algumas tortas/faltando), mancha de ácido e plaquinha 'BATERIAS'."""
    random.seed(93)
    P = pallet(0, 0, 0)
    bw, bd, bh = 0.27, 0.175, 0.19
    for layer in range(3):
        for i in range(4):
            for j in range(5):
                if layer == 2 and random.random() < 0.35:
                    continue
                x = -0.42 + i * 0.28 + random.uniform(-0.015, 0.015)
                y = -0.36 + j * 0.18 + random.uniform(-0.01, 0.01)
                z = 0.144 + layer * (bh + 0.035)
                b = [box(-bw / 2, bw / 2, -bd / 2, bd / 2, 0, bh, M['battery'], bevel=0.008)]
                b += [cyl(-bw / 2 + 0.04, 0.0, bh + 0.012, 0.011, 0.024, M['steel'], verts=8), cyl(bw / 2 - 0.04, 0.0, bh + 0.012, 0.011, 0.024, M['steel'], verts=8)]
                b += [box(-bw / 2 + 0.03, -bw / 2 + 0.05, -0.02, 0.02, bh, bh + 0.004, M['red'])]
                b += [box(-0.05, 0.05, -bd / 2 - 0.002, -bd / 2, 0.06, 0.13, random.choice((M['sheet_white'], M['sheet_yellow'], M['sheet_blue'])))]
                rotz(b, random.choice((0, 180)) + random.uniform(-4, 4))
                P += move(b, (x, y, z))
        if layer < 2:
            P += [box(-0.6, 0.6, -0.5, 0.5, 0.144 + layer * (bh + 0.035) + bh, 0.144 + layer * (bh + 0.035) + bh + 0.012, M['cardboard'])]
    ac = heightfield(-1.0, 1.0, -0.9, 0.9, lambda x, y: 0.003 * max(0.0, 1.0 - math.hypot(x, y * 1.1) + 0.3 * noise.noise(Vector((x * 2.5, y * 2.5, 5.0)))), M['acid'], nx=14, ny=12)
    P += move([drop_flat(ac, 0.0003)], (0.3, -0.2, 0.002))
    P += [cyl(0.85, -0.55, 0.6, 0.02, 1.2, M['wood_dark'], verts=8)]
    P += [box(0.6, 1.1, -0.575, -0.57, 0.95, 1.2, M['sheet_yellow'])]
    P += [painted("BATERIAS", 0.85, 1.075, 0.44, 0.16, M['ink_black'], y=-0.5765, font=STENCIL, erode=0.28)]
    d['DP_BatteryPallet'] = P


def rim(mat):
    pts = [(0.17, 0.0), (0.19, 0.005), (0.19, 0.02), (0.175, 0.03), (0.175, 0.17), (0.19, 0.18), (0.19, 0.195), (0.17, 0.2),
           (0.16, 0.19), (0.16, 0.12), (0.07, 0.11), (0.05, 0.1), (0.05, 0.08), (0.07, 0.07), (0.155, 0.08), (0.16, 0.01)]
    P = [lathe(pts, mat, verts=24, double=True)]
    for k in range(4):
        a = k * math.tau / 4 + 0.4
        P += [cyl(0.105 * math.cos(a), 0.105 * math.sin(a), 0.112, 0.022, 0.006, M['plastic_black'], verts=8)]
    P += [cyl(0, 0, 0.112, 0.035, 0.008, M['plastic_black'], verts=10)]
    return K.join(P, "rim")


def rim_pile(d):
    """Pilha de rodas de aço e alumínio (2 colunas tortas) + 3 encostadas."""
    random.seed(95)
    P = []
    for (cx, cy, n) in ((-0.3, 0.0, 5), (0.25, 0.1, 3)):
        z = 0.0
        for i in range(n):
            r = rim(random.choice((M['steel'], M['rust_light'], M['galv'], M['alu'])))
            xform([r], Matrix.Rotation(math.radians(random.uniform(-7, 7)), 4, 'X') @ Matrix.Rotation(math.radians(random.uniform(-6, 6)), 4, 'Y'))
            P += move([r], (cx + random.uniform(-0.04, 0.04), cy + random.uniform(-0.04, 0.04), z))
            z += 0.19
    for k in range(4):
        r = rim(random.choice((M['steel'], M['rust'], M['alu'])))
        xform([r], Matrix.Rotation(math.radians(72), 4, 'X') @ Matrix.Translation((0, 0, -0.1)))
        rotz([r], -30 + k * 40)
        P += move([r], (0.85 * math.cos(math.radians(-70 + k * 45)), 0.85 * math.sin(math.radians(-70 + k * 45)), 0.19))
    d['DP_RimPile'] = P


def radiator_stack(d):
    """Radiadores em palete (núcleo de alumínio/cobre com caixas plásticas), cintados, 2 encostados."""
    random.seed(97)
    P = pallet(0, 0, 0)
    for layer in range(6):
        for col in range(2):
            mat = M['alu'] if random.random() < 0.6 else M['copper_dull']
            x = -0.28 + col * 0.58
            z = 0.144 + layer * 0.075
            P += [box(x - 0.27, x + 0.27, -0.33, 0.33, z, z + 0.045, mat)]
            P += [box(x - 0.27, x + 0.27, -0.37, -0.33, z - 0.005, z + 0.05, M['plastic_black']), box(x - 0.27, x + 0.27, 0.33, 0.37, z - 0.005, z + 0.05, M['plastic_black'])]
            P += [cyl(x + 0.18, -0.4, z + 0.025, 0.02, 0.06, M['plastic_black'], axis='Y', verts=8)]
    for xx in (-0.3, 0.3):
        P += [box(xx - 0.02, xx + 0.02, -0.52, 0.52, 0.14, 0.62, M['plastic_black'])]
    for k in range(2):
        r = [box(-0.3, 0.3, -0.02, 0.02, 0.0, 0.62, M['alu']), box(-0.3, 0.3, -0.03, 0.03, 0.62, 0.68, M['plastic_black']),
             box(-0.3, 0.3, -0.03, 0.03, -0.06, 0.0, M['plastic_black'])]
        for i in range(24):
            xx = -0.29 + i * 0.025
            r += [box(xx - 0.004, xx + 0.004, -0.026, 0.026, 0.0, 0.62, M['inox'])]
        r += [cyl(0.24, -0.04, 0.66, 0.022, 0.08, M['plastic_black'], axis='Y', verts=8), cyl(-0.24, -0.04, -0.03, 0.022, 0.08, M['plastic_black'], axis='Y', verts=8)]
        xform(r, Matrix.Rotation(math.radians(-14), 4, 'X'))
        P += move(r, (-0.32 + k * 0.62, -0.75, 0.06))
    d['DP_RadiatorStack'] = P


def cable_coils(d):
    """Bobinas de cabo (3 empilhadas + 1 em pé) e bag de fio de cobre descascado."""
    random.seed(99)
    P = []
    for i, (mat, R) in enumerate(((M['plastic_black'], 0.36), (M['plastic_gray'], 0.32), (M['plastic_black'], 0.34))):
        P += [torus(-0.5, 0.0, 0.07 + i * 0.13, R, 0.07, mat, seg=28, mseg=10)]
        for k in range(3):
            P += [torus(-0.5, 0.0, 0.07 + i * 0.13, R + (k - 1) * 0.04, 0.012, mat, seg=28, mseg=4)]
    P += [torus(0.0, 0.62, 0.36, 0.3, 0.06, M['plastic_gray'], seg=26, mseg=8, rot=(math.pi / 2, 0, 0.4))]
    bag = box(-0.42, 0.42, -0.42, 0.42, 0.0, 0.85, M['raffia'], bevel=0.08, seg=3)
    jitter(bag, 0.035, 2.0, 12, subdiv=2)
    P += move([bag], (0.55, -0.1, 0.0))
    cu = heightfield(-0.38, 0.38, -0.38, 0.38, lambda x, y: 0.07 * max(0.0, 1.0 - (x * x + y * y) / 0.15) + 0.03 * noise.noise(Vector((x * 9, y * 9, 1.0))), M['copper_dull'], nx=14, ny=14)
    P += move([drop_flat(cu, 0.005)], (0.55, -0.1, 0.82))
    for k in range(70):
        a = Vector((0.55 + random.uniform(-0.33, 0.33), -0.1 + random.uniform(-0.33, 0.33), 0.84 + random.uniform(0.0, 0.1)))
        b = a + Vector((random.uniform(-0.25, 0.25), random.uniform(-0.25, 0.25), random.uniform(-0.03, 0.08)))
        b.x = min(0.95, max(0.15, b.x)); b.y = min(0.3, max(-0.5, b.y))
        P += [tube(a, b, 0.005, M['copper'] if k % 3 else M['copper_dull'], verts=4)]
    P += [tube((-0.15, 0.1, 0.35), (0.25, 0.35, 0.02), 0.022, M['plastic_black'], verts=8), tube((0.25, 0.35, 0.02), (0.9, 0.55, 0.02), 0.022, M['plastic_black'], verts=8)]
    d['DP_CableCoils'] = P


def build_heap(d):
    scrap_heap(d)
    magnet_crane(d)


def build_rows1(d):
    car_row(d, "DP_CarRowA", [5, 6, 5], 51)
    car_row(d, "DP_CarRowB", [6, 4, 5], 52, lean_end=1)


def build_rows2(d):
    car_row(d, "DP_CarRowC", [5, 6], 53, lean_end=-1)
    car_row(d, "DP_CarRowD", [6, 5, 4, 6], 54)


def build_yard(d):
    container2(d, "DP_Container40", M['cont_brown'], "TRIUNFO", "TRIU 550172 4", "42G1", 21, 12.19)
    container2(d, "DP_ContainerOpen", M['cont_white'], "MAR-SUL", "MSLU 090413 7", "22G1", 22, CL, open_doors=True, interior=True)
    fence(d, "DP_FenceZincA", 'A', 31)
    fence(d, "DP_FencePallet", 'B', 32)
    fence(d, "DP_FenceMesh", 'C', 33)


def build_extra(d):
    catador_cart(d)
    engine_pile(d)
    battery_pallet(d)
    rim_pile(d)
    radiator_stack(d)
    cable_coils(d)
def finish_group(d):
    out = []
    for k, v in d.items():
        o = K.join(v, k) if len(v) > 1 else v[0]
        o.name = k
        o.data.name = k
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        try:
            bpy.ops.object.shade_auto_smooth(angle=math.radians(35))
        except Exception:
            bpy.ops.object.shade_smooth()
        out.append(o)
    return out


def preview(objs, tag):
    """Prévia em 4 lados (frente, trás, direita, 3/4) de todas as peças lado a lado, antes do bake."""
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 20
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 2400, 900
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.30, 0.31, 0.34, 1)
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    saved = [(o, o.location.copy()) for o in objs]
    rows, x, maxh, row_w = [], 0.0, 0.0, 9.0
    cur = []
    for o in objs:
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        sx = max(v.x for v in bb) - min(v.x for v in bb)
        if x + sx > row_w and cur:
            rows.append(cur); cur = []; x = 0.0
        cur.append((o, x, bb))
        x += sx + 0.15
    if cur:
        rows.append(cur)
    zoff = 0.0
    for r in rows:
        h = 0.0
        for (o, xx, bb) in r:
            o.location.x += xx - min(v.x for v in bb)
            o.location.z += zoff - min(v.z for v in bb)
            h = max(h, max(v.z for v in bb) - min(v.z for v in bb))
        zoff += h + 0.2
    bpy.context.view_layer.update()
    allb = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    cx = (max(v.x for v in allb) + min(v.x for v in allb)) / 2
    cz = (max(v.z for v in allb) + min(v.z for v in allb)) / 2
    span = max(max(v.x for v in allb) - min(v.x for v in allb), (max(v.z for v in allb) - min(v.z for v in allb)) * 2.67)
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(50), 0, math.radians(30)))
    bpy.context.active_object.data.energy = 3.0
    bpy.ops.object.camera_add()
    cam = bpy.context.active_object
    sc.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = span * 1.05
    for name, yaw in (("frente", 0), ("tras", 180), ("direita", 90), ("tres_quartos", 35)):
        a = math.radians(yaw)
        cam.location = (cx + 30 * math.sin(a), -30 * math.cos(a), cz + (6 if name == "tres_quartos" else 0))
        cam.rotation_euler = (math.radians(90 - (11 if name == "tres_quartos" else 0)), 0, a)
        sc.render.filepath = os.path.join(PREV_DIR, f"{tag}_{name}.png")
        bpy.ops.render.render(write_still=True)
    for o, loc in saved:
        o.location = loc
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'):
            bpy.data.objects.remove(o)




d = {}
{"cont": build_cont, "mach": build_mach, "bays": build_bays, "props": build_props,
 "heap": build_heap, "rows1": build_rows1, "rows2": build_rows2, "yard": build_yard, "extra": build_extra}[PACK](d)
objs = finish_group(d)
for o in list(bpy.data.objects):
    if o not in objs:
        bpy.data.objects.remove(o)
if PREV_DIR:
    os.makedirs(PREV_DIR, exist_ok=True)
    preview(objs, PACK)
    if len(argv) > 4 and argv[4] == "preview_only":
        sys.exit(0)
K.unwrap(objs, margin=0.003)
K.bake_all(objs, TEX_DIR, size=2048)
name = {"cont": "Act7DepotContainers", "mach": "Act7DepotMachines", "bays": "Act7DepotBays", "props": "Act7DepotProps",
        "heap": "Act7DepotHeap", "rows1": "Act7DepotRows1", "rows2": "Act7DepotRows2", "yard": "Act7DepotYard", "extra": "Act7DepotExtras"}[PACK]
K.collapse_materials(objs, name=name)
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"ACT7 DEPOT {PACK.upper()} OK: {len(objs)} meshes -> {OUT_FBX}", [(o.name, len(o.data.polygons)) for o in objs])
