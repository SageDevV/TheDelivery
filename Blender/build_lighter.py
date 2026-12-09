"""
Isqueiro da Clear (Ato 7) — v3 (2026-12-09): isqueiro METÁLICO de tampa articulada (genérico, sem marca).

Medidas reais: estojo 38 x 13 mm, corpo 38 mm + tampa 19 mm (57 mm fechado), cantos verticais arredondados.
Tampa ABERTA, pendurada na dobradiça (lado +X). Chaminé perfurada (8 furos por lado), roda de pedra serrilhada
ao lado da dobradiça, pavio no centro.

Materiais PRÓPRIOS (não usa K.material: as fotos do kit são em escala de metro e viravam granulado num objeto de
6 cm): aço inox escovado vertical em escala de milímetro, quinas polidas pelo uso, sujeira nas frestas (AO).
Unity: +Y para cima; o pavio fica em (0, ~0.0535, 0).

Uso: blender -b --python Blender/build_lighter.py -- <saida.fbx> <pasta_texturas>
"""
import bpy, sys, math, os
from mathutils import Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
K.reset_scene()
mm = 0.001


def metal_mat(name, base, rough, brushed=0.16, edge_polish=0.12, grime=0.55, bump=0.035, metal=1.0, stretch=(4200, 4200, 60)):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(p.outputs[0], out.inputs['Surface'])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    # escovado: ruído muito esticado no eixo vertical (riscos finos de cima a baixo)
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = stretch
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 1.0
    nz.inputs['Detail'].default_value = 8.0
    nz.inputs['Roughness'].default_value = 0.7
    nt.links.new(mp.outputs[0], nz.inputs['Vector'])
    # manchas largas de uso (dedos, oxidação leve)
    nz2 = nt.nodes.new('ShaderNodeTexNoise')
    nz2.inputs['Scale'].default_value = 140.0
    nz2.inputs['Detail'].default_value = 3.0
    nt.links.new(tc.outputs['Object'], nz2.inputs['Vector'])
    # quinas (pointiness) e frestas (AO)
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion')
    ao.inputs['Distance'].default_value = 0.0025
    ao.samples = 16

    def math(op, a, b, clamp=False):
        n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if hasattr(v, 'is_linked') or hasattr(v, 'node'):
                nt.links.new(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]

    edge = math('MULTIPLY', math('SUBTRACT', geo.outputs['Pointiness'], 0.5), 6.0, clamp=True)
    cav = math('SUBTRACT', 1.0, ao.outputs['AO'], clamp=True)            # 1 = fresta
    # rugosidade: base + riscos + manchas − polimento nas quinas
    r = math('ADD', rough, math('MULTIPLY', math('SUBTRACT', nz.outputs['Fac'], 0.5), brushed * 2.0))
    r = math('ADD', r, math('MULTIPLY', nz2.outputs['Fac'], 0.10))
    r = math('SUBTRACT', r, math('MULTIPLY', edge, edge_polish))
    r = math('ADD', r, math('MULTIPLY', cav, 0.25), clamp=True)
    nt.links.new(r, p.inputs['Roughness'])
    # cor: metal claro, um pouco mais escuro nos riscos e bem mais escuro (sujeira) nas frestas
    c0 = nt.nodes.new('ShaderNodeMix'); c0.data_type = 'RGBA'
    c0.inputs[6].default_value = (*base, 1)
    c0.inputs[7].default_value = (base[0] * 0.90, base[1] * 0.90, base[2] * 0.90, 1)
    nt.links.new(math("MULTIPLY", nz.outputs["Fac"], 0.45, clamp=True), c0.inputs["Factor"])
    c1 = nt.nodes.new('ShaderNodeMix'); c1.data_type = 'RGBA'
    nt.links.new(c0.outputs[2], c1.inputs[6])
    c1.inputs[7].default_value = (0.05, 0.045, 0.035, 1)
    nt.links.new(math('MULTIPLY', cav, grime, clamp=True), c1.inputs['Factor'])
    nt.links.new(c1.outputs[2], p.inputs['Base Color'])
    p.inputs['Metallic'].default_value = metal
    # relevo dos riscos
    bp = nt.nodes.new('ShaderNodeBump')
    bp.inputs['Strength'].default_value = bump
    bp.inputs['Distance'].default_value = 0.0002
    nt.links.new(nz.outputs['Fac'], bp.inputs['Height'])
    nt.links.new(bp.outputs[0], p.inputs['Normal'])
    return m


def lin(c):
    return tuple(x ** 2.2 for x in c)


steel = metal_mat("LTBrushedSteel", lin((0.80, 0.80, 0.81)), 0.26, brushed=0.08)
insert = metal_mat("LTInsertSteel", lin((0.66, 0.66, 0.67)), 0.38, brushed=0.10, grime=0.75)
wheelm = metal_mat("LTWheel", lin((0.40, 0.40, 0.42)), 0.45, brushed=0.06, grime=0.8, stretch=(900, 900, 900))
wick = metal_mat("LTWick", lin((0.20, 0.17, 0.13)), 0.9, brushed=0.05, metal=0.0, grime=0.3, stretch=(3000, 3000, 3000))

parts = []


def rbox(x0, x1, y0, y1, z0, z1, mat, r=0.0, seg=7):
    """Caixa com as quinas VERTICAIS arredondadas (como o estojo estampado)."""
    o = K.box(x0, x1, y0, y1, z0, z1, mat)
    if r > 0:
        import bmesh
        bm = bmesh.new(); bm.from_mesh(o.data)
        vert_edges = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 1e-6
                      and abs(e.verts[0].co.x - e.verts[1].co.x) < 1e-6 and abs(e.verts[0].co.y - e.verts[1].co.y) < 1e-6]
        bmesh.ops.bevel(bm, geom=vert_edges, offset=r, segments=seg, affect='EDGES')
        bm.to_mesh(o.data); bm.free()
    return o


def soften(o, w=0.25 * mm):
    mod = o.modifiers.new("b", 'BEVEL'); mod.width = w; mod.segments = 2; mod.limit_method = 'ANGLE'
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return o


def cut_holes(o, holes, r, axis):
    for (x, y, z) in holes:
        c = K.cyl(x, y, z, r, 4 * mm, steel, axis=axis, verts=16)
        K.PARTS.remove(c)
        b = o.modifiers.new("h", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = c; b.solver = 'EXACT'
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=b.name)
        bpy.data.objects.remove(c, do_unlink=True)
    return o


W, D = 19 * mm, 6.5 * mm      # meia largura / meia profundidade do estojo
CZ = 38 * mm                  # altura do corpo
LZ = 19 * mm                  # altura da tampa
RAD = 3.2 * mm
T = 0.45 * mm                 # espessura da chapa

# ---- corpo (oco por cima: borda fina; dentro aparece o insert)
outer = rbox(-W, W, -D, D, 0, CZ, steel, RAD)
inner = rbox(-W + T, W - T, -D + T, D - T, 1.0 * mm, CZ + 1 * mm, steel, RAD - T)
K.PARTS.remove(inner)
b = outer.modifiers.new("oco", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = inner; b.solver = 'EXACT'
bpy.context.view_layer.objects.active = outer; bpy.ops.object.modifier_apply(modifier=b.name)
bpy.data.objects.remove(inner, do_unlink=True)
soften(outer)
parts.append(outer)
# insert (bloco interno que preenche o corpo, sobe 2 mm acima da borda)
parts.append(rbox(-W + T, W - T, -D + T, D - T, 1.0 * mm, CZ + 2 * mm, insert, RAD - T))

# ---- chaminé perfurada (centrada no pavio, em x 0)
cx0, cx1, cz0, cz1 = -9 * mm, 9 * mm, CZ + 2 * mm, CZ + 17 * mm
cy = 5.2 * mm
for sy in (-1, 1):
    wall = K.box(cx0, cx1, sy * cy - T / 2, sy * cy + T / 2, cz0, cz1, insert)
    holes = [(-6.75 * mm + i * 4.5 * mm, sy * cy, cz0 + (4.6 + 5.2 * j) * mm) for i in range(4) for j in range(2)]
    cut_holes(wall, holes, 1.25 * mm, 'Y')
    parts.append(wall)
for sx in (-1, 1):
    parts.append(K.box(sx * 9 * mm - T / 2, sx * 9 * mm + T / 2, -cy, cy, cz0, cz1, insert))
# pavio
parts.append(K.cyl(0, 0, CZ + 10.5 * mm, 1.1 * mm, 7 * mm, wick, verts=12))
parts.append(K.cyl(0, 0, CZ + 4 * mm, 1.8 * mm, 4 * mm, insert, verts=14))   # tubo do pavio

# ---- roda de pedra (eixo Y) entre duas orelhas, ao lado da dobradiça
wx, wz = 13 * mm, CZ + 12 * mm
for sy in (-1, 1):
    ear = K.box(9.5 * mm, 16.5 * mm, sy * 3.2 * mm - T / 2, sy * 3.2 * mm + T / 2, cz0, wz + 3 * mm, insert)
    parts.append(ear)
parts.append(K.cyl(wx, 0, wz, 3.4 * mm, 5.6 * mm, wheelm, axis='Y', verts=32))
for k in range(26):  # serrilha
    a = k / 26 * math.tau
    parts.append(K.box(wx + math.cos(a) * 3.45 * mm - 0.22 * mm, wx + math.cos(a) * 3.45 * mm + 0.22 * mm,
                       -2.6 * mm, 2.6 * mm,
                       wz + math.sin(a) * 3.45 * mm - 0.22 * mm, wz + math.sin(a) * 3.45 * mm + 0.22 * mm, wheelm))
parts.append(K.cyl(wx, 0, wz, 0.9 * mm, 7.2 * mm, insert, axis='Y', verts=12))   # rebite do eixo
# came da tampa (peça que segura a tampa aberta)
parts.append(K.box(14.5 * mm, 18.3 * mm, -2 * mm, 2 * mm, cz0, cz0 + 5 * mm, insert))

# ---- dobradiça (no lado +X, rente à junta)
hx, hz = W + 0.6 * mm, CZ
for k, (y0, y1) in enumerate(((-D + 0.6 * mm, -2.3 * mm), (-2.1 * mm, 2.1 * mm), (2.3 * mm, D - 0.6 * mm))):
    parts.append(K.cyl(hx, (y0 + y1) / 2, hz, 1.1 * mm, (y1 - y0), steel, axis='Y', verts=14))
parts.append(K.box(W - 0.6 * mm, hx, -D + 0.6 * mm, D - 0.6 * mm, hz - 3 * mm, hz, steel))   # chapa da dobradiça no corpo

# ---- tampa (construída fechada e girada 100° na dobradiça: fica em pé ao lado da chaminé)
lid_o = rbox(-W, W, -D, D, CZ + 0.3 * mm, CZ + LZ, steel, RAD)
lid_i = rbox(-W + T, W - T, -D + T, D - T, CZ - 1 * mm, CZ + LZ - T, steel, RAD - T)
K.PARTS.remove(lid_i)
b = lid_o.modifiers.new("oco", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = lid_i; b.solver = 'EXACT'
bpy.context.view_layer.objects.active = lid_o; bpy.ops.object.modifier_apply(modifier=b.name)
bpy.data.objects.remove(lid_i, do_unlink=True)
soften(lid_o)
lid_hinge = K.box(W - 0.6 * mm, hx, -2.1 * mm, 2.1 * mm, CZ + 0.3 * mm, CZ + 3 * mm, steel)
for o in (lid_o, lid_hinge):
    piv = Vector((hx, 0, hz))
    o.matrix_world = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(100), 4, 'Y') @ Matrix.Translation(-piv) @ o.matrix_world
    parts.append(o)

o = K.join(parts, "LT_Lighter")
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.shade_auto_smooth(angle=math.radians(35)) if hasattr(bpy.ops.object, "shade_auto_smooth") else bpy.ops.object.shade_smooth()
K.unwrap([o], margin=0.004)
K.bake_all([o], TEX_DIR, size=2048)
K.collapse_materials([o], name="Act7Lighter")
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"LIGHTER OK -> {OUT_FBX}")
