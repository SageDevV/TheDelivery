"""ATO 7 — KIT DE PEÇAS DE FAVELA (2026-12-08): o que dá vida às casas montadas no Unity (Act7FavelaBuilder).
O corpo das casas é feito no Unity com materiais PBR em escala real (tijolo, reboco, concreto); aqui ficam as peças
pequenas e repetíveis, num atlas 2048 só delas (densidade alta de textura):

  FV_WinGrate      janela de correr 1,20 x 1,05 com grade de ferro (vidro escuro)
  FV_WinGrateLit   idem com luz acesa atrás de cortina
  FV_WinShutter    janela com venezianas de madeira azul fechadas 1,10 x 1,10
  FV_WinVent       basculante de banheiro 0,60 x 0,45 (vidro canelado)
  FV_DoorWood      porta de madeira 0,85 x 2,10 com batente e soleira
  FV_DoorSteel     portão de aço com chapa e frisos 1,00 x 2,15
  FV_WaterTank     caixa d'água azul 1000 L sobre base de tijolo
  FV_ACUnit        condensadora de ar-condicionado com suporte
  FV_SatDish       antena parabólica velha com braço
  FV_MeterBox      relógio de luz em caixa de concreto com fios saindo
  FV_GasCylinder   botijão P13
  FV_Rebar         grupo de vergalhões enferrujados saindo da laje (laje "esperando o próximo andar")
  FV_Railing       guarda-corpo de ferro 3,0 m x 1,0 m
  FV_Downpipe      calha de PVC 3,0 m com joelho
  FV_TinRoof       telhado de zinco 4,0 x 3,2 com caibros e telhas onduladas (inclinação feita no Unity)
  FV_WireBundle    rolo de fios de "gato" com 3 fios caindo (1,5 m)

Convenção: peças de parede com a face de trás em y = 0 saindo para -Y (no Unity: encostar na parede com +Z para fora).
Peças de chão/laje: origem no centro da base. Medidas reais em metros.
Uso: blender -b --python Blender/build_act7_favela_parts.py -- <saida.fbx> <pasta_texturas>
"""
import bpy, sys, math, os, random
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
random.seed(4041)
K.reset_scene()


def lin(c):
    return tuple(x ** 2.2 for x in c)


def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)


def cyl(x, y, z, r, d, mat, axis='Z', verts=20):
    return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts)


def tube(a, b, r, mat, verts=8):
    a, b = Vector(a), Vector(b)
    d = b - a
    o = cyl(0, 0, 0, r, d.length, mat, verts=verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Translation((0, 0, d.length / 2))
    return o


M = {}
M['concrete'] = K.material("FVConcrete", lin((0.50, 0.50, 0.48)), rough=0.90, dirt=0.45, ground_dirt=0.5, streaks=0.5, color_var=0.10, bump=0.25, bump_scale=160.0)
M['brick'] = K.material("FVBrick", lin((0.52, 0.24, 0.16)), rough=0.90, dirt=0.40, streaks=0.40, color_var=0.14, bump=0.35, bump_scale=130.0)
M['alu'] = K.material("FVAluminium", lin((0.62, 0.64, 0.66)), rough=0.38, metal=0.9, dirt=0.40, streaks=0.3)
M['iron'] = K.material("FVIron", lin((0.10, 0.10, 0.11)), rough=0.5, metal=0.75, dirt=0.32, rust=0.45, wear=0.3, wear_color=lin((0.35, 0.18, 0.09)))
M['rust'] = K.material("FVRust", lin((0.32, 0.17, 0.09)), rough=0.8, metal=0.45, dirt=0.35, rust=0.85, bump=0.3, bump_scale=280.0)
M['glass_dark'] = K.material("FVGlassDark", lin((0.04, 0.05, 0.06)), rough=0.08, metal=0.3)
M['glass_lit'] = K.material("FVGlassLit", lin((0.95, 0.70, 0.40)), rough=0.3, emission=lin((1.0, 0.62, 0.30)), emission_strength=1.0)
M['glass_frost'] = K.material("FVGlassFrost", lin((0.55, 0.60, 0.60)), rough=0.55, dirt=0.4, streaks=0.4)
M['curtain'] = K.material("FVCurtain", lin((0.78, 0.48, 0.26)), rough=0.9, emission=lin((0.75, 0.40, 0.16)), emission_strength=0.75)
M['shutter_blue'] = K.material("FVShutterBlue", lin((0.16, 0.30, 0.46)), rough=0.7, wood=True, dirt=0.44, wear=0.38, wear_color=lin((0.38, 0.28, 0.18)), color_var=0.10)
M['wood'] = K.material("FVWood", lin((0.38, 0.24, 0.13)), rough=0.72, wood=True, dirt=0.40, ground_dirt=0.4, color_var=0.14, wear=0.2, wear_color=lin((0.5, 0.4, 0.3)))
M['wood_dark'] = K.material("FVWoodDark", lin((0.20, 0.13, 0.08)), rough=0.7, wood=True, dirt=0.40, color_var=0.12)
M['steel_door'] = K.material("FVSteelDoor", lin((0.20, 0.30, 0.26)), rough=0.55, metal=0.6, dirt=0.45, ground_dirt=0.6, rust=0.40, streaks=0.4, wear=0.35, wear_color=lin((0.45, 0.42, 0.38)))
M['tank_blue'] = K.material("FVTankBlue", lin((0.12, 0.30, 0.52)), rough=0.5, dirt=0.45, streaks=0.5, color_var=0.08)
M['white_plastic'] = K.material("FVWhitePlastic", lin((0.78, 0.77, 0.72)), rough=0.5, dirt=0.48, streaks=0.5)
M['dish'] = K.material("FVDishGrey", lin((0.60, 0.61, 0.60)), rough=0.5, metal=0.4, dirt=0.45, rust=0.25, streaks=0.4)
M['gas_red'] = K.material("FVGasRed", lin((0.55, 0.08, 0.06)), rough=0.45, metal=0.4, dirt=0.40, wear=0.5, wear_color=lin((0.4, 0.4, 0.4)))
M['black'] = K.material("FVBlack", lin((0.04, 0.04, 0.045)), rough=0.5, dirt=0.2)
M['tin'] = K.material("FVTin", lin((0.46, 0.48, 0.49)), rough=0.5, metal=0.8, dirt=0.45, rust=0.50, streaks=0.5, color_var=0.08)
M['meter_glass'] = K.material("FVMeterGlass", lin((0.30, 0.34, 0.34)), rough=0.2)
M['pvc'] = K.material("FVPvc", lin((0.72, 0.72, 0.68)), rough=0.5, dirt=0.45, streaks=0.5)

d = {}


def window_frame(p, w, h, depth=0.07, mat=None):
    """Moldura de reboco/concreto + peitoril saliente (o vão em si fica recuado em y = -0.02)."""
    mat = mat or M['concrete']
    p += [box(-w / 2 - 0.10, w / 2 + 0.10, -0.16, 0.0, -0.08, 0.0, mat, bevel=0.01)]          # peitoril
    p += [box(-w / 2 - 0.06, w / 2 + 0.06, -0.06, 0.0, h, h + 0.08, mat, bevel=0.006)]       # verga
    p += [box(-w / 2 - 0.06, -w / 2, -0.06, 0.0, 0.0, h, mat)]
    p += [box(w / 2, w / 2 + 0.06, -0.06, 0.0, 0.0, h, mat)]
    p += [box(-w / 2, w / 2, -0.005, 0.0, 0.0, h, M['black'])]                                 # fundo escuro do vão


def sliding_window(p, w, h, lit):
    window_frame(p, w, h)
    fy0, fy1 = -0.05, -0.02
    for z in (0.0, h - 0.04):
        p += [box(-w / 2, w / 2, fy0, fy1, z, z + 0.04, M['alu'])]
    for x in (-w / 2, -0.02, w / 2 - 0.04):
        p += [box(x, x + 0.04, fy0, fy1, 0.0, h, M['alu'])]
    if lit:
        p += [box(-w / 2 + 0.04, w / 2 - 0.04, -0.012, -0.006, 0.04, h - 0.04, M['curtain'])]
        p += [box(-w / 2 + 0.04, -0.02, -0.035, -0.03, 0.04, h - 0.04, M['glass_lit'])]
    else:
        p += [box(-w / 2 + 0.04, w / 2 - 0.04, -0.035, -0.03, 0.04, h - 0.04, M['glass_dark'])]
    # grade de ferro na frente (barras verticais + 2 travessas)
    for i in range(9):
        x = -w / 2 + 0.06 + (w - 0.12) * i / 8
        p += [box(x - 0.008, x + 0.008, -0.11, -0.094, 0.02, h - 0.02, M['iron'])]
    for z in (0.08, h * 0.5, h - 0.08):
        p += [box(-w / 2 + 0.02, w / 2 - 0.02, -0.115, -0.09, z - 0.012, z + 0.012, M['iron'])]


p = []; sliding_window(p, 1.20, 1.05, False); d['FV_WinGrate'] = p
p = []; sliding_window(p, 1.20, 1.05, True); d['FV_WinGrateLit'] = p

p = []
window_frame(p, 1.10, 1.10)
p += [box(-0.55, 0.55, -0.03, -0.01, 0.0, 1.10, M['glass_dark'])]
for side in (-1, 1):
    x0 = 0.0 if side > 0 else -0.55
    p += [box(x0 + 0.01, x0 + 0.54, -0.07, -0.035, 0.01, 1.09, M['shutter_blue'], bevel=0.004)]
    for k in range(11):   # palhetas da veneziana
        z = 0.08 + k * 0.088
        p += [box(x0 + 0.05, x0 + 0.50, -0.085, -0.065, z, z + 0.045, M['shutter_blue'])]
d['FV_WinShutter'] = p

p = []
window_frame(p, 0.60, 0.45)
p += [box(-0.30, 0.30, -0.04, -0.02, 0.0, 0.45, M['alu'])]
for k in range(3):
    z = 0.03 + k * 0.14
    p += [box(-0.27, 0.27, -0.06, -0.035, z, z + 0.12, M['glass_frost'])]
d['FV_WinVent'] = p

p = []
p += [box(-0.50, 0.50, -0.10, 0.0, -0.02, 0.02, M['concrete'], bevel=0.006)]   # soleira
p += [box(-0.50, -0.43, -0.08, 0.0, 0.0, 2.17, M['wood_dark'])]
p += [box(0.43, 0.50, -0.08, 0.0, 0.0, 2.17, M['wood_dark'])]
p += [box(-0.50, 0.50, -0.08, 0.0, 2.10, 2.17, M['wood_dark'])]
p += [box(-0.425, 0.425, -0.05, -0.01, 0.0, 2.10, M['wood'], bevel=0.004)]
for z in (0.25, 0.95, 1.55):   # almofadas da porta
    p += [box(-0.33, 0.33, -0.06, -0.05, z, z + 0.45, M['wood'], bevel=0.008)]
p += [cyl(0.33, -0.075, 1.02, 0.025, 0.05, M['alu'], axis='Y', verts=12)]
d['FV_DoorWood'] = p

p = []
p += [box(-0.56, 0.56, -0.10, 0.0, -0.02, 0.02, M['concrete'], bevel=0.006)]
p += [box(-0.56, -0.50, -0.07, 0.0, 0.0, 2.20, M['iron'])]
p += [box(0.50, 0.56, -0.07, 0.0, 0.0, 2.20, M['iron'])]
p += [box(-0.56, 0.56, -0.07, 0.0, 2.15, 2.21, M['iron'])]
p += [box(-0.50, 0.50, -0.045, -0.02, 0.0, 2.15, M['steel_door'])]
for z in (0.30, 0.60, 0.90, 1.20, 1.50, 1.80):   # frisos horizontais
    p += [box(-0.48, 0.48, -0.06, -0.045, z, z + 0.03, M['steel_door'])]
for i in range(7):   # bandeira vazada com barras
    x = -0.42 + i * 0.14
    p += [box(x - 0.01, x + 0.01, -0.06, -0.04, 1.86, 2.12, M['iron'])]
p += [box(0.34, 0.42, -0.08, -0.045, 1.00, 1.12, M['black'])]
d['FV_DoorSteel'] = p

p = []
p += [box(-0.65, 0.65, -0.65, 0.65, 0.0, 0.35, M['brick'], bevel=0.01)]
p += [box(-0.72, 0.72, -0.72, 0.72, 0.35, 0.42, M['concrete'], bevel=0.01)]
p += [K.cone(0.0, 0.0, 0.92, 0.54, 0.66, 1.0, M['tank_blue'], verts=24) if hasattr(K, 'cone') else cyl(0, 0, 0.42, 0.62, 1.0, M['tank_blue'], verts=24)]
p += [cyl(0.0, 0.0, 1.42, 0.70, 0.07, M['tank_blue'], verts=24)]
p += [cyl(0.0, 0.0, 1.49, 0.16, 0.05, M['tank_blue'], verts=16)]
p += [tube((0.56, -0.15, 0.55), (0.56, -0.15, -0.4), 0.025, M['pvc'])]
p += [tube((0.56, -0.15, 0.55), (0.40, -0.15, 0.55), 0.025, M['pvc'])]
d['FV_WaterTank'] = p

p = []
p += [box(-0.42, 0.42, -0.30, 0.0, 0.10, 0.66, M['white_plastic'], bevel=0.02)]
p += [cyl(-0.08, -0.305, 0.38, 0.21, 0.02, M['black'], axis='Y', verts=24)]
for k in range(6):
    p += [box(-0.30, 0.14, -0.312, -0.305, 0.20 + k * 0.035, 0.212 + k * 0.035, M['iron'])]
p += [box(0.16, 0.38, -0.305, -0.30, 0.16, 0.60, M['iron'])]
for x in (-0.36, 0.36):   # mão-francesa
    p += [box(x - 0.02, x + 0.02, -0.34, 0.0, 0.06, 0.10, M['rust'])]
    p += [tube((x, -0.02, -0.25), (x, -0.32, 0.08), 0.012, M['rust'])]
p += [tube((0.30, -0.10, 0.12), (0.30, -0.10, -0.6), 0.012, M['white_plastic'])]
d['FV_ACUnit'] = p

p = []
dish = cyl(0, 0, 0, 0.36, 0.04, M['dish'], verts=28)
dish.matrix_world = Matrix.Translation((0, -0.38, 0.55)) @ Matrix.Rotation(math.radians(70), 4, 'X')
p += [dish]
p += [tube((0, -0.05, 0.0), (0, -0.05, 0.50), 0.02, M['iron'])]
p += [tube((0, -0.05, 0.40), (0, -0.30, 0.52), 0.015, M['iron'])]
p += [tube((0, -0.30, 0.52), (0, -0.62, 0.70), 0.010, M['iron'])]
p += [box(-0.04, 0.04, -0.66, -0.58, 0.66, 0.74, M['black'])]
p += [box(-0.08, 0.08, -0.04, 0.0, -0.08, 0.08, M['iron'])]
d['FV_SatDish'] = p

p = []
p += [box(-0.25, 0.25, -0.22, 0.0, 0.0, 0.62, M['concrete'], bevel=0.01)]
p += [box(-0.17, 0.17, -0.225, -0.20, 0.18, 0.50, M['meter_glass'])]
p += [box(-0.14, 0.14, -0.19, -0.18, 0.22, 0.46, M['white_plastic'])]
p += [cyl(0.0, -0.19, 0.38, 0.05, 0.01, M['black'], axis='Y', verts=16)]
for i, x in enumerate((-0.12, 0.0, 0.12)):
    p += [tube((x, -0.11, 0.62), (x + 0.02 * (i - 1), -0.11, 1.8), 0.008, M['black'])]
d['FV_MeterBox'] = p

p = []
p += [cyl(0, 0, 0.0, 0.18, 0.06, M['gas_red'], verts=24)]
p += [cyl(0, 0, 0.06, 0.155, 0.38, M['gas_red'], verts=24)]
p += [cyl(0, 0, 0.44, 0.125, 0.05, M['gas_red'], verts=24)]
p += [cyl(0, 0, 0.49, 0.03, 0.05, M['alu'], verts=12)]
p += [box(-0.13, 0.13, -0.015, 0.015, 0.50, 0.53, M['gas_red'])]
d['FV_GasCylinder'] = p

p = []
for i in range(4):
    for j in range(2):
        x = -0.08 + i * 0.055; y = -0.04 + j * 0.08
        h = 0.55 + random.random() * 0.35
        lean = (random.random() - 0.5) * 0.08
        p += [tube((x, y, 0.0), (x + lean, y + lean * 0.5, h), 0.006, M['rust'], verts=6)]
d['FV_Rebar'] = p

p = []
p += [box(-1.5, 1.5, -0.03, 0.03, 0.96, 1.00, M['iron'])]
p += [box(-1.5, 1.5, -0.025, 0.025, 0.05, 0.08, M['iron'])]
for i in range(31):
    x = -1.5 + i * 0.1
    p += [box(x - 0.008, x + 0.008, -0.01, 0.01, 0.05, 0.97, M['iron'])]
for x in (-1.5, 0.0, 1.5):
    p += [box(x - 0.025, x + 0.025, -0.025, 0.025, 0.0, 1.0, M['iron'])]
d['FV_Railing'] = p

p = []
p += [cyl(0, -0.08, 0.0, 0.05, 2.85, M['pvc'], verts=12)]
p += [tube((0, -0.08, 2.85), (0, -0.30, 3.0), 0.05, M['pvc'], verts=12)]
for z in (0.6, 1.5, 2.4):
    p += [box(-0.06, 0.06, -0.03, 0.0, z, z + 0.03, M['iron'])]
d['FV_Downpipe'] = p

p = []
W, D = 4.0, 3.2
for i in range(int(W / 0.08)):   # ondas da telha de zinco (telhas onduladas reais)
    x = -W / 2 + i * 0.08
    p += [cyl(x + 0.04, 0, 0.06, 0.022, D, M['tin'], axis='Y', verts=8)]
p += [box(-W / 2, W / 2, -D / 2, D / 2, 0.04, 0.06, M['tin'])]
for x in (-1.8, -0.6, 0.6, 1.8):
    p += [box(x - 0.04, x + 0.04, -D / 2, D / 2, -0.06, 0.04, M['wood_dark'])]
for y in (-1.2, 0.0, 1.2):   # pedras e pneus segurando a telha (gambiarra de periferia)
    if random.random() < 0.6:
        p += [box(y - 0.12, y + 0.10, -0.10, 0.12, 0.08, 0.20, M['concrete'], bevel=0.03)]
d['FV_TinRoof'] = p

p = []
p += [K.cyl(0, -0.15, 0, 0.14, 0.10, M['black'], axis='X', verts=16)]
for k, (dx, dz) in enumerate(((-0.3, -1.4), (0.05, -1.25), (0.35, -1.5))):
    p += [tube((0, -0.15, 0), (dx, -0.15 - 0.05 * k, dz), 0.008, M['black'], verts=6)]
d['FV_WireBundle'] = p

objs = []
for k, v in d.items():
    o = K.join(v, k)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(o)
K.unwrap(objs, margin=0.004)
K.bake_all(objs, TEX_DIR, size=2048)
K.collapse_materials(objs, name="Act7FavelaParts")
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"FAVELA PARTS OK: {len(objs)} meshes -> {OUT_FBX}")
