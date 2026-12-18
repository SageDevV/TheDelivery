"""
Itens do Ato 5 para a vitrine de item novo (2026-12-17): a barra de ferro, o arame e o gancho improvisado.
Antes eram só lógicos (Act5Inventory); agora têm modelo para girar no centro da tela quando a Clear os pega.

  Act5Rod  : vergalhão enferrujado de 12 mm x 62 cm (nervuras em espiral, uma ponta cortada torta).
  Act5Wire : rolo de arame recozido (~1,6 mm), 9 voltas de 7 cm com a ponta solta.
  Act5Hook : o vergalhão com o arame enrolado na ponta (6 voltas apertadas) e dobrado num gancho de 5 cm.

Origem no centro de cada peça; o comprimento corre em +X (Unity: +X). Medidas reais em metro.
Uso: blender -b --python Blender/build_act5_items.py -- <pasta_saida> <pasta_texturas>
"""
import bpy, sys, math, os
from mathutils import Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_DIR, TEX_DIR = argv[0], argv[1]


def lin(c):
    return tuple(x ** 2.2 for x in c)


def mats():
    rust = K.material("A5Rebar", lin((0.30, 0.15, 0.08)), rough=0.82, metal=0.35, dirt=0.5, rust=1.0, bump=0.5, bump_scale=160.0)
    wire = K.material("A5Wire", lin((0.34, 0.33, 0.31)), rough=0.5, metal=0.9, dirt=0.35, rust=0.35, bump=0.15, bump_scale=300.0)
    return rust, wire


def tube(points, radius, mat, name, res=8):
    """Curva poligonal com seção circular -> malha (para o arame)."""
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = max(1, res // 4)
    cu.use_fill_caps = True
    sp = cu.splines.new('POLY')
    sp.points.add(len(points) - 1)
    for i, p in enumerate(points):
        sp.points[i].co = (p[0], p[1], p[2], 1.0)
    ob = bpy.data.objects.new(name, cu)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    ob = bpy.context.view_layer.objects.active
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    K.PARTS.append(ob)
    return ob


def rebar(rust, x0, x1, r=0.006):
    parts = []
    L = x1 - x0
    parts.append(K.cyl((x0 + x1) / 2, 0, 0, r, L, rust, axis='X', verts=14))
    # nervuras: duas longitudinais + anéis inclinados a cada 9 mm
    for sy in (-1, 1):
        parts.append(K.box(x0 + 0.004, x1 - 0.004, sy * r - 0.0009, sy * r + 0.0009, -0.0011, 0.0011, rust))
    n = int(L / 0.009)
    for k in range(n):
        x = x0 + 0.006 + k * 0.009
        if x > x1 - 0.006:
            break
        pts = []
        for i in range(13):
            a = i / 12 * math.pi - math.pi / 2
            pts.append((x + math.sin(a) * 0.0025, math.cos(a) * r * 1.02, math.sin(a) * r * 1.02))
        for side in (1, -1):
            parts.append(tube([(p[0], p[1] * side, p[2]) for p in pts], 0.0007, rust, "rib", res=4))
    # ponta cortada torta (bisel) na ponta +X
    cap = K.cyl(x1 + 0.0012, 0, 0, r * 0.9, 0.0025, rust, axis='X', verts=14)
    cap.rotation_euler = (0, math.radians(18), 0)
    parts.append(cap)
    return parts


def finish(objs, name):
    o = K.join(objs, name)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    ctr = sum(bb, Vector()) / 8
    o.location -= ctr
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if hasattr(bpy.ops.object, "shade_auto_smooth"):
        bpy.ops.object.shade_auto_smooth(angle=math.radians(40))
    else:
        bpy.ops.object.shade_smooth()
    return o


def export(o, name):
    tex = os.path.join(TEX_DIR, name)
    os.makedirs(tex, exist_ok=True)
    K.unwrap([o], margin=0.004)
    K.bake_all([o], tex, size=1024)
    K.collapse_materials([o], name=name)
    os.makedirs(OUT_DIR, exist_ok=True)
    K.export_fbx(os.path.join(OUT_DIR, name + ".fbx"))
    print(f"ITEM OK -> {name}")


def coil(wire, turns=9, R=0.035, pitch=0.0042, r=0.0008, tail=True):
    pts = []
    steps = turns * 36
    for i in range(steps + 1):
        a = i / 36 * math.tau
        # voltas levemente irregulares (rolo usado)
        rr = R * (1 + 0.05 * math.sin(a * 0.37) + 0.03 * math.sin(a * 1.9))
        pts.append((math.cos(a) * rr, math.sin(a) * rr, (i / 36) * pitch - turns * pitch / 2))
    if tail:
        e = pts[-1]
        for k in range(1, 14):
            t = k / 13
            pts.append((e[0] + t * 0.06, e[1] - math.sin(t * 2.2) * 0.012, e[2] + t * 0.01))
    return tube(pts, r, wire, "coil", res=6)


# ---------------------------------------------------------------- Act5Rod
K.reset_scene()
rust, wire = mats()
o = finish(rebar(rust, -0.31, 0.31), "Act5Rod")
export(o, "Act5Rod")

# ---------------------------------------------------------------- Act5Wire
K.reset_scene()
rust, wire = mats()
c = coil(wire)
# duas amarras atravessando o rolo (como vem de loja de ferragens)
ties = []
for ang in (0.4, 0.4 + math.pi):
    cx, cy = math.cos(ang) * 0.035, math.sin(ang) * 0.035
    pts = [(cx + math.cos(ang) * 0.004 * math.cos(t), cy + math.sin(ang) * 0.004 * math.cos(t), 0.006 * math.sin(t))
           for t in [i / 16 * math.tau for i in range(17)]]
    ties.append(tube(pts, 0.0006, wire, "tie", res=4))
o = finish([c] + ties, "Act5Wire")
export(o, "Act5Wire")

# ---------------------------------------------------------------- Act5Hook
K.reset_scene()
rust, wire = mats()
parts = rebar(rust, -0.31, 0.31)
# 6 voltas apertadas na ponta +X (x 0,25..0,285) e o arame segue reto e dobra em gancho
pts = []
x0, x1, R = 0.252, 0.288, 0.0072
steps = 6 * 24
for i in range(steps + 1):
    a = i / 24 * math.tau
    pts.append((x0 + (x1 - x0) * i / steps, math.cos(a) * R, math.sin(a) * R))
e = pts[-1]
# sai pela ponta, 4 cm reto, depois curva em J (raio 1,8 cm) voltando para trás
for k in range(1, 9):
    t = k / 8
    pts.append((x1 + t * 0.06, e[1] * (1 - t), e[2] * (1 - t) + t * 0.004))
hx, hz, hr = x1 + 0.06, 0.004 + 0.018, 0.018
for k in range(1, 25):
    a = -math.pi / 2 + k / 24 * math.pi * 1.15
    pts.append((hx + math.cos(a) * hr, 0.0, hz + math.sin(a) * hr))
parts.append(tube(pts, 0.0011, wire, "hookwire", res=6))
o = finish(parts, "Act5Hook")
export(o, "Act5Hook")
