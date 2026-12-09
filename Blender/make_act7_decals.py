"""ATO 7 — decalques realistas (2026-12-08).

  Act7PoliceCivil.png  — atlas da viatura (Imports/Police Car & Helicopter/car.tif) brasileiro:
                          some o distintivo de xerife, "POLICE" e "EMERGENCY 911"; entra "POLÍCIA CIVIL" nas portas,
                          placa Mercosul e "190"; leve encardido de rua.
  Act7PaintErosion.png — textura de face do TextMeshPro para letreiros: tinta descascada (furos no alfa) e encardida.
Uso: blender -b --factory-startup --python make_act7_decals.py -- <car.tif> <saida>
"""
import bpy, sys, os
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
CAR, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)


def load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1].copy()
    bpy.data.images.remove(im)
    return a


def save(path, a):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels = np.clip(a[::-1], 0, 1).ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def noise(h, w, scale, seed, octaves=4):
    r = np.random.default_rng(seed)
    acc = np.zeros((h, w), np.float32); amp = 1.0; tot = 0.0
    fy = np.fft.fftfreq(h)[:, None] * h; fx = np.fft.fftfreq(w)[None, :] * w
    for o in range(octaves):
        s = scale * (2 ** o)
        g = np.exp(-0.5 * (fy ** 2 + fx ** 2) / (s * 0.5) ** 2)
        f = np.fft.ifft2(np.fft.fft2(r.standard_normal((h, w))) * g).real
        f = (f - f.mean()) / (f.std() + 1e-6)
        acc += f * amp; tot += amp; amp *= 0.5
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-6)


def text_mask(text, w, h, bold=True):
    """Renderiza o texto branco sobre preto (Workbench, câmera ortográfica) e devolve a máscara h×w (linha 0 = topo)."""
    scn = bpy.data.scenes.new("txt")
    bpy.context.window.scene = scn if bpy.context.window else scn
    cu = bpy.data.curves.new("t", 'FONT'); cu.body = text; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
    if bold:
        cu.offset = 0.012   # engrossa um pouco o traço (letra de adesivo)
    ob = bpy.data.objects.new("t", cu); scn.collection.objects.link(ob)
    cam_d = bpy.data.cameras.new("c"); cam_d.type = 'ORTHO'
    cam = bpy.data.objects.new("c", cam_d); scn.collection.objects.link(cam); scn.camera = cam
    cam.location = (0, 0, 5)
    # enquadra o texto com folga mínima
    bpy.context.view_layer.update() if bpy.context.view_layer else None
    dg = bpy.context.evaluated_depsgraph_get()
    me = ob.evaluated_get(dg).to_mesh()
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    tw, th = max(xs) - min(xs), max(ys) - min(ys)
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    ob.evaluated_get(dg).to_mesh_clear()
    cam.location = (cx, cy, 5)
    aspect = w / h
    cam_d.ortho_scale = max(tw * 1.04, th * 1.04 * aspect)
    r = scn.render
    r.engine = 'BLENDER_WORKBENCH'; r.resolution_x = w; r.resolution_y = h; r.resolution_percentage = 100
    r.film_transparent = False
    scn.display.shading.light = 'FLAT'; scn.display.shading.color_type = 'SINGLE'
    scn.display.shading.single_color = (1, 1, 1)
    scn.display.shading.background_type = 'WORLD'
    scn.world = bpy.data.worlds.new("w"); scn.world.color = (0, 0, 0)
    scn.view_settings.view_transform = 'Standard'
    r.image_settings.file_format = 'PNG'
    tmp = os.path.join(OUT, "_txt_tmp.png")
    r.filepath = tmp
    bpy.ops.render.render(write_still=True, scene=scn.name)
    m = load(tmp)[..., 0]
    os.remove(tmp)
    bpy.data.scenes.remove(scn)
    return m


def stamp(img, mask, x, y, color, alpha=1.0):
    h, w = mask.shape
    reg = img[y:y + h, x:x + w, :3]
    k = (mask * alpha)[..., None]
    img[y:y + h, x:x + w, :3] = reg * (1 - k) + np.array(color, np.float32)[None, None, :] * k


# ------------------------------------------------------------------ viatura da Polícia Civil

car = load(CAR)
H, W = car.shape[:2]
white = np.median(car[945:985, 200:400, :3].reshape(-1, 3), 0)      # branco da porta
black = np.median(car[600:640, 560:700, :3].reshape(-1, 3), 0)      # preto da carroceria

# apaga distintivo + "POLICE": cada coluna é refeita interpolando a linha de cima e a de baixo da faixa (mantém o
# degradê da pintura); só troca o pixel que foge da interpolação (o desenho), então a divisão das portas fica.
y0, y1, x0, x1 = 806, 900, 150, 424
top = car[y0 - 1, x0:x1, :3]; bot = car[y1, x0:x1, :3]
t = np.linspace(0, 1, y1 - y0, dtype=np.float32)[:, None, None]
interp = top[None] * (1 - t) + bot[None] * t
region = car[y0:y1, x0:x1, :3]
art = (np.abs(region - interp).sum(-1) > 0.12).astype(np.float32)
art = np.clip(np.maximum(art, np.roll(art, 1, 0)), 0, 1)
art = np.maximum(art, np.roll(art, 1, 1))
car[y0:y1, x0:x1, :3] = region * (1 - art[..., None]) + interp * art[..., None]

# o texto das portas NÃO vai no atlas: os dois lados do carro usam a mesma UV (um lado sairia espelhado).
# Ele vira um adesivo próprio (Act7PoliceDoorText.png), colado em cada porta pelo Unity.
door = np.zeros((160, 1024, 4), np.float32)
m = text_mask("POLÍCIA CIVIL", 1000, 104)
door[4:108, 12:1012, :3] = 0.05; door[4:108, 12:1012, 3] = m
m = text_mask("4ª DELEGACIA DE POLÍCIA", 560, 36, bold=False)
door[118:154, 232:792, :3] = 0.08; door[118:154, 232:792, 3] = np.maximum(door[118:154, 232:792, 3], m)
chip = np.clip((noise(160, 1024, 30, seed=61) - 0.72) * 6, 0, 1)
door[..., 3] *= 1 - chip * 0.8
save(f"{OUT}/Act7PoliceDoorText.png", door)

# placa Mercosul
px0, py0, px1, py1 = 12, 682, 196, 730
car[py0:py1, px0:px1, :3] = (0.93, 0.93, 0.92)
car[py0:py0 + 10, px0:px1, :3] = (0.05, 0.20, 0.55)
m = text_mask("BRASIL", 60, 8, bold=False); stamp(car, m, px0 + 62, py0 + 1, (0.95, 0.95, 0.95))
m = text_mask("PCV4D21", 160, 32); stamp(car, m, px0 + 12, py0 + 13, (0.04, 0.04, 0.05))

# "EMERGENCY 911" → "190"
car[985:1020, 845:1020, :3] = black
m = text_mask("190", 70, 26); stamp(car, m, 935, 989, (0.92, 0.92, 0.90))

# encardido de rua: manchas grandes + respingo concentrado na metade de baixo de cada peça
n1 = noise(H, W, 6, seed=41); n2 = noise(H, W, 40, seed=42, octaves=3)
dirt = np.clip((n1 - 0.45) * 1.6, 0, 1) * 0.22 + (n2 - 0.5) * 0.06
car[..., :3] = np.clip(car[..., :3] * (1 - dirt[..., None]) + np.array([0.22, 0.19, 0.15])[None, None, :] * dirt[..., None] * 0.6, 0, 1)
save(f"{OUT}/Act7PoliceCivil.png", car)
print("VIATURA ok", np.round(white, 3), np.round(black, 3))

# ------------------------------------------------------------------ tinta gasta para letreiros (TMP _FaceTex)

N = 512
a = noise(N, N, 10, seed=51, octaves=5)
b = noise(N, N, 3, seed=52, octaves=4)
chip = np.clip((a - 0.70) * 8.0, 0, 1) * np.clip((b - 0.35) * 3.0, 0, 1)        # lascas onde a tinta caiu
alpha = 1 - chip * 0.95
grime = 1 - np.clip((noise(N, N, 4, seed=53) - 0.4) * 1.2, 0, 1) * 0.35        # desbotado/encardido
tex = np.stack([grime, grime * 0.98, grime * 0.94, alpha], -1)
save(f"{OUT}/Act7PaintErosion.png", tex)
print("EROSAO ok", float(chip.mean()))
