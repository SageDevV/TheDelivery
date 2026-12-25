# Prólogo (Nightmare): retratos dos NPCs para o cartaz e os quadros. blender -b --python nightmare_hd_portraits.py -- <saida> <Models> NPC6 NPC2 ...
import bpy, sys, os, glob, math
from mathutils import Vector
OUT, M = sys.argv[sys.argv.index("--") + 1:][:2]; NS = sys.argv[sys.argv.index("--") + 3:]
for n in NS:
    bpy.ops.wm.read_factory_settings(use_empty=True); fb = sorted(glob.glob(f"{M}/{n}/*.fbx"), key=lambda p: ("Walk" in p or "Sweep" in p, len(p)))[0]; bpy.ops.import_scene.fbx(filepath=fb)
    ims = [p for p in glob.glob(f"{M}/{n}/**/*.*", recursive=True) if p.lower().endswith((".png", ".jpg")) and any(k in os.path.basename(p).lower() for k in ("base", "diff", "albedo", "color")) and "normal" not in p.lower()]; tx = sorted(ims, key=lambda p: ("real" not in p.lower(), -os.path.getsize(p)))
    ar = [o for o in bpy.data.objects if o.type == 'ARMATURE']; [setattr(a.data, "pose_position", 'REST') for a in ar]; me = [o for o in bpy.data.objects if o.type == 'MESH']
    m = bpy.data.materials.new("m"); m.use_nodes = True; nt = m.node_tree; p = nt.nodes["Principled BSDF"]; p.inputs["Roughness"].default_value = .6
    if tx: t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tx[0]); nt.links.new(t.outputs[0], p.inputs["Base Color"])
    for o in me: o.data.materials.clear(); o.data.materials.append(m); [setattr(f, "material_index", 0) for f in o.data.polygons]
    bpy.context.view_layer.update(); hb = [(a, b) for a in ar for b in a.data.bones if b.name.lower().split(":")[-1] in ("head",)]
    vs = [o.matrix_world @ v.co for o in me for v in o.data.vertices]; top = max(v.z for v in vs); H = top - min(v.z for v in vs); cx = sum(v.x for v in vs if v.z > top - H * .12) / max(1, sum(1 for v in vs if v.z > top - H * .12)); cy = sum(v.y for v in vs if v.z > top - H * .12) / max(1, sum(1 for v in vs if v.z > top - H * .12))
    c = Vector((cx, cy, top - H * .115)); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; sc.cycles.device = 'GPU'; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .5, .55, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .5
    l = bpy.data.objects.new("l", bpy.data.lights.new("l", 'AREA')); l.data.energy = 60 * H * H / 3; l.data.size = .8 * H; l.location = c + Vector((-.6, -.9, .5)) * H * .7; l.rotation_euler = (c - l.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(l)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85; d = Vector((.12, -1, .03)).normalized(); cam.location = c + d * H * .86; cam.data.clip_start = .001 * H; cam.data.clip_end = 100 * H; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); sc.render.resolution_x = sc.render.resolution_y = 768; sc.render.filepath = f"{OUT}/{n}.png"; bpy.ops.render.render(write_still=True); print("RET", n, H, tx[:1])
