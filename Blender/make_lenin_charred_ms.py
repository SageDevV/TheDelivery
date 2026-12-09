import bpy, sys, numpy as np
D = sys.argv[-1]
def load(n):
    im = bpy.data.images.load(f"{D}/LeninCharred_{n}.png"); im.colorspace_settings.name = 'Non-Color'
    w, h = im.size; p = np.empty(w*h*4, np.float32); im.pixels.foreach_get(p); return p.reshape(-1,4), w, h
m, w, h = load("metallic"); r, _, _ = load("roughness"); print("R mean", r[:,0].mean(), r[:,3].mean())
out = np.zeros_like(m); out[:,0] = m[:,0]*0.25; out[:,1] = out[:,0]; out[:,2] = out[:,0]; out[:,3] = 1.0 - r[:,0]   # carvão não é metal
im = bpy.data.images.new("ms", w, h, alpha=True); im.colorspace_settings.name='Non-Color'; im.pixels.foreach_set(out.ravel())
im.filepath_raw = f"{D}/LeninCharred_MetallicSmoothness.png"; im.file_format='PNG'; im.save(); print("MS OK", w, h, "metal max", m[:,0].max(), "smooth mean", out[:,3].mean())
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f"{D}/LeninCharred.fbx")
for o in bpy.data.objects:
    print("OBJ", o.type, o.name, tuple(round(v,3) for v in o.dimensions), tuple(round(v,3) for v in o.scale))
    if o.type == 'ARMATURE': print("BONES", [b.name for b in o.data.bones][:30])
