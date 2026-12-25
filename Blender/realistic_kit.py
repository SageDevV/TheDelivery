"""KIT DE MODELAGEM REALISTA (Blender, background) — pipeline PBR fotográfico triplanar.

Geometria limpa por script + MATERIAIS PBR FOTOGRÁFICOS (projeção BOX triplanar das fotos
contínuas em Assets/_Project/Materials/Highway/Photo/*_base.png + tramas procedurais de tecido,
rede de pesca, corda e plástico amassado + AO nas cavidades, sujeira e musgo subindo do chão,
escorridos de chuva, lascado nas quinas, ferrugem que mascara o metálico e relevo normal forte),
assados (Cycles) em base_color, normal, metallic, roughness, emission.
O Unity lê essas texturas pelo RoadCarModelsSetup.BuildMaterial.

Tudo em metros, Z para cima. Cada peça recebe um material deste kit; no fim, todas as peças são
desembrulhadas juntas (UV smart project, ilhas sem sobreposição) e assadas na mesma textura.
"""
import bpy, bmesh, math, os
from mathutils import Vector

_REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
_PHOTO_DIR = os.path.join(_REPO_ROOT, "Assets", "_Project", "Materials", "Highway", "Photo")

# Luminância linear média medida em cada foto *_base.png (mantém o brilho fiel ao normalizar)
_PHOTO_MEAN_LIN = {
    "asphalt":   0.0848,
    "bark":      0.1803,
    "brick":     0.2494,
    "concrete":  0.2968,
    "dirt":      0.0937,
    "floortile": 0.2143,
    "forest":    0.1141,
    "grass":     0.1919,
    "pavers":    0.2571,
    "plaster":   0.6377,
    "rooftile":  0.0625,
    "taipa":     0.1721,
    "tin":       0.2127,
    "whitewash": 0.4653,
    "wood":      0.2153,
}

_PHOTO_CACHE = {}

# Raio do desgaste nas quinas e alcance da sujeira de canto (m). Feitos para objetos de metros; aparelho pequeno pede WEAR_R .004 e AO_D .05,
# senão a quina vira um halo claro e largo.
WEAR_R = 0.024
AO_D = 0.32

# ----------------------------------------------------------------------------------- cena
def reset_scene():
    global MATS, PARTS, _PHOTO_CACHE
    MATS = {}
    PARTS = []
    _PHOTO_CACHE = {}
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 16
    sc.render.bake.margin = 8

# ----------------------------------------------------------------------------------- nós
def _n(nt, t, x=0, y=0):
    n = nt.nodes.new(t)
    n.location = (x, y)
    return n

def _in(node, ident):
    for s in node.inputs:
        if s.identifier == ident or s.name == ident:
            return s
    raise KeyError(ident)

def _out(node, ident):
    for s in node.outputs:
        if s.identifier == ident or s.name == ident:
            return s
    raise KeyError(ident)

def _mix_color(nt, fac_socket, a, b, blend_type='MIX', clamp_result=False):
    m = _n(nt, 'ShaderNodeMix')
    m.data_type = 'RGBA'
    m.blend_type = blend_type
    m.clamp_result = clamp_result
    if isinstance(fac_socket, (int, float)):
        _in(m, 'Factor_Float').default_value = float(fac_socket)
    else:
        nt.links.new(fac_socket, _in(m, 'Factor_Float'))
    if isinstance(a, tuple): _in(m, 'A_Color').default_value = (*a, 1.0)
    else: nt.links.new(a, _in(m, 'A_Color'))
    if isinstance(b, tuple): _in(m, 'B_Color').default_value = (*b, 1.0)
    else: nt.links.new(b, _in(m, 'B_Color'))
    return _out(m, 'Result_Color')

def _math(nt, op, a, b=None, clamp=False):
    m = _n(nt, 'ShaderNodeMath')
    m.operation = op
    m.use_clamp = clamp
    if isinstance(a, (int, float)): m.inputs[0].default_value = float(a)
    else: nt.links.new(a, m.inputs[0])
    if b is not None:
        if isinstance(b, (int, float)): m.inputs[1].default_value = float(b)
        else: nt.links.new(b, m.inputs[1])
    return m.outputs[0]

def _vscale(nt, vec_socket, scale_val):
    vm = _n(nt, 'ShaderNodeVectorMath')
    vm.operation = 'SCALE'
    if isinstance(vec_socket, tuple): vm.inputs[0].default_value = vec_socket
    else: nt.links.new(vec_socket, vm.inputs[0])
    if isinstance(scale_val, (int, float)): _in(vm, 'Scale').default_value = float(scale_val)
    else: nt.links.new(scale_val, _in(vm, 'Scale'))
    return vm.outputs['Vector']

def _noise(nt, scale, detail=6.0, coord=None, roughness=0.55):
    n = _n(nt, 'ShaderNodeTexNoise')
    _in(n, 'Scale').default_value = scale
    _in(n, 'Detail').default_value = detail
    if 'Roughness' in [s.name for s in n.inputs]:
        _in(n, 'Roughness').default_value = roughness
    if coord is not None: nt.links.new(coord, _in(n, 'Vector'))
    return n

def _load_photo(key):
    if not key:
        return None
    im = _PHOTO_CACHE.get(key)
    if im is not None:
        try:
            _ = im.name
            return im
        except ReferenceError:
            pass
    path = os.path.join(_PHOTO_DIR, f"{key}_base.png")
    if not os.path.isfile(path):
        return None
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = 'sRGB'
    _PHOTO_CACHE[key] = im
    return im

def _photo_box_node(nt, obj_coord, key, scale_xyz, rot_z=0.0):
    im = _load_photo(key)
    if im is None:
        return None, None
    mp = _n(nt, 'ShaderNodeMapping', -950, 200)
    if isinstance(scale_xyz, (int, float)):
        _in(mp, 'Scale').default_value = (scale_xyz, scale_xyz, scale_xyz)
    else:
        _in(mp, 'Scale').default_value = scale_xyz
    if rot_z != 0.0:
        _in(mp, 'Rotation').default_value = (0.0, 0.0, rot_z)
    nt.links.new(obj_coord, _in(mp, 'Vector'))
    tx = _n(nt, 'ShaderNodeTexImage', -750, 200)
    tx.image = im
    tx.projection = 'BOX'
    tx.projection_blend = 0.25
    tx.extension = 'REPEAT'
    tx.interpolation = 'Cubic'
    nt.links.new(mp.outputs[0], _in(tx, 'Vector'))
    bw = _n(nt, 'ShaderNodeRGBToBW', -560, 120)
    nt.links.new(tx.outputs['Color'], _in(bw, 'Color'))
    return tx.outputs['Color'], bw.outputs['Val']

def _weave_signal(nt, obj_coord, style):
    """Gera padrão de trama/fibra/amassado (0..1) para tecidos, rede de pesca, corda e saco plástico."""
    if style == 'cloth':
        w1 = _n(nt, 'ShaderNodeTexWave'); w1.wave_type = 'BANDS'; w1.bands_direction = 'X'
        _in(w1, 'Scale').default_value = 95.0; _in(w1, 'Distortion').default_value = 1.4; _in(w1, 'Detail').default_value = 2.0
        nt.links.new(obj_coord, _in(w1, 'Vector'))
        w2 = _n(nt, 'ShaderNodeTexWave'); w2.wave_type = 'BANDS'; w2.bands_direction = 'Y'
        _in(w2, 'Scale').default_value = 95.0; _in(w2, 'Distortion').default_value = 1.4; _in(w2, 'Detail').default_value = 2.0
        nt.links.new(obj_coord, _in(w2, 'Vector'))
        w3 = _n(nt, 'ShaderNodeTexWave'); w3.wave_type = 'BANDS'; w3.bands_direction = 'Z'
        _in(w3, 'Scale').default_value = 95.0; _in(w3, 'Distortion').default_value = 1.4; _in(w3, 'Detail').default_value = 2.0
        nt.links.new(obj_coord, _in(w3, 'Vector'))
        ab = _math(nt, 'ADD', w1.outputs['Fac'], w2.outputs['Fac'])
        abc = _math(nt, 'MULTIPLY', _math(nt, 'ADD', ab, w3.outputs['Fac']), 0.333, clamp=True)
        return abc
    if style == 'burlap':
        w1 = _n(nt, 'ShaderNodeTexWave'); w1.wave_type = 'BANDS'; w1.bands_direction = 'X'
        _in(w1, 'Scale').default_value = 48.0; _in(w1, 'Distortion').default_value = 2.8; _in(w1, 'Detail').default_value = 3.0
        nt.links.new(obj_coord, _in(w1, 'Vector'))
        w2 = _n(nt, 'ShaderNodeTexWave'); w2.wave_type = 'BANDS'; w2.bands_direction = 'Z'
        _in(w2, 'Scale').default_value = 48.0; _in(w2, 'Distortion').default_value = 2.8; _in(w2, 'Detail').default_value = 3.0
        nt.links.new(obj_coord, _in(w2, 'Vector'))
        return _math(nt, 'MULTIPLY', _math(nt, 'ADD', w1.outputs['Fac'], w2.outputs['Fac']), 0.5, clamp=True)
    if style == 'net':
        # Malha em losango de rede de pesca: 2 ondas diagonais cruzadas -> fios claros e vãos fundos escuros
        mp1 = _n(nt, 'ShaderNodeMapping'); _in(mp1, 'Rotation').default_value = (0.0, math.radians(45.0), 0.0)
        nt.links.new(obj_coord, _in(mp1, 'Vector'))
        w1 = _n(nt, 'ShaderNodeTexWave'); w1.wave_type = 'BANDS'; w1.bands_direction = 'X'
        _in(w1, 'Scale').default_value = 22.0; _in(w1, 'Distortion').default_value = 2.6; _in(w1, 'Detail').default_value = 2.0
        nt.links.new(mp1.outputs[0], _in(w1, 'Vector'))
        mp2 = _n(nt, 'ShaderNodeMapping'); _in(mp2, 'Rotation').default_value = (0.0, math.radians(-45.0), 0.0)
        nt.links.new(obj_coord, _in(mp2, 'Vector'))
        w2 = _n(nt, 'ShaderNodeTexWave'); w2.wave_type = 'BANDS'; w2.bands_direction = 'X'
        _in(w2, 'Scale').default_value = 22.0; _in(w2, 'Distortion').default_value = 2.6; _in(w2, 'Detail').default_value = 2.0
        nt.links.new(mp2.outputs[0], _in(w2, 'Vector'))
        # Fios = picos (> 0.68), buracos = vales
        s1 = _math(nt, 'POWER', w1.outputs['Fac'], 2.4, clamp=True)
        s2 = _math(nt, 'POWER', w2.outputs['Fac'], 2.4, clamp=True)
        return _math(nt, 'MAXIMUM', s1, s2, clamp=True)
    if style == 'rope':
        w = _n(nt, 'ShaderNodeTexWave'); w.wave_type = 'BANDS'; w.bands_direction = 'DIAGONAL'
        _in(w, 'Scale').default_value = 46.0; _in(w, 'Distortion').default_value = 4.2; _in(w, 'Detail').default_value = 4.0
        nt.links.new(obj_coord, _in(w, 'Vector'))
        return w.outputs['Fac']
    if style == 'crinkle':
        n1 = _noise(nt, 8.5, 4.0, obj_coord, roughness=0.45)
        n2 = _noise(nt, 26.0, 6.0, obj_coord, roughness=0.6)
        v = _n(nt, 'ShaderNodeTexVoronoi'); _in(v, 'Scale').default_value = 13.0
        nt.links.new(obj_coord, _in(v, 'Vector'))
        c = _math(nt, 'ADD', _math(nt, 'MULTIPLY', n1.outputs['Fac'], 0.45), _math(nt, 'MULTIPLY', v.outputs['Distance'], 0.35))
        return _math(nt, 'ADD', c, _math(nt, 'MULTIPLY', n2.outputs['Fac'], 0.25), clamp=True)
    return None

def _photo_profile(name, base, rough, metal, wood, rust, emission):
    """Classifica automaticamente cada material para escolher a melhor foto contínua, escala em metros,
    força de detalhe/cor, trama extra e intensidade de relevo normal."""
    n = name.lower()
    if emission is not None or any(k in n for k in ("led", "lamp", "display", "mirror", "water", "coffee", "ember")):
        return None
    if any(k in n for k in ("darkglass", "glass", "solarglass")):
        return dict(photo="plaster", scale=1.6, detail=0.14, rgb=0.04, bump_s=0.06, bump_d=0.002, moss=0.0, ao_min=0.15)
    if any(k in n for k in ("ink", "gap")) and not any(k in n for k in ("fade", "stencil")):
        return dict(photo="plaster", scale=2.4, detail=0.14, rgb=0.0, bump_s=0.10, bump_d=0.002, moss=0.0, ao_min=0.10)
    if any(k in n for k in ("inkfade", "inkred", "stencil")):
        return dict(photo="plaster", scale=1.8, detail=0.48, rgb=0.10, bump_s=0.30, bump_d=0.004, moss=0.0, ao_min=0.25)
    if "paper" in n or "gauge" in n:
        return dict(photo="whitewash", scale=2.2, detail=0.30, rgb=0.08, bump_s=0.22, bump_d=0.003, moss=0.0, ao_min=0.22)
    # Rede de pesca
    if "net" in n:
        return dict(photo="taipa", scale=1.5, detail=0.42, rgb=0.16, bump_s=0.72, bump_d=0.011, weave="net", weave_col=0.78, moss=0.18, ao_min=0.38)
    # Corda / palha / capacho / cortiça
    if any(k in n for k in ("rope", "straw", "twine")):
        return dict(photo="bark", scale=2.2, detail=0.68, rgb=0.26, bump_s=0.70, bump_d=0.010, weave="rope", weave_col=0.38, moss=0.15, ao_min=0.38)
    if any(k in n for k in ("doormat", "cork", "cementbag", "sack", "tarp")):
        return dict(photo="taipa", scale=1.6, detail=0.62, rgb=0.22, bump_s=0.64, bump_d=0.009, weave="burlap", weave_col=0.32, moss=0.20, ao_min=0.42)
    # Tecidos (rede de dormir, colchão, roupas, estofado)
    if any(k in n for k in ("hammock", "mattress", "cloth", "seat")):
        return dict(photo="plaster", scale=1.4, detail=0.52, rgb=0.14, bump_s=0.58, bump_d=0.007, weave="cloth", weave_col=0.30, moss=0.18, ao_min=0.40)
    # Saco de lixo (plástico preto enrugado, sem lama marrom por cima)
    if "trashbag" in n or n == "bag":
        return dict(photo="asphalt", scale=2.0, detail=0.28, rgb=0.05, bump_s=0.72, bump_d=0.010, weave="crinkle", weave_col=0.18, moss=0.0, ao_min=0.22, dark_dirt=True)
    # Casca / estacas / postes de eucalipto
    if any(k in n for k in ("bark", "post")):
        return dict(photo="bark", scale=1.15, detail=0.92, rgb=0.46, bump_s=0.82, bump_d=0.016, moss=0.42, ao_min=0.45)
    # Madeira / tábuas / venezianas / caixotes / letreiro
    if wood or any(k in n for k in ("plank", "wood", "logend", "shutter", "signboard", "crate", "bench")):
        painted = any(k in n for k in ("shutter", "blue", "green", "sign"))
        sc = 1.65 if "logend" in n else 0.92
        return dict(photo="wood", scale=sc, detail=0.78 if not painted else 0.70, rgb=0.38 if not painted else 0.16,
                    bump_s=0.68, bump_d=0.011, moss=0.32, ao_min=0.40)
    # Tijolo / telha / barro / cerâmica rústica
    if "rooftile" in n:
        return dict(photo="rooftile", scale=1.05, detail=0.84, rgb=0.42, bump_s=0.72, bump_d=0.013, moss=0.30, ao_min=0.42)
    if "brick" in n:
        return dict(photo="brick", scale=1.0, detail=0.86, rgb=0.44, bump_s=0.72, bump_d=0.013, moss=0.35, ao_min=0.42)
    if "clay" in n:
        return dict(photo="taipa", scale=1.35, detail=0.82, rgb=0.36, bump_s=0.66, bump_d=0.011, moss=0.30, ao_min=0.42)
    # Pedra / rocha / calçamento
    if any(k in n for k in ("rock", "flagstone", "stone")):
        return dict(photo="pavers", scale=1.35, detail=0.88, rgb=0.44, bump_s=0.76, bump_d=0.015, moss=0.45, ao_min=0.48)
    # Concreto / muro baixo / bloco / brita / granito / cimento
    if any(k in n for k in ("concrete", "block", "wallold", "plinth", "cementdust")):
        return dict(photo="concrete", scale=0.88, detail=0.86, rgb=0.42, bump_s=0.72, bump_d=0.013, moss=0.48, ao_min=0.48)
    if any(k in n for k in ("gravel", "granite")):
        return dict(photo="asphalt", scale=1.5, detail=0.82, rgb=0.36, bump_s=0.72, bump_d=0.012, moss=0.20, ao_min=0.40)
    # Reboco / caiação
    if any(k in n for k in ("plaster", "whitewash", "shelterwall")):
        ph = "whitewash" if ("white" in n or (base[0] + base[1] + base[2]) / 3.0 > 0.48) else "plaster"
        return dict(photo=ph, scale=0.85, detail=0.82, rgb=0.38, bump_s=0.64, bump_d=0.011, moss=0.42, ao_min=0.45)
    # Terra / areia / fuligem / pneu / borracha / asfalto / óleo
    if any(k in n for k in ("soil", "sand")):
        return dict(photo="dirt", scale=1.45, detail=0.86, rgb=0.44, bump_s=0.74, bump_d=0.012, moss=0.15, ao_min=0.42)
    if any(k in n for k in ("tire", "rubber", "asphalt", "soot", "oil")):
        bs = 0.28 if "oil" in n else 0.70
        return dict(photo="asphalt", scale=1.6, detail=0.76, rgb=0.28, bump_s=bs, bump_d=0.010, moss=0.10, ao_min=0.38)
    # Chapas onduladas / zinco / tambores / transformador (usa foto de telha metálica ondulada 'tin')
    if any(k in n for k in ("tin", "rustyiron", "drum", "transformer", "fallensheet")):
        return dict(photo="tin", scale=1.10, detail=0.72, rgb=0.34, bump_s=0.58, bump_d=0.009, moss=0.18, ao_min=0.38)
    # Metais pintados lisos / lataria automotiva / armários / gerador / portões / torre / placas (SEM ondulação de zinco!)
    if any(k in n for k in ("paint", "cabinet", "steeldoor", "genyel", "gate", "bike", "gas", "tower", "hydrant",
                            "play", "signalu", "film", "signyel", "signwhite", "signred", "streetblue", "radome",
                            "extred", "tankgreen", "tankblue", "watertank", "jerrycan")):
        is_car = (n == "paint")
        is_sign = any(k in n for k in ("film", "sign"))
        return dict(photo="plaster", scale=1.35 if not is_car else 1.15,
                    detail=0.28 if is_car else (0.34 if is_sign else 0.42),
                    rgb=0.06 if (is_car or is_sign) else 0.12,
                    bump_s=0.22 if is_car else (0.24 if is_sign else 0.34),
                    bump_d=0.004 if (is_car or is_sign) else 0.006,
                    moss=0.0 if (is_car or is_sign) else 0.14, ao_min=0.30 if is_sign else 0.36, micro_bump=0.18)
    # Metais crus / galvanizado / ferro / aço / alumínio / cobre / latão / cromado / arame / grade (textura granular fina, sem ondulação!)
    if any(k in n for k in ("galv", "iron", "steel", "alu", "brass", "chrome", "copper", "metal", "wire", "grating", "mesh")) or metal >= 0.25 or rust >= 0.2:
        return dict(photo="concrete", scale=1.75, detail=0.52, rgb=0.18, bump_s=0.42, bump_d=0.007, moss=0.12, ao_min=0.36, micro_bump=0.22)
    # Cerâmica / porcelana
    if any(k in n for k in ("ceramic", "porcelain", "mug")):
        return dict(photo="plaster", scale=1.8, detail=0.30, rgb=0.08, bump_s=0.22, bump_d=0.003, moss=0.0, ao_min=0.28)
    # Plásticos externos / fibra / boias / galão / cadeiras / baldes / caixa d'água / lixeiras / tintas
    return dict(photo="plaster", scale=1.25, detail=0.62, rgb=0.22, bump_s=0.46, bump_d=0.011, moss=0.26, ao_min=0.38, micro_bump=0.35)

MATS = {}

def material(name, base, rough=0.5, metal=0.0, *, dirt=0.0, dirt_color=(0.14, 0.11, 0.08), ground_dirt=0.0,
             wear=0.0, wear_color=(0.45, 0.45, 0.45), rust=0.0, color_var=0.06, rough_var=0.12,
             bump=0.0, bump_scale=40.0, seams=None, wood=False, emission=None, emission_strength=0.0,
             streaks=0.0):
    """Material PBR fotográfico triplanar + desgaste procedural.
    dirt = cavidades (AO); ground_dirt = sujeira/musgo que sobe do chão; wear = pintura lascada nas quinas;
    rust = manchas de ferrugem (reduz metálico e sobe rugosidade); seams = emendas; streaks = escorridos."""
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = _n(nt, 'ShaderNodeOutputMaterial', 1200, 0)
    bsdf = _n(nt, 'ShaderNodeBsdfPrincipled', 900, 0)
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    tc = _n(nt, 'ShaderNodeTexCoord', -1400, 0)
    obj = tc.outputs['Object']
    sep = _n(nt, 'ShaderNodeSeparateXYZ', -1200, -350)
    nt.links.new(obj, sep.inputs[0])

    prof = _photo_profile(name, base, rough, metal, wood, rust, emission)

    # Cor base + macro-manchas orgânicas (quebra grandes planos lisos)
    col = (base[0], base[1], base[2])
    var = _noise(nt, 2.2, 5.0, obj, roughness=0.65)
    eff_cvar = max(color_var, 0.10 if prof is not None else color_var)
    fac = _math(nt, 'MULTIPLY', var.outputs['Fac'], min(0.85, eff_cvar * 2.2), clamp=True)
    darker = (base[0] * 0.68, base[1] * 0.68, base[2] * 0.66)
    color = _mix_color(nt, fac, col, darker)

    photo_norm_bw = None
    weave_val = None
    photo_gain_sock = None

    # ---- TEXTURA FOTOGRÁFICA TRIPLANAR (BOX projection em metros reais)
    if prof is not None:
        p_col, p_bw = _photo_box_node(nt, obj, prof["photo"], prof["scale"])
        if p_col is not None:
            mean_lin = _PHOTO_MEAN_LIN.get(prof["photo"], 0.22)
            # Luminância normalizada centrada em 1.0 (mantém brilho fiel mas esculpe grão/poros/veios)
            norm = _math(nt, 'DIVIDE', p_bw, mean_lin)
            norm = _math(nt, 'MINIMUM', _math(nt, 'MAXIMUM', norm, 0.22), 1.95)
            photo_norm_bw = norm
            # Gain = 1 + (norm - 1) * detail_strength
            delta = _math(nt, 'SUBTRACT', norm, 1.0)
            gain = _math(nt, 'ADD', 1.0, _math(nt, 'MULTIPLY', delta, prof["detail"]))
            gain = _math(nt, 'MINIMUM', _math(nt, 'MAXIMUM', gain, 0.28), 1.75)
            photo_gain_sock = gain
            color = _vscale(nt, color, gain)
            # Mistura sutil de cor real da foto calibrada pela luminância do material (micro-matizes reais)
            if prof["rgb"] > 0.0:
                base_lum = max(0.025, 0.2126 * base[0] + 0.7152 * base[1] + 0.0722 * base[2])
                matched_rgb = _vscale(nt, p_col, base_lum / mean_lin)
                color = _mix_color(nt, prof["rgb"], color, matched_rgb, clamp_result=True)

        # Trama de tecido / rede de pesca / corda / estopa / saco amassado
        if prof.get("weave"):
            weave_val = _weave_signal(nt, obj, prof["weave"])
            if weave_val is not None:
                wc = prof.get("weave_col", 0.30)
                if prof["weave"] == "net":
                    # Rede de pesca: vãos fundos muito escuros entre os nós da trama em losango
                    hole_col = (base[0] * 0.14, base[1] * 0.16, base[2] * 0.16)
                    strand_col = (min(1.0, base[0] * 1.35), min(1.0, base[1] * 1.32), min(1.0, base[2] * 1.25))
                    net_c = _mix_color(nt, weave_val, hole_col, strand_col)
                    color = _mix_color(nt, wc, color, net_c)
                else:
                    w_gain = _math(nt, 'ADD', 1.0 - wc * 0.55, _math(nt, 'MULTIPLY', weave_val, wc * 1.1))
                    color = _vscale(nt, color, w_gain)

    # Madeira: veio adicional longitudinal suave quando wood=True
    if wood:
        w = _n(nt, 'ShaderNodeTexWave')
        w.wave_type = 'BANDS'
        w.bands_direction = 'X'
        _in(w, 'Scale').default_value = 7.5
        _in(w, 'Distortion').default_value = 8.5
        _in(w, 'Detail').default_value = 4.0
        nt.links.new(obj, _in(w, 'Vector'))
        color = _mix_color(nt, _math(nt, 'MULTIPLY', w.outputs['Fac'], 0.30), color, (base[0] * 0.55, base[1] * 0.48, base[2] * 0.42))

    dirt_mask = None
    eff_dirt = max(dirt, prof["ao_min"] if prof is not None else 0.0)
    eff_ground = ground_dirt
    if prof is not None and eff_ground == 0.0 and prof.get("moss", 0.0) > 0.25:
        eff_ground = 0.25

    # Sujeira/musgo/escorridos HERDAM a micro-estrutura fotográfica (jamais viram manchas lisas chapadas sobre concreto/madeira!)
    eff_dirt_col = (0.025, 0.025, 0.028) if (prof is not None and prof.get("dark_dirt")) else dirt_color
    tex_dirt_col = _vscale(nt, eff_dirt_col, photo_gain_sock) if photo_gain_sock is not None else eff_dirt_col
    tex_moss_col = _vscale(nt, (0.055, 0.075, 0.036), photo_gain_sock) if photo_gain_sock is not None else (0.055, 0.075, 0.036)

    # Sujeira nas cavidades (AO) + respingo/musgo subindo do chão + ruído
    if eff_dirt > 0 or eff_ground > 0:
        ao = _n(nt, 'ShaderNodeAmbientOcclusion', -600, 350)
        ao.samples = 8
        _in(ao, 'Distance').default_value = AO_D
        cav = _math(nt, 'SUBTRACT', 1.0, ao.outputs['AO'])
        cav = _math(nt, 'MULTIPLY', cav, 1.9 * eff_dirt)
        z = sep.outputs['Z']
        h = _math(nt, 'SUBTRACT', 1.0, _math(nt, 'DIVIDE', z, 0.85))
        h = _math(nt, 'MAXIMUM', h, 0.0)
        h = _math(nt, 'MULTIPLY', h, eff_ground)
        nz = _noise(nt, 11.0, 8.0, obj, roughness=0.68)
        n2 = _math(nt, 'MULTIPLY', nz.outputs['Fac'], 1.35)
        mask = _math(nt, 'ADD', cav, h)
        mask = _math(nt, 'MINIMUM', _math(nt, 'MULTIPLY', mask, n2, clamp=True), 0.76)
        dirt_mask = mask
        color = _mix_color(nt, mask, color, tex_dirt_col)

        # Musgo / limo úmido costeiro junto ao chão (Z < 0.45 m) em superfícies porosas
        if prof is not None and prof.get("moss", 0.0) > 0.0 and eff_ground > 0.15:
            mh = _math(nt, 'SUBTRACT', 1.0, _math(nt, 'DIVIDE', z, 0.48))
            mh = _math(nt, 'MAXIMUM', mh, 0.0)
            mn = _noise(nt, 6.5, 8.0, obj, roughness=0.72)
            mm = _math(nt, 'SUBTRACT', mn.outputs['Fac'], 0.42)
            mm = _math(nt, 'MULTIPLY', _math(nt, 'MAXIMUM', mm, 0.0), 3.2 * prof["moss"] * eff_ground)
            mm = _math(nt, 'MINIMUM', _math(nt, 'MULTIPLY', mm, mh, clamp=True), 0.72)
            color = _mix_color(nt, mm, color, tex_moss_col)
            dirt_mask = _math(nt, 'MAXIMUM', dirt_mask, mm)

    # Escorridos verticais (chuva/fuligem)
    eff_streaks = streaks
    if prof is not None and eff_streaks == 0.0 and rough >= 0.40 and metal < 0.9:
        eff_streaks = 0.16
    if eff_streaks > 0:
        st = _n(nt, 'ShaderNodeTexNoise')
        _in(st, 'Scale').default_value = 1.0
        _in(st, 'Detail').default_value = 4.0
        mp = _n(nt, 'ShaderNodeMapping')
        _in(mp, 'Scale').default_value = (15.0, 15.0, 0.55)
        nt.links.new(obj, _in(mp, 'Vector'))
        nt.links.new(mp.outputs[0], _in(st, 'Vector'))
        sm = _math(nt, 'SUBTRACT', st.outputs['Fac'], 0.52)
        sm = _math(nt, 'MINIMUM', _math(nt, 'MULTIPLY', _math(nt, 'MAXIMUM', sm, 0.0), 2.5 * eff_streaks, clamp=True), 0.68)
        color = _mix_color(nt, sm, color, tex_dirt_col)
        dirt_mask = sm if dirt_mask is None else _math(nt, 'MAXIMUM', dirt_mask, _math(nt, 'MULTIPLY', sm, 0.7))

    # Pintura lascada nas quinas (Bevel x normal)
    if wear > 0:
        bv = _n(nt, 'ShaderNodeBevel', -600, -500)
        bv.samples = 6
        _in(bv, 'Radius').default_value = WEAR_R
        geo = _n(nt, 'ShaderNodeNewGeometry', -600, -700)
        dot = _n(nt, 'ShaderNodeVectorMath', -400, -600)
        dot.operation = 'DOT_PRODUCT'
        nt.links.new(bv.outputs['Normal'], dot.inputs[0])
        nt.links.new(geo.outputs['Normal'], dot.inputs[1])
        edge = _math(nt, 'SUBTRACT', 1.0, dot.outputs['Value'])
        edge = _math(nt, 'MULTIPLY', edge, 25.0)
        en = _noise(nt, 22.0, 10.0, obj)
        edge = _math(nt, 'MULTIPLY', edge, _math(nt, 'MULTIPLY', en.outputs['Fac'], 1.6))
        edge = _math(nt, 'MULTIPLY', edge, wear, clamp=True)
        edge = _math(nt, 'GREATER_THAN', edge, 0.45)
        color = _mix_color(nt, edge, color, wear_color)

    # Ferrugem em manchas orgânicas (mais forte perto do chão e em frestas)
    rust_mask = None
    if rust > 0:
        rn1 = _noise(nt, 5.5, 10.0, obj, roughness=0.72)
        rn2 = _noise(nt, 19.0, 8.0, obj, roughness=0.65)
        rn_mix = _math(nt, 'ADD', _math(nt, 'MULTIPLY', rn1.outputs['Fac'], 0.7), _math(nt, 'MULTIPLY', rn2.outputs['Fac'], 0.3))
        rm = _math(nt, 'SUBTRACT', rn_mix, 0.52)
        rm = _math(nt, 'MULTIPLY', _math(nt, 'MAXIMUM', rm, 0.0), 5.2 * rust, clamp=True)
        low = _math(nt, 'SUBTRACT', 1.0, _math(nt, 'DIVIDE', sep.outputs['Z'], 1.6))
        rm = _math(nt, 'MULTIPLY', rm, _math(nt, 'MAXIMUM', low, 0.32), clamp=True)
        rust_col = _mix_color(nt, rn2.outputs['Fac'], (0.16, 0.055, 0.020), (0.34, 0.13, 0.042))
        color = _mix_color(nt, rm, color, rust_col)
        rust_mask = rm
        dirt_mask = rm if dirt_mask is None else _math(nt, 'MAXIMUM', dirt_mask, rm)

    # Emendas de chapa / fiadas: linhas finas escuras + sulco no relevo
    seam_mask = None
    if seams:
        axis, spacing = seams
        comp = {'X': sep.outputs['X'], 'Y': sep.outputs['Y'], 'Z': sep.outputs['Z']}[axis]
        f = _math(nt, 'DIVIDE', comp, spacing)
        f = _math(nt, 'FRACT', f)
        d = _math(nt, 'ABSOLUTE', _math(nt, 'SUBTRACT', f, 0.5))
        seam_mask = _math(nt, 'GREATER_THAN', d, 0.5 - 0.006 / spacing * 1.0)
        color = _mix_color(nt, _math(nt, 'MULTIPLY', seam_mask, 0.55), color, (0.04, 0.04, 0.04))

    nt.links.new(color, bsdf.inputs['Base Color'])

    # ---- RUGOSIDADE DINÂMICA (dirigida por foto + sujeira + ferrugem + ruído — NUNCA chapada!)
    rv = _noise(nt, 8.0, 6.0, obj, roughness=0.65)
    eff_rvar = max(rough_var, 0.24 if prof is not None else rough_var)
    rs = _math(nt, 'ADD', rough - eff_rvar * 0.5, _math(nt, 'MULTIPLY', rv.outputs['Fac'], eff_rvar))
    if photo_norm_bw is not None:
        # Frestas escuras da foto ficam mais foscas; ressaltos claros pegam micro-brilho
        inv_p = _math(nt, 'SUBTRACT', 1.0, _math(nt, 'MULTIPLY', photo_norm_bw, 0.5, clamp=True))
        rs = _math(nt, 'ADD', rs, _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', inv_p, 0.5), 0.34))
    if dirt_mask is not None:
        rs = _math(nt, 'ADD', rs, _math(nt, 'MULTIPLY', dirt_mask, 0.38))
    if rust_mask is not None:
        rs = _math(nt, 'MAXIMUM', rs, _math(nt, 'MULTIPLY', rust_mask, 0.92))
    rs = _math(nt, 'MINIMUM', _math(nt, 'MAXIMUM', rs, 0.06), 1.0)
    nt.links.new(rs, bsdf.inputs['Roughness'])

    # ---- METÁLICO MASCARADO (ferrugem e sujeira tiram o brilho metálico real)
    if metal > 0.0:
        ms = metal
        if rust_mask is not None:
            ms = _math(nt, 'MULTIPLY', ms, _math(nt, 'SUBTRACT', 1.0, _math(nt, 'MULTIPLY', rust_mask, 0.92, clamp=True)), clamp=True)
        if dirt_mask is not None:
            ms = _math(nt, 'MULTIPLY', ms, _math(nt, 'SUBTRACT', 1.0, _math(nt, 'MULTIPLY', dirt_mask, 0.65, clamp=True)), clamp=True)
        if isinstance(ms, (int, float)):
            bsdf.inputs['Metallic'].default_value = ms
        else:
            nt.links.new(ms, bsdf.inputs['Metallic'])
    else:
        bsdf.inputs['Metallic'].default_value = 0.0

    # ---- RELEVO NORMAL FOTOGRÁFICO + MICRO-GRÃO + TRAMA + EMENDAS
    height = None
    bump_strength = 0.50
    bump_dist = 0.006
    if photo_norm_bw is not None and prof is not None and prof["bump_s"] > 0.0:
        height = _math(nt, 'MULTIPLY', photo_norm_bw, 0.65)
        bump_strength = prof["bump_s"]
        bump_dist = prof["bump_d"]
    if prof is not None and prof.get("micro_bump", 0.0) > 0.0:
        mbn = _noise(nt, 38.0, 10.0, obj, roughness=0.68)
        mbh = _math(nt, 'MULTIPLY', mbn.outputs['Fac'], prof["micro_bump"])
        height = mbh if height is None else _math(nt, 'ADD', height, mbh)
    if weave_val is not None:
        wh = _math(nt, 'MULTIPLY', weave_val, 0.70)
        height = wh if height is None else _math(nt, 'ADD', height, wh)
    if bump > 0:
        bn = _noise(nt, bump_scale, 10.0, obj, roughness=0.65)
        bh = _math(nt, 'MULTIPLY', bn.outputs['Fac'], bump * 0.55)
        height = bh if height is None else _math(nt, 'ADD', height, bh)
    if rust_mask is not None:
        rn_b = _noise(nt, 55.0, 8.0, obj, roughness=0.7)
        rh = _math(nt, 'MULTIPLY', _math(nt, 'MULTIPLY', rust_mask, rn_b.outputs['Fac']), 0.5)
        height = rh if height is None else _math(nt, 'ADD', height, rh)
    if seam_mask is not None:
        sh = _math(nt, 'MULTIPLY', seam_mask, -0.65)
        height = sh if height is None else _math(nt, 'ADD', height, sh)
    if height is not None:
        b = _n(nt, 'ShaderNodeBump', 550, -400)
        _in(b, 'Strength').default_value = min(1.0, bump_strength)
        _in(b, 'Distance').default_value = bump_dist
        nt.links.new(height, _in(b, 'Height'))
        nt.links.new(b.outputs['Normal'], bsdf.inputs['Normal'])

    if emission is not None:
        bsdf.inputs['Emission Color'].default_value = (*emission, 1.0)
        bsdf.inputs['Emission Strength'].default_value = emission_strength
    MATS[name] = m
    return m

# ----------------------------------------------------------------------------------- geometria
PARTS = []

def _finish(ob, mat):
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    PARTS.append(ob)
    return ob

def box(x0, x1, y0, y1, z0, z1, mat, bevel=0.0, segments=2):
    me = bpy.data.meshes.new("p")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x = (x0 + x1) / 2 + v.co.x * (x1 - x0)
        v.co.y = (y0 + y1) / 2 + v.co.y * (y1 - y0)
        v.co.z = (z0 + z1) / 2 + v.co.z * (z1 - z0)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segments, affect='EDGES')
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("p", me)
    bpy.context.collection.objects.link(ob)
    return _finish(ob, mat)

def cyl(x, y, z, r, depth, mat, axis='Z', verts=16, bevel=0.0):
    rot = {'Z': (0, 0, 0), 'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=(x, y, z), rotation=rot)
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        mod = ob.modifiers.new("b", 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return _finish(ob, mat)

def text(s, x, y, z, size, mat, rot=(math.pi / 2, 0, -math.pi / 2), extrude=0.004, align='CENTER'):
    """Texto em malha. rot padrão: de pé, lendo para quem olha do -X para o +X... ajuste por chamada."""
    bpy.ops.object.text_add(location=(x, y, z), rotation=rot)
    ob = bpy.context.active_object
    ob.data.body = s
    ob.data.size = size
    ob.data.extrude = extrude
    ob.data.align_x = align
    ob.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    ob = bpy.context.active_object
    return _finish(ob, mat)

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = name
    ob.data.name = name
    return ob

# ----------------------------------------------------------------------------------- bake
def _principled(m):
    for n in m.node_tree.nodes:
        if n.type == 'BSDF_PRINCIPLED': return n
    return None

def _source(nt, sock):
    """Saída ligada a um input do Principled, ou um nó de valor/cor com o default."""
    if sock.is_linked:
        return sock.links[0].from_socket
    if sock.type == 'RGBA':
        n = nt.nodes.new('ShaderNodeRGB'); n.outputs[0].default_value = sock.default_value
    else:
        n = nt.nodes.new('ShaderNodeValue'); n.outputs[0].default_value = sock.default_value
    return n.outputs[0]

def unwrap(objs, margin=0.006):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.0, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')

def bake_all(objs, out_dir, size=2048):
    out_dir = os.path.abspath(out_dir)
    os.makedirs(out_dir, exist_ok=True)
    sc = bpy.context.scene
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 0
    mats = {m for o in objs for m in o.data.materials if m}
    imgs = {}
    def target(name, non_color):
        im = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
        if non_color: im.colorspace_settings.name = 'Non-Color'
        imgs[name] = im
        for m in mats:
            nt = m.node_tree
            for n in [n for n in nt.nodes if n.name == "__bake"]: nt.nodes.remove(n)
            tn = nt.nodes.new('ShaderNodeTexImage'); tn.name = "__bake"; tn.image = im
            nt.nodes.active = tn
        return im
    def select():
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]

    # Canais escalares/cor: liga a fonte do input do Principled numa Emissão e assa EMIT.
    def emit_pass(name, input_name, non_color, samples, strength_from=None):
        sc.cycles.samples = samples
        im = target(name, non_color)
        saved = []
        for m in mats:
            nt = m.node_tree
            p = _principled(m)
            out = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
            em = nt.nodes.new('ShaderNodeEmission'); em.name = "__em"
            src = _source(nt, p.inputs[input_name])
            nt.links.new(src, em.inputs['Color'])
            if strength_from:
                em.inputs['Strength'].default_value = min(1.0, p.inputs[strength_from].default_value)
            nt.links.new(em.outputs[0], out.inputs['Surface'])
            saved.append((nt, p, out, em))
        select()
        bpy.ops.object.bake(type='EMIT')
        for nt, p, out, em in saved:
            nt.links.new(p.outputs[0], out.inputs['Surface'])
            nt.nodes.remove(em)
        im.filepath_raw = os.path.join(out_dir, name + ".png"); im.file_format = 'PNG'; im.save()

    emit_pass("base_color", 'Base Color', False, samples=6)
    emit_pass("roughness", 'Roughness', True, samples=4)
    emit_pass("metallic", 'Metallic', True, samples=4)
    emit_pass("emission", 'Emission Color', False, samples=1, strength_from='Emission Strength')
    # Normal (tangente) com o relevo do Principled (passada analítica: 2 samples = idêntico e 8x mais rápido)
    sc.cycles.samples = 2
    im = target("normal", True)
    select()
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    im.filepath_raw = os.path.join(out_dir, "normal.png"); im.file_format = 'PNG'; im.save()

def collapse_materials(objs, name="Baked"):
    """Depois do bake: um ÚNICO material em todas as faces. Sem isso o FBX sai com uma submalha por
    material do Blender e o Unity só aplica a textura assada no primeiro slot (o resto fica cinza)."""
    m = bpy.data.materials.new(name)
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(m)
        for p in o.data.polygons:
            p.material_index = 0

def export_fbx(path):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP',
                             embed_textures=False, bake_space_transform=True)


def orient(ob, samples=14, seed=1):
    """Vira para fora cada pedaço solto da peça: vale o lado de onde se enxerga (raios que escapam). O Blender desenha os dois lados e esconde
    a face virada; a Unity não a desenha. Serve também para funis e molduras, cujo lado certo é o de dentro."""
    from mathutils.bvhtree import BVHTree
    import random as _r
    g = _r.Random(seed); bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update(); bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(bm, epsilon=0.0)
    size = max((v.co - bm.verts[:][0].co).length for v in bm.verts) * 2; seen = [False] * len(bm.faces); turned = 0; flip = []
    dirs = [Vector((g.gauss(0, 1), g.gauss(0, 1), g.gauss(0, 1))).normalized() for _ in range(64)]
    for f0 in bm.faces:
        if seen[f0.index]: continue
        isl = []; st = [f0]; seen[f0.index] = True
        while st:
            f = st.pop(); isl.append(f)
            for e in f.edges:
                for k in e.link_faces:
                    if not seen[k.index]: seen[k.index] = True; st.append(k)
        pick = isl if len(isl) <= samples else g.sample(isl, samples); vote = 0.0
        for f in pick:
            c = f.calc_center_median(); n = f.normal; w = f.calc_area() ** .5
            for s in (1, -1):
                o = c + n * (s * 2e-5); op = 0
                for d in g.sample(dirs, 12):
                    d = d if d.dot(n) * s > 0 else -d
                    if tree.ray_cast(o, d, size)[0] is None: op += 1
                vote += s * op * w
        if vote < 0: flip += isl; turned += 1
    if flip: bmesh.ops.reverse_faces(bm, faces=flip)
    bm.to_mesh(ob.data); bm.free(); ob.data.update(); print('orient', ob.name, 'pedaços virados', turned, 'faces', len(flip), flush=True); return ob
