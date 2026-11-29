"""Bake three face-down poses with the head below shoulder level for the flooded hold."""
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

MODELS = Path(__file__).resolve().parents[1] / "Assets/_Project/Models"


def point_limb(armature, name, direction):
    bone = armature.pose.bones[name]
    world = armature.matrix_world
    head = world @ bone.head
    current = (world @ bone.tail - head).normalized()
    rotation = current.rotation_difference(Vector(direction).normalized()).to_matrix().to_4x4()
    around_head = Matrix.Translation(head) @ rotation @ Matrix.Translation(-head)
    bone.matrix = world.inverted() @ around_head @ world @ bone.matrix
    bpy.context.view_layer.update()


def bake(npc, name, pitch, roll, directions):
    existing = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(MODELS / npc / f"{npc}_Walking.fbx"), use_anim=False)
    imported = set(bpy.context.scene.objects) - existing
    armature = next(obj for obj in imported if obj.type == "ARMATURE")
    source = next(obj for obj in imported if obj.type == "MESH")
    # Start at the bind pose, independent of the walking clip's first frame.
    for bone in armature.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for name_bone, direction in directions.items():
        point_limb(armature, name_bone, direction)
    posed = source.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(posed)
    pivot = armature.matrix_world @ armature.pose.bones["Spine02"].head
    lie_down = Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Rotation(math.radians(pitch), 4, "X")
    mesh.transform(lie_down @ Matrix.Translation(-pivot) @ posed.matrix_world)
    mesh.name = name
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for item in imported:
        bpy.data.objects.remove(item, do_unlink=True)
    return obj


bpy.ops.wm.read_factory_settings(use_empty=True)
bodies = [
    bake("NPC5", "Deckhand", 96, 3, {
        "LeftArm": (.75, -.1, -.5), "LeftForeArm": (.55, -.22, -.8),
        "RightArm": (-.33, -.15, -.9), "RightForeArm": (.14, -.25, -.7),
        "LeftLeg": (.15, .12, -.9),
    }),
    bake("NPC4", "Raincoat", 96, -4, {
        "LeftArm": (.85, .04, -.5), "LeftForeArm": (.88, .04, -.1),
        "RightArm": (-.7, .08, -.6), "RightForeArm": (-.62, .09, -.34),
        "RightUpLeg": (-.35, -.08, -.9), "RightLeg": (.2, .28, -.9),
    }),
    bake("NPC6", "Passenger", 97, 4, {
        "LeftArm": (.48, -.12, -.8), "LeftForeArm": (.7, -.19, -.25),
        "RightArm": (-.45, -.12, -.8), "RightForeArm": (.15, -.25, -.85),
        "LeftUpLeg": (.2, -.45, -.8), "LeftLeg": (.1, .58, -.8),
    }),
]
bpy.ops.object.select_all(action="DESELECT")
for obj in bodies:
    obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(MODELS / "Ship/FloatingBodies.fbx"), use_selection=True,
                         object_types={"MESH"}, bake_anim=False, path_mode="STRIP",
                         apply_unit_scale=True, bake_space_transform=True)
