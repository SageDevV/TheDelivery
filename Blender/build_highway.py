"""ATO 6 — A ESTRADA (2026-12-01): peças de superfície dura por script (0 créditos), assadas em PBR 2048.

  condo   : IntercomPillar (pilar de alvenaria + interfone "CASA 7"), BreakerPanel (quadro de luz aberto, 3 trilhos),
            BreakerLever (alavanca, origem no pivô), FuseCartridge (fusível cartucho), SlidingGate (portão de correr 6 m),
            GuardDesk (bancada da guarita c/ gaveta e caderno de ocorrências), MapNote (o mapa à mão deixado na casa vazia),
            CondoSign ("RESIDENCIAL MIRANTE")
  village : KeyRing (chaveiro com plaqueta "ESTAÇÃO"), OilLantern (lampião), FishTable (mesa rústica + banco),
            NetRack (varal de redes com boias), Buoys (boias empilhadas), Pier (cais de 18 m com tábuas faltando),
            ChapelCross (cruz + sino da igrejinha), RowBench (banco de igreja)
  station : Generator (gerador diesel em skid), RadioConsole (mesa, transceptor, microfone de mesa, caderno de log),
            CoffeeMug (a caneca do Seu Amaro), FenceGate (portão de alambrado), Padlock (cadeado + corrente),
            FencePanel (painel de alambrado 3 m), EquipmentRack (rack com LEDs)
  tower   : LatticeTower (treliça 80 m vermelho/branco, antenas e parabólicas)

Convenção (igual a build_cafe.py): frente para -Y do Blender (= +Z no Unity); origem no centro da BASE.
Uso: blender --background --python build_highway.py -- <grupo> <saida.fbx> <pasta_texturas> [<pasta_previas>|-] [preview_only]
"""
import bpy, sys, math, os, random
from mathutils import Vector, Matrix
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
GROUP, OUT_FBX, TEX_DIR = argv[0], argv[1], argv[2]
PREV_DIR = argv[3] if len(argv) > 3 and argv[3] != "-" else None
PREVIEW_ONLY = len(argv) > 4 and argv[4] == "preview_only"
random.seed(61)
K.reset_scene()

def lin(c): return tuple(x ** 2.2 for x in c)
def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)
def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0):   # caixa pelo centro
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
def beam(a, b, t, mat):
    """Barra de seção quadrada t entre dois pontos (para treliças, corrimãos, varais)."""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    o = cbox(0, 0, L / 2, t, t, L, mat)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    return o

def mats():
    M = {}
    M['plaster'] = K.material("PlasterOld", lin((0.78, 0.74, 0.66)), rough=0.9, dirt=0.35, ground_dirt=0.5, streaks=0.4, color_var=0.08, bump=0.15, bump_scale=200.0)
    M['brick'] = K.material("BrickRed", lin((0.55, 0.27, 0.18)), rough=0.9, dirt=0.3, color_var=0.15, bump=0.3, bump_scale=120.0, seams=('Z', 0.09))
    M['concrete'] = K.material("ConcreteWorn", lin((0.52, 0.51, 0.48)), rough=0.92, dirt=0.4, ground_dirt=0.4, streaks=0.5, color_var=0.08, bump=0.2, bump_scale=150.0)
    M['steel'] = K.material("SteelPainted", lin((0.30, 0.32, 0.30)), rough=0.55, metal=0.6, dirt=0.3, rust=0.35, color_var=0.05)
    M['galv'] = K.material("Galvanized", lin((0.62, 0.63, 0.62)), rough=0.45, metal=1.0, dirt=0.25, rust=0.2, color_var=0.06)
    M['rust'] = K.material("RustyIron", lin((0.30, 0.16, 0.09)), rough=0.8, metal=0.4, dirt=0.3, rust=0.8, bump=0.3, bump_scale=300.0)
    M['gate'] = K.material("GateGreen", lin((0.13, 0.25, 0.18)), rough=0.5, metal=0.4, dirt=0.3, rust=0.5, color_var=0.06)
    M['beige'] = K.material("PanelBeige", lin((0.75, 0.72, 0.62)), rough=0.5, metal=0.3, dirt=0.35, rust=0.2)
    M['black'] = K.material("BlackPlastic", lin((0.04, 0.04, 0.045)), rough=0.45, dirt=0.15)
    M['grey'] = K.material("GreyPlastic", lin((0.35, 0.36, 0.37)), rough=0.5, dirt=0.2)
    M['white'] = K.material("WhitePlastic", lin((0.85, 0.85, 0.82)), rough=0.4, dirt=0.25, color_var=0.04)
    M['ceramic'] = K.material("Ceramic", lin((0.90, 0.88, 0.84)), rough=0.25, dirt=0.15)
    M['mugred'] = K.material("MugRed", lin((0.55, 0.10, 0.08)), rough=0.3, dirt=0.15)
    M['coffee'] = K.material("CoffeeLiquid", lin((0.18, 0.10, 0.05)), rough=0.08)
    M['paper'] = K.material("Paper", lin((0.90, 0.88, 0.80)), rough=0.85, color_var=0.06, dirt=0.15)
    M['ink'] = K.material("Ink", lin((0.05, 0.05, 0.06)), rough=0.6)
    M['redink'] = K.material("RedInk", lin((0.60, 0.05, 0.04)), rough=0.6)
    M['red'] = K.material("RedPaint", lin((0.62, 0.08, 0.06)), rough=0.5, dirt=0.3, wear=0.0)
    M['towerred'] = K.material("TowerRed", lin((0.58, 0.12, 0.08)), rough=0.58, metal=0.4, dirt=0.45, rust=0.55, streaks=0.55, wear=0.30, wear_color=lin((0.32, 0.22, 0.16)), color_var=0.10)
    M['towerwhite'] = K.material("TowerWhite", lin((0.74, 0.73, 0.68)), rough=0.58, metal=0.4, dirt=0.48, rust=0.50, streaks=0.55, wear=0.28, wear_color=lin((0.34, 0.24, 0.18)), color_var=0.10)
    M['wood'] = K.material("WoodWeathered", lin((0.38, 0.31, 0.23)), rough=0.86, wood=True, dirt=0.48, ground_dirt=0.45, streaks=0.35, color_var=0.18)
    M['darkwood'] = K.material("WoodDark", lin((0.23, 0.15, 0.10)), rough=0.74, wood=True, dirt=0.48, ground_dirt=0.30, streaks=0.30, wear=0.25, wear_color=lin((0.36, 0.27, 0.19)), color_var=0.15)
    M['rotwood'] = K.material("WoodRotten", lin((0.25, 0.22, 0.17)), rough=0.95, wood=True, dirt=0.58, ground_dirt=0.65, streaks=0.45, color_var=0.22, bump=0.35, bump_scale=90.0)
    M['brass'] = K.material("Brass", lin((0.68, 0.52, 0.25)), rough=0.40, metal=0.92, dirt=0.45, rust=0.22)
    M['net'] = K.material("NetNylon", lin((0.17, 0.26, 0.23)), rough=0.90, color_var=0.18, dirt=0.62, ground_dirt=0.45, streaks=0.40)
    M['orange'] = K.material("FloatOrange", lin((0.58, 0.25, 0.10)), rough=0.62, dirt=0.68, ground_dirt=0.60, streaks=0.45, wear=0.35, wear_color=lin((0.62, 0.52, 0.42)), color_var=0.14)
    M['whitefloat'] = K.material("FloatWhite", lin((0.66, 0.63, 0.54)), rough=0.64, dirt=0.68, ground_dirt=0.60, streaks=0.45, color_var=0.14)
    M['glass'] = K.material("LampGlass", lin((0.55, 0.52, 0.45)), rough=0.1, dirt=0.4)
    M['led_g'] = K.material("LedGreen", lin((0.1, 0.8, 0.2)), rough=0.3, emission=lin((0.1, 1.0, 0.2)), emission_strength=1.0)
    M['led_r'] = K.material("LedRed", lin((0.9, 0.1, 0.05)), rough=0.3, emission=lin((1.0, 0.1, 0.05)), emission_strength=1.0)
    M['display'] = K.material("DisplayAmber", lin((0.05, 0.04, 0.02)), rough=0.2)
    M['yellow'] = K.material("WarnYellow", lin((0.85, 0.65, 0.1)), rough=0.5, dirt=0.3)
    M['rubber'] = K.material("Rubber", lin((0.06, 0.06, 0.06)), rough=0.85)
    return M

M = mats()

# ====================================================================== CONDO
def build_condo():
    d = {}
    # pilar de alvenaria com interfone (o da CASA 7, a casa acesa)
    p = [box(-0.22, 0.22, -0.22, 0.22, 0, 1.45, M['plaster'], 0.01), box(-0.26, 0.26, -0.26, 0.26, 1.45, 1.53, M['concrete'], 0.01)]
    p += [box(-0.08, 0.08, -0.265, -0.22, 1.05, 1.32, M['beige'], 0.006)]                  # caixa do interfone
    for i in range(6): p.append(box(-0.05, 0.05, -0.27, -0.264, 1.24 - i * 0.012, 1.245 - i * 0.012, M['black']))  # grade do alto-falante
    p += [cyl(0, -0.268, 1.12, 0.022, 0.012, M['grey'], axis='Y', verts=20)]               # botão
    p += [box(-0.06, 0.06, -0.27, -0.264, 1.155, 1.185, M['white']), text("CASA 7", 0, -0.2705, 1.17, 0.018, M['ink'])]
    p += [box(-0.12, 0.12, -0.226, -0.222, 0.75, 0.88, M['brass']), text("7", 0, -0.2275, 0.815, 0.09, M['ink'])]
    d['IntercomPillar'] = p
    # quadro de luz (de parede, origem atrás embaixo): caixa + porta aberta + 3 trilhos
    q = [box(-0.25, 0.25, -0.16, 0, 0, 0.62, M['beige'], 0.006), box(-0.23, 0.23, -0.15, -0.012, 0.02, 0.60, M['grey'])]
    door = [box(-0.25, 0.25, -0.175, -0.16, 0, 0.62, M['beige'], 0.004), box(-0.13, 0.13, -0.182, -0.175, 0.44, 0.52, M['yellow'])]
    door += [text("PERIGO\nALTA TENSÃO", 0, -0.1825, 0.48, 0.022, M['ink'])]
    rot(door, math.radians(-115), 'Z', (-0.25, -0.16, 0)); q += door
    for i, x in enumerate((-0.12, 0, 0.12)):
        q += [box(x - 0.045, x + 0.045, -0.16, -0.13, 0.16, 0.44, M['black'], 0.004)]
        q += [box(x - 0.035, x + 0.035, -0.1605, -0.158, 0.36, 0.39, M['white']), text(("PORTÃO", "ILUMIN.", "GERAL")[i], x, -0.161, 0.375, 0.013, M['ink'])]
    q += [text("F2 QUEIMADO\ntrocar fusível", 0.0, -0.1505, 0.12, 0.016, M['redink'])]  # bilhete do zelador
    q += [cbox(0, -0.145, 0.27, 0.06, 0.012, 0.09, M['brass'])]   # porta-fusível vazio (o F2) do GERAL
    d['BreakerPanel'] = q
    lev = [box(-0.012, 0.012, -0.05, 0, -0.012, 0.012, M['black']), box(-0.015, 0.015, -0.06, -0.045, -0.02, 0.02, M['red'], 0.003)]
    d['BreakerLever'] = lev
    d['FuseCartridge'] = [cyl(0, 0, 0.045, 0.014, 0.07, M['ceramic'], verts=20), cyl(0, 0, 0.004, 0.016, 0.012, M['brass'], verts=20), cyl(0, 0, 0.086, 0.016, 0.012, M['brass'], verts=20)]
    # portão de correr: 6 m × 1,9 m, barras verticais, rodinhas
    g = [box(-3, 3, -0.03, 0.03, 0.08, 0.16, M['gate'], 0.005), box(-3, 3, -0.03, 0.03, 1.82, 1.9, M['gate'], 0.005), box(-3, 3, -0.025, 0.025, 0.95, 1.0, M['gate'])]
    g += [box(-3, -2.92, -0.035, 0.035, 0.08, 1.9, M['gate']), box(2.92, 3, -0.035, 0.035, 0.08, 1.9, M['gate'])]
    for i in range(48): x = -2.88 + i * 0.12; g.append(box(x - 0.012, x + 0.012, -0.012, 0.012, 0.16, 1.82, M['gate']))
    for x in (-2.4, 2.4): g.append(cyl(x, 0, 0.06, 0.06, 0.04, M['rust'], axis='Y', verts=16))
    g += [box(-0.6, 0.6, -0.04, -0.034, 1.3, 1.6, M['white']), text("RESIDENCIAL MIRANTE\nPORTARIA 24H", 0, -0.0415, 1.45, 0.06, M['ink'])]
    d['SlidingGate'] = g
    # bancada da guarita: tampo, gaveta, caderno de ocorrências, rádio velho de pilha
    t = [box(-0.8, 0.8, -0.3, 0.3, 0.72, 0.76, M['darkwood'], 0.005)]
    for x in (-0.76, 0.76): t.append(box(x - 0.03, x + 0.03, -0.27, 0.27, 0, 0.72, M['darkwood']))
    t += [box(-0.4, 0.2, -0.3, 0.25, 0.6, 0.7, M['darkwood']), box(-0.12, -0.08, -0.31, -0.3, 0.64, 0.66, M['brass'])]
    t += [box(-0.5, -0.2, -0.15, 0.06, 0.76, 0.775, M['paper']), text("OCORRÊNCIAS", -0.35, -0.04, 0.776, 0.022, M['ink'], rot=FLAT)]
    t += [text("02/11 - luz caiu de novo\n05/11 - a ponte... ninguém sai\n09/11 - casa 3 vazia, aberta", -0.35, -0.1, 0.776, 0.012, M['ink'], rot=FLAT)]
    t += [box(0.25, 0.55, -0.1, 0.08, 0.76, 0.9, M['black'], 0.01), cyl(0.33, -0.101, 0.83, 0.03, 0.01, M['grey'], axis='Y'), box(0.4, 0.52, -0.101, -0.099, 0.8, 0.86, M['display'])]
    d['GuardDesk'] = t
    # o mapa à mão (casa vazia): folha com o caminho desenhado
    m = [box(-0.15, 0.15, -0.105, 0.105, 0, 0.002, M['paper'])]
    m += [text("MIRANTE", -0.08, -0.06, 0.0025, 0.016, M['ink'], rot=FLAT), text("VILA", 0.02, 0.0, 0.0025, 0.016, M['ink'], rot=FLAT)]
    m += [text("TORRE", 0.09, 0.07, 0.0025, 0.016, M['ink'], rot=FLAT), text("ela vem por aqui", 0.0, -0.085, 0.0025, 0.012, M['redink'], rot=FLAT)]
    for a, b in (((-0.08, -0.045), (0.0, -0.01)), ((0.03, 0.01), (0.08, 0.055))):
        m.append(beam((a[0], a[1], 0.0024), (b[0], b[1], 0.0024), 0.002, M['redink']))
    d['MapNote'] = m
    s = [box(-1.4, 1.4, -0.04, 0, 0, 0.4, M['concrete'], 0.01), text("RESIDENCIAL MIRANTE", 0, -0.045, 0.2, 0.19, M['brass'])]
    d['CondoSign'] = s
    return finish_group(d)

# ====================================================================== VILLAGE
def build_village():
    d = {}
    k = [cyl(0, 0, 0.02, 0.022, 0.004, M['galv'], axis='Y', verts=24)]
    for i in range(3):
        a = math.radians(-40 + i * 40)
        kk = [box(-0.004, 0.004, -0.001, 0.001, -0.065, -0.02, M['brass']), box(-0.009, 0.009, -0.0015, 0.0015, -0.03, -0.012, M['brass'])]
        for j in range(3): kk.append(box(0.004, 0.009, -0.001, 0.001, -0.06 + j * 0.012, -0.055 + j * 0.012, M['brass']))
        k += rot(kk, a, 'Y', (0, 0, 0.0))
    k += [box(0.02, 0.06, -0.002, 0.002, -0.03, 0.0, M['red']), text("ESTAÇÃO", 0.04, -0.0025, -0.015, 0.008, M['paper'])]
    d['KeyRing'] = k
    l = [cyl(0, 0, 0.02, 0.07, 0.04, M['rust'], verts=20), cyl(0, 0, 0.12, 0.05, 0.16, M['glass'], verts=20), cyl(0, 0, 0.22, 0.06, 0.03, M['rust'], verts=20)]
    for a in range(4): l.append(beam((0.055 * math.cos(a * 1.57), 0.055 * math.sin(a * 1.57), 0.04), (0.055 * math.cos(a * 1.57), 0.055 * math.sin(a * 1.57), 0.205), 0.006, M['rust']))
    l += [beam((-0.05, 0, 0.24), (0, 0, 0.3), 0.006, M['rust']), beam((0, 0, 0.3), (0.05, 0, 0.24), 0.006, M['rust'])]
    d['OilLantern'] = l
    t = [box(-0.7, 0.7, -0.4, 0.4, 0.74, 0.79, M['wood'], 0.01)]
    for x in (-0.62, 0.62):
        for y in (-0.32, 0.32): t.append(box(x - 0.04, x + 0.04, y - 0.04, y + 0.04, 0, 0.74, M['wood']))
    t += [box(-0.6, 0.6, -0.7, -0.55, 0.42, 0.46, M['wood']), box(-0.55, -0.5, -0.67, -0.58, 0, 0.42, M['wood']), box(0.5, 0.55, -0.67, -0.58, 0, 0.42, M['wood'])]
    t += [box(-0.3, 0.05, -0.1, 0.2, 0.79, 0.8, M['paper']), text("Amaro - turno da torre\nsex 22h até sáb 6h\nchave no prego", -0.12, 0.05, 0.801, 0.016, M['ink'], rot=FLAT)]
    d['FishTable'] = t
    r = []
    for x in (-1.6, 1.6): r.append(box(x - 0.05, x + 0.05, -0.05, 0.05, 0, 1.9, M['rotwood']))
    r += [box(-1.7, 1.7, -0.04, 0.04, 1.75, 1.83, M['rotwood'])]
    for i in range(9):           # rede pendurada em pregas
        x = -1.45 + i * 0.36
        r.append(box(x - 0.17, x + 0.17, -0.03 - (i % 2) * 0.05, 0.0 - (i % 2) * 0.05, 0.25 + random.random() * 0.2, 1.78, M['net']))
    for i in range(6): r.append(cyl(-1.3 + i * 0.5, -0.1, 1.6 - (i % 2) * 0.3, 0.07, 0.12, M['orange' if i % 2 else 'whitefloat'], axis='Y', verts=14))
    d['NetRack'] = r
    b = []
    for i in range(9):
        a = i * 2.4; rr = 0.08 + (i % 3) * 0.08
        b.append(cyl(math.cos(a) * rr * 2, math.sin(a) * rr * 2, 0.12 + (i // 4) * 0.2, 0.12, 0.22, M['orange' if i % 3 else 'whitefloat'], verts=18))
    d['Buoys'] = b
    p = []
    for i in range(9):
        y = i * 2.2
        for x in (-1.3, 1.3): p.append(cyl(x, y, -1.2, 0.12, 3.2, M['rotwood'], verts=10))
        p.append(box(-1.45, 1.45, y - 0.08, y + 0.08, 0.2, 0.35, M['rotwood']))
    for j in range(80):
        y = -0.3 + j * 0.24
        if j in (17, 18, 31, 44, 45, 46, 60, 71): continue              # tábuas que faltam
        tilt = math.radians(random.uniform(-3, 3))
        o = box(-1.45, 1.45, y - 0.1, y + 0.1, 0.35, 0.41, M['rotwood']); rot([o], tilt, 'Y', (0, y, 0.38))
        p.append(o)
    d['Pier'] = p
    c = [box(-0.05, 0.05, -0.05, 0.05, 0, 1.4, M['wood']), box(-0.4, 0.4, -0.05, 0.05, 0.9, 1.0, M['wood'])]
    d['ChapelCross'] = c
    bell = [cyl(0, 0, 0.18, 0.13, 0.04, M['brass'], verts=24), cyl(0, 0, 0.3, 0.09, 0.2, M['brass'], verts=24), cyl(0, 0, 0.42, 0.05, 0.05, M['brass'], verts=20)]
    bell += [box(-0.35, 0.35, -0.05, 0.05, 0.45, 0.52, M['darkwood'])]
    for x in (-0.33, 0.33): bell.append(box(x - 0.03, x + 0.03, -0.05, 0.05, -0.2, 0.52, M['darkwood']))
    d['ChapelBell'] = bell
    rb = [box(-1.2, 1.2, -0.2, 0.2, 0.43, 0.47, M['darkwood'], 0.006), box(-1.2, 1.2, 0.17, 0.21, 0.47, 0.9, M['darkwood'], 0.006)]
    for x in (-1.1, 1.1): rb.append(box(x - 0.03, x + 0.03, -0.18, 0.2, 0, 0.47, M['darkwood']))
    d['RowBench'] = rb
    return finish_group(d)

# ====================================================================== STATION
def build_station():
    d = {}
    g = [box(-1.0, 1.0, -0.5, 0.5, 0, 0.1, M['steel'])]                       # skid
    g += [box(-0.9, 0.6, -0.42, 0.42, 0.1, 1.15, M['yellow'], 0.02)]          # carenagem
    for i in range(8): g.append(box(-0.85 + i * 0.09, -0.81 + i * 0.09, -0.43, -0.42, 0.55, 1.0, M['steel']))  # venezianas
    g += [box(0.6, 0.95, -0.35, 0.35, 0.1, 1.0, M['steel'], 0.01), box(0.66, 0.9, -0.36, -0.35, 0.55, 0.92, M['black'])]
    g += [cyl(0.73, -0.362, 0.82, 0.035, 0.01, M['white'], axis='Y', verts=20), cyl(0.83, -0.362, 0.82, 0.035, 0.01, M['white'], axis='Y', verts=20)]
    g += [cyl(0.73, -0.364, 0.68, 0.018, 0.012, M['red'], axis='Y'), box(0.8, 0.88, -0.364, -0.36, 0.64, 0.72, M['display'])]
    g += [cyl(-0.6, 0.2, 1.4, 0.05, 0.5, M['rust'], verts=12), text("DIESEL 25 kVA", -0.15, -0.425, 1.05, 0.05, M['ink'])]
    d['Generator'] = g
    # mesa de rádio
    c = [box(-0.8, 0.8, -0.38, 0.38, 0.74, 0.78, M['grey'], 0.005)]
    for x in (-0.76, 0.76): c.append(box(x - 0.025, x + 0.025, -0.35, 0.35, 0, 0.74, M['steel']))
    c += [box(-0.35, 0.25, -0.05, 0.3, 0.78, 0.98, M['black'], 0.012)]           # transceptor
    c += [box(-0.32, -0.05, -0.052, -0.05, 0.86, 0.94, M['display'])]
    for i, x in enumerate((0.0, 0.07, 0.14, 0.21)): c.append(cyl(x, -0.06, 0.9 - (i % 2) * 0.05, 0.02, 0.02, M['grey'], axis='Y', verts=16))
    c += [text("RÁDIO BASE  VHF", -0.05, -0.0525, 0.965, 0.018, M['white'])]
    c += [box(-0.6, -0.45, -0.25, -0.1, 0.78, 0.8, M['black']), cyl(-0.525, -0.175, 0.86, 0.008, 0.12, M['steel']), cyl(-0.525, -0.19, 0.94, 0.025, 0.07, M['black'], axis='Y', verts=16)]
    c += [box(0.35, 0.65, -0.3, -0.05, 0.78, 0.795, M['paper']), text("LOG  12/11\n23:40 - sem resposta\n00:15 - luz na vila??\n00:30 - vou descer", 0.5, -0.17, 0.796, 0.014, M['ink'], rot=FLAT)]
    c += [beam((0.25, 0.25, 0.98), (0.25, 0.32, 1.9), 0.01, M['steel'])]          # cabo da antena
    d['RadioConsole'] = c
    mug = [cyl(0, 0, 0.05, 0.04, 0.1, M['mugred'], verts=24), cyl(0, 0, 0.095, 0.035, 0.002, M['coffee'], verts=24)]
    mug += [box(0.038, 0.06, -0.006, 0.006, 0.03, 0.08, M['mugred'])]
    d['CoffeeMug'] = mug
    # alambrado: postes, travessas e tela em losango
    def chainlink(x0, x1, z0, z1, parts, step=0.12):
        H = z1 - z0
        c = x0 - H
        while c <= x1:                      # diagonais "/": x = c + (z - z0)
            za, zb = max(z0, z0 + (x0 - c)), min(z1, z0 + (x1 - c))
            if zb - za > 0.01: parts.append(beam((c + za - z0, 0, za), (c + zb - z0, 0, zb), 0.004, M['galv']))
            c += step
        c = x0
        while c <= x1 + H:                  # diagonais "\\": x = c - (z - z0)
            za, zb = max(z0, z0 + (c - x1)), min(z1, z0 + (c - x0))
            if zb - za > 0.01: parts.append(beam((c - (za - z0), 0, za), (c - (zb - z0), 0, zb), 0.004, M['galv']))
            c += step
    f = [cyl(-1.5, 0, 1.1, 0.03, 2.2, M['galv'], verts=12), cyl(1.5, 0, 1.1, 0.03, 2.2, M['galv'], verts=12), beam((-1.5, 0, 2.05), (1.5, 0, 2.05), 0.03, M['galv'])]
    chainlink(-1.47, 1.47, 0.05, 2.0, f)
    for x in (-1.5, 1.5): f.append(beam((x, 0, 2.2), (x, -0.25, 2.45), 0.02, M['galv']))
    d['FencePanel'] = f
    fg = [beam((-0.75, 0, 0.05), (0.75, 0, 0.05), 0.03, M['galv']), beam((-0.75, 0, 2.0), (0.75, 0, 2.0), 0.03, M['galv'])]
    fg += [beam((-0.75, 0, 0.05), (-0.75, 0, 2.0), 0.03, M['galv']), beam((0.75, 0, 0.05), (0.75, 0, 2.0), 0.03, M['galv'])]
    chainlink(-0.73, 0.73, 0.07, 1.98, fg)
    fg += [box(-0.15, 0.15, -0.06, 0.06, 1.85, 2.15, M['white']), text("ESTAÇÃO REPETIDORA\nMORRO DO FACHO\nACESSO RESTRITO", 0, -0.065, 2.0, 0.026, M['redink'])]
    d['FenceGate'] = fg
    pl = [box(-0.025, 0.025, -0.012, 0.012, 0, 0.05, M['brass'], 0.004), cyl(0, 0, 0.065, 0.017, 0.006, M['steel'], axis='Y', verts=16)]
    for i in range(7): pl.append(cyl(-0.02 + (i % 2) * 0.01, 0, 0.09 + i * 0.03, 0.018, 0.006, M['rust'], axis=('Y' if i % 2 else 'X'), verts=12))
    d['Padlock'] = pl
    rk = [box(-0.3, 0.3, -0.3, 0.3, 0, 2.0, M['black'], 0.01)]
    for i in range(6):
        z = 0.3 + i * 0.27
        rk.append(box(-0.27, 0.27, -0.31, -0.3, z, z + 0.2, M['grey']))
        for j in range(4): rk.append(box(-0.22 + j * 0.03, -0.21 + j * 0.03, -0.312, -0.31, z + 0.15, z + 0.16, M['led_g' if (i + j) % 3 else 'led_r']))
    d['EquipmentRack'] = rk
    return finish_group(d)

# ====================================================================== TOWER
def build_tower():
    parts = []
    H, base, top = 80.0, 5.0, 1.2
    sec = 16
    def half(z): return (base + (top - base) * (z / H)) / 2
    corners = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
    for s in range(sec):
        z0, z1 = s * H / sec, (s + 1) * H / sec
        mat = M['towerred'] if s % 2 == 0 else M['towerwhite']
        h0, h1 = half(z0), half(z1)
        for i, (cx, cy) in enumerate(corners):
            parts.append(beam((cx * h0, cy * h0, z0), (cx * h1, cy * h1, z1), 0.16, mat))
            nx, ny = corners[(i + 1) % 4]
            parts.append(beam((cx * h1, cy * h1, z1), (nx * h1, ny * h1, z1), 0.08, mat))
            parts.append(beam((cx * h0, cy * h0, z0), (nx * h1, ny * h1, z1), 0.06, mat))
            parts.append(beam((nx * h0, ny * h0, z0), (cx * h1, cy * h1, z1), 0.06, mat))
    # escada no eixo, plataformas, antenas e parabólicas
    for z in (20.0, 40.0, 60.0):
        h = half(z) + 0.4
        parts.append(box(-h, h, -h, h, z - 0.05, z + 0.05, M['galv']))
    for k, z in enumerate((55.0, 68.0)):
        a = k * 2.1
        o = cyl(math.cos(a) * half(z), math.sin(a) * half(z), z, 0.6, 0.25, M['towerwhite'], axis='X', verts=20); parts.append(o)
    parts.append(cyl(0, 0, H + 3, 0.05, 6, M['galv'], verts=8))
    for z in (72.0, 76.0):
        for i in range(4):
            a = i * math.pi / 2
            parts.append(cyl(math.cos(a) * (half(z) + 0.2), math.sin(a) * (half(z) + 0.2), z, 0.06, 2.4, M['white'], verts=8))
    parts.append(box(-0.25, 0.25, -0.25, 0.25, H, H + 0.3, M['galv']))
    o = K.join(parts, "LatticeTower")
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return [o]

# ====================================================================== EXTRA (2026-12-01: novo roteiro do Ato 6)
def build_extra():
    """Galão, tomada + carregador, bilhete da estação, entulho/abandono da vila e mobiliário do condomínio."""
    d = {}
    jr = K.material("JerrycanRed", lin((0.54, 0.08, 0.05)), rough=0.58, dirt=0.62, ground_dirt=0.55, streaks=0.50, wear=0.35, wear_color=lin((0.30, 0.28, 0.26)), color_var=0.12)
    blue = K.material("TankBlue", lin((0.10, 0.25, 0.55)), rough=0.5, dirt=0.4, streaks=0.4)
    green = K.material("BinGreen", lin((0.12, 0.35, 0.18)), rough=0.55, dirt=0.4)
    # galão de 20 L (35 x 17 x 45 cm), alça tripla, bico com tampa
    g = [box(-0.175, 0.175, -0.085, 0.085, 0, 0.40, jr, 0.03)]
    g += [box(-0.175, 0.175, -0.07, 0.07, 0.40, 0.44, jr, 0.015)]
    for x in (-0.11, 0.0, 0.11): g.append(box(x - 0.018, x + 0.018, -0.02, 0.02, 0.40, 0.47, jr, 0.008))
    g += [box(-0.15, 0.15, -0.02, 0.02, 0.455, 0.475, jr, 0.008)]
    g += [cyl(0.12, 0, 0.47, 0.025, 0.06, M['black'], verts=16), cyl(0.12, 0, 0.505, 0.03, 0.02, M['black'], verts=16)]
    g += [box(-0.12, 0.12, -0.0865, -0.085, 0.12, 0.28, M['yellow']), text("GASOLINA\nINFLAMÁVEL", 0, -0.087, 0.2, 0.024, M['ink'])]
    for z in (0.1, 0.2, 0.3): g.append(box(-0.176, 0.176, -0.086, 0.086, z, z + 0.012, jr, 0.004))
    d['Jerrycan'] = g
    # tomada de parede (padrão brasileiro) com o carregador e o celular plugado ficam no Unity (cabo = LineRenderer)
    o = [box(-0.04, 0.04, -0.012, 0, -0.06, 0.06, M['white'], 0.004)]
    for z in (-0.025, 0.025): o += [cyl(0, -0.0125, z, 0.016, 0.004, M['grey'], axis='Y', verts=20)]
    d['WallOutlet'] = o
    d['Charger'] = [box(-0.022, 0.022, -0.012, 0.012, -0.022, 0.022, M['white'], 0.004), box(-0.006, 0.006, -0.018, -0.012, -0.004, 0.004, M['grey'])]
    # o bilhete da estação, preso com fita no gerador
    n = [box(-0.1, 0.1, -0.002, 0, -0.07, 0.07, M['paper'])]
    n += [text("O GALÃO\nESTÁ NA\nVILA VELHA", 0, -0.0025, 0.01, 0.026, M['ink'])]
    n += [box(-0.04, 0.04, -0.003, 0, 0.06, 0.08, M['beige'])]
    d['StationNote'] = n
    # entulho: tábuas quebradas, pilha de telhas/tijolos, folha de zinco caída, pneu, cadeira tombada
    pl = []
    for i in range(7):
        a = math.radians(random.uniform(-40, 40)); L = random.uniform(0.9, 2.2)
        b = box(-L / 2, L / 2, -0.09, 0.09, 0, 0.025, M['rotwood'], 0.004)
        rot([b], a, 'Z'); rot([b], math.radians(random.uniform(-12, 12)), 'X')
        xform([b], Matrix.Translation((random.uniform(-0.6, 0.6), random.uniform(-0.6, 0.6), 0.03 * i)))
        pl.append(b)
    d['PlankPile'] = pl
    rb = []
    for i in range(26):
        cx, cy = random.uniform(-0.8, 0.8), random.uniform(-0.6, 0.6); h = 0.25 * (1 - (cx * cx + cy * cy) / 1.2)
        b = cbox(cx, cy, max(0.04, h * random.uniform(0.4, 1.0)), random.uniform(0.12, 0.22), 0.1, 0.06, random.choice([M['brick'], M['plaster'], M['concrete']]), 0.01)
        rot([b], random.uniform(0, 3.14), 'Z', (cx, cy, 0)); rb.append(b)
    d['Rubble'] = rb
    fs = [box(-1.0, 1.0, -0.45, 0.45, 0, 0.01, M['rust'])]
    for i in range(12): y = -0.42 + i * 0.076; fs.append(cyl(-1.0, y, 0.012, 0.012, 2.0, M['rust'], axis='X', verts=8))
    rot(fs, math.radians(18), 'Y', (-1.0, 0, 0)); xform(fs, Matrix.Translation((1.0, 0, 0)))
    d['FallenSheet'] = fs
    t = []
    for i in range(16):
        a0 = 2 * math.pi * i / 16
        b = cbox(math.cos(a0) * 0.27, math.sin(a0) * 0.27, 0.1, 0.13, 0.11, 0.2, M['rubber'], 0.02); rot([b], a0, 'Z', (math.cos(a0) * 0.27, math.sin(a0) * 0.27, 0)); t.append(b)
    d['OldTire'] = t
    ch = [box(-0.22, 0.22, -0.22, 0.22, 0.42, 0.46, M['rotwood'], 0.005), box(-0.22, 0.22, 0.18, 0.22, 0.46, 0.9, M['rotwood'], 0.005)]
    for x in (-0.19, 0.19):
        for y in (-0.19, 0.19): ch.append(box(x - 0.02, x + 0.02, y - 0.02, y + 0.02, 0, 0.42, M['rotwood']))
    rot(ch, math.radians(85), 'X', (0, 0.22, 0))
    d['FallenChair'] = ch
    # condomínio: caixa de correio, lixeira de condomínio, caixa d'água, ar-condicionado, banco de praça, vaso
    mb = [box(-0.04, 0.04, -0.04, 0.04, 0, 1.0, M['steel']), box(-0.18, 0.18, -0.14, 0.14, 1.0, 1.28, M['black'], 0.02)]
    mb += [box(-0.12, 0.12, -0.145, -0.14, 1.18, 1.2, M['grey'])]
    d['Mailbox'] = mb
    lx = [box(-0.6, 0.6, -0.35, 0.35, 0.1, 0.95, green, 0.02)]
    for x in (-0.55, 0.55):
        for y in (-0.3, 0.3): lx.append(box(x - 0.03, x + 0.03, y - 0.03, y + 0.03, 0, 0.1, M['steel']))
    lx += [box(-0.62, 0.62, -0.37, 0.37, 0.95, 1.0, green, 0.01), text("LIXO", 0, -0.352, 0.6, 0.12, M['white'])]
    d['CondoBin'] = lx
    d['WaterTank'] = [cyl(0, 0, 0.45, 0.62, 0.9, blue, verts=28), cyl(0, 0, 0.93, 0.66, 0.06, blue, verts=28)]
    ac = [box(-0.4, 0.4, -0.15, 0.15, 0, 0.55, M['white'], 0.02), cyl(0.08, -0.152, 0.275, 0.2, 0.01, M['grey'], axis='Y', verts=24)]
    for i in range(7): ac.append(box(-0.12 + 0, 0.28, -0.155, -0.15, 0.12 + i * 0.05, 0.13 + i * 0.05, M['black']))
    d['ACUnit'] = ac
    bn = [box(-0.9, 0.9, -0.22, 0.22, 0.42, 0.46, M['wood'], 0.006), box(-0.9, 0.9, 0.18, 0.22, 0.5, 0.82, M['wood'], 0.006)]
    for x in (-0.75, 0.75): bn += [box(x - 0.04, x + 0.04, -0.2, 0.2, 0, 0.42, M['concrete'], 0.01)]
    d['GardenBench'] = bn
    vs = [cyl(0, 0, 0.22, 0.22, 0.44, M['brick'], verts=20), cyl(0, 0, 0.45, 0.25, 0.04, M['brick'], verts=20)]
    d['PlantPot'] = vs
    return finish_group(d)

ALL = {"condo": build_condo, "village": build_village, "station": build_station, "tower": build_tower, "extra": build_extra}[GROUP]()

def preview_lineup():
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1800, 800
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.32, 0.33, 0.36, 1); w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.7
    x = 0.0; maxh = 0.0
    flat = {"MapNote", "KeyRing"}
    for o in ALL:
        if o.name in flat: o.rotation_euler = (math.radians(65), 0, 0); bpy.context.view_layer.update()
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        minx = min(v.x for v in bb); maxx = max(v.x for v in bb); minz = min(v.z for v in bb); maxz = max(v.z for v in bb)
        o.location.x += x - minx; o.location.z -= minz
        x += (maxx - minx) + 0.15; maxh = max(maxh, maxz - minz)
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(55), 0, math.radians(25))); bpy.context.active_object.data.energy = 3.0
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(x, maxh * 2.25) * 1.02
    cam.location = (x / 2, -30, maxh * 0.5); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.filepath = os.path.join(PREV_DIR, GROUP + "_pecas.png"); bpy.ops.render.render(write_still=True)

if PREV_DIR:
    os.makedirs(PREV_DIR, exist_ok=True)
    preview_lineup()
    if PREVIEW_ONLY: sys.exit(0)
    for o in ALL: o.location = (0, 0, 0); o.rotation_euler = (0, 0, 0)
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(o)

for o in list(bpy.data.objects):
    if o not in ALL: bpy.data.objects.remove(o)
K.unwrap(ALL, margin=0.003)
bpy.context.scene.cycles.samples = 16
K.bake_all(ALL, TEX_DIR, size=4096 if GROUP == "station" else 2048)
K.collapse_materials(ALL, GROUP + "Baked")
K.export_fbx(OUT_FBX)
print(f"[build_highway] OK {GROUP}:", OUT_FBX, [(o.name, len(o.data.polygons)) for o in ALL])
