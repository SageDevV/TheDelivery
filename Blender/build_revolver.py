"""
Revólver .38 da Clear (Ato 7, confronto final) — 2026-12-12.

Revólver de delegacia genérico (sem marca), no padrão dos .38 de cano de 4" (tambor de 6, vareta do extrator
exposta, massa de mira em rampa, cabo de madeira). Medidas reais em milímetros:
  cano 102 mm a partir da face do tambor, comprimento total ~245 mm, tambor Ø37 x 40 mm, câmaras Ø9,8 mm,
  eixo do cano 12,5 mm acima do eixo do tambor (a câmara de cima alinha com o cano), cabo ~32 mm de espessura.

PEÇAS SEPARADAS (pivôs nos pinos de verdade) para o Unity animar:
  Frame     armação + cano + cabo + guarda-mato (fixa)
  Crane     braço do tambor (gira no eixo paralelo ao cano, embaixo/à frente → o tambor sai pela ESQUERDA)
  Cylinder  tambor + 6 cartuchos (culote de latão atrás, ponta de chumbo na frente) + vareta do extrator; filho do Crane
  Hammer    cão (gira no pino, a espora vai para trás ao engatilhar)
  Trigger   gatilho (gira no pino, a lâmina recua)
  Casing    estojo vazio (espoleta picada) — o Unity duplica na recarga
  Empties   Muzzle (boca do cano), Rear (fim do eixo do cano), Top (acima), GripR (palma da mão direita)

Blender: Z para cima, cano para +Y, direita da arma = +X. Uso:
  blender -b --python Blender/build_revolver.py -- <saida.fbx> <pasta_texturas> [<pasta_previews>]
"""
import bpy, bmesh, sys, math, os
from mathutils import Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import realistic_kit as K

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_FBX, TEX_DIR = argv[0], argv[1]
PREV_DIR = argv[2] if len(argv) > 2 else None
K.reset_scene()
mm = 0.001


def lin(c):
    return tuple(x ** 2.2 for x in c)


# ----------------------------------------------------------------------------------- materiais próprios
def _mathn(nt, op, a, b, clamp=False):
    n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if hasattr(v, 'node'):
            nt.links.new(v, n.inputs[i])
        else:
            n.inputs[i].default_value = v
    return n.outputs[0]


def _mix(nt, fac, a, b):
    m = nt.nodes.new('ShaderNodeMix'); m.data_type = 'RGBA'
    nt.links.new(fac, m.inputs['Factor']) if hasattr(fac, 'node') else None
    if not hasattr(fac, 'node'):
        m.inputs['Factor'].default_value = fac
    for idx, v in ((6, a), (7, b)):
        if hasattr(v, 'node'): nt.links.new(v, m.inputs[idx])
        else: m.inputs[idx].default_value = (*v, 1)
    return m.outputs[2]


def blued(name, base, rough, wear=0.55, grime=0.7, bright=(0.42, 0.42, 0.43), scratch=0.10, metal=1.0):
    """Aço oxidado (oxidação negra/azulada): fosco-acetinado, riscos finos, o preto gasto nas quinas mostra o aço claro,
    sujeira/óleo nas frestas."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(p.outputs[0], out.inputs['Surface'])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    # riscos: ruído esticado ao longo do cano (+Y)
    mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (2600, 90, 2600)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 1.0; nz.inputs['Detail'].default_value = 8.0
    nz.inputs['Roughness'].default_value = 0.7
    nt.links.new(mp.outputs[0], nz.inputs['Vector'])
    # manchas largas (mão, óleo)
    nz2 = nt.nodes.new('ShaderNodeTexNoise'); nz2.inputs['Scale'].default_value = 60.0; nz2.inputs['Detail'].default_value = 4.0
    nt.links.new(tc.outputs['Object'], nz2.inputs['Vector'])
    # quebra do desgaste (não é uma faixa uniforme nas quinas)
    nz3 = nt.nodes.new('ShaderNodeTexNoise'); nz3.inputs['Scale'].default_value = 420.0; nz3.inputs['Detail'].default_value = 6.0
    nt.links.new(tc.outputs['Object'], nz3.inputs['Vector'])
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = 0.004; ao.samples = 16
    edge = _mathn(nt, 'MULTIPLY', _mathn(nt, 'SUBTRACT', geo.outputs['Pointiness'], 0.52), 9.0, clamp=True)
    edge = _mathn(nt, 'MULTIPLY', edge, _mathn(nt, 'ADD', nz3.outputs['Fac'], 0.15), clamp=True)
    edge = _mathn(nt, 'MULTIPLY', edge, wear, clamp=True)
    cav = _mathn(nt, 'SUBTRACT', 1.0, ao.outputs['AO'], clamp=True)
    # cor
    c = _mix(nt, _mathn(nt, 'MULTIPLY', nz2.outputs['Fac'], 0.35, clamp=True), base, tuple(x * 1.35 for x in base))
    c = _mix(nt, edge, c, lin(bright))
    c = _mix(nt, _mathn(nt, 'MULTIPLY', cav, grime, clamp=True), c, (0.012, 0.010, 0.008))
    nt.links.new(c, p.inputs['Base Color'])
    # rugosidade
    r = _mathn(nt, 'ADD', rough, _mathn(nt, 'MULTIPLY', _mathn(nt, 'SUBTRACT', nz.outputs['Fac'], 0.5), scratch * 2.0))
    r = _mathn(nt, 'ADD', r, _mathn(nt, 'MULTIPLY', nz2.outputs['Fac'], 0.12))
    r = _mathn(nt, 'SUBTRACT', r, _mathn(nt, 'MULTIPLY', edge, 0.14))
    r = _mathn(nt, 'ADD', r, _mathn(nt, 'MULTIPLY', cav, 0.3), clamp=True)
    nt.links.new(r, p.inputs['Roughness'])
    p.inputs['Metallic'].default_value = metal
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 0.05; bp.inputs['Distance'].default_value = 0.0002
    nt.links.new(nz.outputs['Fac'], bp.inputs['Height'])
    nt.links.new(bp.outputs[0], p.inputs['Normal'])
    return m


def walnut(name):
    """Nogueira envernizada, gasta: veios ao longo do cabo, poros, verniz acetinado e mais escuro/oleoso onde a mão pega."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(p.outputs[0], out.inputs['Surface'])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    # veios: ondas ao longo do cabo (o cabo desce em -Z), distorcidas por ruído
    mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (150, 150, 26)
    mp.inputs['Rotation'].default_value = (0, math.radians(18), 0)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    wv = nt.nodes.new('ShaderNodeTexWave'); wv.wave_type = 'BANDS'; wv.bands_direction = 'X'
    wv.inputs['Scale'].default_value = 1.6; wv.inputs["Distortion"].default_value = 1.6; wv.inputs["Detail"].default_value = 2.0
    wv.inputs['Detail Scale'].default_value = 1.5
    nt.links.new(mp.outputs[0], wv.inputs['Vector'])
    pores = nt.nodes.new('ShaderNodeTexNoise'); pores.inputs['Scale'].default_value = 2400.0; pores.inputs['Detail'].default_value = 2.0
    nt.links.new(tc.outputs['Object'], pores.inputs['Vector'])
    blot = nt.nodes.new('ShaderNodeTexNoise'); blot.inputs['Scale'].default_value = 45.0
    nt.links.new(tc.outputs['Object'], blot.inputs['Vector'])
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    edge = _mathn(nt, 'MULTIPLY', _mathn(nt, 'SUBTRACT', geo.outputs['Pointiness'], 0.52), 7.0, clamp=True)
    dark, light = lin((0.10, 0.052, 0.030)), lin((0.23, 0.125, 0.065))
    c = _mix(nt, wv.outputs['Fac'], light, dark)
    c = _mix(nt, _mathn(nt, 'MULTIPLY', blot.outputs['Fac'], 0.5, clamp=True), c, lin((0.12, 0.06, 0.035)))
    c = _mix(nt, _mathn(nt, 'MULTIPLY', edge, 0.55, clamp=True), c, lin((0.45, 0.28, 0.15)))   # verniz gasto nas quinas
    nt.links.new(c, p.inputs['Base Color'])
    r = _mathn(nt, 'ADD', 0.38, _mathn(nt, 'MULTIPLY', pores.outputs['Fac'], 0.25))
    r = _mathn(nt, 'ADD', r, _mathn(nt, 'MULTIPLY', edge, 0.25), clamp=True)
    nt.links.new(r, p.inputs['Roughness'])
    p.inputs['Metallic'].default_value = 0.0
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 0.12; bp.inputs['Distance'].default_value = 0.0003
    hh = _mathn(nt, 'ADD', _mathn(nt, 'MULTIPLY', wv.outputs['Fac'], 0.4), _mathn(nt, 'MULTIPLY', pores.outputs['Fac'], 0.6))
    nt.links.new(hh, bp.inputs['Height'])
    nt.links.new(bp.outputs[0], p.inputs['Normal'])
    return m


STEEL = blued("RVBlued", lin((0.050, 0.052, 0.060)), 0.34)
STEEL_IN = blued("RVBluedInner", lin((0.040, 0.040, 0.045)), 0.45, wear=0.25, grime=0.9)   # dentro da janela/cano
ENGRAVE = blued("RVEngrave", lin((0.30, 0.30, 0.31)), 0.35, wear=0.1, grime=0.3)              # gravação clara
WOOD = walnut("RVWalnut")
BRASS = blued("RVBrass", lin((0.80, 0.58, 0.28)), 0.30, wear=0.15, grime=0.6, bright=(0.92, 0.78, 0.50), scratch=0.06)
PRIMER = blued("RVPrimer", lin((0.70, 0.66, 0.60)), 0.32, wear=0.0, grime=0.4)
LEAD = blued("RVLead", lin((0.32, 0.32, 0.33)), 0.62, wear=0.0, grime=0.5, metal=0.7)


# ----------------------------------------------------------------------------------- geometria
def bevel(o, w=0.7 * mm, seg=2, angle=35):
    mod = o.modifiers.new("b", 'BEVEL'); mod.width = w; mod.segments = seg
    mod.limit_method = 'ANGLE'; mod.angle_limit = math.radians(angle)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return o


def chaikin(pts, it):
    for _ in range(it):
        q = []
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            q += [(a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25), (a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75)]
        pts = q
    return pts


def prism(pts, x0, x1, mat, bev=0.0, seg=2, smooth_it=0):
    """Extruda um contorno (y, z em mm, visto do lado) de x0 a x1 (m); smooth_it arredonda o contorno (Chaikin)."""
    pts = chaikin(pts, smooth_it)
    me = bpy.data.meshes.new("pr")
    bm = bmesh.new()
    vs = [bm.verts.new((x0, y * mm, z * mm)) for (y, z) in pts]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    nv = [e for e in r['geom'] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=nv, vec=(x1 - x0, 0, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("pr", me)
    bpy.context.collection.objects.link(o)
    K._finish(o, mat)
    if bev > 0: bevel(o, bev, seg)
    return o


def cut(o, cutter):
    b = o.modifiers.new("c", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = cutter; b.solver = 'EXACT'
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=b.name)
    return o


def cutter_box(x0, x1, y0, y1, z0, z1):
    c = K.box(x0, x1, y0, y1, z0, z1, STEEL); K.PARTS.remove(c); return c


def cutter_cyl(x, y, z, r, depth, axis='Y', verts=24):
    c = K.cyl(x, y, z, r, depth, STEEL, axis=axis, verts=verts); K.PARTS.remove(c); return c


def drop(*objs):
    for o in objs: bpy.data.objects.remove(o, do_unlink=True)


def tube(points, radius, mat, res=3, sx=1.0):
    cu = bpy.data.curves.new("tb", 'CURVE'); cu.dimensions = '3D'
    cu.bevel_depth = radius; cu.bevel_resolution = res; cu.use_fill_caps = True
    sp = cu.splines.new('POLY'); sp.points.add(len(points) - 1)
    for i, (x, y, z) in enumerate(points): sp.points[i].co = (x * mm, y * mm, z * mm, 1)
    o = bpy.data.objects.new("tb", cu); bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target='MESH')
    o = bpy.context.active_object
    if sx != 1.0:
        for v in o.data.vertices: v.co.x *= sx
    return K._finish(o, mat)


def text(s, x, y, z, size, mat, left=False):
    rot = (math.radians(90), 0, math.radians(-90 if left else 90))
    o = K.text(s, x, y, z, size, mat, rot=rot, extrude=0.00012)
    return o


def set_origin(o, p):
    bpy.context.scene.cursor.location = p
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.context.scene.cursor.location = (0, 0, 0)


def smooth(o, ang=32):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    if hasattr(bpy.ops.object, "shade_auto_smooth"):
        bpy.ops.object.shade_auto_smooth(angle=math.radians(ang))
    else:
        bpy.ops.object.shade_smooth()


CYL_Z = -12.5      # eixo do tambor (o cano fica em z 0)
CYL_R = 18.5
CH_R = 12.5        # raio das câmaras no tambor

# ============================================================== ARMAÇÃO (Frame)
frame_parts = []
fr = prism([(31, 13.5), (-25, 13.5), (-29, 13), (-33, 9), (-38, 3), (-44, -8), (-50, -24), (-57, -44), (-66, -74), (-72, -100), (-72, -106),
            (-67, -110), (-55, -110), (-48, -103), (-43, -86), (-39, -66), (-36, -52), (-34, -43), (-20, -40), (22, -39.5), (29, -34), (33, -20), (34.5, 0), (34, 8)],
           -7.6 * mm, 7.6 * mm, STEEL, smooth_it=2)
# janela do tambor, fenda do cão, fenda do gatilho, encaixe do braço do tambor
for c in (cutter_box(-0.03, 0.03, -21 * mm, 21 * mm, -32.2 * mm, 7.2 * mm),
          cutter_box(-3.9 * mm, 3.9 * mm, -46 * mm, -25 * mm, -13 * mm, 20 * mm),
          cutter_box(-3.7 * mm, 3.7 * mm, -23 * mm, -6 * mm, -46 * mm, -31 * mm),
          cutter_box(-0.03, 0.03, 21 * mm, 27.5 * mm, -40 * mm, -8.6 * mm)):
    cut(fr, c); drop(c)
# alça de mira: sulco no topo da armação
c = cutter_box(-1.3 * mm, 1.3 * mm, -32 * mm, 6 * mm, 12.4 * mm, 16 * mm); cut(fr, c); drop(c)
c = cutter_cyl(0, -21.5 * mm, 0, 1.2 * mm, 3 * mm); cut(fr, c); drop(c)          # furo do percussor no escudo
bevel(fr, 1.6 * mm, 3)
frame_parts.append(fr)

# cano (com alma) + nervura + massa de mira + ressalto da vareta
barrel = K.cyl(0, 75 * mm, 0, 7.6 * mm, 96 * mm, STEEL, axis='Y', verts=40)
c = cutter_cyl(0, 75 * mm, 0, 4.55 * mm, 110 * mm, verts=28); cut(barrel, c); drop(c)
bevel(barrel, 0.6 * mm, 2, 50)
frame_parts.append(barrel)
bore = K.cyl(0, 118 * mm, 0, 4.56 * mm, 10 * mm, STEEL_IN, axis='Y', verts=28)   # fundo escuro da alma
c = cutter_cyl(0, 118 * mm, 0, 4.0 * mm, 12 * mm, verts=24); cut(bore, c); drop(c)
frame_parts.append(bore)
frame_parts.append(bevel(K.box(-3.0 * mm, 3.0 * mm, 31 * mm, 121 * mm, 6.0 * mm, 9.6 * mm, STEEL), 0.6 * mm, 2))
frame_parts.append(prism([(100, 8), (119, 14.5), (121.5, 14.5), (122.5, 8)], -1.5 * mm, 1.5 * mm, STEEL, 0.3 * mm))
frame_parts.append(bevel(K.box(-4.2 * mm, 4.2 * mm, 74 * mm, 88 * mm, -13.5 * mm, -5 * mm, STEEL), 0.8 * mm, 2))
# luva do cano entrando na armação
frame_parts.append(bevel(K.cyl(0, 30 * mm, 0, 8.4 * mm, 6 * mm, STEEL, axis='Y', verts=40), 0.5 * mm, 2, 50))

# guarda-mato
gp = []
for k in range(19):
    a = math.radians(-180 * k / 18)
    gp.append((0, -16.5 + 20 * math.cos(a), -39.5 + 23 * math.sin(a)))
frame_parts.append(tube(gp, 2.5 * mm, STEEL, res=3, sx=1.25))

# trava do tambor (lado esquerdo), parafusos da tampa lateral (direito), pino do cão
latch = bevel(K.box(-9.8 * mm, -7.4 * mm, -35 * mm, -24 * mm, -4 * mm, 3.5 * mm, STEEL), 0.6 * mm, 2)
frame_parts.append(latch)
for k in range(5):   # serrilha da trava
    frame_parts.append(K.box(-10.2 * mm, -9.6 * mm, (-34 + 2.2 * k) * mm, (-33.2 + 2.2 * k) * mm, -3.5 * mm, 3.0 * mm, STEEL))
for (y, z) in ((-8, -31), (-38, -18), (-30, 6)):
    frame_parts.append(K.cyl(7.75 * mm, y * mm, z * mm, 2.4 * mm, 0.8 * mm, STEEL, axis='X', verts=20))
    frame_parts.append(K.box(7.95 * mm, 8.25 * mm, (y - 1.9) * mm, (y + 1.9) * mm, (z - 0.25) * mm, (z + 0.25) * mm, STEEL_IN))
for sx in (-1, 1):
    frame_parts.append(K.cyl(sx * 7.8 * mm, -38 * mm, -6 * mm, 2.0 * mm, 0.8 * mm, STEEL, axis='X', verts=16))

# cabo de madeira (duas talas, cobre a armação do cabo; a costa da armação aparece atrás)
grip = prism([(-49, -38), (-56, -50), (-63, -68), (-70, -90), (-74, -104), (-71, -112), (-58, -115.5), (-48, -110), (-44, -94), (-41, -74),
              (-37.5, -56), (-35.5, -45), (-38, -38)], -15.5 * mm, 15.5 * mm, WOOD, smooth_it=2)
bevel(grip, 5.5 * mm, 5, 30)
c = cutter_box(-0.02, 0.02, -75 * mm, -66 * mm, -112 * mm, -36 * mm)   # deixa a costa metálica aparecer
frame_parts.append(grip)
drop(c)
for sx in (-1, 1):   # parafuso do cabo
    frame_parts.append(K.cyl(sx * 15.0 * mm, -53 * mm, -76 * mm, 3.4 * mm, 2.0 * mm, STEEL, axis='X', verts=24))
    frame_parts.append(K.box(sx * 15.9 * mm - 0.3 * mm, sx * 15.9 * mm + 0.3 * mm, -55.6 * mm, -50.4 * mm, -76.4 * mm, -75.6 * mm, STEEL_IN))

# gravações
frame_parts.append(text("CAL .38 SPL", 7.62 * mm, 72 * mm, 0.6 * mm, 3.4 * mm, ENGRAVE))
frame_parts.append(text("IND. BRASILEIRA", -7.62 * mm, 72 * mm, 0.6 * mm, 3.0 * mm, ENGRAVE, left=True))
frame_parts.append(text("38214", 7.68 * mm, -2 * mm, -36 * mm, 2.4 * mm, ENGRAVE))   # número de série

frame = K.join(frame_parts, "Frame")

# ============================================================== TAMBOR (Cylinder) + cartuchos + vareta
cyl = K.cyl(0, 0, CYL_Z * mm, CYL_R * mm, 40 * mm, STEEL, axis='Y', verts=64)
for k in range(6):
    a = math.radians(90 + 60 * k)
    c = cutter_cyl(CH_R * math.cos(a) * mm, 0, (CYL_Z + CH_R * math.sin(a)) * mm, 4.9 * mm, 44 * mm); cut(cyl, c); drop(c)
    a2 = math.radians(120 + 60 * k)                                                    # caneluras entre as câmaras
    c = cutter_cyl(19.4 * math.cos(a2) * mm, 7 * mm, (CYL_Z + 19.4 * math.sin(a2)) * mm, 4.1 * mm, 26 * mm); cut(cyl, c); drop(c)
    c = cutter_box(-1.3 * mm, 1.3 * mm, -15 * mm, -9 * mm, (CYL_Z + 17.6) * mm, (CYL_Z + 20) * mm)         # entalhe do retém
    c.matrix_world = Matrix.Translation((0, 0, CYL_Z * mm)) @ Matrix.Rotation(a2 - math.radians(90), 4, 'Y') @ Matrix.Translation((0, 0, -CYL_Z * mm))
    cut(cyl, c); drop(c)
c = cutter_cyl(0, 0, CYL_Z * mm, 2.2 * mm, 44 * mm); cut(cyl, c); drop(c)
bevel(cyl, 0.9 * mm, 3, 40)
cparts = [cyl]
for k in range(6):
    a = math.radians(90 + 60 * k)
    x, z = CH_R * math.cos(a), CYL_Z + CH_R * math.sin(a)
    cparts.append(K.cyl(x * mm, -2 * mm, z * mm, 4.85 * mm, 36 * mm, BRASS, axis='Y', verts=24))              # estojo
    rim = K.cyl(x * mm, -20.55 * mm, z * mm, 5.55 * mm, 1.3 * mm, BRASS, axis='Y', verts=28); bevel(rim, 0.3 * mm, 2, 50)
    cparts.append(rim)
    cparts.append(K.cyl(x * mm, -21.25 * mm, z * mm, 2.1 * mm, 0.3 * mm, PRIMER, axis='Y', verts=20))         # espoleta
    tip = K.cyl(x * mm, 17.0 * mm, z * mm, 4.5 * mm, 3.0 * mm, LEAD, axis='Y', verts=24); bevel(tip, 1.3 * mm, 3, 50)
    cparts.append(tip)                                                                                        # ponta de chumbo
# vareta do extrator + cabeça recartilhada + estrela atrás
cparts.append(K.cyl(0, 47 * mm, CYL_Z * mm, 2.9 * mm, 54 * mm, STEEL, axis='Y', verts=24))
head = K.cyl(0, 74.5 * mm, CYL_Z * mm, 3.7 * mm, 7 * mm, STEEL, axis='Y', verts=24); bevel(head, 0.6 * mm, 2, 50)
cparts.append(head)
for k in range(12):
    a = k / 12 * math.tau
    cparts.append(K.box(math.cos(a) * 3.75 * mm - 0.25 * mm, math.cos(a) * 3.75 * mm + 0.25 * mm, 71.5 * mm, 77.5 * mm,
                        (CYL_Z + math.sin(a) * 3.75) * mm - 0.25 * mm, (CYL_Z + math.sin(a) * 3.75) * mm + 0.25 * mm, STEEL))
cparts.append(K.cyl(0, -20.4 * mm, CYL_Z * mm, 6.0 * mm, 1.0 * mm, STEEL, axis='Y', verts=6))
cylinder = K.join(cparts, "Cylinder")

# ============================================================== BRAÇO (Crane)
crane = prism([(21.2, -9.5), (27.3, -9.5), (27.3, -36), (24, -39.5), (21.2, -39.5)], -7.3 * mm, 7.3 * mm, STEEL, 0.6 * mm)
cr2 = K.cyl(0, 24.2 * mm, CYL_Z * mm, 4.5 * mm, 6.2 * mm, STEEL, axis='Y', verts=28)
crane = K.join([crane, cr2], "Crane")

# ============================================================== CÃO (Hammer) e GATILHO (Trigger)
hammer = prism([(-27, -12), (-27, 2), (-29, 7), (-35, 12), (-44, 15.5), (-53, 17.5), (-56.5, 15), (-53, 11.5), (-44, 6.5),
                (-40, -1), (-40, -12)], -3.6 * mm, 3.6 * mm, STEEL, 0.8 * mm, smooth_it=1)
hp = [hammer]
for k in range(6):   # serrilha da espora
    hp.append(K.box(-3.7 * mm, 3.7 * mm, (-55.0 + 2.3 * k) * mm, (-54.2 + 2.3 * k) * mm, (16.8 - 0.35 * k) * mm, (18.3 - 0.35 * k) * mm, STEEL))
hammer = K.join(hp, "Hammer")
trig = prism([(-9, -37), (-16, -37), (-19.5, -45), (-20.5, -55), (-18.5, -62), (-15.5, -63), (-15.8, -56), (-13.6, -47)],
             -3.4 * mm, 3.4 * mm, STEEL, 0.6 * mm, smooth_it=2)
trigger = K.join([trig], "Trigger")

# ============================================================== ESTOJO VAZIO (Casing) — ao lado, fora da arma
cs = [K.cyl(0.1, 0, 0, 4.85 * mm, 37 * mm, BRASS, axis='Y', verts=24)]
c = cutter_cyl(0.1, 4 * mm, 0, 4.3 * mm, 36 * mm); cut(cs[0], c); drop(c)
r = K.cyl(0.1, -19.15 * mm, 0, 5.55 * mm, 1.3 * mm, BRASS, axis='Y', verts=28); bevel(r, 0.3 * mm, 2, 50); cs.append(r)
cs.append(K.cyl(0.1, -19.9 * mm, 0, 2.1 * mm, 0.3 * mm, PRIMER, axis='Y', verts=20))
cs.append(K.cyl(0.1, -20.05 * mm, 0, 0.7 * mm, 0.2 * mm, LEAD, axis='Y', verts=12))   # marca do percussor
casing = K.join(cs, "Casing")

objs = [frame, cylinder, crane, hammer, trigger, casing]
for o in objs:
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    smooth(o)

K.unwrap(objs, margin=0.003)
K.bake_all(objs, TEX_DIR, size=2048)
K.collapse_materials(objs, name="Act7Revolver")

# pivôs nos pinos
set_origin(cylinder, (0, 0, CYL_Z * mm))
set_origin(crane, (0, 24.2 * mm, -34.5 * mm))
set_origin(hammer, (0, -36 * mm, -6 * mm))
set_origin(trigger, (0, -14 * mm, -38.5 * mm))
set_origin(casing, (0.1, 0, 0))
# (o tambor NÃO é filho do braço no FBX: com bake_space_transform o filho sai girado 90°; o Unity reparenta)

root = bpy.data.objects.new("Revolver", None); bpy.context.collection.objects.link(root)
for o in (frame, crane, cylinder, hammer, trigger):
    o.parent = root
for name, p in (("Muzzle", (0, 123 * mm, 0)), ("Rear", (0, -21 * mm, 0)), ("Top", (0, 0, 30 * mm)),
                ("GripR", (0, -56 * mm, -74 * mm)), ("GripL", (-14 * mm, -50 * mm, -86 * mm))):
    e = bpy.data.objects.new(name, None); e.empty_display_size = 0.01
    bpy.context.collection.objects.link(e); e.location = p; e.parent = root

os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
K.export_fbx(OUT_FBX)
print(f"REVOLVER OK -> {OUT_FBX}")

# ----------------------------------------------------------------------------------- previews (textura assada)
if PREV_DIR:
    os.makedirs(PREV_DIR, exist_ok=True)
    m = bpy.data.materials["Act7Revolver"]; m.use_nodes = True
    nt = m.node_tree; p = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
    def img(name, nc):
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(TEX_DIR, name + ".png"))
        if nc: n.image.colorspace_settings.name = 'Non-Color'
        return n
    nt.links.new(img("base_color", False).outputs[0], p.inputs['Base Color'])
    nt.links.new(img("roughness", True).outputs[0], p.inputs['Roughness'])
    nt.links.new(img("metallic", True).outputs[0], p.inputs['Metallic'])
    nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(img("normal", True).outputs[0], nm.inputs['Color'])
    nt.links.new(nm.outputs[0], p.inputs['Normal'])
    sc = bpy.context.scene
    sc.cycles.samples = 48; sc.cycles.max_bounces = 6; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1280, 800
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.26, 0.28, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.6
    for loc, en in (((0.3, -0.2, 0.4), 60), ((-0.4, 0.3, 0.2), 25)):
        ld = bpy.data.lights.new("l", 'AREA'); ld.energy = en; ld.size = 0.3
        lo = bpy.data.objects.new("l", ld); sc.collection.objects.link(lo); lo.location = loc
        lo.rotation_euler = (Vector((0, 0.04, -0.03)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    camd = bpy.data.cameras.new("c"); camd.lens = 70
    cam = bpy.data.objects.new("c", camd); sc.collection.objects.link(cam); sc.camera = cam
    casing.hide_render = True
    target = Vector((0, 0.035, -0.035))
    views = {"right": (0.55, 0.03, -0.03), "left": (-0.55, 0.03, -0.03), "front34": (0.25, 0.38, 0.1),
             "rear34": (-0.22, -0.3, 0.12), "fp": (0.06, -0.33, 0.09)}
    for nme, loc in views.items():
        cam.location = loc
        cam.rotation_euler = (target - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(PREV_DIR, nme + ".png")
        bpy.ops.render.render(write_still=True)
    # tambor aberto
    crane.rotation_euler = (0, math.radians(-78), 0)
    cam.location = (-0.3, 0.12, 0.12); cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(PREV_DIR, "open.png"); bpy.ops.render.render(write_still=True)
    print("PREVIEWS OK")
