"""ATO 7 — INTERIOR DO BAR & SINUCA (2026-12-10): kit profissional de boteco brasileiro, modelado por script e assado em
Cycles PBR via realistic_kit.py (desgaste PBR, nada de cor chapada; escrita sempre como TINTA GASTA rente à face).

Dois packs (texel coerente — miúdos não dividem o atlas com o mobiliário):
  big   -> Act7BarFurniture (4096): balcão, armário de pia, prateleira espelhada, freezer, sinuca, luminária, porta-tacos,
           banqueta, mesa/cadeira de ferro, caça-níquel, ventilador de teto (motor + pás), engradados, barril de chope,
           porta do banheiro, pendente, ventilador de parede, aparador.
  small -> Act7BarSmall (2048): fileiras de garrafas, 600 ml, copo americano (vazio/meio), kit de mesa, caixa registradora,
           estufa de salgados, chopeira, escorredor, bolas de sinuca, taco + giz, quadro de preços, placas, relógio,
           folhinha, tampinhas, garrafa quebrada, tapete de borracha, balde de gelo, expositor de cigarros, flâmulas.

Convenção: origem no centro da BASE; frente para -Y do Blender (= +Z local no Unity). Peças de parede têm o fundo em +Y.
Uso: blender -b --python Blender/build_act7_bar_interior.py -- <big|small> <saida.fbx> <pasta_texturas> [pasta_previa]
"""
import bpy, bmesh, sys, math, os, random
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
PACK, OUT_FBX, TEX_DIR = argv[0], argv[1], argv[2]
PREV_DIR = argv[3] if len(argv) > 3 else None
random.seed(7311 if PACK == "big" else 7312)
K.reset_scene()

BAHN = "C:/Windows/Fonts/bahnschrift.ttf"
CHALK = "C:/Windows/Fonts/segoepr.ttf"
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


# ------------------------------------------------------------------ materiais
def mats():
    M = {}
    M['wood_dark'] = K.material("BarWoodDark", lin((0.26, 0.16, 0.09)), rough=0.48, wood=True, dirt=0.35, ground_dirt=0.35, wear=0.30, wear_color=lin((0.42, 0.30, 0.19)), color_var=0.12)
    M['wood_honey'] = K.material("BarWoodHoney", lin((0.46, 0.30, 0.16)), rough=0.45, wood=True, dirt=0.32, wear=0.25, wear_color=lin((0.58, 0.44, 0.28)), color_var=0.14)
    M['wood_green'] = K.material("BarWoodGreenPaint", lin((0.18, 0.32, 0.24)), rough=0.62, wood=True, dirt=0.45, ground_dirt=0.5, wear=0.55, wear_color=lin((0.40, 0.30, 0.20)), streaks=0.35, color_var=0.18)
    M['granite'] = K.material("BarGraniteBlack", lin((0.09, 0.085, 0.085)), rough=0.22, dirt=0.18, color_var=0.25, bump=0.05, bump_scale=700.0)
    M['tile'] = K.material("BarTileCream", lin((0.80, 0.76, 0.62)), rough=0.18, dirt=0.40, ground_dirt=0.55, streaks=0.20, color_var=0.08)
    M['tile_green'] = K.material("BarTileGreen", lin((0.18, 0.40, 0.32)), rough=0.18, dirt=0.40, ground_dirt=0.50, color_var=0.10)
    M['grout'] = K.material("BarGrout", lin((0.30, 0.28, 0.24)), rough=0.9, dirt=0.6)
    M['chrome'] = K.material("BarChrome", lin((0.78, 0.79, 0.80)), rough=0.18, metal=1.0, dirt=0.22, rust=0.06)
    M['inox'] = K.material("BarInox", lin((0.62, 0.63, 0.64)), rough=0.32, metal=1.0, dirt=0.30, streaks=0.15)
    M['alu'] = K.material("BarAluminum", lin((0.66, 0.67, 0.68)), rough=0.38, metal=0.95, dirt=0.30)
    M['iron'] = K.material("BarIronDark", lin((0.10, 0.10, 0.11)), rough=0.45, metal=0.85, dirt=0.30, rust=0.25, wear=0.30, wear_color=lin((0.45, 0.45, 0.45)))
    M['paint_red'] = K.material("BarPaintRed", lin((0.55, 0.08, 0.06)), rough=0.45, metal=0.35, dirt=0.40, ground_dirt=0.5, rust=0.20, wear=0.55, wear_color=lin((0.50, 0.50, 0.50)), color_var=0.12)
    M['paint_yellow'] = K.material("BarPaintYellow", lin((0.82, 0.62, 0.10)), rough=0.45, metal=0.35, dirt=0.42, ground_dirt=0.5, rust=0.22, wear=0.55, wear_color=lin((0.48, 0.48, 0.48)), color_var=0.12)
    M['enamel_white'] = K.material("BarEnamelWhite", lin((0.84, 0.84, 0.80)), rough=0.30, metal=0.20, dirt=0.45, ground_dirt=0.55, rust=0.25, streaks=0.30, wear=0.25, wear_color=lin((0.30, 0.28, 0.26)))
    M['enamel_green'] = K.material("BarEnamelGreen", lin((0.10, 0.30, 0.16)), rough=0.30, metal=0.30, dirt=0.35, rust=0.18, wear=0.35, wear_color=lin((0.50, 0.50, 0.48)))
    M['felt'] = K.material("BarPoolFelt", lin((0.07, 0.36, 0.17)), rough=0.95, dirt=0.30, color_var=0.20)
    M['felt_cushion'] = K.material("BarPoolCushion", lin((0.06, 0.30, 0.14)), rough=0.95, dirt=0.35, color_var=0.15)
    M['leather'] = K.material("BarPocketLeather", lin((0.16, 0.09, 0.05)), rough=0.60, dirt=0.30, wear=0.40, wear_color=lin((0.35, 0.24, 0.15)))
    M['pearl'] = K.material("BarPearl", lin((0.86, 0.84, 0.78)), rough=0.25)
    M['vinyl_red'] = K.material("BarVinylRed", lin((0.45, 0.05, 0.04)), rough=0.38, dirt=0.30, wear=0.45, wear_color=lin((0.20, 0.15, 0.12)), color_var=0.10)
    M['rubber'] = K.material("BarRubber", lin((0.05, 0.05, 0.05)), rough=0.85, dirt=0.40, bump=0.2, bump_scale=200.0)
    M['plastic_black'] = K.material("BarPlasticBlack", lin((0.04, 0.04, 0.045)), rough=0.45, dirt=0.25)
    M['plastic_beige'] = K.material("BarPlasticBeige", lin((0.68, 0.63, 0.52)), rough=0.48, dirt=0.40, streaks=0.20)
    M['crate_red'] = K.material("BarCrateRed", lin((0.62, 0.06, 0.05)), rough=0.55, dirt=0.40, ground_dirt=0.55, color_var=0.10, wear=0.20, wear_color=lin((0.40, 0.10, 0.08)))
    M['crate_yellow'] = K.material("BarCrateYellow", lin((0.85, 0.66, 0.06)), rough=0.55, dirt=0.40, ground_dirt=0.55, color_var=0.10)
    M['crate_green'] = K.material("BarCrateGreen", lin((0.08, 0.36, 0.14)), rough=0.55, dirt=0.40, ground_dirt=0.55, color_var=0.10)
    M['glass_amber'] = K.material("BarGlassAmber", lin((0.30, 0.12, 0.02)), rough=0.10, dirt=0.15, color_var=0.10)
    M['glass_green'] = K.material("BarGlassGreen", lin((0.05, 0.20, 0.07)), rough=0.10, dirt=0.15, color_var=0.10)
    M['glass_clear'] = K.material("BarGlassClear", lin((0.62, 0.68, 0.66)), rough=0.10, dirt=0.18, color_var=0.06)
    M['glass_dark'] = K.material("BarGlassDark", lin((0.05, 0.04, 0.035)), rough=0.10, dirt=0.15)
    M['glass_smoke'] = K.material("BarGlassSmoke", lin((0.35, 0.38, 0.37)), rough=0.14, dirt=0.30, streaks=0.20)
    M['liq_cachaca'] = K.material("BarLiquidGold", lin((0.75, 0.50, 0.12)), rough=0.12)
    M['liq_red'] = K.material("BarLiquidRed", lin((0.55, 0.04, 0.04)), rough=0.12)
    M['beer'] = K.material("BarBeer", lin((0.78, 0.52, 0.10)), rough=0.10)
    M['foam'] = K.material("BarFoam", lin((0.92, 0.90, 0.84)), rough=0.85)
    M['label_white'] = K.material("BarLabelWhite", lin((0.85, 0.82, 0.74)), rough=0.80, dirt=0.30, color_var=0.10)
    M['label_red'] = K.material("BarLabelRed", lin((0.60, 0.08, 0.06)), rough=0.75, dirt=0.25, color_var=0.10)
    M['label_yellow'] = K.material("BarLabelYellow", lin((0.86, 0.70, 0.18)), rough=0.75, dirt=0.25, color_var=0.10)
    M['label_black'] = K.material("BarLabelBlack", lin((0.06, 0.05, 0.05)), rough=0.70, dirt=0.20)
    M['label_blue'] = K.material("BarLabelBlue", lin((0.10, 0.18, 0.45)), rough=0.75, dirt=0.25, color_var=0.10)
    M['label_cream'] = K.material("BarLabelCream", lin((0.82, 0.74, 0.55)), rough=0.80, dirt=0.30, color_var=0.12)
    M['cap_gold'] = K.material("BarCapGold", lin((0.72, 0.56, 0.20)), rough=0.35, metal=0.9, dirt=0.25)
    M['cap_red'] = K.material("BarCapRed", lin((0.62, 0.08, 0.06)), rough=0.40, metal=0.7, dirt=0.25)
    M['paper'] = K.material("BarPaper", lin((0.84, 0.82, 0.74)), rough=0.85, dirt=0.30, color_var=0.08)
    M['cardboard'] = K.material("BarCardboard", lin((0.52, 0.40, 0.25)), rough=0.88, dirt=0.30, color_var=0.15)
    M['chalkboard'] = K.material("BarChalkboard", lin((0.06, 0.08, 0.07)), rough=0.92, dirt=0.25, streaks=0.30, color_var=0.20)
    M['chalk'] = K.material("BarChalkInk", lin((0.80, 0.80, 0.76)), rough=0.95, color_var=0.25)
    M['ink_red'] = K.material("BarInkRed", lin((0.55, 0.08, 0.06)), rough=0.85, dirt=0.40, color_var=0.25)
    M['ink_black'] = K.material("BarInkBlack", lin((0.06, 0.055, 0.05)), rough=0.85, dirt=0.30, color_var=0.25)
    M['ink_white'] = K.material("BarInkWhite", lin((0.85, 0.84, 0.80)), rough=0.85, dirt=0.40, color_var=0.25)
    M['mirror'] = K.material("BarMirrorAged", lin((0.42, 0.43, 0.42)), rough=0.10, metal=1.0, dirt=0.45, streaks=0.35, color_var=0.25)
    M['screen'] = K.material("BarScreenDim", lin((0.05, 0.06, 0.08)), rough=0.10, emission=lin((0.20, 0.45, 0.60)), emission_strength=0.6)
    M['bulb'] = K.material("BarBulbWarm", lin((0.95, 0.85, 0.60)), rough=0.20, emission=lin((1.0, 0.78, 0.45)), emission_strength=4.0)
    M['bulb_off'] = K.material("BarBulbOff", lin((0.55, 0.52, 0.46)), rough=0.15)
    M['lamp_red'] = K.material("BarLampRed", lin((0.70, 0.05, 0.04)), rough=0.25, emission=lin((1.0, 0.08, 0.05)), emission_strength=1.5)
    M['lamp_yellow'] = K.material("BarLampYellow", lin((0.85, 0.62, 0.08)), rough=0.25, emission=lin((1.0, 0.70, 0.10)), emission_strength=1.2)
    M['food_fried'] = K.material("BarFoodFried", lin((0.62, 0.34, 0.10)), rough=0.65, bump=0.3, bump_scale=300.0, color_var=0.30)
    M['food_pale'] = K.material("BarFoodPale", lin((0.80, 0.62, 0.32)), rough=0.60, bump=0.2, bump_scale=200.0, color_var=0.25)
    M['ice'] = K.material("BarIceWater", lin((0.70, 0.76, 0.78)), rough=0.08)
    M['ball_cols'] = [
        K.material("BarBallWhite", lin((0.90, 0.88, 0.80)), rough=0.12),
        K.material("BarBallRed", lin((0.70, 0.05, 0.04)), rough=0.12),
        K.material("BarBallYellow", lin((0.88, 0.70, 0.08)), rough=0.12),
        K.material("BarBallGreen", lin((0.05, 0.42, 0.14)), rough=0.12),
        K.material("BarBallBrown", lin((0.36, 0.18, 0.07)), rough=0.12),
        K.material("BarBallBlue", lin((0.06, 0.14, 0.60)), rough=0.12),
        K.material("BarBallPink", lin((0.85, 0.40, 0.55)), rough=0.12),
        K.material("BarBallBlack", lin((0.03, 0.03, 0.03)), rough=0.12),
    ]
    M['chalkcube'] = K.material("BarChalkCube", lin((0.10, 0.30, 0.60)), rough=0.90, dirt=0.30)
    M['butt'] = K.material("BarCigButt", lin((0.80, 0.55, 0.30)), rough=0.80, dirt=0.40)
    M['ash'] = K.material("BarAsh", lin((0.30, 0.29, 0.28)), rough=0.95)
    M['pack_cols'] = [
        K.material("BarPackRed", lin((0.62, 0.07, 0.06)), rough=0.55, dirt=0.15),
        K.material("BarPackWhite", lin((0.86, 0.85, 0.82)), rough=0.55, dirt=0.15),
        K.material("BarPackBlue", lin((0.10, 0.20, 0.50)), rough=0.55, dirt=0.15),
        K.material("BarPackGold", lin((0.70, 0.55, 0.20)), rough=0.45, metal=0.4, dirt=0.15),
        K.material("BarPackGreen", lin((0.06, 0.30, 0.15)), rough=0.55, dirt=0.15),
    ]
    M['pennant_cols'] = [
        K.material("BarFeltRed", lin((0.55, 0.06, 0.05)), rough=0.95, dirt=0.35, color_var=0.15),
        K.material("BarFeltBlack", lin((0.05, 0.05, 0.05)), rough=0.95, dirt=0.35, color_var=0.15),
        K.material("BarFeltBlue", lin((0.08, 0.16, 0.40)), rough=0.95, dirt=0.35, color_var=0.15),
    ]
    return M


M = mats()


# ------------------------------------------------------------------ garrafas (biblioteca de perfis)
def beer600(x, y, z, glass=None, label=True, cap=True, lab_mat=None):
    """Garrafa retornável de 600 ml: 29 cm, Ø 7,6 cm, ombro arredondado, gargalo comprido."""
    g = glass or M['glass_amber']
    P = [lathe([(0.030, 0.0), (0.037, 0.004), (0.038, 0.012), (0.038, 0.165), (0.034, 0.190), (0.022, 0.215),
                (0.0145, 0.240), (0.0135, 0.272), (0.0150, 0.278), (0.0145, 0.288)], g, x, y, z, verts=16)]
    if label:
        P += [lathe([(0.0388, 0.060), (0.0388, 0.140)], lab_mat or M['label_cream'], x, y, z, verts=16, cap_bottom=False, cap_top=False)]
        P += [lathe([(0.0386, 0.120), (0.0386, 0.130)], M['label_red'], x, y, z + 0.0002, verts=16, cap_bottom=False, cap_top=False)]
    if cap:
        P += [cyl(x, y, z + 0.291, 0.0155, 0.008, M['cap_gold'], verts=12)]
    return P


def liquor(x, y, z, kind):
    """Garrafas de prateleira: cachaça, conhaque, vodka, uísque (quadrada), bitter vermelho, vermute."""
    P = []
    if kind == 'cachaca':
        P += [lathe([(0.034, 0), (0.036, 0.006), (0.036, 0.19), (0.030, 0.215), (0.014, 0.245), (0.013, 0.285)], M['glass_clear'], x, y, z, verts=14)]
        P += [lathe([(0.0335, 0.006), (0.0335, 0.15)], M['liq_cachaca'], x, y, z, verts=14, cap_bottom=False)]
        P += [lathe([(0.0365, 0.07), (0.0365, 0.15)], random.choice([M['label_yellow'], M['label_white'], M['label_cream']]), x, y, z, verts=14, cap_bottom=False, cap_top=False)]
        P += [cyl(x, y, z + 0.293, 0.0145, 0.018, M['cap_red'] if random.random() < 0.5 else M['cap_gold'], verts=10)]
    elif kind == 'conhaque':
        P += [lathe([(0.040, 0), (0.042, 0.006), (0.042, 0.15), (0.036, 0.185), (0.014, 0.215), (0.013, 0.26)], M['glass_dark'], x, y, z, verts=14)]
        P += [lathe([(0.0425, 0.05), (0.0425, 0.12)], random.choice([M['label_black'], M['label_cream']]), x, y, z, verts=14, cap_bottom=False, cap_top=False)]
        P += [cyl(x, y, z + 0.268, 0.0145, 0.02, M['cap_gold'], verts=10)]
    elif kind == 'vodka':
        P += [lathe([(0.036, 0), (0.038, 0.006), (0.038, 0.23), (0.030, 0.255), (0.013, 0.275), (0.012, 0.31)], M['glass_clear'], x, y, z, verts=14)]
        P += [lathe([(0.0385, 0.08), (0.0385, 0.18)], random.choice([M['label_white'], M['label_blue']]), x, y, z, verts=14, cap_bottom=False, cap_top=False)]
        P += [cyl(x, y, z + 0.318, 0.0135, 0.018, M['label_blue'], verts=10)]
    elif kind == 'whisky':
        P += [box(x - 0.040, x + 0.040, y - 0.040, y + 0.040, z, z + 0.20, M['glass_amber'], bevel=0.006)]
        P += [lathe([(0.032, 0.20), (0.014, 0.23), (0.013, 0.26)], M['glass_amber'], x, y, z, verts=12, cap_bottom=False)]
        P += [box(x - 0.033, x + 0.033, y - 0.0415, y - 0.040, z + 0.05, z + 0.14, M['label_black'])]
        P += [cyl(x, y, z + 0.268, 0.015, 0.02, M['label_black'], verts=10)]
    elif kind == 'bitter':
        P += [lathe([(0.035, 0), (0.037, 0.006), (0.037, 0.18), (0.030, 0.205), (0.014, 0.235), (0.013, 0.28)], M['glass_clear'], x, y, z, verts=14)]
        P += [lathe([(0.0345, 0.006), (0.0345, 0.17)], M['liq_red'], x, y, z, verts=14, cap_bottom=False)]
        P += [lathe([(0.0375, 0.07), (0.0375, 0.13)], M['label_white'], x, y, z, verts=14, cap_bottom=False, cap_top=False)]
        P += [cyl(x, y, z + 0.288, 0.0145, 0.018, M['cap_gold'], verts=10)]
    else:  # vermute / vinho
        P += [lathe([(0.036, 0), (0.038, 0.006), (0.038, 0.19), (0.026, 0.225), (0.014, 0.245), (0.013, 0.30)], M['glass_green'], x, y, z, verts=14)]
        P += [lathe([(0.0385, 0.06), (0.0385, 0.14)], M['label_cream'], x, y, z, verts=14, cap_bottom=False, cap_top=False)]
        P += [cyl(x, y, z + 0.305, 0.0145, 0.03, M['cap_red'], verts=10)]
    return P


def copo_americano(x, y, z, fill=0.0):
    """Copo americano: 12 faces, Ø 6,4 cm na boca, 9 cm de altura (190 ml); fill 0..1 de cerveja com colarinho."""
    P = [lathe([(0.026, 0.0), (0.028, 0.004), (0.031, 0.060), (0.0315, 0.088), (0.0322, 0.090), (0.029, 0.090), (0.028, 0.006)], M['glass_clear'], x, y, z, verts=12, cap_bottom=True, cap_top=True)]
    if fill > 0.01:
        h = 0.006 + 0.078 * fill
        P += [lathe([(0.0275, 0.006), (0.0285 + 0.003 * fill, h)], M['beer'], x, y, z, verts=12, cap_bottom=False)]
        P += [lathe([(0.0285 + 0.003 * fill, h), (0.029 + 0.003 * fill, h + 0.008)], M['foam'], x, y, z, verts=12, cap_bottom=False)]
    return P


def bottle_row(d, name, length, kinds, seed):
    random.seed(seed)
    P = []
    x = -length / 2 + 0.05
    while x < length / 2 - 0.04:
        if random.random() < 0.10:      # vão de garrafa já vendida
            x += 0.07
            continue
        k = random.choice(kinds)
        if k == 'beer':
            P += beer600(x, random.uniform(-0.02, 0.02), 0.0)
            x += 0.085
        else:
            P += liquor(x, random.uniform(-0.02, 0.02), 0.0, k)
            x += 0.095 if k == 'whisky' else 0.088
    d[name] = P


# ================================================================== PACK BIG — mobiliário
def counter(d):
    """Balcão de boteco 5,4 m: frente de azulejo 10x10 com rejunte, friso de madeira, tampo de granito com beiral,
    rodapé escuro e apoio de pé cromado; do lado do balconista (+Y) prateleiras abertas."""
    P = []
    L, D, H = 5.40, 0.62, 1.08
    y0, y1 = -D / 2, D / 2
    P += [box(-L / 2, L / 2, y0 + 0.02, y0 + 0.05, 0.10, 0.90, M['tile'])]                        # frente de azulejo
    gx = -L / 2 + 0.10
    while gx < L / 2 - 0.02:                                                                    # rejunte vertical
        P += [box(gx - 0.002, gx + 0.002, y0 + 0.017, y0 + 0.02, 0.10, 0.90, M['grout'])]
        gx += 0.10
    for gz in [0.10 + 0.10 * i for i in range(1, 8)]:                                           # rejunte horizontal
        P += [box(-L / 2, L / 2, y0 + 0.017, y0 + 0.02, gz - 0.002, gz + 0.002, M['grout'])]
    P += [box(-L / 2, L / 2, y0 + 0.015, y0 + 0.05, 0.30, 0.40, M['tile_green'])]               # faixa verde de azulejo
    P += [box(-L / 2 - 0.01, L / 2 + 0.01, y0 + 0.00, y0 + 0.05, 0.90, 1.04, M['wood_dark'], bevel=0.008)]   # friso
    P += [box(-L / 2, L / 2, y0 + 0.04, y0 + 0.08, 0.0, 0.10, M['rubber'])]                     # rodapé
    P += [box(-L / 2 - 0.04, L / 2 + 0.04, y0 - 0.12, y1 + 0.02, H - 0.04, H, M['granite'], bevel=0.008)]   # tampo
    for sx in (-1, 1):                                                                          # laterais
        P += [box(sx * L / 2 - 0.03, sx * L / 2, y0 + 0.02, y1, 0.0, H - 0.04, M['wood_dark'])]
    P += [box(-L / 2, L / 2, y0 + 0.05, y1, 0.0, 0.04, M['wood_dark'])]                         # fundo
    for z in (0.32, 0.66):                                                                      # prateleiras do balconista
        P += [box(-L / 2 + 0.03, L / 2 - 0.03, y0 + 0.06, y1 - 0.02, z, z + 0.025, M['wood_honey'])]
    for x in [-L / 2 + 0.9 * i for i in range(1, 6)]:                                           # montantes
        P += [box(x - 0.02, x + 0.02, y0 + 0.05, y1, 0.0, H - 0.04, M['wood_dark'])]
    # estoque do balconista nas prateleiras: caixas, fardo de copos, pilha de pratos
    for (bx, bz, bw, bh) in ((-2.3, 0.345, 0.40, 0.26), (-1.3, 0.345, 0.32, 0.22), (0.4, 0.345, 0.45, 0.28), (1.6, 0.685, 0.30, 0.20), (2.2, 0.345, 0.38, 0.25)):
        P += [box(bx - bw / 2, bx + bw / 2, -0.20, 0.22, bz, bz + bh, M['cardboard'], bevel=0.006)]
    for i in range(9):
        P += [cyl(-0.4, 0.05, 0.69 + i * 0.012, 0.11, 0.010, M['enamel_white'], verts=20)]
    P += [box(-2.0, -1.7, -0.15, 0.20, 0.685, 0.80, M['glass_clear'])]
    # apoio de pé: tubo cromado + suportes
    P += [cyl(0, y0 - 0.12, 0.20, 0.022, L - 0.10, M['chrome'], axis='X', verts=14)]
    for x in (-L / 2 + 0.25, -0.9, 0.9, L / 2 - 0.25):
        P += [tube((x, y0 + 0.03, 0.26), (x, y0 - 0.12, 0.20), 0.012, M['chrome'], verts=8)]
    d['BB_Counter'] = P


def backbar_cabinet(d):
    """Armário baixo de pia atrás do balcão: 3,6 x 0,52 x 0,90, portas de madeira, tampo inox com cuba e torneira."""
    P = []
    L, D, H = 3.60, 0.52, 0.90
    P += [box(-L / 2, L / 2, -D / 2 + 0.02, D / 2, 0.08, H - 0.03, M['wood_honey'], bevel=0.004)]
    P += [box(-L / 2 + 0.02, L / 2 - 0.02, -D / 2 + 0.05, D / 2, 0.0, 0.08, M['rubber'])]
    nd = 6
    for i in range(nd):
        x0 = -L / 2 + 0.02 + i * (L - 0.04) / nd
        x1 = x0 + (L - 0.04) / nd - 0.012
        P += [box(x0, x1, -D / 2, -D / 2 + 0.02, 0.10, H - 0.06, M['wood_honey'], bevel=0.004)]
        hx = x1 - 0.05 if i % 2 == 0 else x0 + 0.05
        P += [box(hx - 0.008, hx + 0.008, -D / 2 - 0.025, -D / 2, H - 0.30, H - 0.16, M['chrome'])]
    P += [box(-L / 2 - 0.01, L / 2 + 0.01, -D / 2 - 0.02, D / 2, H - 0.03, H, M['inox'], bevel=0.004)]
    # cuba (rebaixo escuro com borda) + torneira de parede
    cx = 0.75
    P += [box(cx - 0.25, cx + 0.25, -0.18, 0.16, H - 0.005, H + 0.002, M['inox'])]
    P += [box(cx - 0.22, cx + 0.22, -0.15, 0.13, H - 0.004, H + 0.003, M['iron'])]
    P += [cyl(cx, 0.22, H + 0.08, 0.012, 0.16, M['chrome'], verts=10)]
    P += [tube((cx, 0.22, H + 0.16), (cx, 0.05, H + 0.16), 0.01, M['chrome'], verts=8)]
    P += [tube((cx, 0.05, H + 0.16), (cx, 0.05, H + 0.12), 0.008, M['chrome'], verts=8)]
    P += [box(cx - 0.035, cx + 0.035, 0.20, 0.24, H + 0.15, H + 0.17, M['chrome'])]
    # pano de prato pendurado na porta
    P += [box(-1.05, -0.80, -D / 2 - 0.035, -D / 2 - 0.028, 0.35, 0.78, M['label_cream'])]
    d['BB_BackBarCabinet'] = P


def backbar_shelf(d):
    """Estante de parede espelhada sobre o armário: 3,6 x 0,24, de 1,20 a 2,62 m; 3 prateleiras de madeira, espelho
    manchado no fundo, cornija com "DESDE 1987" pintado gasto. Prateleiras com topo em z = 1,30 / 1,72 / 2,14."""
    P = []
    L, D = 3.60, 0.24
    zb, zt = 1.20, 2.62
    P += [box(-L / 2, L / 2, D / 2 - 0.02, D / 2, zb, zt, M['wood_dark'])]
    P += [box(-L / 2 + 0.05, L / 2 - 0.05, D / 2 - 0.026, D / 2 - 0.02, zb + 0.06, zt - 0.10, M['mirror'])]
    for x in (-L / 2, -L / 6, L / 6, L / 2):
        P += [box(x - 0.025, x + 0.025, -D / 2, D / 2, zb, zt, M['wood_dark'], bevel=0.004)]
    for z in (1.27, 1.69, 2.11):
        P += [box(-L / 2, L / 2, -D / 2, D / 2 - 0.02, z, z + 0.03, M['wood_dark'], bevel=0.003)]
        P += [box(-L / 2, L / 2, -D / 2 - 0.005, -D / 2 + 0.008, z + 0.03, z + 0.05, M['chrome'])]   # friso/batente
    P += [box(-L / 2 - 0.04, L / 2 + 0.04, -D / 2 - 0.04, D / 2, zt - 0.10, zt, M['wood_dark'], bevel=0.006)]
    P += [box(-L / 2 - 0.05, L / 2 + 0.05, -D / 2 - 0.06, D / 2, zt, zt + 0.03, M['wood_dark'], bevel=0.004)]
    P.append(painted("DESDE 1987", 0, zt - 0.05, 1.1, 0.07, M['ink_white'], y=-D / 2 - 0.0405, erode=0.44))
    d['BB_BackBarShelf'] = P


def chest_freezer(d):
    """Freezer horizontal 1,30 x 0,70 x 0,88: esmalte branco judiado, ferrugem no pé, tampa com puxador, grade do motor."""
    P = []
    L, D, H = 1.30, 0.70, 0.88
    P += [box(-L / 2, L / 2, -D / 2, D / 2, 0.06, H - 0.06, M['enamel_white'], bevel=0.02, seg=3)]
    P += [box(-L / 2 + 0.03, L / 2 - 0.03, -D / 2 + 0.03, D / 2 - 0.03, 0.0, 0.06, M['iron'])]
    P += [box(-L / 2 - 0.005, L / 2 + 0.005, -D / 2 - 0.005, D / 2 + 0.005, H - 0.07, H - 0.06, M['plastic_black'])]   # borracha
    P += [box(-L / 2, L / 2, -D / 2, D / 2, H - 0.06, H, M['enamel_white'], bevel=0.015, seg=3)]                     # tampa
    P += [box(-0.25, 0.25, -D / 2 - 0.04, -D / 2 + 0.01, H - 0.05, H - 0.02, M['plastic_black'], bevel=0.008)]
    P += [box(-0.08, 0.08, -D / 2 - 0.045, -D / 2 - 0.035, H - 0.10, H - 0.06, M['chrome'])]   # fechadura
    for i in range(8):                                                                         # grade do motor (lado direito)
        z = 0.12 + i * 0.035
        P += [box(L / 2, L / 2 + 0.004, -0.22, 0.10, z, z + 0.016, M['iron'])]
    P.append(painted("SORVETES", 0, 0.55, 0.65, 0.12, M['ink_red'], y=-D / 2 - 0.0008, erode=0.42))
    P += [box(-0.42, -0.30, -D / 2 - 0.002, -D / 2, 0.20, 0.32, M['label_white'])]              # etiqueta de voltagem
    d['BB_ChestFreezer'] = P


def pool_table(d):
    """Mesa de sinuca brasileira 2,54 x 1,42 x 0,80: tampo verde gasto, tabelas com borracha forrada, 6 caçapas de couro
    com rede, guarnição de madeira com marcadores de madrepérola, saia com friso e 6 pernas torneadas."""
    P = []
    L, W, H = 2.54, 1.42, 0.80
    fl, fw = 2.20, 1.10                        # campo de jogo
    rail = (L - fl) / 2
    P += [box(-fl / 2, fl / 2, -fw / 2, fw / 2, H - 0.06, H - 0.005, M['felt'])]
    P += [box(-L / 2 + 0.02, L / 2 - 0.02, -W / 2 + 0.02, W / 2 - 0.02, H - 0.24, H - 0.06, M['wood_dark'], bevel=0.01)]   # saia
    P += [box(-L / 2 + 0.03, L / 2 - 0.03, -W / 2 + 0.015, W / 2 - 0.015, H - 0.22, H - 0.20, M['wood_honey'])]            # friso claro
    # guarnição (top rail) em 4 peças
    P += [box(-L / 2, L / 2, -W / 2, -fw / 2 - 0.03, H - 0.06, H + 0.035, M['wood_dark'], bevel=0.01)]
    P += [box(-L / 2, L / 2, fw / 2 + 0.03, W / 2, H - 0.06, H + 0.035, M['wood_dark'], bevel=0.01)]
    P += [box(-L / 2, -fl / 2 - 0.03, -W / 2, W / 2, H - 0.06, H + 0.035, M['wood_dark'], bevel=0.01)]
    P += [box(fl / 2 + 0.03, L / 2, -W / 2, W / 2, H - 0.06, H + 0.035, M['wood_dark'], bevel=0.01)]
    # borrachas (cushions) forradas
    c = 0.045
    for sy in (-1, 1):
        for sx in (-1, 1):
            x0, x1 = (0.07, fl / 2 - 0.08) if sx > 0 else (-fl / 2 + 0.08, -0.07)
            P += [box(x0, x1, sy * (fw / 2 - c) - (0 if sy > 0 else 0), sy * (fw / 2 + 0.03), H - 0.005, H + 0.03, M['felt_cushion'])]
    for sx in (-1, 1):
        P += [box(sx * (fl / 2 - c), sx * (fl / 2 + 0.03), -fw / 2 + 0.08, fw / 2 - 0.08, H - 0.005, H + 0.03, M['felt_cushion'])]
    # caçapas: 4 cantos + 2 do meio
    for (px, py) in [(-fl / 2, -fw / 2), (fl / 2, -fw / 2), (-fl / 2, fw / 2), (fl / 2, fw / 2), (0, -fw / 2 - 0.015), (0, fw / 2 + 0.015)]:
        P += [cyl(px, py, H + 0.02, 0.062, 0.035, M['leather'], verts=18)]
        P += [cyl(px, py, H + 0.03, 0.050, 0.02, M['iron'], verts=18)]
        P += [lathe([(0.055, -0.02), (0.065, -0.10), (0.04, -0.20), (0.0, -0.22)], M['leather'], px, py, H, verts=12, double=True)]
    # marcadores de madrepérola (diamantes)
    for i in (1, 2, 3, 5, 6, 7):
        x = -fl / 2 + i * fl / 8
        for sy in (-1, 1):
            P += [cyl(x, sy * (W / 2 - rail * 0.45), H + 0.036, 0.008, 0.002, M['pearl'], verts=8)]
    for i in (1, 2, 3):
        y = -fw / 2 + i * fw / 4
        for sx in (-1, 1):
            P += [cyl(sx * (L / 2 - rail * 0.45), y, H + 0.036, 0.008, 0.002, M['pearl'], verts=8)]
    # pernas torneadas (6)
    for lx in (-L / 2 + 0.22, 0.0, L / 2 - 0.22):
        for sy in (-1, 1):
            P += [lathe([(0.075, 0.0), (0.075, 0.04), (0.055, 0.06), (0.062, 0.18), (0.045, 0.30), (0.070, 0.40), (0.055, 0.50), (0.060, H - 0.24)],
                        M['wood_dark'], lx, sy * (W / 2 - 0.16), 0, verts=14)]
    P += [box(-L / 2 + 0.25, L / 2 - 0.25, -0.03, 0.03, 0.10, 0.16, M['wood_dark'])]   # travessa
    d['BB_PoolTable'] = P


def pool_lamp(d):
    """Luminária de sinuca: barra de 1,6 m com 3 cúpulas cônicas verdes esmaltadas (branco por dentro) e lâmpadas.
    Origem no topo (pendurada pelas argolas)."""
    P = []
    P += [box(-0.80, 0.80, -0.03, 0.03, -0.06, 0.0, M['iron'], bevel=0.006)]
    for x in (-0.75, 0.75):
        P += [torus(x, 0, 0.02, 0.022, 0.004, M['iron'], seg=12, mseg=6, rot=(math.pi / 2, 0, 0))]
    for x in (-0.55, 0.0, 0.55):
        P += [cyl(x, 0, -0.10, 0.012, 0.08, M['iron'], verts=10)]
        P += [lathe([(0.18, -0.31), (0.17, -0.30), (0.06, -0.16), (0.03, -0.14)], M['enamel_green'], x, 0, 0, verts=22, cap_bottom=False, cap_top=False)]
        P += [lathe([(0.028, -0.145), (0.058, -0.165), (0.165, -0.30), (0.175, -0.305)], M['enamel_white'], x, 0, 0, verts=22, cap_bottom=False, cap_top=False)]
        P += [sphere(x, 0, -0.215, 0.045, M['bulb'], seg=12, rings=8, sz=1.2)]
    d['BB_PoolLamp'] = P


def cue_rack(d):
    """Porta-tacos de parede (0,9 x 1,25) com 4 tacos, prateleira de giz e marcador de contas (varal de argolas) em cima.
    Fundo em +Y (encosta na parede)."""
    P = []
    W = 0.90
    P += [box(-W / 2, W / 2, 0.06, 0.08, 0.0, 1.25, M['wood_dark'], bevel=0.005)]
    P += [box(-W / 2, W / 2, -0.04, 0.08, 1.10, 1.16, M['wood_dark'], bevel=0.005)]       # régua de cima com encaixes
    P += [box(-W / 2, W / 2, -0.06, 0.08, 0.0, 0.08, M['wood_dark'], bevel=0.005)]        # copo de baixo
    P += [box(-W / 2, W / 2, -0.08, 0.06, 0.08, 0.10, M['wood_dark'])]
    for i, x in enumerate((-0.33, -0.19, -0.05, 0.09, 0.23, 0.37)):
        if i in (1, 4):
            continue                                                                       # dois vazios: tacos em uso
        P += [tube((x, -0.01, 0.09), (x + 0.005, -0.01, 1.47), 0.014, M['wood_honey'], verts=10)]
        P += [tube((x, -0.01, 0.09), (x, -0.01, 0.48), 0.017, M['wood_dark'], verts=10)]
        P += [cyl(x + 0.005, -0.01, 1.475, 0.007, 0.01, M['label_cream'], verts=8)]
    P += [box(-0.25, 0.25, -0.05, 0.06, 0.62, 0.64, M['wood_dark'])]                        # prateleirinha de giz
    for x in (-0.12, 0.08):
        P += [cbox(x, -0.01, 0.655, 0.022, 0.022, 0.022, M['chalkcube'])]
    # marcador de contas: 2 varais com argolas coloridas
    for k, z in enumerate((1.62, 1.72)):
        P += [cyl(0, -0.01, z, 0.003, 0.86, M['iron'], axis='X', verts=6)]
        for x in (-W / 2 + 0.01, W / 2 - 0.01):
            P += [box(x - 0.01, x + 0.01, -0.02, 0.08, z - 0.03, z + 0.03, M['wood_dark'])]
        for i in range(16):
            x = (-0.40 + i * 0.022) if i < 7 + k * 3 else (0.05 + (i - 7) * 0.022)
            if x > 0.40:
                continue
            P += [torus(x, -0.01, z, 0.010, 0.0045, M['paint_red'] if i % 5 else M['paint_yellow'], seg=10, mseg=6, rot=(0, math.pi / 2, 0))]
    P += [box(-W / 2, W / 2, 0.06, 0.08, 1.55, 1.80, M['wood_dark'])]
    d['BB_CueRack'] = P


def bar_stool(d):
    """Banqueta de bar: assento redondo de courvin vermelho capitonê, coluna cromada, aro de pé e base em disco."""
    P = []
    P += [cyl(0, 0, 0.012, 0.22, 0.024, M['iron'], verts=24, bevel=0.004)]
    P += [cyl(0, 0, 0.38, 0.026, 0.72, M['chrome'], verts=14)]
    P += [torus(0, 0, 0.30, 0.17, 0.010, M['chrome'], seg=24, mseg=8)]
    for a in (0, 120, 240):
        r = math.radians(a)
        P += [tube((0, 0, 0.30), (0.17 * math.cos(r), 0.17 * math.sin(r), 0.30), 0.007, M['chrome'], verts=6)]
    P += [cyl(0, 0, 0.73, 0.09, 0.03, M['chrome'], verts=16)]
    P += [lathe([(0.0, 0.745), (0.17, 0.745), (0.185, 0.760), (0.19, 0.790), (0.18, 0.815), (0.12, 0.825), (0.0, 0.828)], M['vinyl_red'], verts=24, cap_bottom=False, cap_top=False)]
    P += [torus(0, 0, 0.79, 0.188, 0.006, M['chrome'], seg=24, mseg=6)]
    d['BB_BarStool'] = P


def metal_table(d):
    """Mesa de ferro de boteco 0,70 x 0,70 x 0,73, dobrável, pintada de vermelho e descascada até o aço."""
    P = []
    S, H = 0.70, 0.73
    P += [box(-S / 2, S / 2, -S / 2, S / 2, H - 0.012, H, M['paint_red'], bevel=0.004)]
    for sx in (-1, 1):
        P += [box(sx * S / 2 - 0.012, sx * S / 2 + 0.002, -S / 2, S / 2, H - 0.05, H, M['paint_red'])]
        P += [box(-S / 2, S / 2, sx * S / 2 - 0.012, sx * S / 2 + 0.002, H - 0.05, H, M['paint_red'])]
    for sx in (-1, 1):                               # pernas em X dos dois lados
        P += [tube((sx * 0.30, -0.30, 0.0), (sx * 0.30, 0.30, H - 0.05), 0.013, M['paint_red'], verts=8)]
        P += [tube((sx * 0.30, 0.30, 0.0), (sx * 0.30, -0.30, H - 0.05), 0.013, M['paint_red'], verts=8)]
        for sy in (-1, 1):
            P += [cyl(sx * 0.30, sy * 0.30, 0.008, 0.016, 0.016, M['rubber'], verts=8)]
    P += [tube((-0.30, 0, 0.36), (0.30, 0, 0.36), 0.010, M['paint_red'], verts=8)]
    d['BB_MetalTable'] = P


def metal_chair(d):
    """Cadeira de ferro dobrável combinando com a mesa: assento e encosto de ripas de chapa."""
    P = []
    m = M['paint_red']
    for sx in (-1, 1):
        P += [tube((sx * 0.20, 0.17, 0.0), (sx * 0.20, 0.23, 0.90), 0.012, m, verts=8)]     # perna traseira + encosto
        P += [tube((sx * 0.20, -0.20, 0.0), (sx * 0.20, 0.12, 0.45), 0.012, m, verts=8)]    # perna dianteira (dobradiça)
        P += [cyl(sx * 0.20, 0.17, 0.006, 0.015, 0.012, M['rubber'], verts=8)]
        P += [cyl(sx * 0.20, -0.20, 0.006, 0.015, 0.012, M['rubber'], verts=8)]
        P += [tube((sx * 0.20, -0.19, 0.44), (sx * 0.20, 0.20, 0.44), 0.010, m, verts=6)]   # quadro do assento
    for i in range(5):
        y = -0.19 + i * 0.077
        P += [box(-0.21, 0.21, y, y + 0.062, 0.445, 0.458, m, bevel=0.003)]
    for i in range(3):
        z = 0.64 + i * 0.085
        y = 0.17 + 0.06 * (z / 0.90) - 0.012
        P += [box(-0.21, 0.21, y, y + 0.010, z, z + 0.065, m, bevel=0.002)]
    P += [tube((-0.20, 0.0, 0.22), (0.20, 0.0, 0.22), 0.008, m, verts=6)]
    d['BB_MetalChair'] = P


def slot_machine(d):
    """Caça-níquel de boteco 0,56 x 0,50 x 1,62: gabinete preto com friso cromado, tela, painel de botões, moedeiro,
    luminoso no topo com 'SUPER 7' gasto."""
    P = []
    W, D, H = 0.56, 0.50, 1.62
    P += [box(-W / 2, W / 2, -D / 2 + 0.12, D / 2, 0.0, 0.80, M['plastic_black'], bevel=0.01)]
    P += [box(-W / 2, W / 2, -D / 2, D / 2, 0.80, 0.90, M['plastic_black'], bevel=0.01)]       # painel de botões (avança)
    P += [box(-W / 2, W / 2, -D / 2 + 0.10, D / 2, 0.90, H - 0.22, M['plastic_black'], bevel=0.01)]
    P += [box(-W / 2 - 0.01, W / 2 + 0.01, -D / 2 + 0.06, D / 2, H - 0.22, H, M['plastic_black'], bevel=0.015)]
    for x in (-W / 2 - 0.003, W / 2 + 0.003):
        P += [box(x - 0.004, x + 0.004, -D / 2 + 0.10, D / 2 - 0.02, 0.05, H - 0.02, M['chrome'])]
    P += [box(-0.22, 0.22, -D / 2 + 0.095, -D / 2 + 0.10, 0.98, 1.34, M['screen'])]
    for (x0, x1, z0, z1) in ((-0.235, 0.235, 0.965, 0.98), (-0.235, 0.235, 1.34, 1.355), (-0.235, -0.22, 0.98, 1.34), (0.22, 0.235, 0.98, 1.34)):
        P += [box(x0, x1, -D / 2 + 0.09, -D / 2 + 0.098, z0, z1, M['chrome'])]       # moldura (só a borda)
    bcols = [M['lamp_red'], M['lamp_yellow'], M['lamp_yellow'], M['lamp_yellow'], M['lamp_red']]
    for i, x in enumerate((-0.18, -0.09, 0.0, 0.09, 0.18)):
        P += [cbox(x, -D / 2 + 0.06, 0.905, 0.06, 0.04, 0.012, bcols[i], bevel=0.004)]
    P += [box(0.15, 0.22, -D / 2 + 0.115, -D / 2 + 0.12, 0.55, 0.66, M['chrome'])]               # moedeiro
    P += [box(-0.18, 0.18, -D / 2 + 0.115, -D / 2 + 0.12, 0.12, 0.24, M['iron'])]                # bandeja de prêmio
    P += [box(-W / 2 + 0.02, W / 2 - 0.02, -D / 2 + 0.055, -D / 2 + 0.062, H - 0.20, H - 0.03, M['lamp_red'])]
    P.append(painted("SUPER 7", 0, H - 0.115, 0.40, 0.10, M['ink_white'], y=-D / 2 + 0.054, erode=0.38))
    d['BB_SlotMachine'] = P


def ceiling_fan(d):
    """Ventilador de teto: canopla + haste 0,35 + motor (BB_FanMotor, estático) e 4 pás de madeira (BB_FanBlades, giram).
    Origem do motor no teto; origem das pás no eixo."""
    P = []
    P += [cyl(0, 0, -0.03, 0.07, 0.06, M['enamel_white'], verts=18)]
    P += [cyl(0, 0, -0.22, 0.012, 0.32, M['enamel_white'], verts=10)]
    P += [lathe([(0.03, -0.52), (0.10, -0.50), (0.13, -0.46), (0.12, -0.40), (0.04, -0.38)], M['enamel_white'], verts=22)]
    P += [sphere(0, 0, -0.53, 0.03, M['enamel_white'], seg=12, rings=6)]
    d['BB_FanMotor'] = P
    B = []
    for i in range(4):
        a = i * 90
        bl = [box(0.12, 0.66, -0.065, 0.065, -0.008, 0.0, M['wood_honey'], bevel=0.003),
              box(0.06, 0.16, -0.02, 0.02, -0.004, 0.012, M['iron'])]
        rotz(bl, a)
        for o in bl:
            o.matrix_world = Matrix.Rotation(math.radians(8), 4, (Matrix.Rotation(math.radians(a), 4, 'Z') @ Vector((1, 0, 0)))) @ o.matrix_world
        B += bl
    B += [cyl(0, 0, 0.0, 0.10, 0.03, M['iron'], verts=18)]
    d['BB_FanBlades'] = B


def beer_crate(d, name, mat, bottles=True, missing=0):
    """Engradado plástico de 24 garrafas de 600 ml (0,49 x 0,33 x 0,30), alças vazadas, divisórias; garrafas âmbar."""
    P = []
    L, W, H = 0.49, 0.33, 0.30
    t = 0.012
    P += [box(-L / 2, L / 2, -W / 2, W / 2, 0.0, 0.015, mat)]
    for sy in (-1, 1):
        P += [box(-L / 2, L / 2, sy * W / 2 - (t if sy > 0 else 0), sy * W / 2 + (0 if sy > 0 else t), 0.0, H, mat, bevel=0.003)]
        P += [box(-0.08, 0.08, sy * (W / 2 + 0.001), sy * (W / 2 + 0.002), H - 0.08, H - 0.045, M['iron'])]       # alça vazada
        for i in range(5):                                                                                          # nervuras
            x = -L / 2 + 0.05 + i * 0.0975
            P += [box(x - 0.006, x + 0.006, sy * (W / 2 + 0.0), sy * (W / 2 + 0.008), 0.02, H - 0.10, mat)]
    for sx in (-1, 1):
        P += [box(sx * L / 2 - (t if sx > 0 else 0), sx * L / 2 + (0 if sx > 0 else t), -W / 2, W / 2, 0.0, H, mat, bevel=0.003)]
        P += [box(sx * (L / 2 + 0.001), sx * (L / 2 + 0.002), -0.07, 0.07, H - 0.08, H - 0.045, M['iron'])]
    for i in range(1, 6):
        x = -L / 2 + i * L / 6
        P += [box(x - 0.003, x + 0.003, -W / 2, W / 2, 0.015, 0.16, mat)]
    for j in range(1, 4):
        y = -W / 2 + j * W / 4
        P += [box(-L / 2, L / 2, y - 0.003, y + 0.003, 0.015, 0.16, mat)]
    if bottles:
        k = 0
        for i in range(6):
            for j in range(4):
                k += 1
                if isinstance(missing, (list, tuple)) and k in missing:
                    continue
                P += beer600(-L / 2 + (i + 0.5) * L / 6, -W / 2 + (j + 0.5) * W / 4, 0.015, label=(k % 3 != 0), cap=(k % 4 != 0))
    d[name] = P


def chopp_keg(d):
    """Barril de chope inox 50 L (Ø 0,40 x 0,60) com aros, alças vazadas e válvula extratora."""
    P = []
    P += [lathe([(0.17, 0.0), (0.195, 0.02), (0.20, 0.06), (0.20, 0.54), (0.195, 0.58), (0.17, 0.60)], M['inox'], verts=28)]
    for z in (0.10, 0.50):
        P += [torus(0, 0, z, 0.203, 0.008, M['inox'], seg=28, mseg=6)]
    P += [lathe([(0.17, 0.60), (0.18, 0.62), (0.18, 0.66), (0.17, 0.67)], M['inox'], verts=28, cap_bottom=False, cap_top=False)]
    P += [cyl(0, 0, 0.62, 0.035, 0.05, M['chrome'], verts=14)]
    P += [box(-0.05, 0.05, -0.04, 0.04, 0.64, 0.70, M['plastic_black'], bevel=0.008)]
    P += [tube((0.05, 0, 0.67), (0.12, 0, 0.71), 0.008, M['plastic_black'], verts=6)]
    d['BB_ChoppKeg'] = P


def wc_door(d):
    """Porta do banheiro (folha 0,80 x 2,10 + batente), madeira pintada de verde descascando, maçaneta,
    'BANHEIRO' e 'INTERDITADO' pintados à mão, gastos. Fundo em +Y = face da parede."""
    P = []
    W, H = 0.80, 2.10
    P += [box(-W / 2 - 0.07, -W / 2, -0.02, 0.03, 0.0, H + 0.07, M['wood_dark'], bevel=0.004)]
    P += [box(W / 2, W / 2 + 0.07, -0.02, 0.03, 0.0, H + 0.07, M['wood_dark'], bevel=0.004)]
    P += [box(-W / 2 - 0.07, W / 2 + 0.07, -0.02, 0.03, H, H + 0.07, M['wood_dark'], bevel=0.004)]
    P += [box(-W / 2 + 0.003, W / 2 - 0.003, -0.005, 0.03, 0.005, H - 0.003, M['wood_green'], bevel=0.003)]
    for (z0, z1) in ((0.12, 0.95), (1.10, 1.95)):                    # almofadas
        P += [box(-W / 2 + 0.10, W / 2 - 0.10, -0.012, -0.005, z0, z1, M['wood_green'], bevel=0.004)]
    P += [cyl(W / 2 - 0.08, -0.025, 1.02, 0.03, 0.006, M['alu'], axis='Y', verts=14)]
    P += [tube((W / 2 - 0.08, -0.03, 1.02), (W / 2 - 0.08, -0.07, 1.02), 0.008, M['alu'], verts=8)]
    P += [tube((W / 2 - 0.08, -0.07, 1.02), (W / 2 - 0.20, -0.07, 1.02), 0.009, M['alu'], verts=8)]
    P.append(painted("BANHEIRO", 0, 1.62, 0.50, 0.11, M['ink_white'], y=-0.0125, erode=0.42))
    P += [box(-0.22, 0.22, -0.0135, -0.0125, 1.25, 1.45, M['paper'])]                                   # folha colada
    P.append(painted("INTERDITADO", 0, 1.35, 0.38, 0.07, M['ink_red'], y=-0.0138, font=CHALK, erode=0.22))
    d['BB_WCDoor'] = P


def pendant_lamp(d, name, lit=True):
    """Pendente de boteco: fio de 1,2 m, soquete e cúpula de alumínio Ø 0,30 com lâmpada incandescente.
    Origem no teto (o fio desce em -Z)."""
    P = []
    P += [cyl(0, 0, -0.015, 0.045, 0.03, M['alu'], verts=14)]
    P += [cyl(0, 0, -0.62, 0.004, 1.20, M['plastic_black'], verts=6)]
    P += [cyl(0, 0, -1.25, 0.02, 0.06, M['plastic_black'], verts=10)]
    P += [lathe([(0.025, -1.23), (0.06, -1.25), (0.15, -1.38), (0.155, -1.39)], M['alu'], verts=22, double=True)]
    P += [sphere(0, 0, -1.32, 0.03, M['bulb'] if lit else M['bulb_off'], seg=12, rings=8, sz=1.3)]
    d[name] = P


def wall_fan(d):
    """Ventilador de parede oscilante Ø 0,50: suporte, motor, grade de arame e 3 pás. Fundo em +Y."""
    P = []
    P += [box(-0.08, 0.08, 0.30, 0.32, -0.10, 0.10, M['plastic_beige'], bevel=0.01)]
    P += [tube((0, 0.30, 0), (0, 0.20, -0.08), 0.015, M['plastic_beige'], verts=8)]
    P += [lathe([(0.0, 0.0), (0.07, 0.0), (0.08, 0.06), (0.07, 0.14), (0.0, 0.15)], M['plastic_beige'], verts=16)]
    for o in P[-1:]:
        o.matrix_world = Matrix.Translation((0, 0.20, -0.08)) @ Matrix.Rotation(math.radians(90), 4, 'X') @ o.matrix_world
    fy = 0.02
    for r in (0.25, 0.18, 0.11):
        P += [torus(0, fy, -0.08, r, 0.0035, M['chrome'], seg=32, mseg=5, rot=(math.pi / 2, 0, 0))]
    for i in range(16):
        a = 2 * math.pi * i / 16
        P += [tube((0.04 * math.cos(a), fy - 0.01, -0.08 + 0.04 * math.sin(a)), (0.25 * math.cos(a), fy, -0.08 + 0.25 * math.sin(a)), 0.002, M['chrome'], verts=4)]
    for i in range(3):
        bl = [box(0.03, 0.21, 0.035, 0.045, -0.05, 0.05, M['plastic_beige'], bevel=0.004)]
        xform(bl, Matrix.Translation((0, 0, -0.08)) @ Matrix.Rotation(i * 2 * math.pi / 3, 4, 'Y'))
        P += bl
    P += [cyl(0, 0.04, -0.08, 0.04, 0.03, M['plastic_beige'], axis='Y', verts=14)]
    d['BB_WallFan'] = P


def drink_ledge(d):
    """Aparador de parede para quem assiste a sinuca: tábua 1,8 x 0,26 a 1,05 m em mãos-francesas de ferro. Fundo +Y."""
    P = []
    P += [box(-0.90, 0.90, -0.13, 0.13, 1.02, 1.06, M['wood_dark'], bevel=0.006)]
    for x in (-0.70, 0.0, 0.70):
        P += [box(x - 0.012, x + 0.012, 0.11, 0.13, 0.70, 1.02, M['iron'])]
        P += [tube((x, 0.12, 0.74), (x, -0.08, 1.015), 0.008, M['iron'], verts=6)]
    d['BB_DrinkLedge'] = P


# ================================================================== PACK SMALL — miúdos
def cash_register(d):
    """Caixa registradora mecânica antiga ~0,40 x 0,42 x 0,34: teclado de colunas, visor de bandeirinhas, gaveta, manivela."""
    P = []
    P += [box(-0.20, 0.20, -0.21, 0.21, 0.0, 0.10, M['plastic_beige'], bevel=0.008)]                  # gaveta
    P += [box(-0.06, 0.06, -0.215, -0.21, 0.04, 0.06, M['chrome'])]
    P += [box(-0.19, 0.19, -0.12, 0.20, 0.10, 0.30, M['alu'], bevel=0.02)]
    P += [box(-0.19, 0.19, -0.20, -0.04, 0.10, 0.20, M['alu'], bevel=0.015)]
    for o in P[-1:]:
        o.matrix_world = Matrix.Translation((0, -0.12, 0.10)) @ Matrix.Rotation(math.radians(-18), 4, 'X') @ Matrix.Translation((0, 0.12, -0.10)) @ o.matrix_world
    for c in range(6):
        for r in range(5):
            x = -0.15 + c * 0.05
            y = -0.17 + r * 0.025
            z = 0.205 + r * 0.008
            P += [cyl(x, y, z, 0.011, 0.012, M['plastic_black'] if c < 5 else M['label_red'], verts=8)]
    P += [box(-0.12, 0.12, 0.04, 0.12, 0.30, 0.40, M['alu'], bevel=0.01)]                              # visor
    for i, x in enumerate((-0.08, -0.03, 0.02, 0.07)):
        P += [box(x - 0.018, x + 0.018, 0.035, 0.04, 0.33, 0.38, M['label_white'])]
    P += [cyl(0.205, 0.05, 0.20, 0.03, 0.02, M['chrome'], axis='X', verts=12)]                       # manivela
    P += [tube((0.215, 0.05, 0.20), (0.215, 0.05, 0.12), 0.006, M['chrome'], verts=6)]
    P += [box(-0.12, 0.05, -0.10, 0.09, 0.30, 0.302, M['paper'])]                                    # nota fiscal presa
    d['BS_CashRegister'] = P


def snack_display(d):
    """Estufa de salgados 0,70 x 0,42 x 0,46: armação inox, vidro fumê, 2 bandejas com coxinhas e pastéis, lâmpada quente."""
    P = []
    W, D, H = 0.70, 0.42, 0.46
    P += [box(-W / 2, W / 2, -D / 2, D / 2, 0.0, 0.06, M['inox'], bevel=0.006)]
    P += [box(-W / 2, W / 2, -D / 2, D / 2, H - 0.03, H, M['inox'], bevel=0.006)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            P += [box(sx * W / 2 - 0.015 * (sx > 0), sx * W / 2 + 0.015 * (sx < 0), sy * D / 2 - 0.015 * (sy > 0), sy * D / 2 + 0.015 * (sy < 0), 0.06, H - 0.03, M['inox'])]
    # vidro só no fundo (do lado do balconista): o vidro assado sai opaco e esconderia os salgados
    P += [box(-W / 2 + 0.015, W / 2 - 0.015, D / 2 - 0.004, D / 2 + 0.002, 0.06, H - 0.03, M['glass_smoke'])]
    P += [cyl(0, 0, H - 0.04, 0.012, W - 0.1, M['bulb'], axis='X', verts=8)]
    for k, z in enumerate((0.07, 0.24)):
        P += [box(-W / 2 + 0.03, W / 2 - 0.03, -D / 2 + 0.03, D / 2 - 0.03, z, z + 0.008, M['inox'])]
        n = 0
        for i in range(6):
            for j in range(3):
                n += 1
                if (n + k) % 4 == 0:
                    continue
                x = -0.26 + i * 0.105 + random.uniform(-0.01, 0.01)
                y = -0.12 + j * 0.12 + random.uniform(-0.01, 0.01)
                if k == 0:     # coxinhas (gota)
                    P += [lathe([(0.0, 0.0), (0.03, 0.006), (0.034, 0.02), (0.022, 0.045), (0.006, 0.062), (0.0, 0.064)], M['food_fried'], x, y, z + 0.008, verts=10)]
                else:          # pastéis / risoles
                    p = sphere(x, y, z + 0.025, 0.045, M['food_pale'], seg=10, rings=6, sz=0.35)
                    p.scale = (1.0, 0.6, 1.0)
                    P += [p]
    d['BS_SnackDisplay'] = P


def chopp_tap(d):
    """Chopeira de balcão: torre cromada com bica e manopla preta, bandeja de pingos com grade."""
    P = []
    P += [box(-0.12, 0.12, -0.08, 0.08, 0.0, 0.02, M['inox'], bevel=0.004)]
    for i in range(9):
        x = -0.10 + i * 0.025
        P += [box(x - 0.004, x + 0.004, -0.07, 0.07, 0.02, 0.024, M['inox'])]
    P += [cyl(0, 0.12, 0.03, 0.05, 0.06, M['chrome'], verts=16)]
    P += [cyl(0, 0.12, 0.25, 0.035, 0.40, M['chrome'], verts=16)]
    P += [sphere(0, 0.12, 0.45, 0.045, M['chrome'], seg=16, rings=8)]
    P += [tube((0, 0.12, 0.38), (0, 0.04, 0.38), 0.012, M['chrome'], verts=10)]
    P += [tube((0, 0.04, 0.38), (0, 0.0, 0.33), 0.010, M['chrome'], verts=10)]
    P += [tube((0, 0.06, 0.40), (0, 0.06, 0.52), 0.012, M['plastic_black'], verts=10)]
    d['BS_ChoppTap'] = P


def glass_rack(d):
    """Escorredor inox com 8 copos americanos de boca para baixo."""
    P = []
    P += [box(-0.22, 0.22, -0.14, 0.14, 0.0, 0.015, M['inox'], bevel=0.003)]
    for i in range(10):
        x = -0.20 + i * 0.044
        P += [box(x - 0.003, x + 0.003, -0.13, 0.13, 0.015, 0.025, M['inox'])]
    for i in range(4):
        for j in range(2):
            if (i, j) == (3, 1):
                continue
            g = copo_americano(0, 0, 0)
            xform(g, Matrix.Translation((-0.15 + i * 0.10, -0.06 + j * 0.12, 0.115)) @ Matrix.Rotation(math.pi, 4, 'X'))
            P += g
    d['BS_GlassRack'] = P


def table_set(d):
    """Kit de mesa: porta-guardanapo inox com guardanapos, paliteiro e cinzeiro de alumínio com 3 bitucas."""
    P = []
    P += [box(-0.06, 0.06, -0.035, 0.035, 0.0, 0.006, M['inox'])]
    for sy in (-1, 1):
        P += [box(-0.06, 0.06, sy * 0.035 - 0.002, sy * 0.035 + 0.002, 0.0, 0.08, M['inox'])]
    for i in range(10):
        P += [box(-0.055, 0.055, -0.03 + i * 0.006, -0.027 + i * 0.006, 0.006, 0.075 + random.uniform(-0.004, 0.006), M['paper'])]
    P += [cyl(0.11, 0.0, 0.03, 0.016, 0.06, M['glass_clear'], verts=10)]
    for i in range(7):
        a = i * 0.9
        P += [cyl(0.11 + 0.008 * math.cos(a), 0.008 * math.sin(a), 0.07, 0.0012, 0.065, M['wood_honey'], verts=4)]
    P += [lathe([(0.0, 0.0), (0.050, 0.0), (0.058, 0.02), (0.050, 0.022), (0.044, 0.006), (0.0, 0.006)], M['alu'], -0.15, 0.0, 0.0, verts=18)]
    for i in range(3):
        a = i * 2.1
        P += [tube((-0.15 + 0.02 * math.cos(a), 0.02 * math.sin(a), 0.010), (-0.15 + 0.045 * math.cos(a + 0.3), 0.045 * math.sin(a + 0.3), 0.020), 0.0042, M['butt'], verts=6)]
    P += [cyl(-0.15, 0, 0.0075, 0.03, 0.003, M['ash'], verts=10)]
    d['BS_TableSet'] = P


def pool_balls(d):
    """Sinuca brasileira: 7 bolas coloridas + branca espalhadas no pano (Ø 52 mm). Origem = centro do pano, z = 0 é o feltro."""
    P = []
    pos = [(0.62, 0.10), (-0.35, -0.28), (0.20, 0.33), (-0.70, 0.15), (0.85, -0.38), (-0.05, -0.05), (0.40, -0.20), (-0.95, -0.40)]
    for i, (x, y) in enumerate(pos):
        P += [sphere(x, y, 0.026, 0.026, M['ball_cols'][i], seg=16, rings=10)]
    d['BS_PoolBalls'] = P


def cue_on_table(d):
    """Taco largado (1,45 m) e giz azul — vai em cima da mesa de sinuca."""
    P = [tube((-0.70, 0, 0.017), (0.75, 0, 0.012), 0.0065, M['wood_honey'], verts=10),
         tube((-0.70, 0, 0.017), (-0.25, 0, 0.0155), 0.0145, M['wood_dark'], verts=10),
         cyl(0.755, 0, 0.012, 0.006, 0.012, M['label_cream'], axis='X', verts=8),
         cbox(0.30, 0.20, 0.011, 0.022, 0.022, 0.022, M['chalkcube'])]
    d['BS_CueOnTable'] = P


def price_board(d):
    """Quadro-negro de preços 1,10 x 0,72 com moldura de madeira, escrito a giz (gasto, meio apagado). Fundo +Y."""
    P = []
    W, H = 1.10, 0.72
    P += [box(-W / 2, W / 2, -0.005, 0.02, 0.0, H, M['chalkboard'])]
    for (x0, x1, z0, z1) in ((-W / 2 - 0.04, W / 2 + 0.04, -0.04, 0.0), (-W / 2 - 0.04, W / 2 + 0.04, H, H + 0.04),
                             (-W / 2 - 0.04, -W / 2, 0.0, H), (W / 2, W / 2 + 0.04, 0.0, H)):
        P += [box(x0, x1, -0.02, 0.02, z0, z1, M['wood_honey'], bevel=0.004)]
    P.append(painted("PREÇOS", 0, H - 0.09, 0.40, 0.09, M['chalk'], y=-0.0062, font=CHALK, erode=0.20))
    rows = [("CERVEJA 600", "12,00"), ("PINGA DOSE", "4,00"), ("REFRIGERANTE", "6,00"), ("SALGADO", "7,00"), ("PORÇÃO FRITAS", "25,00")]
    for i, (a, b) in enumerate(rows):
        z = H - 0.20 - i * 0.10
        P.append(painted(a, -0.18, z, 0.55, 0.06, M['chalk'], y=-0.0062, font=CHALK, erode=0.24))
        P.append(painted(b, 0.36, z, 0.20, 0.06, M['chalk'], y=-0.0062, font=CHALK, erode=0.24))
    P += [box(-W / 2 + 0.05, -W / 2 + 0.17, -0.03, 0.0, -0.035, -0.015, M['chalk'])]                  # toco de giz
    d['BS_PriceBoard'] = P


def plaque(d, name, text, w, h, film, ink, font=BAHN, erode=0.40):
    P = [box(-w / 2, w / 2, -0.004, 0.0, 0.0, h, film, bevel=0.002)]
    for sx in (-1, 1):
        for sz in (0.12, 0.88):
            P += [cyl(sx * (w / 2 - 0.02), -0.0045, h * sz, 0.005, 0.003, M['alu'], axis='Y', verts=8)]
    P.append(painted(text, 0, h / 2, w * 0.86, h * 0.74, ink, y=-0.0047, font=font, erode=erode))
    d[name] = P


def wall_clock(d):
    """Relógio de parede Ø 0,32 parado em 3h17. Fundo +Y."""
    P = []
    P += [lathe([(0.0, 0.0), (0.16, 0.0), (0.165, 0.01), (0.16, 0.045), (0.0, 0.045)], M['plastic_black'], verts=32)]
    for o in P:
        o.matrix_world = Matrix.Rotation(math.radians(90), 4, 'X') @ o.matrix_world
    P += [cyl(0, -0.046, 0, 0.145, 0.002, M['label_white'], axis='Y', verts=32)]
    for i in range(12):
        a = math.radians(i * 30)
        P += [cbox(0.125 * math.sin(a), -0.048, 0.125 * math.cos(a), 0.008, 0.002, 0.022 if i % 3 == 0 else 0.012, M['ink_black'])]
        P[-1].matrix_world = Matrix.Translation((0.125 * math.sin(a), -0.048, 0.125 * math.cos(a))) @ Matrix.Rotation(-a, 4, 'Y') @ Matrix.Translation((-0.125 * math.sin(a), 0.048, -0.125 * math.cos(a))) @ P[-1].matrix_world
    for (ang, ln, wd) in ((math.radians(98.5), 0.07, 0.008), (math.radians(102), 0.11, 0.005)):
        h = cbox(0, -0.050, ln / 2, wd, 0.002, ln, M['ink_black'])
        h.matrix_world = Matrix.Rotation(ang, 4, 'Y') @ h.matrix_world
        P += [h]
    P += [cyl(0, -0.051, 0, 0.012, 0.003, M['ink_black'], axis='Y', verts=10)]
    P += [cyl(0, -0.0, 0, 0.165, 0.004, M['glass_clear'], axis='Y', verts=32)]
    P[-1].location.y -= 0.052
    move(P, (0, 0.045, 0.17))
    d['BS_WallClock'] = P


def calendar(d):
    """Folhinha de parede (0,30 x 0,48): ilustração desbotada em cima e grade de DEZEMBRO embaixo. Fundo +Y."""
    P = []
    P += [box(-0.15, 0.15, -0.002, 0.0, 0.0, 0.48, M['paper'])]
    P += [box(-0.13, 0.13, -0.0025, -0.002, 0.24, 0.46, M['label_blue'])]
    P += [box(-0.13, 0.13, -0.003, -0.0025, 0.24, 0.31, M['crate_green'])]
    P.append(painted("DEZEMBRO", 0, 0.215, 0.20, 0.03, M['ink_red'], y=-0.0026, erode=0.25))
    for r in range(5):
        for c in range(7):
            if random.random() < 0.85:
                P += [cbox(-0.12 + c * 0.04, -0.0026, 0.18 - r * 0.033, 0.018, 0.0005, 0.014, M['ink_black'])]
    P += [cyl(0, -0.004, 0.475, 0.004, 0.008, M['alu'], axis='Y', verts=6)]
    d['BS_Calendar'] = P


def cigarette_rack(d):
    """Expositor de cigarros de parede (0,62 x 0,52), acrílico e 4 fileiras de maços coloridos genéricos. Fundo +Y."""
    P = []
    W, H = 0.62, 0.52
    P += [box(-W / 2, W / 2, 0.0, 0.02, 0.0, H, M['plastic_black'])]
    for k in range(4):
        z = 0.03 + k * 0.125
        P += [box(-W / 2, W / 2, -0.07, 0.02, z, z + 0.008, M['plastic_black'])]
        P += [box(-W / 2, W / 2, -0.072, -0.068, z, z + 0.035, M['glass_smoke'])]
        x = -W / 2 + 0.035
        while x < W / 2 - 0.03:
            if random.random() < 0.85:
                m = random.choice(M['pack_cols'])
                P += [box(x - 0.026, x + 0.026, -0.055, -0.035, z + 0.008, z + 0.095, m)]
                P += [box(x - 0.026, x + 0.026, -0.0555, -0.055, z + 0.075, z + 0.095, M['label_white'])]
            x += 0.058
    d['BS_CigaretteRack'] = P


def bottle_caps(d):
    """Tampinhas de garrafa espalhadas no chão (mancha ~1,4 x 0,9 m)."""
    P = []
    for i in range(34):
        r = random.random() ** 0.6
        a = random.uniform(0, 2 * math.pi)
        x, y = 0.70 * r * math.cos(a), 0.45 * r * math.sin(a)
        c = cyl(x, y, 0.003, 0.0145, 0.006, random.choice([M['cap_gold'], M['cap_gold'], M['cap_red']]), verts=10)
        if random.random() < 0.4:
            c.matrix_world = Matrix.Translation((x, y, 0.006)) @ Matrix.Rotation(math.radians(80), 4, 'X') @ Matrix.Translation((-x, -y, -0.003)) @ c.matrix_world
        P += [c]
    d['BS_BottleCaps'] = P


def broken_bottle(d):
    """Garrafa de 600 quebrada: gargalo com caco, fundo e estilhaços âmbar + poça de cerveja."""
    P = []
    neck = lathe([(0.034, 0.13), (0.034, 0.165), (0.030, 0.19), (0.020, 0.215), (0.0145, 0.24), (0.0135, 0.272), (0.015, 0.28)], M['glass_amber'], verts=14, cap_bottom=False)
    neck.matrix_world = Matrix.Translation((0.10, 0.05, 0.033)) @ Matrix.Rotation(math.radians(90), 4, 'Y') @ Matrix.Translation((0, 0, -0.20)) @ neck.matrix_world
    P += [neck]
    P += [lathe([(0.030, 0.0), (0.037, 0.004), (0.038, 0.012), (0.038, 0.035)], M['glass_amber'], -0.18, -0.06, 0.0, verts=14, cap_top=False)]
    for i in range(18):
        x, y = random.uniform(-0.35, 0.35), random.uniform(-0.25, 0.25)
        s = random.uniform(0.008, 0.025)
        c = cbox(x, y, 0.002, s, s * random.uniform(0.5, 1.0), 0.003, M['glass_amber'])
        c.matrix_world = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(random.uniform(0, 3), 4, 'Z') @ Matrix.Translation((-x, -y, 0)) @ c.matrix_world
        P += [c]
    puddle = cyl(0.0, 0.0, 0.0008, 0.26, 0.0016, M['beer'], verts=20)
    puddle.scale = (1.0, 0.62, 1.0)
    P += [puddle]
    d['BS_BrokenBottle'] = P


def floor_mat(d):
    """Tapete de borracha vazado atrás do balcão (1,8 x 0,6)."""
    P = [box(-0.90, 0.90, -0.30, 0.30, 0.0, 0.012, M['rubber'], bevel=0.004)]
    for i in range(17):
        x = -0.80 + i * 0.10
        P += [box(x - 0.018, x + 0.018, -0.25, 0.25, 0.012, 0.016, M['rubber'])]
    d['BS_FloorMat'] = P


def ice_bucket(d):
    """Balde de gelo de alumínio com 2 garrafas de 600 mergulhadas."""
    P = [lathe([(0.0, 0.0), (0.10, 0.0), (0.12, 0.22), (0.125, 0.225), (0.0, 0.215)], M['alu'], verts=22)]
    P += [cyl(0, 0, 0.19, 0.112, 0.01, M['ice'], verts=20)]
    for (x, y, a) in ((-0.03, 0.02, 9), (0.04, -0.02, -12)):
        b = beer600(0, 0, 0)
        xform(b, Matrix.Translation((x, y, 0.03)) @ Matrix.Rotation(math.radians(a), 4, 'Y'))
        P += b
    for sx in (-1, 1):
        P += [torus(sx * 0.125, 0, 0.20, 0.025, 0.004, M['alu'], seg=10, mseg=4, rot=(math.pi / 2, 0, 0))]
    d['BS_IceBucket'] = P


def pennants(d):
    """3 flâmulas de feltro de time de várzea penduradas num prego. Fundo +Y."""
    P = []
    texts = ["E.C. VILA", "VÁRZEA\n1998", "UNIÃO"]
    for i in range(3):
        x0 = -0.40 + i * 0.40
        m = M['pennant_cols'][i]
        me = bpy.data.meshes.new("pen")
        bm = bmesh.new()
        v = [bm.verts.new(p) for p in ((x0 - 0.15, -0.003, 0.0), (x0 + 0.15, -0.003, 0.0), (x0, -0.003, -0.55))]
        bm.faces.new(v)
        v2 = [bm.verts.new(p) for p in ((x0 - 0.15, 0.0, 0.0), (x0, 0.0, -0.55), (x0 + 0.15, 0.0, 0.0))]
        bm.faces.new(v2)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new("pen", me)
        bpy.context.collection.objects.link(ob)
        P += [K._finish(ob, m)]
        P += [cyl(x0, -0.003, 0.012, 0.005, 0.32, M['wood_honey'], axis='X', verts=6)]
        P.append(painted(texts[i], x0, -0.14, 0.18, 0.10, M['ink_white'], y=-0.0036, erode=0.30))
    move(P, (0, 0, 0.56))
    d['BS_Pennants'] = P


def build_big(d):
    counter(d); backbar_cabinet(d); backbar_shelf(d); chest_freezer(d); pool_table(d); pool_lamp(d); cue_rack(d)
    bar_stool(d); metal_table(d); metal_chair(d); slot_machine(d); ceiling_fan(d)
    beer_crate(d, "BB_CrateRedFull", M['crate_red'], True, [3, 11, 17])
    beer_crate(d, "BB_CrateYellowFull", M['crate_yellow'], True, [5, 6, 20, 21, 22])
    beer_crate(d, "BB_CrateGreenEmpty", M['crate_green'], False)
    chopp_keg(d); wc_door(d); pendant_lamp(d, "BB_PendantLit", True); pendant_lamp(d, "BB_PendantDead", False)
    wall_fan(d); drink_ledge(d)


def build_small(d):
    bottle_row(d, "BS_BottleRowA", 1.10, ['cachaca', 'cachaca', 'conhaque', 'vodka', 'bitter'], 11)
    bottle_row(d, "BS_BottleRowB", 1.10, ['whisky', 'vodka', 'vermute', 'cachaca', 'conhaque'], 12)
    bottle_row(d, "BS_BottleRowC", 1.10, ['cachaca', 'beer', 'vermute', 'bitter', 'whisky'], 13)
    random.seed(99)
    d['BS_Beer600'] = beer600(0, 0, 0)
    d['BS_Beer600Empty'] = beer600(0, 0, 0, cap=False)
    d['BS_CopoEmpty'] = copo_americano(0, 0, 0, 0.0)
    d['BS_CopoHalf'] = copo_americano(0, 0, 0, 0.45)
    d['BS_CopoFull'] = copo_americano(0, 0, 0, 0.85)
    cash_register(d); snack_display(d); chopp_tap(d); glass_rack(d); table_set(d); pool_balls(d); cue_on_table(d)
    price_board(d)
    plaque(d, "BS_SignFiado", "FIADO\nSÓ AMANHÃ", 0.42, 0.24, M['label_yellow'], M['ink_black'])
    plaque(d, "BS_SignMenores", "PROIBIDA A VENDA DE\nBEBIDAS ALCOÓLICAS\nA MENORES DE 18 ANOS", 0.40, 0.28, M['label_white'], M['ink_red'], erode=0.26)
    plaque(d, "BS_SignSinuca", "SINUCA\nFICHA R$ 2,00\nNÃO SENTE NA MESA", 0.44, 0.32, M['label_white'], M['ink_black'], erode=0.28)
    wall_clock(d); calendar(d); cigarette_rack(d); bottle_caps(d); broken_bottle(d); floor_mat(d); ice_bucket(d); pennants(d)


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
(build_big if PACK == "big" else build_small)(d)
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
K.bake_all(objs, TEX_DIR, size=int(os.environ.get("BAKE_SIZE", 4096 if PACK == "big" else 2048)))
name = "Act7BarFurniture" if PACK == "big" else "Act7BarSmall"
K.collapse_materials(objs, name=name)
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"ACT7 BAR {PACK.upper()} OK: {len(objs)} meshes -> {OUT_FBX}", [(o.name, len(o.data.polygons)) for o in objs])
