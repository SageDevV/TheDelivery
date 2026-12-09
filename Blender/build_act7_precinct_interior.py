"""ATO 7 — INTERIOR DA DELEGACIA 4º DP (2026-12-08): mobília e peças de hard-surface do confronto final,
modeladas por script e assadas em Cycles PBR 2048 via realistic_kit.py (desgaste PBR, nada de cor chapada).

Peças (todas com origem no centro da BASE, frente para -Y do Blender = +Z no Unity):
  PI_Counter        balcão de atendimento 3,0 m (frente laminada, tampo de granito, rodapé de alumínio)
  PI_OfficeDesk     mesa de escritório de aço 1,4 m com gaveteiro (vão livre embaixo = esconderijo)
  PI_DelegadoDesk   mesa do delegado 1,8 m em madeira escura com painel frontal fechado
  PI_OfficeChair    cadeira giratória
  PI_FilingCabinet  arquivo de aço 4 gavetas
  PI_SteelWardrobe  armário de aço 2 portas (esconderijo)
  PI_LockerBank     3 armários de vestiário
  PI_ArchiveShelf   estante de aço com caixas-arquivo
  PI_CellBars       grade de cela 4,3 m x 2,7 m com vão de porta
  PI_CellDoor       porta de grade 0,9 m (aberta no Unity)
  PI_Bunk           cama de alvenaria com colchonete
  PI_GunCabinet     armário de armas de aço, porta aberta, prateleira vazia para o revólver
  PI_Revolver       revólver .38 (pickup e arma em primeira pessoa)
  PI_WaitingBench   longarina de 3 lugares
  PI_LampHousing    calha de luminária fluorescente 1,25 m (os tubos são criados no Unity para apagar)
  PI_SecurityDoor   folha da porta de aço da entrada (malha subdividida: amassa com os socos)
  PI_SecurityFrame  batente da porta de aço
  PI_DeskClutter    papéis, pasta, caneca, telefone (em cima das mesas)
  PI_CrtMonitor     monitor antigo + teclado

Uso: blender -b --python Blender/build_act7_precinct_interior.py -- <saida.fbx> <pasta_texturas>
"""
import bpy, bmesh, sys, math, os, random
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
random.seed(4413)
K.reset_scene()


def lin(c):
    return tuple(x ** 2.2 for x in c)


def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)


def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0, seg=2):
    return box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat, bevel=bevel, seg=seg)


def cyl(x, y, z, r, d, mat, axis='Z', verts=20, bevel=0.0):
    return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts, bevel=bevel)


def rename(o, n):
    o.name = n
    o.data.name = n
    return o


def xform(parts, M):
    for o in parts:
        o.matrix_world = M @ o.matrix_world
    return parts


def tube(a, b, r, mat, verts=12):
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    o = cyl(0, 0, 0, r, L, mat, verts=verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Translation((0, 0, L / 2))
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


def mats():
    M = {}
    M['laminate'] = K.material("PILaminate", lin((0.52, 0.40, 0.28)), rough=0.55, wood=True, dirt=0.35, ground_dirt=0.45, wear=0.30, wear_color=lin((0.30, 0.22, 0.15)), color_var=0.10)
    M['wood_dark'] = K.material("PIWoodDark", lin((0.24, 0.15, 0.09)), rough=0.50, wood=True, dirt=0.30, wear=0.22, wear_color=lin((0.40, 0.28, 0.18)), color_var=0.12)
    M['granite'] = K.material("PIGranite", lin((0.22, 0.22, 0.24)), rough=0.28, dirt=0.20, color_var=0.18, bump=0.06, bump_scale=600.0)
    M['steel_grey'] = K.material("PISteelGrey", lin((0.46, 0.48, 0.47)), rough=0.45, metal=0.55, dirt=0.38, ground_dirt=0.50, rust=0.18, wear=0.35, wear_color=lin((0.62, 0.62, 0.60)), streaks=0.25)
    M['steel_beige'] = K.material("PISteelBeige", lin((0.62, 0.58, 0.48)), rough=0.48, metal=0.45, dirt=0.40, ground_dirt=0.55, rust=0.20, wear=0.38, wear_color=lin((0.40, 0.38, 0.35)), streaks=0.30)
    M['steel_green'] = K.material("PISteelGreen", lin((0.30, 0.38, 0.32)), rough=0.50, metal=0.45, dirt=0.40, ground_dirt=0.55, rust=0.24, wear=0.40, wear_color=lin((0.50, 0.50, 0.48)))
    M['steel_dark'] = K.material("PISteelDark", lin((0.12, 0.13, 0.14)), rough=0.42, metal=0.80, dirt=0.30, rust=0.22, wear=0.30, wear_color=lin((0.50, 0.50, 0.50)))
    M['iron_bars'] = K.material("PIIronBars", lin((0.20, 0.21, 0.22)), rough=0.46, metal=0.85, dirt=0.34, rust=0.40, wear=0.30, wear_color=lin((0.55, 0.55, 0.55)))
    M['alu'] = K.material("PIAluminum", lin((0.68, 0.70, 0.72)), rough=0.34, metal=0.95, dirt=0.22)
    M['chrome'] = K.material("PIChrome", lin((0.78, 0.80, 0.82)), rough=0.20, metal=1.0, dirt=0.15)
    M['black_plastic'] = K.material("PIBlackPlastic", lin((0.05, 0.05, 0.055)), rough=0.52, dirt=0.18)
    M['beige_plastic'] = K.material("PIBeigePlastic", lin((0.70, 0.66, 0.56)), rough=0.50, dirt=0.40, streaks=0.20, color_var=0.06)
    M['fabric_blue'] = K.material("PIFabricBlue", lin((0.12, 0.16, 0.24)), rough=0.92, dirt=0.32, color_var=0.10)
    M['vinyl_black'] = K.material("PIVinyl", lin((0.06, 0.06, 0.065)), rough=0.40, dirt=0.25, wear=0.30, wear_color=lin((0.25, 0.22, 0.20)))
    M['concrete'] = K.material("PIConcrete", lin((0.52, 0.52, 0.50)), rough=0.88, dirt=0.45, ground_dirt=0.55, streaks=0.40, bump=0.25, bump_scale=160.0)
    M['mattress'] = K.material("PIMattress", lin((0.36, 0.33, 0.26)), rough=0.94, dirt=0.60, color_var=0.14)
    M['cardboard'] = K.material("PICardboard", lin((0.55, 0.42, 0.26)), rough=0.88, dirt=0.30, color_var=0.16)
    M['paper'] = K.material("PIPaper", lin((0.84, 0.82, 0.76)), rough=0.85, dirt=0.25, color_var=0.06)
    M['folder'] = K.material("PIFolder", lin((0.62, 0.52, 0.20)), rough=0.80, dirt=0.25, color_var=0.10)
    M['mug'] = K.material("PIMug", lin((0.78, 0.76, 0.72)), rough=0.30, dirt=0.30)
    M['screen'] = K.material("PIScreen", lin((0.04, 0.06, 0.06)), rough=0.12, metal=0.10)
    M['gun_steel'] = K.material("PIGunBlued", lin((0.09, 0.095, 0.11)), rough=0.30, metal=0.95, dirt=0.15, wear=0.42, wear_color=lin((0.58, 0.58, 0.60)))
    M['gun_grip'] = K.material("PIGunGrip", lin((0.30, 0.17, 0.09)), rough=0.45, wood=True, dirt=0.20, color_var=0.12)
    M['lamp_white'] = K.material("PILampWhite", lin((0.82, 0.82, 0.80)), rough=0.40, metal=0.30, dirt=0.35, streaks=0.20)
    return M


M = mats()


def counter(d):
    p = []
    L, D, H = 3.0, 0.70, 1.10
    p += [box(-L / 2, L / 2, -D / 2, D / 2, 0.06, H - 0.04, M['laminate'], bevel=0.006)]
    p += [box(-L / 2 - 0.02, L / 2 + 0.02, -D / 2 - 0.02, D / 2 + 0.02, 0.0, 0.08, M['alu'], bevel=0.004)]
    p += [box(-L / 2 - 0.04, L / 2 + 0.04, -D / 2 - 0.10, D / 2 + 0.02, H - 0.04, H, M['granite'], bevel=0.008)]
    # frisos verticais de alumínio na frente
    for x in (-1.0, 0.0, 1.0):
        p += [box(x - 0.012, x + 0.012, -D / 2 - 0.012, -D / 2, 0.10, H - 0.08, M['alu'])]
    # prateleira interna do lado do policial (+Y)
    p += [box(-L / 2 + 0.05, L / 2 - 0.05, 0.05, D / 2 - 0.02, 0.72, 0.75, M['laminate'])]
    d['PI_Counter'] = p


def office_desk(d):
    p = []
    W, D, H = 1.40, 0.70, 0.75
    p += [box(-W / 2, W / 2, -D / 2, D / 2, H - 0.03, H, M['laminate'], bevel=0.004)]
    for x in (-W / 2 + 0.03, W / 2 - 0.03):  # pés em C de aço
        p += [box(x - 0.025, x + 0.025, -D / 2 + 0.04, D / 2 - 0.04, 0.0, 0.04, M['steel_grey'])]
        p += [box(x - 0.025, x + 0.025, -0.02, 0.02, 0.04, H - 0.03, M['steel_grey'])]
    p += [box(-W / 2 + 0.06, W / 2 - 0.06, D / 2 - 0.04, D / 2 - 0.02, 0.35, H - 0.03, M['steel_grey'])]  # painel de pudor (fundo)
    # gaveteiro à direita
    gx0, gx1 = W / 2 - 0.46, W / 2 - 0.06
    p += [box(gx0, gx1, -D / 2 + 0.04, D / 2 - 0.06, 0.08, H - 0.04, M['steel_beige'], bevel=0.004)]
    for i, (z0, z1) in enumerate(((0.10, 0.36), (0.38, 0.54), (0.56, 0.70))):
        p += [box(gx0 + 0.015, gx1 - 0.015, -D / 2 + 0.03, -D / 2 + 0.04, z0, z1, M['steel_beige'], bevel=0.003)]
        p += [box((gx0 + gx1) / 2 - 0.06, (gx0 + gx1) / 2 + 0.06, -D / 2 + 0.015, -D / 2 + 0.03, z1 - 0.05, z1 - 0.03, M['chrome'])]
    d['PI_OfficeDesk'] = p


def delegado_desk(d):
    p = []
    W, D, H = 1.80, 0.85, 0.77
    p += [box(-W / 2, W / 2, -D / 2, D / 2, H - 0.04, H, M['wood_dark'], bevel=0.006)]
    p += [box(-W / 2 + 0.02, W / 2 - 0.02, -D / 2 + 0.02, -D / 2 + 0.06, 0.06, H - 0.04, M['wood_dark'])]  # painel frontal fechado
    for x in (-W / 2 + 0.25, W / 2 - 0.25):
        p += [box(x - 0.23, x + 0.23, -D / 2 + 0.06, D / 2 - 0.02, 0.0, H - 0.04, M['wood_dark'], bevel=0.004)]
        for z in (0.12, 0.36, 0.58):
            p += [box(x - 0.05, x + 0.05, D / 2 - 0.02, D / 2 + 0.005, z + 0.10, z + 0.12, M['chrome'])]
    p += [box(-0.34, 0.34, -D / 2 + 0.20, D / 2 - 0.10, H, H + 0.005, M['vinyl_black'])]  # mata-borrão
    d['PI_DelegadoDesk'] = p


def office_chair(d):
    p = []
    for i in range(5):
        a = i * 2 * math.pi / 5
        p += [tube((0, 0, 0.08), (0.30 * math.cos(a), 0.30 * math.sin(a), 0.05), 0.018, M['black_plastic'])]
        p += [cyl(0.30 * math.cos(a), 0.30 * math.sin(a), 0.03, 0.025, 0.05, M['black_plastic'], verts=10)]
    p += [cyl(0, 0, 0.26, 0.028, 0.36, M['chrome'], verts=12)]
    p += [box(-0.25, 0.25, -0.24, 0.24, 0.44, 0.52, M['fabric_blue'], bevel=0.03)]
    p += [box(-0.23, 0.23, 0.20, 0.28, 0.55, 1.02, M['fabric_blue'], bevel=0.03)]
    p += [box(-0.03, 0.03, 0.22, 0.26, 0.44, 0.60, M['black_plastic'])]
    for x in (-0.27, 0.27):
        p += [box(x - 0.02, x + 0.02, -0.15, 0.12, 0.62, 0.65, M['black_plastic'], bevel=0.008)]
        p += [box(x - 0.015, x + 0.015, 0.05, 0.08, 0.50, 0.62, M['black_plastic'])]
    d['PI_OfficeChair'] = p


def filing_cabinet(d):
    p = []
    W, D, H = 0.47, 0.62, 1.32
    p += [box(-W / 2, W / 2, -D / 2, D / 2, 0.0, H, M['steel_grey'], bevel=0.006)]
    for i in range(4):
        z0 = 0.04 + i * 0.32
        p += [box(-W / 2 + 0.015, W / 2 - 0.015, -D / 2 - 0.012, -D / 2, z0, z0 + 0.30, M['steel_grey'], bevel=0.003)]
        p += [box(-0.08, 0.08, -D / 2 - 0.035, -D / 2 - 0.012, z0 + 0.20, z0 + 0.225, M['chrome'], bevel=0.003)]
        p += [box(-0.05, 0.05, -D / 2 - 0.016, -D / 2 - 0.012, z0 + 0.23, z0 + 0.27, M['paper'])]
    d['PI_FilingCabinet'] = p


def steel_wardrobe(d):
    p = []
    W, D, H = 0.92, 0.50, 1.92
    p += [box(-W / 2, W / 2, -D / 2 + 0.02, D / 2, 0.06, H, M['steel_green'], bevel=0.006)]
    p += [box(-W / 2 + 0.02, W / 2 - 0.02, -D / 2 + 0.02, D / 2 - 0.02, 0.0, 0.06, M['steel_dark'])]
    for s in (-1, 1):
        x0, x1 = (0.005, W / 2 - 0.015) if s > 0 else (-W / 2 + 0.015, -0.005)
        p += [box(x0, x1, -D / 2, -D / 2 + 0.02, 0.09, H - 0.03, M['steel_green'], bevel=0.003)]
        for z in (1.60, 1.66, 1.72, 0.30, 0.36):  # venezianas de ventilação
            p += [box(x0 + 0.08, x1 - 0.08, -D / 2 - 0.006, -D / 2, z, z + 0.022, M['steel_dark'])]
    p += [box(-0.04, -0.02, -D / 2 - 0.03, -D / 2, 0.92, 1.08, M['chrome'])]
    p += [box(0.02, 0.04, -D / 2 - 0.03, -D / 2, 0.92, 1.08, M['chrome'])]
    d['PI_SteelWardrobe'] = p


def locker_bank(d):
    p = []
    n, w, D, H = 3, 0.40, 0.48, 1.85
    W = n * w
    p += [box(-W / 2, W / 2, -D / 2 + 0.02, D / 2, 0.10, H, M['steel_beige'], bevel=0.005)]
    p += [box(-W / 2, W / 2, -D / 2 + 0.03, D / 2, 0.0, 0.10, M['steel_dark'])]
    for i in range(n):
        x0 = -W / 2 + i * w + 0.01
        x1 = x0 + w - 0.02
        p += [box(x0, x1, -D / 2, -D / 2 + 0.02, 0.13, H - 0.03, M['steel_beige'], bevel=0.003)]
        for z in (1.55, 1.60, 1.65, 1.70):
            p += [box(x0 + 0.08, x1 - 0.08, -D / 2 - 0.005, -D / 2, z, z + 0.018, M['steel_dark'])]
        p += [box(x1 - 0.07, x1 - 0.04, -D / 2 - 0.03, -D / 2, 0.95, 1.10, M['chrome'])]
        p += [box(x0 + 0.10, x0 + 0.20, -D / 2 - 0.004, -D / 2, 1.30, 1.36, M['paper'])]
    d['PI_LockerBank'] = p


def archive_shelf(d):
    p = []
    W, D, H = 1.00, 0.42, 2.10
    for x in (-W / 2, W / 2):
        for y in (-D / 2, D / 2):
            p += [box(x - 0.018, x + 0.018, y - 0.018, y + 0.018, 0.0, H, M['steel_grey'])]
    for z in (0.10, 0.50, 0.90, 1.30, 1.70, 2.06):
        p += [box(-W / 2, W / 2, -D / 2, D / 2, z, z + 0.025, M['steel_grey'])]
    for z in (0.125, 0.525, 0.925, 1.325, 1.725):
        x = -W / 2 + 0.04
        while x < W / 2 - 0.12:
            bw = random.uniform(0.09, 0.13)
            if random.random() < 0.85:
                bh = random.uniform(0.25, 0.31)
                p += [box(x, x + bw - 0.006, -D / 2 + 0.03, D / 2 - 0.04, z, z + bh, M['cardboard'] if random.random() < 0.7 else M['folder'], bevel=0.004)]
            x += bw
    d['PI_ArchiveShelf'] = p


def cell_bars(d):
    p = []
    W, H = 4.30, 2.70
    door0, door1 = 0.40, 1.34  # vão da porta (x)
    p += [box(-W / 2, W / 2, -0.04, 0.04, H - 0.10, H, M['iron_bars'])]
    p += [box(-W / 2, W / 2, -0.04, 0.04, 0.0, 0.06, M['iron_bars'])]
    p += [box(-W / 2, W / 2, -0.03, 0.03, 1.05, 1.11, M['iron_bars'])]
    x = -W / 2 + 0.06
    while x < W / 2 - 0.02:
        if not (door0 - 0.02 < x < door1 + 0.02):
            p += [cyl(x, 0, H / 2, 0.016, H, M['iron_bars'], verts=10)]
        x += 0.13
    for x in (door0 - 0.03, door1 + 0.03):
        p += [box(x - 0.03, x + 0.03, -0.04, 0.04, 0.0, H, M['iron_bars'])]
    d['PI_CellBars'] = p


def cell_door(d):
    p = []
    W, H = 0.90, 2.55
    for z in (0.04, 1.05, H - 0.05):
        p += [box(0.0, W, -0.03, 0.03, z - 0.04, z + 0.04, M['iron_bars'])]
    for x in (0.02, W - 0.02):
        p += [box(x - 0.025, x + 0.025, -0.03, 0.03, 0.0, H, M['iron_bars'])]
    x = 0.13
    while x < W - 0.06:
        p += [cyl(x, 0, H / 2, 0.016, H - 0.04, M['iron_bars'], verts=10)]
        x += 0.13
    p += [box(W - 0.14, W - 0.02, -0.07, 0.07, 1.00, 1.16, M['steel_dark'], bevel=0.005)]  # fechadura
    d['PI_CellDoor'] = p


def bunk(d):
    p = []
    p += [box(-0.95, 0.95, -0.40, 0.40, 0.0, 0.45, M['concrete'], bevel=0.01)]
    p += [box(-0.92, 0.92, -0.36, 0.36, 0.45, 0.53, M['mattress'], bevel=0.03)]
    p += [box(-0.25, 0.25, -0.62, -0.40, 0.0, 0.04, M['concrete'])]
    d['PI_Bunk'] = p


def gun_cabinet(d):
    p = []
    W, D, H = 0.92, 0.42, 1.80
    p += [box(-W / 2, W / 2, -D / 2 + 0.03, D / 2, 0.0, H, M['steel_dark'], bevel=0.006)]
    # interior escavado: fundo + prateleiras visíveis (porta aberta)
    p += [box(-W / 2 + 0.03, W / 2 - 0.03, -D / 2 + 0.02, -D / 2 + 0.04, 0.03, H - 0.03, M['steel_grey'])]
    for z in (0.40, 1.10):
        p += [box(-W / 2 + 0.03, W / 2 - 0.03, -D / 2 - 0.0, D / 2 - 0.10, z, z + 0.02, M['steel_grey'])]
    # suportes vazios de espingarda
    for x in (-0.28, -0.10, 0.08, 0.26):
        p += [box(x - 0.03, x + 0.03, -D / 2 - 0.02, -D / 2 + 0.03, 1.40, 1.46, M['black_plastic'])]
    # porta aberta (~100°) presa na dobradiça da esquerda
    door = [box(0.0, W - 0.02, -0.025, 0.0, 0.02, H - 0.02, M['steel_dark'], bevel=0.004),
            box(W - 0.16, W - 0.08, -0.06, -0.025, 0.85, 1.05, M['chrome'])]
    xform(door, Matrix.Translation((-W / 2, -D / 2 + 0.02, 0)) @ Matrix.Rotation(math.radians(-100), 4, 'Z'))
    p += door
    d['PI_GunCabinet'] = p


def revolver(d):
    """Revólver .38 com cano de 4" — eixo do cano em -Y (frente), coronha para baixo; origem no centro do tambor."""
    p = []
    g, w = M['gun_steel'], M['gun_grip']
    p += [cyl(0, -0.070, 0.022, 0.0085, 0.110, g, axis='Y', verts=16)]            # cano
    p += [box(-0.006, 0.006, -0.120, -0.020, 0.030, 0.038, g)]                       # nervura superior
    p += [box(-0.004, 0.004, -0.124, -0.118, 0.030, 0.042, g)]                       # massa de mira
    p += [box(-0.007, 0.007, -0.118, -0.030, 0.006, 0.016, g)]                       # proteção do extrator
    p += [cyl(0, 0.005, 0.012, 0.019, 0.042, g, axis='Y', verts=6, bevel=0.002)]     # tambor 6 tiros
    p += [box(-0.011, 0.011, -0.022, 0.040, -0.012, 0.036, g, bevel=0.002)]          # armação
    p += [box(-0.004, 0.004, 0.030, 0.052, 0.032, 0.046, g)]                         # cão
    p += [box(-0.010, 0.010, 0.028, 0.062, -0.090, -0.008, w, bevel=0.006)]          # cabo de madeira
    p += [box(-0.010, 0.010, 0.040, 0.072, -0.092, -0.050, w, bevel=0.006)]
    p += [box(-0.003, 0.003, 0.004, 0.012, -0.030, -0.008, g)]                       # gatilho
    p += [box(-0.004, 0.004, -0.010, 0.028, -0.034, -0.028, g)]                      # guarda-mato (base)
    p += [box(-0.004, 0.004, -0.012, -0.006, -0.034, -0.010, g)]
    d['PI_Revolver'] = p


def waiting_bench(d):
    p = []
    p += [box(-0.95, 0.95, -0.02, 0.02, 0.36, 0.40, M['steel_dark'])]
    for x in (-0.80, 0.80):
        p += [box(x - 0.03, x + 0.03, -0.25, 0.25, 0.0, 0.03, M['steel_dark'])]
        p += [box(x - 0.025, x + 0.025, -0.02, 0.02, 0.03, 0.38, M['steel_dark'])]
    for i in range(3):
        x = -0.62 + i * 0.62
        p += [box(x - 0.26, x + 0.26, -0.24, 0.20, 0.40, 0.45, M['steel_grey'], bevel=0.01)]
        p += [box(x - 0.26, x + 0.26, 0.18, 0.23, 0.45, 0.86, M['steel_grey'], bevel=0.01)]
    d['PI_WaitingBench'] = p


def lamp_housing(d):
    p = [box(-0.64, 0.64, -0.16, 0.16, -0.06, 0.0, M['lamp_white'], bevel=0.006)]
    for y in (-0.16, 0.16):
        p += [box(-0.64, 0.64, y - 0.005, y + 0.005, -0.09, -0.06, M['lamp_white'])]
    d['PI_LampHousing'] = p


def security_door(d):
    """Folha 1,0 x 2,1 m de chapa de aço — face +Y é a do saguão. Malha subdividida (os socos amassam no Unity)."""
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=14, y_subdivisions=28, size=1.0)
    ob = bpy.context.active_object
    ob.scale = (1.0, 2.10, 1.0)
    ob.rotation_euler = (math.pi / 2, 0, 0)
    ob.location = (0.5, 0.0, 1.05)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    sol = ob.modifiers.new("sol", 'SOLIDIFY')
    sol.thickness = 0.05
    sol.offset = 0.0
    bpy.ops.object.modifier_apply(modifier="sol")
    face = K._finish(ob, M['steel_grey'])
    p = [face]
    p += [box(0.82, 0.90, -0.08, -0.025, 0.98, 1.06, M['chrome'], bevel=0.004)]
    p += [box(0.82, 0.90, 0.025, 0.08, 0.98, 1.06, M['chrome'], bevel=0.004)]
    p += [box(0.80, 0.92, -0.03, 0.03, 1.12, 1.26, M['steel_dark'])]
    d['PI_SecurityDoor'] = p


def security_frame(d):
    p = []
    p += [box(-0.60, -0.50, -0.12, 0.12, 0.0, 2.20, M['steel_dark'], bevel=0.004)]
    p += [box(0.50, 0.60, -0.12, 0.12, 0.0, 2.20, M['steel_dark'], bevel=0.004)]
    p += [box(-0.60, 0.60, -0.12, 0.12, 2.10, 2.20, M['steel_dark'], bevel=0.004)]
    d['PI_SecurityFrame'] = p


def desk_clutter(d):
    p = []
    for i in range(6):
        p += [cbox(random.uniform(-0.25, 0.10), random.uniform(-0.10, 0.10), 0.003 + i * 0.004, 0.21, 0.297, 0.003, M['paper'])]
        p[-1].rotation_euler.z = random.uniform(-0.4, 0.4)
    p += [cbox(0.28, 0.0, 0.012, 0.24, 0.32, 0.02, M['folder'])]
    p += [cyl(-0.42, 0.10, 0.05, 0.04, 0.10, M['mug'], verts=16)]
    p += [box(0.48, 0.70, -0.08, 0.10, 0.0, 0.06, M['black_plastic'], bevel=0.01)]   # telefone
    p += [box(0.50, 0.68, -0.06, 0.08, 0.06, 0.09, M['black_plastic'], bevel=0.015)]
    d['PI_DeskClutter'] = p


def crt_monitor(d):
    p = []
    p += [box(-0.20, 0.20, -0.18, 0.18, 0.06, 0.38, M['beige_plastic'], bevel=0.02)]
    p += [box(-0.14, 0.14, 0.10, 0.30, 0.09, 0.34, M['beige_plastic'], bevel=0.03)]
    p += [box(-0.165, 0.165, -0.185, -0.175, 0.10, 0.34, M['screen'])]
    p += [box(-0.12, 0.12, -0.10, 0.10, 0.0, 0.06, M['beige_plastic'], bevel=0.01)]
    p += [box(-0.22, 0.22, -0.45, -0.29, 0.0, 0.03, M['beige_plastic'], bevel=0.006)]  # teclado
    d['PI_CrtMonitor'] = p


d = {}
for fn in (counter, office_desk, delegado_desk, office_chair, filing_cabinet, steel_wardrobe, locker_bank, archive_shelf,
           cell_bars, cell_door, bunk, gun_cabinet, revolver, waiting_bench, lamp_housing, security_door, security_frame,
           desk_clutter, crt_monitor):
    fn(d)
objs = finish_group(d)
K.unwrap(objs, margin=0.004)
K.bake_all(objs, TEX_DIR, size=2048)
K.collapse_materials(objs, name="Act7PrecinctInterior")
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"ACT7 PRECINCT INTERIOR OK: {len(objs)} meshes -> {OUT_FBX}")
