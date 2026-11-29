"""GeneratorBody atlas, baked in metres on its own UV set by build_ship.py.
Requires Pillow in Blender's Python. Colour is sRGB, normal and metallic/gloss are linear.
"""

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

SIZE = 2048
FONT = Path(__file__).resolve().parents[1] / "Assets/Imports/TextMesh Pro/Fonts/LiberationSans.ttf"


def artwork():
    def label(draw, xy, text, size, color):
        draw.text(xy, text, font=ImageFont.truetype(str(FONT), size), fill=color, anchor="mm")

    ivory, gold, ink = "#dfd8ba", "#d49e4b", "#282c2a"
    panel = Image.new("RGBA", (700, 440))
    d = ImageDraw.Draw(panel)
    d.rounded_rectangle((11, 11, 688, 428), radius=9, outline="#afafa0", width=3)
    d.line((25, 70, 674, 70), fill=gold, width=5)
    label(d, (203, 46), "QUADRO DE PARTIDA", 29, ivory)
    label(d, (590, 46), "SÉRIE 48", 20, gold)
    for x, name in ((130, "TENSÃO"), (310, "PRESSÃO")):
        label(d, (x, 220), name, 20, ivory)
    label(d, (549, 158), "COMANDO", 22, ivory)
    for x, name in ((500, "I"), (600, "II")):
        d.rounded_rectangle((x - 31, 222, x + 31, 287), radius=5, outline=ivory, width=3)
        label(d, (x, 308), name, 20, ivory)
    d.rectangle((42, 337, 659, 404), fill=gold)
    d.polygon([(59, 390), (79, 347), (99, 390)], outline=ink, width=3)
    d.polygon([(80, 355), (72, 373), (80, 373), (76, 386), (89, 366), (80, 368)], fill=ink)
    label(d, (369, 371), "PERIGO  /  ALTA TENSÃO", 31, ink)
    for x in (24, 676):
        for y in (25, 415):
            d.ellipse((x - 7, y - 7, x + 7, y + 7), fill="#96978c", outline=ink, width=2)
            d.line((x - 4, y + 3, x + 4, y - 3), fill=ink, width=2)

    tank = Image.new("RGBA", (600, 162))
    d = ImageDraw.Draw(tank)
    d.line((6, 15, 594, 15), fill=ink, width=6)
    d.polygon([(57, 30), (99, 75), (57, 120), (15, 75)], outline=ink, width=6)
    d.polygon([(57, 48), (42, 77), (72, 77)], fill=ink)
    d.ellipse((41, 65, 73, 96), fill=ink)
    d.text(
        (337, 73),
        "D I E S E L",
        font=ImageFont.truetype(str(FONT), 71),
        fill=ink,
        anchor="mm",
        stroke_width=1,
    )
    label(d, (333, 132), "COMBUSTÍVEL  /  USO NAVAL", 23, ink)

    plate = Image.new("RGBA", (490, 210), "#343e3c")
    d = ImageDraw.Draw(plate)
    d.rectangle((5, 5, 484, 204), outline=ivory, width=4)
    label(d, (244, 53), "GRUPO AUXILIAR", 42, ivory)
    d.line((20, 90, 468, 90), fill=ivory, width=3)
    label(d, (244, 123), "GERAÇÃO   /   MARÍTIMA", 24, ivory)
    label(d, (244, 169), "24 kVA     •     60 Hz", 24, ivory)
    for x in (17, 473):
        for y in (17, 193):
            d.ellipse((x - 4, y - 4, x + 4, y + 4), fill=gold)

    def dial(unit, maximum):
        im = Image.new("RGBA", (256, 256), "#d9d3b8")
        draw = ImageDraw.Draw(im)
        for i in range(25):
            angle = math.radians(150 + i * 10)
            dx, dy = math.cos(angle), math.sin(angle)
            r = 90 if i % 4 == 0 else 102
            color = "#9a412c" if i >= 21 else ink
            draw.line(
                (128 + dx * r, 130 + dy * r, 128 + dx * 115, 130 + dy * 115),
                fill=color,
                width=6 if i % 4 == 0 else 3,
            )
        label(draw, (128, 169), unit, 40, ink)
        label(draw, (60, 143), "0", 23, ink)
        label(draw, (193, 142), maximum, 22, ink)
        return np.asarray(im)

    return {
        "panel": np.asarray(panel),
        "tank": np.asarray(tank),
        "plate": np.asarray(plate),
        "volts": dial("V", "300"),
        "pressure": dial("bar", "10"),
    }


def rasterize(mesh):
    """Interpolate model-space coordinates at the centre of each covered UV texel."""
    pos = np.zeros((SIZE, SIZE, 3), np.float32)
    ids = np.full((SIZE, SIZE), -1, np.int16)
    xyz = np.array([v.co[:] for v in mesh.vertices], np.float32)
    uv = np.array([v.uv[:] for v in mesh.uv_layers.active.data], np.float32)
    uv[:, 1] = 1 - uv[:, 1]
    uv = uv * SIZE - 0.5
    mesh.calc_loop_triangles()
    for tri in mesh.loop_triangles:
        a, b, c = uv[list(tri.loops)]
        lo = np.maximum(np.ceil(np.minimum(np.minimum(a, b), c)), 0).astype(int)
        hi = np.minimum(np.floor(np.maximum(np.maximum(a, b), c)), SIZE - 1).astype(int)
        cols, rows = np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)
        if not len(cols) or not len(rows):
            continue
        u, v = b - a, c - a
        det = u[0] * v[1] - u[1] * v[0]
        if abs(det) < 1e-7:
            continue
        dx, dy = cols[None, :] - a[0], rows[:, None] - a[1]
        s, t = (dx * v[1] - dy * v[0]) / det, (dy * u[0] - dx * u[1]) / det
        inside = (s >= 0) & (t >= 0) & (s + t <= 1)
        py, px = np.where(inside)
        p, q, r = xyz[list(tri.vertices)]
        pos[rows[py], cols[px]] = p + s[inside, None] * (q - p) + t[inside, None] * (r - p)
        ids[rows[py], cols[px]] = tri.material_index
    return pos, ids


def noise(x, y, z, scale):
    """Continuous value noise. The repeating lattice is larger than the machine."""
    a, b, c = x * scale, y * scale, z * scale
    i, j, k = np.floor(a).astype(int), np.floor(b).astype(int), np.floor(c).astype(int)

    def smooth(t):
        return t * t * (3 - 2 * t)

    a, b, c = smooth(a - i), smooth(b - j), smooth(c - k)
    result = 0
    for dz in (0, 1):
        for dy in (0, 1):
            for dx in (0, 1):
                value = LATTICE[(i + dx) % 193, (j + dy) % 193, (k + dz) % 193]
                result += value * (a if dx else 1 - a) * (b if dy else 1 - b) * (c if dz else 1 - c)
    return result.astype(np.float32)


LATTICE = np.random.default_rng(510).random((193, 193, 193), dtype=np.float32)


def ramp(t):
    return np.clip(t, 0, 1)


def mix(a, b, t):
    return a * (1 - t[:, None]) + np.asarray(b) * t[:, None]


def shade(kind, xyz, art):
    x, y, z = xyz.T
    mottling = noise(x, y, z, 7)
    grain = noise(x, y, z, 260)
    pits = 0.64 * noise(x, y, z, 30) + 0.36 * noise(x, y, z, 92)
    runs = noise(x * 2.2, y * 2.2, z * 0.086, 32)
    colors = {
        "GenPaint": (164, 126, 52),
        "DarkSteel": (77, 82, 80),
        "RustBare": (112, 72, 49),
        "GaugeFace": (216, 209, 179),
        "HazardBlack": (35, 36, 33),
        "Rubber": (45, 43, 39),
    }
    base = np.tile(colors[kind], (len(x), 1)).astype(np.float32)
    metal = np.full_like(x, 0.55 if kind == "DarkSteel" else 0.05)
    gloss = 0.42 + 0.16 * (grain - 0.5)
    height = 0.035 * grain
    dirt = ramp((0.45 - z) * 1.2 + 0.23 * runs) * (0.4 + 0.6 * mottling)

    if kind == "GenPaint":
        # Distance to the two nearest walls of each casing localizes chips to folds.
        tank = z > 0.921
        radiator = x > 0.421
        half = np.where(radiator[:, None], [0.12, 0.40, 0.43], [0.52, 0.36, 0.39])
        center = np.where(radiator[:, None], [0.54, 0, 0.57], [-0.10, 0, 0.53])
        distance = np.sort(np.abs(half - np.abs(xyz - center)), axis=1)[:, 1]
        distance = np.where(tank, np.minimum(abs(x + 0.57), abs(x - 0.33)), distance)
        edge = ramp(1 - distance / 0.034)
        oxidation = ramp((0.53 * edge + 0.85 * pits + 0.23 * mottling - 0.795) * 7)
        bare = ramp((edge + 0.62 * pits - 1.07) * 4)
        base = mix(base, (121, 70, 39), oxidation)
        base = mix(base, (111, 117, 110), bare)
        metal += 0.70 * bare
        gloss += 0.16 * bare - 0.22 * oxidation
        height += 0.14 * oxidation * pits - 0.08 * bare
        grime = ramp((runs - 0.50) * 2.5) * (0.13 + 0.27 * (1 - ramp(z)))
        oil = np.exp(-(((x + 0.50) / 0.073) ** 2)) * ramp((z - 0.87) * 3) * (0.27 + 0.45 * runs)
        # Dirt gathers against the switchboard flange and beneath the two retaining bands.
        panel_gap = np.maximum.reduce([-0.55 - x, x - 0.15, 0.42 - z, z - 0.86, np.zeros_like(x)])
        flange = np.exp(-panel_gap / 0.014) * (y < -0.35) * (x < 0.42)
        straps = np.exp(-np.minimum(abs(x + 0.50), abs(x - 0.25)) / 0.028) * tank
        dirt = ramp(dirt + grime + oil + 0.48 * flange + 0.42 * straps)
    elif kind == "DarkSteel":
        panel = (y < -0.365) & (x >= -0.551) & (x <= 0.151) & (z >= 0.419) & (z <= 0.861)
        rim = np.minimum.reduce([abs(x + 0.55), abs(x - 0.15), abs(z - 0.42), abs(z - 0.86)])
        base[panel] = (52, 62, 61)
        rust = ramp((pits + 0.32 * mottling - 0.78) * 5)
        rust *= np.where(panel, 0.12 + 0.88 * np.exp(-rim / 0.025), 1)
        base = mix(base, (138, 82, 48), rust)
        metal *= 1 - rust
        gloss -= 0.24 * rust
        height += 0.12 * rust * grain
    elif kind == "RustBare":
        base = mix(base, (162, 98, 54), pits)
        gloss -= 0.20
        height += 0.18 * pits
    base = mix(base, (51, 46, 35), dirt)
    gloss += dirt * 0.07

    def project(image, u, v, mask, opacity=1):
        nonlocal base, gloss, metal
        keep = mask & (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
        if not keep.any():
            return
        image = art[image]
        pixels = image[
            ((1 - v[keep]) * (image.shape[0] - 1)).astype(int), (u[keep] * (image.shape[1] - 1)).astype(int)
        ]
        ink = pixels[:, 3] / 255 * opacity * (1 - 0.65 * ramp((grain[keep] + 0.45 * pits[keep] - 0.95) * 4))
        base[keep] = mix(base[keep], pixels[:, :3], ink)
        metal[keep] *= 1 - ink
        gloss[keep] *= 1 - 0.17 * ink

    if kind == "DarkSteel":
        project("panel", (x + 0.55) / 0.70, (z - 0.42) / 0.44, y < -0.438)
    if kind == "GenPaint":
        project("tank", (x + 0.465) / 0.67, (z - 0.995) / 0.173, (z > 0.92) & (y < -0.085), 0.9)
        project("plate", (x - 0.177) / 0.215, (z - 0.53) / 0.099, (y < -0.352) & (x < 0.416))
        project("plate", (-x + 0.14) / 0.34, (z - 0.49) / 0.154, (y > 0.352) & (x < 0.416))
        # Intake slots along the lower front service cover, stamped into the sheet.
        slots = (x > -0.52) & (x < 0.05) & (y < -0.353) & (z > 0.205) & (z < 0.35)
        grooves = slots * ramp((np.cos((z - 0.217) * 2 * np.pi / 0.035) - 0.13) * 3.4)
        base = mix(base, (53, 54, 45), grooves * 0.86)
        height -= grooves * 0.32
    if kind == "GaugeFace":
        for cx, im in ((-0.42, "volts"), (-0.24, "pressure")):
            project(im, (x - cx + 0.045) / 0.09, (z - 0.675) / 0.09, (abs(x - cx) < 0.046) & (y < -0.464))
    variation = 1 + 0.15 * (mottling - 0.5) + 0.14 * (grain - 0.5) + 0.10 * (pits - 0.5)
    return np.clip(base * variation[:, None], 0, 255), metal, ramp(gloss), height


def bake_generator(mesh, directory):
    out = Path(directory)
    out.mkdir(parents=True, exist_ok=True)
    pos, ids = rasterize(mesh)
    art = artwork()
    # Five packed PBR values plus scalar relief. Shade in strips to bound working memory.
    color = np.zeros((SIZE, SIZE, 3), np.uint8)
    packed = np.zeros((SIZE, SIZE, 4), np.uint8)
    relief = np.zeros((SIZE, SIZE), np.float32)
    for start in range(0, SIZE, 96):
        strip = slice(start, start + 96)
        for i, material in enumerate(mesh.materials):
            mask = ids[strip] == i
            if not mask.any():
                continue
            rgb, m, s, h = shade(material.name, pos[strip][mask], art)
            color[strip][mask] = rgb
            packed[strip][mask] = (np.stack([m, m, m, s], axis=1) * 255).astype(np.uint8)
            relief[strip][mask] = h

    # Derivatives in UV tangent space. Discard samples across unrelated islands.
    def slope(axis):
        diff = np.roll(relief, -1, axis) - relief
        contiguous = (ids == np.roll(ids, -1, axis)) & (
            np.linalg.norm(pos - np.roll(pos, -1, axis), axis=2) < 0.008
        )
        return diff * contiguous * 1.7

    normal = np.stack([-slope(1), slope(0), np.ones_like(relief)], axis=2)
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    normal = ((normal * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)
    valid = ids >= 0
    # Extrude edge texels for Unity mipmaps and block compression.
    for _ in range(9):
        filled = valid.copy()
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            take = ~filled & np.roll(valid, step, axis)
            rows, cols = np.where(take)
            src = ((rows - step) % SIZE, cols) if axis == 0 else (rows, (cols - step) % SIZE)
            for dest in (color, normal, packed):
                dest[rows, cols] = dest[src]
            filled[take] = True
        valid = filled
    for name, data in [("base_color", color), ("normal", normal), ("metallic_smoothness", packed)]:
        Image.fromarray(data).save(out / (name + ".png"))
