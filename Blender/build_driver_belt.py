"""Build the three-point belt and seated clothing for the Act 5 Tocus."""
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

root = Path(__file__).resolve().parents[1]
models = root / "Assets/_Project/Models/Clear"
bpy.ops.wm.read_factory_settings(use_empty=True)


def blender(p):
    x, y, z = p  # Tocus driver coordinates, in metres
    return Vector((-x, -z, y))


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def block(name, pos, size, finish, bevel):
    bpy.ops.mesh.primitive_cube_add(size=1, location=blender(pos))
    ob = bpy.context.object
    ob.name = name
    ob.dimensions = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    ob.data.materials.append(material(finish))
    mod = ob.modifiers.new("Rounded edges", "BEVEL")
    mod.width, mod.segments = bevel, 3
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return ob


def join(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = parts[0]
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    ob.name = name
    return ob


park = Vector((-.605, .989, -.105))
draw = Vector((-.512, 1.003, .231))
aligned = Vector((-.154, .674, .121))
latched = Vector((-.154, .597, .121))
upper = Vector((-.566, 1.153, -.176))
lower = Vector((-.623, .445, .035))
for name, pos in zip(("Parked", "Draw", "Aligned", "Latched"), (park, draw, aligned, latched)):
    marker = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(marker)
    marker.location = blender(pos)

# The crossbar is the grip origin. The perforated steel blade enters the slot below it.
parts = [block("Bar", (0, 0, 0), (.058, .011, .013), "Case", .004)]
for x in (-.025, .025):
    parts.append(block("Eyelet", (x,-.009,0), (.008,.026,.010), "Steel", .002))
parts.append(block("Bridge", (0,-.020,0), (.054,.009,.010), "Steel", .003))
for x in (-.012,.012):
    parts.append(block("Blade", (x,-.035,0), (.010,.027,.004), "Steel", .001))
parts.append(block("Tip", (0,-.047,0), (.032,.009,.004), "Steel", .002))
join(parts,"Tongue")

def receiver(label, offset, size, finish, bevel):
    return block(label, latched + Vector(offset), size, finish, bevel)

parts = [receiver("Stalk",(0,-.115,-.006),(.032,.140,.023),"Case",.009),
         receiver("Base",(0,-.063,0),(.073,.076,.048),"Case",.009),
         receiver("Lip",(0,-.028,.015),(.073,.016,.019),"Case",.004),
         receiver("Button",(.010,-.023,-.021),(.056,.024,.023),"Button",.004)]
for x in (-.031,.031):
    parts.append(receiver("Side", (x,-.025,0),(.011,.028,.047),"Case",.004))
for x in (-.016,-.008,0,.008,.016):
    parts.append(receiver("Rib",(x+.010,-.0105,-.021),(.002,.002,.012),"Button",.0008))
join(parts, "Receiver")
block("ShoulderGuide", upper, (.025,.032,.067), "Case", .008)
block("FloorAnchor", lower, (.027,.043,.069), "Case", .006)

def strip(tongue, worn, clothing=None):
    sections = []
    # Two cubics meet at the sliding bar. The worn paths follow shoulder, waist and lap.
    for high, anchor in ((True,upper),(False,lower)):
        p1 = anchor.lerp(tongue,.28)
        p2 = anchor.lerp(tongue,.76)
        p1 += Vector((.008, .015 if high else .13, .096 if high else .11))*worn
        p2 += Vector((-.008, .054 if high else .031, .076))*worn
        for i in range(25):
            t=i/24
            v=1-t
            p=anchor*v**3 + p1*(3*v*v*t) + p2*(3*v*t*t) + tongue*t**3
            tangent=((p1-anchor)*v*v + (p2-p1)*(2*v*t) + (tongue-p2)*t*t).normalized()
            twist=worn if high else worn*max(0,(t-.86)/.14)
            across=Vector((twist,0,1-twist))
            across=(across-tangent*across.dot(tangent)).normalized()
            normal=tangent.cross(across).normalized()
            if clothing and not high and .04<t<.94:
                # Fit the whole width of the lap section to the driver's seated jeans.
                clearance=[]
                for offset in (-.023, 0, .023):
                    edge=p+across*offset
                    hit=clothing.ray_cast(blender((edge.x,.81,edge.z)),Vector((0,0,-1)),.5)[0]
                    if hit: clearance.append(hit.z+.012-edge.y)
                if clearance:
                    p.y+=max(0,*clearance)
            for side, thickness in ((-1,-1),(1,-1),(1,1),(-1,1)):
                sections.append(blender(p + across*.023*side + normal*.0008*thickness))
    return sections

faces=[]
for base in (0,100):
    for i in range(24):
        for j in range(4):
            a=base+4*i
            faces.append((a+j,a+(j+1)%4,a+4+(j+1)%4,a+4+j))
mesh=bpy.data.meshes.new("Woven strap")
mesh.from_pydata(strip(park,0),[],faces)
mesh.materials.append(material("Webbing"))
uv=mesh.uv_layers.new()
for face in mesh.polygons:
    for index in face.loop_indices:
        v=mesh.loops[index].vertex_index%100
        uv.data[index].uv=(float(v%4 in (1,2)), (v//4)/24*10)
strap=bpy.data.objects.new("Webbing",mesh)
bpy.context.collection.objects.link(strap)
strap.shape_key_add(name="Basis")
# Keep Clear's original outfit and UVs in the downward-looking passenger view.
bpy.ops.import_scene.fbx(filepath=str(models/"Clear.fbx"))
original=bpy.data.objects["char1"]
cloth=original.data.copy()
cloth.transform(original.matrix_world)
bm=bmesh.new()
bm.from_mesh(cloth)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z>1.388 or
                            v.co.z<.26 or abs(v.co.x)>.207], context="VERTS")
for v in bm.verts:
    x,depth,h=v.co
    if h>=.86:
        y=.533+(h-.86)
        z=-.047-depth - .20*(h-.86)
    elif h>=.46:
        t=(.86-h)/.40
        bend=min(1,t/.26)
        y=.533-.065*t-depth*bend
        z=-.047+.40*t-depth*(1-bend)
    else:
        y=.468-(.46-h)*.88-depth
        z=.353+(.46-h)*.35
    v.co=blender((-.38-x*.91,y,z))
bm.normal_update()
bm.to_mesh(cloth)
bm.free()
body=bpy.data.objects.new("SeatedClothes",cloth)
bpy.context.collection.objects.link(body)
clothing=BVHTree.FromPolygons([v.co for v in cloth.vertices],[p.vertices[:] for p in cloth.polygons])
body.shape_key_add(name="Basis")
reach=body.shape_key_add(name="ReachAcross",from_mix=False)
for vert in reach.data:
    # Turn the shoulders over the hips while the right hand reaches across the driver.
    x,y,z=vert.co
    w=max(0,min(1,(z-.64)/.38))
    vert.co+=blender((-.018*w,-.017*w,(.016+.25*(-x+.38))*w))
# From eye level the open neckline must stay behind the driver, under the seat back.
collar=body.shape_key_add(name="FirstPersonCollar",from_mix=False)
for vert in collar.data:
    t=max(0,min(1,(vert.co.z-.77)/.27))
    vert.co+=blender((.020*t,-.020*t,-.165*t*t))
# Keep the original head and upper sleeves in the seated driver's shadow.
head_mesh=original.data.copy()
head_mesh.transform(original.matrix_world)
bm=bmesh.new()
bm.from_mesh(head_mesh)
bmesh.ops.delete(bm,geom=[f for f in bm.faces if
    max(v.co.z for v in f.verts)<1.12 or max(abs(v.co.x) for v in f.verts)>.51 or
    (max(v.co.z for v in f.verts)<=1.388 and max(abs(v.co.x) for v in f.verts)<=.207)],context="FACES")
for v in bm.verts:
    x,depth,h=v.co
    d=max(0,abs(x)-.207)
    if d:
        t=min(1,d/.070)
        angle=math.radians(77)*t*t*(3-2*t)
        x=math.copysign(.207+d*math.cos(angle)+(h-1.32)*math.sin(angle),x)
        h=1.32+(h-1.32)*math.cos(angle)-d*math.sin(angle)
        depth-=d*.32
    height=.533+h-.86
    v.co=blender((-.38-x*.91,height,-.047-depth-.20*(h-.86)))
bm.normal_update()
bm.to_mesh(head_mesh)
bm.free()
face=bpy.data.objects.new("DriverHead",head_mesh)
bpy.context.collection.objects.link(face)
# Skin the neck so eyes, lips and textured facial features rotate as one surface.
arm=bpy.data.armatures.new("PortraitRig")
rig=bpy.data.objects.new("PortraitRig",arm)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig
rig.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
base=arm.edit_bones.new("CollarBase")
base.head=blender((-.38,.90,-.012))
base.tail=blender((-.38,1.05,-.012))
neck=arm.edit_bones.new("NeckTurn")
neck.head=base.tail
neck.tail=blender((-.38,1.24,-.012))
neck.parent=base
bpy.ops.object.mode_set(mode="OBJECT")
face.parent=rig
skin=face.modifiers.new("Neck", "ARMATURE")
skin.object=rig
base=face.vertex_groups.new(name="CollarBase")
neck=face.vertex_groups.new(name="NeckTurn")
for v in head_mesh.vertices:
    w=max(0,min(1,(v.co.z-1.062)/.040))
    w=w*w*(3-2*w)
    if w<1: base.add([v.index],1-w,"REPLACE")
    if w>0: neck.add([v.index],w,"REPLACE")
rig.select_set(False)
for name,pos,worn in (("Draw",draw,.58),("Aligned",aligned,1),("Latched",latched,1)):
    key=strap.shape_key_add(name=name,from_mix=False)
    for vert,co in zip(key.data,strip(pos,worn,clothing if worn==1 else None)):
        vert.co=co
# The tongue stays in its lock while the left hand takes up the lap section.
guide_index=11
worn=strip(latched,1,clothing)
guide=bpy.data.objects.new("LapGuide",None)
bpy.context.collection.objects.link(guide)
guide.location=sum(worn[100+4*guide_index:104+4*guide_index],Vector())/4
lift=blender((-.009,.027,.013))
raised=bpy.data.objects.new("LapGuideRaised",None)
bpy.context.collection.objects.link(raised)
raised.location=guide.location+lift
snug=strap.shape_key_add(name="TakeUpSlack",from_mix=False)
for i,vert in enumerate(snug.data):
    if i>=100:
        t=((i-100)//4)/24
        weight=math.sin(math.pi*t)**2/math.sin(math.pi*guide_index/24)**2
        vert.co+=lift*weight
for ob in list(bpy.context.selected_objects):
    if ob not in (body,rig,face):
        bpy.data.objects.remove(ob,do_unlink=True)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=str(models/"DriverSeatBelt.fbx"), use_selection=True,
                         object_types={"EMPTY","MESH","ARMATURE"}, axis_forward="-Z",axis_up="Y",
                         apply_scale_options="FBX_SCALE_ALL",bake_anim=False,add_leaf_bones=False)
