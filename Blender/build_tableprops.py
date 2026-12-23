"""Utensílios das mesas da cafeteria (Ato 1), refeitos em 2026-12-23: mesmos nomes, origem e tamanho das peças de
build_cafe.py (grupo tables), que eram caixas e cilindros. Uma malha por peça; slot 0 = opaco (atlas), slot 1 = vidro.
blender -b --python build_tableprops.py -- <saida.fbx> <pasta texturas> [<pasta previa>] [res]
Peças: Centerpiece, UsedCups, Newspaper, SodaCan, Textbook, Pens. Frente -Y; origem no centro da base.
"""
import bpy, bmesh, sys, os, math, random, numpy as np
from mathutils import Vector, Matrix, noise as mn
sys.path.append(os.path.dirname(os.path.abspath(__file__))); import realistic_kit as K
A = sys.argv[sys.argv.index("--") + 1:]; FBX, TEX = A[0], A[1]; PREV = A[2] if len(A) > 2 else None; RES = int(A[3]) if len(A) > 3 else 4096
os.makedirs(TEX, exist_ok=True); random.seed(5); K.reset_scene(); SC = bpy.context.scene
pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices()
for d in pr.devices: d.use = True
SC.cycles.device = 'GPU'; SC.render.bake.margin = 6
F = "C:/Windows/Fonts/"
def lin(c): return tuple((x / 255) ** 2.2 for x in c)

# ------------------------------------------------------------------ impressos (renderizados de cima para uma imagem)
def printed(name, w, h, px, bg, draw):
    """draw(T, R): T(texto, x, y, tamanho, cor, fonte, alinha, largura_caixa) e R(x0, y0, x1, y1, cor), em metros, origem no canto de baixo."""
    old = set(bpy.data.objects); mats = {}
    def em(c):
        if c not in mats:
            m = bpy.data.materials.new("p"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o = nt.nodes.new("ShaderNodeOutputMaterial"); e = nt.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (*lin(c), 1); nt.links.new(e.outputs[0], o.inputs[0]); mats[c] = m
        return mats[c]
    z = [0.0]
    def R(x0, y0, x1, y1, c, img=None):
        z[0] += 1e-5; me = bpy.data.meshes.new("r"); me.from_pydata([(x0, y0, z[0]), (x1, y0, z[0]), (x1, y1, z[0]), (x0, y1, z[0])], [], [(0, 1, 2, 3)]); ob = bpy.data.objects.new("r", me); SC.collection.objects.link(ob); me.materials.append(em(c)); return ob
    def T(s, x, y, size, c, font="arial.ttf", al='LEFT', box=None, lead=1.0, sx=1.0):
        z[0] += 1e-5; cu = bpy.data.curves.new("t", 'FONT'); cu.body = s; cu.size = size; cu.font = bpy.data.fonts.load(F + font, check_existing=True); cu.align_x = al; cu.space_line = lead
        if box: cu.text_boxes[0].width = box; cu.align_x = 'JUSTIFY' if al == 'J' else al
        ob = bpy.data.objects.new("t", cu); ob.location = (x, y, z[0]); ob.scale.x = sx; SC.collection.objects.link(ob); cu.materials.append(em(c)); return ob
    T_ = lambda s, x, y, size, c, font="arial.ttf", al='LEFT', box=None, lead=1.0, sx=1.0: T(s, x, y, size, c, font, 'JUSTIFY' if al == 'J' else al, box, lead, sx)
    R(-1, -1, 2, 2, bg); draw(T_, R)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(w, h); cam.location = (w / 2, h / 2, 1); SC.collection.objects.link(cam); SC.camera = cam
    SC.render.resolution_x = round(px * w / max(w, h)); SC.render.resolution_y = round(px * h / max(w, h)); SC.render.resolution_percentage = 100; SC.cycles.samples = 24; SC.cycles.use_denoising = False; SC.view_settings.view_transform = 'Standard'; SC.view_settings.look = 'None'
    SC.render.image_settings.file_format = 'PNG'; SC.render.filepath = f"{TEX}/print_{name}.png"; bpy.ops.render.render(write_still=True)
    for o in set(bpy.data.objects) - old: bpy.data.objects.remove(o)
    return bpy.data.images.load(f"{TEX}/print_{name}.png")

INK, G = (38, 36, 35), (70, 68, 66)
P1 = ("A Polícia Civil ouviu ontem mais três vizinhos de Helena M., 31, moradora do apartamento 405 do edifício Porto Sereno. Ela foi vista pela última vez na noite de 9 de novembro, quando voltava do trabalho. Desde então não atende o telefone nem apareceu no emprego. "
      "A família espalhou cartazes pelos postes do bairro e na portaria do prédio. \"Só queremos saber onde ela está\", disse a irmã. Segundo os parentes, Helena é discreta, mora sozinha e nunca passou uma noite fora sem avisar. ")
P2 = ("A delegacia pede que qualquer informação seja levada à portaria do edifício ou ao telefone 190. O sigilo é garantido. Comerciantes da região também foram ouvidos e as imagens das câmeras da rua estão sendo analisadas. "
      "Moradores dizem que passaram a evitar o trecho à noite. \"A rua fica vazia depois das nove\", conta uma vizinha, que pediu para não ser identificada. A administradora do condomínio informou que colabora com a investigação. ")
P3 = ("A frente fria que chegou ao litoral deve manter o céu encoberto até o fim de semana, com chuva forte à noite. A Defesa Civil recomenda evitar a orla e as ruas baixas. O porto opera com restrição e dois navios aguardam na barra a melhora do tempo. "
      "Quem precisar sair deve redobrar a atenção: há previsão de rajadas de vento e queda de energia em alguns bairros. ")
P4 = ("A companhia de luz informou que mantém equipes de plantão. Em caso de falta de energia, a orientação é desligar os aparelhos da tomada e aguardar. As linhas de ônibus circulam com atraso nos horários de pico. A temperatura cai no sábado. ")

def news(T, R):
    w, h = .30, .42
    T("DIÁRIO DO PORTO", w / 2, .376, .0365, INK, "timesbd.ttf", 'CENTER', sx=.93); R(.012, .3695, w - .012, .3703, INK); R(.012, .3585, w - .012, .3589, INK)
    T("Cidade", .013, .3615, .0052, INK, "times.ttf"); T("ANO LXII  •  Nº 21.408", w / 2, .3615, .0052, INK, "times.ttf", 'CENTER'); T("R$ 4,00", w - .013, .3615, .0052, INK, "times.ttf", 'RIGHT')
    T("Moradora do Porto Sereno", .013, .334, .0235, INK, "georgiab.ttf", sx=.93); T("segue desaparecida", .013, .311, .0235, INK, "georgiab.ttf", sx=.93)
    T("Polícia pede informações; família faz apelo", .013, .2985, .0085, G, "georgiai.ttf")
    # foto: fachada do prédio à noite, uma janela acesa
    x0, y0, x1, y1 = .013, .165, .152, .291; R(x0, y0, x1, y1, (58, 57, 56)); rr = random.Random(3)
    for i in range(14): R(x0, y0 + (y1 - y0) * i / 14, x1, y1, (50 + i * 4, 49 + i * 4, 48 + i * 4))
    R(x0 + .022, y0, x1 - .030, y1 - .012, (34, 33, 33)); R(x0 + .022, y1 - .014, x1 - .030, y1 - .012, (96, 94, 92)); R(x1 - .026, y0, x1, y1 - .052, (42, 41, 41)); R(x0, y0, x0 + .017, y1 - .064, (40, 39, 39))
    for r in range(8):
        for c in range(6):
            wx, wy = x0 + .028 + c * .0135, y0 + .017 + r * .0118; lit = (r, c) == (3, 4); R(wx, wy, wx + .0082, wy + .0074, (222, 220, 212) if lit else (60 + rr.randint(-12, 14),) * 3); R(wx - .001, wy - .0016, wx + .0092, wy - .0006, (82, 80, 79))
    R(x0, y0, x1, y0 + .008, (72, 71, 70)); R(x0 + .058, y0 + .006, x0 + .074, y0 + .014, (150, 148, 142)); R(x0 + .012, y0 + .006, x0 + .0132, y0 + .070, (24, 24, 24)); R(x0 + .012, y0 + .069, x0 + .021, y0 + .0705, (24, 24, 24))
    T("Edifício Porto Sereno: onde Helena mora", x0, y0 - .006, .0045, G, "ariali.ttf", sx=.98)
    fs, cw = .0064, .0645
    T(P1, .1570, .2845, .0082, INK, "times.ttf", 'J', .0625, .92); T(P2, .2250, .2845, .0082, INK, "times.ttf", 'J', .0625, .92)
    R(.012, .1485, .150, .1489, INK); T("Chuva forte chega à cidade", .013, .137, .0118, INK, "georgiab.ttf", sx=.96)
    T(P3, .013, .128, .0076, INK, "times.ttf", 'J', cw, .92); T(P4 + P3[P3.index("Quem precisar"):], .0835, .128, .0076, INK, "times.ttf", 'J', cw, .92)
    R(.1555, .013, .2885, .083, INK); R(.1565, .014, .2875, .082, (214, 206, 186)); T("CAFÉ GRÃO DO PORTO", .222, .062, .0105, INK, "georgiab.ttf", 'CENTER'); T("Torra própria  •  Pão de queijo a toda hora", .222, .049, .0056, INK, "georgiai.ttf", 'CENTER'); T("Aberto até as 20h", .222, .030, .0098, INK, "georgiab.ttf", 'CENTER')
def cover(T, R):
    w, h = .24, .34; R(0, 0, w, .112, (18, 58, 78)); R(0, .110, w, .1125, (226, 178, 62)); W, Y = (238, 236, 228), (226, 178, 62)
    T("ALGORITMOS", w / 2, .262, .0315, W, "bahnschrift.ttf", 'CENTER'); T("e Estruturas de Dados", w / 2, .238, .0165, W, "bahnschrift.ttf", 'CENTER'); T("4ª edição", w / 2, .020, .010, W, "bahnschrift.ttf", 'CENTER')
    nd = [(.12, .205), (.075, .165), (.165, .165), (.05, .128), (.098, .128), (.142, .128), (.19, .128)]
    for a, b in ((0, 1), (0, 2), (1, 3), (1, 4), (2, 5), (2, 6)):
        o = R(-.5, -.0007, .5, .0007, W); p, q = Vector(nd[a]), Vector(nd[b]); d = q - p; o.location = ((p.x + q.x) / 2, (p.y + q.y) / 2, .001); o.scale.x = d.length; o.rotation_euler.z = math.atan2(d.y, d.x)
    for i, (x, y) in enumerate(nd): T("●", x, y - .0062, .0225, Y if i in (0, 2, 5) else W, "arial.ttf", 'CENTER').location.z = .002
def wifi(T, R):
    w, h = .058, .080; D = (62, 40, 26); R(.003, .003, w - .003, .0034, D); R(.003, h - .0034, w - .003, h - .003, D)
    T("Wi-Fi", w / 2, .056, .0155, D, "georgiab.ttf", 'CENTER'); T("GRÁTIS", w / 2, .0485, .0055, D, "arialbd.ttf", 'CENTER'); R(.014, .0445, w - .014, .0448, D)
    T("rede", w / 2, .037, .0040, D, "ariali.ttf", 'CENTER'); T("GraoDoPorto", w / 2, .031, .0062, D, "arialbd.ttf", 'CENTER'); T("senha", w / 2, .022, .0040, D, "ariali.ttf", 'CENTER'); T("cafezinho", w / 2, .014, .0085, D, "georgiab.ttf", 'CENTER')
def can(T, R):
    w, h = .2073, .104; R(0, 0, w, .020, (150, 22, 24)); R(0, .020, w, .0225, (232, 200, 90)); R(0, .088, w, .0905, (232, 200, 90)); W = (242, 240, 230)
    for x in (w * .5, 0, w):
        T("GUARANÁ", x, .050, .0150, W, "impact.ttf", 'CENTER'); T("do Porto", x, .039, .0088, (240, 208, 96), "georgiaz.ttf", 'CENTER'); T("●", x - .008, .066, .015, (190, 26, 28), "arial.ttf", 'CENTER'); T("●", x + .006, .068, .015, (206, 34, 32), "arial.ttf", 'CENTER')
    T("REFRIGERANTE DE GUARANÁ  350 ml", w * .5, .008, .0045, W, "arialbd.ttf", 'CENTER')
    for x in (w * .25, w * .75): T("Contém cafeína natural do guaraná. Não alcoólico. Servir gelado. Recicle a embalagem.", x - .016, .078, .0033, W, "arial.ttf", 'LEFT', .032, 1.0)
    for i in range(26): R(w * .75 - .012 + i * .0009, .030, w * .75 - .012 + i * .0009 + random.choice((.0003, .0006)), .043, (15, 15, 15))
IM = {"news": printed("news", .30, .42, 4096, (206, 197, 176), news), "cover": printed("cover", .24, .34, 2048, (28, 84, 108), cover), "wifi": printed("wifi", .058, .080, 1024, (236, 226, 204), wifi), "can": printed("can", .2073, .104, 2048, (16, 96, 48), can)}

# ------------------------------------------------------------------ materiais
def pm(name, c, rough, metal=0., var=.08, rvar=.12, bump=0., bscale=300., scale=(1, 1, 1), stain=None, img=None, wear=None, spec=None):
    """img=(imagem, fn(nt, pos)->vetor uv). stain=(cor, escala, quanto). bump em metros."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; p = K._principled(m); L = nt.links.new
    def N(t, **k):
        n = nt.nodes.new(t)
        for a, v in k.items(): setattr(n, a, v)
        return n
    def put(s, v): L(v, s) if isinstance(v, bpy.types.NodeSocket) else setattr(s, "default_value", v)
    def M(op, a, b=0.): n = N("ShaderNodeMath", operation=op); put(n.inputs[0], a); put(n.inputs[1], b); return n.outputs[0]
    def rng(x, a, b, lo=0., hi=1.): n = N("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); put(n.inputs[0], x); n.inputs[1].default_value = a; n.inputs[2].default_value = b; n.inputs[3].default_value = lo; n.inputs[4].default_value = hi; return n.outputs[0]
    pos = N("ShaderNodeTexCoord").outputs["Object"]; mp = N("ShaderNodeMapping"); L(pos, mp.inputs[0]); mp.inputs["Scale"].default_value = scale
    def noi(s, d=4, r=.55): n = N("ShaderNodeTexNoise"); L(mp.outputs[0], n.inputs["Vector"]); n.inputs["Scale"].default_value = s; n.inputs["Detail"].default_value = d; n.inputs["Roughness"].default_value = r; return n.outputs[0]
    def mix(t, a, b, mode='MIX'):
        n = N("ShaderNodeMix", data_type='RGBA', blend_type=mode); put(n.inputs[0], t)
        for s, v in ((n.inputs[6], a), (n.inputs[7], b)): put(s, v if isinstance(v, bpy.types.NodeSocket) else (*v, 1))
        return n.outputs[2]
    if img: t = N("ShaderNodeTexImage", image=img[0], extension='EXTEND'); L(img[1](N, L, M, pos), t.inputs[0]); col = t.outputs[0]
    else: col = tuple(c)
    g = N("ShaderNodeCombineColor"); v = rng(noi(28, 5), .25, .75, 1 - var, 1 + var); [L(v, g.inputs[i]) for i in range(3)]; col = mix(1., col, g.outputs[0], 'MULTIPLY')
    if stain: col = mix(M('MULTIPLY', rng(noi(stain[1], 5, .65), .5, .72), stain[2]), col, stain[0])
    ao = N("ShaderNodeAmbientOcclusion", samples=12); ao.inputs["Distance"].default_value = .008; cav = rng(ao.outputs[1], .35, .95, 1, 0); col = mix(M('MULTIPLY', cav, .35), col, mix(1., col, (.35, .28, .22), 'MULTIPLY'))
    if wear:
        bv = N("ShaderNodeBevel", samples=8); bv.inputs["Radius"].default_value = .0015; ge = N("ShaderNodeNewGeometry"); d = N("ShaderNodeVectorMath", operation='DOT_PRODUCT'); L(bv.outputs[0], d.inputs[0]); L(ge.outputs["Normal"], d.inputs[1])
        col = mix(M('MULTIPLY', rng(M('SUBTRACT', 1., d.outputs["Value"]), .02, .14), rng(noi(120), .42, .6)), col, wear)
    L(col, p.inputs["Base Color"]); r = M('ADD', rough, M('MULTIPLY', M('SUBTRACT', noi(55, 4), .5), rvar * 2)); L(M('MAXIMUM', r, .06), p.inputs["Roughness"]); p.inputs["Metallic"].default_value = metal
    if bump: b = N("ShaderNodeBump"); b.inputs["Strength"].default_value = 1; b.inputs["Distance"].default_value = 1; L(M('MULTIPLY', noi(bscale, 3), bump), b.inputs["Height"]); L(b.outputs[0], p.inputs["Normal"])
    return m
def planar(x0, y0, w, h, ax=(0, 1), flip=False):
    def f(N, L, M, pos):
        s = N("ShaderNodeSeparateXYZ"); L(pos, s.inputs[0]); c = N("ShaderNodeCombineXYZ"); u = M('DIVIDE', M('SUBTRACT', s.outputs[ax[0]], x0), w)
        if flip:                                        # costas da placa: espelha para ler dos dois lados
            nn = N("ShaderNodeNewGeometry"); sn = N("ShaderNodeSeparateXYZ"); L(nn.outputs["Normal"], sn.inputs[0]); bk = M('GREATER_THAN', sn.outputs[1], 0.); u = M('ADD', M('MULTIPLY', u, M('SUBTRACT', 1., bk)), M('MULTIPLY', M('SUBTRACT', 1., u), bk))
        L(u, c.inputs[0]); L(M('DIVIDE', M('SUBTRACT', s.outputs[ax[1]], y0), h), c.inputs[1]); return c.outputs[0]
    return f
def cylmap(z0, h):
    def f(N, L, M, pos):
        s = N("ShaderNodeSeparateXYZ"); L(pos, s.inputs[0]); c = N("ShaderNodeCombineXYZ"); a = M('ARCTAN2', s.outputs[0], M('MULTIPLY', s.outputs[1], -1.))
        L(M('ADD', .5, M('DIVIDE', a, 2 * math.pi)), c.inputs[0]); L(M('DIVIDE', M('SUBTRACT', s.outputs[2], z0), h), c.inputs[1]); return c.outputs[0]
    return f
steel = pm("Steel", (.62, .61, .59), .24, 1., .05, .10, 2e-6, 900, (1, 1, 1)); brushed = pm("Brushed", (.55, .55, .54), .34, 1., .06, .10, 6e-6, 160, (.12, 1, 6))
china = pm("China", (.80, .77, .70), .16, 0., .025, .06, 4e-6, 90); coffee = pm("Coffee", (.022, .010, .005), .08, 0., .3, .03, 0, 1, stain=((.16, .085, .04), 70, .7)); dry = pm("DryCoffee", (.20, .10, .045), .5, 0., .5, .1)
napkin = pm("Napkin", (.80, .78, .73), .95, 0., .03, .03, 3e-5, 700); sugar = pm("Sugar", (.86, .84, .79), .8, 0., .05, .05, 2e-4, 900)
glaze = pm("Glaze", (.030, .085, .16), .14, 0., .35, .06, 2e-5, 60, stain=((.12, .20, .26), 24, .5), wear=(.26, .20, .14)); stemM = pm("Stem", (.085, .16, .035), .55, 0., .2, .1, 3e-5, 300); leafM = pm("Leaf", (.055, .13, .028), .42, 0., .3, .12, 8e-5, 200, (1, 4, 1))
petal = pm("Petal", (.80, .43, .045), .55, 0., .16, .08, 5e-5, 260, (1, 1, 1), stain=((.62, .20, .02), 60, .45)); disc = pm("Disc", (.13, .055, .015), .85, 0., .5, .05, 3e-4, 900)
darkw = pm("DarkWood", (.060, .030, .015), .42, 0., .5, .12, 5e-5, 120, (.15, 1, 1), wear=(.22, .12, .06)); card = pm("Card", (1, 1, 1), .75, 0., .03, .05, 1.5e-5, 500, img=(IM["wifi"], planar(.136, .010, .058, .080, (0, 2), True)), stain=((.55, .42, .26), 35, .25))
crumb = pm("Crumb", (.27, .125, .045), .95, 0., .55, .04, 1.1e-3, 420, stain=((.12, .05, .018), 230, .8)); choc = pm("Choc", (.030, .012, .006), .28, 0., .3, .15, 2e-4, 150)
paperN = pm("News", (1, 1, 1), .88, 0., .05, .05, 2.5e-5, 500, img=(IM["news"], planar(-.15, -.21, .30, .42)), stain=((.42, .33, .20), 9, .28)); newsE = pm("NewsEdge", (.56, .51, .41), .92, 0., .12, .04, 2e-4, 700, (.05, .05, 1))
canL = pm("CanLabel", (1, 1, 1), .27, .35, .04, .08, 3e-6, 400, img=(IM["can"], cylmap(.008, .104))); alu = pm("Alu", (.66, .66, .65), .30, 1., .05, .1, 4e-6, 700)
coverM = pm("Cover", (1, 1, 1), .40, 0., .06, .14, 2e-5, 420, img=(IM["cover"], planar(-.12, -.17, .24, .34)), wear=(.50, .47, .42)); pages = pm("Pages", (.68, .62, .50), .92, 0., .10, .04, 1.6e-4, 60, (.02, .02, 40))
penB = pm("PenBlue", (.012, .035, .22), .26, 0., .05, .08); penK = pm("PenBlack", (.012, .012, .013), .28, 0., .1, .1); penT = pm("PenBody", (.62, .66, .68), .18, 0., .04, .06); hlY = pm("HL", (.62, .72, .02), .35, 0., .05, .1); hlK = pm("HLCap", (.70, .80, .03), .30, 0., .05, .1); hlL = pm("HLLabel", (.02, .02, .02), .5, 0., .1, .1)
GLASS = bpy.data.materials.new("Glass")

# ------------------------------------------------------------------ formas
CURB = []; GL = []
def fin(me, mat, ang=40):
    o = bpy.data.objects.new("o", me); SC.collection.objects.link(o); me.materials.clear(); me.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.shade_smooth_by_angle(angle=math.radians(ang)); (GL if mat is GLASS else CURB).append(o); return o
def lathe(prof, mat, at=(0, 0, 0), n=56, ang=40, fn=None):
    """perfil [(r, z)] de dentro/baixo para fora/cima (normais para fora quando sobe pelo lado de fora)."""
    v = []; f = []
    for r, z in prof:
        for i in range(n):
            a = 2 * math.pi * i / n; rr = r * (fn(a, z) if fn else 1); v.append((at[0] + rr * math.cos(a), at[1] + rr * math.sin(a), at[2] + z))
    for k in range(len(prof) - 1):
        for i in range(n): j = (i + 1) % n; f.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
    me = bpy.data.meshes.new("l"); me.from_pydata(v, [], f); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bm.to_mesh(me); bm.free(); return fin(me, mat, ang)
def smooth(p, k=2):          # Chaikin no perfil
    for _ in range(k):
        q = [p[0]]
        for a, b in zip(p, p[1:]): q += [(a[0] * .75 + b[0] * .25, a[1] * .75 + b[1] * .25), (a[0] * .25 + b[0] * .75, a[1] * .25 + b[1] * .75)]
        p = q + [p[-1]]
    return p
def tube(pts, rad, mat, n=12, flat=1.0, k=3):
    pts = [Vector(p) for p in pts]; rad = [rad] * len(pts) if not isinstance(rad, (list, tuple)) else list(rad)
    for _ in range(k):
        q, r = [pts[0]], [rad[0]]
        for a, b, x, y in zip(pts, pts[1:], rad, rad[1:]): q += [a.lerp(b, .25), a.lerp(b, .75)]; r += [x * .75 + y * .25, x * .25 + y * .75]
        pts, rad = q + [pts[-1]], r + [rad[-1]]
    v = []; f = []; up = Vector((0, 0, 1)) if abs((pts[1] - pts[0]).normalized().z) < .9 else Vector((0, 1, 0)); sd = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); s = t.cross(up).normalized() if sd is None else (sd - t * sd.dot(t)).normalized(); sd = s; u = s.cross(t)
        for j in range(n): a = 2 * math.pi * j / n; v.append(p + s * math.cos(a) * rad[i] + u * math.sin(a) * rad[i] * flat)
    m = len(pts)
    for i in range(m - 1):
        for j in range(n): k2 = (j + 1) % n; f.append((i * n + j, i * n + k2, (i + 1) * n + k2, (i + 1) * n + j))
    f += [tuple(range(n - 1, -1, -1)), tuple((m - 1) * n + j for j in range(n))]; me = bpy.data.meshes.new("t"); me.from_pydata(v, [], f); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); return fin(me, mat, 50)
def bx(x0, x1, y0, y1, z0, z1, mat, bev=.001, seg=2, M_=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for w in bm.verts: w.co = Vector(((x0 + x1) / 2 + w.co.x * (x1 - x0), (y0 + y1) / 2 + w.co.y * (y1 - y0), (z0 + z1) / 2 + w.co.z * (z1 - z0)))
    if bev: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=seg, affect='EDGES', profile=.5)
    if M_: bm.transform(M_)
    me = bpy.data.meshes.new("b"); bm.to_mesh(me); bm.free(); return fin(me, mat, 35)
def sheet(fn, nu, nv, mat, th=0., ang=60):
    """superfície fn(u, v) com u, v em 0..1; th = espessura para baixo."""
    v = [fn(i / nu, j / nv) for j in range(nv + 1) for i in range(nu + 1)]; W = nu + 1; f = [(j * W + i, j * W + i + 1, (j + 1) * W + i + 1, (j + 1) * W + i) for j in range(nv) for i in range(nu)]
    me = bpy.data.meshes.new("s"); me.from_pydata(v, [], f); me.update()
    if th:
        bm = bmesh.new(); bm.from_mesh(me); bm.normal_update(); r = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=th); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    return fin(me, mat, ang)
def group(name):
    global CURB, GL
    r = (name, CURB, GL); CURB, GL = [], []; return r
def cutlery(kind, p0, p1, z0, z1):
    """de p0 (ponta) a p1 (cabo), em x,y; z nas pontas."""
    d = Vector((p1[0] - p0[0], p1[1] - p0[1], 0)); L = d.length; t = d / L; s = Vector((-t.y, t.x, 0)); O = Vector((p0[0], p0[1], 0)); lerp = lambda a, b, u: a + (b - a) * u
    def cz(u): return lerp(z0, z1, u) + .0042 * math.exp(-((u - .34) / .10) ** 2) - (.0020 * math.sin(math.pi * min(u / .28, 1)) if kind == "spoon" else -.0012 * math.sin(math.pi * min(u / .28, 1))) + .0025 * math.sin(math.pi * max(0, (u - .4) / .6)) + .0008
    def hw(u):
        neck = .0028; h = neck + (.0050 - neck) * max(0, min(1, (u - .42) / .5)) ** 1.3
        if u > .95: h *= math.sqrt(max(0, 1 - ((u - .95) / .05) ** 2)) * .75 + .25
        if kind == "spoon":
            b = .0135 * math.sqrt(max(0, 1 - ((u - .135) / .135) ** 2)); h = max(b, h if u > .2 else 0) if u < .30 else h
        else:
            b = .0105 * min(1, max(0, (.30 - u) / .06)) ** .6 if u < .30 else 0; h = max(b, h)
        return max(h, .0004)
    st = 0. if kind == "spoon" else .155
    def fn(a, b):
        u = st + (1 - st) * a; x = (b - .5) * 2; dish = -.0032 * (1 - x * x) * max(0, 1 - ((u - .135) / .135) ** 2) if kind == "spoon" and u < .27 else (-.0010 * (1 - x * x) if u < .3 else .0006 * (1 - x * x)); return O + t * (u * L) + s * (x * hw(u)) + Vector((0, 0, cz(u) + dish))
    sheet(fn, 64, 10, steel, .0011, 70)
    if kind == "fork":
        for i in range(4):
            c = (i - 1.5) * .0056
            def tn(a, b, c=c): u = .165 * a; w = .00125 * (.45 + .55 * min(1, a * 5)); return O + t * (u * L) + s * (c + (b - .5) * 2 * w) + Vector((0, 0, cz(u)))
            sheet(tn, 14, 2, steel, .0011, 70)
def cake(x, y, z, r, mat, seed, sub=2, sq=.7):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r); o = Vector((seed * 3.1, seed * 1.7, 0))
    for v in bm.verts: v.co *= 1 + .55 * mn.noise(v.co / r * 1.3 + o); v.co.z = max(v.co.z * sq, -r * .3); v.co += Vector((x, y, z + r * .3))
    me = bpy.data.meshes.new("c"); bm.to_mesh(me); bm.free(); return fin(me, mat, 35)

# ------------------------------------------------------------------ peças
OUTP = []
# 1) centro de mesa: guardanapos em suporte de aço, açucareiro de vidro, vasinho com flor, plaquinha do Wi-Fi
bx(-.132, -.048, -.031, .031, 0, .003, brushed, .0012)
for sy in (-1, 1):
    n = 24; pts = [(-.040, 0)] + [(-.040 + .012 * (1 - math.cos(a)), .050 + .022 * math.sin(a)) for a in np.linspace(0, math.pi / 2, 8)] + [(.028 + .012 * math.sin(a), .050 + .022 * math.cos(a)) for a in np.linspace(0, math.pi / 2, 8)] + [(.040, 0)]
    bm = bmesh.new(); vs = [bm.verts.new((-.09 + x, sy * .0285, .0025 + z)) for x, z in pts]; fc = bm.faces.new(vs); ex = bmesh.ops.extrude_face_region(bm, geom=[fc]); [setattr(v, "co", v.co + Vector((0, sy * .0016, 0))) for v in ex["geom"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("side"); bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1], offset=.0005, segments=2, affect='EDGES'); bm.to_mesh(me); bm.free(); fin(me, brushed, 35)
for i in range(21):
    y = -.0258 + i * .00252; dx, dz, a = random.gauss(0, .0008), random.gauss(0, .0011), random.gauss(0, .010); lean = random.gauss(0, .012)
    M_ = Matrix.Translation((-.09 + dx, y, .0035)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Rotation(lean, 4, 'X')
    bx(-.0365, .0365, -.00095, .00095, 0, .088 + dz + (.010 if i == 11 else 0), napkin, .0006, 1, M_)
rib = lambda a, z: 1 + (.020 * math.cos(a * 14) if .012 < z < .066 else 0)
lathe([(0, .0012), (.024, .0012), (.0282, .0025), (.030, .006), (.030, .012), (.030, .030), (.030, .050), (.030, .066), (.0295, .074), (.027, .081), (.0235, .086), (.0225, .090), (.0225, .094)], GLASS, n=84, ang=60, fn=rib)
lathe([(0, .004), (.0262, .004), (.0268, .007), (.0268, .046), (.0262, .0475), (.018, .050), (.009, .0528), (0, .0535)], sugar, n=48, fn=lambda a, z: 1 + .018 * math.sin(a * 3 + 1) * (z > .046))
lathe([(.0236, .0865), (.0246, .0870), (.0248, .0885), (.0248, .1005), (.0243, .1025)] + [(.0243 * math.cos(t), .1025 + .0125 * math.sin(t)) for t in np.linspace(.12, math.pi / 2, 9)], steel, n=64, ang=30, fn=lambda a, z: 1 + (.012 * math.cos(a * 40) if .0886 < z < .1004 else 0))
tube([(.010, 0, .110), (.016, 0, .121), (.021, 0, .129)], [.0052, .0050, .0046], steel, 18); bx(.014, .0295, -.0052, .0052, .1292, .1302, steel, .0004, 2, Matrix.Translation((.021, 0, .1297)) @ Matrix.Rotation(-.45, 4, 'Y') @ Matrix.Translation((-.021, 0, -.1297)))
vp = smooth([(0, 0), (.0165, 0), (.0195, .003), (.0245, .022), (.0235, .040), (.0150, .056), (.0098, .068), (.0100, .076), (.0128, .083), (.0118, .0838), (.0088, .077), (.0080, .066), (.0060, .060), (0, .060)], 2); lathe(vp, glaze, (.08, 0, 0), 56, 60)
tube([(.0815, 0, .058), (.0835, .001, .095), (.0860, .001, .130), (.0835, -.003, .158), (.0805, -.007, .172)], [.0013, .0014, .0014, .0015, .0019], stemM, 10)
def leafsh(base, az, L, w, rise):
    c, s = math.cos(az), math.sin(az)
    def fn(a, b): x = (b - .5) * 2; hw = w * math.sin(math.pi * min(1, a * .97 + .03)) ** .8 * (1 - .25 * a); r = L * a; z = rise * math.sin(a * 2.2) - .010 * a * a + .0025 * abs(x) * math.sin(math.pi * a) + .0007 * math.sin(a * 26) * abs(x); return Vector((base[0] + c * r - s * x * hw, base[1] + s * r + c * x * hw, base[2] + z))
    sheet(fn, 18, 6, leafM, .0003, 80)
leafsh((.0838, .001, .099), .7, .042, .0085, .014); leafsh((.0848, .001, .112), 3.6, .036, .0075, .014)
C0 = Vector((.0798, -.0085, .1745)); AX = Vector((-.18, -.55, .82)).normalized(); Q = Vector((0, 0, 1)).rotation_difference(AX).to_matrix()
for ring_, (cnt, Lp, wp, li, off) in enumerate(((17, .0245, .0042, .0010, 0), (15, .0205, .0038, .0050, .19))):
    for i in range(cnt):
        a0 = 2 * math.pi * i / cnt + off + random.gauss(0, .05); LL = Lp * random.uniform(.88, 1.06); up = li + random.gauss(0, .0012); dr = random.uniform(.10, .34)
        def fn(a, b, a0=a0, LL=LL, up=up, dr=dr): x = (b - .5) * 2; hw = wp * (math.sin(math.pi * (a * .80 + .10)) ** .7); r = .0035 + LL * a; z = up * math.sin(a * 1.6) + .0025 - dr * LL * a * a * .55 + .0009 * x * x - .0003 * math.cos(x * 7); return C0 + Q @ Vector((math.cos(a0) * r - math.sin(a0) * x * hw, math.sin(a0) * r + math.cos(a0) * x * hw, z))
        sheet(fn, 10, 4, petal, .00025, 80)
bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=.0066)
for v in bm.verts: v.co *= 1 + .07 * mn.noise(v.co * 1700); v.co.z = max(v.co.z * .55, -.002); v.co = C0 + Q @ (v.co + Vector((0, 0, .0030)))
me = bpy.data.meshes.new("d"); bm.to_mesh(me); bm.free(); fin(me, disc, 60)
bx(.128, .202, -.013, .013, 0, .014, darkw, .0015, 3); bx(.136, .194, -.0009, .0009, .010, .090, card, .0002, 1); OUTP.append(group("Centerpiece"))

# 2) xícara usada no pires com colher + prato com o resto do bolo, garfo e farelos
lathe(smooth([(0, .0022), (.026, .0022), (.028, 0), (.031, 0), (.033, .0030), (.050, .0060), (.066, .0112), (.0705, .0136), (.0715, .0148), (.0700, .0152), (.064, .0134), (.049, .0085), (.034, .0066), (.0285, .0070), (.0265, .0056), (0, .0056)], 2), china, n=72, ang=60)
Z = .0056
lathe([(r, z + Z) for r, z in smooth([(0, .0020), (.0205, .0020), (.0215, 0), (.0245, 0), (.0252, .0030), (.0300, .0080), (.0365, .0220), (.0398, .0420), (.0415, .0660), (.0416, .0695), (.0402, .0702), (.0388, .0690), (.0368, .0430), (.0330, .0240), (.0250, .0105), (.012, .0068), (0, .0066)], 2)], china, n=72, ang=60)
lathe([(.0343, .0250 + Z), (.0339, .0254 + Z), (.020, .0252 + Z), (0, .0252 + Z)], coffee, n=48); lathe([(.0350, .0262 + Z), (.0364, .0330 + Z)], dry, n=72, fn=lambda a, z: 1 - .010 - (.004 * math.sin(a * 5) if z > .035 else 0))
bpy.ops.object.select_all(action='DESELECT'); r_ = CURB[-1]; [p.flip() for p in r_.data.polygons]
tube([(.0375, 0, .058 + Z), (.050, 0, .0625 + Z), (.0625, 0, .055 + Z), (.0630, 0, .040 + Z), (.054, 0, .0275 + Z), (.0350, 0, .0215 + Z)], [.0052, .0042, .0040, .0040, .0042, .0056], china, 16, 1.35)
cutlery("spoon", (-.050, -.052), (.060, -.050), .0165, .0165)
lathe(smooth([(0, .0030), (.050, .0030), (.052, 0), (.057, 0), (.060, .0035), (.080, .0095), (.096, .0160), (.0995, .0176), (.1000, .0190), (.0985, .0195), (.094, .0182), (.079, .0128), (.062, .0072), (.056, .0060), (0, .0060)], 2), china, (.25, .02, 0), 84, 60)
cutlery("fork", (.198, -.012), (.338, .056), .0128, .0225)
cake(.262, -.012, .0075, .0165, crumb, 1, 4, .85); cake(.257, -.004, .0185, .0115, choc, 7, 3, .35)
for i in range(34):
    a, r = random.uniform(0, 6.28), abs(random.gauss(0, .028)); x, y = .258 + r * math.cos(a), .004 + r * math.sin(a); cake(x, y, .0062, random.choice((.0007, .0010, .0013, .0021)), choc if i % 6 == 0 else crumb, i, 1 if i % 3 else 2, .8)
def smear(a, b): t = -.5 + a * 1.5; r = .030 + .006 * (b - .5) * math.sin(math.pi * a); return Vector((.25 + r * math.cos(t + 3.4), .02 + r * math.sin(t + 3.4), .00625 + .0003 * math.sin(math.pi * b)))
sheet(smear, 20, 5, choc, 0); OUTP.append(group("UsedCups"))
if CURB: pass

# 3) jornal dobrado: folhas empilhadas, canto levantado
def warp(x, y, k): return .0009 * mn.noise(Vector((x * 9, y * 9, k * .13))) + .0085 * max(0, (x - .06) / .09) ** 2 * max(0, (-y - .10) / .11) ** 2 * (1 - k * .10) + .0016 * max(0, (abs(y) - .15) / .06) ** 2
for k in range(6):
    z = .0072 - k * .0012; ox, oy = (0, 0) if k == 0 else (random.gauss(0, .0011), random.gauss(0, .0015)); sh = .0012 * k
    def fn(a, b, z=z, k=k, ox=ox, oy=oy, sh=sh): x, y = -.15 + .30 * a, -.21 + .42 * b; ed = 1 - max(0, 1 - a / .035) ** 2 * .8; return Vector((x + ox + (sh if a > .5 else 0), y + oy, max(.0002, z * (.55 + .45 * ed)) + warp(x, y, k) * (1 if k < 4 else .5)))
    s_ = sheet(fn, 44, 56, paperN if k == 0 else newsE, .00035 if k == 0 else .0007, 60); bm = bmesh.new(); bm.from_mesh(s_.data); bm.normal_update()
    ins = lambda f: abs(f.calc_center_median().x) < .138 and abs(f.calc_center_median().y) < .198
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if ins(f) and (k > 0 or f.normal.z < 0)], context='FACES'); bm.to_mesh(s_.data); bm.free()
OUTP.append(group("Newspaper"))

# 4) lata
R0 = .033
lathe(smooth([(R0 - .0085, .0022), (R0 - .0065, 0), (R0 - .0045, .0008), (R0 - .0008, .0070), (R0, .0100)], 2), alu, n=72, ang=60); lathe([(R0, .0100), (R0, .040), (R0, .075), (R0, .1035), (R0 - .0012, .1085), (R0 - .0045, .1148)], canL, n=72, ang=60, fn=lambda a, z: 1 - .010 * math.exp(-((a - 5.2) / .28) ** 2 - ((z - .052) / .012) ** 2))
lathe([(R0 - .0045, .1148), (R0 - .0052, .1160), (R0 - .0042, .1178), (R0 - .0040, .1192), (R0 - .0050, .1200), (R0 - .0062, .1192), (R0 - .0070, .1158), (R0 - .0085, .1150), (R0 - .0100, .1160), (.012, .1163), (0, .1163)], alu, n=72, ang=50)
ho = lathe([(0, .1166), (.0072, .1166)], penK, (0, -.0125, 0), 32); [setattr(v, "co", Vector((v.co.x * 1.15, v.co.y, v.co.z))) for v in ho.data.vertices]; [p.flip() for p in ho.data.polygons]
tube([(0, -.0045, .1172), (.0068, -.002, .1174), (.0070, .010, .1180), (0, .0160, .1184), (-.0070, .010, .1180), (-.0068, -.002, .1174), (0, -.0045, .1172)], .0011, alu, 8, .7); lathe([(0, .1185), (.0018, .1184), (.0026, .1172), (.0027, .1162)][::-1], alu, n=20); OUTP.append(group("SodaCan"))

# 5) livro de capa dura (tampo em z 0,0452: o caderno fica em cima)
bx(-.118, .12, -.17, .17, 0, .0032, coverM, .0010); bx(-.118, .12, -.17, .17, .0420, .0452, coverM, .0010)
def spine(a, b): t = (a - .5) * math.pi; return Vector((-.1155 - .0045 * math.cos(t), -.17 + .34 * b, .0226 + .0226 * math.sin(t)))
sheet(lambda a, b: spine(1 - a, b), 20, 4, coverM, .0022, 60); bx(-.1130, .1155, -.1655, .1655, .0031, .0421, pages, .0008, 1)
tube([(.030, -.1650, .024), (.031, -.176, .0235), (.033, -.186, .0160)], .0022, petal, 6, .25); OUTP.append(group("Textbook"))

# 6) duas canetas e o marca-texto
def pen(x, y, rot, mat):
    s = len(CURB); T_ = Matrix.Translation((x, y, .0044)) @ Matrix.Rotation(rot, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'X') @ Matrix.Translation((0, 0, -.07))
    lathe([(0, 0), (.0005, 0), (.0011, .0030)], steel, n=12); lathe([(.0011, .0030), (.0022, .0085), (.0036, .013)], mat, n=16); lathe([(.0036, .013), (.0040, .0135), (.0040, .086)], penT, n=6, ang=20); lathe([(.0040, .086), (.0046, .0862), (.0046, .134), (.0038, .1385), (0, .1395)], mat, n=20)
    bx(-.0011, .0011, .0050, .0060, .096, .134, mat, .0003, 1); bx(-.0011, .0011, .0040, .0060, .131, .134, mat, .0003, 1)
    for o in CURB[s:]: o.data.transform(T_)
pen(-.012, 0, math.radians(12), penB); pen(.012, .010, math.radians(12), penK); s = len(CURB)
lathe([(0, 0), (.0062, 0), (.0078, .0010), (.0080, .004), (.0080, .066)], hlY, n=28); lathe([(.00812, .018), (.00812, .056)], hlL, n=28); lathe([(.0080, .066), (.0090, .0664), (.0090, .104), (.0080, .1085), (0, .1095)], hlK, n=28); bx(-.0018, .0018, .0088, .0104, .070, .100, hlK, .0004)
for o in CURB[s:]: o.data.transform(Matrix.Translation((.045, -.010, .0090)) @ Matrix.Rotation(math.radians(-25), 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'X') @ Matrix.Translation((0, 0, -.055)))
OUTP.append(group("Pens"))

# ------------------------------------------------------------------ juntar, UV, assar
OBS, GLS = [], {}
for name, parts, gl in OUTP:
    o = K.join(parts, name); OBS.append(o)
    if gl: g = K.join(gl, name + "_g"); GLS[name] = g; g.hide_render = True
for o in OBS: print("PECA", o.name, [round(x, 3) for x in o.dimensions], len(o.data.polygons))
for i, o in enumerate(OBS): o.location.x = i * 2.0        # afasta só para o AO não misturar (materiais usam coordenada local)
wd = bpy.data.worlds.new("w"); SC.world = wd; SETS = {"Paper": ["Newspaper", "Textbook"], "Ware": ["Centerpiece", "UsedCups", "SodaCan", "Pens"]}; MB = {}
def arr(p): i = bpy.data.images.load(p); i.colorspace_settings.name = 'Non-Color'; i.scale(2048, 2048); a = np.empty(2048 * 2048 * 4, np.float32); i.pixels.foreach_get(a); return a.reshape(-1, 4)
for tag, names in SETS.items():
    S_ = [o for o in OBS if o.name in names]; T2 = f"{TEX}/{tag}"
    def pick(): bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in S_]; bpy.context.view_layer.objects.active = S_[0]
    pick(); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.0, area_weight=0, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=.0035, rotate=True); bpy.ops.object.mode_set(mode='OBJECT')
    K.bake_all(S_, T2, RES); mats = {m for o in S_ for m in o.data.materials}; im = bpy.data.images.new("ao" + tag, 2048, 2048); im.colorspace_settings.name = 'Non-Color'; SC.cycles.samples = 24; SC.cycles.max_bounces = 2
    for m in mats: n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = im; m.node_tree.nodes.active = n
    pick(); bpy.ops.object.bake(type='AO'); im.filepath_raw = T2 + "/occlusion.png"; im.file_format = 'PNG'; im.save()
    r, mt = arr(T2 + "/roughness.png"), arr(T2 + "/metallic.png"); q = mt.copy(); q[:, 3] = 1 - r[:, 0]; i = bpy.data.images.new("ms" + tag, 2048, 2048, alpha=True); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; i.pixels.foreach_set(q.ravel()); i.filepath_raw = T2 + "/metallic_smoothness.png"; i.file_format = 'PNG'; i.save()
    MB[tag] = bpy.data.materials.new(tag)
for o in OBS: o.location.x = 0
for o in OBS:
    o.data.materials.clear(); o.data.materials.append(MB["Paper" if o.name in SETS["Paper"] else "Ware"]); o.data.polygons.foreach_set("material_index", np.zeros(len(o.data.polygons), np.int32))
fo = []
for o in OBS:
    if o.name in GLS:
        n = o.name; g = GLS[n]; g.hide_render = False
        if not g.data.uv_layers: g.data.uv_layers.new(name=o.data.uv_layers[0].name)
        o = K.join([o, g], n)
    fo.append(o)
for o in list(bpy.data.objects):
    if o not in fo: bpy.data.objects.remove(o)
K.export_fbx(FBX); print("EXPORT", [(o.name, [m.name for m in o.data.materials]) for o in fo])
if PREV:
    for tag, bk in MB.items():
        bk.use_nodes = True; nt = bk.node_tree; p = K._principled(bk)
        def ti(f, nc): t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{TEX}/{tag}/{f}.png", check_existing=False); t.image.colorspace_settings.name = 'Non-Color' if nc else 'sRGB'; return t.outputs[0]
        nt.links.new(ti("base_color", 0), p.inputs["Base Color"]); nt.links.new(ti("roughness", 1), p.inputs["Roughness"]); nt.links.new(ti("metallic", 1), p.inputs["Metallic"]); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(ti("normal", 1), nm.inputs[1]); nt.links.new(nm.outputs[0], p.inputs["Normal"])
    GLASS.use_nodes = True; gp = K._principled(GLASS); gp.inputs["Transmission Weight"].default_value = 1; gp.inputs["Roughness"].default_value = .03; gp.inputs["IOR"].default_value = 1.1
    pos = {"Centerpiece": (0, .12), "UsedCups": (-.13, -.14), "Newspaper": (.52, 0), "SodaCan": (.27, .10), "Textbook": (-.42, 0), "Pens": (.24, -.12)}
    for o in fo: o.location = (*pos[o.name], 0)
    bpy.ops.mesh.primitive_plane_add(size=4); t = bpy.data.materials.new("tb"); t.use_nodes = True; K._principled(t).inputs["Base Color"].default_value = (.16, .08, .04, 1); K._principled(t).inputs["Roughness"].default_value = .4; bpy.context.active_object.data.materials.append(t)
    wd.use_nodes = True; wd.node_tree.nodes["Background"].inputs[0].default_value = (.6, .7, .9, 1); wd.node_tree.nodes["Background"].inputs[1].default_value = .35
    bpy.ops.object.light_add(type='AREA', location=(-.8, -.4, 1.3)); l = bpy.context.active_object; l.data.energy = 22; l.data.size = .5; l.data.color = (1, .85, .65); l.rotation_euler = (Vector((0, 0, 0)) - l.location).to_track_quat('-Z', 'Y').to_euler()
    SC.cycles.samples = 48; SC.cycles.use_denoising = True; SC.cycles.max_bounces = 8; SC.view_settings.view_transform = 'AgX'
    for n, loc, tgt, lens in (("geral", (0, -1.0, .75), (.03, 0, .02), 38), ("mesa", (.06, -.40, .26), (.05, .10, .07), 45), ("xicara", (.02, -.52, .30), (0, -.13, .02), 45), ("jornal", (.50, -.42, .42), (.52, -.02, 0), 40)):
        c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); c.data.lens = lens; c.data.clip_start = .01; c.location = loc; c.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); SC.collection.objects.link(c); SC.camera = c
        SC.render.resolution_x, SC.render.resolution_y = 1200, 800; SC.render.filepath = f"{PREV}/prop_{n}.png"; bpy.ops.render.render(write_still=True)
print("PROPS OK")
