"""Realismo da criatura do pesadelo (2026-12-23). Mesma malha, mesma UV, mesmo rig: só texturas novas.
A Meshy entregou apenas a cor (pele lisa, "látex"). Aqui a pele é montada em 3D, na pose de descanso, e assada na UV:
relevo (fibras de músculo, rugas, veias, placas de couro, poros), cor (cinza-carvão manchado, roxo de hematoma, veias,
sujeira nas dobras, dentes manchados), brilho por região (pele fosca com partes molhadas, dentes e gengiva úmidos) e AO.

Uso: blender -b --python stalker_realism.py -- <saida> [res]
Saídas: Stalker_BaseColorReal.png, _NormalReal.png, _MSReal.png (metal R, liso A), _Occlusion.png + fotos ver_*.png
"""
import bpy, sys, os
import numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index("--") + 1:]
OUT = A[0]; RES = int(A[1]) if len(A) > 1 else 4096
os.makedirs(OUT, exist_ok=True)
P = "C:/Users/sageo/Documents/TheDelivery/Assets/_Project/Models/Stalker/"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=P + "Stalker_Walk.fbx", use_anim=False)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
b = next(o for o in bpy.data.objects if o.type == 'MESH')
bone = {x.name: arm.matrix_world @ x.head_local for x in arm.data.bones}
mw = b.matrix_world.copy(); b.parent = None; b.matrix_world = mw
for m in list(b.modifiers): b.modifiers.remove(m)
for o in list(bpy.data.objects):
    if o != b: bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = b; b.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
print("dims", b.dimensions[:], "mao", bone["LeftHand"][:], "ombro", bone["LeftArm"][:], "cabeca", bone["Head"][:])

sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.render.bake.margin = 16
pr = bpy.context.preferences.addons["cycles"].preferences
try:
    pr.compute_device_type = 'CUDA'; pr.get_devices()
    for d in pr.devices: d.use = True
    sc.cycles.device = 'GPU'
except Exception as e: print("CPU", e)

mat = bpy.data.materials.new("S"); b.data.materials.clear(); b.data.materials.append(mat); mat.use_nodes = True
nt = mat.node_tree; nt.nodes.clear(); L = nt.links.new
def node(t, **k):
    n = nt.nodes.new(t)
    for a, v in k.items(): setattr(n, a, v)
    return n
def put(s, v):
    if isinstance(v, bpy.types.NodeSocket): L(v, s)
    else: s.default_value = v
def M(op, a, c=0.0, clamp=False):
    n = node("ShaderNodeMath", operation=op, use_clamp=clamp); put(n.inputs[0], a); put(n.inputs[1], c); return n.outputs[0]
def ss(x, lo, hi):
    n = node("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); put(n.inputs[0], x); n.inputs[1].default_value = lo; n.inputs[2].default_value = hi; return n.outputs[0]
def lerp(a, c, t): return M('ADD', M('MULTIPLY', a, M('SUBTRACT', 1.0, t)), M('MULTIPLY', c, t))
def noise(v, s, det=5, rough=.55, dist=0.0):
    n = node("ShaderNodeTexNoise"); put(n.inputs["Vector"], v); n.inputs["Scale"].default_value = s; n.inputs["Detail"].default_value = det
    n.inputs["Roughness"].default_value = rough; n.inputs["Distortion"].default_value = dist; return n.outputs[0]
def ridge(x): return M('SUBTRACT', 1.0, M('ABSOLUTE', M('SUBTRACT', M('MULTIPLY', x, 2.0), 1.0)))
def mixc(t, a, c, mode='MIX'):
    n = node("ShaderNodeMix", data_type='RGBA', blend_type=mode); put(n.inputs[0], t)
    put(n.inputs[6], a if isinstance(a, bpy.types.NodeSocket) else (*a, 1)); put(n.inputs[7], c if isinstance(c, bpy.types.NodeSocket) else (*c, 1)); return n.outputs[2]
def scaled(v, s, rot=(0, 0, 0)):
    n = node("ShaderNodeMapping"); n.vector_type = 'TEXTURE' if False else 'POINT'; L(v, n.inputs[0]); n.inputs["Scale"].default_value = s; n.inputs["Rotation"].default_value = rot; return n.outputs[0]

pos = node("ShaderNodeTexCoord").outputs["Object"]
sep = node("ShaderNodeSeparateXYZ"); L(pos, sep.inputs[0]); X, Y, Z = sep.outputs
absx = M('ABSOLUTE', X)
tex = node("ShaderNodeTexImage"); tex.image = bpy.data.images.load(P + "Textures/Stalker_base_color.png")
hsv = node("ShaderNodeSeparateColor", mode='HSV'); L(tex.outputs[0], hsv.inputs[0])
rgb = node("ShaderNodeSeparateColor"); L(tex.outputs[0], rgb.inputs[0])
head_z = bone["Head"].z
inhead = M('MULTIPLY', ss(Z, head_z - .06, head_z - .02), ss(Y, .06, .0))      # frente do rosto (−Y)
teeth = M('MULTIPLY', ss(rgb.outputs[1], .05, .16), inhead)
red = M('MULTIPLY', ss(M('SUBTRACT', rgb.outputs[0], M('MULTIPLY', rgb.outputs[1], 1.6)), .015, .06), inhead)
mouth = M('MAXIMUM', teeth, red)
skin = M('SUBTRACT', 1.0, mouth)

# fibras ao longo dos membros: eixo vertical no corpo, eixo do braço nos braços
import math
sh, hd = bone["LeftArm"], bone["LeftHand"]
sgn = 1 if hd.x > 0 else -1
ang = math.atan2(abs(hd.x) - abs(sh.x), sh.z - hd.z)      # inclinação do braço em relação à vertical
sym = node("ShaderNodeCombineXYZ"); L(absx, sym.inputs[0]); L(Y, sym.inputs[1]); L(Z, sym.inputs[2])
rotv = node("ShaderNodeVectorRotate", rotation_type='Y_AXIS'); L(sym.outputs[0], rotv.inputs["Vector"]); rotv.inputs["Angle"].default_value = ang
inarm = ss(absx, abs(sh.x) - .01, abs(sh.x) + .07)
warp = noise(pos, 6.0, 3)
def along(sx, sz, det=4, dist=.6):
    v = noise(scaled(pos, (sx, sx, sz)), 1.0, det, .6, dist); a = noise(scaled(rotv.outputs[0], (sx, sx, sz)), 1.0, det, .6, dist)
    return lerp(v, a, inarm)
fib = ridge(along(70, 7))                     # feixes de músculo/tendão
fib2 = ridge(along(190, 16, 3, .3))           # estrias finas
wr = M('POWER', ridge(along(16, 75, 4, 1.4)), 5.0)   # rugas atravessadas (dobras de pele)
v1 = M('POWER', ridge(noise(pos, 7.5, 2, .45, 1.6)), 26.0)
v2 = M('POWER', ridge(noise(pos, 15.0, 2, .45, 1.8)), 22.0)
vmask = ss(noise(pos, 3.1, 2), .42, .62)
vein = M('MULTIPLY', M('MAXIMUM', v1, M('MULTIPLY', v2, .6)), vmask)
def voro(s):
    n = node("ShaderNodeTexVoronoi", feature='DISTANCE_TO_EDGE')
    dv = node("ShaderNodeVectorMath", operation='ADD'); L(pos, dv.inputs[0])
    nn = node("ShaderNodeTexNoise"); L(pos, nn.inputs["Vector"]); nn.inputs["Scale"].default_value = 40
    sc_ = node("ShaderNodeVectorMath", operation='SCALE'); L(nn.outputs[1], sc_.inputs[0]); sc_.inputs["Scale"].default_value = .012
    L(sc_.outputs[0], dv.inputs[1]); L(dv.outputs[0], n.inputs["Vector"]); n.inputs["Scale"].default_value = s; return n.outputs[0]
leather = ss(voro(120), .0, .22); leather2 = ss(voro(300), .0, .25)
lmask = lerp(.35, 1.0, ss(noise(pos, 5.0, 3), .4, .6))
pore = ss(noise(pos, 700, 2), .35, .6)
scarn = M('POWER', ridge(noise(scaled(pos, (9, 9, 4)), 1.0, 1, .4, .8)), 60.0)
scar = M('MULTIPLY', scarn, ss(noise(pos, 4.3, 1), .55, .63))

# relevo em metros (o modelo tem 1,8 m; no jogo fica 2,4×)
zone = ss(noise(pos, 4.6, 3), .42, .58)          # fibras e rugas se revezam (juntas viravam trama de tecido)
fib = M("MULTIPLY", fib, lerp(.25, 1.0, zone)); fib2 = M("MULTIPLY", fib2, zone); wr = M("MULTIPLY", wr, lerp(1.0, .1, zone))
H = M("MULTIPLY", fib, .0024)
for v, k in ((fib2, .0007), (wr, -.0018), (vein, .0022), (M('MULTIPLY', leather, lmask), .00045), (leather2, .00018), (pore, .00007), (scar, -.0022), (noise(pos, 28, 3), .0007)):
    H = M('ADD', H, M('MULTIPLY', v, k))
crack = M('POWER', ridge(noise(scaled(pos, (170, 170, 28)), 1.0, 3, .5, .3)), 9.0)       # riscos do esmalte
Ht = M('ADD', M('MULTIPLY', crack, -.00035), M('MULTIPLY', noise(scaled(pos, (120, 120, 40)), 1.0, 3), .0007))
H = lerp(H, Ht, mouth)
bump = node("ShaderNodeBump"); bump.inputs["Strength"].default_value = 1.0; bump.inputs["Distance"].default_value = 1.0; L(H, bump.inputs["Height"])

# AO: cavidade larga e fina
def ao(d, n=24):
    a = node("ShaderNodeAmbientOcclusion", samples=n); a.inputs["Distance"].default_value = d; return a.outputs[1]
aoW, aoF = ao(.14), ao(.018)
cav = M('SUBTRACT', 1.0, ss(aoF, .35, .95))

# cor (linear)
mot = noise(pos, 5.5, 6, .62, .5); mot2 = noise(pos, 17, 5, .65); fine = noise(pos, 95, 3)
col = mixc(ss(mot, .34, .66), (.0045, .0055, .0075), (.017, .0165, .018))                   # carvão ↔ cinza
col = mixc(M('MULTIPLY', ss(mot2, .52, .72), .65), col, (.024, .012, .016))             # hematoma
col = mixc(M('MULTIPLY', ss(noise(pos, 3.4, 4, .6), .54, .70), .55), col, (.034, .033, .028))  # palidez de cadáver
col = mixc(M('MULTIPLY', vein, .75), col, (.016, .004, .007))
col = mixc(M('MULTIPLY', M('SUBTRACT', 1.0, leather), .55), col, (.006, .006, .007))    # sulcos entre as placas
col = mixc(M('MULTIPLY', wr, .6), col, (.006, .005, .006))
col = mixc(M('MULTIPLY', scar, .8), col, (.045, .018, .017))
col = mixc(M('MULTIPLY', M('SUBTRACT', fine, .5), .5, True), col, (.035, .034, .032))
limb = M('MAXIMUM', ss(absx, abs(hd.x) - .10, abs(hd.x) + .02), ss(Z, .16, .03))        # mãos e pés mais negros (necrose)
col = mixc(M('MULTIPLY', limb, .7), col, (.007, .006, .007))
col = mixc(M('MULTIPLY', cav, .6), col, (.012, .005, .004))
stain = ss(noise(scaled(pos, (60, 60, 22)), 1.0, 4), .35, .7)
tcol = mixc(.35, tex.outputs[0], (.42, .35, .22))
tcol = mixc(M('MULTIPLY', stain, .55), tcol, (.20, .125, .050))
tcol = mixc(M('MULTIPLY', crack, .65), tcol, (.055, .030, .014))
tcol = mixc(M('MULTIPLY', M('SUBTRACT', 1.0, ss(aoF, .15, .75)), .85), tcol, (.030, .010, .006))
gum = mixc(ss(mot2, .4, .65), (.13, .012, .012), (.055, .008, .012))
tcol = mixc(red, tcol, gum)
col = mixc(mouth, col, tcol)

# rugosidade
wet = M('MULTIPLY', ss(noise(scaled(pos, (11, 11, 3.2)), 1.0, 4, .6, .8), .50, .66), 1.0)   # escorridos molhados
R = M("ADD", .50, M('MULTIPLY', M('SUBTRACT', mot2, .5), .35))
R = M('ADD', R, M('MULTIPLY', M('SUBTRACT', 1.0, leather), .10))
R = lerp(R, .27, M("MULTIPLY", wet, .8)); R = lerp(R, .22, M('MULTIPLY', cav, .5)); R = lerp(R, .30, vein)
Rt = M('ADD', .20, M('MULTIPLY', stain, .16))
R = lerp(R, Rt, mouth)

out = node("ShaderNodeOutputMaterial"); em = node("ShaderNodeEmission"); bs = node("ShaderNodeBsdfPrincipled")
L(col, bs.inputs["Base Color"]); L(R, bs.inputs["Roughness"]); L(bump.outputs[0], bs.inputs["Normal"])

def bake(kind, sock, res, samples):
    im = bpy.data.images.new("bk", res, res, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
    tn = node("ShaderNodeTexImage"); tn.image = im
    for n in nt.nodes: n.select = False
    tn.select = True; nt.nodes.active = tn
    sc.cycles.samples = samples
    if kind == 'NORMAL':
        L(bs.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    else:
        put(em.inputs[0], sock); L(em.outputs[0], out.inputs[0]); bpy.ops.object.bake(type='EMIT')
    a = np.empty(res * res * 4, np.float32); im.pixels.foreach_get(a); nt.nodes.remove(tn); bpy.data.images.remove(im)
    return a.reshape(res, res, 4)
def save(a, name, alpha=False):
    h, w = a.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :a.shape[2]] = a
    im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(px, 0, 1).ravel()); im.filepath_raw = f"{OUT}/{name}.png"; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)

c = bake('E', col, RES, 6)[..., :3]; save(srgb(c), "Stalker_BaseColorReal")
r = bake('E', R, 2048, 6)[..., 0]
ms = np.zeros((2048, 2048, 4), np.float32); ms[..., 3] = 1 - np.clip(r, .05, 1); save(ms, "Stalker_MSReal")
o = bake('E', aoW, 2048, 24)[..., 0]; o = np.clip(o / np.percentile(o[o > 0.01], 92), 0, 1) ** 1.2
save(np.repeat(o[..., None], 3, 2), "Stalker_Occlusion")
n = bake('NORMAL', None, RES, 4)[..., :3]; save(n, "Stalker_NormalReal")
nz = n[..., 2] * 2 - 1
print("COR media", c.reshape(-1, 3).mean(0), "liso", (1 - r).mean(), "AO", o.mean(), "nz p5/p50", np.percentile(nz, [5, 50]))

# conferência com as texturas ASSADAS (o que o Unity vê)
nt.nodes.clear()
def im(nm, nc=True):
    t = node("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{OUT}/{nm}.png")
    if nc: t.image.colorspace_settings.name = 'Non-Color'; t.image.alpha_mode = 'CHANNEL_PACKED'
    return t
bs = node("ShaderNodeBsdfPrincipled"); out = node("ShaderNodeOutputMaterial"); L(bs.outputs[0], out.inputs[0])
L(im("Stalker_BaseColorReal", False).outputs[0], bs.inputs[0]); L(M('SUBTRACT', 1.0, im("Stalker_MSReal").outputs[1]), bs.inputs["Roughness"])
nm = node("ShaderNodeNormalMap"); L(im("Stalker_NormalReal").outputs[0], nm.inputs[1]); L(nm.outputs[0], bs.inputs["Normal"])
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.25, .28, .33, 1)
ce = Vector((0, 0, .9))
for d, e in (((-1, -1.4, 1.2), 4), ((1.3, .8, .8), 3)):
    l = bpy.data.lights.new("l", 'AREA'); l.energy = e * 81; l.size = .9; lo = bpy.data.objects.new("l", l); sc.collection.objects.link(lo)
    lo.location = ce + Vector(d) * 1.44; lo.rotation_euler = (ce - lo.location).to_track_quat('-Z', 'Y').to_euler()
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
sc.cycles.samples = 32; sc.cycles.use_denoising = False; sc.render.resolution_x = 640; sc.render.resolution_y = 800
for i, (d, sz, tz) in enumerate((((0, -1, 0), 1.08, .9), ((0, 1, 0), 1.08, .9), ((-.8, -.6, 0), 1.08, .9), ((0, -1, 0), .32, 1.584), ((-.7, -.7, 0), .32, 1.584), ((0, -1, 0), .4, 1.152))):
    q = Vector((0, 0, tz)); cam.location = q + Vector(d).normalized() * 5; cam.rotation_euler = (q - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = 1.8 * sz
    sc.render.filepath = f"{OUT}/ver_{i}.png"; bpy.ops.render.render(write_still=True)
print("STALKER OK")
