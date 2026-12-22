# Animação nova do vizinho Rafael fechando a porta 303 (Ato 3), feita do zero em cima da porta da cena.
# Referencial da porta FECHADA no Unity (x para dentro do apartamento, z ao longo da folha, origem na dobradiça,
# alturas a partir do chão onde ele pisa). A animação é gravada no referencial do personagem (raiz na origem,
# olhando -Y, esquerda = +X), como um clipe Mixamo.
#
# Roteiro: a esquerda pega a BORDA da porta aberta (95°) e puxa; a folha cruza na frente dele; a direita assume a
# borda pelo lado de dentro (dedos abraçando a borda, visíveis do corredor) e ele leva a porta encarando a Clear pela
# fresta; perto do fim tira os dedos, espalma a face interna e dá o empurrão final (clique).
import bpy, sys, math, json, os
import numpy as np
from mathutils import Vector, Matrix, Quaternion

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
RENDER = "render" in args[2:]
# pegada da mão esquerda: "wrap" (2026-12-21, atual) abraça a borda por trás com a mão neutra;
# "hook" (rejeitada: torcia o braço) era a palma na face do corredor com os dedos apontando para trás
GRIP = "hook" if "hook" in args[2:] else "wrap"
os.makedirs(OUT, exist_ok=True)
FPS = 30

# ---------------- cena (medidas do Unity) ----------------
P0 = (1.15, 0.30)                         # NeighborSpawn no ref. fechado
F0 = (-0.972, 0.234)                      # para onde ele olha no começo
R0 = (F0[1], -F0[0])                      # direita dele
W = 0.974                                 # largura da folha
HALF = 0.036                              # meia espessura da folha
LEAF_Z = (-0.040, 1.991)                  # base/topo da folha acima do chão real (y 5,31)
LEVER = (0.852, 0.905, 0.061)             # maçaneta: ao longo, altura, afastamento da linha média
CLEAR_EYE = (-0.59, 0.616, 1.42)

def toB(ux, uz, h=0.0):
    rx, rz = ux - P0[0], uz - P0[1]
    fwd = rx * F0[0] + rz * F0[1]; right = rx * R0[0] + rz * R0[1]
    return Vector((-right, -fwd, h))
def dirB(dx, dz, dh=0.0):
    fwd = dx * F0[0] + dz * F0[1]; right = dx * R0[0] + dz * R0[1]
    return Vector((-right, -fwd, dh))
def leaf_d(th): t = math.radians(th); return (math.sin(t), math.cos(t))      # dobradiça → borda
def leaf_n(th): t = math.radians(th); return (math.cos(t), -math.sin(t))     # face de dentro do apartamento
UP = Vector((0, 0, 1))

# ---------------- interpolação ----------------
def pchip(keys):
    """Cúbica monótona (Fritsch–Carlson) que começa e termina parada."""
    T = [k[0] for k in keys]; Y = [k[1] for k in keys]; n = len(T)
    h = [T[i + 1] - T[i] for i in range(n - 1)]
    dl = [(Y[i + 1] - Y[i]) / h[i] for i in range(n - 1)]
    m = [0.0] * n
    for i in range(1, n - 1):
        if dl[i - 1] * dl[i] > 0:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / dl[i - 1] + w2 / dl[i])
    def f(t):
        if t <= T[0]: return Y[0]
        if t >= T[-1]: return Y[-1]
        i = max(j for j in range(n - 1) if T[j] <= t)
        s = (t - T[i]) / h[i]
        h00, h10, h01, h11 = 2*s**3 - 3*s**2 + 1, s**3 - 2*s**2 + s, -2*s**3 + 3*s**2, s**3 - s**2
        return h00 * Y[i] + h10 * h[i] * m[i] + h01 * Y[i + 1] + h11 * h[i] * m[i + 1]
    return f
def smooth(a, b, x):
    u = min(1.0, max(0.0, (x - a) / (b - a))); return u * u * (3 - 2 * u)
def win(t, a, b, c, d):          # sobe a→b, fica 1, desce c→d
    return smooth(a, b, t) * (1.0 - smooth(c, d, t))

# ---------------- coreografia (s) ----------------
T_END = 3.3
T_RELEASE, T_CLICK = 2.12, 2.42
_door_pull = pchip([(0, 95), (0.45, 95), (0.9, 88), (1.3, 75), (1.7, 59), (2.05, 40), (2.30, 20), (2.40, 12.5), (2.6, 4)])
_v0 = (_door_pull(T_RELEASE - 1 / 240) - _door_pull(T_RELEASE)) * 240          # °/s no instante em que ele solta
_th0 = _door_pull(T_RELEASE); _dt = T_CLICK - T_RELEASE
_acc = 2 * (_th0 - _v0 * _dt) / (_dt * _dt)                                  # embalo até bater no batente em T_CLICK
def door_angle(t):
    if t < T_RELEASE: return _door_pull(t)
    u = min(t, T_CLICK) - T_RELEASE
    return max(0.0, _th0 - _v0 * u - 0.5 * _acc * u * u)
# ele contorna o arco da folha por fora (raio > largura), do lado da dobradiça para o da fechadura
BODYP = [(0.0, 75.4, 1.190), (0.5, 76.5, 1.185), (0.9, 71.5, 1.20), (1.3, 60, 1.23), (1.7, 44, 1.24), (2.05, 30, 1.26),
         (2.35, 23, 1.29), (2.6, 21.5, 1.30), (T_END, 21.5, 1.30)]
_ba = pchip([(t, a) for t, a, r in BODYP]); _br = pchip([(t, r) for t, a, r in BODYP])
def body_u(t): a = math.radians(_ba(t)); r = _br(t); return (r * math.sin(a), r * math.cos(a))
yaw = pchip([(0, 0), (0.5, 4), (0.9, 10), (1.3, 19), (1.7, 27), (2.05, 33), (2.35, 37), (2.6, 39), (T_END, 39)])   # + = à esquerda
twist = pchip([(0, 0), (0.45, 14), (1.0, 10), (2.0, 6), (2.4, 10), (2.75, 0), (T_END, 0)])
lean = pchip([(0, 0), (0.45, 6), (1.0, 3), (2.2, 6), (2.42, 9), (2.8, 2), (T_END, 2)])
bend = pchip([(0, 0), (0.45, 8), (1.0, 6), (1.8, 5), (2.4, 4), (2.8, 0), (T_END, 0)])   # + = tronco inclinado para a esquerda (para a porta)
STEPS = [("L", 0.62, 0.92, 1.25), ("R", 0.92, 1.25, 1.55), ("L", 1.28, 1.62, 1.95), ("R", 1.62, 1.97, 2.30), ("L", 2.02, 2.38, T_END)]
GRIP_H = 1.10 if GRIP == "hook" else 1.04
EXT = (-18, -22, -12)   # extensão do indicador (e dos dedos que ele leva) durante a pegada
FTILT = 50          # dedos da pegada "wrap" inclinados para baixo (graus abaixo da horizontal): braço solto, punho quase reto
T_GRIP0, T_AROUND, T_GRIP1 = 0.10, 0.30, 0.48       # pegada: sai do repouso, contorna a quina, deita na face de fora

# ---------------- importa o vizinho ----------------
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC, automatic_bone_orientation=False)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
body_mesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]
scn = bpy.context.scene
scn.render.fps = FPS
scn.frame_set(1); bpy.context.view_layer.update()
PB = arm.pose.bones
def B(n): return PB["mixamorig:" + n]
MW = arm.matrix_world.copy(); MWi = MW.inverted()
def wmat(pb): return MW @ pb.matrix
def wrot(pb): return (MW @ pb.matrix).to_3x3().normalized()
def whead(pb): return MW @ pb.head
def wtail(pb): return MW @ pb.tail
idle_basis = {pb.name: pb.matrix_basis.copy() for pb in PB}
IDLE = {n: (whead(B(n)).copy(), wrot(B(n)).to_quaternion()) for n in
        ["Hips", "LeftHand", "RightHand", "LeftFoot", "RightFoot", "LeftArm", "RightArm", "Head", "LeftForeArm", "RightForeArm", "LeftLeg", "RightLeg"]}
head_fwd_local = wrot(B("Head")).inverted() @ Vector((0, -1, 0))
def amq(n): return B(n).matrix.to_quaternion()
REL0 = {"w": amq("LeftForeArm").inverted() @ amq("LeftHand"), "e": amq("LeftArm").inverted() @ amq("LeftForeArm")}
neck_fwd_local = wrot(B("Neck")).inverted() @ Vector((0, -1, 0))
print("IDLE pulso E %s D %s | ombro E %s | quadril %s" % tuple(str(tuple(round(c, 3) for c in IDLE[k][0])) for k in ["LeftHand", "RightHand", "LeftArm", "Hips"]))
arm.animation_data.action = None
for pb in PB:
    pb.rotation_mode = 'QUATERNION'; pb.matrix_basis = idle_basis[pb.name]
bpy.context.view_layer.update()

def rest_rot(name): return (MW.to_3x3().normalized() @ arm.data.bones["mixamorig:" + name].matrix_local.to_3x3()).normalized()
PALM = {"L": rest_rot("LeftHand").inverted() @ Vector((0, 0, -1)), "R": rest_rot("RightHand").inverted() @ Vector((0, 0, -1))}
def hand_rot(side, palm_w, finger_w):
    """Orientação de mundo do osso da mão: eixo Y local (dedos) → finger_w, palma → palm_w."""
    f = finger_w.normalized(); p = (palm_w - f * palm_w.dot(f)).normalized()
    pl = PALM[side]; yl = Vector((0, 1, 0)); pl = (pl - yl * pl.dot(yl)).normalized()
    A = Matrix((yl, pl, yl.cross(pl))).transposed(); Bm = Matrix((f, p, f.cross(p))).transposed()
    return (Bm @ A.transposed()).to_quaternion()
def wrist_for(palm_surface, palm_w, finger_w):
    f = finger_w.normalized(); p = (palm_w - f * palm_w.dot(f)).normalized()
    return palm_surface - f * 0.045 - p * 0.025

# sinal da curvatura dos dedos: o que leva a ponta do indicador para o lado da palma
CURL_SIGN = {}
for s, pre in [("L", "Left"), ("R", "Right")]:
    hq = wrot(B(pre + "Hand")); pw = hq @ PALM[s]
    tip0 = whead(B(pre + "HandIndex4")).copy()
    pb = B(pre + "HandIndex1"); keep = pb.rotation_quaternion.copy()
    pb.rotation_quaternion = keep @ Quaternion((1, 0, 0), math.radians(30)); bpy.context.view_layer.update()
    CURL_SIGN[s] = 1.0 if (whead(B(pre + "HandIndex4")) - tip0).dot(pw) > 0 else -1.0
    pb.rotation_quaternion = keep; bpy.context.view_layer.update()
print("CURL", CURL_SIGN)
# polegar esquerdo: eixo/sinal do Thumb1 que AFASTA a ponta do lado da palma (na pegada "wrap" a palma encosta na folha)
_hq = wrot(B("LeftHand")); _pw = _hq @ PALM["L"]
_tipb = "LeftHandThumb4" if "mixamorig:LeftHandThumb4" in PB else "LeftHandThumb3"
_tip0 = whead(B(_tipb)).copy(); _pb = B("LeftHandThumb1"); _keep = _pb.rotation_quaternion.copy(); _best = None
for _ax in [(1, 0, 0), (0, 1, 0), (0, 0, 1)]:
    for _sg in (1, -1):
        _pb.rotation_quaternion = _keep @ Quaternion(_ax, math.radians(15 * _sg)); bpy.context.view_layer.update()
        _away = -(whead(B(_tipb)) - _tip0).dot(_pw)
        if _best is None or _away > _best[0]: _best = (_away, _ax, _sg)
_pb.rotation_quaternion = _keep; bpy.context.view_layer.update()
THUMB_AX, THUMB_SG = Vector(_best[1]), _best[2]
THUMB_AWAY = 30
print("POLEGAR eixo", tuple(THUMB_AX), "sinal", THUMB_SG, "afasta %.1f cm a cada 15°" % (_best[0] * 100))

# ---------------- porta (folha, maçanetas), paredes ----------------
def box(name, size, loc, parent=None, rot_z=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object; o.name = name; o.scale = size; o.rotation_euler = (0, 0, rot_z)
    if parent: o.parent = parent
    return o
pivot = bpy.data.objects.new("DoorPivot", None); scn.collection.objects.link(pivot)
pivot.location = toB(0, 0)
def set_door(th):
    d = dirB(*leaf_d(th)); pivot.rotation_euler = (0, 0, math.atan2(d.y, d.x))
set_door(0); bpy.context.view_layer.update()
loc_y = pivot.matrix_world.to_3x3() @ Vector((0, 1, 0))
NSIGN = 1.0 if loc_y.dot(dirB(*leaf_n(0))) > 0 else -1.0       # eixo Y local do pivô = +n ou -n
leaf = box("Leaf", (W, 2 * HALF, LEAF_Z[1] - LEAF_Z[0]), (W / 2, 0, (LEAF_Z[0] + LEAF_Z[1]) / 2), pivot)
for side in (1, -1):
    box("Lever", (0.13, 0.025, 0.025), (LEVER[0] - 0.05, side * NSIGN * LEVER[2], LEVER[1]), pivot)
ang_wall = math.atan2(dirB(0, 1).y, dirB(0, 1).x)
# paredes reais (sonda NeighborSpaceProbe): corredor em x ±0,07 com vão z −0,05..1,05; parede interna em x 1,62..1,80
WALLS = [(-0.07, 0.07, -1.8, -0.05), (-0.07, 0.07, 1.05, 3.0), (1.62, 1.80, -1.8, 3.0)]
for x0, x1, z0, z1 in WALLS:
    box("Wall", (z1 - z0, x1 - x0, 2.6), toB((x0 + x1) / 2, (z0 + z1) / 2, 1.3), rot_z=ang_wall)
box("Floor", (8, 8, 0.02), (0, 0, -0.01))

# ---------------- IK ----------------
def empty(n):
    e = bpy.data.objects.new(n, None); scn.collection.objects.link(e); e.rotation_mode = 'QUATERNION'; return e
tg = {k: empty(k) for k in ["HandL", "HandR", "FootL", "FootR", "PoleL", "PoleR", "KneeL", "KneeR"]}
def ik(bone, target, pole):
    c = B(bone).constraints.new('IK'); c.target = tg[target]; c.pole_target = tg[pole]; c.chain_count = 2
    c.use_tail = True; c.use_stretch = False; return c
def copyrot(bone, target):
    c = B(bone).constraints.new('COPY_ROTATION'); c.target = tg[target]; c.target_space = 'WORLD'; c.owner_space = 'WORLD'; return c
IK = {"L": ik("LeftForeArm", "HandL", "PoleL"), "R": ik("RightForeArm", "HandR", "PoleR"),
      "FL": ik("LeftLeg", "FootL", "KneeL"), "FR": ik("RightLeg", "FootR", "KneeR")}
for b, t in [("LeftHand", "HandL"), ("RightHand", "HandR"), ("LeftFoot", "FootL"), ("RightFoot", "FootR")]: copyrot(b, t)

def facing(t): return Matrix.Rotation(math.radians(yaw(t)), 3, 'Z') @ Vector((0, -1, 0))
def leftdir(t): return Matrix.Rotation(math.radians(yaw(t)), 3, 'Z') @ Vector((1, 0, 0))
def arm_pole(side, t):
    sh = whead(B("LeftArm" if side == "L" else "RightArm"))
    lat = leftdir(t) * (1 if side == "L" else -1)
    return sh + lat * 0.30 - facing(t) * 0.25 - UP * 0.45
def knee_pole(foot, t): return foot + facing(t) * 0.6 + UP * 0.45

# calibra o ângulo do polo: devolve cotovelo/joelho do idle com os alvos no lugar do idle
for k, n in [("HandL", "LeftHand"), ("HandR", "RightHand"), ("FootL", "LeftFoot"), ("FootR", "RightFoot")]:
    tg[k].location = IDLE[n][0]; tg[k].rotation_quaternion = IDLE[n][1]
tg["PoleL"].location = arm_pole("L", 0); tg["PoleR"].location = arm_pole("R", 0)
tg["KneeL"].location = knee_pole(IDLE["LeftFoot"][0], 0); tg["KneeR"].location = knee_pole(IDLE["RightFoot"][0], 0)
for key, joint in [("L", "LeftForeArm"), ("R", "RightForeArm"), ("FL", "LeftLeg"), ("FR", "RightLeg")]:
    best = None
    for a in range(-180, 181, 3):
        IK[key].pole_angle = math.radians(a); bpy.context.view_layer.update()
        err = (whead(B(joint)) - IDLE[joint][0]).length
        if best is None or err < best[1]: best = (a, err)
    IK[key].pole_angle = math.radians(best[0])
    print("POLO", key, best[0], "erro %.1f cm" % (best[1] * 100))

# ---------------- contatos com a porta ----------------
def grip_edge(side, th, h):
    """Mão abraçando a BORDA: palma contra o topo da folha, dedos dando a volta."""
    d, n = dirB(*leaf_d(th)), dirB(*leaf_n(th))
    f = n if side == "L" else -n                 # esquerda vem do lado do corredor, direita do lado de dentro
    p = -d
    surf = toB(*[v * (W + 0.008) for v in leaf_d(th)], h)
    return wrist_for(surf, p, f), hand_rot(side, p, f)
def hook_edge(th, h):
    """Mão esquerda em gancho: palma na face do corredor (-n) perto da borda, dedos dando a volta na quina."""
    d, n = dirB(*leaf_d(th)), dirB(*leaf_n(th))
    p, f = n, d
    c = toB(*[v * (W - 0.035) for v in leaf_d(th)], h) - n * (HALF + 0.004)
    return wrist_for(c, p, f), hand_rot("L", p, f)
def wrap_edge(th, h):
    """Mão esquerda abraçando a borda por trás: palma e dedos na face de FORA (+n, a que se afasta dele), dedos
    apontando para a dobradiça, a base da mão dando a volta na quina. É a mão neutra (palma para dentro, polegar
    para cima, como num aperto de mão): o antebraço não gira. Puxa a folha na direção dele (−n)."""
    d, n = dirB(*leaf_d(th)), dirB(*leaf_n(th))
    p, f = -n, (-d * math.cos(math.radians(FTILT)) - UP * math.sin(math.radians(FTILT))).normalized()
    c = toB(*[v * (W - 0.035) for v in leaf_d(th)], h) + n * (HALF + 0.004)
    return wrist_for(c, p, f), hand_rot("L", p, f)
def push_face(th, s, h):
    """Direita espalmada na face de dentro (+n), dedos para cima puxando para a borda."""
    d, n = dirB(*leaf_d(th)), dirB(*leaf_n(th))
    c = toB(*[v * s for v in leaf_d(th)], h) + n * HALF
    f = UP + d * 0.35; p = -n
    return wrist_for(c, p, f), hand_rot("R", p, f)
def blend(a, b, w): return (a[0].lerp(b[0], w), a[1].slerp(b[1], w))

# ---------------- pés ----------------
foot0 = {s: IDLE[("Left" if s == "L" else "Right") + "Foot"] for s in "LR"}
def body_root(t): u = body_u(t); return toB(u[0], u[1])
def foot_state(side, t):
    rel = foot0[side][0] - IDLE["Hips"][0]; rel.z = 0
    pos, q = foot0[side][0].copy(), foot0[side][1].copy()
    for s, t0, t1, aim in STEPS:
        if s != side: continue
        R = Matrix.Rotation(math.radians(yaw(aim)), 3, 'Z')
        dest = body_root(aim) + IDLE["Hips"][0] * Vector((1, 1, 0)) + R @ rel
        dest.z = foot0[side][0].z
        qd = Quaternion((0, 0, 1), math.radians(yaw(aim))) @ foot0[side][1]
        if t >= t1: pos, q = dest, qd; continue
        if t > t0:
            u = smooth(t0, t1, t)
            pos = pos.lerp(dest, u); pos.z += 0.07 * math.sin(math.pi * (t - t0) / (t1 - t0))
            q = q.slerp(qd, u)
        break
    return pos, q

# ---------------- quadro a quadro ----------------
N = int(round(T_END * FPS)) + 1
door_curve = []; ik_err = []
ALLC = [c for pb in PB for c in pb.constraints]
for f in range(1, N + 1):
    t = (f - 1) / FPS
    scn.frame_set(f)
    th = door_angle(t); set_door(th); door_curve.append(round(th, 3))
    for c in ALLC: c.mute = True                      # pose FK (sem IK) para ler a mão "de descanso" do quadro
    for pb in PB: pb.matrix_basis = idle_basis[pb.name]
    bpy.context.view_layer.update()
    # bacia: contorna o arco, gira para encarar a Clear, abaixa um pouco nos passos
    off = body_root(t) - toB(*P0)
    stepping = smooth(0.85, 1.0, t) * (1 - smooth(2.3, 2.6, t))
    off.z += -0.012 * smooth(0.2, 0.5, t) - 0.014 * stepping * (0.5 - 0.5 * math.cos(2 * math.pi * (t - 0.85) / 0.4)) - 0.012 * win(t, 2.25, 2.42, 2.55, 2.9)
    hp = IDLE["Hips"][0]
    Mh = Matrix.Translation(hp + off) @ Matrix.Rotation(math.radians(yaw(t)), 4, 'Z') @ Matrix.Translation(-hp) @ (MW @ B("Hips").matrix)
    B("Hips").matrix = MWi @ Mh
    bpy.context.view_layer.update()
    for n, share in [("Spine", 0.3), ("Spine1", 0.35), ("Spine2", 0.35)]:
        pb = B(n); M = wmat(pb); hd = M.translation.copy()
        R = (Matrix.Rotation(math.radians(twist(t) * share), 4, 'Z') @
             Matrix.Rotation(math.radians(lean(t) * share), 4, leftdir(t)) @
             Matrix.Rotation(math.radians(-bend(t) * share), 4, facing(t)))
        pb.matrix = MWi @ (Matrix.Translation(hd) @ R @ Matrix.Translation(-hd) @ M)
        bpy.context.view_layer.update()
    # olhar: espia a borda quando pega a porta e depois encara a Clear até a porta bater
    edge_pt = toB(*[v * W for v in leaf_d(th)], GRIP_H)
    clear_pt = toB(*CLEAR_EYE)
    look = clear_pt.lerp(edge_pt, 0.6 * win(t, 0.05, 0.30, 0.45, 0.80))
    for n, loc_fwd, share in [("Neck", neck_fwd_local, 0.4), ("Head", head_fwd_local, 0.9)]:
        pb = B(n); M = wmat(pb); hd = M.translation.copy()
        cur = (wrot(pb) @ loc_fwd).normalized(); want = (look - whead(B("Head"))).normalized()
        q = Quaternion().slerp(cur.rotation_difference(want), share)
        pb.matrix = MWi @ (Matrix.Translation(hd) @ q.to_matrix().to_4x4() @ Matrix.Translation(-hd) @ M)
        bpy.context.view_layer.update()
    idleL = (whead(B("LeftHand")).copy(), wrot(B("LeftHand")).to_quaternion())
    idleR = (whead(B("RightHand")).copy(), wrot(B("RightHand")).to_quaternion())
    for c in ALLC: c.mute = False
    if GRIP == "hook":
        # (rejeitada) mão esquerda em gancho: palma na face do corredor, dedos para trás — torcia o antebraço ~180°
        t_follow = min(t, T_RELEASE + 0.10)
        gL = hook_edge(door_angle(t_follow), GRIP_H)
        if t > T_RELEASE:
            th_f = door_angle(t_follow)
            gL = (gL[0] + dirB(*leaf_d(th_f)) * 0.08 * smooth(T_RELEASE, T_RELEASE + 0.09, t) - dirB(*leaf_n(th_f)) * 0.04 * smooth(T_RELEASE + 0.05, T_RELEASE + 0.25, t), gL[1])
        wL = win(t, 0.10, 0.48, T_RELEASE + 0.12, T_RELEASE + 0.55)
        approachL = -dirB(*leaf_n(th)) * 0.07 * math.sin(math.pi * min(1.0, smooth(0.10, 0.48, t))) if t < 0.48 else Vector()
        L = blend(idleL, gL, wL); L = (L[0] + approachL, L[1])
        poleL = arm_pole("L", t).lerp(whead(B("LeftArm")) - UP * 0.50 - dirB(*leaf_n(th)) * 0.35 - facing(t) * 0.10, wL)
        wcurl = win(t, 0.40, 0.55, T_RELEASE - 0.02, T_RELEASE + 0.06)
        curl = [(1, 30 * wcurl), (2, 30 * wcurl), (3, 8 * wcurl)]
    else:
        # mão esquerda abraça a borda POR TRÁS (palma e dedos na face de fora, mão neutra) e puxa a folha para ele
        thg = door_angle(min(t, T_RELEASE))
        dG, nG = dirB(*leaf_d(thg)), dirB(*leaf_n(thg))
        grip = wrap_edge(thg, GRIP_H)
        def leafpt(dd, nn, hh): return toB(*[v * dd for v in leaf_d(thg)], hh) + nG * nn     # (ao longo, para fora, altura)
        P1 = leafpt(W + 0.06, 0.075, 1.07)
        Rmid = hand_rot("L", -nG, -UP * 0.94 - dG * 0.34)      # palma já virada para a face de fora, dedos para baixo
        if t < T_GRIP0:
            L = idleL
        elif t < T_AROUND:      # 1) a mão vai para fora e um pouco para trás, contornando a quina com os dedos ainda para baixo
            u = smooth(T_GRIP0, T_AROUND, t); C = leafpt(W + 0.13, -0.05, 1.05)
            L = ((1 - u) ** 2 * idleL[0] + 2 * (1 - u) * u * C + u * u * P1, idleL[1].slerp(Rmid, u))
        elif t < T_GRIP1:       # 2) deita palma e dedos na face de fora, escorregando até a borda
            u = smooth(T_AROUND, T_GRIP1, t)
            L = (P1.lerp(grip[0], u), Rmid.slerp(grip[1], u))     # gira só em torno da normal da folha: os dedos varrem rente à face
        elif t <= T_RELEASE:
            L = grip
        else:                   # solta: os dedos saem para trás pela face de fora (a folha segue embalada) e o braço volta
            back = grip[0] + dG * 0.10 * smooth(T_RELEASE, T_RELEASE + 0.14, t)
            u = smooth(T_RELEASE + 0.10, T_RELEASE + 0.55, t)
            L = (back.lerp(idleL[0], u), grip[1].slerp(idleL[1], u))
        wL = win(t, T_GRIP0, T_GRIP1, T_RELEASE + 0.12, T_RELEASE + 0.55)
        poleL = arm_pole("L", t)
        wx = win(t, T_GRIP0 + 0.04, T_AROUND, T_RELEASE, T_RELEASE + 0.12)   # dedos retos (já no ar, antes de encostar), deitados na face
        curl = [(1, EXT[0] * wx), (2, EXT[1] * wx), (3, EXT[2] * wx)]
        pbt = B("LeftHandThumb1"); pbt.rotation_quaternion = idle_basis[pbt.name].to_quaternion() @ Quaternion(THUMB_AX, math.radians(THUMB_SG * THUMB_AWAY * wx))
    tg["HandL"].location = L[0]; tg["HandL"].rotation_quaternion = L[1]
    tg["HandR"].location = idleR[0]; tg["HandR"].rotation_quaternion = idleR[1]
    tg["PoleL"].location = poleL; tg["PoleR"].location = arm_pole("R", t)
    for j, amt in curl:
        pb = B("LeftHandIndex%d" % j)
        pb.rotation_quaternion = idle_basis[pb.name].to_quaternion() @ Quaternion((1, 0, 0), math.radians(CURL_SIGN["L"] * amt))
    for s, k, kk in [("L", "FootL", "KneeL"), ("R", "FootR", "KneeR")]:
        p, q = foot_state(s, t); tg[k].location = p; tg[k].rotation_quaternion = q
        tg[kk].location = knee_pole(p, t)
    bpy.context.view_layer.update()
    ik_err.append((t, wL, (wtail(B("LeftForeArm")) - tg["HandL"].location).length * 100, (whead(B("LeftArm")) - tg["HandL"].location).length * 100))
    for e in tg.values():
        e.keyframe_insert("location"); e.keyframe_insert("rotation_quaternion")
    for pb in PB:
        pb.keyframe_insert("rotation_quaternion"); pb.keyframe_insert("location")
    pivot.keyframe_insert("rotation_euler")

# ---------------- assa ----------------
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
bpy.ops.nla.bake(frame_start=1, frame_end=N, only_selected=True, visual_keying=True, clear_constraints=True,
                 use_current_action=True, bake_types={'POSE'})
bpy.ops.object.mode_set(mode='OBJECT')
act = arm.animation_data.action; act.name = "CloseDoor"
scn.frame_start, scn.frame_end = 1, N

# ---------------- checagem: malha contra a folha ----------------
vg = {g.index: g.name for g in body_mesh.vertex_groups}
nv = len(body_mesh.data.vertices)
dom = np.full(nv, -1); domw = np.zeros(nv)
for v in body_mesh.data.vertices:
    for g in v.groups:
        if g.weight > domw[v.index]: domw[v.index] = g.weight; dom[v.index] = g.group
names = np.array([vg.get(i, "") for i in dom])
is_hand = np.array(["Hand" in s for s in names])
is_L = np.array([s.startswith("mixamorig:LeftHand") for s in names]); is_R = np.array([s.startswith("mixamorig:RightHand") for s in names])
report = []; expect = []; twd = []
def tw_sw(q):
    """Decompõe q (local do osso) em torção em torno do eixo Y (o do osso) e o resto (dobra), em graus."""
    q = q.normalized()
    if q.w < 0: q = Quaternion((-q.w, -q.x, -q.y, -q.z))
    tw = 2 * math.atan2(q.y, q.w); qt = Quaternion((math.cos(tw / 2), 0, math.sin(tw / 2), 0))
    return (math.degrees(tw) + 180) % 360 - 180, math.degrees((q @ qt.inverted()).angle)
def toU(v): return [round(P0[0] - v.x * R0[0] - v.y * F0[0], 4), round(v.z, 4), round(P0[1] - v.x * R0[1] - v.y * F0[1], 4)]
lever_gaps = []
for f in range(1, N + 1):
    t = (f - 1) / FPS
    scn.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    expect.append({"t": round(t, 4), "wristL": toU(whead(B("LeftHand"))), "hips": toU(whead(B("Hips"))), "head": toU(whead(B("Head"))), "grip": round(win(t, 0.30, 0.48, T_RELEASE, T_RELEASE + 0.04) if GRIP == "hook" else win(t, T_AROUND, T_GRIP1, T_RELEASE, T_RELEASE + 0.04), 4)})
    tw_w, sw_w = tw_sw(REL0["w"].inverted() @ (amq("LeftForeArm").inverted() @ amq("LeftHand")))
    tw_e, sw_e = tw_sw(REL0["e"].inverted() @ (amq("LeftArm").inverted() @ amq("LeftForeArm")))
    sh, el, wr = whead(B("LeftArm")), whead(B("LeftForeArm")), whead(B("LeftHand"))
    ax = (wr - sh).normalized(); eo = (el - sh) - ax * (el - sh).dot(ax); eo = eo.normalized() if eo.length > 1e-4 else Vector()
    twd.append((t, tw_e + tw_w, tw_e, tw_w, sw_w, sw_e, eo.dot(-facing(t)), eo.dot(leftdir(t)), eo.dot(-UP)))
    ev = body_mesh.evaluated_get(dg); me = ev.to_mesh()
    co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3); ev.to_mesh_clear()
    Mw = np.array(body_mesh.matrix_world); co = co @ Mw[:3, :3].T + Mw[:3, 3]
    Ml = np.array(pivot.matrix_world.inverted()); lc = co @ Ml[:3, :3].T + Ml[:3, 3]
    x, y, z = lc[:, 0], lc[:, 1], lc[:, 2]
    dx = np.maximum(np.maximum(-x, x - W), 0); dy = np.maximum(np.abs(y) - HALF, 0); dz = np.maximum(np.maximum(LEAF_Z[0] - z, z - LEAF_Z[1]), 0)
    outside = np.sqrt(dx * dx + dy * dy + dz * dz)
    inside = (outside == 0)
    depth = np.where(inside, np.minimum(np.minimum(x, W - x), HALF - np.abs(y)), 0)
    sd = np.where(inside, -depth, outside)
    body_pen = depth[~is_hand].max() if (~is_hand).any() else 0
    worst = names[~is_hand][np.argmax(depth[~is_hand])] if body_pen > 0 else "-"
    hand_pen = depth[is_hand].max(); hand_worst = names[is_hand][np.argmax(depth[is_hand])].replace("mixamorig:", "") if hand_pen > 0 else "-"
    # maçaneta (as duas faces): folga mínima da mão esquerda; negativo = mão dentro da maçaneta
    lx0, lx1 = LEVER[0] - 0.05 - 0.065, LEVER[0] - 0.05 + 0.065; ly0, ly1 = LEVER[2] - 0.0125, LEVER[2] + 0.0125; lz0, lz1 = LEVER[1] - 0.0125, LEVER[1] + 0.0125
    ay = np.abs(y[is_L]); xl, zl = x[is_L], z[is_L]
    ddx = np.maximum(np.maximum(lx0 - xl, xl - lx1), 0); ddy = np.maximum(np.maximum(ly0 - ay, ay - ly1), 0); ddz = np.maximum(np.maximum(lz0 - zl, zl - lz1), 0)
    lo = np.sqrt(ddx * ddx + ddy * ddy + ddz * ddz)
    li = np.minimum(np.minimum(np.minimum(xl - lx0, lx1 - xl), np.minimum(ay - ly0, ly1 - ay)), np.minimum(zl - lz0, lz1 - zl))
    lever_gap = float(np.where(lo > 0, lo, -np.maximum(li, 0)).min()) if is_L.any() else 1.0
    lever_gaps.append((t, lever_gap))
    # paredes (no referencial do Unity)
    ux = P0[0] - co[:, 0] * R0[0] - co[:, 1] * F0[0]; uz = P0[1] - co[:, 0] * R0[1] - co[:, 1] * F0[1]
    wall_pen = 0.0
    for x0, x1, z0, z1 in WALLS:
        m = (ux > x0) & (ux < x1) & (uz > z0) & (uz < z1) & (co[:, 2] < 2.5)
        if m.any():
            dd = np.minimum(np.minimum(ux[m] - x0, x1 - ux[m]), np.minimum(uz[m] - z0, z1 - uz[m]))
            wall_pen = max(wall_pen, float(dd.max()))
    ie = [e for e in ik_err if abs(e[0] - t) < 1e-6]
    report.append((t, door_curve[f - 1], body_pen * 100, worst, hand_pen * 100, sd[is_L].min() * 100, sd[is_R].min() * 100,
                   int((depth[~is_hand] > 0.01).sum()), wall_pen * 100, ie[0][2] * ie[0][1] if ie else 0.0, hand_worst, ie[0][3] if ie else 0.0))
for r in [r for i, r in enumerate(report) if i % 3 == 0 or r[2] > 1.0]:
    print("Q t %.2f porta %5.1f | corpo na folha %4.1f cm (%s, %d vért >1cm) | mão na folha %4.1f (%s) | dist mão E %5.1f D %5.1f | parede %4.1f | erro IK E %4.1f cm | ombro-alvo %4.1f" %
          (r[0], r[1], r[2], r[3].replace("mixamorig:", ""), r[7], r[4], r[10], r[5], r[6], r[8], r[9], r[11]))
print("RESUMO pior corpo %.1f cm, pior mão %.1f cm, quadros com corpo >1cm: %d de %d, pior parede %.1f cm, pior erro IK %.1f cm" %
      (max(r[2] for r in report), max(r[4] for r in report), sum(1 for r in report if r[2] > 1.0), N,
       max(r[8] for r in report), max(r[9] for r in report)))
for i, r in enumerate(twd):
    if i % 3 == 0: print("TORÇÃO t %.2f | pronação %+5.0f (cotovelo %+5.0f, punho %+5.0f) | punho dobra %4.0f | cotovelo dobra %4.0f | cotovelo aponta atrás %+.2f fora %+.2f baixo %+.2f" % r)
dpr = [abs(twd[i + 1][1] - twd[i][1]) for i in range(len(twd) - 1)]
lg = min(lever_gaps, key=lambda e: e[1]); print("RESUMO MAÇANETA folga mínima da mão esquerda %.1f cm (t %.2f)%s" % (lg[1] * 100, lg[0], " — ENCOSTA" if lg[1] <= 0 else ""))
print("RESUMO TORÇÃO pronação %+.0f..%+.0f°, maior salto %.0f°/quadro (t %.2f), punho dobra até %.0f°, cotovelo aponta para cima em %d quadros" % (min(r[1] for r in twd), max(r[1] for r in twd), max(dpr), twd[dpr.index(max(dpr))][0], max(r[4] for r in twd), sum(1 for r in twd if r[8] < 0)))
json.dump({"fps": FPS, "frames": N, "click": T_CLICK, "release": T_RELEASE, "gripH": GRIP_H, "door": door_curve, "expect": expect}, open(os.path.join(OUT, "CloseDoor_door.json"), "w"))

# ---------------- prévia ----------------
if RENDER:
    scn.render.engine = 'BLENDER_WORKBENCH'
    FULL = "full" in args[2:]                 # "full": todos os quadros em 960x600 (para vídeo de comparação)
    scn.render.resolution_x, scn.render.resolution_y = (960, 600) if FULL else (480, 300)
    scn.display.shading.light = 'STUDIO'; scn.display.shading.color_type = 'OBJECT'
    for o in bpy.data.objects:
        if o.name.startswith("Wall"): o.color = (0.75, 0.72, 0.62, 1)
        elif o.name == "Leaf": o.color = (0.55, 0.27, 0.12, 1)
        elif o.name.startswith("Lever"): o.color = (0.95, 0.95, 0.95, 1)
        elif o.name == "Floor": o.color = (0.3, 0.3, 0.33, 1)
        elif o.type == 'MESH': o.color = (0.35, 0.55, 0.85, 1)
    def cam(name, loc, look, lens):
        c = bpy.data.objects.new(name, bpy.data.cameras.new(name)); scn.collection.objects.link(c)
        c.location = loc; c.data.lens = lens
        c.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return c
    cams = {"clear": cam("clear", toB(*CLEAR_EYE), toB(0.70, 0.62, 1.25), 18),
            "fora": cam("fora", toB(-1.50, 0.45, 2.20), toB(0.55, 0.65, 0.95), 20),
            "cima": cam("cima", toB(0.55, 0.45, 4.6), toB(0.55, 0.45, 0.0), 16),
            "mao": cam("mao", toB(0, 0), toB(1, 0), 50),
            "braco": cam("braco", toB(0, 0), toB(1, 0), 30),      # braço esquerdo de trás/de cima (paredes escondidas)
            "braco2": cam("braco2", toB(0, 0), toB(1, 0), 30),    # braço esquerdo de frente, do lado de dentro (paredes escondidas)
            "mao2": cam("mao2", toB(0, 0), toB(1, 0), 35)}        # a mão esquerda vista do lado de FORA da folha (paredes escondidas)
    walls = [o for o in bpy.data.objects if o.name.startswith("Wall")]
    only = [a.split("=", 1)[1].split(",") for a in args[2:] if a.startswith("cams=")]
    for cn, c in cams.items():
        if only and cn not in only[0]: continue
        scn.camera = c
        for o in walls: o.hide_render = cn.startswith("braco") or cn == "mao2"
        for f in range(1, N + 1, 1 if FULL else 3):
            scn.frame_set(f)
            if cn == "mao2":
                tt = (f - 1) / FPS; thh = door_angle(min(tt, T_RELEASE)); dB, nB = dirB(*leaf_d(thh)), dirB(*leaf_n(thh))
                tgt = whead(B("LeftHand")) - dB * 0.05 - UP * 0.04
                c.location = tgt + nB * 0.42 + UP * 0.22 + dB * 0.12
                c.rotation_euler = (tgt - c.location).to_track_quat("-Z", "Y").to_euler()
            if cn.startswith("braco"):            # segue o antebraço esquerdo
                tt = (f - 1) / FPS
                tgt = (whead(B("LeftForeArm")) + whead(B("LeftHand"))) * 0.5
                if cn == "braco": c.location = tgt - facing(tt) * 0.75 + leftdir(tt) * 0.55 + UP * 0.45
                else: c.location = tgt + facing(tt) * 0.85 + leftdir(tt) * 0.20 + UP * 0.25
                c.rotation_euler = (tgt - c.location).to_track_quat('-Z', 'Y').to_euler()
            if cn == "mao":                       # segue a borda (mão esquerda) pelo lado do corredor
                tt = min((f - 1) / FPS, T_RELEASE + 0.1); th = door_angle(tt)
                e = [v * W for v in leaf_d(th)]
                c.location = toB(*CLEAR_EYE).lerp(toB(e[0], e[1], GRIP_H), 0.55) + UP * 0.05
                c.rotation_euler = (toB(e[0], e[1], GRIP_H) - c.location).to_track_quat('-Z', 'Y').to_euler()
            scn.render.filepath = os.path.join(OUT, "prev", f"{cn}_{f:03d}.png")
            bpy.ops.render.render(write_still=True)

# ---------------- exporta o esqueleto + malha com a ação ----------------
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); body_mesh.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "NeighborCloseDoor.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, apply_unit_scale=True,
                         axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
                         path_mode='STRIP', embed_textures=False)
print("EXPORTADO", N, "quadros")
