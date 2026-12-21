"""ATO 7 — PERIFERIA, PUZZLES & DELEGACIA 4º DP (2026-12-08): ativos heróis e arquitetura brasileira real
modelados por script em Blender e assados em Cycles PBR 2048x2048 via realistic_kit.py.

Grupos:
  props : Act7_BreakerPanel, Act7_BreakerLever, Act7_Crowbar, Act7_GatePowerBox, Act7_GateKeypad,
          Act7_SlidingGate, Act7_GateMotor, Act7_BarShutter, Act7_ShutterHood,
          Act7_ResidentWindow, Act7_ResidentCurtain, Act7_BarNeonSign, Act7_OficinaSign, Act7_DepotGantrySign
  arch  : PeriferiaSobrado_A, PeriferiaSobrado_B, PeriferiaCasa_C, Act7_PrecinctFacade

Convenção (idêntica a build_highway.py / build_condo_detail.py):
  - Frente para -Y do Blender (= +Z no Unity).
  - Peças de chão: origem no centro da BASE (z = 0).
  - Peças de parede: face de trás em y = 0, saindo para -Y (= +Z no Unity).

Uso:
  blender --background --python Blender/build_act7_assets.py -- <closeprops|largeprops|arch|precinct> <saida.fbx> <pasta_texturas>
"""
import bpy, bmesh, sys, math, os, random
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
GROUP, OUT_FBX, TEX_DIR = argv[0], argv[1], argv[2]
random.seed(707)
K.reset_scene()


def lin(c):
    return tuple(x ** 2.2 for x in c)


def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)


def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0, seg=2):
    return box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat, bevel=bevel, seg=seg)


def cyl(x, y, z, r, d, mat, axis='Z', verts=20, bevel=0.0):
    return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts, bevel=bevel)


FRONT = (math.pi / 2, 0, 0)
FLAT = (0, 0, 0)


def text(s, x, y, z, size, mat, align='CENTER', rot=FRONT, extrude=0.002):
    bpy.ops.object.text_add(location=(x, y, z), rotation=rot)
    ob = bpy.context.active_object
    ob.data.body = s
    ob.data.size = size
    ob.data.extrude = extrude
    ob.data.resolution_u = 3
    ob.data.align_x = align
    ob.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    return K._finish(bpy.context.active_object, mat)


def rename(o, n):
    o.name = n
    o.data.name = n
    return o


def finish_group(d):
    out = []
    for k, v in d.items():
        o = K.join(v, k) if len(v) > 1 else rename(v[0], k)
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        out.append(o)
    return out


def xform(parts, M):
    for o in parts:
        o.matrix_world = M @ o.matrix_world
    return parts


def rot(parts, angle, axis='Z', pivot=(0, 0, 0)):
    return xform(parts, Matrix.Translation(Vector(pivot)) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-Vector(pivot)))


def move(parts, d):
    return xform(parts, Matrix.Translation(Vector(d)))


def beam(a, b, t, mat):
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    if L < 1e-4:
        return cbox(a.x, a.y, a.z, t, t, t, mat)
    o = cbox(0, 0, L / 2, t, t, L, mat)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    return o


def tube(a, b, r, mat, verts=12):
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    if L < 1e-4:
        return cyl(a.x, a.y, a.z, r, r, mat, verts=verts)
    o = cyl(0, 0, 0, r, L, mat, verts=verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Translation((0, 0, L / 2))
    return o


def torus(x, y, z, R, r, mat, rotation=(0, 0, 0), seg=24, minor=8):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=minor, location=(x, y, z), rotation=rotation)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)


def cone(x, y, z, r1, r2, d, mat, axis='Z', verts=16):
    rotation = {'Z': (0, 0, 0), 'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=d, location=(x, y, z), rotation=rotation)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)


def sloped_slab(cx, cy, cz, sx, sy, thickness, pitch_x, mat):
    """Laje/telhado inclinado em torno de X (pitch_x em radianos)."""
    o = cbox(0, 0, 0, sx, sy, thickness, mat, bevel=0.008)
    o.matrix_world = Matrix.Translation((cx, cy, cz)) @ Matrix.Rotation(pitch_x, 4, 'X')
    return o


def mats():
    M = {}
    # Alvenaria / reboco / concreto / telhados brasileiros
    M['brick'] = K.material("Act7Brick", lin((0.52, 0.24, 0.16)), rough=0.90, dirt=0.42, ground_dirt=0.58, streaks=0.45, color_var=0.14, bump=0.35, bump_scale=130.0)
    M['plaster_ochre'] = K.material("Act7PlasterOchre", lin((0.66, 0.56, 0.40)), rough=0.88, dirt=0.48, ground_dirt=0.62, streaks=0.52, color_var=0.12, bump=0.22, bump_scale=180.0)
    M['plaster_white'] = K.material("Act7Whitewash", lin((0.76, 0.75, 0.70)), rough=0.88, dirt=0.45, ground_dirt=0.60, streaks=0.55, color_var=0.10, bump=0.22, bump_scale=180.0)
    M['taipa'] = K.material("Act7Taipa", lin((0.56, 0.46, 0.35)), rough=0.92, dirt=0.52, ground_dirt=0.65, streaks=0.50, color_var=0.14, bump=0.30, bump_scale=150.0)
    M['concrete'] = K.material("Act7Concrete", lin((0.48, 0.48, 0.46)), rough=0.90, dirt=0.42, ground_dirt=0.55, streaks=0.48, color_var=0.10, bump=0.25, bump_scale=160.0)
    M['concrete_clean'] = K.material("Act7ConcreteInst", lin((0.62, 0.63, 0.62)), rough=0.82, dirt=0.28, ground_dirt=0.35, streaks=0.32, color_var=0.06, bump=0.16, bump_scale=200.0)
    M['granite'] = K.material("Act7Granite", lin((0.24, 0.25, 0.27)), rough=0.35, dirt=0.22, color_var=0.16, bump=0.08, bump_scale=500.0)
    M['tin'] = K.material("Act7TinRoof", lin((0.46, 0.48, 0.49)), rough=0.52, metal=0.82, dirt=0.42, rust=0.46, streaks=0.45, color_var=0.08)
    M['rooftile'] = K.material("Act7Rooftile", lin((0.54, 0.24, 0.14)), rough=0.82, dirt=0.42, streaks=0.40, color_var=0.14, bump=0.32, bump_scale=140.0)
    M['wood'] = K.material("Act7Wood", lin((0.36, 0.23, 0.13)), rough=0.72, wood=True, dirt=0.38, ground_dirt=0.42, color_var=0.14)
    M['wood_dark'] = K.material("Act7WoodDark", lin((0.20, 0.13, 0.08)), rough=0.68, wood=True, dirt=0.38, color_var=0.12)
    M['shutter_blue'] = K.material("Act7ShutterBlue", lin((0.16, 0.30, 0.44)), rough=0.68, wood=True, dirt=0.44, wear=0.32, wear_color=lin((0.35, 0.26, 0.18)), color_var=0.10)

    # Metais / elétrica / industrial
    M['iron'] = K.material("Act7Iron", lin((0.08, 0.085, 0.09)), rough=0.48, metal=0.75, dirt=0.30, rust=0.38, wear=0.28, wear_color=lin((0.32, 0.17, 0.09)))
    M['galv'] = K.material("Act7Galvanized", lin((0.58, 0.60, 0.61)), rough=0.42, metal=0.95, dirt=0.32, rust=0.24, color_var=0.06)
    M['steel_shutter'] = K.material("Act7SteelShutter", lin((0.28, 0.31, 0.33)), rough=0.54, metal=0.72, dirt=0.48, ground_dirt=0.65, rust=0.42, streaks=0.50, wear=0.25, wear_color=lin((0.46, 0.44, 0.40)))
    M['rust'] = K.material("Act7RustyIron", lin((0.30, 0.16, 0.09)), rough=0.78, metal=0.45, dirt=0.38, rust=0.82, bump=0.30, bump_scale=280.0)
    M['steel_box'] = K.material("Act7PanelGrey", lin((0.44, 0.47, 0.45)), rough=0.52, metal=0.48, dirt=0.40, rust=0.32, streaks=0.35, wear=0.25, wear_color=lin((0.26, 0.16, 0.10)))
    M['chrome'] = K.material("Act7Stainless", lin((0.78, 0.80, 0.82)), rough=0.24, metal=1.0, dirt=0.18)
    M['alu'] = K.material("Act7Aluminum", lin((0.68, 0.70, 0.72)), rough=0.34, metal=0.95, dirt=0.22)
    M['copper'] = K.material("Act7Copper", lin((0.76, 0.42, 0.22)), rough=0.32, metal=0.98, dirt=0.24)
    M['brass'] = K.material("Act7Brass", lin((0.72, 0.56, 0.26)), rough=0.35, metal=0.95, dirt=0.26)
    M['black'] = K.material("Act7BlackPlastic", lin((0.045, 0.048, 0.052)), rough=0.48, dirt=0.18)
    M['matte_plaque'] = K.material("Act7MattePlaque", lin((0.05, 0.055, 0.06)), rough=0.92, dirt=0.12)
    M['red_enamel'] = K.material("Act7RedEnamel", lin((0.64, 0.10, 0.07)), rough=0.42, metal=0.35, dirt=0.34, wear=0.45, wear_color=lin((0.52, 0.53, 0.55)))
    M['yellow'] = K.material("Act7WarnYellow", lin((0.88, 0.64, 0.08)), rough=0.48, dirt=0.34, wear=0.28)
    M['tank_blue'] = K.material("Act7TankBlue", lin((0.12, 0.30, 0.52)), rough=0.50, dirt=0.45, streaks=0.50, color_var=0.08)
    M['police_blue'] = K.material("Act7PoliceBlue", lin((0.06, 0.14, 0.32)), rough=0.44, dirt=0.20, streaks=0.22)
    M['pvc'] = K.material("Act7WhitePVC", lin((0.74, 0.73, 0.68)), rough=0.52, dirt=0.42, streaks=0.45)
    M['ink'] = K.material("Act7Ink", lin((0.04, 0.05, 0.08)), rough=0.65)
    M['stencil_light'] = K.material("Act7StencilLight", lin((0.92, 0.88, 0.74)), rough=0.65, emission=lin((0.35, 0.32, 0.22)), emission_strength=0.15)
    M['curtain'] = K.material("Act7CurtainCloth", lin((0.72, 0.52, 0.30)), rough=0.88, dirt=0.22, emission=lin((0.58, 0.34, 0.14)), emission_strength=0.48)

    # Vidros & Emissivos
    M['glass_dark'] = K.material("Act7DarkGlass", lin((0.05, 0.07, 0.09)), rough=0.10, metal=0.25)
    M['glass_warm'] = K.material("Act7WarmGlass", lin((0.92, 0.72, 0.42)), rough=0.22, emission=lin((1.0, 0.68, 0.32)), emission_strength=0.88)
    M['glass_office'] = K.material("Act7OfficeGlass", lin((0.68, 0.78, 0.88)), rough=0.18, emission=lin((0.56, 0.68, 0.82)), emission_strength=0.55)
    M['neon_red'] = K.material("Act7NeonRed", lin((0.95, 0.20, 0.14)), rough=0.25, emission=lin((1.0, 0.22, 0.12)), emission_strength=1.0)
    M['sign_glow'] = K.material("Act7SignGlow", lin((0.88, 0.94, 1.0)), rough=0.25, emission=lin((0.78, 0.88, 1.0)), emission_strength=0.95)
    M['beacon_amber'] = K.material("Act7BeaconAmber", lin((0.98, 0.62, 0.10)), rough=0.18, emission=lin((1.0, 0.56, 0.08)), emission_strength=0.95)
    M['lcd_screen'] = K.material("Act7LcdScreen", lin((0.12, 0.30, 0.18)), rough=0.20, emission=lin((0.18, 0.68, 0.34)), emission_strength=0.65)
    M['led_red'] = K.material("Act7LedRed", lin((0.95, 0.12, 0.08)), rough=0.25, emission=lin((1.0, 0.12, 0.08)), emission_strength=0.95)
    M['led_green'] = K.material("Act7LedGreen", lin((0.14, 0.92, 0.26)), rough=0.25, emission=lin((0.16, 1.0, 0.28)), emission_strength=0.95)
    M['lamp_warm'] = K.material("Act7LampWarm", lin((1.0, 0.86, 0.62)), rough=0.22, emission=lin((1.0, 0.80, 0.48)), emission_strength=0.95)
    return M


M = mats()


# ==============================================================================
# GRUPO 1A: CLOSE-UP HERO PROPS (ATLAS 2K DEDICADO — ALTA DENSIDADE DE TEXELS!)
# ==============================================================================
def build_closeprops():
    d = {}

    # 1. Act7_BreakerPanel (CAIXA REALMENTE OCA/RECUADA — 4 bordas laterais + fundo galvanizado, NUNCA tampa sólida!)
    # Origem atrás no centro-base, y=0 encosta na parede, sai para -Y (= +Z no Unity)
    bp = []
    # Parede de fundo da caixa + 4 laterais finas formando a cavidade oca real (profundidade 0.18 m)
    bp += [box(-0.48, 0.48, -0.025, 0.0, 0.0, 0.78, M['steel_box'], bevel=0.006)]          # fundo externo
    bp += [box(-0.48, -0.44, -0.18, 0.0, 0.0, 0.78, M['steel_box'], bevel=0.006)]          # lateral esq
    bp += [box(0.44, 0.48, -0.18, 0.0, 0.0, 0.78, M['steel_box'], bevel=0.006)]            # lateral dir
    bp += [box(-0.48, 0.48, -0.18, 0.0, 0.74, 0.78, M['steel_box'], bevel=0.006)]          # topo
    bp += [box(-0.48, 0.48, -0.18, 0.0, 0.0, 0.04, M['steel_box'], bevel=0.006)]           # base
    # Chapa interna galvanizada recuada + barramentos de cobre + trilho DIN visíveis dentro da caixa!
    bp += [box(-0.43, 0.43, -0.045, -0.025, 0.045, 0.735, M['galv'])]
    bp += [box(-0.39, 0.39, -0.072, -0.045, 0.34, 0.42, M['iron'], bevel=0.004)]           # trilho DIN
    bp += [box(-0.36, 0.36, -0.068, -0.045, 0.56, 0.59, M['copper']), box(-0.36, 0.36, -0.068, -0.045, 0.11, 0.14, M['copper'])]
    # 3 módulos industriais de disjuntor (x = -0.26, 0.0, +0.26) — totalmente visíveis e chanfrados!
    circuit_names = ["1: OFICINA", "2: POSTE", "3: PLACA"]
    for i, bx in enumerate((-0.26, 0.0, 0.26)):
        bp += [box(bx - 0.090, bx + 0.090, -0.155, -0.065, 0.22, 0.54, M['black'], bevel=0.008)]
        bp += [box(bx - 0.070, bx + 0.070, -0.168, -0.150, 0.28, 0.48, M['iron'], bevel=0.004)]
        # Etiqueta impressa embaixo de cada disjuntor (alta nitidez!)
        bp += [box(bx - 0.095, bx + 0.095, -0.160, -0.148, 0.145, 0.205, M['matte_plaque'])]
        bp += [text(circuit_names[i], bx, -0.164, 0.175, 0.026, M['stencil_light'])]
        # Fios coloridos saindo de cada disjuntor até os barramentos de cobre
        bp += [tube((bx - 0.032, -0.10, 0.535), (bx - 0.032, -0.06, 0.575), 0.010, M['red_enamel'], verts=8)]
        bp += [tube((bx + 0.032, -0.10, 0.535), (bx + 0.032, -0.06, 0.575), 0.010, M['black'], verts=8)]
        bp += [tube((bx, -0.10, 0.22), (bx, -0.06, 0.125), 0.010, M['yellow'], verts=8)]
        # Aro cromado do LED piloto acima de cada disjuntor
        bp += [cyl(bx, -0.09, 0.635, 0.028, 0.022, M['chrome'], axis='Y', verts=16)]
    # Porta metálica aberta a -125 graus na dobradiça esquerda (x = -0.48) — mostra etiqueta interna de manutenção!
    door = [box(-0.48, 0.48, -0.20, -0.18, 0.0, 0.78, M['steel_box'], bevel=0.006)]
    door += [box(-0.26, 0.26, -0.180, -0.172, 0.46, 0.66, M['yellow'], bevel=0.003)]
    door += [text("ATENÇÃO\nDESLIGAR EM CHUVA", 0.0, -0.168, 0.56, 0.034, M['ink'], rot=(math.pi / 2, 0, math.pi))]
    door += [box(-0.24, 0.24, -0.208, -0.200, 0.44, 0.62, M['yellow'], bevel=0.003)]
    door += [text("PERIGO\nALTA TENSÃO", 0.0, -0.212, 0.53, 0.036, M['ink'])]
    door += [box(0.39, 0.44, -0.225, -0.20, 0.34, 0.44, M['chrome'], bevel=0.004)]
    rot(door, math.radians(-128), 'Z', (-0.48, -0.18, 0.0))
    bp += door
    # Dobradiças na lateral esquerda
    for hz in (0.14, 0.64):
        bp += [cyl(-0.485, -0.18, hz, 0.014, 0.07, M['rust'], verts=10)]
    # Conduítes galvanizados com abraçadeiras saindo do topo e da base
    for cx in (-0.28, 0.28):
        bp += [cyl(cx, -0.075, 1.24, 0.024, 0.96, M['galv'], verts=14)]
        bp += [cyl(cx, -0.075, 0.79, 0.034, 0.04, M['rust'], verts=14)]
        for cz in (1.02, 1.48):
            bp += [box(cx - 0.045, cx + 0.045, -0.105, -0.01, cz - 0.015, cz + 0.015, M['iron'])]
    bp += [cyl(0.0, -0.075, -0.28, 0.028, 0.56, M['galv'], verts=14)]
    # Placa preta fosca montada claramente ACIMA do quadro (z=0.86..1.18)
    bp += [box(-0.56, 0.56, -0.125, -0.095, 0.86, 1.18, M['matte_plaque'], bevel=0.006)]
    bp += [text("QUADRO GERAL\n1: OFICINA | 2: POSTE (CHUVA) | 3: PLACA", 0.0, -0.129, 1.02, 0.044, M['stencil_light'])]
    d['Act7_BreakerPanel'] = bp

    # 2. Act7_BreakerLever (origem no pivô; frente para -Y = +Z Unity)
    lv = []
    lv += [cyl(0, 0, 0, 0.020, 0.048, M['black'], axis='X', verts=14)]
    lv += [box(-0.018, 0.018, -0.078, 0.0, -0.014, 0.014, M['iron'], bevel=0.004)]
    lv += [box(-0.048, 0.048, -0.098, -0.070, -0.022, 0.022, M['red_enamel'], bevel=0.006)]
    d['Act7_BreakerLever'] = lv

    # 3. Act7_Crowbar — pé-de-cabra forjado realista com pescoço de ganso e garra fendida (comprimento ~0.74 m)
    cb = []
    cb += [cyl(0.0, -0.01, 0.016, 0.013, 0.54, M['red_enamel'], axis='Y', verts=8)]
    cb += [box(-0.018, 0.018, 0.24, 0.34, 0.009, 0.022, M['chrome'], bevel=0.003)]
    cb += [box(-0.020, 0.020, 0.33, 0.37, 0.012, 0.018, M['chrome'], bevel=0.002)]
    arc_pts = [
        (0.0, -0.27, 0.016),
        (0.0, -0.32, 0.024),
        (0.0, -0.36, 0.048),
        (0.0, -0.37, 0.082),
        (0.0, -0.345, 0.112),
        (0.0, -0.305, 0.120),
        (0.0, -0.265, 0.105),
    ]
    for i in range(len(arc_pts) - 1):
        mat_seg = M['red_enamel'] if i < 3 else M['chrome']
        cb += [tube(arc_pts[i], arc_pts[i + 1], 0.013 - i * 0.0008, mat_seg, verts=10)]
    claw_l = box(-0.020, -0.004, -0.275, -0.225, 0.092, 0.106, M['chrome'], bevel=0.002)
    claw_r = box(0.004, 0.020, -0.275, -0.225, 0.092, 0.106, M['chrome'], bevel=0.002)
    rot([claw_l, claw_r], math.radians(-22), 'X', (0.0, -0.265, 0.102))
    cb += [claw_l, claw_r]
    d['Act7_Crowbar'] = cb

    # 4. Act7_GatePowerBox (CAIXA IP65 REALMENTE OCA/RECUADA expondo as garras de cobre do fusível!)
    pb = []
    pb += [box(-0.23, 0.23, -0.025, 0.0, -0.28, 0.28, M['steel_box'], bevel=0.006)]         # fundo
    pb += [box(-0.23, -0.20, -0.20, 0.0, -0.28, 0.28, M['steel_box'], bevel=0.005)]         # esq
    pb += [box(0.20, 0.23, -0.20, 0.0, -0.28, 0.28, M['steel_box'], bevel=0.005)]           # dir
    pb += [box(-0.23, 0.23, -0.20, 0.0, 0.25, 0.28, M['steel_box'], bevel=0.005)]           # topo
    pb += [box(-0.23, 0.23, -0.20, 0.0, -0.28, -0.25, M['steel_box'], bevel=0.005)]         # base
    pb += [box(-0.19, 0.19, -0.048, -0.025, -0.24, 0.24, M['galv'])]
    # Suporte cerâmico branco + 2 garras de cobre abertas esperando o FuseCartridge!
    pb += [box(-0.075, 0.075, -0.095, -0.048, -0.14, 0.14, M['pvc'], bevel=0.005)]
    for fz in (-0.095, 0.095):
        pb += [box(-0.036, 0.036, -0.155, -0.090, fz - 0.020, fz + 0.020, M['copper'], bevel=0.003)]
    pb += [tube((0.0, -0.08, 0.11), (0.0, -0.06, 0.22), 0.011, M['red_enamel'], verts=8)]
    pb += [tube((0.0, -0.08, -0.11), (0.0, -0.06, -0.22), 0.011, M['black'], verts=8)]
    pb += [box(-0.14, 0.14, -0.055, -0.048, 0.165, 0.225, M['matte_plaque'])]
    pb += [text("FUSÍVEL 60A", 0.0, -0.058, 0.195, 0.024, M['yellow'])]
    # Porta aberta à direita (+X) a 125°
    pdoor = [box(-0.23, 0.23, -0.22, -0.20, -0.28, 0.28, M['steel_box'], bevel=0.006)]
    pdoor += [box(-0.16, 0.16, -0.226, -0.22, 0.06, 0.21, M['yellow'], bevel=0.003)]
    pdoor += [text("FORÇA\nFUSÍVEL 60A", 0.0, -0.230, 0.135, 0.030, M['ink'])]
    rot(pdoor, math.radians(125), 'Z', (0.23, -0.20, 0.0))
    pb += pdoor
    for gx in (-0.09, 0.09):
        pb += [cyl(gx, -0.10, -0.30, 0.022, 0.045, M['brass'], verts=12)]
        pb += [cyl(gx, -0.10, -0.52, 0.016, 0.42, M['galv'], verts=12)]
    d['Act7_GatePowerBox'] = pb

    # 5. Act7_GateKeypad (teclado numérico industrial blindado com capuz de chuva e 12 teclas)
    kp = []
    kp += [box(-0.14, 0.14, -0.09, 0.0, -0.20, 0.20, M['iron'], bevel=0.010)]
    kp += [box(-0.125, 0.125, -0.098, -0.085, -0.185, 0.185, M['chrome'], bevel=0.004)]
    kp += [box(-0.152, 0.152, -0.165, 0.0, 0.195, 0.212, M['galv'], bevel=0.004)]
    kp += [box(-0.152, -0.138, -0.155, 0.0, -0.05, 0.205, M['galv'])]
    kp += [box(0.138, 0.152, -0.155, 0.0, -0.05, 0.205, M['galv'])]
    kp += [box(-0.095, 0.095, -0.102, -0.095, 0.095, 0.155, M['black'], bevel=0.003)]
    kp += [box(-0.085, 0.085, -0.104, -0.100, 0.104, 0.146, M['lcd_screen'])]
    for r in range(4):
        for c in range(3):
            kx = -0.058 + c * 0.058
            kz = 0.042 - r * 0.054
            kp += [box(kx - 0.020, kx + 0.020, -0.115, -0.096, kz - 0.019, kz + 0.019, M['alu'], bevel=0.004)]
    kp += [cyl(0.0, -0.045, -0.34, 0.016, 0.28, M['galv'], verts=12)]
    d['Act7_GateKeypad'] = kp

    # 6. Act7_GateMotor (motor elétrico industrial no chão + gaiola do giroflex)
    gm = []
    gm += [box(-0.26, 0.26, -0.22, 0.22, 0.0, 0.12, M['concrete'], bevel=0.010)]
    gm += [box(-0.21, 0.21, -0.17, 0.17, 0.12, 0.48, M['steel_box'], bevel=0.016)]
    gm += [box(-0.22, 0.22, -0.18, 0.18, 0.12, 0.20, M['yellow'], bevel=0.004)]
    for i in range(6):
        lz = 0.24 + i * 0.034
        gm += [box(-0.16, 0.16, -0.178, -0.168, lz, lz + 0.014, M['iron'])]
    gm += [cyl(0.0, -0.21, 0.26, 0.065, 0.07, M['rust'], axis='Y', verts=16)]
    gm += [cyl(0.0, 0.0, 0.56, 0.062, 0.14, M['beacon_amber'], verts=18)]
    gm += [cyl(0.0, 0.0, 0.49, 0.078, 0.026, M['black'], verts=18)]
    d['Act7_GateMotor'] = gm

    # 7. Act7_ResidentWindow & Act7_ResidentCurtain
    rw = []
    ww, wh = 1.76, 1.38
    rw += [box(-ww / 2 - 0.12, ww / 2 + 0.12, -0.24, 0.04, -wh / 2 - 0.11, -wh / 2, M['concrete'], bevel=0.010)]
    rw += [box(-ww / 2 - 0.12, ww / 2 + 0.12, -0.20, 0.04, wh / 2, wh / 2 + 0.12, M['concrete'], bevel=0.010)]
    rw += [box(-ww / 2, ww / 2, -0.15, 0.02, wh / 2 - 0.08, wh / 2, M['wood_dark'], bevel=0.006)]
    rw += [box(-ww / 2, ww / 2, -0.15, 0.02, -wh / 2, -wh / 2 + 0.08, M['wood_dark'], bevel=0.006)]
    rw += [box(-ww / 2, -ww / 2 + 0.08, -0.15, 0.02, -wh / 2, wh / 2, M['wood_dark'], bevel=0.006)]
    rw += [box(ww / 2 - 0.08, ww / 2, -0.15, 0.02, -wh / 2, wh / 2, M['wood_dark'], bevel=0.006)]
    rw += [box(-ww / 2 + 0.07, ww / 2 - 0.07, -0.04, 0.0, -wh / 2 + 0.07, wh / 2 - 0.07, M['glass_warm'])]
    rw += [box(-ww / 2 + 0.07, ww / 2 - 0.07, -0.105, -0.065, 0.02, 0.065, M['wood'], bevel=0.004)]
    for mx in (-0.28, 0.28):
        rw += [box(mx - 0.022, mx + 0.022, -0.105, -0.065, -wh / 2 + 0.07, wh / 2 - 0.07, M['wood'], bevel=0.004)]
    for i in range(9):
        gx = -ww / 2 + 0.08 + (ww - 0.16) * i / 8
        rw += [box(gx - 0.012, gx + 0.012, -0.195, -0.172, -wh / 2 + 0.02, wh / 2 - 0.02, M['iron'], bevel=0.002)]
    for hz in (-0.42, 0.0, 0.42):
        rw += [box(-ww / 2 - 0.02, ww / 2 + 0.02, -0.20, -0.168, hz - 0.014, hz + 0.014, M['iron'], bevel=0.002)]
    for i in range(6):
        ax = -ww / 2 + 0.21 + i * 0.268
        rw += [torus(ax, -0.184, wh / 2 - 0.16, 0.085, 0.009, M['iron'], rotation=(math.pi / 2, 0, 0), seg=16, minor=6)]
    for sx in (-ww / 2 - 0.02, ww / 2 + 0.02):
        for sz in (-0.42, 0.42):
            rw += [box(sx - 0.018, sx + 0.018, -0.19, 0.0, sz - 0.018, sz + 0.018, M['rust'])]
    d['Act7_ResidentWindow'] = rw

    rc = []
    for p in range(6):
        px = -0.34 + p * 0.135
        py = -0.056 if (p % 2 == 0) else -0.044
        rc += [box(px - 0.062, px + 0.062, py - 0.010, py + 0.010, -0.58, 0.58, M['curtain'], bevel=0.005)]
    d['Act7_ResidentCurtain'] = rc

    return finish_group(d)


# ==============================================================================
# GRUPO 1B: GRANDES PORTAS & LETREIROS (ATLAS 2K PRÓPRIO)
# ==============================================================================
def build_largeprops():
    d = {}

    # 1. Act7_SlidingGate (portão industrial de correr 5.2 m × 2.85 m, origem centro da base)
    sg = []
    W, H = 5.2, 2.85
    sg += [box(-W / 2, W / 2, -0.045, 0.045, 0.08, 0.18, M['iron'], bevel=0.006)]
    sg += [box(-W / 2, W / 2, -0.045, 0.045, H - 0.10, H, M['iron'], bevel=0.006)]
    sg += [box(-W / 2, W / 2, -0.038, 0.038, 1.15, 1.23, M['iron'], bevel=0.005)]
    sg += [box(-W / 2, -W / 2 + 0.10, -0.05, 0.05, 0.08, H, M['iron'], bevel=0.006)]
    sg += [box(W / 2 - 0.10, W / 2, -0.05, 0.05, 0.08, H, M['iron'], bevel=0.006)]
    sg += [box(-W / 2 + 0.10, W / 2 - 0.10, -0.014, 0.014, 0.18, 1.15, M['steel_shutter'])]
    for i in range(18):
        rx = -W / 2 + 0.24 + i * 0.275
        sg += [box(rx - 0.022, rx + 0.022, -0.024, 0.024, 0.18, 1.15, M['steel_shutter'])]
    n_bars = 34
    for i in range(n_bars):
        bx = -W / 2 + 0.18 + (W - 0.36) * i / (n_bars - 1)
        sg += [box(bx - 0.013, bx + 0.013, -0.013, 0.013, 1.23, H + 0.08, M['iron'])]
        sg += [cone(bx, 0.0, H + 0.125, 0.024, 0.0, 0.09, M['rust'], verts=4)]
    sg += [beam((-W / 2 + 0.12, 0.0, 0.20), (W / 2 - 0.12, 0.0, 1.15), 0.036, M['rust'])]
    sg += [box(-W / 2 + 0.06, W / 2 - 0.06, 0.045, 0.09, 0.24, 0.29, M['galv'])]
    for wx in (-2.05, 0.0, 2.05):
        sg += [cyl(wx, 0.0, 0.065, 0.065, 0.045, M['rust'], axis='Y', verts=16)]
    sg += [box(-0.72, 0.72, -0.034, -0.018, 0.62, 0.94, M['yellow'], bevel=0.004)]
    sg += [text("DEPÓSITO LOTE 04\nPORTÃO AUTOMÁTICO", 0.0, -0.038, 0.78, 0.072, M['ink'])]
    d['Act7_SlidingGate'] = sg

    # 2. Act7_BarShutter (porta de enrolar de aço corrugado 3.92 × 2.86 m — 24 lâminas!)
    bs = []
    sw, sh = 3.92, 2.86
    n_slats = 24
    slat_h = sh / n_slats
    for i in range(n_slats):
        z0 = i * slat_h
        z1 = z0 + slat_h - 0.005
        bs += [box(-sw / 2, sw / 2, -0.022, 0.010, z0 + 0.006, z1 - 0.006, M['steel_shutter'])]
        bs += [box(-sw / 2, sw / 2, -0.034, -0.016, z0 + 0.022, z1 - 0.022, M['steel_shutter'], bevel=0.004)]
        bs += [box(-sw / 2, sw / 2, -0.010, 0.012, z0, z0 + 0.012, M['rust'])]
    bs += [box(-sw / 2, sw / 2, -0.055, 0.025, 0.0, 0.085, M['iron'], bevel=0.006)]
    for hx in (-1.05, 1.05):
        bs += [box(hx - 0.11, hx + 0.11, -0.068, -0.030, 0.14, 0.175, M['chrome'], bevel=0.004)]
        bs += [box(hx - 0.11, hx - 0.08, -0.068, -0.025, 0.14, 0.22, M['chrome'])]
        bs += [box(hx + 0.08, hx + 0.11, -0.068, -0.025, 0.14, 0.22, M['chrome'])]
    for lx in (-1.72, 1.72):
        bs += [box(lx - 0.04, lx + 0.04, -0.075, -0.03, 0.06, 0.16, M['rust'], bevel=0.003)]
    d['Act7_BarShutter'] = bs

    # 3. Act7_ShutterHood
    hd = []
    hd += [box(-2.08, 2.08, -0.32, 0.12, 2.86, 3.30, M['steel_box'], bevel=0.012)]
    hd += [box(-2.12, 2.12, -0.34, 0.14, 3.26, 3.32, M['rust'], bevel=0.005)]
    for sx in (-2.01, 2.01):
        hd += [box(sx - 0.055, sx + 0.055, -0.075, 0.065, 0.0, 2.90, M['iron'], bevel=0.006)]
    d['Act7_ShutterHood'] = hd

    # 4. Act7_BarNeonSign
    bn = []
    bn += [box(-2.35, 2.35, -0.22, 0.0, -0.40, 0.40, M['iron'], bevel=0.012)]
    bn += [box(-2.26, 2.26, -0.235, -0.21, -0.33, 0.33, M['neon_red'], bevel=0.005)]
    bn += [text("BAR & SINUCA", 0.0, -0.246, 0.0, 0.42, M['stencil_light'], extrude=0.012)]
    for bx in (-1.85, 1.85):
        bn += [box(bx - 0.04, bx + 0.04, -0.12, 0.18, 0.36, 0.44, M['rust'])]
        bn += [box(bx - 0.04, bx + 0.04, -0.12, 0.18, -0.44, -0.36, M['rust'])]
    d['Act7_BarNeonSign'] = bn

    # 5. Act7_OficinaSign
    osg = []
    osg += [box(-1.95, 1.95, -0.06, 0.0, -0.34, 0.34, M['matte_plaque'], bevel=0.008)]
    osg += [box(-1.90, 1.90, -0.068, -0.058, -0.30, 0.30, M['steel_box'], bevel=0.004)]
    osg += [box(-1.86, 1.86, -0.072, -0.066, -0.26, 0.26, M['matte_plaque'])]
    osg += [text("OFICINA DO ZÉ · ELÉTRICA", 0.0, -0.078, 0.0, 0.24, M['yellow'], extrude=0.006)]
    d['Act7_OficinaSign'] = osg

    # 6. Act7_DepotGantrySign
    dg = []
    dg += [box(-3.45, 3.45, -0.18, 0.18, -0.44, 0.44, M['rust'], bevel=0.012)]
    dg += [box(-3.36, 3.36, -0.20, -0.17, -0.36, 0.36, M['matte_plaque'], bevel=0.005)]
    dg += [box(-3.36, 3.36, -0.205, -0.195, 0.28, 0.34, M['yellow'])]
    dg += [box(-3.36, 3.36, -0.205, -0.195, -0.34, -0.28, M['yellow'])]
    dg += [text("DEPÓSITO DE ENTREGAS — LOTE 04", 0.0, -0.210, 0.0, 0.29, M['stencil_light'], extrude=0.008)]
    d['Act7_DepotGantrySign'] = dg

    return finish_group(d)


# ==============================================================================
# GRUPO 2: ARQUITETURA REALISTA (PERIFERIA BRASILEIRA + DELEGACIA 4º DP)
# ==============================================================================
def add_window_unit(parts, cx, cy, cz, w, h, facing_y=-1, lit=False, grate=True, shutters=False):
    """Adiciona uma janela real embutida com peitoril, caixilho, vidro e grade/veneziana (frente em facing_y)."""
    s = facing_y  # -1 = face -Y (frente), +1 = face +Y (fundos)
    parts += [box(cx - w / 2 - 0.08, cx + w / 2 + 0.08, cy + s * 0.14, cy - s * 0.04, cz - h / 2 - 0.06, cz - h / 2, M['concrete'], bevel=0.008)]
    parts += [box(cx - w / 2 - 0.06, cx + w / 2 + 0.06, cy + s * 0.10, cy - s * 0.04, cz + h / 2, cz + h / 2 + 0.07, M['concrete'], bevel=0.006)]
    # Caixilho alumínio/madeira
    fm = M['alu'] if not shutters else M['wood_dark']
    parts += [box(cx - w / 2, cx + w / 2, cy + s * 0.08, cy - s * 0.02, cz + h / 2 - 0.055, cz + h / 2, fm)]
    parts += [box(cx - w / 2, cx + w / 2, cy + s * 0.08, cy - s * 0.02, cz - h / 2, cz - h / 2 + 0.055, fm)]
    parts += [box(cx - w / 2, cx - w / 2 + 0.055, cy + s * 0.08, cy - s * 0.02, cz - h / 2, cz + h / 2, fm)]
    parts += [box(cx + w / 2 - 0.055, cx + w / 2, cy + s * 0.08, cy - s * 0.02, cz - h / 2, cz + h / 2, fm)]
    parts += [box(cx - 0.02, cx + 0.02, cy + s * 0.07, cy + s * 0.03, cz - h / 2 + 0.05, cz + h / 2 - 0.05, fm)]
    # Vidro aceso ou escuro
    parts += [box(cx - w / 2 + 0.05, cx + w / 2 - 0.05, cy + s * 0.035, cy + s * 0.005, cz - h / 2 + 0.05, cz + h / 2 - 0.05, M['glass_warm'] if lit else M['glass_dark'])]
    if grate:
        for i in range(6):
            gx = cx - w / 2 + 0.08 + (w - 0.16) * i / 5
            parts += [box(gx - 0.009, gx + 0.009, cy + s * 0.11, cy + s * 0.092, cz - h / 2 + 0.03, cz + h / 2 - 0.03, M['iron'])]
        parts += [box(cx - w / 2, cx + w / 2, cy + s * 0.115, cy + s * 0.09, cz - 0.012, cz + 0.012, M['iron'])]
    if shutters:
        for side in (-1, 1):
            sx = cx + side * (w / 2 + 0.22)
            parts += [box(sx - 0.20, sx + 0.20, cy + s * 0.11, cy + s * 0.07, cz - h / 2, cz + h / 2, M['shutter_blue'], bevel=0.005)]


def add_water_tank(parts, cx, cy, z_base):
    """Caixa d'água azul brasileira (1000 L) sobre base de tijolo/madeira na laje."""
    parts += [box(cx - 0.65, cx + 0.65, cy - 0.65, cy + 0.65, z_base, z_base + 0.35, M['brick'], bevel=0.01)]
    parts += [box(cx - 0.72, cx + 0.72, cy - 0.72, cy + 0.72, z_base + 0.35, z_base + 0.42, M['concrete'], bevel=0.01)]
    parts += [cone(cx, cy, z_base + 0.92, 0.54, 0.66, 1.0, M['tank_blue'], verts=20)]
    parts += [cyl(cx, cy, z_base + 1.44, 0.68, 0.07, M['tank_blue'], verts=20)]
    parts += [tube((cx + 0.56, cy - 0.15, z_base + 0.55), (cx + 0.56, cy - 0.15, z_base - 0.4), 0.025, M['pvc'], verts=8)]


def build_arch():
    d = {}

    # 1. PeriferiaSobrado_A — sobrado brasileiro de 2 andares (térreo rebocado ocre, 2º andar tijolo baiano + laje + sacada + caixa d'água!)
    s = []
    W, D = 7.6, 6.2
    # Fundação / rodapé úmido + térreo rebocado
    s += [box(-W / 2 - 0.08, W / 2 + 0.08, -D / 2 - 0.08, D / 2 + 0.08, 0.0, 0.48, M['concrete'], bevel=0.015)]
    s += [box(-W / 2, W / 2, -D / 2, D / 2, 0.48, 3.10, M['plaster_ochre'])]
    # Laje intermediária aparente (viga perimetral cinza)
    s += [box(-W / 2 - 0.12, W / 2 + 0.12, -D / 2 - 0.12, D / 2 + 0.12, 3.05, 3.30, M['concrete'], bevel=0.012)]
    # 2º andar recuado na frente formando sacada (tijolo baiano cru + pilares aparentes de concreto!)
    s += [box(-W / 2, W / 2, -D / 2 + 1.15, D / 2, 3.30, 6.10, M['brick'])]
    # Pilares aparentes nos cantos e meio (arquitetura real de periferia!)
    for px in (-W / 2, 0.0, W / 2):
        s += [box(px - 0.14, px + 0.14, -D / 2 - 0.04, -D / 2 + 0.24, 0.0, 3.10, M['concrete'])]
        s += [box(px - 0.14, px + 0.14, -D / 2 + 1.08, -D / 2 + 1.32, 3.30, 6.15, M['concrete'])]
        s += [box(px - 0.14, px + 0.14, D / 2 - 0.24, D / 2 + 0.04, 0.0, 6.15, M['concrete'])]
    # Laje superior + vergalhões de ferro esperando futura construção
    s += [box(-W / 2 - 0.14, W / 2 + 0.14, -D / 2 + 1.0, D / 2 + 0.14, 6.08, 6.26, M['concrete'], bevel=0.012)]
    for rx in (-W / 2 + 0.15, W / 2 - 0.15):
        for ry in (D / 2 - 0.15, -D / 2 + 1.25):
            for k in range(3):
                s += [cyl(rx + k * 0.045, ry, 6.62, 0.010, 0.72, M['rust'], verts=6)]
    # Telhado de zinco inclinado sobre a parte da frente do 2º andar com caibros de madeira aparentes
    s += [sloped_slab(0.0, -0.35, 6.45, W + 0.55, D - 0.55, 0.09, math.radians(-8.5), M['tin'])]
    for kx in (-3.2, -1.6, 0.0, 1.6, 3.2):
        s += [beam((kx, D / 2 + 0.2, 6.68), (kx, -D / 2 - 0.15, 5.95), 0.08, M['wood_dark'])]
    # Sacada do 2º andar com guarda-corpo de ferro enferrujado
    s += [box(-W / 2 - 0.12, W / 2 + 0.12, -D / 2 - 0.12, -D / 2 + 1.15, 3.12, 3.26, M['concrete'], bevel=0.01)]
    s += [box(-W / 2 - 0.06, W / 2 + 0.06, -D / 2 - 0.08, -D / 2 - 0.03, 4.18, 4.24, M['iron'])]
    for i in range(28):
        bx = -W / 2 + (W * i) / 27
        s += [box(bx - 0.011, bx + 0.011, -D / 2 - 0.07, -D / 2 - 0.04, 3.26, 4.20, M['iron'])]
    # Porta do térreo + marquisezinha + janelas com grade (1 acesa!)
    s += [box(-2.45, -1.35, -D / 2 - 0.08, -D / 2 + 0.04, 0.22, 2.38, M['wood_dark'], bevel=0.008)]
    s += [box(-2.35, -1.45, -D / 2 - 0.04, -D / 2 + 0.02, 0.24, 2.28, M['wood'], bevel=0.005)]
    s += [box(-2.65, -1.15, -D / 2 - 0.65, -D / 2 + 0.02, 2.42, 2.54, M['concrete'], bevel=0.01)]  # marquise porta
    add_window_unit(s, 1.55, -D / 2, 1.68, 1.45, 1.15, facing_y=-1, lit=True, grate=True)
    add_window_unit(s, -1.65, -D / 2 + 1.15, 4.75, 1.35, 1.12, facing_y=-1, lit=False, grate=False, shutters=True)
    add_window_unit(s, 1.75, -D / 2 + 1.15, 4.75, 1.35, 1.12, facing_y=-1, lit=True, grate=False, shutters=True)
    # Caixa d'água azul + tubo PVC de calha + condensadora de ar condicionado
    add_water_tank(s, -1.8, 1.6, 6.26)
    s += [cyl(W / 2 + 0.06, -D / 2 + 0.35, 3.15, 0.048, 6.2, M['pvc'], verts=10)]
    s += [box(2.55, 3.30, -D / 2 - 0.42, -D / 2 - 0.02, 2.05, 2.60, M['pvc'], bevel=0.012)]
    s += [cyl(2.85, -D / 2 - 0.425, 2.32, 0.19, 0.02, M['iron'], axis='Y', verts=16)]
    d['PeriferiaSobrado_A'] = s

    # 2. PeriferiaSobrado_B — casa de esquina com telhado cerâmico duas águas + escada externa + venezianas azuis
    b = []
    W2, D2 = 8.2, 6.4
    b += [box(-W2 / 2 - 0.08, W2 / 2 + 0.08, -D2 / 2 - 0.08, D2 / 2 + 0.08, 0.0, 0.50, M['concrete'], bevel=0.015)]
    b += [box(-W2 / 2, W2 / 2, -D2 / 2, D2 / 2, 0.50, 3.05, M['plaster_white'])]
    b += [box(-W2 / 2 - 0.10, W2 / 2 + 0.10, -D2 / 2 - 0.10, D2 / 2 + 0.10, 3.00, 3.22, M['concrete'], bevel=0.010)]
    b += [box(-W2 / 2, W2 / 2, -D2 / 2, D2 / 2, 3.22, 5.85, M['taipa'])]
    # Pilares aparentes nos cantos
    for px in (-W2 / 2, W2 / 2):
        for py in (-D2 / 2, D2 / 2):
            b += [box(px - 0.13, px + 0.13, py - 0.13, py + 0.13, 0.0, 5.90, M['concrete'])]
    # Telhado duas águas de telha cerâmica (rooftile) com beiral e cumeeira
    b += [sloped_slab(0.0, -D2 * 0.28, 6.38, W2 + 0.72, D2 * 0.62, 0.14, math.radians(-18.0), M['rooftile'])]
    b += [sloped_slab(0.0, D2 * 0.28, 6.38, W2 + 0.72, D2 * 0.62, 0.14, math.radians(18.0), M['rooftile'])]
    b += [box(-W2 / 2 - 0.36, W2 / 2 + 0.36, -0.14, 0.14, 6.94, 7.12, M['rooftile'], bevel=0.018)]
    # Empenas triangulares simples sob o telhado (2 blocos escalonados)
    b += [box(-W2 / 2 + 0.06, W2 / 2 - 0.06, -D2 / 2 + 0.45, D2 / 2 - 0.45, 5.85, 6.35, M['brick'])]
    b += [box(-W2 / 2 + 0.06, W2 / 2 - 0.06, -D2 / 2 + 1.55, D2 / 2 - 1.55, 6.35, 6.82, M['brick'])]
    # Portas + janelas com venezianas azuis + grade
    b += [box(-0.55, 0.55, -D2 / 2 - 0.06, -D2 / 2 + 0.04, 0.20, 2.35, M['wood_dark'], bevel=0.008)]
    add_window_unit(b, -2.55, -D2 / 2, 1.65, 1.35, 1.10, facing_y=-1, lit=False, grate=True)
    add_window_unit(b, 2.55, -D2 / 2, 1.65, 1.35, 1.10, facing_y=-1, lit=True, grate=True)
    add_window_unit(b, -2.15, -D2 / 2, 4.55, 1.30, 1.10, facing_y=-1, lit=True, grate=False, shutters=True)
    add_window_unit(b, 2.15, -D2 / 2, 4.55, 1.30, 1.10, facing_y=-1, lit=False, grate=False, shutters=True)
    # Escada lateral de ferro/concreto subindo pela direita (+X)
    for st in range(11):
        sz = 0.28 * (st + 1)
        sy = -D2 / 2 + 0.5 + st * 0.36
        b += [box(W2 / 2, W2 / 2 + 0.92, sy - 0.17, sy + 0.17, sz - 0.08, sz, M['concrete'], bevel=0.006)]
    b += [beam((W2 / 2 + 0.88, -D2 / 2 + 0.4, 1.05), (W2 / 2 + 0.88, -D2 / 2 + 4.3, 4.05), 0.04, M['rust'])]
    # Antena de TV velha no telhado
    b += [cyl(-2.4, 0.2, 7.65, 0.024, 1.8, M['galv'], verts=8)]
    b += [beam((-2.4, -0.55, 8.35), (-2.4, 0.95, 8.35), 0.018, M['alu'])]
    for ay in (-0.45, -0.15, 0.15, 0.45, 0.75):
        b += [beam((-2.85, ay, 8.35), (-1.95, ay, 8.35), 0.012, M['alu'])]
    d['PeriferiaSobrado_B'] = b

    # 3. PeriferiaCasa_C — casa térrea popular de tijolo aparente com varanda/alpendre e telhado de zinco
    c = []
    W3, D3 = 6.6, 5.4
    c += [box(-W3 / 2 - 0.08, W3 / 2 + 0.08, -D3 / 2 - 1.45, D3 / 2 + 0.08, 0.0, 0.32, M['concrete'], bevel=0.012)]
    c += [box(-W3 / 2, W3 / 2, -D3 / 2, D3 / 2, 0.32, 3.25, M['brick'])]
    for px in (-W3 / 2, W3 / 2):
        for py in (-D3 / 2, D3 / 2):
            c += [box(px - 0.12, px + 0.12, py - 0.12, py + 0.12, 0.32, 3.30, M['concrete'])]
    # Telhado de zinco inclinado cobrindo casa + varanda frontal (alpendre de 1.4 m)
    c += [sloped_slab(0.0, -0.68, 3.55, W3 + 0.65, D3 + 2.05, 0.08, math.radians(-10.5), M['tin'])]
    # 3 pilares de madeira da varanda frontal
    for vx in (-W3 / 2 + 0.18, 0.0, W3 / 2 - 0.18):
        c += [box(vx - 0.075, vx + 0.075, -D3 / 2 - 1.32, -D3 / 2 - 1.17, 0.32, 2.95, M['wood_dark'], bevel=0.006)]
    c += [box(-W3 / 2, W3 / 2, -D3 / 2 - 1.34, -D3 / 2 - 1.15, 2.88, 3.02, M['wood_dark'])]
    # Porta + janela gradeada acesa na varanda + caixa d'água atrás
    c += [box(-2.05, -1.05, -D3 / 2 - 0.06, -D3 / 2 + 0.04, 0.32, 2.40, M['wood'], bevel=0.006)]
    add_window_unit(c, 1.35, -D3 / 2, 1.65, 1.40, 1.08, facing_y=-1, lit=True, grate=True)
    add_water_tank(c, 1.5, 1.2, 3.65)
    d['PeriferiaCasa_C'] = c

    # 4. Act7_PrecinctFacade — DELEGACIA — 4º DP · POLÍCIA CIVIL (fachada institucional brasileira realista!)
    # Largura 28 m, profundidade 10.5 m (y = -5.25..+5.25; frente em -Y), altura 12.6 m
    # DEIXA VÃO ABERTO CENTRAL NA ENTRADA (x = -2.6..+2.6, y = -5.25..-1.2, z = 0.48..3.75) para ver o saguão iluminado por dentro!
    pr = []
    PW, PD = 28.0, 10.4
    fy = -PD / 2.0  # -5.20 (linha da fachada principal)
    # Base / escadaria em granito + 3 degraus largos + 4 corrimãos de aço inox
    # 2026-12-08: térreo OCO e mais fundo (anexo de 1 pavimento até y = PB) — o interior da delegacia é montado no Unity
    PB = PD / 2 + 6.0
    pr += [box(-PW / 2, PW / 2, fy - 0.2, PB, 0.0, 0.48, M['granite'], bevel=0.015)]
    pr += [box(-7.4, 7.4, fy - 3.2, fy, 0.0, 0.16, M['granite'], bevel=0.012)]
    pr += [box(-6.9, 6.9, fy - 2.5, fy, 0.16, 0.32, M['granite'], bevel=0.012)]
    # 2026-12-11: o 3º degrau termina onde a base começa (antes os dois topos em 0,48 se sobrepunham
    # numa faixa de 20 cm na soleira → z-fighting)
    pr += [box(-6.4, 6.4, fy - 1.8, fy - 0.2, 0.32, 0.48, M['granite'], bevel=0.012)]
    for hx in (-5.8, -2.7, 2.7, 5.8):
        pr += [cyl(hx, fy - 3.05, 0.56, 0.025, 1.02, M['chrome'], verts=12)]
        pr += [cyl(hx, fy - 1.65, 0.90, 0.025, 0.96, M['chrome'], verts=12)]
        pr += [tube((hx, fy - 3.08, 1.05), (hx, fy - 1.62, 1.36), 0.028, M['chrome'], verts=12)]
        pr += [tube((hx, fy - 1.62, 1.36), (hx, fy - 0.10, 1.36), 0.028, M['chrome'], verts=12)]

    # Térreo (z = 0.48..4.60): laterais sólidas + saguão central recuado (y = fy+0.2 até y = fy+3.8)
    WT = 0.30
    # fachada do térreo: peitoris, vergas e pilares entre as janelas (vãos reais, vidro escuro por fora)
    for sx in (-1, 1):
        xs = sorted([sx * 2.65, sx * PW / 2])
        pr += [box(xs[0], xs[1], fy, fy + WT, 0.48, 1.42, M['concrete_clean'], bevel=0.01)]
        pr += [box(xs[0], xs[1], fy, fy + WT, 3.25, 4.60, M['concrete_clean'], bevel=0.01)]
        for a, b in ((2.65, 4.05), (7.15, 8.05), (11.15, PW / 2)):
            xa, xb = sorted([sx * a, sx * b])
            pr += [box(xa, xb, fy, fy + WT, 1.42, 3.25, M['concrete_clean'], bevel=0.01)]
    pr += [box(-2.65, 2.65, fy, fy + WT, 3.72, 4.60, M['concrete_clean'])]           # verga da entrada
    # laterais e fundo do térreo + laje do anexo
    pr += [box(-PW / 2, -PW / 2 + WT, fy, PB, 0.48, 4.60, M['concrete_clean'], bevel=0.01)]
    pr += [box(PW / 2 - WT, PW / 2, fy, PB, 0.48, 4.60, M['concrete_clean'], bevel=0.01)]
    pr += [box(-PW / 2, PW / 2, PB - WT, PB, 0.48, 4.60, M['concrete_clean'], bevel=0.01)]
    pr += [box(-PW / 2, PW / 2, PD / 2, PB, 4.60, 4.95, M['concrete_clean'], bevel=0.01)]
    pr += [box(-PW / 2 - 0.10, PW / 2 + 0.10, PB - 0.10, PB + 0.10, 4.95, 5.35, M['concrete_clean'], bevel=0.01)]
    pr += [box(-PW / 2, PW / 2, fy, PD / 2, 4.30, 4.65, M['concrete_clean'])]          # laje sob a faixa azul
    # Moldura de alumínio + vidro da porta principal da delegacia (no plano fy + 0.18, deixando ver o interior!)
    pr += [box(-2.65, 2.65, fy - 0.06, fy + 0.14, 3.55, 3.72, M['alu'], bevel=0.008)]
    pr += [box(-2.65, -2.52, fy - 0.06, fy + 0.14, 0.48, 3.72, M['alu'], bevel=0.006)]
    pr += [box(2.52, 2.65, fy - 0.06, fy + 0.14, 0.48, 3.72, M['alu'], bevel=0.006)]
    # 2026-12-11: o vão central (x -1,28..1,28, até a travessa 2,72) fica livre: as folhas de vidro
    # da porta dupla são montadas no Unity (Act7PrecinctGlassDoor), com vidro transparente de verdade
    pr += [box(-0.06, 0.06, fy - 0.04, fy + 0.10, 2.82, 3.58, M['alu'])]
    pr += [box(-2.55, 2.55, fy - 0.04, fy + 0.10, 2.72, 2.82, M['alu'])]
    for px in (-1.28, 1.28):
        pr += [box(px - 0.04, px + 0.04, fy - 0.02, fy + 0.08, 0.48, 3.55, M['alu'])]
    # (puxadores agora ficam nas folhas montadas no Unity)
    # Janelas térreas largas em ambos os lados
    for jx in (-9.6, -5.6, 5.6, 9.6):
        pr += [box(jx - 1.55, jx + 1.55, fy - 0.14, fy + 0.04, 1.30, 1.42, M['granite'], bevel=0.006)]
        pr += [box(jx - 1.48, jx + 1.48, fy - 0.06, fy + 0.04, 1.42, 3.25, M['alu'])]
        pr += [box(jx - 1.40, jx + 1.40, fy - 0.08, fy - 0.03, 1.50, 3.16, M['glass_dark'])]
        pr += [box(jx - 0.03, jx + 0.03, fy - 0.10, fy - 0.02, 1.44, 3.22, M['alu'])]

    # Colunata monumental + Marquise em balanço com luminárias embutidas no forro
    pr += [box(-7.6, 7.6, fy - 3.6, fy + 0.1, 4.10, 4.65, M['concrete_clean'], bevel=0.020)]
    pr += [box(-7.7, 7.7, fy - 3.66, fy - 3.52, 4.24, 4.54, M['police_blue'], bevel=0.008)]
    for cx in (-6.8, -3.5, 3.5, 6.8):
        pr += [box(cx - 0.34, cx + 0.34, fy - 3.35, fy - 2.67, 0.32, 0.90, M['granite'], bevel=0.015)]
        pr += [box(cx - 0.28, cx + 0.28, fy - 3.29, fy - 2.73, 0.90, 4.12, M['concrete_clean'], bevel=0.015)]
    for lx in (-4.8, -1.6, 1.6, 4.8):
        pr += [box(lx - 0.42, lx + 0.42, fy - 2.2, fy - 1.7, 4.06, 4.11, M['lamp_warm'])]

    # Faixa institucional azul Polícia Civil envolvendo toda a fachada (z = 4.65..5.65)
    pr += [box(-PW / 2 - 0.15, PW / 2 + 0.15, fy - 0.22, PD / 2 + 0.15, 4.65, 5.60, M['police_blue'], bevel=0.015)]

    # Pavimentos superiores (2º e 3º andar: z = 5.60..11.95) com BRISES VERTICAIS DE CONCRETO (arquitetura pública brasileira!)
    pr += [box(-PW / 2 + 0.25, PW / 2 - 0.25, fy + 0.55, PD / 2, 5.60, 11.95, M['concrete_clean'], bevel=0.015)]
    # Faixas contínuas de janelas de escritório (2º andar z=6.4..8.2, 3º andar z=9.2..11.0)
    for fz, lit_idx in ((7.30, (1, 3, 4)), (10.10, (0, 2, 5))):
        pr += [box(-PW / 2 + 0.9, PW / 2 - 0.9, fy + 0.44, fy + 0.56, fz - 0.92, fz + 0.92, M['alu'])]
        for wi in range(6):
            wx = -10.8 + wi * 4.32
            wmat = M['glass_office'] if wi in lit_idx else M['glass_dark']
            pr += [box(wx - 1.95, wx + 1.95, fy + 0.42, fy + 0.50, fz - 0.84, fz + 0.84, wmat)]
    # Laje intermediária + platibanda superior salientes + 25 brise-soleil verticais dando profundidade real!
    pr += [box(-PW / 2 - 0.12, PW / 2 + 0.12, fy - 0.18, PD / 2 + 0.12, 8.42, 8.84, M['concrete_clean'], bevel=0.015)]
    pr += [box(-PW / 2 - 0.22, PW / 2 + 0.22, fy - 0.28, PD / 2 + 0.22, 11.90, 12.65, M['concrete_clean'], bevel=0.020)]
    pr += [box(-PW / 2 - 0.26, PW / 2 + 0.26, fy - 0.30, fy - 0.22, 12.32, 12.56, M['police_blue'])]
    for bi in range(25):
        bx = -PW / 2 + 0.60 + bi * ((PW - 1.20) / 24.0)
        if abs(bx) < 7.8 and False:
            continue
        pr += [box(bx - 0.08, bx + 0.08, fy - 0.14, fy + 0.56, 5.60, 11.92, M['concrete_clean'], bevel=0.008)]

    # Letreiro luminoso institucional central "DELEGACIA — 4º DP / POLÍCIA CIVIL"
    pr += [box(-7.6, 7.6, fy - 0.56, fy - 0.12, 5.85, 7.65, M['police_blue'], bevel=0.020)]
    pr += [box(-7.35, 7.35, fy - 0.62, fy - 0.54, 6.02, 7.48, M['sign_glow'], bevel=0.008)]
    pr += [text("DELEGACIA — 4º DP\nPOLÍCIA CIVIL", 0.0, fy - 0.65, 6.75, 0.54, M['ink'], extrude=0.018)]

    # Mastro de bandeira + antena de rádio policial no telhado
    pr += [cyl(-9.8, fy - 0.1, 15.2, 0.055, 5.4, M['chrome'], verts=12)]
    pr += [cyl(9.6, 0.0, 15.5, 0.09, 6.0, M['galv'], verts=10)]
    for rz in (14.2, 16.2, 17.8):
        pr += [beam((8.4, 0.0, rz), (10.8, 0.0, rz), 0.035, M['alu'])]
    pr += [cyl(9.6, 0.0, 18.6, 0.09, 0.18, M['led_red'], verts=12)]

    d['Act7_PrecinctFacade'] = pr

    return finish_group(d)


# ==============================================================================
# EXECUÇÃO: UNWRAP + BAKE CYCLES 2048 + EXPORT FBX
# ==============================================================================
if GROUP == "closeprops":
    objs = build_closeprops()
elif GROUP == "largeprops":
    objs = build_largeprops()
elif GROUP in ("arch", "precinct", "precinct_tiled"):
    # 2026-12-08: a delegacia ganhou atlas próprio (28 m de fachada dividindo 2048 px com 3 sobrados virava borrão)
    objs = build_arch()
    keep = [o for o in objs if (o.name == "Act7_PrecinctFacade") == (GROUP != "arch")]
    for o in [o for o in objs if o not in keep]:
        bpy.data.objects.remove(o, do_unlink=True)
    objs = keep
else:
    raise ValueError("Grupo invalido: " + GROUP)


def tiled_export(objs, out_fbx):
    """2026-12-19: delegacia SEM atlas. O prédio inteiro num 2048 dava 13 px/m (cada pixel ~8 cm: reboco borrado,
    caixilhos sumindo). Aqui cada face ganha UV em METROS (projeção de caixa pelo eixo dominante da normal; nas paredes
    v = altura, para escorridos ficarem em pé) e o prédio sai separado por material (Act7_PrecinctFacade__<chave>);
    o Unity aplica fotos repetidas de alta resolução por material (Act7PrecinctTiled.cs)."""
    key_of = {m.name: k for k, m in M.items()}
    o = objs[0]
    me = o.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bm = bmesh.new()
    bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = l.vert.co
            if ax == 2:
                u, v = c.x, (c.y if n.z > 0 else -c.y)
            elif ax == 0:
                u, v = (-c.y if n.x > 0 else c.y), c.z
            else:
                u, v = (c.x if n.y < 0 else -c.x), c.z
            l[uvl].uv = (u, v)
    bm.to_mesh(me)
    bm.free()
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.separate(type='MATERIAL')
    bpy.ops.object.mode_set(mode='OBJECT')
    parts = [p for p in bpy.context.scene.objects if p.type == 'MESH']
    names = []
    for p in parts:
        used = {poly.material_index for poly in p.data.polygons}
        mat = p.material_slots[min(used)].material if used else None
        key = key_of.get(mat.name, mat.name) if mat else "none"
        nm = f"Act7_PrecinctFacade__{key}"
        p.name = nm
        p.data.name = nm
        bpy.ops.object.select_all(action='DESELECT')
        p.select_set(True)
        bpy.context.view_layer.objects.active = p
        bpy.ops.object.material_slot_remove_unused()
        names.append(f"{nm} ({len(p.data.polygons)} faces)")
    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    K.export_fbx(out_fbx)
    print("ACT7 PRECINCT TILED OK:", ", ".join(sorted(names)))


if GROUP == "precinct_tiled":
    tiled_export(objs, OUT_FBX)
    sys.exit(0)

K.unwrap(objs, margin=0.004)
K.bake_all(objs, TEX_DIR, size=2048)
K.collapse_materials(objs, name="Act7_" + GROUP)
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"ACT7 BLENDER OK [{GROUP}]: {len(objs)} meshes -> {OUT_FBX}")
