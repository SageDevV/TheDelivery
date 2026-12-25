"""Fotos escaneadas (Poly Haven, CC0) → máscara única por conjunto: R aspereza, G oclusão, B altura (esticada). Cor e normal seguem como vieram, em 4K.
Uso: blender -b --factory-startup -P pack_scans.py -- <pasta das fotos> <pasta de saída> nome=Saida ..."""
import bpy, sys, shutil
import numpy as np
A = sys.argv[sys.argv.index('--') + 1:]; SRC, OUT = A[:2]
def load(p):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); a = a.reshape(h, w, 4)[..., 0]; return a.reshape(h // 2, 2, w // 2, 2).mean((1, 3)) if w > 2048 else a
for it in A[2:]:
    n, o = it.split('='); r, ao, d = (load(f'{SRC}/{n}_{k}.jpg') for k in ('rough', 'ao', 'disp')); lo, hi = np.percentile(d[::4, ::4], (1, 99)); k = np.ones((*r.shape, 4), np.float32); k[..., 0] = r; k[..., 1] = ao; k[..., 2] = np.clip((d - lo) / (hi - lo), 0, 1); h, w = r.shape; im = bpy.data.images.new(o, w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.pixels.foreach_set(k.ravel()); im.filepath_raw = f'{OUT}/{o}_Mask.png'; im.file_format = 'PNG'; im.save(); shutil.copy(f'{SRC}/{n}_diff.jpg', f'{OUT}/{o}_Base.jpg'); shutil.copy(f'{SRC}/{n}_nor_gl.jpg', f'{OUT}/{o}_Normal.jpg'); print(o, 'aspereza %.2f altura %.3f..%.3f' % (r.mean(), lo, hi))
print('PRONTO')
