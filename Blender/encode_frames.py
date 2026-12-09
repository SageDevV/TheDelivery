"""Codifica a sequência Temp/DemoFrames/fNNNN.jpg + audio.wav em MP4 H.264/AAC usando o FFMPEG embutido no Blender.

Uso: blender -b --python Blender/encode_frames.py -- <pasta_frames> <audio.wav|-> <saida.mp4> <fps>
"""
import bpy, sys, os, glob

argv = sys.argv[sys.argv.index("--") + 1:]
frames_dir, audio, out_mp4, fps = argv[0], argv[1], os.path.abspath(argv[2]), int(argv[3])

files = sorted(glob.glob(os.path.join(frames_dir, "f*.jpg")))
if not files:
    raise SystemExit("Sem frames em " + frames_dir)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
first = bpy.data.images.load(files[0])
w, h = first.size
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
sc.render.fps = fps
sc.render.fps_base = 1.0

se = sc.sequence_editor_create()
strip = se.strips.new_image("frames", files[0], channel=1, frame_start=1)
for f in files[1:]:
    strip.elements.append(os.path.basename(f))
sc.frame_start, sc.frame_end = 1, len(files)

if audio != "-" and os.path.isfile(audio):
    se.strips.new_sound("audio", audio, channel=2, frame_start=1)

r = sc.render
try:
    r.image_settings.media_type = 'VIDEO'   # Blender 5.x: vídeo é um media_type próprio
except Exception:
    pass
r.image_settings.file_format = 'FFMPEG'
r.ffmpeg.format = 'MPEG4'
r.ffmpeg.codec = 'H264'
r.ffmpeg.constant_rate_factor = 'HIGH'
r.ffmpeg.ffmpeg_preset = 'GOOD'
r.ffmpeg.audio_codec = 'AAC'
r.ffmpeg.audio_bitrate = 192
r.filepath = out_mp4
os.makedirs(os.path.dirname(out_mp4), exist_ok=True)
bpy.ops.render.render(animation=True)
print("ENCODE OK", out_mp4, len(files), "frames")
