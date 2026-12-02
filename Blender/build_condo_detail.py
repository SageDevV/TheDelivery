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
    M['white'] = K.material("CdWhitePlastic", lin((0.86, 0.86, 0.83)), rough=0.4, dirt=0.3, ground_dirt=0.3, color_var=0.04)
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
    M['blue'] = K.material("CdTankBlue", lin((0.10, 0.28, 0.58)), rough=0.5, dirt=0.4, streaks=0.5, color_var=0.05)
    M['cork'] = K.material("CdCork", lin((0.55, 0.38, 0.22)), rough=0.95, color_var=0.25, bump=0.4, bump_scale=900.0)
    M['clay'] = K.material("CdClay", lin((0.62, 0.34, 0.20)), rough=0.85, dirt=0.3, color_var=0.1, bump=0.1, bump_scale=300.0)
    M['rubber'] = K.material("CdRubber", lin((0.05, 0.05, 0.05)), rough=0.85)
    M['hose'] = K.material("CdHoseGreen", lin((0.15, 0.45, 0.15)), rough=0.5, dirt=0.3)
    M['gasblue'] = K.material("CdGasBlue", lin((0.16, 0.30, 0.52)), rough=0.5, metal=0.3, dirt=0.3, rust=0.25, wear=0.3)
    M['bag'] = K.material("CdTrashBag", lin((0.07, 0.08, 0.09)), rough=0.38, bump=0.35, bump_scale=30.0, dirt=0.2)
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
        # saco cheio: corpo mole e irregular (bolotas), pescoço amarrado com as duas orelhas
        tb.append(sphere(x, y, 0.2 * s, 0.22 * s, M['bag'], scale=(1.05, 0.9, 1.0)))
        for k in range(5):
            a = k * 1.3 + s
            tb.append(sphere(x + math.cos(a) * 0.1 * s, y + math.sin(a) * 0.09 * s, (0.13 + 0.05 * (k % 3)) * s, 0.13 * s, M['bag'], scale=(1.0, 0.9, 0.8), seg=12))
        tb.append(cone(x, y, 0.44 * s, 0.11 * s, 0.025, 0.12 * s, M['bag'], verts=12))
        for sgn in (-1, 1):
            ear = cone(x + sgn * 0.035, y, 0.52 * s, 0.02, 0.035, 0.07, M['bag'], verts=8); rot([ear], math.radians(sgn * 40), 'Y', (x, y, 0.5 * s)); tb.append(ear)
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

if GROUP in ("signs", "extra"): _more_mats()
ALL = {"arch": build_arch, "props": build_props, "signs": build_signs, "extra": build_extra}[GROUP]()

def preview_lineup():
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 2200, 1000
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.32, 0.33, 0.36, 1); w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    x = 0.0; maxh = 0.0
    big = {"WaterTower", "StreetLamp", "Kiosk", "SwingSet", "SpeedBump", "SignPost"}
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
        if o.name not in big and o.name not in ("GuardDesk2", "NoticeBoard", "Bicycle", "GasCage", "WindowFrameL", "DoorLeaf", "Clothesline", "BoomBarrier", "SignMirante1800", "SignFacho", "SignMiranteEsq", "SolarHeater", "Slide", "PoleCrossArm", "TrashShelter", "DogHouse", "RecycleBins", "Hydrant"): continue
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
K.bake_all(ALL, TEX_DIR, size=4096 if GROUP == "signs" else 2048)
K.collapse_materials(ALL, GROUP + "Baked")
K.export_fbx(OUT_FBX)
print(f"[build_condo_detail] OK {GROUP}:", OUT_FBX, [(o.name, len(o.data.polygons)) for o in ALL])
