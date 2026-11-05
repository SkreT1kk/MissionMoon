"""Revise the open MM-07 Blender scene without regenerating the model."""
import bpy, math, json
from mathutils import Vector
from pathlib import Path

OUT=Path('C:/Users/matve/ProjectUnity/MissionMoon/Art/Ships')
scene=bpy.context.scene
root=bpy.data.objects['MM_07_SUPPLY_SAUCER']
ship=bpy.data.collections['MM-07 • Flight assembly']
stage=bpy.data.collections['Presentation • not part of game asset']

def srgb(rgb):return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb)
def mat(name,rgb,metal=0,rough=.35,emission=0,alpha=1):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,alpha);m.use_nodes=True
    nodes=m.node_tree.nodes;links=m.node_tree.links;bs=nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*srgb(rgb),1);bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
    if emission:bs.inputs['Emission Color'].default_value=(*srgb(rgb),1);bs.inputs['Emission Strength'].default_value=emission
    if alpha<1:
        trans=nodes.new('ShaderNodeBsdfTransparent');mix=nodes.new('ShaderNodeMixShader')
        mix.inputs[0].default_value=alpha;links.new(trans.outputs[0],mix.inputs[1]);links.new(bs.outputs[0],mix.inputs[2])
        links.new(mix.outputs[0],nodes.get('Material Output').inputs['Surface'])
    return m
blue=bpy.data.materials['MM • rescue vermilion'];blue.name='MM • cobalt blue enamel'
blue.diffuse_color=(.055,.32,.78,1);blue.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*srgb((.055,.32,.78)),1)
dark=bpy.data.materials['MM • graphite seals'];steel=bpy.data.materials['MM • brushed titanium']
ivory=bpy.data.materials['MM • warm suit ceramic']
bladeMats=[mat('Iris • satin titanium A',(.28,.40,.51),.62,.33),mat('Iris • satin titanium B',(.37,.49,.59),.58,.35)]
glow=mat('Iris • blue aperture light',(.10,.57,1),.15,.3,3)
rayMat=mat('Cargo • translucent blue light',(.08,.54,1),0,.25,4,.075)
rayFine=mat('Cargo • narrow light rays',(.34,.76,1),0,.25,4,.24)
flameOuter=mat('Thruster • blue flame veil',(.035,.30,1),0,.2,4,.55)
flameCore=mat('Thruster • ice blue flame core',(.25,.73,1),0,.2,6,.8)

# Keep old flaps as an archived assembly, excluded from both view and render.
archive=bpy.data.collections.new('Archive • replaced two-door mechanism');scene.collection.children.link(archive)
def archive_tree(obj):
    for child in list(obj.children):archive_tree(child)
    for coll in list(obj.users_collection):coll.objects.unlink(obj)
    archive.objects.link(obj)
for name in ['Left cargo hatch • hinge','Right cargo hatch • hinge']:
    obj=bpy.data.objects.get(name)
    if obj:archive_tree(obj)
archive.hide_render=True;archive.hide_viewport=True
for name in ['Deck serial','Deck role']:
    obj=bpy.data.objects.get(name)
    if obj:obj.hide_render=True;obj.hide_set(True);obj.data.body=''

# Compress the canopy around its existing mounting seal.
canopy=bpy.data.objects['06 • oversized blue canopy']
for vertex in canopy.data.vertices:vertex.co.z=1+(vertex.co.z-1)*.44
canopy.data.update();canopy.name='06 • flattened blue canopy'
bpy.data.objects['Canopy crown collar'].location.z=1+(2.15-1)*.44
beacon=bpy.data.objects['Telemetry beacon'];beacon.location.z=1+(2.32-1)*.44;beacon.scale.z*=.75

def objmesh(name,verts,faces,material,parent=root):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    obj=bpy.data.objects.new(name,data);ship.objects.link(obj);obj.parent=parent;data.materials.append(material)
    return obj
def empty(name,position,parent=root):
    obj=bpy.data.objects.new(name,None);ship.objects.link(obj);obj.parent=parent;obj.location=position;obj.empty_display_size=.12;return obj
def lathe(name,profile,material,parent=root,steps=96):
    verts=[(r*math.cos(i*math.tau/steps),r*math.sin(i*math.tau/steps),z) for r,z in profile for i in range(steps)]
    faces=[]
    for j in range(len(profile)-1):
        for i in range(steps):faces.append((j*steps+i,j*steps+(i+1)%steps,(j+1)*steps+(i+1)%steps,(j+1)*steps+i))
    o=objmesh(name,verts,faces,material,parent)
    for p in o.data.polygons:p.use_smooth=True
    return o
def torus(name,r,t,z,material):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=t,major_segments=96,minor_segments=12,location=(0,0,z))
    obj=bpy.context.object;obj.name=name
    for coll in list(obj.users_collection):coll.objects.unlink(obj)
    ship.objects.link(obj);obj.parent=root;obj.data.materials.append(material)
    for p in obj.data.polygons:p.use_smooth=True
    return obj

# A fixed annular housing masks the retracted rigid leaves, as in a lens iris.
lathe('Iris • cobalt actuator housing',[(1.48,-.68),(1.76,-.78),(1.80,-.90),(1.78,-1.06),(1.7,-1.12),(.95,-1.12),(.92,-1.07),(.92,-1.015),(1.68,-1.015),(1.70,-.84)],blue)
torus('Iris • lower titanium edge',1.72,.042,-1.105,steel)
torus('Iris • luminous opening rim',.94,.025,-1.105,glow)
torus('Iris • drive seam',1.56,.027,-1.123,dark)

leaves=[]
for i in range(8):
    a=i*math.tau/8
    pivot=empty('IRIS_%02d • eccentric pivot'%i,(1.08*math.cos(a),1.08*math.sin(a),-.965+i*.003))
    pivot.rotation_euler.z=a
    # Swept wedge: overlaps the neighbouring leaf in the sealed pose.
    points=[(-.065,0)]
    p0=Vector((-.065,0));p1=Vector((.08,-.22));p2=Vector((.20,-.63));p3=Vector((1.08*math.cos(math.radians(-55)),1.08*math.sin(math.radians(-55))))
    for k in range(1,13):
        t=k/12;u=1-t;p=u**3*p0+3*u*u*t*p1+3*u*t*t*p2+t**3*p3;points.append(tuple(p))
    for k in range(1,17):
        angle=math.radians(-55+55*k/16);points.append((1.08*math.cos(angle),1.08*math.sin(angle)))
    verts=[(x-1.08,y,0) for x,y in points]
    leaf=objmesh('IRIS_%02d • curved titanium leaf'%i,verts,[tuple(range(len(verts)))],bladeMats[i%2],pivot)
    solid=leaf.modifiers.new('Thin rigid leaf','SOLIDIFY');solid.thickness=.012
    bevel=leaf.modifiers.new('Soft leaf rim','BEVEL');bevel.width=.007;bevel.segments=2
    for frame,amount in [(1,0),(35,0),(60,1),(110,1),(140,0),(180,0)]:
        pivot.rotation_euler.z=a+math.radians(53)*amount;pivot.keyframe_insert(data_path='rotation_euler',frame=frame)
    pivot['Mechanism']='Rigid lens-iris leaf. Closed 1–35; fully open 60–110.'
    leaves.append(pivot)

# Soft cone and individual rays only appear when the aperture opens.
rays=empty('CARGO_LIGHT • follows iris opening',(0,0,-1.13))
lathe('Cargo • soft light envelope',[(.77,0),(1.25,-2.5)],rayMat,rays)
for i in range(7):
    a=i*math.tau/7;x,y=.66*math.cos(a),.66*math.sin(a)
    ray=empty('Cargo ray %02d'%i,(x,y,0),rays)
    ray.rotation_euler=(Vector((x*.45,y*.45,-2.5))).to_track_quat('Z','Y').to_euler()
    lathe('Cargo ray %02d • shaft'%i,[(0,0),(.012,0),(.03,2.5),(0,2.5)],rayFine,ray,24)
lightData=bpy.data.lights.new('Cargo • downlight','SPOT');lightData.color=(.12,.48,1);lightData.spot_size=math.radians(42);lightData.spot_blend=.8
light=bpy.data.objects.new('Cargo • blue spill',lightData);ship.objects.link(light);light.parent=root;light.location=(0,0,-1.16)
for frame,value in [(1,0),(35,0),(48,.35),(60,1),(110,1),(140,0),(180,0)]:
    rays.scale=(value,value,value);rays.keyframe_insert(data_path='scale',frame=frame)
    lightData.energy=180*value;lightData.keyframe_insert(data_path='energy',frame=frame)

# Short blue jet plumes, attached to all four nozzles.
for i in range(4):
    a=i*math.tau/4+math.pi/4;x,y=2.62*math.cos(a),2.62*math.sin(a)
    jet=empty('JET_%02d • short blue flame'%i,(x,y,-.765))
    lathe('Jet %02d • blue outer flame'%i,[(0,0),(.24,-.025),(.21,-.16),(.15,-.32),(.07,-.49),(0,-.64)],flameOuter,jet,48)
    lathe('Jet %02d • bright core'%i,[(0,-.015),(.15,-.035),(.12,-.16),(.055,-.32),(0,-.43)],flameCore,jet,48)
    for frame,factor in [(1,.92),(20,1.07),(40,.95),(60,1.1),(80,.94),(100,1.05),(120,.93),(140,1.07),(160,.96),(180,.92)]:
        jet.scale.z=factor;jet.keyframe_insert(data_path='scale',frame=frame)

# Keep a parcel in the cargo throat until the release point clears the iris.
parcel=bpy.data.objects.get('Supply parcel • drop demonstration')
if parcel:
    parcel.animation_data_clear()
    for frame,z in [(1,-.3),(60,-.3),(80,-2.42),(110,-2.82),(180,-2.82)]:
        parcel.location.z=z;parcel.keyframe_insert(data_path='location',frame=frame)
root['Cargo hatch']='Eight-leaf lens iris with blue release light. Closed 1–35 / open 60–110.'
scene.frame_set(80)
cam=scene.camera
def aim(pos,target,scale):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
aim((10,-14,6.3),(0,0,3.0),11.2)
scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v2_Hero.png')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer_v2.blend'))

def previews():
    bpy.ops.render.render(write_still=True)
    for obj in stage.objects:
        if obj.type=='MESH':obj.hide_render=True
    scene.frame_set(50)
    aim((6,-9,-5),(0,0,2.8),8.5)
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v2_Iris.png')
    bpy.ops.render.render(write_still=True)
    for obj in stage.objects:
        if obj.type=='MESH':obj.hide_render=False
    scene.frame_set(80);aim((10,-14,6.3),(0,0,3.0),11.2)
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v2_Hero.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer_v2.blend'))
    (OUT/'MM_07_v2_complete.json').write_text(json.dumps({'iris_leaves':len(leaves),'jets':4,'frame':80,'file':bpy.data.filepath}))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type in {'CONSOLE','VIEW_3D'}:
                area.type='VIEW_3D';area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.shading.type='MATERIAL';area.spaces.active.overlay.show_overlays=False
    return None
bpy.app.timers.register(previews,first_interval=2)
print('Saucer v2: blue trim, flattened canopy, eight-leaf iris, cargo rays and four blue jets.')
