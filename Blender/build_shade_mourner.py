# AS QUE CHORAM (final do pesadelo): a mesma entidade, mais leve (dezenas na tela), parada, de cabeça baixa, chorando. Roda DENTRO do
# build_shade_entity.py (usa o corpo, os ossos e a cinemática dele): MOURN=1 blender -b -P build_shade_entity.py -- <projeto> <ShadeMourner.fbx> [prévias]
bpy.context.view_layer.objects.active = me
mod = me.modifiers.new('leve', 'DECIMATE'); mod.ratio = 0.13; bpy.ops.object.modifier_move_to_index(modifier='leve', index=0); bpy.ops.object.modifier_apply(modifier='leve'); mesh = me.data
for p in mesh.polygons: p.use_smooth = True
print('leve:', sum(len(p.vertices) - 2 for p in mesh.polygons), 'triângulos, cores', [c.name for c in mesh.color_attributes])
far = me.copy(); far.data = me.data.copy(); far.name = "MournerFar"; sc.collection.objects.link(far); bpy.ops.object.select_all(action="DESELECT"); far.select_set(True); bpy.context.view_layer.objects.active = far
m2 = far.modifiers.new("longe", "DECIMATE"); m2.ratio = .17; bpy.ops.object.modifier_move_to_index(modifier="longe", index=0); bpy.ops.object.modifier_apply(modifier="longe"); far.hide_render = True
print("longe:", sum(len(p.vertices) - 2 for p in far.data.polygons), [m.type for m in far.modifiers]); bpy.context.view_layer.objects.active = me
clips.clear()
def sob(base, beats, length, deep=1.0, sway=0.0):
    """o choro: soluços (o ombro sobe num tranco, o tronco dobra, a cabeça balança) e o corpo cedendo entre eles. Emenda no laço."""
    ks = {0: base}
    for t, a in beats:
        a *= deep; hp, sp, hd, sh_ = base['hip'], base['spine'], base['head'], base['shrug']
        up = K(base, spine=(sp[0] - 2.2 * a, sp[1], sp[2]), head=(hd[0] - 3 * a, hd[1] + 1.2 * a, hd[2]), shrug=(sh_[0] + 7 * a, sh_[1]))
        dn = K(base, hip=(hp[0], hp[1], hp[2] - .008 * a), spine=(sp[0] + 2.6 * a, sp[1], sp[2]), head=(hd[0] + 4 * a, hd[1] - 1.0 * a, hd[2]), shrug=(sh_[0] - 1.5 * a, sh_[1]))
        ks[t] = up; ks[t + .13] = dn; ks[t + .24] = K(base, shrug=(sh_[0] + 2 * a, sh_[1])); ks[t + .46] = base
    if sway: hp = base['hip']; ks[length * .55] = K(base, hip=(hp[0] + sway, hp[1], hp[2]), spine=(base['spine'][0], base['spine'][1] + sway * 60, base['spine'][2]))
    ks[length] = base; return ks
S0_ = K(hip=(0, .01, 1.10), hrot=(3, 0, 0), spine=(16, 0, 0), head=(64, 0, 0), neck=.80, lf=(.11, .02, .10), rf=(.12, -.03, .10), kn=(.12, -1, 0), shake=(.25, .15, 1.2))
FC = dict(hs=1, el=(.42, -.45, -1), hd=(-.26, -.42, .80), pa=(-.10, .82, .55), cu=(20, 34, 30, 3))
rosto = K(S0_, head=(58, 0, 0), spine=(20, 0, 0), h=(.066, -.100, -.215), shrug=(6, 6), **FC)
solta = K(S0_, spine=(22, 3, 2), head=(84, 5, 8), lh=(.25, -.13, .86), rh=(.24, -.17, .84), el=(.6, 1, 0), hd=(.02, -.18, -1), pa=(-.9, .3, 0), cu=(8, 22, 18, 1), shrug=(-3, 0), hip=(.02, .02, 1.09))
abraco = K(S0_, spine=(24, 0, -4), head=(72, -4, -6), lh=(-.03, -.205, 1.30), rh=(-.02, -.265, 1.22), el=(.30, .35, -1), lhd=(-.92, .40, .28), rhd=(-.92, .42, .16), pa=(-.4, .9, .1), cu=(14, 30, 24, 2), shrug=(8, 14))
suplica = K(solta, spine=(14, -2, -4), head=(60, -4, 4), rh=(.17, -.47, 1.10), rel=(.35, .5, -1), rhd=(-.12, -1, .10), rpa=(-.1, -.12, 1), rcu=(6, 20, 16, 9), shake=(.3, .9, 3))
reza = K(S0_, spine=(24, 0, 0), head=(72, 0, 0), lh=(.030, -.30, 1.27), rh=(.030, -.30, 1.27), el=(.28, .35, -1), hd=(-.05, -.62, .78), pa=(-1, 0, 0), cu=(4, 10, 8, 0), shrug=(7, 8))
cranio = K(S0_, spine=(28, 0, 3), head=(70, 0, 6), hs=1, h=(.142, -.050, -.020), el=(1, -.55, -.35), hd=(-.20, -.38, .90), pa=(-.96, .10, -.10), cu=(-2, 22, 20, 12), shrug=(12, 6))
clips['Face'] = play('Face', sob(rosto, [(.35, 1), (.85, .8), (1.30, 1.1), (2.6, .5), (3.05, .9)], 4.0), 4.0)
clips['Hang'] = play('Hang', sob(solta, [(.6, .7), (1.15, .5), (3.2, .9), (3.7, .5)], 4.6, 1, .02), 4.6)
clips['Hug'] = play('Hug', sob(abraco, [(.2, .8), (.7, .6), (1.9, 1), (2.35, .8), (2.8, .5)], 4.3, 1, .015), 4.3)
clips['Plead'] = play('Plead', sob(suplica, [(.9, .7), (1.4, .9), (3.4, .6)], 4.8, 1, -.015), 4.8)
clips['Pray'] = play('Pray', sob(reza, [(.5, .7), (.95, .9), (1.4, .6), (3.3, .7)], 4.4), 4.4)
clips['Skull'] = play('Skull', sob(cranio, [(.3, 1.1), (.8, .9), (2.2, .7), (2.65, 1.2), (3.1, .7)], 4.2, 1, .012), 4.2)
if PREV:
    for o in [srun] + sm + rm: o.hide_render = True
    mat = bpy.data.materials.new('k'); mesh.materials.clear(); mesh.materials.append(mat); sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.render.resolution_x = 340; sc.render.resolution_y = 560; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 60; i = 0
    for nm in clips:
        arm.animation_data.action = clips[nm]; arm.animation_data.action_slot = clips[nm].slots[0]; sc.frame_set(3); bpy.context.view_layer.update()
        for eye in ((-.3, -3.6, 1.65), (3.9, -1.0, 1.2)): cam.location = eye; cam.rotation_euler = (Vector((0, -.1, 1.0)) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{PREV}/m{i:02d}.png'; bpy.ops.render.render(write_still=True); i += 1
    mesh.materials.clear()
bpy.ops.object.select_all(action='DESELECT')
for o in [srun] + sm + rm: bpy.data.objects.remove(o, do_unlink=True)
for x in list(bpy.data.actions):
    if x not in clips.values(): bpy.data.actions.remove(x)
arm.name = 'ShadeMourner'; me.name = 'MournerBody'; arm.select_set(True); me.select_set(True); far.data.materials.clear(); far.hide_render = False; far.select_set(True); bpy.context.view_layer.objects.active = arm; arm.animation_data.action = clips['Hang']
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_step=1.0, mesh_smooth_type='FACE', colors_type='LINEAR', use_mesh_modifiers=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL')
print('FEITO MOURNER'); sys.exit()
