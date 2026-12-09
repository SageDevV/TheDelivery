"""ATO 7 — Lenin queimado (2026-12-08). Pedido: "ele sofreu um acidente e está com a pele queimada. Então Lenin deve ter
um novo modelo dele com queimaduras expostas principalmente no rosto".

O atlas da Meshy (Leaning_BaseColor 4096) tem o rosto picotado em vários pedaços de UV, então a queimadura é pintada
em 3D (shader procedural pela posição real: rosto > pescoço > mãos > roupa chamuscada) e ASSADA de volta na UV original.
Mesmo FBX, mesmo rig, mesmas animações — só troca o material no Ato 7.

Saída em <saida>/: Lenin_Burned_BaseColor.png, Lenin_Burned_Normal.png, Lenin_Burned_Roughness.png (4096)
Uso: blender -b --python build_lenin_burned.py -- <preview|bake> <saida> [res]
"""
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
MODE, OUT = argv[0], argv[1]
RES = int(argv[2]) if len(argv) > 2 else 4096
os.makedirs(OUT, exist_ok=True)
ROOT = "C:/Users/sageo/Documents/TheDelivery/Assets/_Project"
TEX = f"{ROOT}/Textures/Leaning"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f"{ROOT}/Models/Lenin.fbx")
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.data.objects if o.type == 'MESH')

# pontos de referência (mundo, ×100 → metros) tirados do rig antes de mexer no objeto
def bone(n):
    return (arm.matrix_world @ arm.data.bones["mixamorig:" + n].head_local) * 100
HEAD, TOP, NECK = bone("Head"), bone("HeadTop_End"), bone("Neck")
LHAND, RHAND = bone("LeftHand"), bone("RightHand")
SPINE1, HIPS = bone("Spine1"), bone("Hips")

# malha solta em metros (coords de objeto = mundo)
mw = body.matrix_world.copy()
body.parent = None
body.matrix_world = mw
for m in list(body.modifiers):
    body.modifiers.remove(m)
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body
body.scale = body.scale * 100; body.location = body.location * 100
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.data.objects.remove(arm, do_unlink=True)

head_c = (HEAD + TOP) * 0.5
head_r = (TOP - HEAD).length * 0.75
# frente do rosto: lado em que a malha da cabeça avança mais (nariz) no plano horizontal
# (os braços em T ficam no eixo das mãos; a frente é perpendicular a ele — a gola do casaco enganava a busca livre)
arm_axis = (LHAND - RHAND); arm_axis.z = 0; arm_axis.normalize()
perp = Vector((-arm_axis.y, arm_axis.x, 0))
vs = [v.co for v in body.data.vertices if (v.co - head_c).length < head_r * 1.3 and head_c.z - head_r * 0.55 < v.co.z < head_c.z + head_r * 0.1]
best, front = -1, -perp
for d in (perp, -perp):
    reach = max(((v - head_c).dot(d) for v in vs), default=0)
    if reach > best:
        best, front = reach, d
print("CABECA", tuple(round(x, 3) for x in head_c), "raio", round(head_r, 3), "frente", tuple(front))

# ------------------------------------------------------------------ material com queimadura procedural
mat = body.data.materials[0]
mat.use_nodes = True
nt = mat.node_tree
for n in list(nt.nodes):
    nt.nodes.remove(n)
N = nt.nodes.new; L = nt.links.new

def img(path, noncolor=False):
    t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(path)
    if noncolor: t.image.colorspace_settings.name = 'Non-Color'
    return t

base = img(f"{TEX}/Leaning_BaseColor.png")
nrm_img = img(f"{TEX}/Leaning_Normal.png", True)
rgh_img = img(f"{TEX}/Leaning_Roughness.png", True)
tc = N("ShaderNodeTexCoord")
pos = tc.outputs["Object"]

def math(op, a, b=None, clamp=False):
    m = N("ShaderNodeMath"); m.operation = op; m.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None: continue
        if isinstance(v, (int, float)): m.inputs[i].default_value = v
        else: L(v, m.inputs[i])
    return m.outputs[0]

def vmath(op, a, b=None):
    m = N("ShaderNodeVectorMath"); m.operation = op
    if isinstance(a, Vector): m.inputs[0].default_value = a
    else: L(a, m.inputs[0])
    if b is not None:
        if isinstance(b, Vector): m.inputs[1].default_value = b
        else: L(b, m.inputs[1])
    return m.outputs["Value"] if op in ("LENGTH", "DOT_PRODUCT", "DISTANCE") else m.outputs[0]

def ramp(x, a, b):
    """0 em a, 1 em b (aceita a > b), suave."""
    # o smoothstep do Blender não aceita borda invertida: inverte por fora (troca as bordas e faz 1 - x)
    flip = a > b
    lo, hi = (b, a) if flip else (a, b)
    m = N("ShaderNodeMapRange"); m.interpolation_type = 'SMOOTHSTEP'
    L(x, m.inputs["Value"]); m.inputs["From Min"].default_value = lo; m.inputs["From Max"].default_value = hi
    if flip:
        m.inputs["To Min"].default_value = 1.0; m.inputs["To Max"].default_value = 0.0
    return m.outputs["Result"]

def noise(scale, detail, seed_off, rough=0.6):
    n = N("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    L(vmath("ADD", pos, Vector((seed_off, seed_off * 0.7, seed_off * 1.3))), n.inputs["Vector"])
    return n.outputs["Fac"]

# região (v2, 2026-12-08 "mais grotesco e carbonizado"): a cabeça inteira queimou — rosto todo (esquerdo pior),
# couro cabeludo sem cabelo, pescoço; mãos e antebraços (protegeu o rosto do fogo)
rel = vmath("SUBTRACT", pos, head_c)
dist_head = math("DIVIDE", vmath("LENGTH", rel), head_r)
facing = math("DIVIDE", vmath("DOT_PRODUCT", rel, front), head_r)          # >0 na frente
head_zone = ramp(dist_head, 1.45, 0.60)
face_bias = ramp(facing, -0.70, 0.40)
side_axis = Vector((front.y, -front.x, 0))
side = ramp(math("DIVIDE", vmath("DOT_PRODUCT", rel, side_axis), head_r), -0.6, 0.7)
# zona do ROSTO centrada no próprio rosto (o HeadTop_End do rig fica acima do crânio)
face_c = HEAD + (TOP - HEAD) * 0.38 + front * head_r * 0.62
face_d = math("DIVIDE", vmath("LENGTH", vmath("SUBTRACT", pos, face_c)), head_r)
face_zone = math("MULTIPLY", ramp(face_d, 1.55, 0.30), math("ADD", 0.82, math("MULTIPLY", side, 0.35)))
scalp = math("MULTIPLY", head_zone, math("ADD", 0.62, math("MULTIPLY", face_bias, 0.28)))
face_w = math("MAXIMUM", face_zone, scalp)
neck_d = math("DIVIDE", vmath("LENGTH", vmath("SUBTRACT", pos, NECK)), head_r)
neck_w = math("MULTIPLY", ramp(neck_d, 1.9, 0.6), 0.78)
lh = ramp(math("DIVIDE", vmath("LENGTH", vmath("SUBTRACT", pos, LHAND)), head_r), 2.2, 0.4)
rh = ramp(math("DIVIDE", vmath("LENGTH", vmath("SUBTRACT", pos, RHAND)), head_r), 2.2, 0.4)
hand_w = math("MAXIMUM", math("MULTIPLY", lh, 0.95), math("MULTIPLY", rh, 0.80))
region = math("MAXIMUM", math("MAXIMUM", face_w, neck_w), hand_w)

n1 = noise(11.0, 9.0, 3.1)
n2 = noise(22.0, 6.0, 7.7)
burn = math("ADD", math("MULTIPLY", region, 1.25), math("MULTIPLY", math("SUBTRACT", n1, 0.5), 1.3))
burn = math("ADD", burn, math("MULTIPLY", math("SUBTRACT", n2, 0.5), 0.35))
blister = ramp(burn, 0.30, 0.40)     # pele escaldada/bolhosa na borda
raw = ramp(burn, 0.48, 0.55)         # carne viva úmida
char = ramp(burn, 0.74, 0.86)        # carbonizado (domina rosto e crânio)

soot = math("MULTIPLY", ramp(noise(3.0, 5.0, 11.3), 0.50, 0.72), 0.85)   # roupa chamuscada

# células de bolha
vor = N("ShaderNodeTexVoronoi"); vor.inputs["Scale"].default_value = 90.0
warp = N("ShaderNodeTexNoise"); warp.inputs["Scale"].default_value = 35.0; warp.inputs["Detail"].default_value = 3.0; L(pos, warp.inputs["Vector"])
wpos = vmath("ADD", pos, vmath("MULTIPLY", warp.outputs["Color"], Vector((0.02, 0.02, 0.02))))
L(wpos, vor.inputs["Vector"])
cells = vor.outputs["Distance"]
fleck = noise(90.0, 4.0, 2.2)
# placas da crosta carbonizada: rachaduras (distância à borda do Voronoi), em duas escalas
def cracks(scale, width):
    v = N("ShaderNodeTexVoronoi"); v.feature = 'DISTANCE_TO_EDGE'; v.inputs["Scale"].default_value = scale
    L(wpos, v.inputs["Vector"])
    return ramp(v.outputs["Distance"], width, 0.0)
crack = math("MAXIMUM", cracks(30.0, 0.035), math("MULTIPLY", cracks(85.0, 0.03), 0.6))
crack = math("MULTIPLY", crack, math("MULTIPLY", ramp(noise(16.0, 4.0, 6.6), 0.40, 0.62), ramp(burn, 0.92, 1.15)))   # fendas só na crosta grossa   # fendas não uniformes

def mixc(a, b, fac):
    m = N("ShaderNodeMix"); m.data_type = 'RGBA'; m.blend_type = 'MIX'
    L(fac, m.inputs["Factor"])
    for sock, v in ((m.inputs[6], a), (m.inputs[7], b)):
        if isinstance(v, tuple): sock.default_value = v + (1.0,) if len(v) == 3 else v
        else: L(v, sock)
    return m.outputs[2]

def mulc(a, b):
    m = N("ShaderNodeMix"); m.data_type = 'RGBA'; m.blend_type = 'MULTIPLY'; m.inputs["Factor"].default_value = 1.0
    L(a, m.inputs[6])
    if isinstance(b, tuple): m.inputs[7].default_value = b + (1.0,)
    else: L(b, m.inputs[7])
    return m.outputs[2]

def lin(c):
    """cor sRGB → linear (os sockets de cor do Blender são lineares)."""
    return tuple(x ** 2.2 for x in c)

def featmap(k0, k1):
    v = math("ADD", k0, math("MULTIPLY", bw.outputs[0], k1))
    c = N("ShaderNodeCombineColor"); [L(v, c.inputs[i]) for i in range(3)]
    return c.outputs[0]

col = base.outputs["Color"]
bw = N("ShaderNodeRGBToBW"); L(base.outputs["Color"], bw.inputs[0])
# máscara de PELE pela cor original: pele tem R > B; casaco/cachecol são cinza neutro → só chamuscam
sep = N("ShaderNodeSeparateColor"); L(base.outputs["Color"], sep.inputs[0])
# (medido nos vértices: rosto R-B ~0.09 e lum ~0.47; gola/casaco R-B ~0.03 e lum ~0.19)
skin = math("MULTIPLY", ramp(math("SUBTRACT", sep.outputs[0], sep.outputs[2]), 0.035, 0.075), ramp(bw.outputs[0], 0.12, 0.22))
# a cabeça inteira conta como pele: o cabelo queimou junto
skin = math("MAXIMUM", skin, math("MAXIMUM", ramp(face_d, 1.35, 1.05), ramp(dist_head, 1.15, 0.95)))
cloth_burn = math("MULTIPLY", math("SUBTRACT", 1.0, skin), ramp(burn, 0.45, 1.0))   # contínuo, sem manchas
blister = math("MULTIPLY", blister, skin)
raw = math("MULTIPLY", raw, skin)
char = math("MULTIPLY", char, skin)
# feridas úmidas abertas dentro da crosta (crosta rompida mostrando carne)
weep = math("MULTIPLY", math("MULTIPLY", ramp(noise(15.0, 6.0, 21.3), 0.54, 0.62), char), skin)
feat = featmap(0.35, 1.25)         # pele/carne: traços bem legíveis
feat_c = featmap(0.15, 1.15)       # crosta: órbitas e boca escurecem, o resto vira carvão
col = mixc(col, mulc(col, lin((0.30, 0.27, 0.24))), soot)
mottle = noise(30.0, 6.0, 5.5)
# pele escaldada: vermelho-arroxeado manchado, bolhas amareladas
scald = mixc(lin((0.58, 0.26, 0.22)), lin((0.74, 0.42, 0.34)), mottle)
scald = mulc(scald, feat)
bl_band = math("MULTIPLY", ramp(burn, 0.36, 0.44), math("SUBTRACT", 1.0, raw))
scald = mixc(scald, lin((0.82, 0.70, 0.42)), math("MULTIPLY", math("MULTIPLY", bl_band, ramp(cells, 0.25, 0.05)), 0.7))
col = mixc(col, scald, math("MULTIPLY", blister, 0.9))
# pele soltando em tiras
peel = math("MULTIPLY", math("MULTIPLY", math("SUBTRACT", ramp(burn, 0.42, 0.47), raw), ramp(fleck, 0.45, 0.62)), skin)
col = mixc(col, lin((0.80, 0.72, 0.62)), math("MULTIPLY", peel, 0.8))
# carne viva: vermelho escuro úmido, coágulo, exsudato
flesh = mixc(lin((0.36, 0.06, 0.05)), lin((0.58, 0.16, 0.12)), mottle)
flesh = mixc(flesh, lin((0.14, 0.02, 0.02)), math("MULTIPLY", ramp(noise(14.0, 5.0, 8.4), 0.52, 0.72), 0.85))
flesh = mixc(flesh, lin((0.70, 0.56, 0.28)), math("MULTIPLY", ramp(fleck, 0.72, 0.84), 0.55))
col = mixc(col, mulc(flesh, feat), raw)
# carbonizado: placas pretas com brilho de piche, cinza de fuligem nas bordas, rachaduras em carne viva
charc = mixc(lin((0.03, 0.025, 0.022)), lin((0.19, 0.13, 0.10)), ramp(noise(20.0, 6.0, 1.7), 0.35, 0.65))
charc = mixc(charc, lin((0.30, 0.12, 0.08)), math("MULTIPLY", ramp(noise(8.0, 4.0, 13.1), 0.50, 0.72), 0.35))   # crosta marrom-avermelhada
charc = mixc(charc, lin((0.32, 0.30, 0.28)), math("MULTIPLY", ramp(fleck, 0.66, 0.80), 0.55))     # cinza
charc = mulc(charc, feat_c)
crackc = mixc(lin((0.20, 0.03, 0.02)), lin((0.36, 0.07, 0.05)), mottle)                         # fendas vivas
charc = mixc(charc, crackc, crack)
col = mixc(col, charc, char)
col = mixc(col, mulc(flesh, feat), math("MULTIPLY", weep, 0.9))
# roupa colada à pele queimada: chamuscada (escurecida, marrom de tecido torrado), sem crosta
col = mixc(col, mulc(col, lin((0.22, 0.17, 0.13))), math("MULTIPLY", cloth_burn, 0.9))

# ---- CORPO (v3): o casaco e a camisa queimaram na frente — dorso carbonizado à mostra, borda de tecido torrado;
# no resto do casaco, buracos de queimadura com a pele preta por baixo. (Malha única da Meshy: não há corpo sob a
# roupa, então a pele exposta é pintada no lugar do tecido.)
trel = vmath("SUBTRACT", pos, SPINE1)
t_front = math("DIVIDE", vmath("DOT_PRODUCT", trel, front), 0.12)
t_side = math("ABSOLUTE", math("DIVIDE", vmath("DOT_PRODUCT", trel, side_axis), 0.32))
sep_p = N("ShaderNodeSeparateXYZ"); L(pos, sep_p.inputs[0]); pz = sep_p.outputs["Z"]
t_band = math("MULTIPLY", ramp(pz, HIPS.z + 0.02, HIPS.z + 0.16), ramp(pz, NECK.z + 0.03, NECK.z - 0.05))
torso = math("MULTIPLY", math("MULTIPLY", t_band, ramp(t_front, -0.35, 0.35)), ramp(t_side, 1.10, 0.55))
t_noise = math("ADD", math("MULTIPLY", math("SUBTRACT", noise(6.0, 6.0, 31.7), 0.5), 0.9), math("MULTIPLY", math("SUBTRACT", fleck, 0.5), 0.15))
t_field = math("ADD", math("MULTIPLY", torso, 1.15), t_noise)
# buracos espalhados pelo casaco (mais no tronco e braços que nas pernas)
upper = ramp(pz, HIPS.z - 0.25, HIPS.z + 0.15)
holes_f = math("ADD", math("MULTIPLY", ramp(noise(4.5, 6.0, 41.9), 0.50, 0.70), math("ADD", 0.35, math("MULTIPLY", upper, 0.65))), math("MULTIPLY", t_noise, 0.25))
t_field = math("MAXIMUM", t_field, math("MULTIPLY", holes_f, 0.95))
exposed = math("MULTIPLY", ramp(t_field, 0.52, 0.58), math("SUBTRACT", 1.0, skin))
rim = math("MULTIPLY", math("SUBTRACT", ramp(t_field, 0.36, 0.50), exposed), math("SUBTRACT", 1.0, skin))
# pele do dorso: carvão em placas, fendas vivas, feridas úmidas; sem modulação pela textura do tecido
torso_c = mixc(lin((0.03, 0.025, 0.022)), lin((0.17, 0.12, 0.09)), ramp(noise(20.0, 6.0, 51.7), 0.35, 0.65))
torso_c = mixc(torso_c, lin((0.28, 0.12, 0.08)), math("MULTIPLY", ramp(noise(8.0, 4.0, 13.1), 0.50, 0.72), 0.35))
torso_c = mixc(torso_c, lin((0.26, 0.24, 0.22)), math("MULTIPLY", ramp(fleck, 0.76, 0.86), 0.35))
crack_t = math("MULTIPLY", math("MAXIMUM", cracks(30.0, 0.035), math("MULTIPLY", cracks(85.0, 0.03), 0.6)), ramp(noise(16.0, 4.0, 6.6), 0.35, 0.60))
torso_c = mixc(torso_c, crackc, crack_t)
weep_t = math("MULTIPLY", ramp(noise(15.0, 6.0, 61.3), 0.56, 0.64), exposed)
# costelas/esterno sob a crosta: sulcos horizontais suaves no peito
ribs = N("ShaderNodeTexWave"); ribs.wave_type = 'BANDS'; ribs.bands_direction = 'Z'; ribs.inputs["Scale"].default_value = 3.2
ribs.inputs["Distortion"].default_value = 2.0; ribs.inputs["Detail"].default_value = 2.0; L(pos, ribs.inputs["Vector"])
rib_mask = math("MULTIPLY", ramp(pz, HIPS.z + 0.30, HIPS.z + 0.40), ramp(pz, NECK.z - 0.06, NECK.z - 0.16))
col = mixc(col, torso_c, exposed)
col = mixc(col, mulc(flesh, featmap(0.9, 0.0)), math("MULTIPLY", weep_t, 0.9))
# borda: tecido carbonizado preto, encolhido, com cinza
rim_c = mixc(lin((0.02, 0.018, 0.016)), lin((0.26, 0.24, 0.22)), math("MULTIPLY", ramp(fleck, 0.60, 0.78), 0.8))
col = mixc(col, rim_c, rim)
# casaco todo mais chamuscado (fuligem e barra queimada)
col = mixc(col, mulc(col, lin((0.25, 0.21, 0.18))), math("MULTIPLY", ramp(noise(2.2, 5.0, 71.1), 0.30, 0.60), math("SUBTRACT", 1.0, skin)))

r = rgh_img.outputs["Color"]
rough = mixc(r, (0.45, 0.45, 0.45), blister)
rough = mixc(rough, (0.22, 0.22, 0.22), raw)
tar = ramp(noise(25.0, 5.0, 12.4), 0.58, 0.70)                         # manchas de piche brilhante
rough = mixc(rough, mixc((0.88, 0.88, 0.88), (0.38, 0.38, 0.38), tar), char)
rough = mixc(rough, (0.50, 0.50, 0.50), math("MULTIPLY", crack, char))
rough = mixc(rough, (0.26, 0.26, 0.26), weep)
rough = mixc(rough, mixc((0.86, 0.86, 0.86), (0.36, 0.36, 0.36), tar), exposed)
rough = mixc(rough, (0.55, 0.55, 0.55), math("MULTIPLY", crack_t, exposed))   # fendas foscas: a lanterna não as deixa brancas
rough = mixc(rough, (0.28, 0.28, 0.28), weep_t)
rough = mixc(rough, (0.95, 0.95, 0.95), rim)

# relevo: bolhas, carne afundada, placas da crosta levantadas com fendas fundas
h = math("ADD", math("MULTIPLY", blister, math("MULTIPLY", noise(18.0, 4.0, 4.4), 0.6)), math("MULTIPLY", bl_band, math("SUBTRACT", 1.0, cells)))
h = math("ADD", h, math("MULTIPLY", raw, -0.6))
plates = math("ADD", 0.7, math("MULTIPLY", noise(60.0, 8.0, 9.9), 0.6))
h = math("ADD", h, math("MULTIPLY", char, math("SUBTRACT", plates, math("MULTIPLY", crack, 1.6))))
h = math("ADD", h, math("MULTIPLY", exposed, math("SUBTRACT", math("ADD", plates, math("MULTIPLY", math("MULTIPLY", ribs.outputs["Fac"], rib_mask), 0.5)), math("MULTIPLY", crack_t, 1.6))))
h = math("ADD", h, math("MULTIPLY", rim, math("MULTIPLY", noise(70.0, 6.0, 81.5), 0.8)))
nmap = N("ShaderNodeNormalMap"); L(nrm_img.outputs["Color"], nmap.inputs["Color"])
L(math("SUBTRACT", 1.0, math("MULTIPLY", exposed, 0.8)), nmap.inputs["Strength"])   # dobras do tecido somem onde virou pele
bump = N("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.85; bump.inputs["Distance"].default_value = 0.004
L(h, bump.inputs["Height"]); L(nmap.outputs["Normal"], bump.inputs["Normal"])

bsdf = N("ShaderNodeBsdfPrincipled")
L(col, bsdf.inputs["Base Color"]); L(rough, bsdf.inputs["Roughness"]); L(bump.outputs["Normal"], bsdf.inputs["Normal"])
out = N("ShaderNodeOutputMaterial"); L(bsdf.outputs[0], out.inputs[0])

scn = bpy.context.scene
scn.render.engine = 'CYCLES'
scn.cycles.device = 'CPU'

if MODE == "preview":
    scn.cycles.samples = 24
    scn.render.resolution_x, scn.render.resolution_y = 900, 900
    w = bpy.data.worlds.new("w"); scn.world = w; w.color = (0.05, 0.05, 0.06)
    key = bpy.data.objects.new("k", bpy.data.lights.new("k", 'AREA')); key.data.energy = 60; key.data.size = 1.0
    scn.collection.objects.link(key)
    fill = bpy.data.objects.new("f", bpy.data.lights.new("f", 'AREA')); fill.data.energy = 18; fill.data.size = 2.0
    scn.collection.objects.link(fill)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.lens = 85; scn.collection.objects.link(cam); scn.camera = cam
    side_v = Vector((front.y, -front.x, 0))
    for name, d, dist, aim, look_z in [("rosto", front, 1.1, head_c, 0.0), ("tresquartos", (front + side_v * 0.9).normalized(), 1.1, head_c, 0.0),
                                       ("outrolado", (front - side_v * 0.9).normalized(), 1.1, head_c, 0.0),
                                       ("corpo", front, 5.2, Vector((head_c.x, head_c.y, head_c.z * 0.55)), 0.0),
                                       ("torso", (front + side_v * 0.35).normalized(), 2.3, SPINE1 + Vector((0, 0, 0.12)), 0.0)]:
        cam.location = aim + d * dist + Vector((0, 0, 0.05))
        cam.rotation_euler = (aim - cam.location).to_track_quat('-Z', 'Y').to_euler()
        key.location = aim + (d + side_v * 0.8 + Vector((0, 0, 0.7))).normalized() * 1.6
        key.rotation_euler = (aim - key.location).to_track_quat('-Z', 'Y').to_euler()
        fill.location = aim + (d - side_v + Vector((0, 0, 0.2))).normalized() * 2.0
        fill.rotation_euler = (aim - fill.location).to_track_quat('-Z', 'Y').to_euler()
        scn.render.filepath = f"{OUT}/preview_{name}.png"
        bpy.ops.render.render(write_still=True)
    print("PREVIEW OK")
else:
    scn.cycles.samples = 1
    scn.render.bake.margin = 8
    for o in bpy.context.scene.objects: o.select_set(False)
    body.select_set(True); bpy.context.view_layer.objects.active = body

    def bake(kind, fname, noncolor):
        im = bpy.data.images.new(fname, RES, RES, alpha=False, float_buffer=False)
        if noncolor: im.colorspace_settings.name = 'Non-Color'
        tn = N("ShaderNodeTexImage"); tn.image = im
        for n in nt.nodes: n.select = False
        tn.select = True; nt.nodes.active = tn
        if kind == "DIFFUSE":
            scn.render.bake.use_pass_direct = False; scn.render.bake.use_pass_indirect = False; scn.render.bake.use_pass_color = True
        bpy.ops.object.bake(type=kind, normal_space='TANGENT')
        im.filepath_raw = f"{OUT}/{fname}.png"; im.file_format = 'PNG'; im.save()
        nt.nodes.remove(tn)
        print("BAKE", kind, fname)

    bake("DIFFUSE", "Lenin_Burned_BaseColor", False)
    bake("ROUGHNESS", "Lenin_Burned_Roughness", True)
    bake("NORMAL", "Lenin_Burned_Normal", True)
    # URP Lit: metálico em R, suavidade no alfa (= 1 - rugosidade) → Lenin_Burned_MetallicSmoothness.png
    import numpy as np
    rim = bpy.data.images.load(f"{OUT}/Lenin_Burned_Roughness.png"); rim.colorspace_settings.name = 'Non-Color'
    px = np.empty(RES * RES * 4, dtype=np.float32); rim.pixels.foreach_get(px); px = px.reshape(-1, 4)
    ms = np.zeros_like(px); ms[:, 3] = 1.0 - px[:, 0]
    out_im = bpy.data.images.new("Lenin_Burned_MetallicSmoothness", RES, RES, alpha=True, float_buffer=False)
    out_im.colorspace_settings.name = 'Non-Color'; out_im.pixels.foreach_set(ms.ravel())
    out_im.filepath_raw = f"{OUT}/Lenin_Burned_MetallicSmoothness.png"; out_im.file_format = 'PNG'; out_im.save()
    print("BAKE OK")
