"""ATO 6 — MOTOSSERRA DO LENIN (2026-12-05): peça hero PBR 2048 por script no Blender.

Convenção (igual a build_highway.py / build_condo_detail.py):
  - Frente (ponta do sabre) para -Y do Blender (= +Z no Unity)
  - Cima para +Z do Blender (= +Y no Unity)
  - Origem (0, 0, 0) exatamente no centro da EMPUNHADURA TRASEIRA (onde a mão direita segura)
  - Comprimento total ~0,96 m (empunhadura + corpo ~0,42 m, sabre ~0,54 m)

Uso:
  blender --background --python build_chainsaw.py -- <saida.fbx> <pasta_texturas> [<pasta_previa>]
"""
import bpy, sys, math, os, random
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
PREV_DIR = argv[2] if len(argv) > 2 and argv[2] != "-" else None

random.seed(666)
K.reset_scene()

def lin(c): return tuple(x ** 2.2 for x in c)
def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, seg=2):
    return K.box(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1), mat, bevel=bevel, segments=seg)
def cbox(cx, cy, cz, sx, sy, sz, mat, bevel=0.0):
    return box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat, bevel)
def cyl(x, y, z, r, d, mat, axis='Z', verts=18, bevel=0.0):
    return K.cyl(x, y, z, r, d, mat, axis=axis, verts=verts, bevel=bevel)
def tube(a, b, r, mat, verts=12):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    if L < 1e-4: return cbox(a.x, a.y, a.z, r, r, r, mat)
    o = K.cyl(0, 0, L / 2, r, L, mat, axis='Z', verts=verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    return o
def beam(a, b, t, mat):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    o = cbox(0, 0, L / 2, t, t, L, mat)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.matrix_world = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    return o

# ---- Materiais PBR desgastados (motosserra industrial velha, suja de óleo e ferrugem)
M = {
    'orange': K.material("CsOrangeWorn", lin((0.78, 0.24, 0.04)), rough=0.46, dirt=0.45, streaks=0.35, color_var=0.08, bump=0.08, bump_scale=180.0),
    'cream':  K.material("CsCreamWorn",  lin((0.76, 0.72, 0.62)), rough=0.52, dirt=0.50, streaks=0.35, color_var=0.06, bump=0.08, bump_scale=160.0),
    'black':  K.material("CsBlackGrip",  lin((0.05, 0.05, 0.055)), rough=0.68, dirt=0.30, bump=0.14, bump_scale=260.0),
    'steel':  K.material("CsBladeSteel", lin((0.58, 0.59, 0.60)), rough=0.34, metal=0.92, dirt=0.35, rust=0.30, streaks=0.40, bump=0.12, bump_scale=220.0),
    'chain':  K.material("CsChainDark",  lin((0.14, 0.14, 0.15)), rough=0.42, metal=0.88, dirt=0.30, rust=0.25),
    'rust':   K.material("CsExhaustRust",lin((0.28, 0.15, 0.09)), rough=0.78, metal=0.55, dirt=0.45, rust=0.85, bump=0.25, bump_scale=240.0),
    'red':    K.material("CsTriggerRed", lin((0.68, 0.08, 0.06)), rough=0.42, dirt=0.25),
    'alu':    K.material("CsAluTube",    lin((0.54, 0.56, 0.58)), rough=0.38, metal=0.90, dirt=0.35),
}

parts = []

# 1. EMPUNHADURA TRASEIRA (origem 0,0,0 exatamente onde a mão direita agarra)
parts += [
    box(-0.024, 0.024, -0.085, 0.075, -0.022, 0.022, M['black'], bevel=0.008),      # barra superior do punho (mão fecha aqui)
    box(-0.026, 0.026, -0.085, 0.095, -0.105, -0.075, M['cream'], bevel=0.008),     # protetor inferior / base da mão
    box(-0.022, 0.022, 0.060, 0.095, -0.085, 0.020, M['black'], bevel=0.006),       # coluna traseira fechando o arco
    box(-0.012, 0.012, -0.055, -0.005, -0.044, -0.018, M['red'], bevel=0.003),      # gatilho acelerador
    box(-0.010, 0.010, -0.045, 0.025, 0.018, 0.032, M['red'], bevel=0.003),         # trava superior do gatilho
]

# 2. CORPO DO MOTOR (carcaça laranja industrial + tampa superior creme + aletas + escapamento)
parts += [
    box(-0.095, 0.095, -0.355, -0.075, -0.105, 0.045, M['orange'], bevel=0.016),    # bloco inferior do motor
    box(-0.082, 0.082, -0.340, -0.085, 0.035, 0.115, M['orange'], bevel=0.018),     # carenagem superior do cilindro
    box(-0.068, 0.068, -0.220, -0.075, 0.035, 0.102, M['cream'], bevel=0.012),      # tampa do filtro de ar (creme clássico)
    box(-0.105, -0.088, -0.330, -0.110, -0.095, 0.045, M['orange'], bevel=0.008),   # tampa lateral da embreagem/corrente (lado esquerdo/direito)
    box(0.088, 0.112, -0.320, -0.120, -0.085, 0.055, M['cream'], bevel=0.010),      # tampa do arranque retrátil
]
# grade de ventilação na tampa do arranque (+X)
for k in range(6):
    z = -0.065 + k * 0.018
    parts.append(box(0.109, 0.116, -0.285, -0.155, z, z + 0.007, M['black']))
# puxador de partida à corda (T preto compacto na lateral do arranque)
parts += [
    cyl(0.114, -0.155, 0.025, 0.008, 0.018, M['black'], axis='X', verts=12),
    cyl(0.123, -0.155, 0.025, 0.009, 0.062, M['black'], axis='Y', verts=14, bevel=0.003),
]
# escapamento enferrujado na frente inferior do motor
parts += [
    box(-0.070, 0.055, -0.382, -0.345, -0.060, 0.045, M['rust'], bevel=0.008),
    cyl(-0.055, -0.385, 0.010, 0.018, 0.020, M['black'], axis='Y', verts=14),
]
# tampas pretas de óleo (frente) e gasolina (trás) no lado direito (+X)
parts += [
    cyl(0.098, -0.305, -0.062, 0.021, 0.018, M['black'], axis='X', verts=16),
    cyl(0.098, -0.135, -0.068, 0.023, 0.018, M['black'], axis='X', verts=16),
]
# tampa lateral da corrente + 2 porcas prisioneiras no lado do sabre (-X)
parts += [
    box(-0.114, -0.092, -0.345, -0.180, -0.075, 0.032, M['cream'], bevel=0.008),
    cyl(-0.118, -0.255, -0.022, 0.011, 0.014, M['steel'], axis='X', verts=6),
    cyl(-0.118, -0.295, -0.022, 0.011, 0.014, M['steel'], axis='X', verts=6),
]

# 3. ALÇA TUBULAR SUPERIOR (com esferas nas curvas para emenda contínua perfeita!)
def sphere(x, y, z, r, mat, seg=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(6, seg // 2), radius=r, location=(x, y, z))
    return K._finish(bpy.context.active_object, mat)

pts_handle = [
    (0.095, -0.220, -0.080),
    (0.132, -0.230, -0.020),
    (0.132, -0.235, 0.095),
    (0.098, -0.250, 0.162),
    (0.000, -0.258, 0.172),
    (-0.088, -0.250, 0.152),
    (-0.102, -0.235, 0.035),
]
for i in range(len(pts_handle) - 1):
    mat_h = M['black'] if 1 <= i <= 4 else M['alu']
    parts.append(tube(pts_handle[i], pts_handle[i + 1], 0.0135, mat_h, verts=12))
    if i > 0:
        parts.append(sphere(pts_handle[i][0], pts_handle[i][1], pts_handle[i][2], 0.0138, mat_h, seg=12))

# 4. FREIO DE CORRENTE / PROTETOR FRONTAL DE MÃO (esguio e inclinado como motosserra real)
guard = [
    box(-0.088, 0.092, -0.335, -0.316, 0.085, 0.195, M['black'], bevel=0.005),
    box(-0.088, -0.068, -0.335, -0.312, 0.015, 0.115, M['black'], bevel=0.004),
    box(0.072, 0.092, -0.335, -0.312, 0.015, 0.115, M['black'], bevel=0.004),
]
M_rot = Matrix.Translation(Vector((0, -0.325, 0.085))) @ Matrix.Rotation(math.radians(-16), 4, 'X') @ Matrix.Translation(-Vector((0, -0.325, 0.085)))
for o in guard:
    o.matrix_world = M_rot @ o.matrix_world
parts += guard

# 5. GARRAS METÁLICAS FRONTAIS (bucking spikes)
for z in (-0.068, -0.032, 0.004):
    parts.append(beam((-0.098, -0.352, z), (-0.098, -0.395, z - 0.010), 0.010, M['steel']))

# 6. SABRE LONGO DE AÇO (54 cm de corte, saindo em -X = -0.098, apontando para -Y)
BAR_X = -0.098
BAR_Y0 = -0.330
BAR_Y1 = -0.870
BAR_H = 0.052   # meia-altura (10,4 cm total na base, afinando levemente até a ponta)
# corpo do sabre em 2 blocos + nariz arredondado
parts += [
    box(BAR_X - 0.0045, BAR_X + 0.0045, BAR_Y1, BAR_Y0, -BAR_H, BAR_H, M['steel'], bevel=0.002),
    cyl(BAR_X, BAR_Y1, 0.0, BAR_H, 0.009, M['steel'], axis='X', verts=24),
    # faixa escura central no sabre (rebaixo / marca industrial)
    box(BAR_X - 0.0055, BAR_X + 0.0055, -0.78, -0.42, -0.016, 0.016, M['orange']),
    box(BAR_X - 0.0060, BAR_X + 0.0060, -0.74, -0.46, -0.007, 0.007, M['black']),
    # rebite / rolamento da ponta do sabre
    cyl(BAR_X, BAR_Y1, 0.0, 0.016, 0.011, M['chain'], axis='X', verts=12),
]

# 7. CORRENTE + DENTES DE CORTE AO LONGO DE TODO O PERÍMETRO DO SABRE
# trilho da corrente superior e inferior
parts += [
    box(BAR_X - 0.0055, BAR_X + 0.0055, BAR_Y1, BAR_Y0, BAR_H - 0.004, BAR_H + 0.008, M['chain']),
    box(BAR_X - 0.0055, BAR_X + 0.0055, BAR_Y1, BAR_Y0, -BAR_H - 0.008, -BAR_H + 0.004, M['chain']),
]
# dentes de corte (topo e fundo)
n_teeth = 15
for i in range(n_teeth):
    y = BAR_Y0 - 0.025 - i * ((BAR_Y0 - BAR_Y1 - 0.03) / (n_teeth - 1))
    side = 1 if (i % 2 == 0) else -1
    # dente superior
    parts.append(box(BAR_X - 0.007, BAR_X + 0.007, y - 0.011, y + 0.009, BAR_H + 0.005, BAR_H + 0.020, M['steel']))
    parts.append(box(BAR_X + side * 0.002, BAR_X + side * 0.008, y - 0.008, y + 0.005, BAR_H + 0.012, BAR_H + 0.023, M['chain']))
    # dente inferior
    parts.append(box(BAR_X - 0.007, BAR_X + 0.007, y - 0.009, y + 0.011, -BAR_H - 0.020, -BAR_H - 0.005, M['steel']))
    parts.append(box(BAR_X - side * 0.002, BAR_X - side * 0.008, y - 0.005, y + 0.008, -BAR_H - 0.023, -BAR_H - 0.012, M['chain']))
# dentes contornando a ponta arredondada do sabre
for k in range(7):
    ang = math.radians(-75 + k * 25)
    ny = BAR_Y1 - math.cos(ang) * (BAR_H + 0.010)
    nz = math.sin(ang) * (BAR_H + 0.010)
    parts.append(cbox(BAR_X, ny, nz, 0.014, 0.016, 0.016, M['steel']))

# Junta tudo numa malha limpa "Chainsaw" com origem na empunhadura (0,0,0)
obj = K.join(parts, "Chainsaw")
bpy.ops.object.select_all(action='DESELECT')
obj.select_set(True)
bpy.context.view_layer.objects.active = obj
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ALL = [obj]

if PREV_DIR:
    os.makedirs(PREV_DIR, exist_ok=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1024, 768
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.18, 0.20, 0.24, 1)
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(48), 0, math.radians(35)))
    bpy.context.active_object.data.energy = 3.2
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    cam.data.lens = 50
    c = Vector((-0.04, -0.44, 0.02))
    cam.location = c + Vector((1.12, -0.68, 0.44))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(PREV_DIR, "Chainsaw_preview.png")
    bpy.ops.render.render(write_still=True)
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(o)

for o in list(bpy.data.objects):
    if o not in ALL: bpy.data.objects.remove(o)

os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)
K.unwrap(ALL, margin=0.004)
bpy.context.scene.cycles.samples = 16
K.bake_all(ALL, TEX_DIR, size=2048)
K.collapse_materials(ALL, "ChainsawBaked")
K.export_fbx(OUT_FBX)
print("[build_chainsaw] OK:", OUT_FBX, "polys:", len(obj.data.polygons))
