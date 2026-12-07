"""ATO 6 — RESIDENCIAL MIRANTE, DETALHES (2026-12-01): peças de superfície dura por script (0 créditos), assadas em PBR.
Pedido: "substituir assets primitivos e aumentar significativamente a riqueza do condomínio" + organizar a bancada da
guarita (cabo do celular passava por baixo do rádio).

  arch  : StreetLamp (poste de concreto 7 m com braço e luminária), PedGate (portão de pedestre), GarageGate (portão de
          garagem 3,2 m), FenceGrille (grade de 3 m sobre a mureta), WindowFrameL / WindowFrameS (caixilho de alumínio
          de correr + peitoril de granito + grade), DoorLeaf (folha almofadada, origem na dobradiça), DoorFrame
          (batente + alisares), PorchLamp (arandela), MeterBox (padrão de energia com o medidor), PillarMailbox
          (caixa de correio de pilar), WaterTower (caixa d'água coletiva elevada), BoomBarrier (cancela levantada),
          CCTVCam (câmera de segurança), TrafficSign10 (placa 10 km/h), DrainGrate (boca de lobo)
  props : GuardDesk2 (bancada da guarita, livre), LogBook (livro de ocorrências aberto + caneta), PortableRadio (rádio
          de pilha), GuardChair (cadeira giratória), WaterFilter (filtro de barro no banquinho), KeyBoard (quadro de
          chaves), NoticeBoard (quadro de avisos com os bilhetes), GasCage (abrigo de gás com 2 botijões), Clothesline
          (varal com roupa), Bicycle, PlasticChair, PlasticTable, SatelliteDish (antena parabólica de parede), Doormat,
          HoseReel (mangueira enrolada), TrashBags, KidsToys (bola, baldinho e pá)

Convenção (igual a build_highway.py): frente para -Y do Blender (= +Z no Unity); peças de chão com origem no centro da
BASE; peças de parede com origem no centro da face de TRÁS, embaixo (encostam na parede em y = 0 e saem para -Y).
Uso: blender --background --python build_condo_detail.py -- <grupo> <saida.fbx> <pasta_texturas> [<pasta_previas>|-] [preview_only]
"""
import bpy, sys, math, os, random
from mathutils import Vector, Matrix
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
GROUP, OUT_FBX, TEX_DIR = argv[0], argv[1], argv[2]
PREV_DIR = argv[3] if len(argv) > 3 and argv[3] != "-" else None
PREVIEW_ONLY = len(argv) > 4 and argv[4] == "preview_only"
random.seed(77)
K.reset_scene()

def lin(c): return tuple(x ** 2.2 for x in c)
def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)
def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0):
    return box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat, bevel)
def cyl(x, y, z, r, d, mat, axis='Z', verts=16, bevel=0.0): return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts, bevel=bevel)
FRONT = (math.pi / 2, 0, 0)
FLAT = (0, 0, 0)
def text(s, x, y, z, size, mat, align='CENTER', rot=FRONT):
    bpy.ops.object.text_add(location=(x, y, z), rotation=rot)
    ob = bpy.context.active_object
    ob.data.body = s; ob.data.size = size; ob.data.extrude = 0.0; ob.data.resolution_u = 3
    ob.data.align_x = align; ob.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    return K._finish(bpy.context.active_object, mat)
def rename(o, n): o.name = n; o.data.name = n; return o
def finish_group(d):
    out = []
    for k, v in d.items():
        o = K.join(v, k) if len(v) > 1 else rename(v[0], k)
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        out.append(o)
    return out
def xform(parts, M):
    for o in parts: o.matrix_world = M @ o.matrix_world
    return parts
def rot(parts, angle, axis='Z', pivot=(0, 0, 0)):
    return xform(parts, Matrix.Translation(Vector(pivot)) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-Vector(pivot)))
def move(parts, d): return xform(parts, Matrix.Translation(Vector(d)))
def beam(a, b, t, mat):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    o = cbox(0, 0, L / 2, t, t, L, mat)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    return o
def tube(a, b, r, mat, verts=10):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    o = cyl(0, 0, 0, r, L, mat, verts=verts)            # malha centrada na origem do objeto
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4() @ Matrix.Translation((0, 0, L / 2))
    return o
def torus(x, y, z, R, r, mat, rotation=(0, 0, 0), seg=28, minor=8):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=minor, location=(x, y, z), rotation=rotation)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)
def sphere(x, y, z, r, mat, scale=(1, 1, 1), seg=20):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, segments=seg, ring_count=seg // 2, location=(x, y, z))
    ob = bpy.context.active_object; ob.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)
def cone(x, y, z, r1, r2, d, mat, axis='Z', verts=24):
    rotation = {'Z': (0, 0, 0), 'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0), '-Y': (-math.pi / 2, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=d, location=(x, y, z), rotation=rotation)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return K._finish(ob, mat)
def spear(x, y, z, s, mat):
    """Ponta de lança da grade: pirâmide de 4 lados."""
    return cone(x, y, z + s / 2, s * 0.55, 0.0, s, mat, verts=4)

def mats():
    M = {}
    M['plaster'] = K.material("CdPlaster", lin((0.80, 0.76, 0.66)), rough=0.9, dirt=0.35, ground_dirt=0.5, streaks=0.35, color_var=0.08, bump=0.15, bump_scale=200.0)
    M['concrete'] = K.material("CdConcrete", lin((0.55, 0.54, 0.51)), rough=0.92, dirt=0.4, ground_dirt=0.45, streaks=0.5, color_var=0.08, bump=0.25, bump_scale=160.0)
    M['iron'] = K.material("CdIronBlack", lin((0.06, 0.065, 0.065)), rough=0.5, metal=0.5, dirt=0.25, rust=0.35, wear=0.25, wear_color=lin((0.30, 0.16, 0.09)), color_var=0.04)
    M['ironwhite'] = K.material("CdIronWhite", lin((0.82, 0.82, 0.79)), rough=0.45, metal=0.3, dirt=0.3, rust=0.3, wear=0.3, wear_color=lin((0.32, 0.18, 0.10)), streaks=0.3)
    M['gate'] = K.material("CdGateGreen", lin((0.10, 0.22, 0.15)), rough=0.5, metal=0.4, dirt=0.3, rust=0.45, wear=0.3, wear_color=lin((0.32, 0.18, 0.10)))
    M['galv'] = K.material("CdGalvanized", lin((0.60, 0.61, 0.60)), rough=0.45, metal=1.0, dirt=0.3, rust=0.2, color_var=0.06)
    M['alu'] = K.material("CdAluminium", lin((0.70, 0.71, 0.70)), rough=0.35, metal=1.0, dirt=0.3, color_var=0.03)
    M['granite'] = K.material("CdGranite", lin((0.30, 0.28, 0.27)), rough=0.3, dirt=0.15, color_var=0.25, bump=0.05, bump_scale=600.0)
    M['wood'] = K.material("CdWoodVarnish", lin((0.36, 0.20, 0.10)), rough=0.45, wood=True, dirt=0.25, color_var=0.12)
    M['woodpale'] = K.material("CdWoodPale", lin((0.55, 0.42, 0.28)), rough=0.7, wood=True, dirt=0.3, color_var=0.15)
    M['brass'] = K.material("CdBrass", lin((0.72, 0.56, 0.28)), rough=0.35, metal=1.0, dirt=0.3)
    M['chrome'] = K.material("CdChrome", lin((0.80, 0.80, 0.80)), rough=0.2, metal=1.0, dirt=0.2)
    M['black'] = K.material("CdBlackPlastic", lin((0.04, 0.04, 0.045)), rough=0.45, dirt=0.15)
    M['grey'] = K.material("CdGreyPlastic", lin((0.38, 0.39, 0.40)), rough=0.5, dirt=0.25)
    M['white'] = K.material("CdWhitePlastic", lin((0.73, 0.71, 0.65)), rough=0.52, dirt=0.58, ground_dirt=0.60, streaks=0.45, color_var=0.10)
    M['darkglass'] = K.material("CdDarkGlass", lin((0.04, 0.05, 0.06)), rough=0.15)
    M['lamp'] = K.material("CdLampWarm", lin((1.0, 0.82, 0.55)), rough=0.3, emission=lin((1.0, 0.78, 0.5)), emission_strength=1.0)
    M['lampoff'] = K.material("CdLampOff", lin((0.78, 0.74, 0.62)), rough=0.2, dirt=0.4)
    M['led_r'] = K.material("CdLedRed", lin((0.9, 0.1, 0.05)), rough=0.3, emission=lin((1.0, 0.1, 0.05)), emission_strength=1.0)
    M['paper'] = K.material("CdPaper", lin((0.90, 0.88, 0.80)), rough=0.85, color_var=0.06, dirt=0.2)
    M['paperyel'] = K.material("CdPaperYellow", lin((0.92, 0.84, 0.45)), rough=0.85, color_var=0.06, dirt=0.2)
    M['ink'] = K.material("CdInk", lin((0.05, 0.05, 0.06)), rough=0.6)
    M['redink'] = K.material("CdRedInk", lin((0.60, 0.05, 0.04)), rough=0.6)
    M['red'] = K.material("CdRedPaint", lin((0.66, 0.08, 0.06)), rough=0.5, dirt=0.3)
    M['yellow'] = K.material("CdWarnYellow", lin((0.88, 0.66, 0.08)), rough=0.5, dirt=0.35, wear=0.2)
    M['blue'] = K.material("CdTankBlue", lin((0.14, 0.27, 0.42)), rough=0.56, dirt=0.55, streaks=0.65, ground_dirt=0.35, wear=0.22, wear_color=lin((0.36, 0.42, 0.46)), color_var=0.10)
    M['cork'] = K.material("CdCork", lin((0.55, 0.38, 0.22)), rough=0.95, color_var=0.25, bump=0.4, bump_scale=900.0)
    M['clay'] = K.material("CdClay", lin((0.62, 0.34, 0.20)), rough=0.85, dirt=0.3, color_var=0.1, bump=0.1, bump_scale=300.0)
    M['rubber'] = K.material("CdRubber", lin((0.05, 0.05, 0.05)), rough=0.85)
    M['hose'] = K.material("CdHoseGreen", lin((0.17, 0.31, 0.16)), rough=0.58, dirt=0.55, ground_dirt=0.55, streaks=0.35, color_var=0.10)
    M['gasblue'] = K.material("CdGasBlue", lin((0.16, 0.30, 0.52)), rough=0.5, metal=0.3, dirt=0.3, rust=0.25, wear=0.3)
    M['bag'] = K.material("CdTrashBag", lin((0.035, 0.038, 0.042)), rough=0.30, bump=0.45, bump_scale=30.0, dirt=0.22, ground_dirt=0.18)
    M['mat'] = K.material("CdDoormat", lin((0.30, 0.22, 0.14)), rough=0.98, color_var=0.15, bump=0.5, bump_scale=500.0, dirt=0.3)
    M['cloth_a'] = K.material("CdClothBlue", lin((0.20, 0.32, 0.60)), rough=0.95, color_var=0.08)
    M['cloth_b'] = K.material("CdClothWhite", lin((0.85, 0.84, 0.80)), rough=0.95, color_var=0.06)
    M['cloth_c'] = K.material("CdClothRed", lin((0.62, 0.15, 0.12)), rough=0.95, color_var=0.08)
    M['cloth_d'] = K.material("CdClothYellow", lin((0.85, 0.70, 0.20)), rough=0.95, color_var=0.08)
    M['toyred'] = K.material("CdToyRed", lin((0.85, 0.12, 0.08)), rough=0.4)
    M['toyblue'] = K.material("CdToyBlue", lin((0.10, 0.35, 0.85)), rough=0.4)
    M['toyyel'] = K.material("CdToyYellow", lin((0.95, 0.80, 0.10)), rough=0.4)
    M['seat'] = K.material("CdSeatFabric", lin((0.08, 0.08, 0.09)), rough=0.9, bump=0.2, bump_scale=600.0)
    M['bikered'] = K.material("CdBikeRed", lin((0.50, 0.06, 0.05)), rough=0.4, metal=0.5, dirt=0.3, rust=0.3, wear=0.3)
    return M

M = mats()

# ====================================================================== ARQUITETURA E RUA
def grille_bars(x0, x1, z0, z1, step, mat, t=0.016, spears=True):
    out = []
    n = max(1, int(round((x1 - x0) / step)))
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        out.append(box(x - t / 2, x + t / 2, -t / 2, t / 2, z0, z1, mat))
        if spears: out.append(spear(x, 0, z1, 0.06, mat))
    return out

def build_arch():
    d = {}
    # -------- poste de concreto (circular, 7 m) com braço de aço e luminária pública
    p = [cyl(0, 0, 0.15, 0.17, 0.3, M['concrete'], verts=16, bevel=0.01)]
    for i in range(7):
        z0 = i * 1.0; r = 0.125 - i * 0.008
        p.append(cyl(0, 0, z0 + 0.5, r, 1.0, M['concrete'], verts=14))
    p += [cyl(0, 0, 7.02, 0.08, 0.05, M['concrete'], verts=14)]
    p += [box(-0.06, 0.06, -0.135, -0.11, 2.4, 2.62, M['ironwhite']), text("P-07", 0, -0.137, 2.51, 0.05, M['ink'])]   # plaqueta
    p += [tube((0, 0, 6.6), (0.45, 0, 6.85), 0.03, M['galv']), tube((0.45, 0, 6.85), (1.35, 0, 6.93), 0.03, M['galv'])]
    p += [tube((0, 0, 6.2), (0.45, 0, 6.85), 0.018, M['galv'])]                                         # mão-francesa
    p += [cyl(0, 0, 6.6, 0.11, 0.12, M['galv'], verts=14)]                                               # abraçadeira
    p += [box(1.05, 1.68, -0.15, 0.15, 6.85, 7.0, M['grey'], 0.03), box(1.12, 1.6, -0.12, 0.12, 6.83, 6.85, M['lamp'])]
    p += [box(0.98, 1.08, -0.05, 0.05, 6.88, 6.96, M['grey'])]
    p += [tube((0.05, 0.1, 6.55), (0.2, 0.25, 6.3), 0.008, M['black']), tube((0.2, 0.25, 6.3), (0.0, 0.11, 5.6), 0.008, M['black'])]   # fio
    d['StreetLamp'] = p
    # -------- portão de pedestre (1,0 × 1,75): grade com lanças, fechadura, maçaneta
    g = [box(-0.46, 0.46, -0.02, 0.02, 0.06, 0.1, M['gate']), box(-0.46, 0.46, -0.02, 0.02, 1.62, 1.66, M['gate']), box(-0.46, 0.46, -0.015, 0.015, 0.8, 0.83, M['gate'])]
    g += [box(-0.5, -0.46, -0.025, 0.025, 0.06, 1.66, M['gate']), box(0.46, 0.5, -0.025, 0.025, 0.06, 1.66, M['gate'])]
    g += grille_bars(-0.42, 0.42, 0.1, 1.72, 0.105, M['gate'])
    g += [box(0.36, 0.46, -0.06, -0.02, 0.9, 1.08, M['iron'], 0.004), cyl(0.41, -0.065, 1.03, 0.012, 0.01, M['brass'], axis='Y')]
    g += [box(0.3, 0.42, -0.08, -0.07, 0.98, 1.0, M['chrome'], 0.003)]
    d['PedGate'] = g
    # -------- portão de garagem (3,2 × 1,75), de correr, com travessa e diagonal
    gg = [box(-1.55, 1.55, -0.025, 0.025, 0.06, 0.12, M['gate']), box(-1.55, 1.55, -0.025, 0.025, 1.6, 1.66, M['gate']), box(-1.55, 1.55, -0.02, 0.02, 0.82, 0.86, M['gate'])]
    gg += [box(-1.6, -1.55, -0.03, 0.03, 0.06, 1.66, M['gate']), box(1.55, 1.6, -0.03, 0.03, 0.06, 1.66, M['gate'])]
    gg += grille_bars(-1.5, 1.5, 0.12, 1.72, 0.11, M['gate'])
    gg += [box(-1.52, 1.52, -0.004, 0.004, 0.12, 0.8, M['iron'])]   # chapa na metade de baixo (lambri)
    for x in (-1.2, 1.2): gg.append(cyl(x, 0, 0.04, 0.045, 0.03, M['rust' if False else 'iron'], axis='Y', verts=16))
    gg += [box(1.45, 1.55, -0.07, -0.025, 0.95, 1.12, M['iron'], 0.004)]
    d['GarageGate'] = gg
    # -------- grade de 3 m para cima da mureta
    fg = [box(-1.5, 1.5, -0.02, 0.02, 0.0, 0.04, M['gate']), box(-1.5, 1.5, -0.02, 0.02, 0.98, 1.02, M['gate'])]
    fg += grille_bars(-1.45, 1.45, 0.04, 1.06, 0.12, M['gate'])
    d['FenceGrille'] = fg
    # -------- caixilhos de alumínio de correr + peitoril de granito + grade branca (origem: base do vão, face da parede)
    def window(W, H, name):
        f, t = [], 0.045
        f += [box(-W / 2, W / 2, -0.03, 0.05, 0, t, M['alu']), box(-W / 2, W / 2, -0.03, 0.05, H - t, H, M['alu'])]
        f += [box(-W / 2, -W / 2 + t, -0.03, 0.05, t, H - t, M['alu']), box(W / 2 - t, W / 2, -0.03, 0.05, t, H - t, M['alu'])]
        sw = W / 2 + 0.03
        for k, (x0, yy) in enumerate(((-W / 2 + t, 0.0), (W / 2 - t - sw, 0.025))):   # duas folhas, uma atrás da outra
            f += [box(x0, x0 + sw, yy - 0.012, yy + 0.012, t, t + 0.035, M['alu']), box(x0, x0 + sw, yy - 0.012, yy + 0.012, H - t - 0.035, H - t, M['alu'])]
            f += [box(x0, x0 + 0.035, yy - 0.012, yy + 0.012, t + 0.035, H - t - 0.035, M['alu']), box(x0 + sw - 0.035, x0 + sw, yy - 0.012, yy + 0.012, t + 0.035, H - t - 0.035, M['alu'])]
        f += [box(-0.02, 0.02, -0.035, -0.02, H * 0.45, H * 0.55, M['black'])]           # puxador
        f += [box(-W / 2 - 0.08, W / 2 + 0.08, -0.16, 0.06, -0.035, 0.0, M['granite'], 0.004)]   # peitoril
        # grade branca em arco, presa por fora
        gr = [box(-W / 2 - 0.04, W / 2 + 0.04, -0.1, -0.084, 0.03, 0.05, M['ironwhite']), box(-W / 2 - 0.04, W / 2 + 0.04, -0.1, -0.084, H - 0.02, H, M['ironwhite'])]
        gr += [box(-W / 2 - 0.04, -W / 2 - 0.024, -0.1, -0.084, 0.05, H - 0.02, M['ironwhite']), box(W / 2 + 0.024, W / 2 + 0.04, -0.1, -0.084, 0.05, H - 0.02, M['ironwhite'])]
        n = int(W / 0.12)
        for i in range(1, n):
            x = -W / 2 + W * i / n
            gr.append(box(x - 0.007, x + 0.007, -0.096, -0.088, 0.05, H - 0.02, M['ironwhite']))
        gr += [box(-W / 2, W / 2, -0.098, -0.086, H * 0.5 - 0.01, H * 0.5 + 0.01, M['ironwhite'])]
        for i in range(5):   # arquinhos decorativos no alto
            x = -W / 2 + W * (i + 0.5) / 5
            gr.append(torus(x, -0.092, H - 0.13, W / 10 - 0.01, 0.006, M['ironwhite'], rotation=(math.pi / 2, 0, 0), seg=16, minor=4))
        for (x, z) in ((-W / 2 - 0.03, 0.15), (W / 2 + 0.03, 0.15), (-W / 2 - 0.03, H - 0.12), (W / 2 + 0.03, H - 0.12)):
            gr.append(box(x - 0.012, x + 0.012, -0.1, 0.0, z - 0.012, z + 0.012, M['ironwhite']))   # chumbadores
        d[name] = f + gr
    window(1.2, 1.1, 'WindowFrameL'); window(1.0, 0.9, 'WindowFrameS')
    # -------- folha de porta almofadada (dobradiça em x = 0; a folha vai para -X do Blender = +X do Unity), 0,96 × 2,08
    Wd, Hd, T = 0.96, 2.08, 0.04
    # montantes inteiros; travessas e o montante do meio ENTRE eles (sem faces sobrepostas)
    xi0, xi1 = -Wd + 0.12, -0.12
    lf = [box(-Wd, -Wd + 0.12, -T / 2, T / 2, 0, Hd, M['wood']), box(-0.12, 0, -T / 2, T / 2, 0, Hd, M['wood'])]
    for (z0, z1) in ((0, 0.13), (0.95, 1.07), (1.55, 1.63), (Hd - 0.12, Hd)): lf.append(box(xi0, xi1, -T / 2, T / 2, z0, z1, M['wood']))
    for (z0, z1) in ((0.13, 0.95), (1.07, 1.55), (1.63, Hd - 0.12)): lf.append(box(-Wd / 2 - 0.035, -Wd / 2 + 0.035, -T / 2, T / 2, z0, z1, M['wood']))
    for (z0, z1) in ((0.13, 0.95), (1.07, 1.55), (1.63, Hd - 0.12)):
        for (x0, x1) in ((-Wd + 0.12, -Wd / 2 - 0.035), (-Wd / 2 + 0.035, -0.12)):
            lf.append(box(x0 + 0.01, x1 - 0.01, -T / 2 + 0.012, T / 2 - 0.012, z0 + 0.01, z1 - 0.01, M['wood']))                    # almofada recuada
            lf.append(box(x0 + 0.05, x1 - 0.05, -T / 2 + 0.006, T / 2 - 0.006, z0 + 0.05, z1 - 0.05, M['wood'], 0.006))           # campo em relevo
    for s in (-1, 1):
        y = s * (T / 2 + 0.006)
        lf += [box(-Wd + 0.05, -Wd + 0.1, y - 0.004, y + 0.004, 0.92, 1.18, M['chrome'], 0.003)]          # espelho
        lf += [box(-Wd + 0.06, -Wd + 0.2, y + s * 0.035 - 0.01, y + s * 0.035 + 0.01, 1.04, 1.06, M['chrome'], 0.004)]   # alavanca
        lf += [box(-Wd + 0.065, -Wd + 0.085, y, y + s * 0.035, 1.04, 1.06, M['chrome'])]
    for z in (0.25, 1.05, 1.85): lf.append(cyl(0.004, 0, z, 0.012, 0.1, M['brass'], verts=10))
    d['DoorLeaf'] = lf
    # -------- batente + alisares para o vão de 1,0 × 2,1 (centrado em x; parede de 18 cm em y ∈ [0, 0.18])
    fr = [box(-0.5, -0.47, 0, 0.18, 0, 2.07, M['wood']), box(0.47, 0.5, 0, 0.18, 0, 2.07, M['wood']), box(-0.5, 0.5, 0, 0.18, 2.07, 2.1, M['wood'])]
    for y0, y1 in ((-0.012, 0.0), (0.18, 0.192)):
        fr += [box(-0.57, -0.49, y0, y1, 0, 2.09, M['wood']), box(0.49, 0.57, y0, y1, 0, 2.09, M['wood']), box(-0.57, 0.57, y0, y1, 2.09, 2.17, M['wood'])]
    fr += [box(-0.5, 0.5, -0.02, 0.2, -0.02, 0.0, M['granite'])]   # soleira
    d['DoorFrame'] = fr
    # -------- arandela de varanda (parede)
    pl = [box(-0.06, 0.06, -0.02, 0, 0, 0.2, M['iron'], 0.004), tube((0, -0.02, 0.1), (0, -0.12, 0.14), 0.012, M['iron'])]
    pl += [box(-0.07, 0.07, -0.2, -0.06, 0.05, 0.08, M['iron']), box(-0.07, 0.07, -0.2, -0.06, 0.26, 0.29, M['iron'])]
    for x in (-0.07, 0.07):
        for y in (-0.2, -0.06): pl.append(box(x - 0.006, x + 0.006, y - 0.006, y + 0.006, 0.05, 0.29, M['iron']))
    pl += [box(-0.064, 0.064, -0.194, -0.066, 0.08, 0.26, M['lampoff']), cone(0, -0.13, 0.32, 0.11, 0.02, 0.06, M['iron'], verts=4)]
    d['PorchLamp'] = pl
    # -------- padrão de energia: caixa do medidor (parede)
    mb = [box(-0.17, 0.17, -0.17, 0, 0, 0.48, M['grey'], 0.01), box(-0.12, 0.12, -0.172, -0.168, 0.22, 0.42, M['darkglass'])]
    mb += [cyl(0, -0.16, 0.33, 0.07, 0.01, M['white'], axis='Y', verts=24), box(-0.05, 0.05, -0.167, -0.163, 0.36, 0.38, M['black'])]
    mb += [text("ENERGIA", 0, -0.173, 0.12, 0.035, M['ink']), box(-0.1, 0.1, -0.172, -0.17, 0.06, 0.08, M['yellow'])]
    mb += [tube((0.1, -0.06, 0.48), (0.1, -0.06, 0.9), 0.02, M['grey'])]   # eletroduto
    d['MeterBox'] = mb
    # -------- caixa de correio de pilar (parede)
    cx = [box(-0.15, 0.15, -0.12, 0, 0, 0.32, M['iron'], 0.008), box(-0.11, 0.11, -0.123, -0.118, 0.22, 0.245, M['black'])]
    cx += [text("CARTAS", 0, -0.124, 0.12, 0.03, M['ironwhite'])]
    d['PillarMailbox'] = cx
    # -------- caixa d'água coletiva elevada (torre metálica 5 m + reservatório 15 mil L + escada)
    w = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            w.append(beam((sx * 1.35, sy * 1.35, 0), (sx * 1.15, sy * 1.15, 5.0), 0.1, M['iron']))
            w.append(cbox(sx * 1.35, sy * 1.35, 0.15, 0.4, 0.4, 0.3, M['concrete']))
    for z0, z1 in ((0.4, 2.6), (2.6, 4.9)):
        for (a, b) in (((-1.3, -1.3), (1.3, -1.3)), ((1.3, -1.3), (1.3, 1.3)), ((1.3, 1.3), (-1.3, 1.3)), ((-1.3, 1.3), (-1.3, -1.3))):
            w.append(beam((a[0], a[1], z0), (b[0], b[1], z1), 0.04, M['iron'])); w.append(beam((b[0], b[1], z0), (a[0], a[1], z1), 0.04, M['iron']))
    w.append(box(-1.5, 1.5, -1.5, 1.5, 5.0, 5.12, M['iron']))
    w.append(cyl(0, 0, 5.12 + 0.85, 1.3, 1.7, M['blue'], verts=40))
    for z in (5.5, 6.2): w.append(cyl(0, 0, z, 1.315, 0.06, M['blue'], verts=40))
    w.append(cone(0, 0, 6.82 + 0.15, 1.33, 0.4, 0.3, M['blue'], verts=40)); w.append(cyl(0, 0, 7.15, 0.4, 0.1, M['blue'], verts=24))
    for x in (-0.25, 0.25): w.append(beam((x, -1.6, 0.0), (x, -1.6, 6.9), 0.04, M['galv']))
    for i in range(23): z = 0.3 + i * 0.3; w.append(beam((-0.25, -1.6, z), (0.25, -1.6, z), 0.025, M['galv']))
    w += [tube((0.7, 0.7, 5.0), (0.7, 0.7, 0.0), 0.05, M['grey']), tube((0.7, 0.7, 0.3), (1.6, 0.7, 0.3), 0.05, M['grey'])]
    w += [box(-0.5, 0.5, -1.31, -1.29, 5.6, 5.95, M['ironwhite']), text("RESERVATÓRIO\n15.000 L", 0, -1.315, 5.775, 0.09, M['ink'])]
    d['WaterTower'] = w
    # -------- cancela levantada (gabinete amarelo e preto + braço listrado a 80°)
    cb = [box(-0.18, 0.18, -0.15, 0.15, 0, 1.0, M['yellow'], 0.01), box(-0.19, 0.19, -0.16, 0.16, 1.0, 1.04, M['iron']), box(-0.12, 0.12, -0.152, -0.149, 0.6, 0.85, M['black'])]
    for i in range(4): cb.append(box(-0.181, 0.181, -0.151, 0.151, 0.1 + i * 0.12, 0.16 + i * 0.12, M['black']))
    arm = []
    for i in range(10):
        arm.append(box(0.2 + i * 0.38, 0.2 + (i + 1) * 0.38, -0.035, 0.035, 0.0, 0.08, M['red' if i % 2 else 'white']))
    arm.append(cyl(0.12, 0, 0.04, 0.07, 0.12, M['iron'], axis='Y', verts=16))
    rot(arm, math.radians(-80), 'Y', (0.12, 0, 0.04)); move(arm, (0, -0.2, 0.92))
    d['BoomBarrier'] = cb + arm
    # -------- câmera de segurança (parede)
    cm = [box(-0.06, 0.06, -0.02, 0, -0.06, 0.06, M['white'], 0.005), tube((0, -0.02, 0), (0, -0.14, 0.03), 0.015, M['white'])]
    cam = [box(-0.06, 0.06, -0.36, -0.12, -0.05, 0.05, M['white'], 0.012), box(-0.07, 0.07, -0.38, -0.1, 0.05, 0.065, M['white'])]
    cam += [cyl(0, -0.365, 0, 0.035, 0.02, M['black'], axis='Y', verts=20), cyl(0, -0.376, 0, 0.022, 0.004, M['darkglass'], axis='Y', verts=20)]
    cam += [cyl(0.045, -0.364, 0.035, 0.006, 0.004, M['led_r'], axis='Y', verts=8)]
    rot(cam, math.radians(-18), 'X', (0, -0.14, 0.03)); rot(cam, math.radians(20), 'Z', (0, -0.14, 0.03))
    d['CCTVCam'] = cm + cam
    # -------- placa 10 km/h
    ts = [cyl(0, 0, 1.25, 0.03, 2.5, M['galv'], verts=12), cyl(0, -0.04, 2.2, 0.3, 0.012, M['red'], axis='Y', verts=40)]
    ts += [cyl(0, -0.047, 2.2, 0.24, 0.004, M['white'], axis='Y', verts=40), text("10", 0, -0.0495, 2.23, 0.2, M['ink']), text("km/h", 0, -0.0495, 2.09, 0.06, M['ink'])]
    ts += [box(-0.04, 0.04, -0.035, 0.0, 2.15, 2.25, M['galv'])]
    d['TrafficSign10'] = ts
    # -------- boca de lobo (grelha no chão, com moldura)
    dg = [box(-0.5, 0.5, -0.25, 0.25, -0.05, 0.02, M['concrete'], 0.01), box(-0.42, 0.42, -0.17, 0.17, -0.15, 0.0, M['black'])]
    for i in range(10): x = -0.39 + i * 0.0866; dg.append(box(x - 0.012, x + 0.012, -0.17, 0.17, -0.02, 0.022, M['iron']))
    d['DrainGrate'] = dg
    return finish_group(d)

# ====================================================================== PROPS
def build_props():
    d = {}
    # -------- bancada da guarita, 1,6 × 0,6, só a madeira (o resto é peça à parte, posicionada no Unity)
    t = [box(-0.8, 0.8, -0.3, 0.3, 0.74, 0.78, M['wood'], 0.006)]
    for x in (-0.77, 0.77): t.append(box(x - 0.025, x + 0.025, -0.28, 0.28, 0, 0.74, M['wood']))
    t += [box(-0.75, 0.75, 0.26, 0.28, 0.3, 0.74, M['wood'])]                    # painel de fundo
    t += [box(-0.75, -0.3, -0.28, 0.26, 0.56, 0.72, M['wood']), box(-0.56, -0.48, -0.29, -0.28, 0.62, 0.66, M['chrome'], 0.003)]   # gaveta
    d['GuardDesk2'] = t
    # -------- livro de ocorrências aberto + caneta
    lb = [box(-0.17, 0.0, -0.12, 0.12, 0, 0.012, M['paper'], 0.002), box(0.0, 0.17, -0.12, 0.12, 0, 0.012, M['paper'], 0.002)]
    lb += [box(-0.175, 0.175, -0.125, 0.125, -0.004, 0.0, M['red'])]
    lb += [text("OCORRÊNCIAS", -0.085, 0.09, 0.0125, 0.014, M['ink'], rot=FLAT)]
    lb += [text("02/11 luz caiu de novo\n05/11 estrada vazia,\n   ninguém passa\n09/11 casa 3 vazia,\n   aberta", -0.085, 0.0, 0.0125, 0.0095, M['ink'], rot=FLAT)]
    lb += [text("11/11 homem rondando\n   o muro (?)\n12/11 ...", 0.085, 0.04, 0.0125, 0.0095, M['redink'], rot=FLAT)]
    lb += [tube((0.05, -0.08, 0.018), (0.16, -0.03, 0.018), 0.004, M['black'], verts=8)]
    d['LogBook'] = lb
    # -------- rádio de pilha
    r = [box(-0.14, 0.14, -0.045, 0.045, 0, 0.17, M['black'], 0.012)]
    for i in range(7): r.append(box(-0.12, -0.01, -0.047, -0.044, 0.03 + i * 0.018, 0.038 + i * 0.018, M['grey']))
    r += [box(0.02, 0.12, -0.047, -0.044, 0.09, 0.14, M['paperyel']), box(0.06, 0.064, -0.048, -0.046, 0.09, 0.14, M['red'])]
    r += [cyl(0.04, -0.05, 0.05, 0.018, 0.012, M['chrome'], axis='Y'), cyl(0.1, -0.05, 0.05, 0.018, 0.012, M['chrome'], axis='Y')]
    r += [tube((0.12, 0.02, 0.17), (0.2, 0.05, 0.55), 0.004, M['chrome'], verts=8)]
    r += [box(-0.1, -0.08, -0.01, 0.01, 0.17, 0.21, M['black']), box(0.08, 0.1, -0.01, 0.01, 0.17, 0.21, M['black']), box(-0.1, 0.1, -0.01, 0.01, 0.2, 0.22, M['black'])]
    d['PortableRadio'] = r
    # -------- cadeira giratória
    ch = []
    for i in range(5):
        a = i * 2 * math.pi / 5
        ch.append(beam((0, 0, 0.1), (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.06), 0.035, M['black']))
        ch.append(sphere(math.cos(a) * 0.3, math.sin(a) * 0.3, 0.03, 0.03, M['black'], seg=10))
    ch += [cyl(0, 0, 0.27, 0.025, 0.32, M['chrome'], verts=12), box(-0.24, 0.24, -0.22, 0.24, 0.43, 0.5, M['seat'], 0.025)]
    back = [box(-0.22, 0.22, 0.25, 0.31, 0.55, 0.98, M['seat'], 0.03), beam((0, 0.24, 0.47), (0, 0.29, 0.6), 0.03, M['black'])]
    rot(back, math.radians(-8), 'X', (0, 0.25, 0.5)); ch += back
    for x in (-0.24, 0.24): ch += [beam((x, 0.1, 0.5), (x, 0.1, 0.68), 0.025, M['black']), box(x - 0.03, x + 0.03, -0.1, 0.18, 0.68, 0.71, M['black'])]
    d['GuardChair'] = ch
    # -------- filtro de barro no banquinho
    wf = [box(-0.18, 0.18, -0.18, 0.18, 0.5, 0.54, M['woodpale'])]
    for x in (-0.15, 0.15):
        for y in (-0.15, 0.15): wf.append(box(x - 0.02, x + 0.02, y - 0.02, y + 0.02, 0, 0.5, M['woodpale']))
    wf += [cyl(0, 0, 0.54 + 0.15, 0.14, 0.3, M['clay'], verts=28), cyl(0, 0, 0.84 + 0.12, 0.13, 0.24, M['clay'], verts=28)]
    wf += [cyl(0, 0, 0.84, 0.145, 0.03, M['clay'], verts=28), cyl(0, 0, 1.09, 0.1, 0.03, M['clay'], verts=24), sphere(0, 0, 1.115, 0.025, M['clay'], seg=10)]
    wf += [tube((0, -0.14, 0.6), (0, -0.19, 0.6), 0.01, M['chrome'], verts=8), box(-0.01, 0.01, -0.2, -0.17, 0.6, 0.64, M['chrome'])]
    d['WaterFilter'] = wf
    # -------- quadro de chaves (parede)
    kb = [box(-0.2, 0.2, -0.02, 0, 0, 0.5, M['woodpale'], 0.006), text("CHAVES", 0, -0.021, 0.46, 0.03, M['ink'])]
    cols = [M['red'], M['yellow'], M['toyblue'], M['hose'], M['white']]
    for row in range(3):
        for col in range(5):
            x = -0.15 + col * 0.075; z = 0.36 - row * 0.13
            kb.append(cyl(x, -0.03, z, 0.004, 0.02, M['chrome'], axis='Y', verts=6))
            if (row * 5 + col) % 4 != 3:   # alguns ganchos vazios
                kb.append(box(x - 0.006, x + 0.006, -0.036, -0.03, z - 0.06, z - 0.005, M['brass']))
                kb.append(box(x - 0.018, x + 0.018, -0.036, -0.032, z - 0.1, z - 0.06, cols[(row + col) % 5]))
            kb.append(text(str(row * 5 + col + 1), x, -0.021, z + 0.025, 0.018, M['ink']))
    d['KeyBoard'] = kb
    # -------- quadro de avisos (parede) com bilhetes
    nb = [box(-0.48, 0.48, -0.03, 0, 0, 0.66, M['woodpale'], 0.005), box(-0.44, 0.44, -0.032, -0.029, 0.04, 0.62, M['cork'])]
    notes = [(-0.24, 0.43, 0.3, 0.3, M['paper'], "AVISO\n\nPortão com defeito.\nNão deixar aberto.\n- Síndico", M['ink']),
             (0.17, 0.44, 0.34, 0.26, M['paperyel'], "ATENÇÃO MORADORES\n\nHomem visto rondando\no muro à noite.\nAvisem a portaria!", M['redink']),
             (-0.22, 0.14, 0.32, 0.2, M['paper'], "COMUNICADO\nReunião de condomínio\ncancelada.", M['ink']),
             (0.2, 0.14, 0.26, 0.18, M['paper'], "Vendo bicicleta\ntratar casa 4", M['ink'])]
    for (x, z, w, h, pm, s, im) in notes:
        a = math.radians(random.uniform(-4, 4))
        part = [box(x - w / 2, x + w / 2, -0.035, -0.032, z - h / 2, z + h / 2, pm), text(s, x, -0.0355, z, 0.019, im)]
        part += [cyl(x, -0.04, z + h / 2 - 0.02, 0.008, 0.01, M['toyred'], axis='Y', verts=10)]
        rot(part, a, 'Y', (x, 0, z)); nb += part
    d['NoticeBoard'] = nb
    # -------- abrigo de gás com 2 botijões P13
    gc = [box(-0.5, 0.5, -0.28, 0.28, 0, 0.08, M['concrete'], 0.01)]
    for (a, b) in (((-0.48, -0.26), (0.48, -0.26)), ((-0.48, 0.26), (0.48, 0.26))):
        for z in (0.1, 0.6, 1.15): gc.append(beam((a[0], a[1], z), (b[0], b[1], z), 0.02, M['iron']))
    for x in (-0.48, 0.48):
        for y in (-0.26, 0.26): gc.append(beam((x, y, 0.08), (x, y, 1.2), 0.03, M['iron']))
        for z in (0.1, 0.6, 1.15): gc.append(beam((x, -0.26, z), (x, 0.26, z), 0.02, M['iron']))
    for i in range(16):
        x = -0.45 + i * 0.06
        gc.append(beam((x, -0.26, 0.1), (x, -0.26, 1.15), 0.008, M['iron'])); gc.append(beam((x, 0.26, 0.1), (x, 0.26, 1.15), 0.008, M['iron']))
    gc += [box(-0.5, 0.5, -0.29, 0.29, 1.2, 1.24, M['iron'])]
    for x in (-0.2, 0.2):
        gc += [cyl(x, 0.02, 0.08 + 0.26, 0.17, 0.5, M['gasblue'], verts=24, bevel=0.03), cyl(x, 0.02, 0.62, 0.045, 0.06, M['chrome'], verts=12)]
        gc += [torus(x, 0.02, 0.7, 0.1, 0.012, M['gasblue'], seg=16, minor=6), cyl(x, 0.02, 0.1, 0.15, 0.04, M['gasblue'], verts=24)]
    gc += [box(-0.12, 0.12, -0.3, -0.29, 0.75, 0.9, M['yellow']), text("GÁS", 0, -0.301, 0.825, 0.06, M['ink'])]
    d['GasCage'] = gc
    # -------- varal com roupas (2 postes em T, 2,6 m)
    cl = []
    for x in (-1.3, 1.3):
        cl += [cyl(x, 0, 0.95, 0.025, 1.9, M['galv'], verts=10), beam((x, -0.45, 1.88), (x, 0.45, 1.88), 0.035, M['galv'])]
    for y in (-0.35, 0.0, 0.35): cl.append(tube((-1.3, y, 1.9), (1.3, y, 1.9), 0.003, M['white'], verts=6))
    clothes = [(-0.85, -0.35, 0.55, 0.65, 'cloth_a'), (-0.15, -0.35, 0.45, 0.5, 'cloth_b'), (0.6, -0.35, 0.7, 0.42, 'cloth_c'),
               (-0.6, 0.0, 0.8, 0.5, 'cloth_d'), (0.45, 0.0, 0.5, 0.7, 'cloth_b'), (-0.2, 0.35, 0.4, 0.45, 'cloth_c'), (0.7, 0.35, 0.6, 0.55, 'cloth_a')]
    for (x, y, w, h, m) in clothes:
        sh = box(x - w / 2, x + w / 2, y - 0.004, y + 0.004, 1.9 - h, 1.9, M[m])
        rot([sh], math.radians(random.uniform(-6, 6)), 'X', (x, y, 1.9)); cl.append(sh)
        for px in (x - w / 2 + 0.05, x + w / 2 - 0.05): cl.append(box(px - 0.006, px + 0.006, y - 0.01, y + 0.01, 1.87, 1.93, M['toyblue']))
    d['Clothesline'] = cl
    # -------- bicicleta (ao longo do X), no descanso
    bk = []
    R = 0.31
    for x in (-0.52, 0.52):
        bk += [torus(x, 0, R + 0.02, R, 0.022, M['rubber'], rotation=(math.pi / 2, 0, 0)), torus(x, 0, R + 0.02, R - 0.025, 0.008, M['chrome'], rotation=(math.pi / 2, 0, 0))]
        bk += [cyl(x, 0, R + 0.02, 0.025, 0.1, M['chrome'], axis='Y', verts=12)]
        for i in range(12):
            a = i * math.pi / 6
            bk.append(beam((x, 0, R + 0.02), (x + math.cos(a) * (R - 0.03), 0, R + 0.02 + math.sin(a) * (R - 0.03)), 0.003, M['chrome']))
    hub = (0.0, 0, 0.36); seat = (-0.12, 0, 0.82); head = (0.38, 0, 0.8)
    for a, b in ((hub, seat), (hub, head), (seat, head), (hub, (-0.52, 0, R + 0.02)), (seat, (-0.52, 0, R + 0.02)), (head, (0.52, 0, R + 0.02))):
        bk.append(tube(a, b, 0.017, M['bikered']))
    bk += [tube((0.38, 0, 0.8), (0.4, 0, 0.95), 0.015, M['chrome']), tube((0.4, -0.25, 0.97), (0.4, 0.25, 0.97), 0.012, M['chrome'])]
    for s in (-1, 1): bk.append(cyl(0.4, s * 0.27, 0.97, 0.018, 0.09, M['black'], axis='Y', verts=10))
    bk += [tube((-0.12, 0, 0.82), (-0.14, 0, 0.9), 0.012, M['chrome']), box(-0.26, -0.02, -0.07, 0.07, 0.9, 0.95, M['black'], 0.02)]
    bk += [cyl(0, -0.05, 0.36, 0.09, 0.006, M['chrome'], axis='Y', verts=24), beam((0, -0.06, 0.36), (0.12, -0.06, 0.24), 0.015, M['chrome']), box(0.09, 0.19, -0.11, -0.03, 0.225, 0.24, M['black'])]
    bk += [beam((-0.05, 0.03, 0.36), (-0.15, 0.12, 0.0), 0.015, M['chrome'])]   # descanso
    d['Bicycle'] = bk
    # -------- cadeira de plástico (monobloco)
    pc = [box(-0.22, 0.22, -0.2, 0.22, 0.42, 0.45, M['white'], 0.015)]
    for x in (-0.2, 0.2):
        for y in (-0.18, 0.2): pc.append(beam((x, y, 0.43), (x * 1.12, y * 1.12, 0.0), 0.04, M['white']))
    bk2 = [box(-0.22, 0.22, 0.2, 0.23, 0.45, 0.85, M['white'], 0.01)]
    for x in (-0.12, -0.04, 0.04, 0.12): bk2.append(box(x - 0.012, x + 0.012, 0.195, 0.235, 0.55, 0.78, M['black']))   # vazados
    rot(bk2, math.radians(-12), 'X', (0, 0.21, 0.45)); pc += bk2
    for x in (-0.23, 0.23): pc += [box(x - 0.02, x + 0.02, -0.12, 0.22, 0.62, 0.65, M['white'], 0.008), beam((x, -0.1, 0.44), (x, -0.1, 0.63), 0.03, M['white'])]
    d['PlasticChair'] = pc
    # -------- mesa de plástico
    pt = [cyl(0, 0, 0.71, 0.45, 0.03, M['white'], verts=36, bevel=0.008)]
    for i in range(4):
        a = i * math.pi / 2 + math.pi / 4
        pt.append(beam((math.cos(a) * 0.3, math.sin(a) * 0.3, 0.7), (math.cos(a) * 0.36, math.sin(a) * 0.36, 0.0), 0.045, M['white']))
    d['PlasticTable'] = pt
    # -------- antena parabólica (parede)
    sd = [box(-0.08, 0.08, -0.02, 0, 0, 0.2, M['galv']), tube((0, -0.02, 0.1), (0, -0.35, 0.1), 0.02, M['galv'])]
    dish = [cone(0, -0.42, 0.1, 0.33, 0.06, 0.1, M['white'], axis='-Y', verts=32), tube((0, -0.48, 0.1), (0, -0.75, 0.05), 0.01, M['galv'])]
    dish += [box(-0.03, 0.03, -0.8, -0.74, 0.02, 0.08, M['grey'], 0.008)]
    rot(dish, math.radians(25), 'X', (0, -0.35, 0.1)); sd += dish
    d['SatelliteDish'] = sd
    # -------- capacho
    dm = [box(-0.32, 0.32, -0.21, 0.21, 0, 0.015, M['mat'], 0.004), text("BEM-VINDO", 0, 0, 0.0155, 0.06, M['ink'], rot=FLAT)]
    d['Doormat'] = dm
    # -------- mangueira enrolada no suporte (parede)
    hr = [box(-0.05, 0.05, -0.02, 0, 0.2, 0.36, M['grey']), tube((0, -0.02, 0.3), (0, -0.2, 0.3), 0.02, M['grey'])]
    for i in range(6): hr.append(torus(0, -0.06 - i * 0.025, 0.3, 0.13 + (i % 2) * 0.01, 0.012, M['hose'], rotation=(math.pi / 2, 0, 0), seg=24, minor=6))
    hr += [tube((0.13, -0.1, 0.25), (0.15, -0.12, 0.0), 0.012, M['hose'])]
    hr += [box(-0.04, 0.04, -0.03, 0, 0.42, 0.5, M['chrome']), cyl(0, -0.05, 0.46, 0.012, 0.05, M['chrome'], axis='Y')]   # torneira
    d['HoseReel'] = hr
    # -------- sacos de lixo
    tb = []
    for (x, y, s) in ((0, 0, 1.0), (0.4, 0.08, 0.85), (0.16, 0.36, 0.75)):
        # saco cheio: corpo mole e irregular (bolotas) com smooth shading (sem facetas planas), pescoço amarrado
        tb.append(sphere(x, y, 0.2 * s, 0.22 * s, M['bag'], scale=(1.05, 0.9, 1.0), seg=24))
        for k in range(5):
            a = k * 1.3 + s
            tb.append(sphere(x + math.cos(a) * 0.1 * s, y + math.sin(a) * 0.09 * s, (0.13 + 0.05 * (k % 3)) * s, 0.13 * s, M['bag'], scale=(1.0, 0.9, 0.8), seg=18))
        tb.append(cone(x, y, 0.44 * s, 0.11 * s, 0.025, 0.12 * s, M['bag'], verts=16))
        for sgn in (-1, 1):
            ear = cone(x + sgn * 0.035, y, 0.52 * s, 0.02, 0.035, 0.07, M['bag'], verts=10); rot([ear], math.radians(sgn * 40), 'Y', (x, y, 0.5 * s)); tb.append(ear)
    for o in tb:
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.shade_smooth()
    d['TrashBags'] = tb
    # -------- brinquedos: bola, baldinho e pá
    kt = [sphere(0, 0, 0.11, 0.11, M['toyred'], seg=24), cone(0.35, 0.05, 0.08, 0.09, 0.11, 0.16, M['toyblue'], verts=24)]
    kt += [torus(0.35, 0.05, 0.16, 0.1, 0.006, M['toyyel'], rotation=(0, math.pi / 2, 0), seg=16, minor=4)]
    shovel = [box(0.12, 0.3, -0.25, -0.23, 0.0, 0.015, M['toyyel']), box(0.0, 0.13, -0.26, -0.22, 0.0, 0.08, M['toyyel'])]
    rot(shovel, math.radians(30), 'Z', (0.15, -0.24, 0)); kt += shovel
    d['KidsToys'] = kt
    return finish_group(d)

# ====================================================================== PLACAS DA ESTRADA (2026-12-02)
# Pedido: "as letras estão muito brancas e fluorescentes... faça algo mais natural e que faça sentido na composição do
# asset". O texto deixa de ser TextMeshPro (sem luz, brilhava no escuro) e vira PELÍCULA PINTADA no painel de alumínio:
# assada junto com a sujeira, os escorridos e o desbotado, recebe luz como o resto (só os faróis a acendem de verdade).
BAHN = "C:/Windows/Fonts/bahnschrift.ttf"     # DIN 1451 (a família das placas de estrada)
SIGN_W, SIGN_H = 3.1, 1.45

def rrect_pts(w, h, r, n=6):
    pts = []
    for cx, cz, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n); pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return pts

def _mesh(verts, faces, mat, name="m"):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    return K._finish(ob, mat)

def plate(w, h, r, y0, y1, mat):
    """Chapa de cantos arredondados no plano XZ, de y0 (frente, normal -Y) a y1 (trás)."""
    p = rrect_pts(w, h, r); n = len(p)
    v = [(x, y0, z) for x, z in p] + [(x, y1, z) for x, z in p]
    f = [list(range(n)), list(range(2 * n - 1, n - 1, -1))]
    for i in range(n):
        j = (i + 1) % n; f.append([j, i, n + i, n + j])
    return _mesh(v, f, mat)

def ring(w, h, r, w2, h2, r2, y, mat):
    a, b = rrect_pts(w, h, r), rrect_pts(w2, h2, r2); n = len(a)
    v = [(x, y, z) for x, z in a] + [(x, y, z) for x, z in b]
    return _mesh(v, [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)], mat)

def poly_front(pts, y, mat):
    return _mesh([(x, y, z) for x, z in pts], [list(range(len(pts)))], mat)

def sign_text(s, cx, cz, maxw, maxh, size, mat, y=-0.0026):
    bpy.ops.object.text_add(location=(0, 0, 0), rotation=FRONT)
    ob = bpy.context.active_object
    try: ob.data.font = bpy.data.fonts.load(BAHN, check_existing=True)
    except Exception as e: print("fonte?", e)
    ob.data.body = s; ob.data.size = size; ob.data.extrude = 0.0; ob.data.offset = size * 0.028
    ob.data.align_x = 'CENTER'; ob.data.align_y = 'CENTER'; ob.data.space_line = 1.12; ob.data.resolution_u = 5
    bpy.ops.object.convert(target='MESH'); ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    xs = [v.co.x for v in ob.data.vertices]; zs = [v.co.z for v in ob.data.vertices]
    k = min(1.0, maxw / (max(xs) - min(xs)), maxh / (max(zs) - min(zs)))
    mx, mz = (max(xs) + min(xs)) / 2, (max(zs) + min(zs)) / 2
    for v in ob.data.vertices: v.co = Vector(((v.co.x - mx) * k + cx, y, (v.co.z - mz) * k + cz))
    return K._finish(ob, mat)

def sign_board(film, lines, arrow=False):
    s = [plate(SIGN_W, SIGN_H, 0.07, 0.0, 0.02, M['signalu'])]                           # chapa de alumínio com a dobra
    s += [plate(SIGN_W - 0.01, SIGN_H - 0.01, 0.066, -0.0016, -0.0002, film)]             # película colorida
    s += [ring(SIGN_W - 0.07, SIGN_H - 0.07, 0.05, SIGN_W - 0.13, SIGN_H - 0.13, 0.025, -0.0024, M['filmwhite'])]   # filete
    if arrow:
        # seta para a ESQUERDA de quem lê (Blender -X), à esquerda do nome
        ax, az, L, sh, hw, hl = -1.08, 0.0, 0.62, 0.075, 0.2, 0.26
        pts = [(ax - L / 2, az), (ax - L / 2 + hl, az - hw), (ax - L / 2 + hl, az - sh), (ax + L / 2, az - sh), (ax + L / 2, az + sh), (ax - L / 2 + hl, az + sh), (ax - L / 2 + hl, az + hw)]
        s.append(poly_front(pts[::-1], -0.0026, M['filmwhite']))
        s.append(sign_text(lines, 0.32, 0.0, 2.05, 0.5, 0.42, M['filmwhite']))
    else:
        two = "\n" in lines
        s.append(sign_text(lines, 0.0, 0.0, SIGN_W - 0.42, 1.0 if two else 0.5, 0.42, M['filmwhite']))
    # trilhos de trás (ômega) e os grampos em U que abraçam os postes (posto a 8 cm atrás, x = ±1,1)
    for z in (-0.4, 0.4):
        s.append(box(-1.45, 1.45, 0.02, 0.035, z - 0.03, z + 0.03, M['galv']))
        for x in (-1.1, 1.1):
            for dz in (-0.022, 0.022):
                s += [tube((x - 0.052, 0.035, z + dz), (x - 0.052, 0.132, z + dz), 0.005, M['galv'], 6),
                      tube((x + 0.052, 0.035, z + dz), (x + 0.052, 0.132, z + dz), 0.005, M['galv'], 6),
                      tube((x - 0.056, 0.13, z + dz), (x + 0.056, 0.13, z + dz), 0.005, M['galv'], 6)]
            s.append(cyl(x, -0.0028, z, 0.012, 0.004, M['galv'], axis='Y', verts=10))          # cabeça do parafuso na frente
    return s

def build_signs():
    d = {}
    d['SignCidade40'] = sign_board(M['filmgreen'], "CIDADE  40 km")
    d['SignMirante1800'] = sign_board(M['filmgreen'], "Residencial Mirante  1,8 km\nCIDADE  40 km")
    d['SignFacho'] = sign_board(M['filmbrown'], "Morro do Facho\nEstação Repetidora")
    d['SignMirante400'] = sign_board(M['filmgreen'], "Residencial Mirante  400 m")
    d['SignMiranteEsq'] = sign_board(M['filmgreen'], "Residencial Mirante", arrow=True)
    # poste de tubo galvanizado: origem no TOPO (o Unity enterra o quanto precisar)
    d['SignPost'] = [cyl(0, 0, -2.3, 0.045, 4.6, M['galvold'], verts=14), cyl(0, 0, 0.012, 0.05, 0.024, M['galvold'], verts=14),
                     sphere(0, 0, 0.024, 0.05, M['galvold'], scale=(1, 1, 0.35), seg=14)]
    return finish_group(d)

# ====================================================================== CONDOMÍNIO, SEGUNDA RODADA (2026-12-02)
# Pedido: "da para aumentar a complexidade de riqueza de assets". O que um condomínio pequeno de verdade tem e ainda
# faltava: aquecedor solar e antena no telhado, a rede elétrica (cruzeta com isoladores, transformador, o poste do
# padrão de cada casa), parquinho e quiosque com churrasqueira, lombada e tampas de bueiro na rua, hidrante, espelho
# convexo na saída, abrigo de lixo, lixeiras de coleta seletiva, placa com o nome da rua, caminho de pedras e
# balizadores nos lotes, casinha de cachorro, e a obra parada da casa 3 (carrinho de mão, escada, sacos de cimento).
def build_extra():
    d = {}
    # -------- aquecedor solar: 2 coletores (1 × 2 m) + reservatório térmico. Origem = plano do telhado, no centro dos
    # coletores; "morro acima" do telhado é -Y (o Unity gira a peça na inclinação da água)
    sh = []
    for px in (-0.52, 0.52):
        sh.append(box(px - 0.5, px + 0.5, -1.0, 1.0, 0.05, 0.12, M['alu'], 0.008))
        sh.append(box(px - 0.47, px + 0.47, -0.97, 0.97, 0.12, 0.126, M['solarglass']))
        for i in range(10): sh.append(box(px - 0.43 + i * 0.0955 - 0.004, px - 0.43 + i * 0.0955 + 0.004, -0.92, 0.92, 0.126, 0.1275, M['solarfin']))
        for y in (-0.8, 0.8):
            for x in (px - 0.42, px + 0.42): sh.append(box(x - 0.03, x + 0.03, y - 0.04, y + 0.04, 0.0, 0.05, M['galv']))
    sh += [tube((-1.0, -1.03, 0.085), (1.0, -1.03, 0.085), 0.014, M['copper'], 8), tube((-1.0, 1.03, 0.085), (1.0, 1.03, 0.085), 0.014, M['copper'], 8)]
    sh += [cyl(0, -1.55, 0.44, 0.3, 1.7, M['steel'], axis='X', verts=24), cyl(-0.86, -1.55, 0.44, 0.29, 0.03, M['grey'], axis='X', verts=24), cyl(0.86, -1.55, 0.44, 0.29, 0.03, M['grey'], axis='X', verts=24)]
    for x in (-0.6, 0.6): sh.append(box(x - 0.05, x + 0.05, -1.8, -1.3, 0.0, 0.2, M['galv']))
    sh += [tube((0.98, -1.03, 0.085), (0.75, -1.4, 0.3), 0.014, M['copper'], 8), tube((-0.98, 1.03, 0.085), (-1.08, 0.0, 0.1), 0.014, M['copper'], 8),
           tube((-1.08, 0.0, 0.1), (-1.08, -1.5, 0.25), 0.014, M['copper'], 8), tube((-1.08, -1.5, 0.25), (-0.86, -1.5, 0.3), 0.014, M['copper'], 8),
           tube((0.4, -1.65, 0.72), (0.4, -1.65, 1.0), 0.012, M['copper'], 8)]
    d['SolarHeater'] = sh
    # -------- antena de TV (Yagi) num mastro com base no cume
    an = [box(-0.1, 0.1, -0.1, 0.1, 0, 0.01, M['galv']), tube((0, 0, 0), (0, 0, 2.3), 0.021, M['galv'], 10)]
    an += [tube((0, 0.75, 2.2), (0, -0.85, 2.2), 0.011, M['alu'], 8)]
    for i in range(9):
        y = 0.7 - i * 0.18; L = 0.62 - i * 0.035
        an.append(tube((-L / 2, y, 2.2), (L / 2, y, 2.2), 0.004, M['alu'], 6))
    an += [box(-0.04, 0.04, 0.55, 0.62, 2.16, 2.24, M['black']), tube((0.02, 0.58, 2.16), (0.03, 0.04, 1.9), 0.004, M['black'], 6), tube((0.03, 0.04, 1.9), (0.03, 0.03, 0.0), 0.004, M['black'], 6)]
    an += [tube((0, 0.3, 1.7), (0, -0.3, 1.7), 0.009, M['alu'], 8)]
    for i in range(5): an.append(tube((-0.18, 0.25 - i * 0.12, 1.7), (0.18, 0.25 - i * 0.12, 1.7), 0.003, M['alu'], 6))
    d['TVAntenna'] = an
    # -------- cruzeta de concreto com 3 isoladores de pino (média tensão) + armação secundária com 3 roldanas, 1,25 m
    # abaixo. Origem = eixo do poste na altura da cruzeta; a cruzeta corre em Y (ao longo da rua) do lado +X do poste
    ca = [box(0.08, 0.2, -1.0, 1.0, -0.06, 0.06, M['concrete'], 0.01)]
    for y in (-0.85, 0.0, 0.85):
        ca += [cyl(0.14, y, 0.09, 0.012, 0.07, M['galv'], verts=8), cyl(0.14, y, 0.15, 0.055, 0.04, M['porcelain'], verts=16),
               cyl(0.14, y, 0.185, 0.045, 0.03, M['porcelain'], verts=16), cyl(0.14, y, 0.215, 0.035, 0.03, M['porcelain'], verts=16)]
    ca += [box(0.04, 0.09, -0.06, 0.06, -0.12, 0.12, M['galv']), tube((0.09, -0.6, -0.05), (0.09, 0.0, -0.55), 0.01, M['galv'], 6), tube((0.09, 0.6, -0.05), (0.09, 0.0, -0.55), 0.01, M['galv'], 6)]
    ca += [box(0.08, 0.1, -0.03, 0.03, -1.65, -1.0, M['galv'])]
    for z in (-1.1, -1.3, -1.5): ca += [cyl(0.15, 0, z, 0.035, 0.06, M['porcelain'], axis='Z', verts=14), box(0.09, 0.2, -0.04, 0.04, z - 0.035, z - 0.03, M['galv']), box(0.09, 0.2, -0.04, 0.04, z + 0.03, z + 0.035, M['galv'])]
    d['PoleCrossArm'] = ca
    # -------- transformador de poste (origem = eixo do poste, tanque do lado +X)
    tr = [cyl(0.45, 0, 0, 0.3, 0.9, M['transformer'], verts=24), cyl(0.45, 0, 0.47, 0.31, 0.04, M['transformer'], verts=24)]
    for i in range(12):
        a = i * 2 * math.pi / 12
        if abs(math.cos(a) + 1) < 0.3: continue
        tr.append(box(0.45 + math.cos(a) * 0.3 - 0.008, 0.45 + math.cos(a) * 0.3 + 0.008, math.sin(a) * 0.3 - 0.05, math.sin(a) * 0.3 + 0.05, -0.35, 0.3, M['transformer']))
    for y in (-0.15, 0.0, 0.15): tr += [cyl(0.45 + 0.1, y, 0.56, 0.03, 0.12, M['porcelainbrown'], verts=12), cyl(0.45 + 0.1, y, 0.64, 0.04, 0.02, M['porcelainbrown'], verts=12)]
    tr += [box(0.08, 0.16, -0.25, 0.25, 0.2, 0.28, M['galv']), box(0.08, 0.16, -0.25, 0.25, -0.3, -0.22, M['galv']), box(0.36, 0.54, -0.16, 0.16, 0.05, 0.25, M['yellow'])]
    d['PoleTransformer'] = tr
    # -------- poste do padrão (eletroduto galvanizado com a curva na ponta) — sobe do bloco do padrão até 5,3 m
    sm = [tube((0, 0, 0), (0, 0, 3.4), 0.03, M['galvold'], 10), tube((0, 0, 3.4), (0, -0.12, 3.5), 0.03, M['galvold'], 10), cyl(0, -0.15, 3.5, 0.035, 0.06, M['black'], axis='Y', verts=10)]
    sm += [cyl(0, 0.0, 3.2, 0.03, 0.04, M['porcelain'], axis='Y', verts=10), box(-0.02, 0.02, 0.0, 0.05, 3.18, 3.22, M['galv'])]
    d['ServiceMast'] = sm
    # -------- balanço (estrutura em A, 2 assentos)
    sw = [tube((-1.3, 0, 2.2), (1.3, 0, 2.2), 0.04, M['playyellow'], 12)]
    for x in (-1.3, 1.3):
        sw += [tube((x, -0.75, 0), (x, 0, 2.2), 0.035, M['playred'], 10), tube((x, 0.75, 0), (x, 0, 2.2), 0.035, M['playred'], 10)]
    for x in (-0.6, 0.6):
        for dx in (-0.22, 0.22): sw.append(tube((x + dx, 0, 2.17), (x + dx, 0, 0.47), 0.006, M['galv'], 6))
        sw += [box(x - 0.25, x + 0.25, -0.09, 0.09, 0.43, 0.47, M['rubber'], 0.01)]
    d['SwingSet'] = sw
    # -------- escorregador
    sl = []
    for x in (-0.3, 0.3):
        sl += [tube((x, 0.9, 0), (x, 0.55, 1.7), 0.025, M['playblue'], 10)]
        for y in (-0.25, 0.25): sl.append(tube((x, y, 0), (x, y, 1.7), 0.03, M['playblue'], 10))
    for i in range(5): sl.append(tube((-0.3, 0.86 - i * 0.07, 0.25 + i * 0.3), (0.3, 0.86 - i * 0.07, 0.25 + i * 0.3), 0.015, M['galv'], 8))
    sl += [box(-0.32, 0.32, -0.3, 0.3, 1.2, 1.25, M['woodpale'])]
    for x in (-0.3, 0.3): sl.append(tube((x, -0.25, 1.25), (x, 0.25, 1.25), 0.02, M['playblue'], 8))
    chute = [box(-0.25, 0.25, 0, 2.6, -0.01, 0.01, M['playyellow']), box(-0.27, -0.25, 0, 2.6, 0, 0.1, M['playyellow']), box(0.25, 0.27, 0, 2.6, 0, 0.1, M['playyellow'])]
    xform(chute, Matrix.Translation(Vector((0, -0.3, 1.22))) @ Matrix.Rotation(math.radians(27.5), 4, "X") @ Matrix.Rotation(math.pi, 4, 'Z'))
    sl += chute
    d['Slide'] = sl
    # -------- caixa de areia do parquinho (5 × 4, borda de madeira)
    sb = [box(-2.5, 2.5, -2.0, 2.0, -0.05, 0.08, M['sand'])]
    for (x0, x1, y0, y1) in ((-2.6, 2.6, -2.1, -1.95), (-2.6, 2.6, 1.95, 2.1), (-2.6, -2.45, -2.1, 2.1), (2.45, 2.6, -2.1, 2.1)):
        sb.append(box(x0, x1, y0, y1, -0.05, 0.22, M['woodpale'], 0.01))
    d['SandBox'] = sb
    # -------- quiosque com churrasqueira (4 × 4, telhado de 4 águas em telha)
    k = [box(-2.1, 2.1, -2.1, 2.1, 0, 0.12, M['concrete'], 0.01)]
    for x in (-1.85, 1.85):
        for y in (-1.85, 1.85): k.append(box(x - 0.08, x + 0.08, y - 0.08, y + 0.08, 0.12, 2.45, M['wood']))
    for (x0, x1, y0, y1) in ((-1.95, 1.95, -1.95, -1.79), (-1.95, 1.95, 1.79, 1.95), (-1.95, -1.79, -1.95, 1.95), (1.79, 1.95, -1.95, 1.95)):
        k.append(box(x0, x1, y0, y1, 2.35, 2.55, M['wood']))
    rf = 2.55; R = 2.55; apex = 3.6
    k.append(_mesh([(-R, -R, rf), (R, -R, rf), (R, R, rf), (-R, R, rf), (0, 0, apex)], [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4], [3, 2, 1, 0]], M['rooftile']))
    k.append(cyl(0, 0, apex, 0.06, 0.12, M['rooftile'], verts=10))
    # churrasqueira de tijolo no fundo (+Y), com a coifa e a chaminé
    k += [box(-0.8, 0.8, 1.3, 1.95, 0.12, 0.95, M['brick']), box(-0.85, 0.85, 1.25, 1.98, 0.95, 1.0, M['granite']), box(-0.6, 0.6, 1.4, 1.9, 1.0, 1.25, M['soot']),
          box(-0.8, 0.8, 1.3, 1.95, 1.25, 1.4, M['brick']), box(-0.8, -0.6, 1.3, 1.95, 1.0, 1.25, M['brick']), box(0.6, 0.8, 1.3, 1.95, 1.0, 1.25, M['brick'])]
    k.append(_mesh([(-0.8, 1.3, 1.4), (0.8, 1.3, 1.4), (0.8, 1.95, 1.4), (-0.8, 1.95, 1.4), (-0.25, 1.5, 2.0), (0.25, 1.5, 2.0), (0.25, 1.9, 2.0), (-0.25, 1.9, 2.0)],
                   [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], M['brick']))
    k += [box(-0.25, 0.25, 1.5, 1.9, 2.0, 3.75, M['brick']), box(-0.3, 0.3, 1.45, 1.95, 3.75, 3.82, M['concrete'])]
    k += [tube((-0.55, 1.45, 1.03), (0.55, 1.45, 1.03), 0.006, M['galv'], 6), tube((-0.55, 1.6, 1.03), (0.55, 1.6, 1.03), 0.006, M['galv'], 6)]
    # mesa de concreto com bancos
    k += [box(-0.12, 0.12, -0.5, 0.5, 0.12, 0.74, M['concrete']), box(-0.5, 0.5, -1.0, 1.0, 0.74, 0.8, M['granite'], 0.01)]
    for x in (-0.85, 0.85): k += [box(x - 0.1, x + 0.1, -0.4, 0.4, 0.12, 0.42, M['concrete']), box(x - 0.2, x + 0.2, -0.95, 0.95, 0.42, 0.47, M['granite'], 0.01)]
    d['Kiosk'] = k
    # -------- lombada (7,8 m na largura da rua) com as faixas amarelas
    bump = []
    prof = [(-0.75, 0.0), (-0.3, 0.08), (0.3, 0.08), (0.75, 0.0)]
    v = [(x, y, z) for x in (-3.9, 3.9) for (y, z) in prof]
    bump.append(_mesh(v, [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [4, 5, 6, 7][::-1], [0, 1, 2, 3]], M['asphalt']))
    for i in range(9):
        x = -3.5 + i * 0.875
        bump.append(_mesh([(x - 0.18, -0.55, 0.0605), (x + 0.18, -0.55, 0.0605), (x + 0.18 + 0.0, -0.3, 0.0815), (x - 0.18, -0.3, 0.0815)][::-1], [[0, 1, 2, 3]], M['paintyellow']))
        bump.append(box(x - 0.18, x + 0.18, -0.3, 0.3, 0.08, 0.0815, M['paintyellow']))
        bump.append(_mesh([(x - 0.18, 0.3, 0.0815), (x + 0.18, 0.3, 0.0815), (x + 0.18, 0.55, 0.0605), (x - 0.18, 0.55, 0.0605)][::-1], [[0, 1, 2, 3]], M['paintyellow']))
    d['SpeedBump'] = bump
    # -------- tampa de bueiro (ferro fundido) no aro de concreto
    mh = [box(-0.5, 0.5, -0.5, 0.5, -0.04, 0.0, M['concrete'], 0.01), cyl(0, 0, 0.006, 0.36, 0.012, M['castiron'], verts=32)]
    for i in range(7): mh.append(box(-0.3 + i * 0.1 - 0.012, -0.3 + i * 0.1 + 0.012, -0.3, 0.3, 0.012, 0.018, M['castiron']))
    mh.append(torus(0, 0, 0.014, 0.33, 0.012, M['castiron'], seg=32, minor=6))
    d['Manhole'] = mh
    # -------- hidrante de coluna (vermelho), com duas saídas e o tampão
    hy = [cyl(0, 0, 0.03, 0.16, 0.06, M['castiron'], verts=20), cyl(0, 0, 0.4, 0.1, 0.7, M['hydrant'], verts=20), cyl(0, 0, 0.78, 0.115, 0.06, M['hydrant'], verts=20),
          sphere(0, 0, 0.82, 0.1, M['hydrant'], scale=(1, 1, 0.6)), cyl(0, 0, 0.9, 0.025, 0.05, M['hydrant'], verts=5)]
    for x in (-1, 1): hy += [cyl(x * 0.14, 0, 0.55, 0.045, 0.1, M['hydrant'], axis='X', verts=16), cyl(x * 0.2, 0, 0.55, 0.05, 0.03, M['castiron'], axis='X', verts=6)]
    hy += [cyl(0, -0.15, 0.45, 0.06, 0.12, M['hydrant'], axis='Y', verts=16), cyl(0, -0.22, 0.45, 0.065, 0.03, M['castiron'], axis='Y', verts=6)]
    d['Hydrant'] = hy
    # -------- espelho convexo na saída
    cm = [cyl(0, 0, 1.3, 0.035, 2.6, M['galvold'], verts=10), box(-0.04, 0.04, -0.12, 0.0, 2.45, 2.52, M['galv'])]
    mir = [cyl(0, 0, 0, 0.42, 0.06, M['orange'], axis='Y', verts=32), sphere(0, -0.03, 0, 0.39, M['mirror'], scale=(1, 0.18, 1), seg=28), torus(0, -0.035, 0, 0.4, 0.02, M['orange'], rotation=(math.pi / 2, 0, 0), seg=32, minor=6)]
    xform(mir, Matrix.Translation(Vector((0, -0.18, 2.55))) @ Matrix.Rotation(math.radians(12), 4, 'X'))
    d['ConvexMirror'] = cm + mir
    # -------- abrigo de lixo de alvenaria (frente -Y) com as portas de grade
    ts = [box(-1.2, 1.2, -0.6, 0.6, 0.0, 0.08, M['concrete']), box(-1.2, 1.2, 0.48, 0.6, 0.08, 1.5, M['plaster']), box(-1.2, -1.08, -0.6, 0.6, 0.08, 1.5, M['plaster']),
          box(1.08, 1.2, -0.6, 0.6, 0.08, 1.5, M['plaster']), box(-0.06, 0.06, -0.6, 0.48, 0.08, 1.5, M['plaster']), box(-1.28, 1.28, -0.68, 0.68, 1.5, 1.6, M['concrete'], 0.01)]
    for (x0, x1) in ((-1.06, -0.08), (0.08, 1.06)):
        ts += [box(x0, x1, -0.6, -0.57, 0.12, 0.16, M['ironwhite']), box(x0, x1, -0.6, -0.57, 1.38, 1.42, M['ironwhite'])]
        ts += [box(x0, x0 + 0.03, -0.6, -0.57, 0.12, 1.42, M['ironwhite']), box(x1 - 0.03, x1, -0.6, -0.57, 0.12, 1.42, M['ironwhite'])]
        ts += move(grille_bars(x0 + 0.06, x1 - 0.06, 0.16, 1.38, 0.09, M['ironwhite'], t=0.014, spears=False), (0, -0.585, 0))
    ts += [text("LIXO", 0.0, -0.61, 1.55, 0.07, M['ink'])]
    d['TrashShelter'] = ts
    # -------- lixeiras de coleta seletiva (4 cores) na armação
    rb = [tube((-1.15, 0, 0), (-1.15, 0, 1.05), 0.025, M['galv'], 8), tube((1.15, 0, 0), (1.15, 0, 1.05), 0.025, M['galv'], 8), tube((-1.15, 0, 0.95), (1.15, 0, 0.95), 0.02, M['galv'], 8)]
    for i, (mk, lab) in enumerate((('recblue', "PAPEL"), ('recred', "PLÁSTICO"), ('recgreen', "VIDRO"), ('recyellow', "METAL"))):
        x = -0.83 + i * 0.555
        rb += [cone(x, 0, 0.62, 0.2, 0.24, 0.6, M[mk], verts=20), cyl(x, 0, 0.94, 0.25, 0.04, M[mk], verts=20), box(x - 0.11, x + 0.11, -0.27, -0.2, 0.9, 0.94, M[mk])]
        rb += [text(lab, x, -0.225, 0.72, 0.045, M['filmwhite'])]
    d['RecycleBins'] = rb
    # -------- placa com o nome da rua (lâmina azul)
    sn = [tube((0, 0, 0), (0, 0, 2.7), 0.03, M['galvold'], 10)]
    sn += [box(-0.45, 0.45, -0.012, 0.012, 2.5, 2.7, M['streetblue'], 0.004), text("R. DAS ACÁCIAS", 0, -0.0135, 2.6, 0.085, M['filmwhite'])]
    sn += [text("R. DAS ACÁCIAS", 0, 0.0135, 2.6, 0.085, M['filmwhite'], rot=(math.pi / 2, 0, math.pi))]
    d['StreetNameSign'] = sn
    # -------- caminho de pedras (do portãozinho até o degrau da varanda: 4,4 m para -Y, desviando 0,7 m para -X)
    wk = []
    for i in range(7):
        t = (i + 0.5) / 7; y = -0.15 - t * 4.2; x = -0.7 * t + (0.06 if i % 2 else -0.06)
        o = box(x - 0.3, x + 0.3, y - 0.21, y + 0.21, -0.02, 0.035, M['flagstone'], 0.012)
        rot([o], math.radians(random.uniform(-9, 9)), 'Z', (x, y, 0)); wk.append(o)
    d['Walkway'] = wk
    # -------- balizador de jardim (luz quente fraca)
    bo = [cyl(0, 0, 0.22, 0.045, 0.44, M['iron'], verts=12), cyl(0, 0, 0.48, 0.05, 0.08, M['lamp'], verts=12), cyl(0, 0, 0.535, 0.065, 0.03, M['iron'], verts=12)]
    d['Bollard'] = bo
    # -------- casinha de cachorro + vasilha
    dh = [box(-0.45, 0.45, -0.55, 0.55, 0.0, 0.06, M['woodpale'])]
    dh += [box(-0.45, -0.42, -0.55, 0.55, 0.06, 0.65, M['woodpale']), box(0.42, 0.45, -0.55, 0.55, 0.06, 0.65, M['woodpale']), box(-0.45, 0.45, 0.52, 0.55, 0.06, 0.65, M['woodpale'])]
    dh += [box(-0.45, -0.17, -0.55, -0.52, 0.06, 0.65, M['woodpale']), box(0.17, 0.45, -0.55, -0.52, 0.06, 0.65, M['woodpale']), box(-0.17, 0.17, -0.55, -0.52, 0.5, 0.65, M['woodpale'])]
    for sy in (-0.565, 0.565):
        dh.append(_mesh([(-0.45, sy, 0.65), (0.45, sy, 0.65), (0, sy, 0.95)], [[0, 1, 2] if sy < 0 else [2, 1, 0]], M['woodpale']))
    for sx in (-1, 1):
        o = box(0, 0.6, -0.62, 0.62, -0.015, 0.015, M['roofgreen']) if sx > 0 else box(-0.6, 0, -0.62, 0.62, -0.015, 0.015, M['roofgreen'])
        rot([o], math.radians(33.7 * sx), 'Y'); move([o], (0, 0, 0.965)); dh.append(o)
    dh += [text("BOB", 0, -0.57, 0.57, 0.05, M['ink'])]
    dh += [cyl(0.7, -0.5, 0.04, 0.11, 0.08, M['steel'], verts=20), cyl(0.7, -0.5, 0.075, 0.09, 0.005, M['water'], verts=20)]
    d['DogHouse'] = dh
    # -------- obra parada: carrinho de mão, escada encostada (origem no pé da parede, sai para -Y), sacos de cimento
    wb = [_mesh([(-0.32, -0.45, 0.28), (0.32, -0.45, 0.28), (0.32, 0.25, 0.28), (-0.32, 0.25, 0.28), (-0.18, -0.3, 0.6), (0.18, -0.3, 0.6), (0.3, 0.45, 0.6), (-0.3, 0.45, 0.6)],
                [[0, 1, 2, 3], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]], M['iron'])]
    wb += [cyl(0, -0.62, 0.19, 0.19, 0.08, M['rubber'], axis='X', verts=20), cyl(0, -0.62, 0.19, 0.06, 0.09, M['galv'], axis='X', verts=12)]
    for x in (-0.25, 0.25): wb += [tube((x * 0.5, -0.62, 0.19), (x, 0.3, 0.45), 0.017, M['iron'], 8), tube((x, 0.3, 0.45), (x * 1.1, 0.95, 0.6), 0.017, M['iron'], 8), tube((x * 1.1, 0.95, 0.6), (x * 1.1, 1.1, 0.62), 0.02, M['black'], 8), tube((x, 0.3, 0.45), (x, 0.4, 0.0), 0.015, M['iron'], 8)]
    wb += [box(-0.28, 0.28, -0.38, 0.2, 0.3, 0.42, M['cementdust'])]
    d['Wheelbarrow'] = wb
    ld = []
    for x in (-0.22, 0.22): ld.append(tube((x, -0.95, 0.0), (x, -0.06, 2.95), 0.022, M['alu'], 8))
    for i in range(10):
        t = (i + 0.6) / 10.5; ld.append(tube((-0.22, -0.95 + t * 0.89, t * 2.95), (0.22, -0.95 + t * 0.89, t * 2.95), 0.014, M['alu'], 8))
    d['Ladder'] = ld
    cb = [box(-0.6, 0.6, -0.5, 0.5, 0, 0.12, M['woodpale'])]
    for i, (x, y, z, a) in enumerate(((-0.27, -0.22, 0.12, 4), (0.27, -0.2, 0.12, -3), (-0.27, 0.24, 0.12, 2), (0.28, 0.23, 0.12, -5), (0.0, 0.0, 0.25, 85), (0.02, 0.03, 0.38, 91))):
        bag = cbox(x, y, z + 0.065, 0.5, 0.4, 0.13, M['cementbag'], 0.03); rot([bag], math.radians(a), 'Z', (x, y, 0)); cb.append(bag)
    d['CementBags'] = cb
    return finish_group(d)


# ====================================================================== RODADA 3 (2026-12-02): VIDA NO CONDOMÍNIO + TRILHAS
def rock(x, y, z, r, mat, scale=(1, 1, 0.6), jitter=0.22, seed=0, sub=3):
    """Pedra: icosfera achatada com os vértices puxados ao acaso (base afundada abaixo de z)."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=(0, 0, 0))
    ob = bpy.context.active_object
    rr = random.Random(seed)
    for v in ob.data.vertices:
        from mathutils import noise as _nz
        off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
        k = 1.0 + jitter * (_nz.noise(v.co / r * 1.3 + off) * 1.4 + 0.35 * _nz.noise(v.co / r * 4.0 + off))
        v.co = Vector((v.co.x * k * scale[0], v.co.y * k * scale[1], v.co.z * k * scale[2]))
        if v.co.z < -r * scale[2] * 0.35: v.co.z = -r * scale[2] * 0.35      # base plana (assenta no chão)
    ob.location = (x, y, z)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.shade_smooth()
    return K._finish(ob, mat)

def build_life():
    d = {}
    # -------- vassoura de piaçava (ORIGEM NA PEGADA da mão de cima; cabo em +Z, cepo embaixo). Comprimento 1,32 m
    br = [tube((0, 0, 0.32), (0, 0, -0.95), 0.0135, M['woodpale'], 10), cyl(0, 0, 0.33, 0.016, 0.02, M['grey'], verts=10)]
    br += [box(-0.15, 0.15, -0.03, 0.03, -1.0, -0.94, M['wood'], 0.006), cyl(0, 0, -0.93, 0.02, 0.03, M['grey'], verts=10)]
    for i in range(26):     # tufos de piaçava abertos em leque
        x = -0.14 + i * 0.0112; ang = x * 1.1
        o = box(x - 0.005, x + 0.005, -0.026, 0.026, -1.17, -0.99, M['straw'])
        rot([o], ang * 0.35, 'Y', (x, 0, -0.99)); br.append(o)
    d['Broom'] = br
    # -------- pedras de borda de trilha (3 variações, ~40-70 cm, claras: pegam o luar e desenham a beira)
    for k, (n, r, sc) in enumerate((("TrailStoneA", 0.32, (1.3, 0.9, 0.55)), ("TrailStoneB", 0.24, (1.0, 1.15, 0.7)), ("TrailStoneC", 0.36, (1.5, 1.0, 0.45)))):
        parts = [rock(0, 0, 0.0, r, M['rock'], sc, seed=11 + k)]
        if k != 1: parts.append(rock(r * 1.25, r * 0.4, 0.0, r * 0.45, M['rock'], (1.0, 1.0, 0.7), seed=31 + k, sub=2))
        if k == 2: parts.append(rock(-r * 1.1, -r * 0.5, 0.0, r * 0.35, M['rock'], (1.2, 0.9, 0.6), seed=41, sub=2))
        d[n] = parts
    # -------- tronco caído (2,6 m, ao longo de X) com toco de galho
    lg = [cyl(0, 0, 0.16, 0.17, 2.6, M['bark'], axis='X', verts=14), cyl(-1.3, 0, 0.16, 0.15, 0.02, M['logend'], axis='X', verts=14), cyl(1.3, 0, 0.16, 0.15, 0.02, M['logend'], axis='X', verts=14)]
    lg += [tube((0.4, 0, 0.25), (0.62, -0.28, 0.48), 0.045, M['bark'], 8), tube((-0.7, 0.05, 0.27), (-0.85, 0.3, 0.42), 0.035, M['bark'], 8)]
    d['TrailLog'] = lg
    # -------- poste de trilha: mourão de eucalipto 1,7 m com braço e lampião de chapa (lâmpada fraca); origem na base
    tp = [cyl(0, 0, 0.85, 0.06, 1.7, M['bark'], verts=10), cyl(0, 0, 1.705, 0.055, 0.01, M['logend'], verts=10)]
    tp += [box(-0.02, 0.02, -0.04, -0.42, 1.56, 1.6, M['woodpale']), tube((0, -0.04, 1.4), (0, -0.3, 1.56), 0.012, M['woodpale'], 6)]
    tp += [tube((0, -0.38, 1.56), (0, -0.38, 1.5), 0.004, M['iron'], 6), cone(0, -0.38, 1.48, 0.075, 0.03, 0.05, M['iron'], verts=16),
           cyl(0, -0.38, 1.415, 0.045, 0.08, M['lamp'], verts=14), cyl(0, -0.38, 1.37, 0.05, 0.012, M['iron'], verts=14)]
    for a in range(4):
        t = a * math.pi / 2; tp.append(tube((math.cos(t) * 0.05, -0.38 + math.sin(t) * 0.05, 1.37), (math.cos(t) * 0.05, -0.38 + math.sin(t) * 0.05, 1.46), 0.003, M['iron'], 4))
    tp += [tube((0.04, -0.04, 1.4), (0.04, 0.02, 0.0), 0.005, M['black'], 6)]       # fio descendo pelo mourão
    d['TrailLantern'] = tp
    # -------- ferramentas de jardim encostadas (origem no pé da parede, saem para -Y): rastelo, enxada, pá
    gt = []
    for x, head in ((-0.25, 'rake'), (0.0, 'hoe'), (0.25, 'spade')):
        gt.append(tube((x, -0.42, 0.0), (x + 0.03, -0.03, 1.45), 0.014, M['woodpale'], 8))
        if head == 'rake':
            gt.append(box(x - 0.2, x + 0.2, -0.47, -0.42, 0.04, 0.07, M['iron']))
            for i in range(12): gt.append(box(x - 0.19 + i * 0.0345 - 0.003, x - 0.19 + i * 0.0345 + 0.003, -0.5, -0.46, -0.04, 0.05, M['iron']))
        elif head == 'hoe':
            gt.append(box(x - 0.11, x + 0.11, -0.52, -0.43, 0.0, 0.14, M['iron'], 0.004))
        else:
            gt.append(box(x - 0.1, x + 0.1, -0.46, -0.43, -0.02, 0.26, M['steelold'], 0.01)); gt.append(box(x - 0.09, x + 0.09, -0.48, -0.41, 1.45, 1.49, M['black']))
    d['GardenTools'] = gt
    # -------- regador de plástico verde
    wc = [cyl(0, 0, 0.14, 0.12, 0.28, M['hose'], verts=20), cyl(0, 0, 0.285, 0.05, 0.015, M['hose'], verts=14), tube((0.1, 0, 0.08), (0.32, 0, 0.3), 0.017, M['hose'], 8),
          cone(0.34, 0, 0.32, 0.022, 0.04, 0.05, M['hose'], axis='X', verts=12), tube((-0.12, 0, 0.26), (-0.06, 0, 0.34), 0.014, M['hose'], 8), tube((-0.06, 0, 0.34), (0.05, 0, 0.3), 0.014, M['hose'], 8)]
    d['WateringCan'] = wc
    # -------- vasos de barro agrupados (3 tamanhos) com terra
    pc = []
    for x, y, r, h in ((0, 0, 0.2, 0.36), (0.38, 0.1, 0.15, 0.26), (0.16, -0.32, 0.12, 0.2)):
        pc += [cone(x, y, h / 2, r * 0.72, r, h, M['clay'], verts=20), cyl(x, y, h + 0.015, r + 0.015, 0.03, M['clay'], verts=20), cyl(x, y, h - 0.02, r * 0.95, 0.01, M['soil'], verts=20)]
    d['PotCluster'] = pc
    # -------- rede de varanda (entre dois ganchos a 3,0 m; origem no meio, no chão) — listrada
    hm = []
    # pano: grade (u ao longo, v na largura) que cai em catenária e se fecha nas pontas; listras = colunas alternadas
    NU, NV = 24, 8
    def HP(u, v):
        w = 0.44 * math.sin(math.pi * (0.06 + 0.88 * u)) ** 0.6          # estreita nas pontas (junta nos punhos)
        y = (v - 0.5) * 2 * w
        z = 1.55 - 0.72 * math.sin(math.pi * u) + 0.10 * ((v - 0.5) * 2) ** 2 * math.sin(math.pi * u)   # cocho na largura
        return (-1.1 + 2.2 * u, y, z)
    for stripe in range(2):
        verts, faces = [], []
        for i in range(NU):
            if (i // 3) % 2 != stripe: continue
            for j in range(NV):
                # Dois lados separados por 6 mm (evita faces coplanares que assam preto puro no Cycles!)
                b = len(verts)
                for (uu, vv) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    px, py, pz = HP(uu / NU, vv / NV)
                    verts.append((px, py, pz))
                faces.append([b, b + 1, b + 2, b + 3])
                b2 = len(verts)
                for (uu, vv) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    px, py, pz = HP(uu / NU, vv / NV)
                    verts.append((px, py, pz - 0.006))
                faces.append([b2 + 3, b2 + 2, b2 + 1, b2])
        o_hm = _mesh(verts, faces, M['hammock_a' if stripe == 0 else 'hammock_b'], "Rede")
        bpy.ops.object.select_all(action='DESELECT'); o_hm.select_set(True); bpy.context.view_layer.objects.active = o_hm
        bpy.ops.object.shade_smooth()
        hm.append(o_hm)
    for sx in (-1, 1):
        for vv in (0.0, 0.25, 0.5, 0.75, 1.0):
            px, py, pz = HP(0.0 if sx < 0 else 1.0, vv)
            hm.append(tube((px, py, pz), (sx * 1.48, 0.0, 1.75), 0.004, M['rope'], 4))
        hm.append(tube((sx * 1.48, 0, 1.75), (sx * 1.5, 0, 1.78), 0.012, M['iron'], 6))
    d['Hammock'] = hm
    # -------- lixeira de rodas 120 L (cinza, tampa verde)
    wb = [_mesh([(-0.24, -0.27, 0.05), (0.24, -0.27, 0.05), (0.24, 0.25, 0.05), (-0.24, 0.25, 0.05), (-0.28, -0.31, 1.0), (0.28, -0.31, 1.0), (0.28, 0.3, 1.0), (-0.28, 0.3, 1.0)],
                [[0, 3, 2, 1], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], M['grey'])]
    wb += [box(-0.3, 0.3, -0.34, 0.33, 1.0, 1.05, M['recgreen'], 0.01), box(-0.22, 0.22, 0.3, 0.36, 0.92, 0.98, M['recgreen'])]
    wb += [cyl(-0.2, 0.28, 0.08, 0.08, 0.05, M['rubber'], axis='X', verts=16), cyl(0.2, 0.28, 0.08, 0.08, 0.05, M['rubber'], axis='X', verts=16), tube((-0.25, 0.28, 0.08), (0.25, 0.28, 0.08), 0.012, M['galv'], 6)]
    d['WheelieBin'] = wb
    # -------- tanque de lavar roupa de concreto sobre pé (encostado na parede: origem atrás, embaixo)
    ls = [box(-0.32, 0.32, -0.6, 0.0, 0.0, 0.08, M['concrete']), box(-0.22, 0.22, -0.4, -0.1, 0.08, 0.75, M['concrete'], 0.01)]
    ls += [box(-0.34, 0.34, -0.62, 0.0, 0.75, 0.78, M['concrete']), box(-0.34, 0.34, -0.62, -0.58, 0.78, 0.98, M['concrete']), box(-0.34, -0.3, -0.58, -0.04, 0.78, 0.98, M['concrete']), box(0.3, 0.34, -0.58, -0.04, 0.78, 0.98, M['concrete'])]
    ls += [box(-0.34, 0.34, -0.04, 0.0, 0.78, 1.05, M['concrete'])]
    for i in range(9): ls.append(box(-0.28, 0.28, -0.56 + i * 0.03, -0.55 + i * 0.03, 0.78, 0.80 + (i % 2) * 0.01, M['concrete']))
    ls += [tube((0.12, -0.02, 1.25), (0.12, -0.14, 1.25), 0.012, M['chrome'], 8), tube((0.12, -0.14, 1.25), (0.12, -0.16, 1.18), 0.012, M['chrome'], 8), box(0.06, 0.18, -0.05, 0.0, 1.22, 1.28, M['chrome'])]
    ls += [cyl(-0.12, -0.3, 0.83, 0.08, 0.05, M['toyblue'], verts=16)]        # bacia de plástico
    d['LaundrySink'] = ls
    # -------- gaiola de passarinho pendurada (origem no gancho, em cima)
    bc = [cyl(0, 0, -0.42, 0.14, 0.02, M['woodpale'], verts=16), torus(0, 0, -0.14, 0.13, 0.004, M['iron'], seg=20, minor=4)]
    for i in range(16):
        t = i * 2 * math.pi / 16; bc.append(tube((math.cos(t) * 0.135, math.sin(t) * 0.135, -0.41), (math.cos(t) * 0.1, math.sin(t) * 0.1, -0.08), 0.0025, M['iron'], 4))
    bc += [cone(0, 0, -0.06, 0.1, 0.01, 0.06, M['iron'], verts=16), tube((0, 0, -0.03), (0, 0, 0.0), 0.003, M['iron'], 4), tube((-0.12, 0, -0.3), (0.12, 0, -0.3), 0.004, M['woodpale'], 6)]
    d['BirdCage'] = bc
    # -------- banco de madeira de quintal (1,4 m)
    wbn = []
    for x in (-0.6, 0.6): wbn += [box(x - 0.04, x + 0.04, -0.18, -0.1, 0, 0.42, M['wood']), box(x - 0.04, x + 0.04, 0.1, 0.18, 0, 0.42, M['wood'])]
    for y in (-0.15, 0.0, 0.15): wbn.append(box(-0.7, 0.7, y - 0.065, y + 0.065, 0.42, 0.46, M['wood'], 0.006))
    d['WoodBench'] = wbn
    # -------- canteiro de tijolo (1,6 × 0,5) com terra (as plantas vêm do Unity)
    fb = []
    for (x0, x1, y0, y1) in ((-0.8, 0.8, -0.25, -0.15), (-0.8, 0.8, 0.15, 0.25), (-0.8, -0.7, -0.15, 0.15), (0.7, 0.8, -0.15, 0.15)):
        fb.append(box(x0, x1, y0, y1, 0, 0.3, M['brick']))
    fb.append(box(-0.7, 0.7, -0.15, 0.15, 0, 0.26, M['soil']))
    d['FlowerBed'] = fb
    return finish_group(d)

def _more_mats():
    M['signalu'] = K.material("SgAluminium", lin((0.62, 0.63, 0.62)), rough=0.5, metal=1.0, dirt=0.35, streaks=0.4, color_var=0.05)
    M['filmgreen'] = K.material("SgFilmGreen", lin((0.07, 0.30, 0.17)), rough=0.5, dirt=0.4, streaks=0.35, color_var=0.1, wear=0.08, wear_color=lin((0.6, 0.6, 0.58)))
    M['filmbrown'] = K.material("SgFilmBrown", lin((0.30, 0.18, 0.09)), rough=0.5, dirt=0.4, streaks=0.35, color_var=0.1, wear=0.08, wear_color=lin((0.6, 0.6, 0.58)))
    M['filmwhite'] = K.material("SgFilmWhite", lin((0.74, 0.74, 0.69)), rough=0.5, dirt=0.45, streaks=0.22, color_var=0.08)
    M['galvold'] = K.material("SgGalvOld", lin((0.52, 0.53, 0.51)), rough=0.55, metal=0.9, dirt=0.4, rust=0.35, streaks=0.3, color_var=0.08)
    M['steel'] = K.material("CxSteel", lin((0.72, 0.73, 0.73)), rough=0.3, metal=1.0, dirt=0.35, streaks=0.5)
    M['copper'] = K.material("CxCopper", lin((0.62, 0.36, 0.22)), rough=0.4, metal=1.0, dirt=0.4)
    M['solarglass'] = K.material("CxSolarGlass", lin((0.04, 0.06, 0.10)), rough=0.12, dirt=0.35, streaks=0.3)
    M['solarfin'] = K.material("CxSolarFin", lin((0.10, 0.12, 0.16)), rough=0.3, metal=0.6)
    M['porcelain'] = K.material("CxPorcelain", lin((0.80, 0.80, 0.78)), rough=0.15, dirt=0.3)
    M['porcelainbrown'] = K.material("CxPorcelainBrown", lin((0.35, 0.20, 0.12)), rough=0.15, dirt=0.2)
    M['transformer'] = K.material("CxTransformer", lin((0.45, 0.47, 0.48)), rough=0.5, metal=0.4, dirt=0.4, rust=0.3, streaks=0.5)
    M['playred'] = K.material("CxPlayRed", lin((0.70, 0.12, 0.08)), rough=0.45, metal=0.3, dirt=0.3, wear=0.35, wear_color=lin((0.30, 0.17, 0.10)), rust=0.2)
    M['playyellow'] = K.material("CxPlayYellow", lin((0.88, 0.68, 0.10)), rough=0.45, metal=0.3, dirt=0.3, wear=0.35, wear_color=lin((0.30, 0.17, 0.10)), rust=0.2)
    M['playblue'] = K.material("CxPlayBlue", lin((0.12, 0.30, 0.65)), rough=0.45, metal=0.3, dirt=0.3, wear=0.35, wear_color=lin((0.30, 0.17, 0.10)), rust=0.2)
    M['sand'] = K.material("CxSand", lin((0.62, 0.55, 0.42)), rough=0.95, color_var=0.15, bump=0.5, bump_scale=120.0, dirt=0.2)
    M['rooftile'] = K.material("CxRoofTile", lin((0.55, 0.25, 0.14)), rough=0.75, dirt=0.45, streaks=0.4, color_var=0.15, seams=('X', 0.22), bump=0.2, bump_scale=60.0)
    M['brick'] = K.material("CxBrick", lin((0.58, 0.28, 0.17)), rough=0.85, dirt=0.4, color_var=0.2, seams=('Z', 0.07), bump=0.2, bump_scale=200.0)
    M['soot'] = K.material("CxSoot", lin((0.05, 0.045, 0.04)), rough=0.95, color_var=0.2)
    M['asphalt'] = K.material("CxAsphalt", lin((0.13, 0.13, 0.13)), rough=0.85, dirt=0.3, color_var=0.15, bump=0.3, bump_scale=300.0)
    M['paintyellow'] = K.material("CxPaintYellow", lin((0.80, 0.62, 0.12)), rough=0.6, dirt=0.45, wear=0.4, wear_color=lin((0.15, 0.15, 0.15)), color_var=0.1)
    M['castiron'] = K.material("CxCastIron", lin((0.10, 0.10, 0.10)), rough=0.55, metal=0.7, dirt=0.4, rust=0.4)
    M['hydrant'] = K.material("CxHydrantRed", lin((0.62, 0.07, 0.05)), rough=0.45, metal=0.3, dirt=0.35, wear=0.3, wear_color=lin((0.12, 0.10, 0.10)), rust=0.25, ground_dirt=0.4)
    M['orange'] = K.material("CxOrange", lin((0.88, 0.38, 0.06)), rough=0.45, dirt=0.3)
    M['mirror'] = K.material("CxMirror", lin((0.42, 0.45, 0.50)), rough=0.08, metal=0.15, dirt=0.3, streaks=0.3)
    M['recblue'] = K.material("CxRecBlue", lin((0.10, 0.28, 0.62)), rough=0.4, dirt=0.35, streaks=0.3)
    M['recred'] = K.material("CxRecRed", lin((0.70, 0.10, 0.08)), rough=0.4, dirt=0.35, streaks=0.3)
    M['recgreen'] = K.material("CxRecGreen", lin((0.10, 0.48, 0.18)), rough=0.4, dirt=0.35, streaks=0.3)
    M['recyellow'] = K.material("CxRecYellow", lin((0.90, 0.72, 0.10)), rough=0.4, dirt=0.35, streaks=0.3)
    M['streetblue'] = K.material("CxStreetBlue", lin((0.08, 0.20, 0.48)), rough=0.5, dirt=0.35, streaks=0.4, wear=0.15)
    M['flagstone'] = K.material("CxFlagstone", lin((0.50, 0.47, 0.42)), rough=0.85, dirt=0.4, color_var=0.25, bump=0.4, bump_scale=90.0)
    M['roofgreen'] = K.material("CxRoofGreen", lin((0.15, 0.30, 0.18)), rough=0.6, dirt=0.4, wear=0.2)
    M['water'] = K.material("CxWater", lin((0.08, 0.10, 0.12)), rough=0.05)
    M['cementdust'] = K.material("CxCementDust", lin((0.55, 0.55, 0.53)), rough=0.95, bump=0.5, bump_scale=80.0, color_var=0.1)
    M['cementbag'] = K.material("CxCementBag", lin((0.70, 0.66, 0.55)), rough=0.9, dirt=0.35, color_var=0.1, bump=0.2, bump_scale=60.0)
    M['straw'] = K.material("LfStraw", lin((0.42, 0.30, 0.16)), rough=0.85, color_var=0.25, bump=0.4, bump_scale=900.0, dirt=0.3)
    M['rock'] = K.material("LfRock", lin((0.46, 0.45, 0.42)), rough=0.9, dirt=0.35, ground_dirt=0.55, color_var=0.3, bump=0.6, bump_scale=40.0)
    M['bark'] = K.material("LfBark", lin((0.25, 0.20, 0.15)), rough=0.95, color_var=0.25, bump=0.7, bump_scale=60.0, dirt=0.3)
    M['logend'] = K.material("LfLogEnd", lin((0.50, 0.38, 0.24)), rough=0.9, wood=True, dirt=0.35)
    M['soil'] = K.material("LfSoil", lin((0.17, 0.12, 0.08)), rough=0.98, color_var=0.2, bump=0.5, bump_scale=200.0)
    M['steelold'] = K.material("LfSteelOld", lin((0.40, 0.40, 0.40)), rough=0.5, metal=0.8, rust=0.5, dirt=0.4)
    M['hammock_a'] = K.material("LfHammockA", lin((0.44, 0.19, 0.12)), rough=0.95, color_var=0.14, dirt=0.65, streaks=0.35)
    M['hammock_b'] = K.material("LfHammockB", lin((0.58, 0.52, 0.40)), rough=0.95, color_var=0.14, dirt=0.65, streaks=0.35)
    M['rope'] = K.material("LfRope", lin((0.60, 0.52, 0.38)), rough=0.95)


# ====================================================================== ESTAÇÃO REPETIDORA (2026-12-03)
# Pedido: "aumentar a riqueza da estação no padrão do condomínio" + "a Clear SOBE a torre para ter sinal".
# Torre (build_highway.py): treliça quadrada 80 m, base 5 m → topo 1,2 m (meia-largura half(z)), laje fina aos 20/40/60 m.
# Peças da TORRE (TowerLadder, TowerDeck, TowerHatch, AntennaPanel, RRUBox) com origem no EIXO da torre, no chão, e a
# escada na face -Y (= +Z do Unity) — no Unity entram no mesmo ponto/rotação da torre.
TW_H, TW_BASE, TW_TOP = 80.0, 5.0, 1.2
def tw_half(z): return (TW_BASE + (TW_TOP - TW_BASE) * (z / TW_H)) / 2
LAD_D, DECK_Z, DECK_R = 2.80, 20.0, 3.45     # plano da escada (distância ao eixo), altura e meia-largura da plataforma
def build_station():
    d = {}
    M['grating'] = K.material("StGrating", lin((0.46, 0.47, 0.46)), rough=0.5, metal=0.9, dirt=0.45, rust=0.3, bump=0.9, bump_scale=40.0, color_var=0.08)
    M['cabinet'] = K.material("StCabinetGrey", lin((0.62, 0.64, 0.62)), rough=0.45, metal=0.5, dirt=0.4, streaks=0.5, rust=0.15, color_var=0.04)
    M['cable'] = K.material("StCableBlack", lin((0.03, 0.03, 0.035)), rough=0.55)
    M['tank'] = K.material("StTankGreen", lin((0.20, 0.27, 0.18)), rough=0.5, metal=0.4, dirt=0.4, rust=0.4, streaks=0.5, wear=0.3, wear_color=lin((0.30, 0.17, 0.10)))
    M['drumblue'] = K.material("StDrumBlue", lin((0.12, 0.22, 0.36)), rough=0.58, metal=0.45, dirt=0.60, ground_dirt=0.65, rust=0.62, streaks=0.55, wear=0.40, wear_color=lin((0.30, 0.17, 0.10)))
    M['drumred'] = K.material("StDrumRed", lin((0.40, 0.10, 0.07)), rough=0.58, metal=0.45, dirt=0.60, ground_dirt=0.65, rust=0.65, streaks=0.55, wear=0.40, wear_color=lin((0.30, 0.17, 0.10)))
    M['plywood'] = K.material("StPlywood", lin((0.55, 0.42, 0.27)), rough=0.8, wood=True, dirt=0.4, color_var=0.15)
    M['signyel'] = K.material("StSignYellow", lin((0.90, 0.72, 0.08)), rough=0.5, dirt=0.4, streaks=0.3, wear=0.12, wear_color=lin((0.6, 0.6, 0.58)))
    M['signwhite'] = K.material("StSignWhite", lin((0.85, 0.85, 0.82)), rough=0.5, dirt=0.4, streaks=0.3)
    M['signred'] = K.material("StSignRed", lin((0.70, 0.08, 0.06)), rough=0.5, dirt=0.3)
    M['lens'] = K.material("StLensOff", lin((0.70, 0.72, 0.70)), rough=0.15, dirt=0.4)
    M['radome'] = K.material("StRadome", lin((0.80, 0.80, 0.77)), rough=0.5, dirt=0.4, streaks=0.45, color_var=0.04)
    M['ironwhite'] = M.get('ironwhite')

    # ---------------- TowerLadder: escada marinheiro com gaiola, 0 → 21,1 m, presa à face por mãos-francesas
    L = []
    top = DECK_Z + 1.1
    yP = -LAD_D                                   # plano dos montantes (lado -Y, de frente para fora)
    for sx in (-0.23, 0.23):
        L.append(tube((sx, yP, 0.0), (sx, yP, top), 0.024, M['galv']))
        # alças de saída acima da plataforma (curvam para trás, para a laje)
        L.append(tube((sx, yP, top), (sx, yP + 0.35, top + 0.05), 0.022, M['galv']))
    z = 0.3
    while z < top - 0.2:
        L.append(tube((-0.23, yP, z), (0.23, yP, z), 0.014, M['galv'])); z += 0.3
    # mãos-francesas até a face da torre a cada 2 m
    for z in [0.8 + 2.0 * i for i in range(10)]:
        yb = -tw_half(z) + 0.05
        for sx in (-0.23, 0.23): L.append(beam((sx, yP, z), (sx * 0.6, yb, z), 0.05, M['galv']))
    # gaiola: aros a cada 1 m a partir de 2,4 m, 7 réguas verticais
    zc0 = 2.4
    import math as _m
    for i in range(int((DECK_Z - zc0) / 1.0) + 1):
        zc = zc0 + i * 1.0
        pts = []
        for k in range(13):
            a = _m.pi * k / 12
            pts.append((0.36 * _m.cos(a), yP - 0.36 * _m.sin(a) - 0.05, zc))
        for k in range(12): L.append(beam(pts[k], pts[k + 1], 0.04, M['galv']))
    for k in range(7):
        a = _m.pi * (k + 0.5) / 7
        L.append(beam((0.36 * _m.cos(a), yP - 0.36 * _m.sin(a) - 0.05, zc0), (0.36 * _m.cos(a), yP - 0.36 * _m.sin(a) - 0.05, DECK_Z), 0.035, M['galv']))
    # placa no pé da escada
    L.append(cbox(0, yP - 0.06, 1.75, 0.42, 0.012, 0.30, M['signyel']))
    st2_mats(); L.append(painted("PERIGO\nSUBIDA SÓ COM CINTO", 0, 1.76, 0.36, 0.22, M['inkfade_y'], y=yP - 0.0662))
    # cabos (feeders) descendo pela face, ao lado da escada
    for j, sx in enumerate((0.62, 0.72, 0.82)):
        L.append(tube((sx, -tw_half(0) - 0.12, 0.3), (sx * 0.8, -tw_half(DECK_Z) - 0.12, DECK_Z - 0.1), 0.02, M['cable'], verts=6))
    d['TowerLadder'] = L

    # ---------------- TowerDeck: plataforma de grade em volta da torre aos 20 m (furo do alçapão na escada)
    D = []
    zt = DECK_Z + 0.08
    hole = (-0.42, 0.42, -LAD_D - 0.45, -LAD_D + 0.42)   # x0,x1,y0,y1 do alçapão
    hin = tw_half(DECK_Z) - 0.1
    def deck_slab(x0, x1, y0, y1):
        if x1 - x0 > 0.01 and y1 - y0 > 0.01: D.append(box(x0, x1, y0, y1, zt - 0.05, zt, M['grating']))
    R_ = DECK_R
    deck_slab(-R_, R_, hin, R_)                                  # lado +Y
    deck_slab(-R_, -hin, -hin, hin); deck_slab(hin, R_, -hin, hin) # laterais
    # lado -Y com o furo
    deck_slab(-R_, hole[0], -R_, -hin); deck_slab(hole[1], R_, -R_, -hin)
    deck_slab(hole[0], hole[1], -R_, hole[2]); deck_slab(hole[0], hole[1], hole[3], -hin)
    # vigas por baixo e mãos-francesas até as pernas
    for s in (-1, 1):
        D.append(box(-R_, R_, s * R_ - 0.04, s * R_ + 0.04, zt - 0.2, zt - 0.05, M['galv']))
        D.append(box(s * R_ - 0.04, s * R_ + 0.04, -R_, R_, zt - 0.2, zt - 0.05, M['galv']))
    for cx in (-1, 1):
        for cy in (-1, 1):
            leg = (cx * tw_half(DECK_Z - 2.2), cy * tw_half(DECK_Z - 2.2), DECK_Z - 2.2)
            D.append(beam(leg, (cx * R_ * 0.98, cy * R_ * 0.98, zt - 0.12), 0.07, M['galv']))
    # guarda-corpo 1,1 m: montantes, corrimão, travessa do meio e rodapé — aberto só na saída da escada
    def rail_side(a, b, gap=None):
        a, b = Vector(a), Vector(b); n = max(2, int((b - a).length / 1.1) + 1)
        for i in range(n):
            p = a.lerp(b, i / (n - 1))
            if gap and gap[0] <= p.x <= gap[1] and abs(p.y - gap[2]) < 0.01: continue
            D.append(tube((p.x, p.y, zt), (p.x, p.y, zt + 1.1), 0.024, M['ironwhite'], verts=8))
        segs = [(a, b)] if not gap else [(a, Vector((gap[0], a.y, 0))), (Vector((gap[1], a.y, 0)), b)]
        for (u, v) in segs:
            for hz, r in ((1.1, 0.026), (0.55, 0.02)): D.append(tube((u.x, u.y, zt + hz), (v.x, v.y, zt + hz), r, M['ironwhite'], verts=8))
            D.append(box(min(u.x, v.x), max(u.x, v.x), u.y - 0.01, u.y + 0.01, zt, zt + 0.12, M['yellow']))
    rail_side((-R_, -R_, 0), (R_, -R_, 0)); rail_side((-R_, R_, 0), (R_, R_, 0))
    for sx in (-R_, R_):
        a, b = Vector((sx, -R_, 0)), Vector((sx, R_, 0)); n = 7
        for i in range(n):
            p = a.lerp(b, i / (n - 1)); D.append(tube((p.x, p.y, zt), (p.x, p.y, zt + 1.1), 0.024, M['ironwhite'], verts=8))
        for hz, r in ((1.1, 0.026), (0.55, 0.02)): D.append(tube((sx, -R_, zt + hz), (sx, R_, zt + hz), r, M['ironwhite'], verts=8))
        D.append(box(sx - 0.01, sx + 0.01, -R_, R_, zt, zt + 0.12, M['yellow']))
    # caixa de junção e bandeja de cabos na plataforma
    D.append(cbox(R_ - 0.3, R_ - 0.15, zt + 0.55, 0.45, 0.2, 0.6, M['cabinet'], 0.01))
    D.append(box(-hin, hin, hin + 0.05, hin + 0.35, zt + 0.05, zt + 0.12, M['galv']))
    d['TowerDeck'] = D

    # ---------------- TowerHatch: tampa do alçapão (origem na dobradiça, do lado da torre; fechada = deitada para -Y)
    H = [box(-0.42, 0.42, -0.87, 0.0, -0.03, 0.0, M['grating'])]
    H.append(box(-0.42, 0.42, -0.87, -0.83, -0.06, 0.0, M['yellow'])); H.append(box(-0.42, 0.42, -0.04, 0.0, -0.06, 0.0, M['yellow']))
    H.append(tube((-0.15, -0.8, 0.0), (0.15, -0.8, 0.0), 0.012, M['galv'], verts=6))
    d['TowerHatch'] = H

    # ---------------- AntennaPanel (antena setorial no suporte de tubo) e RRUBox
    A = [cbox(0, 0, 0.75, 0.30, 0.12, 1.4, M['radome'], 0.02)]
    A.append(tube((0, 0.18, -0.1), (0, 0.18, 1.6), 0.03, M['galv']))
    for zb in (0.25, 1.25): A.append(box(-0.04, 0.04, 0.05, 0.18, zb - 0.04, zb + 0.04, M['galv']))
    for k in range(4): A.append(cyl(-0.09 + k * 0.06, 0, -0.02, 0.012, 0.06, M['cable'], verts=6))
    d['AntennaPanel'] = A
    R = [cbox(0, 0, 0.3, 0.32, 0.14, 0.45, M['cabinet'], 0.015)]
    for k in range(7): R.append(box(-0.15, 0.15, -0.075, -0.07, 0.12 + k * 0.045, 0.14 + k * 0.045, M['grey']))
    R.append(tube((0, 0.12, -0.1), (0, 0.12, 0.7), 0.025, M['galv']))
    d['RRUBox'] = R

    # ---------------- BTSCabinet: armário de telecom externo (porta, venezianas, adesivos)
    C = [cbox(0, 0, 0.9 + 0.12, 0.9, 0.75, 1.8, M['cabinet'], 0.02)]
    C.append(box(-0.5, 0.5, -0.42, 0.42, 0.0, 0.12, M['concrete']))
    C.append(box(-0.43, 0.43, -0.392, -0.375, 0.2, 1.88, M['cabinet']))
    for k in range(9): C.append(box(-0.3, 0.3, -0.398, -0.39, 1.25 + k * 0.05, 1.27 + k * 0.05, M['grey']))
    C.append(box(0.33, 0.36, -0.42, -0.39, 0.9, 1.2, M['chrome']))
    C.append(cbox(-0.15, -0.396, 0.9, 0.22, 0.004, 0.22, M['signyel'])); C.append(text("!", -0.15, -0.399, 0.9, 0.12, M['ink']))
    C.append(cbox(0.08, -0.396, 0.62, 0.42, 0.004, 0.1, M['signwhite'])); C.append(text("SITE MFC-01", 0.08, -0.399, 0.62, 0.05, M['ink']))
    C.append(box(-0.46, 0.46, -0.38, 0.38, 1.92, 1.96, M['cabinet']))
    d['BTSCabinet'] = C

    # ---------------- CableTray: leito de cabos 4 m (comprimento em +X) com 6 cabos; TrayPost: poste de apoio 2,4 m
    # (2026-12-03, "deixe legível") feixe GROSSO (8 cabos em 2 camadas, abraçadeiras a cada 0,5 m) e COBERTURA de grade
    # por cima (como nas estações de verdade: protege os cabos do que cai da torre)
    T = []
    for sy in (-0.2, 0.2): T.append(box(0, 4.0, sy - 0.012, sy + 0.012, 0, 0.1, M['galv']))
    for k in range(14): T.append(box(0.1 + k * 0.28, 0.14 + k * 0.28, -0.2, 0.2, 0, 0.02, M['galv']))
    for j in range(8):
        y = -0.13 + (j % 4) * 0.085 + (0.04 if j >= 4 else 0.0); z = 0.045 + (0.05 if j >= 4 else 0.0)
        T.append(tube((0, y, z), (4.0, y, z), 0.026, M['cable'], verts=8))
    for k in range(8):
        x = 0.25 + k * 0.5
        T.append(torus(x, 0.0, 0.075, 0.2, 0.008, M['black'], rotation=(0, math.pi / 2, 0), seg=16, minor=4))
    # cobertura: 2 cantoneiras + grade de barras finas, a 0,45 m, em mãos-francesas a cada metro
    for sy in (-0.3, 0.3): T.append(box(0, 4.0, sy - 0.015, sy + 0.015, 0.44, 0.47, M['galv']))
    for k in range(40): T.append(box(0.02 + k * 0.1, 0.04 + k * 0.1, -0.3, 0.3, 0.465, 0.475, M['galv']))
    for x in (0.1, 1.1, 2.1, 3.1, 3.9):
        for sy in (-0.21, 0.21): T.append(box(x - 0.015, x + 0.015, sy - 0.012, sy + 0.012, 0.08, 0.45, M['galv']))
    d['CableTray'] = T
    # CableRiser: a SUBIDA na torre — os cabos saem da ponta da esteira (origem, na altura dela), andam 0,25 m em +X, fazem a
    # curva (raio 0,35) e sobem 17,6 m numa escadinha de cabos (0,36 m) até a plataforma dos 20 m, com braçadeiras
    Rz = []
    H = 17.6; R0 = 0.35; x0 = 0.25
    for j in range(8):
        y = -0.12 + (j % 4) * 0.08; off = 0.04 if j >= 4 else 0.0
        pts = [(0.0, y, 0.045 + off), (x0, y, 0.045 + off)]
        for k in range(1, 7):
            a = (math.pi / 2) * k / 6
            pts.append((x0 + math.sin(a) * (R0 - off), y, 0.045 + R0 - math.cos(a) * (R0 - off)))
        pts.append((x0 + R0 - off, y, H))
        for i in range(len(pts) - 1): Rz.append(tube(pts[i], pts[i + 1], 0.026, M['cable'], verts=8))
    xl = x0 + R0 + 0.07
    for sy in (-0.18, 0.18): Rz.append(box(xl, xl + 0.05, sy - 0.012, sy + 0.012, 0.3, H, M['galv']))
    for k in range(int((H - 0.5) / 0.4)):
        z = 0.5 + k * 0.4; Rz.append(box(xl, xl + 0.05, -0.18, 0.18, z, z + 0.02, M['galv']))
    for k in range(int(H / 0.8)):
        z = 0.8 + k * 0.8; Rz.append(torus(x0 + R0 - 0.02, 0.0, z, 0.19, 0.008, M['black'], seg=16, minor=4))
    d['CableRiser'] = Rz
    d['TrayPost'] = [tube((0, 0, 0), (0, 0, 2.4), 0.04, M['galv']), box(-0.04, 0.04, -0.25, 0.25, 2.36, 2.42, M['galv']), cyl(0, 0, 0.05, 0.12, 0.1, M['concrete'])]

    # ---------------- DieselTank: tanque horizontal 1000 L em berços, com bocal, régua e tubo para o gerador
    Q = [cyl(0, 0, 0.85, 0.55, 2.0, M['tank'], axis='X', verts=32)]
    for sx in (-0.65, 0.65): Q.append(box(sx - 0.08, sx + 0.08, -0.5, 0.5, 0.0, 0.45, M['concrete']))
    Q.append(cyl(0.4, 0, 1.43, 0.1, 0.12, M['galv'])); Q.append(cyl(0.4, 0, 1.5, 0.12, 0.03, M['galv']))
    Q.append(cyl(-0.5, 0, 1.42, 0.05, 0.12, M['galv']))
    Q.append(cbox(-0.2, -0.56, 0.95, 0.12, 0.02, 0.5, M['white'])); Q.append(cbox(-0.2, -0.575, 0.82, 0.05, 0.005, 0.2, M['red']))
    Q.append(tube((1.0, 0, 0.5), (1.6, 0, 0.5), 0.02, M['black'])); Q.append(tube((1.6, 0, 0.5), (1.6, 0, 0.05), 0.02, M['black']))
    Q.append(cbox(0, -0.56, 1.15, 0.5, 0.01, 0.16, M['signyel'])); st2_mats(); Q.append(painted("DIESEL", 0, 1.15, 0.4, 0.11, M['inkfade_y'], y=-0.5665))
    d['DieselTank'] = Q

    # ---------------- placas (origem embaixo, no centro, encostadas em y=0 → saem para -Y)
    def plate_sign(lines, col, ink, w=0.6, h=0.4, z=0.0, post=False):
        P = [cbox(0, -0.006, z + h / 2, w, 0.012, h, col)]
        P.append(box(-w / 2, w / 2, -0.014, -0.012, z + h - 0.06, z + h, ink))
        n = len(lines)
        for i, (s, size) in enumerate(lines):
            P.append(text(s, 0, -0.0135, z + h - 0.12 - i * (h - 0.16) / max(1, n - 1) if n > 1 else z + h / 2, size, ink))
        if post: P.append(tube((0, 0.03, 0), (0, 0.03, z + h), 0.03, M['galv']))
        return P
    d['SignHighVoltage'] = plate_sign([("PERIGO", 0.08), ("ALTA TENSÃO", 0.06), ("RISCO DE MORTE", 0.04)], M['signyel'], M['ink'])
    d['SignRestricted'] = plate_sign([("ÁREA RESTRITA", 0.06), ("PROIBIDA A ENTRADA", 0.04), ("DE PESSOAS NÃO AUTORIZADAS", 0.03)], M['signwhite'], M['signred'], w=0.7, h=0.45)
    d['SignRF'] = plate_sign([("ATENÇÃO", 0.07), ("RADIAÇÃO NÃO IONIZANTE", 0.032), ("NÃO PERMANEÇA PRÓXIMO", 0.032), ("ÀS ANTENAS", 0.032)], M['signyel'], M['ink'], w=0.5, h=0.5)
    d['SignStation'] = plate_sign([("ESTAÇÃO REPETIDORA", 0.075), ("MORRO DO FACHO", 0.06), ("TELECOM - SITE MFC-01", 0.035)], M['signwhite'], M['ink'], w=1.2, h=0.6, z=0.9, post=True)

    # ---------------- FloodPole: poste de 6 m com refletor (lâmpada apagada) e caixa de comando
    F = [tube((0, 0, 0), (0, 0, 6.0), 0.07, M['galv']), cyl(0, 0, 0.1, 0.18, 0.2, M['concrete'])]
    F.append(beam((0, 0, 5.8), (0, -0.5, 5.9), 0.05, M['galv']))
    F.append(cbox(0, -0.62, 5.8, 0.42, 0.18, 0.32, M['grey'], 0.02)); F.append(box(-0.18, 0.18, -0.715, -0.71, 5.68, 5.94, M['lens']))
    F.append(cbox(0, -0.1, 1.4, 0.25, 0.12, 0.35, M['cabinet'], 0.01)); F.append(tube((0, -0.06, 1.6), (0, -0.06, 5.6), 0.015, M['cable'], verts=6))
    d['FloodPole'] = F

    # ---------------- CableReel (carretel de madeira), DrumCluster (3 tambores), Pallet, ToolBox, ACUnit, WallVent
    W = [cyl(0, -0.32, 0.55, 0.55, 0.06, M["plywood"], axis="Y", verts=28)]
    W.append(cyl(0, 0.32, 0.55, 0.55, 0.06, M['plywood'], axis='Y', verts=28))
    W.append(cyl(0, 0, 0.55, 0.36, 0.58, M['cable'], axis='Y', verts=24)); W.append(cyl(0, 0, 0.55, 0.08, 0.72, M['steelold'] if 'steelold' in M else M['galv'], axis='Y', verts=10))
    d['CableReel'] = W
    G = []
    for (x, y, m) in ((0, 0, M['drumblue']), (0.62, 0.1, M['drumred']), (0.3, 0.55, M['drumblue'])):
        G.append(cyl(x, y, 0.45, 0.29, 0.9, m, verts=24))
        for zz in (0.3, 0.6): G.append(cyl(x, y, zz, 0.30, 0.03, m, verts=24))
        G.append(cyl(x + 0.12, y, 0.91, 0.03, 0.02, M['galv'], verts=8))
    d['DrumCluster'] = G
    Pl = []
    for k in range(5): Pl.append(box(-0.6, 0.6, -0.5 + k * 0.24, -0.4 + k * 0.24, 0.12, 0.14, M['plywood']))
    for sx in (-0.55, 0, 0.55): Pl.append(box(sx - 0.05, sx + 0.05, -0.5, 0.5, 0.0, 0.12, M['plywood']))
    d['Pallet'] = Pl
    Tb = [cbox(0, 0, 0.12, 0.5, 0.22, 0.22, M['red'], 0.01), box(-0.2, 0.2, -0.02, 0.02, 0.25, 0.28, M['black'])]
    Tb.append(cbox(-0.12, -0.112, 0.16, 0.06, 0.006, 0.03, M['galv'])); Tb.append(cbox(0.12, -0.112, 0.16, 0.06, 0.006, 0.03, M['galv']))
    d['ToolBox'] = Tb
    Ac = [box(-0.42, 0.42, -0.30, 0.0, 0.0, 0.62, M['white'])]
    Ac.append(cyl(0.1, -0.305, 0.31, 0.22, 0.01, M['black'], axis='Y', verts=24))
    for k in range(5): Ac.append(box(-0.12 - 0.0, 0.32, -0.315, -0.31, 0.12 + k * 0.095, 0.13 + k * 0.095, M['grey']))
    Ac.append(box(-0.5, 0.5, -0.36, 0.0, -0.04, 0.0, M['galv']))
    Ac.append(tube((-0.35, -0.15, 0.2), (-0.35, -0.15, -0.6), 0.012, M['copper'] if 'copper' in M else M['galv'], verts=6))
    d['ACUnit'] = Ac
    Wv = [box(-0.25, 0.25, -0.03, 0.0, 0.0, 0.3, M['galv'])]
    for k in range(6): Wv.append(beam((-0.22, -0.03, 0.03 + k * 0.045), (0.22, -0.03, 0.03 + k * 0.045), 0.012, M['galv']))
    d['WallVent'] = Wv
    # GroundCables: cabos/aterramento soltos no chão (vão do armário à torre), chapados
    Gc = []
    for j in range(3):
        pts = [Vector((t * 3.0, 0.15 * j + 0.1 * math.sin(t * 5 + j), 0.015)) for t in [k / 10 for k in range(11)]]
        for a_, b_ in zip(pts, pts[1:]): Gc.append(tube(a_, b_, 0.015, M['cable'] if j else M['copper'] if 'copper' in M else M['cable'], verts=6))
    d['GroundCables'] = Gc
    # (rodada 2) as versões novas do armário e das placas vão para o grupo "station2" (StationBig.fbx, 4096)
    for k in ("BTSCabinet", "SignHighVoltage", "SignRestricted", "SignRF", "SignStation"):
        for o in d.pop(k, []): bpy.data.objects.remove(o, do_unlink=True)
    return finish_group(d)

def build_station_big():
    return finish_group(build_station2({}))


# ====================================================================== ESTAÇÃO — RODADA 2 (2026-12-03)
# Pedido: "aumente a complexidade e riqueza; aprimore os assets primitivos e retangulares; as escritas em placas/paredes
# não podem ficar muito legíveis — a escrita tem que fazer parte do material". Texto agora é TINTA gasta, rente à
# superfície (vai para a textura assada), com lascas, escorridos e baixa leitura.
def st2_mats():
    M['inkfade_y'] = K.material("StInkFadeOnYellow", lin((0.30, 0.22, 0.09)), rough=0.85, dirt=0.55, wear=0.62, wear_color=lin((0.80, 0.62, 0.12)), streaks=0.55, color_var=0.35)
    M['inkfade_w'] = K.material("StInkFadeOnWhite", lin((0.52, 0.24, 0.20)), rough=0.85, dirt=0.55, wear=0.6, wear_color=lin((0.74, 0.73, 0.68)), streaks=0.55, color_var=0.35)
    M['inkfade_k'] = K.material("StInkFadeOnWhiteBlk", lin((0.34, 0.34, 0.32)), rough=0.85, dirt=0.55, wear=0.62, wear_color=lin((0.74, 0.73, 0.68)), streaks=0.55, color_var=0.35)
    M['stencil'] = K.material("StStencilWall", lin((0.40, 0.20, 0.17)), rough=0.9, dirt=0.65, wear=0.82, wear_color=lin((0.52, 0.51, 0.48)), streaks=0.6, color_var=0.4)
    M['stencil_w'] = K.material("StStencilWhite", lin((0.70, 0.70, 0.66)), rough=0.9, dirt=0.6, wear=0.7, wear_color=lin((0.45, 0.47, 0.44)), streaks=0.6, color_var=0.35)
    M['shelterwall'] = K.material("StShelterWall", lin((0.62, 0.61, 0.57)), rough=0.92, dirt=0.5, ground_dirt=0.7, streaks=0.65, color_var=0.12, bump=0.3, bump_scale=150.0)
    M['frame'] = K.material("StConcreteFrame", lin((0.55, 0.54, 0.51)), rough=0.92, dirt=0.55, ground_dirt=0.6, streaks=0.7, color_var=0.1, bump=0.3, bump_scale=120.0)
    M['plinth'] = K.material("StPlinth", lin((0.30, 0.29, 0.27)), rough=0.95, dirt=0.6, ground_dirt=0.9, color_var=0.15, bump=0.3, bump_scale=120.0)
    M['whitewash2'] = K.material("StWhitewash", lin((0.80, 0.79, 0.74)), rough=0.92, dirt=0.5, ground_dirt=0.8, streaks=0.7, color_var=0.12, bump=0.25, bump_scale=150.0)
    M['steeldoor'] = K.material("StSteelDoorGrey", lin((0.40, 0.43, 0.42)), rough=0.5, metal=0.5, dirt=0.45, rust=0.45, wear=0.4, wear_color=lin((0.32, 0.18, 0.10)), streaks=0.5)
    M['genyel'] = K.material("StGenYellow", lin((0.82, 0.58, 0.07)), rough=0.5, metal=0.3, dirt=0.5, rust=0.3, wear=0.35, wear_color=lin((0.25, 0.22, 0.20)), streaks=0.55, ground_dirt=0.5)
    M['mesh'] = K.material("StBlackMesh", lin((0.05, 0.05, 0.05)), rough=0.6, metal=0.5, bump=0.8, bump_scale=300.0)
    M['gauge'] = K.material("StGaugeFace", lin((0.85, 0.84, 0.78)), rough=0.3, dirt=0.4, color_var=0.15)
    M['gravel'] = K.material("StGravel", lin((0.45, 0.44, 0.41)), rough=0.95, color_var=0.45, bump=1.0, bump_scale=35.0, dirt=0.4)
    M['oil'] = K.material("StOilStain", lin((0.035, 0.032, 0.03)), rough=0.25, color_var=0.3)
    M['tire'] = K.material("StTire", lin((0.045, 0.045, 0.045)), rough=0.85, bump=0.4, bump_scale=60.0, dirt=0.4)
    M['crate'] = K.material("StCrateWood", lin((0.48, 0.36, 0.22)), rough=0.85, wood=True, dirt=0.5, color_var=0.2)
    M['extred'] = K.material("StExtinguisher", lin((0.65, 0.07, 0.05)), rough=0.35, dirt=0.35)
    M['can'] = K.material("StCanAlu", lin((0.65, 0.66, 0.66)), rough=0.3, metal=1.0, dirt=0.5, color_var=0.2)
    M['polegrey'] = K.material("StPoleConcrete", lin((0.58, 0.57, 0.54)), rough=0.9, dirt=0.4, streaks=0.6, ground_dirt=0.6, color_var=0.08, bump=0.2, bump_scale=120.0)
    M['ceramic'] = K.material("StInsulator", lin((0.50, 0.32, 0.20)), rough=0.15, dirt=0.25)

_ERODE_SEED = [0]
def painted(s, cx, cz, maxw, maxh, mat, y=-0.0006, size=0.2, erode=0.42):
    """Texto PINTADO rente à face (y≈0): vira parte da textura assada; lido de -Y. A tinta é ERODIDA: a malha das letras é
    triangulada e subdividida e manchas de ruído somem (tinta descascada/lavada) — a escrita fica parcial, pouco legível."""
    import bmesh
    from mathutils import noise
    ob = sign_text(s, cx, cz, maxw, maxh, size, mat, y=y)
    _ERODE_SEED[0] += 1; off = Vector((_ERODE_SEED[0] * 13.7, 0.0, _ERODE_SEED[0] * 5.3))
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=3, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    sc = 9.0 / max(0.05, maxh)
    kill = []
    for f in bm.faces:
        c = f.calc_center_median()
        n = noise.noise(Vector((c.x * sc, 0.0, c.z * sc)) + off) * 0.7 + noise.noise(Vector((c.x * sc * 4.0, 0.0, c.z * sc * 4.0)) + off) * 0.45
        if n > 0.5 - erode: kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(ob.data); bm.free(); ob.data.update()
    return ob

def worn_sign(lines, w, h, film, ink, z0=0.0, post=False, holes=True):
    """Placa de chapa: cantos arredondados, borda dobrada, rebites, película gasta e texto de tinta apagada (sem relevo)."""
    s = [plate(w, h, 0.02, -0.002, 0.004, M['galvold'])]
    s += [plate(w - 0.01, h - 0.01, 0.017, -0.0032, -0.0019, film)]
    s += [ring(w - 0.004, h - 0.004, 0.018, w - 0.02, h - 0.02, 0.012, -0.0034, M['galvold'])]
    s.append(painted(lines, 0, 0, w * 0.82, h * 0.74, ink, y=-0.0036))
    if holes:
        for sx in (-1, 1):
            for sz in (-1, 1): s.append(cyl(sx * (w / 2 - 0.025), -0.004, sz * (h / 2 - 0.025), 0.007, 0.004, M['galvold'], axis='Y', verts=10))
    move(s, (0, 0, z0 + h / 2))
    if post:
        s.append(tube((0, 0.04, 0), (0, 0.04, z0 + h), 0.03, M['galvold']))
        for zb in (z0 + 0.1, z0 + h - 0.1): s.append(box(-0.05, 0.05, 0.004, 0.04, zb - 0.02, zb + 0.02, M['galvold']))
    return s

def shelter(W, D, H, wallmat, name_front=None, roof_spout=True, door_x=0.0):
    """Estrutura de concreto armado por fora das paredes do House() do Unity (W×D, paredes de 0,24 a 0,24+H, laje até
    0,36+H): pilares nos cantos, cinta no topo, rodapé (com recorte no vão da porta frontal), laje com platibanda +
    rufo, buzinote, respiros. A FRENTE da casa no Unity (−Z) é o +Y daqui (e x_blender = −x_unity)."""
    P = []
    top = 0.24 + H + 0.12
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(box(sx * (W / 2 + 0.035), sx * (W / 2 - 0.24), sy * (D / 2 + 0.035), sy * (D / 2 - 0.24), 0.0, top, M['frame'], 0.008))
    sides = [(-W / 2 - 0.03, W / 2 + 0.03, D / 2 - 0.02, D / 2 + 0.03, True),
             (-W / 2 - 0.03, W / 2 + 0.03, -D / 2 - 0.03, -D / 2 + 0.02, False),
             (W / 2 - 0.02, W / 2 + 0.03, -D / 2, D / 2, False),
             (-W / 2 - 0.03, -W / 2 + 0.02, -D / 2, D / 2, False)]
    for (x0, x1, y0, y1, is_front) in sides:
        P.append(box(x0, x1, y0, y1, top - 0.34, top, M['frame'], 0.006))          # cinta
        if is_front:
            # base contínua abaixo do piso (0..0,24) + rodapé acima do piso recortado no vão da porta (x_b = -door_x ± 0,50)
            P.append(box(x0, x1, y0, y1, 0.0, 0.24, M['plinth'], 0.006))
            dl, dr = -door_x - 0.50, -door_x + 0.50
            if dl - x0 > 0.02:
                P.append(box(x0, dl, y0, y1, 0.24, 0.42, M['plinth'], 0.006))
            if x1 - dr > 0.02:
                P.append(box(dr, x1, y0, y1, 0.24, 0.42, M['plinth'], 0.006))
        else:
            P.append(box(x0, x1, y0, y1, 0.0, 0.42, M['plinth'], 0.006))          # rodapé
    # laje com pingadeira, platibanda e rufo
    o = 0.16
    P.append(box(-W / 2 - o, W / 2 + o, -D / 2 - o, D / 2 + o, top, top + 0.12, M['frame'], 0.01))
    for (x0, x1, y0, y1) in ((-W / 2 - o, W / 2 + o, D / 2 + o - 0.12, D / 2 + o), (-W / 2 - o, W / 2 + o, -D / 2 - o, -D / 2 - o + 0.12),
                             (W / 2 + o - 0.12, W / 2 + o, -D / 2 - o, D / 2 + o), (-W / 2 - o, -W / 2 - o + 0.12, -D / 2 - o, D / 2 + o)):
        P.append(box(x0, x1, y0, y1, top + 0.12, top + 0.42, M['frame'], 0.006))
        P.append(box(x0 - 0.03, x1 + 0.03, y0 - 0.03, y1 + 0.03, top + 0.42, top + 0.46, M['galvold']))
    if roof_spout:
        for sx in (-W * 0.3, W * 0.3):
            P.append(tube((sx, -D / 2 - o, top + 0.17), (sx, -D / 2 - o - 0.35, top + 0.13), 0.045, M['galvold'], verts=10))
    for k, (x, y) in enumerate(((-W * 0.2, D * 0.1), (W * 0.25, -D * 0.15))):
        P.append(cyl(x, y, top + 0.35, 0.05, 0.45, M['galvold'], verts=12)); P.append(cone(x, y, top + 0.62, 0.11, 0.02, 0.1, M['galvold'], verts=12))
    # (2026-12-03) sem as faixas de escorrido em relevo na frente: caíam em cima da porta/janela ("tiras sobrepondo a
    # entrada"); os escorridos ficam na textura (material com streaks)
    if name_front:
        st = [painted(name_front, 0, 0, 1.3, 0.32, M['stencil'], y=-0.0005)]
        move(st, (0, -D / 2 - 0.003, 0.24 + 2.62)); rot(st, math.pi)              # vira para +Y (frente)
        P += st
    return P

def build_station2(d):
    st2_mats()
    for k in ("BTSCabinet", "SignHighVoltage", "SignRestricted", "SignRF", "SignStation"):
        for o in d.pop(k, []): bpy.data.objects.remove(o, do_unlink=True)
    # -------- Shelter_6x5 (casa de equipamentos) e Shelter_Booth (guarita 2,6×2,4, porta em x = -0,45)
    d['Shelter_6x5'] = shelter(6.0, 5.0, 3.0, M['shelterwall'], "MFC-01", door_x=0.0)
    d['Shelter_Booth'] = shelter(2.6, 2.4, 2.5, M['whitewash2'], None, roof_spout=False, door_x=-0.45)
    # -------- SteelDoor: folha de aço (origem na dobradiça, x 0→0,96) com almofadas estampadas, veneziana, barra, PERIGO apagado
    S = [box(0.0, 0.96, -0.025, 0.025, 0.0, 2.08, M['steeldoor'], 0.008)]
    for (z0, z1) in ((0.12, 0.95), (1.15, 1.95)):
        S.append(box(0.1, 0.86, -0.031, -0.025, z0, z1, M['steeldoor'], 0.006))
        S.append(box(0.1, 0.86, 0.025, 0.031, z0, z1, M['steeldoor'], 0.006))
    for k in range(7): S.append(beam((0.22, -0.034, 0.25 + k * 0.07), (0.74, -0.034, 0.25 + k * 0.07), 0.018, M['steeldoor']))
    for z in (0.2, 1.0, 1.85): S.append(cyl(0.0, 0.0, z, 0.018, 0.14, M['galvold'], verts=10))
    S.append(box(0.8, 0.9, -0.05, -0.03, 0.98, 1.12, M['galvold'])); S.append(beam((0.85, -0.06, 1.05), (0.68, -0.06, 1.05), 0.022, M['chrome']))
    sg = [painted("PERIGO\nNÃO ENTRE", 0, 0, 0.5, 0.25, M['stencil'], y=-0.0005)]; move(sg, (0.48, -0.031, 1.58)); S += sg
    d['SteelDoor'] = S
    # -------- GenSet: grupo gerador (mesmo vão do antigo: x −1→0,95, y ±0,5, 1,15 m) — chanfros, portas, venezianas
    G = [box(-1.0, 0.95, -0.5, 0.5, 0.0, 0.06, M['steelold'])]
    for sy in (-0.47, 0.47): G.append(box(-1.0, 0.95, sy - 0.03, sy + 0.03, 0.0, 0.14, M['steelold']))
    for x in (-0.8, 0.75):
        for sy in (-0.47, 0.47): G.append(cyl(x, sy - 0.031 * (1 if sy < 0 else -1), 0.07, 0.03, 0.01, M['black'], axis='Y', verts=12))
    G.append(box(-0.97, 0.92, -0.44, 0.44, 0.14, 1.06, M['genyel'], 0.035))
    G.append(box(-0.95, 0.9, -0.42, 0.42, 1.06, 1.13, M['genyel'], 0.03))                       # tampa abaulada
    G.append(cyl(-0.05, 0, 1.12, 0.4, 1.7, M['genyel'], axis='X', verts=24)); G[-1].scale = (1, 1.0, 0.12); 
    for side in (-1, 1):
        for k in range(10): G.append(beam((-0.85 + k * 0.08, side * 0.445, 0.45), (-0.85 + k * 0.08, side * 0.445 + side * 0.025, 0.95), 0.012, M['genyel']))
        G.append(box(-0.88, -0.07, side * 0.442, side * 0.444, 0.42, 0.98, M['mesh']))
        for x0 in (-0.9, 0.0):
            G.append(box(x0 + 0.02, x0 + 0.86, side * 0.441, side * 0.443, 0.2, 1.02, M['genyel']))
            G.append(cbox(x0 + 0.78, side * 0.452, 0.62, 0.04, 0.02, 0.1, M['black'], 0.005))
            for zz in (0.3, 0.9): G.append(cyl(x0 + 0.04, side * 0.447, zz, 0.012, 0.08, M['steelold'], verts=8))
    # painel de controle (lado +X) com visor, instrumentos e botão de emergência
    G.append(box(0.92, 0.94, -0.3, 0.3, 0.45, 0.98, M['steelold']))
    G.append(box(0.94, 0.945, -0.26, 0.26, 0.5, 0.94, M['darkglass']))
    for i, y in enumerate((-0.15, 0.0, 0.15)): G.append(cyl(0.935, y, 0.82, 0.045, 0.012, M['gauge'], axis='X', verts=20))
    G.append(cyl(0.95, -0.15, 0.6, 0.035, 0.03, M['red'], axis='X', verts=16)); G.append(cbox(0.95, 0.12, 0.6, 0.02, 0.12, 0.05, M['black']))
    # radiador (lado −X) com grade, silencioso + escapamento com chapéu, olhal de içamento, bocal de combustível
    G.append(box(-0.975, -0.97, -0.36, 0.36, 0.25, 0.98, M['mesh']))
    for k in range(9): G.append(box(-0.985, -0.975, -0.36, 0.36, 0.28 + k * 0.08, 0.3 + k * 0.08, M['genyel']))
    G.append(cyl(0.35, 0.0, 1.22, 0.11, 0.5, M['steelold'], axis='X', verts=18))
    G.append(tube((0.62, 0.0, 1.22), (0.66, 0.0, 1.5), 0.04, M['steelold'], verts=10)); G.append(cyl(0.66, 0.0, 1.53, 0.07, 0.015, M['steelold'], verts=12))
    G.append(torus(-0.05, 0, 1.2, 0.06, 0.012, M['steelold'], rotation=(math.pi / 2, 0, 0), seg=16, minor=6))
    G.append(cyl(-0.7, -0.3, 1.16, 0.04, 0.05, M['black'], verts=12))
    pl = [painted("25 kVA\nDIESEL", 0, 0, 0.32, 0.12, M['inkfade_y'], y=-0.0004)]; move(pl, (0.45, -0.442, 0.95)); G += pl
    d['GenSet'] = G
    # -------- TowerFooting: 4 sapatas na base das pernas (±2,5), chapa + chumbadores, anel de cobre e brita
    T = [box(-3.25, 3.25, -3.25, 3.25, 0.0, 0.035, M['gravel'])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 2.5, sy * 2.5
            T.append(box(cx - 0.42, cx + 0.42, cy - 0.42, cy + 0.42, -0.2, 0.3, M['frame'], 0.03))
            T.append(box(cx - 0.36, cx + 0.36, cy - 0.36, cy + 0.36, 0.3, 0.38, M['frame'], 0.03))
            T.append(box(cx - 0.24, cx + 0.24, cy - 0.24, cy + 0.24, 0.38, 0.41, M['galvold']))
            for bx in (-0.17, 0.17):
                for by in (-0.17, 0.17):
                    T.append(cyl(cx + bx, cy + by, 0.46, 0.016, 0.1, M['galvold'], verts=8)); T.append(cyl(cx + bx, cy + by, 0.425, 0.03, 0.025, M['galvold'], verts=6))
            T.append(tube((cx, cy, 0.05), (cx - sx * 0.1, cy, 0.4), 0.008, M['copper'], verts=6))
    for (a, b) in (((-2.5, -2.9), (2.5, -2.9)), ((2.9, -2.5), (2.9, 2.5)), ((2.5, 2.9), (-2.5, 2.9)), ((-2.9, 2.5), (-2.9, -2.5))):
        T.append(tube((a[0], a[1], 0.045), (b[0], b[1], 0.045), 0.009, M['copper'], verts=6))
    d['TowerFooting'] = T
    # -------- BTSCabinet (refeito): chapéu com aba, rodapé, porta dupla com dobradiças, venezianas com capota, prensa-cabos
    C = [box(-0.5, 0.5, -0.42, 0.42, 0.0, 0.14, M['frame'], 0.02)]
    C.append(box(-0.45, 0.45, -0.37, 0.37, 0.14, 0.24, M['steelold']))
    C.append(box(-0.44, 0.44, -0.36, 0.36, 0.24, 1.92, M['cabinet'], 0.025))
    C.append(box(-0.49, 0.49, -0.42, 0.41, 1.92, 1.97, M['cabinet'], 0.012)); C.append(box(-0.47, 0.47, -0.4, 0.39, 1.97, 2.0, M['cabinet'], 0.012))
    for x0, x1 in ((-0.42, -0.005), (0.005, 0.42)):
        C.append(box(x0, x1, -0.375, -0.36, 0.3, 1.86, M['cabinet'], 0.006))
    for x in (-0.43, 0.43):
        for z in (0.5, 1.6): C.append(cyl(x, -0.37, z, 0.012, 0.1, M['galvold'], verts=8))
    for x in (-0.06, 0.06): C.append(box(x - 0.012, x + 0.012, -0.395, -0.375, 0.95, 1.2, M['black'], 0.004))
    for side in (-1, 1):
        for k in range(6):
            z = 1.25 + k * 0.08
            C.append(beam((side * 0.445, -0.2, z), (side * 0.445, 0.2, z), 0.012, M['cabinet']))
        C.append(box(side * 0.44 - 0.03, side * 0.44 + 0.03, -0.24, 0.24, 1.72, 1.75, M['cabinet']))
    for k in range(5): C.append(cyl(-0.2 + k * 0.1, 0.38, 0.26, 0.02, 0.06, M['black'], axis='Y', verts=10)); C.append(tube((-0.2 + k * 0.1, 0.42, 0.26), (-0.2 + k * 0.1, 0.5, 0.05), 0.016, M['cable'], verts=6))
    lb = [painted("MFC-01  BTS 2", 0, 0, 0.3, 0.05, M['inkfade_k'], y=-0.0004)]; move(lb, (-0.22, -0.375, 1.66)); C += lb
    wy = [plate(0.14, 0.12, 0.01, -0.0013, 0.0, M['yellow'])]; wy[0].location = (0.22, -0.376, 1.62); C += wy
    d['BTSCabinet'] = C
    # -------- placas gastas (substituem as primeiras)
    d['SignHighVoltage'] = worn_sign("PERIGO\nALTA TENSÃO\nRISCO DE MORTE", 0.5, 0.36, M['yellow'], M['inkfade_y'])
    d['SignRestricted'] = worn_sign("ÁREA RESTRITA\nPROIBIDA A ENTRADA\nDE PESSOAS NÃO AUTORIZADAS", 0.62, 0.42, M['filmwhite'], M['inkfade_w'])
    d['SignRF'] = worn_sign("ATENÇÃO\nRADIAÇÃO NÃO IONIZANTE\nNÃO PERMANEÇA\nPRÓXIMO ÀS ANTENAS", 0.42, 0.46, M['yellow'], M['inkfade_y'])
    d['SignStation'] = worn_sign("ESTAÇÃO REPETIDORA\nMORRO DO FACHO\nTELECOM  -  SITE MFC-01", 1.1, 0.55, M['filmwhite'], M['inkfade_k'], z0=0.95, post=True)
    # -------- BarbedWire3m: 3 fios farpados sobre os braços do alambrado (painel de 3 m, braços em x = ±1,5)
    Bw = []
    for k in (1, 2, 3):
        y, z = -0.083 * k, 2.2 + 0.083 * k
        Bw.append(tube((-1.5, y, z), (1.5, y, z - 0.015 * (k % 2)), 0.004, M['steelold'], verts=5))
        x = -1.45
        while x < 1.45:
            Bw.append(beam((x - 0.02, y - 0.02, z - 0.02), (x + 0.02, y + 0.02, z + 0.02), 0.004, M['steelold']))
            Bw.append(beam((x + 0.02, y - 0.02, z - 0.02), (x - 0.02, y + 0.02, z + 0.02), 0.004, M['steelold']))
            x += 0.15
    d['BarbedWire3m'] = Bw
    # -------- ServicePole: poste de entrada de energia (concreto 9 m) com cruzeta, isoladores, transformador, ramal e medidor
    Sp = [cone(0, 0, 4.5, 0.17, 0.1, 9.0, M['polegrey'], verts=16)]
    Sp.append(box(-0.9, 0.9, -0.06, 0.06, 8.3, 8.42, M['polegrey']))
    for x in (-0.75, 0.0, 0.75):
        Sp.append(cyl(x, 0, 8.52, 0.05, 0.18, M['ceramic'], verts=12))
        for zz in (8.48, 8.55): Sp.append(cyl(x, 0, zz, 0.075, 0.02, M['ceramic'], verts=12))
    Sp.append(cyl(0, -0.42, 7.1, 0.3, 0.85, M['transformer'], verts=24)); Sp.append(cyl(0, -0.42, 7.56, 0.32, 0.05, M['transformer'], verts=24))
    for x in (-0.12, 0.0, 0.12): Sp.append(cyl(x, -0.42, 7.68, 0.025, 0.18, M['ceramic'], verts=10))
    Sp.append(box(-0.08, 0.08, -0.14, 0.0, 6.9, 7.2, M['galvold']))
    for x, xa in ((-0.12, -0.75), (0.0, 0.0), (0.12, 0.75)): Sp.append(tube((x, -0.42, 7.77), (xa, 0.0, 8.6), 0.006, M["black"], verts=5))
    Sp.append(tube((0.0, -0.18, 6.7), (0.0, -0.18, 1.9), 0.025, M['galvold'], verts=10))
    Sp.append(box(-0.22, 0.22, -0.32, -0.18, 1.2, 1.8, M['cabinet'], 0.01)); Sp.append(box(-0.12, 0.12, -0.325, -0.32, 1.45, 1.65, M['darkglass']))
    Sp.append(tube((0.0, -0.25, 1.2), (0.0, -0.25, 0.0), 0.022, M['galvold'], verts=10))
    d['ServicePole'] = Sp
    # -------- extintor na caixa, barramento de terra, passagem de cabos na parede (origem na parede, saem para −Y)
    E = [box(-0.2, 0.2, -0.22, 0.0, 0.0, 0.62, M['red'], 0.01), box(-0.18, 0.18, -0.225, -0.22, 0.04, 0.58, M['darkglass'])]
    E.append(cyl(0, -0.12, 0.27, 0.08, 0.45, M['extred'], verts=18)); E.append(cyl(0, -0.12, 0.52, 0.03, 0.06, M['black'], verts=10))
    ex = [painted("EXTINTOR", 0, 0, 0.3, 0.06, M['stencil_w'], y=-0.0004)]; move(ex, (0, -0.226, 0.66)); E += ex
    d['ExtinguisherBox'] = E
    Gb = [box(-0.3, 0.3, -0.05, -0.03, 0.0, 0.05, M['copper'])]
    for x in (-0.25, 0.25): Gb.append(box(x - 0.02, x + 0.02, -0.04, 0.0, -0.02, 0.07, M['ceramic']))
    for k in range(5): Gb.append(tube((-0.2 + k * 0.1, -0.06, 0.02), (-0.2 + k * 0.1 + 0.05, -0.08, -0.9), 0.009, M['copper'] if k % 2 else M['hose'], verts=6))
    d['GroundBar'] = Gb
    Ce = [box(-0.35, 0.35, -0.05, 0.0, -0.3, 0.3, M['galvold'], 0.01)]
    for i in range(3):
        for j in range(2):
            Ce.append(cyl(-0.2 + i * 0.2, -0.07, -0.1 + j * 0.2, 0.055, 0.05, M['rubber'], axis='Y', verts=14))
            if (i + j) % 2 == 0: Ce.append(tube((-0.2 + i * 0.2, -0.09, -0.1 + j * 0.2), (-0.2 + i * 0.2, -0.4, -0.1 + j * 0.2 + 0.25), 0.02, M['cable'], verts=6))
    d['CableEntry'] = Ce
    # -------- chão: pneus empilhados, caixotes, lixo, manchas de óleo, brita solta
    Ti = []
    for k, (x, y, z) in enumerate(((0, 0, 0.11), (0.05, 0.03, 0.33), (0.7, 0.2, 0.11))):
        Ti.append(torus(x, y, z, 0.3, 0.11, M['tire'], seg=24, minor=10))
    d['TireStack'] = Ti
    Cr = []
    for (x, y, z, a) in ((0, 0, 0, 0.0), (0.62, 0.05, 0, 0.1), (0.3, 0.02, 0.42, -0.15)):
        cr = []
        for k in range(4): cr.append(box(-0.28, 0.28, -0.22, 0.22, k * 0.105, k * 0.105 + 0.085, M['crate'], 0.004))
        for sx in (-0.27, 0.27): cr.append(box(sx - 0.02, sx + 0.02, -0.23, 0.23, 0.0, 0.41, M['crate']))
        rot(cr, a); move(cr, (x, y, z)); Cr += cr
    d['CrateStack'] = Cr
    Li = []
    for (x, y, a) in ((0, 0, 0.3), (0.35, 0.2, 1.4), (-0.25, 0.3, 2.2)):
        c_ = cyl(x, y, 0.033, 0.033, 0.12, M['can'], axis='X', verts=12); c_.rotation_euler = (0, 0, a); Li.append(c_)
    Li.append(box(0.1, 0.19, -0.3, -0.24, 0.0, 0.02, M['paper'])); Li.append(box(-0.4, -0.3, -0.1, -0.02, 0.0, 0.004, M['paper']))
    Li.append(cyl(0.5, -0.2, 0.035, 0.035, 0.24, M['darkglass'], axis='X', verts=12))
    d['Litter'] = Li
    Oi = []
    for (x, y, r) in ((0, 0, 0.55), (0.45, 0.25, 0.3), (-0.3, 0.35, 0.22)):
        o_ = cyl(x, y, 0.003, r, 0.006, M['oil'], verts=20); o_.scale = (1.0, 0.75, 1.0); Oi.append(o_)
    d['OilStain'] = Oi
    d['GravelPatch'] = [box(-2.0, 2.0, -2.0, 2.0, 0.0, 0.03, M['gravel'])]
    return d



# ====================================================================== ESTAÇÃO — RODADA 3 (2026-12-03)
# Pedido: "melhore a riqueza de detalhes da estação repetidora e deixe mais realista". Grupo "station3" (StationYard.fbx):
# antenas de MICRO-ONDAS com radome na torre (o que faz dela uma repetidora), eletrodutos com caixas de passagem nas
# paredes, entulho de obra (concreto quebrado com ferragem) e tábuas largadas.
def build_station3():
    st2_mats()
    M['radome'] = K.material("StRadome", lin((0.78, 0.78, 0.74)), rough=0.7, dirt=0.55, streaks=0.7, color_var=0.08)
    M['shroud'] = K.material("StShroud", lin((0.66, 0.67, 0.65)), rough=0.45, metal=0.6, dirt=0.45, streaks=0.6, rust=0.15)
    M['pvc'] = K.material("StConduitPVC", lin((0.55, 0.56, 0.55)), rough=0.5, dirt=0.5, streaks=0.5, color_var=0.05)
    M['rebar'] = K.material("StRebar", lin((0.25, 0.14, 0.08)), rough=0.8, metal=0.6, rust=0.9)
    M['broken'] = K.material("StBrokenConcrete", lin((0.55, 0.54, 0.50)), rough=0.95, dirt=0.55, ground_dirt=0.7, color_var=0.15, bump=0.6, bump_scale=60.0)
    M['plank'] = K.material("StPlankGrey", lin((0.40, 0.35, 0.28)), rough=0.9, wood=True, dirt=0.55, color_var=0.25)
    M['cable'] = K.material("StCableBlack", lin((0.03, 0.03, 0.035)), rough=0.55)
    d = {}
    # -------- MicrowaveDish: tambor (shroud) Ø1,2 com radome abaulado na frente (-Y), refletor atrás, quadro e
    # tirantes até o tubo de fixação vertical (origem no eixo do tubo, meio da altura)
    R = 0.6; P = []
    P.append(cyl(0, -0.55, 0, R, 0.42, M['shroud'], axis='Y', verts=40))
    P.append(cyl(0, -0.55 - 0.215, 0, R + 0.025, 0.03, M['shroud'], axis='Y', verts=40))           # aro da frente
    dome = sphere(0, -0.55 - 0.23, 0, R * 0.99, M['radome'], scale=(1, 0.16, 1), seg=40); P.append(dome)
    # refletor (paraboloide) atrás do tambor
    verts, faces = [], []; NR, NA, F = 7, 40, 0.75
    for i in range(NR + 1):
        r = R * 1.02 * i / NR
        for j in range(NA):
            a = 2 * math.pi * j / NA; verts.append((r * math.cos(a), -0.34 + r * r / (4 * F), r * math.sin(a)))
    for i in range(NR):
        for j in range(NA): faces.append((i * NA + j, i * NA + (j + 1) % NA, (i + 1) * NA + (j + 1) % NA, (i + 1) * NA + j))
    P.append(_mesh(verts, faces, M['shroud'], "refl"))
    P.append(torus(0, -0.30, 0, 0.42, 0.025, M['galvold'], rotation=(math.pi / 2, 0, 0), seg=32, minor=8))   # anel traseiro
    for (x, z) in ((0.3, 0.3), (-0.3, 0.3), (0.3, -0.3), (-0.3, -0.3)):
        P.append(beam((x, -0.3, z), (0.0, -0.06, z * 0.9), 0.035, M['galvold']))                  # braços até o tubo
    P.append(beam((0.0, -0.06, -0.35), (0.0, -0.06, 0.35), 0.06, M['galvold']))
    P.append(tube((0, 0, -0.95), (0, 0, 0.95), 0.045, M['galvold'], verts=12))                      # tubo de fixação
    for z in (-0.3, 0.3):
        P.append(box(-0.07, 0.07, -0.08, 0.06, z - 0.05, z + 0.05, M['galvold'], 0.01))           # abraçadeiras
        for sx in (-0.05, 0.05): P.append(cyl(sx, 0.07, z, 0.012, 0.06, M['steel'], axis='Y', verts=8))
    for sx in (-1, 1): P.append(tube((sx * 0.5, -0.4, 0.1), (sx * 0.12, 0.0, 0.75), 0.016, M['galvold'], verts=8))   # tirantes
    P.append(tube((0, -0.36, -0.12), (0.03, -0.1, -0.5), 0.025, M['cable'], verts=8))               # guia de onda saindo
    P.append(tube((0.03, -0.1, -0.5), (0.05, 0.02, -0.95), 0.025, M['cable'], verts=8))
    d['MicrowaveDish'] = P
    # -------- ConduitRun: 2 eletrodutos de PVC na parede (3,2 m em X, a 2,2 m), abraçadeiras, 2 caixas de passagem e a
    # descida até a caixa de baixo (origem: parede y=0, chão)
    C = []
    for z in (2.2, 2.12):
        C.append(tube((-1.55, -0.045, z), (1.45, -0.045, z), 0.017, M['pvc'], verts=10))
    for k in range(6):
        x = -1.4 + k * 0.56
        for z in (2.2, 2.12): C.append(box(x - 0.012, x + 0.012, -0.068, 0.0, z - 0.022, z + 0.022, M['galvold']))
    C.append(box(-1.75, -1.53, -0.1, 0.0, 2.05, 2.3, M['pvc'], 0.008)); C.append(box(-1.77, -1.51, -0.105, -0.095, 2.03, 2.32, M['pvc'], 0.006))
    C.append(box(1.43, 1.65, -0.1, 0.0, 2.05, 2.3, M['pvc'], 0.008)); C.append(box(1.41, 1.67, -0.105, -0.095, 2.03, 2.32, M['pvc'], 0.006))
    for x in (1.5, 1.58): C.append(tube((x, -0.045, 2.05), (x, -0.045, 0.62), 0.017, M['pvc'], verts=10))
    for z in (1.7, 1.2, 0.8):
        C.append(box(1.47, 1.61, -0.068, 0.0, z - 0.012, z + 0.012, M['galvold']))
    C.append(box(1.38, 1.7, -0.13, 0.0, 0.3, 0.62, M['galvold'], 0.01)); C.append(cbox(1.54, -0.135, 0.46, 0.05, 0.01, 0.05, M['black']))
    sg = [painted("QDF", 0, 0, 0.18, 0.06, M['stencil'], y=-0.0005)]; move(sg, (1.54, -0.131, 0.56)); C += sg
    C.append(tube((-1.64, -0.06, 2.05), (-1.64, -0.08, 1.75), 0.012, M['cable'], verts=6))        # cabo solto pendurado
    C.append(tube((-1.64, -0.08, 1.75), (-1.56, -0.18, 1.45), 0.012, M['cable'], verts=6))
    d['ConduitRun'] = C
    # -------- RubblePile: concreto quebrado com ferragem, tijolos, pó de cimento
    rnd = random.Random(31); Rb = []
    for k in range(9):
        a = rnd.uniform(0, 6.28); rr = rnd.uniform(0.0, 0.75)
        x, y = math.cos(a) * rr, math.sin(a) * rr * 0.7
        sx, sy, sz = rnd.uniform(0.25, 0.6), rnd.uniform(0.2, 0.45), rnd.uniform(0.08, 0.16)
        o = rock(x, y, sz * 0.45 + (0.1 if rr < 0.35 else 0.0), max(sx, sy) * 0.5, M["broken"], scale=(1.0, sy / sx, sz / sx * 1.6), jitter=0.2, seed=40 + k, sub=1)
        for pg in o.data.polygons: pg.use_smooth = False
        o.rotation_euler = (rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), rnd.uniform(0, 3.14)); Rb.append(o)
    for k in range(4):
        a = rnd.uniform(0, 6.28); x, y = math.cos(a) * rnd.uniform(0.1, 0.5), math.sin(a) * rnd.uniform(0.1, 0.35)
        L = rnd.uniform(0.25, 0.55); b = rnd.uniform(0, 6.28)
        Rb.append(tube((x, y, 0.1), (x + math.cos(b) * L, y + math.sin(b) * L * 0.6, 0.1 + rnd.uniform(0.04, 0.22)), 0.006, M['rebar'], verts=6))
    for k in range(5):
        x, y = rnd.uniform(-0.9, 0.9), rnd.uniform(-0.6, 0.6)
        b = cbox(x, y, 0.035, 0.19, 0.09, 0.07, M['brick'], 0.004); b.rotation_euler = (0, 0, rnd.uniform(0, 3.14)); Rb.append(b)
    du = cyl(0.0, 0.0, 0.004, 1.05, 0.008, M['cementdust'], verts=24); du.scale = (1, 0.72, 1); Rb.append(du)
    d['RubblePile'] = Rb
    # -------- PlankPile: tábuas cinzentas largadas (uma pilha torta + duas soltas)
    Pk = []
    for k in range(5):
        w = rnd.uniform(0.18, 0.26); L = rnd.uniform(2.4, 3.0)
        o = box(-L / 2, L / 2, -w / 2, w / 2, 0.0, 0.025, M['plank'], 0.003); o.location = (rnd.uniform(-0.1, 0.1), k * 0.05 - 0.1, k * 0.026)
        o.rotation_euler = (0, 0, rnd.uniform(-0.08, 0.08)); Pk.append(o)
    for (x, y, a) in ((0.4, 0.55, 0.5), (-0.3, -0.6, -0.35)):
        o = box(-1.3, 1.3, -0.1, 0.1, 0.0, 0.025, M['plank'], 0.003); o.location = (x, y, 0.0); o.rotation_euler = (0, 0, a); Pk.append(o)
    d['PlankPile'] = Pk
    return finish_group(d)



# ====================================================================== VILA SÃO BENTO — RODADA 2026-12-03
# Pedido: "aumente a complexidade de assets na vila e melhore o level design". Grupo "village2" (VillageDetail.fbx, 4096):
# cerca rústica de ripas (inteira/quebrada), poço com sarilho, forno de barro, galinheiro, casinha (privada), lenha,
# alpendres (4 e 6 m), venezianas de madeira (abertas/quebradas), cavaletes da canoa, jirau, e o que sobrou dentro das
# casas: cama, mesa com banco, fogão a lenha, prateleira com panelas.
PART = 3 if GROUP == "village3" else 2
def build_village2():
    rnd = random.Random(808)
    def R(a, b): return rnd.uniform(a, b)
    M['vplank'] = K.material("VlPlankGrey", lin((0.42, 0.37, 0.30)), rough=0.9, wood=True, dirt=0.55, color_var=0.3, ground_dirt=0.5)
    M['vplank2'] = K.material("VlPlankDark", lin((0.30, 0.24, 0.17)), rough=0.9, wood=True, dirt=0.55, color_var=0.3, ground_dirt=0.5)
    M['vpost'] = K.material("VlPostBark", lin((0.29, 0.24, 0.18)), rough=0.95, color_var=0.25, bump=0.6, bump_scale=60.0, dirt=0.55, ground_dirt=0.72)
    M['vtin'] = K.material("VlTinRusty", lin((0.44, 0.43, 0.40)), rough=0.58, metal=0.65, rust=0.72, dirt=0.58, streaks=0.65, seams=('X', 0.076), color_var=0.18)
    M['vclay'] = K.material("VlClayOven", lin((0.52, 0.34, 0.22)), rough=0.95, dirt=0.55, ground_dirt=0.60, color_var=0.22, bump=0.5, bump_scale=40.0, streaks=0.45)
    M['vplaster'] = K.material("VlPlasterOld", lin((0.64, 0.61, 0.54)), rough=0.95, dirt=0.65, ground_dirt=0.85, streaks=0.65, color_var=0.18, bump=0.45, bump_scale=60.0)
    M['vwire'] = K.material("VlWire", lin((0.35, 0.33, 0.30)), rough=0.6, metal=0.8, rust=0.5)
    M['vmattress'] = K.material("VlMattress", lin((0.52, 0.47, 0.36)), rough=0.95, dirt=0.75, color_var=0.3, bump=0.35, bump_scale=30.0)
    M['vrope'] = K.material("VlRope", lin((0.52, 0.44, 0.31)), rough=0.95, dirt=0.48)
    M['vblue'] = K.material("VlShutterBlue", lin((0.15, 0.28, 0.37)), rough=0.82, wood=True, dirt=0.60, streaks=0.50, wear=0.65, wear_color=lin((0.38, 0.33, 0.26)), color_var=0.22)
    M['vgreen'] = K.material("VlShutterGreen", lin((0.17, 0.30, 0.20)), rough=0.82, wood=True, dirt=0.60, streaks=0.50, wear=0.65, wear_color=lin((0.38, 0.33, 0.26)), color_var=0.22)
    d = {}
    def board(x0, x1, y0, y1, z0, z1, m=None): return box(x0, x1, y0, y1, z0, z1, m or (M['vplank'] if R(0, 1) < 0.6 else M['vplank2']), 0.004)
    def stake(x, y, h, r=0.05, lean=(0.0, 0.0)):
        return tube((x, y, -0.05), (x + lean[0], y + lean[1], h), r * R(0.85, 1.15), M['vpost'], verts=8)
    # -------- cercas de ripas (3 m ao longo de X, origem no chão, centro)
    def fence(broken):
        F = []
        for x in (-1.5, 0.0, 1.5): F.append(stake(x + R(-0.04, 0.04), 0.04, R(1.35, 1.55), lean=(R(-0.04, 0.04), R(-0.05, 0.05)) if not (broken and x == 1.5) else (0.25, 0.1)))
        for z in (0.35, 1.05):
            if broken and z == 1.05:
                F.append(beam((-1.5, 0.0, 1.05), (0.9, -0.02, 0.2), 0.05, M['vplank2']))           # tábua solta, caída
            else:
                F.append(board(-1.55, 1.55, 0.005, 0.03, z - 0.05 + R(-0.02, 0.02), z + 0.05))
        x = -1.45
        while x < 1.45:
            w = R(0.07, 0.12); h = R(1.05, 1.4)
            skip = R(0, 1) < (0.35 if broken else 0.12)
            if not skip:
                s = board(x, x + w, -0.018, 0.004, R(0.0, 0.08), h); s.rotation_euler = (0, R(-0.05, 0.05), 0); F.append(s)
            x += w + R(0.03, 0.08)
        if broken:
            for k in range(3):
                s = board(-0.05, 0.05, -0.012, 0.0, 0.0, R(1.0, 1.3)); s.rotation_euler = (math.pi / 2 - R(0.0, 0.15), 0, R(-0.6, 0.6)); s.location = (R(-1.2, 1.2), R(-0.3, -1.1), 0.02); F.append(s)
        return F
    d['RusticFence3m'] = fence(False)
    d['RusticFenceBroken3m'] = fence(True)
    # -------- poço: boca de tijolo rebocado (Ø1,24), tampa de tábua pela metade, sarilho com manivela, corda, balde, telhadinho
    W = [cyl(0, 0, 0.38, 0.62, 0.76, M['vplaster'], verts=32), cyl(0, 0, 0.79, 0.66, 0.07, M['vplaster'], verts=32), cyl(0, 0, 0.83, 0.52, 0.004, M['soot'], verts=32)]
    for k in range(9):    # tijolos aparecendo onde o reboco caiu
        a = R(0, 6.28); z = R(0.15, 0.65); b = cbox(math.cos(a) * 0.615, math.sin(a) * 0.615, z, 0.2, 0.03, 0.07, M['brick']); b.rotation_euler = (0, 0, a + math.pi / 2); W.append(b)
    for k in range(4): W.append(board(-0.55, 0.05, -0.5 + k * 0.13, -0.39 + k * 0.13, 0.83, 0.86))   # tampa de tábuas (metade)
    for sx in (-0.72, 0.72): W.append(box(sx - 0.06, sx + 0.06, -0.06, 0.06, 0.0, 1.85, M['vpost'], 0.01))
    W.append(cyl(0, 0, 1.3, 0.075, 1.3, M['vplank2'], axis='X', verts=14))
    W.append(beam((0.78, 0, 1.3), (0.78, -0.25, 1.3), 0.03, M['iron'])); W.append(beam((0.78, -0.25, 1.3), (0.9, -0.25, 1.3), 0.025, M['vplank2']))
    W.append(torus(0.1, 0, 1.3, 0.085, 0.012, M['vrope'], rotation=(0, math.pi / 2, 0), seg=16, minor=6))
    W.append(tube((0.1, -0.08, 1.28), (0.25, -0.55, 0.88), 0.008, M['vrope'], verts=6))
    W.append(cone(0.3, -0.58, 0.97, 0.13, 0.11, 0.22, M['galvold'], verts=18)); W.append(torus(0.3, -0.58, 1.09, 0.13, 0.006, M['iron'], seg=18, minor=5))
    for sy in (-1, 1):
        o = box(-0.95, 0.95, 0.0, 0.62, -0.01, 0.01, M['vtin']); o.rotation_euler = (sy * 0.45, 0, 0); o.location = (0, 0, 1.92); 
        if sy < 0: o.rotation_euler = (0.45, 0, math.pi)
        W.append(o)
    W.append(box(-0.98, 0.98, -0.03, 0.03, 1.85, 1.95, M['vpost']))
    d['Well'] = W
    # -------- forno de barro: base de tijolo, cúpula de barro, boca com fuligem, chaminé curta, lenha na base
    O = [box(-0.65, 0.65, -0.55, 0.55, 0.0, 0.62, M['brick'], 0.01), box(-0.68, 0.68, -0.58, 0.58, 0.6, 0.66, M['vplaster'], 0.01)]
    O.append(sphere(0, 0.05, 0.66, 0.55, M['vclay'], scale=(1.0, 0.95, 0.85), seg=24))
    # boca em arco NA cúpula: aro de barro + fundo escuro rente à superfície, fuligem subindo
    O.append(box(-0.17, 0.17, -0.47, -0.44, 0.66, 0.86, M['soot'])); O.append(cyl(0, -0.455, 0.86, 0.17, 0.03, M['soot'], axis='Y', verts=16))
    for k in range(9):
        a = math.pi * k / 8; O.append(cbox(math.cos(a) * 0.2, -0.47, 0.86 + math.sin(a) * 0.2, 0.08, 0.06, 0.06, M['vclay']))
    for sx in (-0.2, 0.2): O.append(box(sx - 0.04, sx + 0.04, -0.5, -0.44, 0.66, 0.86, M['vclay']))
    O.append(cyl(0, 0.25, 1.15, 0.08, 0.35, M['vclay'], verts=12)); O.append(cyl(0, 0.25, 1.33, 0.05, 0.01, M['soot'], verts=12))
    O.append(box(-0.5, 0.5, -0.56, -0.5, 0.05, 0.45, M['soot']))
    for k in range(6): O.append(cyl(-0.38 + k * 0.15, -0.3, 0.12 + (k % 2) * 0.1, 0.05, 0.5, M['bark'], axis='Y', verts=8))
    d['ClayOven'] = O
    # -------- galinheiro 2,0 × 1,4 × 1,6: esteios, fundo de tábua, tela nas outras faces, porta de tela, telhado de zinco, poleiro
    C = []
    for (x, y, h) in ((-1, -0.7, 1.65), (1, -0.7, 1.65), (-1, 0.7, 1.45), (1, 0.7, 1.45)): C.append(box(x - 0.04, x + 0.04, y - 0.04, y + 0.04, 0.0, h, M['vplank2']))
    for (y, h) in ((-0.7, 1.62), (0.7, 1.42)): C.append(box(-1.02, 1.02, y - 0.03, y + 0.03, h - 0.08, h, M['vplank2']))
    for k in range(8): C.append(board(-1.0, 1.0, 0.66, 0.7, k * 0.18, k * 0.18 + 0.17))
    for x in [i * 0.1 - 1.0 for i in range(21)]: C.append(beam((x, -0.71, 0.0), (x, -0.71, 1.58), 0.004, M['vwire']))
    for z in [i * 0.1 for i in range(16)]: C.append(beam((-1.0, -0.71, z), (1.0, -0.71, z), 0.004, M['vwire']))
    for sx in (-1, 1):
        for y in [i * 0.1 - 0.7 for i in range(15)]: C.append(beam((sx * 1.01, y, 0.0), (sx * 1.01, y, 1.62 - (y + 0.7) / 1.4 * 0.2), 0.004, M['vwire']))
        for z in [i * 0.12 for i in range(12)]: C.append(beam((sx * 1.01, -0.7, z), (sx * 1.01, 0.7, z), 0.004, M['vwire']))
    r_ = box(-1.15, 1.15, -0.85, 0.85, -0.01, 0.01, M['vtin']); r_.rotation_euler = (math.atan2(0.2, 1.4), 0, 0); r_.location = (0, 0, 1.58); C.append(r_)
    C.append(beam((-0.95, 0.0, 0.7), (0.95, 0.0, 0.7), 0.025, M['vpost'])); C.append(beam((0.4, -0.72, 0.0), (0.7, -1.2, -0.02), 0.06, M['vplank']))
    C.append(cyl(-0.5, 0.2, 0.06, 0.12, 0.1, M['galvold'], verts=14))
    for k in range(10):
        s = box(-0.02, 0.02, -0.004, 0.004, 0.0, 0.002, M['straw']); s.location = (R(-0.9, 0.9), R(-0.6, 0.6), 0.003); s.rotation_euler = (0, 0, R(0, 3.14)); s.scale = (1, 10, 1); C.append(s)
    d['ChickenCoop'] = C
    # -------- casinha (privada) 1,1 × 1,1: tábuas verticais, porta entreaberta, telhado de zinco de uma água
    P = []
    for side in range(4):
        n = 9
        for k in range(n):
            if side == 0 and 2 <= k <= 6: continue
            x = -0.55 + (k + 0.5) * 1.1 / n; h = 2.05 if side != 2 else 1.85
            if side == 1: h = 1.85 + (2.05 - 1.85) * (1 - (k + 0.5) / n)
            if side == 3: h = 1.85 + (2.05 - 1.85) * ((k + 0.5) / n)
            hh = 2.05 if side == 0 else (1.85 if side == 2 else h)
            b = board(x - 0.058, x + 0.058, -0.012, 0.012, 0.0, hh)
            if side == 0: b.location = (0, -0.55, 0)
            elif side == 2: b.location = (0, 0.55, 0)
            elif side == 1: b.rotation_euler = (0, 0, math.pi / 2); b.location = (0.55, 0, 0)
            else: b.rotation_euler = (0, 0, math.pi / 2); b.location = (-0.55, 0, 0)
            P.append(b)
    dr = [board(0.0, 0.64, -0.02, 0.0, 0.05, 1.95)]; dr.append(board(0.04, 0.6, -0.045, -0.02, 0.4, 0.5)); dr.append(board(0.04, 0.6, -0.045, -0.02, 1.5, 1.6))
    rot(dr, -0.7, 'Z'); move(dr, (-0.32, -0.56, 0)); P += dr
    rf = box(-0.75, 0.75, -0.75, 0.75, -0.01, 0.01, M['vtin']); rf.rotation_euler = (-math.atan2(0.2, 1.1), 0, 0); rf.location = (0, 0, 1.97); P.append(rf)
    P.append(box(-0.3, 0.3, 0.05, 0.5, 0.0, 0.45, M['vplank2']))
    d['Outhouse'] = P
    # -------- lenha empilhada entre estacas (1,8 m em X, 1 m de altura, toras de 0,5 m em Y)
    Lp = [stake(-0.95, 0, 1.15), stake(0.95, 0, 1.1), stake(-0.95, 0.35, 0.6, 0.03), stake(0.95, 0.35, 0.6, 0.03)]
    for row in range(6):
        for k in range(10 - (row % 2)):
            x = -0.85 + k * 0.18 + (row % 2) * 0.09 + R(-0.015, 0.015); r = R(0.065, 0.085)
            Lp.append(cyl(x, 0.17 + R(-0.03, 0.03), 0.08 + row * 0.155, r, R(0.45, 0.55), M['bark'], axis='Y', verts=8))
            Lp.append(cyl(x, 0.17 - 0.26, 0.08 + row * 0.155, r * 0.95, 0.01, M['logend'], axis='Y', verts=8))
    d['WoodPile'] = Lp
    # -------- alpendres (origem na base da parede da frente; saem para -Y): esteios, frechal, caibros, zinco, banco
    def porch(Wd):
        A = []
        for sx in (-1, 1): A.append(tube((sx * (Wd / 2 - 0.2), -1.9, 0.0), (sx * (Wd / 2 - 0.2) + R(-0.04, 0.04), -1.9, 2.3), 0.07, M['vpost'], verts=10))
        A.append(box(-Wd / 2, Wd / 2, -1.97, -1.83, 2.22, 2.36, M['vplank2'], 0.01))
        n = int(Wd / 0.6) + 1
        for k in range(n):
            x = -Wd / 2 + 0.1 + k * (Wd - 0.2) / (n - 1)
            A.append(beam((x, 0.0, 2.82), (x, -2.15, 2.28), 0.06, M['vplank2']))
        t = box(-Wd / 2 - 0.15, Wd / 2 + 0.15, -2.35, 0.05, -0.01, 0.01, M['vtin'])
        t.rotation_euler = (math.atan2(0.54, 2.15), 0, 0); t.location = (0, 0, 2.86); A.append(t)
        A.append(box(-Wd / 2, Wd / 2, -2.0, 0.0, 0.0, 0.2, M['vplaster'], 0.01))                    # calçada de cimento rachada
        if Wd > 5:
            A.append(board(1.25, 2.65, -0.35, -0.05, 0.62, 0.66))   # banco na PONTA (antes tampava a porta)
            for x in (1.4, 2.5): A.append(board(x - 0.03, x + 0.03, -0.32, -0.08, 0.2, 0.62))
        return A
    d['Alpendre4'] = porch(4.0)
    d['Alpendre6'] = porch(6.0)
    # -------- venezianas (origem: centro de baixo do vão 1,2 × 1,1, na face de fora da parede; saem para -Y)
    def shutters(mat, broken):
        S = [board(-0.66, 0.66, -0.05, 0.0, -0.06, 0.0, M['vplank2']), board(-0.66, 0.66, -0.05, 0.0, 1.1, 1.16, M['vplank2'])]
        for sx in (-1, 1): S.append(board(sx * 0.6 - 0.06, sx * 0.6 + 0.06, -0.05, 0.0, -0.06, 1.16, M['vplank2']))
        for sx in (-1, 1):
            leaf = [board(0.0, 0.6, -0.03, 0.0, 0.0, 1.1, mat)]
            for k in range(9): leaf.append(board(0.04, 0.56, -0.045, -0.03, 0.08 + k * 0.11, 0.13 + k * 0.11, mat))
            # a folha sai da dobradiça PARA FORA do vão e fica quase rente à parede (aberta ~160°)
            if sx < 0: rot(leaf, math.pi, 'Z', (0.0, 0.0, 0.0))
            ang = sx * (0.3 if not (broken and sx > 0) else 0.9)
            rot(leaf, ang, 'Z'); move(leaf, (sx * 0.66, -0.06, 0.0))
            if broken and sx > 0: rot(leaf, 0.35, 'Y', (0.6, -0.05, 1.1))       # pendurada por uma dobradiça
            S += leaf
        return S
    if PART == 3:
        d['ShuttersBlue'] = shutters(M['vblue'], False)
        d['ShuttersGreenBroken'] = shutters(M['vgreen'], True)
    # -------- cavaletes para a canoa (2 em X = ±1,4), 0,7 m
    T = []
    for x in (-1.4, 1.4):
        for sy in (-1, 1): T.append(beam((x, sy * 0.45, 0.0), (x, sy * 0.05, 0.7), 0.06, M['vplank2']))
        T.append(box(x - 0.06, x + 0.06, -0.3, 0.3, 0.66, 0.74, M['vplank'], 0.01))
    d['CanoeTrestle'] = T
    # -------- jirau (bancada de varas a 1 m) com cestos, cuia e rede de pesca embolada
    J = []
    for (x, y) in ((-1.2, -0.45), (1.2, -0.45), (-1.2, 0.45), (1.2, 0.45)): J.append(stake(x, y, 1.05, 0.045))
    for y in (-0.45, 0.45): J.append(tube((-1.3, y, 0.98), (1.3, y, 0.98), 0.035, M['vpost'], verts=8))
    for k in range(14): J.append(tube((-1.25 + k * 0.19, -0.55, 1.03), (-1.25 + k * 0.19 + R(-0.03, 0.03), 0.55, 1.03), 0.02, M['bark'], verts=6))
    for (x, r) in ((-0.6, 0.22), (0.5, 0.18)):
        J.append(cone(x, 0.0, 1.2, r * 0.75, r, 0.3, M['straw'], verts=18))
    J.append(sphere(0.0, 0.05, 1.12, 0.35, M['vrope'], scale=(1.3, 0.9, 0.35), seg=16))
    J.append(sphere(0.9, -0.1, 0.06, 0.4, M['vrope'], scale=(1.2, 0.9, 0.18), seg=16))
    d['FishRack'] = J
    # -------- canoa de tábua 5,2 m (origem no fundo, no meio; comprimento em X): casco por seções (fundo chato, bordas
    # abertas), costado de tábuas, borda reforçada, 2 bancos, remo dentro, bico levantado
    def hull(off, mat):
        NS, NP = 26, 9; L = 5.2; verts, faces = [], []
        for i in range(NS + 1):
            t = i / NS; x = -L / 2 + t * L
            taper = math.sin(math.pi * t) ** 0.55; beam = 0.46 * taper + 0.02; depth = 0.42 + 0.12 * abs(2 * t - 1) ** 3
            zb = 0.05 * (abs(2 * t - 1) ** 2.5) * 3
            for j in range(NP):
                a = -math.pi / 2 + math.pi * j / (NP - 1)                     # de um costado ao outro, passando pelo fundo
                y = math.sin(a) * (beam - off); z = zb + (1 - math.cos(a) ** 0.6) * depth + off * 0.6
                verts.append((x, y, z))
        for i in range(NS):
            for j in range(NP - 1): faces.append((i * NP + j, i * NP + j + 1, (i + 1) * NP + j + 1, (i + 1) * NP + j))
        return _mesh(verts, faces, mat, "hull")
    Cn = [hull(0.0, M['vblue']), hull(0.025, M['vplank'])]
    for side in (-1, 1):
        Cn.append(tube((-2.45, side * 0.08, 0.6), (-1.6, side * 0.42, 0.5), 0.025, M['vplank2'], verts=6))
        Cn.append(tube((-1.6, side * 0.42, 0.5), (1.6, side * 0.42, 0.5), 0.028, M['vplank2'], verts=6))
        Cn.append(tube((1.6, side * 0.42, 0.5), (2.45, side * 0.08, 0.6), 0.025, M['vplank2'], verts=6))
    for x in (-0.9, 0.8): Cn.append(board(x - 0.12, x + 0.12, -0.42, 0.42, 0.4, 0.44))
    Cn.append(beam((-1.6, 0.15, 0.12), (0.4, -0.1, 0.18), 0.035, M['vplank'])); Cn.append(box(0.3, 0.95, -0.2, 0.0, 0.14, 0.18, M['vplank'], 0.01))
    Cn.append(box(-0.4, 0.3, -0.25, 0.2, 0.06, 0.1, M['soil']))                     # água suja/lodo no fundo
    d['WoodCanoe'] = Cn
    # -------- poste de madeira da rede (8,5 m): eucalipto com rachaduras, cruzeta com mão-francesa, 3 isoladores de
    # porcelana, braço de luminária pública quebrada, fio de descida, placa de número apagada (origem na base)
    Pw = [cyl(0, 0, 4.25, 0.12, 8.5, M['vpost'], verts=14), cyl(0, 0, 8.505, 0.11, 0.01, M['logend'], verts=14)]
    Pw.append(cyl(0, 0, 0.3, 0.135, 0.6, M['soot'], verts=14))                       # base escura (umidade)
    Pw.append(box(-0.95, 0.95, -0.06, 0.06, 7.62, 7.74, M['vplank2'], 0.01))         # cruzeta
    for sx in (-1, 1): Pw.append(beam((sx * 0.55, 0.0, 7.62), (0.0, 0.0, 7.1), 0.035, M['vplank2']))
    for x in (-0.8, 0.0, 0.8):
        xx = x if x != 0.0 else 0.0
        if x == 0.0:
            Pw.append(cyl(0.0, 0.0, 8.58, 0.035, 0.12, M['porcelainbrown'], verts=12))
        else:
            Pw.append(cyl(xx, 0.0, 7.82, 0.035, 0.12, M['porcelainbrown'], verts=12)); Pw.append(cyl(xx, 0.0, 7.78, 0.05, 0.02, M['porcelainbrown'], verts=12))
    Pw.append(tube((0.0, -0.1, 6.2), (0.0, -1.5, 6.6), 0.03, M['galvold'], verts=8))          # braço da luminária
    Pw.append(box(-0.12, 0.12, -1.75, -1.4, 6.5, 6.66, M['galvold'], 0.01)); Pw.append(box(-0.1, 0.1, -1.72, -1.43, 6.47, 6.5, M['darkglass']))
    Pw.append(tube((0.06, -0.13, 6.2), (0.06, -0.13, 2.4), 0.008, M['black'], verts=6))
    Pw.append(box(-0.1, 0.1, -0.135, -0.12, 2.6, 2.85, M['galvold']))
    d['WoodPowerPole'] = Pw
    # -------- dentro das casas: cama de madeira com colchão velho, mesa + banco, fogão a lenha, prateleira com panelas
    if PART == 2:
        return finish_group({k: v for k, v in d.items() if k not in ("BedFrame", "RusticTable", "WoodStove", "ShelfPots")})
    B = []
    for (x, y, h) in ((-0.95, -0.45, 0.85), (-0.95, 0.45, 0.85), (0.95, -0.45, 0.5), (0.95, 0.45, 0.5)): B.append(box(x - 0.04, x + 0.04, y - 0.04, y + 0.04, 0.0, h, M['vplank2']))
    for y in (-0.45, 0.45): B.append(board(-0.95, 0.95, y - 0.025, y + 0.025, 0.28, 0.38))
    B.append(board(-0.99, -0.91, -0.45, 0.45, 0.45, 0.8))
    mt = box(-0.9, 0.9, -0.42, 0.42, 0.38, 0.52, M['vmattress'], 0.05); B.append(mt)
    d['BedFrame'] = B
    Tb = [board(-0.7, 0.7, -0.4, 0.4, 0.74, 0.78)]
    for (x, y) in ((-0.62, -0.32), (0.62, -0.32), (-0.62, 0.32), (0.62, 0.32)): Tb.append(box(x - 0.035, x + 0.035, y - 0.035, y + 0.035, 0.0, 0.74, M['vplank2']))
    Tb.append(board(-0.6, 0.6, -0.75, -0.5, 0.42, 0.46))
    for x in (-0.5, 0.5): Tb.append(box(x - 0.03, x + 0.03, -0.66, -0.59, 0.0, 0.42, M['vplank2']))
    Tb.append(cyl(0.3, 0.1, 0.83, 0.06, 0.1, M['galvold'], verts=14)); Tb.append(cyl(-0.2, -0.05, 0.79, 0.12, 0.02, M['vplaster'], verts=18))
    d['RusticTable'] = Tb
    Fs = [box(-0.7, 0.7, -0.35, 0.35, 0.0, 0.78, M['vplaster'], 0.01), box(-0.72, 0.72, -0.37, 0.37, 0.78, 0.8, M['castiron'])]
    for x in (-0.35, 0.2): Fs.append(torus(x, 0.0, 0.805, 0.12, 0.012, M['castiron'], seg=18, minor=5))
    Fs.append(box(-0.55, -0.15, -0.37, -0.35, 0.25, 0.55, M['castiron'], 0.005)); Fs.append(box(-0.5, 0.5, -0.36, -0.34, 0.6, 0.78, M['soot']))
    Fs.append(tube((0.55, 0.2, 0.8), (0.55, 0.2, 2.6), 0.07, M['castiron'], verts=12))
    Fs.append(cyl(-0.35, 0.0, 0.88, 0.13, 0.14, M['soot'], verts=16)); Fs.append(cyl(0.2, 0.02, 0.86, 0.11, 0.1, M['galvold'], verts=16))
    d['WoodStove'] = Fs
    Sp = []
    for z in (1.3, 1.75):
        Sp.append(board(-0.6, 0.6, -0.28, 0.0, z, z + 0.025))
        for x in (-0.45, 0.45): Sp.append(beam((x, 0.0, z - 0.18), (x, -0.22, z), 0.025, M['vplank2']))
    for (x, z, r, h, m) in ((-0.4, 1.325, 0.09, 0.12, M['galvold']), (-0.15, 1.325, 0.05, 0.14, M['galvold']), (0.2, 1.325, 0.07, 0.09, M['soot']), (-0.3, 1.775, 0.04, 0.22, M['darkglass']), (0.05, 1.775, 0.06, 0.1, M['vclay']), (0.35, 1.775, 0.05, 0.16, M['galvold'])):
        Sp.append(cyl(x, -0.13, z + h / 2, r, h, m, verts=14))
    d['ShelfPots'] = Sp
    keep = ("ShuttersBlue", "ShuttersGreenBroken", "BedFrame", "RusticTable", "WoodStove", "ShelfPots")
    for k in list(d.keys()):
        if k not in keep:
            for o in d.pop(k): bpy.data.objects.remove(o, do_unlink=True)
    return finish_group(d)



# ====================================================================== VILA — FACHADAS E QUINTAIS (2026-12-03, "cada vez mais profissional")
# Grupo "village4" (VillageFacade.fbx): muro baixo de bloco rebocado (3 m) e o pilar do portão, caixa d'água azul no tablado
# de madeira, o suporte de ramal (armação com isolador) na parede, e o letreiro da venda em tinta apagada.
def build_village4():
    st2_mats()
    rnd = random.Random(404)
    def R(a, b): return rnd.uniform(a, b)
    M['vplaster'] = K.material("VlPlasterOld", lin((0.64, 0.61, 0.54)), rough=0.95, dirt=0.65, ground_dirt=0.85, streaks=0.65, color_var=0.18, bump=0.45, bump_scale=60.0)
    M['vblock'] = K.material("VlConcreteBlock", lin((0.48, 0.47, 0.44)), rough=0.95, dirt=0.62, ground_dirt=0.78, color_var=0.20, bump=0.55, bump_scale=40.0, seams=('Z', 0.2))
    M['vplank2'] = K.material("VlPlankDark", lin((0.28, 0.22, 0.16)), rough=0.9, wood=True, dirt=0.58, color_var=0.3, ground_dirt=0.55)
    M['vpost'] = K.material("VlPostBark", lin((0.29, 0.24, 0.18)), rough=0.95, color_var=0.25, bump=0.6, bump_scale=60.0, dirt=0.55, ground_dirt=0.72)
    M['tankblue'] = K.material("VlWaterTankBlue", lin((0.14, 0.25, 0.38)), rough=0.54, dirt=0.68, streaks=0.78, wear=0.25, wear_color=lin((0.36, 0.42, 0.46)), color_var=0.12, ground_dirt=0.45)
    M['signwood'] = K.material("VlSignBoard", lin((0.58, 0.51, 0.38)), rough=0.9, wood=True, dirt=0.65, streaks=0.65, color_var=0.28)
    M['cable'] = K.material("StCableBlack", lin((0.03, 0.03, 0.035)), rough=0.55)
    M['inkred'] = K.material("VlInkRedFaded", lin((0.46, 0.11, 0.08)), rough=0.85, dirt=0.55, wear=0.55, wear_color=lin((0.58, 0.51, 0.38)), streaks=0.55, color_var=0.35)
    d = {}
    # -------- muro baixo 3 m (em X, centro): bloco aparecendo onde o reboco caiu, capa de cimento, pé sujo
    M['vwallold'] = K.material("VlLowWallOld", lin((0.44, 0.41, 0.36)), rough=0.97, dirt=0.80, ground_dirt=0.95, streaks=0.88, color_var=0.28, bump=0.55, bump_scale=60.0)
    Wl = [box(-1.5, 1.5, -0.075, 0.075, 0.0, 0.85, M['vwallold'], 0.01)]
    Wl.append(box(-1.53, 1.53, -0.1, 0.1, 0.85, 0.92, M['concrete'], 0.01))
    for k in range(3):
        x = R(-1.2, 1.2); z = R(0.15, 0.6); w = R(0.25, 0.55); h = R(0.15, 0.3)
        Wl.append(box(x - w / 2, x + w / 2, -0.082, -0.075, z, z + h, M['vblock']))
        Wl.append(box(x - w / 2, x + w / 2, 0.075, 0.082, z + 0.05, z + h, M['vblock']))
    Wl.append(box(-1.5, 1.5, -0.08, 0.08, 0.0, 0.12, M['soot']))
    d['LowWall3m'] = Wl
    # -------- pilar do portão (0,3 × 0,3 × 1,15) com capitel
    Pp = [box(-0.15, 0.15, -0.15, 0.15, 0.0, 1.12, M['vwallold'], 0.01), box(-0.19, 0.19, -0.19, 0.19, 1.12, 1.2, M['concrete'], 0.01)]
    Pp.append(box(-0.16, 0.16, -0.16, 0.16, 0.0, 0.1, M['soot']))
    d['LowWallPost'] = Pp
    # -------- caixa d'água de fibra 500 L no tablado de madeira (1,6 m): 4 esteios, travessas em X, tampa, boia, cano descendo
    C = []
    for (x, y) in ((-0.55, -0.55), (0.55, -0.55), (-0.55, 0.55), (0.55, 0.55)): C.append(box(x - 0.05, x + 0.05, y - 0.05, y + 0.05, 0.0, 1.6, M['vpost']))
    for (a, b) in (((-0.55, -0.55, 0.2), (0.55, -0.55, 1.45)), ((0.55, 0.55, 0.2), (-0.55, 0.55, 1.45)), ((-0.55, 0.55, 0.2), (-0.55, -0.55, 1.45)), ((0.55, -0.55, 0.2), (0.55, 0.55, 1.45))):
        C.append(beam(a, b, 0.04, M['vplank2']))
    for k in range(6): C.append(box(-0.68, 0.68, -0.68 + k * 0.23, -0.47 + k * 0.23, 1.6, 1.64, M['vplank2'], 0.004))
    C.append(cone(0.0, 0.0, 2.05, 0.52, 0.6, 0.82, M['tankblue'], verts=28))
    C.append(cyl(0.0, 0.0, 2.48, 0.6, 0.05, M['tankblue'], verts=28)); C.append(sphere(0.0, 0.0, 2.5, 0.58, M['tankblue'], scale=(1, 1, 0.12), seg=28))
    C.append(tube((0.45, 0.1, 1.75), (0.75, 0.1, 1.75), 0.022, M['white'], verts=8)); C.append(tube((0.75, 0.1, 1.75), (0.75, 0.1, 0.0), 0.022, M['white'], verts=8))
    C.append(tube((-0.3, -0.5, 2.3), (-0.3, -0.9, 2.3), 0.016, M['white'], verts=8))
    d['WaterTankStand'] = C
    # -------- suporte do ramal na parede (armação secundária): chapa, haste, isolador carretel (origem: parede, sai para -Y)
    S = [box(-0.06, 0.06, -0.01, 0.0, -0.12, 0.12, M['galvold']), beam((0.0, -0.01, 0.0), (0.0, -0.16, 0.0), 0.012, M['galvold'])]
    S.append(cyl(0.0, -0.17, 0.0, 0.035, 0.06, M['porcelain'], verts=12)); S.append(cyl(0.0, -0.17, 0.0, 0.045, 0.012, M['porcelain'], verts=12))
    S.append(tube((0.0, -0.17, -0.02), (0.0, -0.05, -0.55), 0.008, M['cable'], verts=6))
    d['ServiceBracket'] = S
    # -------- letreiro da venda (3,0 × 0,7): tábuas, moldura, tinta vermelha apagada (escrita na textura, pouco legível)
    L = []
    for k in range(4): L.append(box(-1.5, 1.5, -0.03, 0.0, k * 0.175, k * 0.175 + 0.17, M['signwood'], 0.004))
    for z in (-0.03, 0.7): L.append(box(-1.55, 1.55, -0.05, 0.0, z, z + 0.04, M['vplank2']))
    for x in (-1.55, 1.51): L.append(box(x, x + 0.04, -0.05, 0.0, -0.03, 0.74, M['vplank2']))
    t = [painted("BAR E MERCEARIA\nSÃO BENTO", 0, 0, 2.6, 0.55, M['inkred'], y=-0.0315, erode=0.38)]; move(t, (0, 0, 0.35)); L += t
    d['VendaSign'] = L
    return finish_group(d)

if GROUP in ("signs", "extra", "life", "station", "station2", "station3", "village2", "village3", "village4"): _more_mats()
if GROUP == "station2": M["cable"] = K.material("StCableBlack", lin((0.03, 0.03, 0.035)), rough=0.55); M["cabinet"] = K.material("StCabinetGrey", lin((0.62, 0.64, 0.62)), rough=0.45, metal=0.5, dirt=0.4, streaks=0.5, rust=0.15, color_var=0.04); M["ironwhite"] = M.get("ironwhite")
ALL = {"arch": build_arch, "props": build_props, "signs": build_signs, "extra": build_extra, "life": build_life, "station": build_station, "station2": build_station_big, "station3": build_station3, "village2": build_village2, "village3": build_village2, "village4": build_village4}[GROUP]()

def preview_lineup():
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 2200, 1000
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.32, 0.33, 0.36, 1); w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    x = 0.0; maxh = 0.0
    big = {"WaterTankStand", "VendaSign", "LowWall3m", "WoodPowerPole", "WoodCanoe", "MicrowaveDish", "ConduitRun", "Well", "ChickenCoop", "Outhouse", "Alpendre4", "Alpendre6", "WoodStove", "ShuttersBlue", "ShuttersGreenBroken", "ClayOven", "RusticFence3m", "RusticFenceBroken3m", "FishRack", "WaterTower", "StreetLamp", "Kiosk", "SwingSet", "SpeedBump", "SignPost", "TowerLadder", "TowerDeck", "FloodPole", "GroundCables", "Shelter_6x5", "Shelter_Booth", "GenSet", "TowerFooting", "BTSCabinet", "ServicePole", "SignHighVoltage", "SteelDoor"}
    items = [o for o in ALL if o.name not in big]
    for o in items:
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        minx = min(v.x for v in bb); maxx = max(v.x for v in bb); minz = min(v.z for v in bb); maxz = max(v.z for v in bb)
        o.location.x += x - minx; o.location.z -= minz
        x += (maxx - minx) + 0.12; maxh = max(maxh, maxz - minz)
    for o in ALL:
        if o.name in big: o.hide_render = True
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(55), 0, math.radians(25))); bpy.context.active_object.data.energy = 3.0
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(x, maxh * 2.2) * 1.02
    cam.location = (x / 2, -30, maxh * 0.5); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.filepath = os.path.join(PREV_DIR, GROUP + "_pecas.png"); bpy.ops.render.render(write_still=True)
    # 3/4 de cada peça grande e de algumas pequenas
    for o in ALL: o.hide_render = True
    for o in ALL:
        if o.name not in big and o.name not in ("GuardDesk2", "NoticeBoard", "Bicycle", "GasCage", "WindowFrameL", "DoorLeaf", "Clothesline", "BoomBarrier", "SignMirante1800", "SignFacho", "SignMiranteEsq", "SolarHeater", "Slide", "PoleCrossArm", "TrashShelter", "DogHouse", "RecycleBins", "Hydrant", "Broom", "TrailLantern", "GardenTools", "Hammock", "LaundrySink", "TrailStoneC", "TrailLog"): continue
        o.hide_render = False
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        c = sum(bb, Vector()) / 8; size = max((max(v[i] for v in bb) - min(v[i] for v in bb)) for i in range(3))
        cam.data.type = 'PERSP'; cam.data.lens = 50
        cam.location = c + Vector((size * 1.1, -size * 1.6, size * 0.6))
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.resolution_x, sc.render.resolution_y = 900, 900
        sc.render.filepath = os.path.join(PREV_DIR, f"{GROUP}_{o.name}.png"); bpy.ops.render.render(write_still=True)
        o.hide_render = True

if PREV_DIR:
    os.makedirs(PREV_DIR, exist_ok=True)
    saved = {o.name: (o.location.copy(), o.hide_render) for o in ALL}
    preview_lineup()
    if PREVIEW_ONLY: sys.exit(0)
    for o in ALL: o.location = (0, 0, 0); o.rotation_euler = (0, 0, 0); o.hide_render = False
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(o)

for o in list(bpy.data.objects):
    if o not in ALL: bpy.data.objects.remove(o)
K.unwrap(ALL, margin=0.003)
bpy.context.scene.cycles.samples = 16
K.bake_all(ALL, TEX_DIR, size=4096 if GROUP in ("arch", "signs", "station2", "village2", "village4", "life") else 2048)
K.collapse_materials(ALL, GROUP + "Baked")
K.export_fbx(OUT_FBX)
print(f"[build_condo_detail] OK {GROUP}:", OUT_FBX, [(o.name, len(o.data.polygons)) for o in ALL])
