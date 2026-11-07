import bpy, math, json
from pathlib import Path
from mathutils import Vector

PROJECT = Path(__file__).resolve().parents[2]
ART = PROJECT / 'ArtSource/Blender'
OUT = PROJECT / 'Assets/MissionMoon/Models/ChargingStation'
ART.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
model = bpy.data.collections.new('01 | Charging station')
studio = bpy.data.collections.new('02 | Preview studio (not exported)')
scene.collection.children.link(model)
scene.collection.children.link(studio)

def link(obj, collection=model):
    for old in tuple(obj.users_collection): old.objects.unlink(obj)
    collection.objects.link(obj)
    return obj

def empty(name, pos=(0,0,0), parent=None, rot=(0,0,0)):
    obj = bpy.data.objects.new(name, None)
    model.objects.link(obj)
    obj.parent = parent
    obj.location = pos
    obj.rotation_euler = tuple(math.radians(v) for v in rot)
    obj.empty_display_size = .045
    return obj

def lin(v): return v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4
palette = []
def mat(name, hexvalue, rough=.58, metal=0, glow=0):
    rgb = tuple(int(hexvalue[i:i+2],16)/255 for i in (0,2,4))
    rgba = tuple(lin(v) for v in rgb)+(1,)
    material = bpy.data.materials.new('Cable_'+name)
    material.diffuse_color = rgba
    material.use_nodes = True
    bsdf = material.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = rgba
    bsdf.inputs['Roughness'].default_value = rough
    bsdf.inputs['Metallic'].default_value = metal
    bsdf.inputs['Emission Color'].default_value = rgba
    bsdf.inputs['Emission Strength'].default_value = glow
    palette.append(dict(name=material.name, color=list(rgb)+[1], roughness=rough, metallic=metal, emission=glow))
    return material

ivory = mat('Ivory','E6DDC8')
orange = mat('Orange','ED963F',.5)
teal = mat('Teal','315860')
rubber = mat('Graphite','202E35',.78)
alloy = mat('Alloy','A4B5B8',.4,.38)
gold = mat('Contacts','E4B66B',.36,.4)
glass = mat('Screen','102A32',.35,0,.12)
mint = mat('Signal','8CE8CC',.4,0,1.2)
creamprint = mat('Label','F3E8D0',.7)
root = empty('MM_ChargingStation')
body = empty('Body', parent=root)
docks = []

def finish(obj, name, material, parent, bevel):
    obj = link(obj)
    obj.name = name
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(material)
    if bevel:
        mod=obj.modifiers.new('Soft molded edges','BEVEL')
        mod.width=bevel
        mod.segments=3
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for poly in obj.data.polygons: poly.use_smooth=True
    mod=obj.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
    mod.keep_sharp=True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.parent=parent
    return obj

def box(name, pos, dims, material, bevel=.012, parent=body, rot=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0,0,0))
    obj=bpy.context.object
    obj.dimensions=dims
    finish(obj,name,material,parent,bevel)
    obj.location=pos
    obj.rotation_euler=tuple(math.radians(v) for v in rot)
    return obj

def cyl(name,pos,radius,depth,material,parent=body,rot=(0,0,0),vertices=24):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth)
    obj=finish(bpy.context.object,name,material,parent,min(.007,depth*.18))
    obj.location=pos
    obj.rotation_euler=tuple(math.radians(v) for v in rot)
    return obj

font=bpy.data.fonts.load(r'C:\Windows\Fonts\bahnschrift.ttf')
def text(name,value,pos,size,material,parent=body,align='LEFT'):
    curve=bpy.data.curves.new(name,'FONT')
    curve.body=value
    curve.font=font
    curve.size=size
    curve.align_x=align
    curve.extrude=.0004
    curve.resolution_u=5
    obj=bpy.data.objects.new(name,curve)
    model.objects.link(obj)
    obj.parent=parent
    obj.location=pos
    obj.rotation_euler=(math.pi/2,0,0)
    obj.data.materials.append(material)
    return obj

def cable(name,points,material,radius=.016):
    curve=bpy.data.curves.new(name,'CURVE')
    curve.dimensions='3D'
    curve.resolution_u=16
    curve.bevel_depth=radius
    curve.bevel_resolution=3
    spline=curve.splines.new('BEZIER')
    spline.bezier_points.add(len(points)-1)
    for p,co in zip(spline.bezier_points,points):
        p.co=co
        p.handle_left_type=p.handle_right_type='AUTO'
    obj=bpy.data.objects.new(name,curve)
    model.objects.link(obj)
    obj.parent=body
    obj.data.materials.append(material)
    return obj

# Appended to the shared Blender geometry/material helpers; generated output is self-contained.
import bmesh
OUT=PROJECT/'Assets/MissionMoon/Models/PowerConnectors'
OUT.mkdir(parents=True,exist_ok=True)
bpy.data.objects.remove(body,do_unlink=True)
bpy.data.objects.remove(root,do_unlink=True)
model.name='01 | Power connectors'
slate=mat('Slate','64717E',.78)
current=None
def B(name,pos,dims,material,bevel=.004,parent=None,rot=(0,0,0)):
    return box(name,pos,dims,material,bevel,parent=parent or current,rot=rot)
def C(name,pos,radius,depth,material,parent=None,rot=(90,0,0),vertices=24):
    return cyl(name,pos,radius,depth,material,parent=parent or current,rot=rot,vertices=vertices)

def ring(name,y,outer,inner,depth,material,parent=None):
    verts=[]
    count=24
    for radius,dy in ((outer,-depth/2),(outer,depth/2),(inner,-depth/2),(inner,depth/2)):
        verts.extend((radius*math.cos(i*math.tau/count),y+dy,radius*math.sin(i*math.tau/count)) for i in range(count))
    faces=[]
    for i in range(count):
        j=(i+1)%count
        faces.extend(((i,j,count+j,count+i),(2*count+i,3*count+i,3*count+j,2*count+j),
                      (i,2*count+i,2*count+j,j),(count+i,count+j,3*count+j,3*count+i)))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
    obj=bpy.data.objects.new(name,mesh);model.objects.link(obj)
    bpy.context.view_layer.objects.active=obj;obj.select_set(True)
    finish(obj,name,material,parent or current,.0018)
    return obj

def relief(parent,offset=0):
    ring('Relief mounting collar',offset,.034,.016,.025,teal,parent)
    ring('Flexible cable sleeve',offset+.056,.020,.016,.10,slate,parent)
    for i in range(7):
        radius=.029-i*.00145
        ring('Flexible rubber rib',offset+.018+i*.012,radius,.016,.0065,slate,parent)
    ring('Cable exit seal',offset+.106,.020,.0155,.017,rubber,parent)

plug=empty('MM_PowerPlug');current=plug
C('Rounded grip barrel',(0,.012,0),.046,.106,slate,vertices=16)
for angle in (0,90,180,270):
    a=math.radians(angle)
    B('Grip flat',(math.sin(a)*.043,.012,math.cos(a)*.043),(.021,.066,.009),rubber,rot=(0,angle,0))
C('Orange locking collar',(0,-.049,0),.059,.025,orange)
ring('Collar rim',-.063,.060,.045,.006,teal)
C('Insulated plug nose',(0,-.079,0),.047,.030,rubber)
for x,z in ((-.021,.013),(.021,.013),(0,-.024)):
    C('Protected contact pin',(x,-.108,z),.0068,.030,gold,vertices=16)
B('Polarization key',(0,-.080,.046),(.014,.026,.012),orange,.003)
relief(plug,.079)
empty('PlugMatingPoint',(0,-.107,0),plug)
empty('CableExit',(0,.191,0),plug)
empty('CableDirection',(0,.241,0),plug)

socket=empty('MM_PowerSocket');current=socket
B('Equipment mounting plate',(0,0,0),(.19,.025,.18),ivory,.014)
B('Plate rubber gasket',(0,-.014,0),(.174,.009,.163),rubber,.011)
ring('Receiver housing',-.036,.077,.051,.043,teal)
ring('Receiver orange locking rim',-.059,.075,.052,.007,orange)
C('Recessed contact well',(0,-.016,0),.050,.005,rubber)
for x,z in ((-.021,.013),(.021,.013),(0,-.024)):
    collar=ring('Contact female ferrule',-.020,.011,.007,.004,gold)
    collar.location.x=x;collar.location.z=z
for x in (-.073,.073):
    for z in (-.063,.063):C('Captive mounting screw',(x,-.020,z),.0065,.007,alloy,vertices=12)
for x in (-.075,.075):B('Latch ear',(x,-.034,0),(.014,.025,.030),rubber,.004)
B('Socket status lamp',(0,-.022,.076),(.029,.007,.007),mint,.002)
empty('SocketConnect',(0,-.025,0),socket)
empty('SocketOutward',(0,-.125,0),socket)

strain=empty('MM_CableStrainRelief');current=strain
relief(strain)
empty('CableExit',(0,.113,0),strain)

# Batch pieces without losing the separate mechanical roots or the connection markers.
groups={}
for obj in list(model.objects):
    if obj.type=='MESH':groups.setdefault((obj.parent,obj.data.materials[0]),[]).append(obj)
for (parent,material),objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    if len(objects)>1:bpy.ops.object.join()
    bpy.context.object.name=parent.name+'__'+material.name

for item in (plug,socket,strain):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in [item,*item.children_recursive]:obj.select_set(True)
    bpy.context.view_layer.objects.active=item
    bpy.ops.export_scene.fbx(filepath=str(OUT/(item.name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},
        axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,
        add_leaf_bones=False,mesh_smooth_type='FACE',use_mesh_modifiers=True)

used={material.name for obj in model.objects if obj.type=='MESH' for material in obj.data.materials}
(OUT/'Materials.json').write_text(json.dumps([entry for entry in palette if entry['name'] in used],indent=2),encoding='utf-8')
# An assembled example demonstrates the slate-grey cable; it is excluded from all FBXs.
socket.location=(-.22,.07,.105)
plug.location=(.055,-.10,.075)
plug.rotation_euler.z=math.radians(-20)
strain.location=(.27,.095,.045)
strain.rotation_euler.z=math.radians(-35)
bpy.context.view_layer.update()
start=plug.matrix_world@Vector((0,.191,0))
curve=bpy.data.curves.new('Preview cable only','CURVE');curve.dimensions='3D';curve.bevel_depth=.015;curve.bevel_resolution=3;curve.resolution_u=16;curve.use_fill_caps=True
spline=curve.splines.new('BEZIER');coords=[start,start+Vector((.025,.065,-.01)),Vector((.21,.23,.018)),Vector((.37,.18,.018)),Vector((.40,.02,.018))]
spline.bezier_points.add(len(coords)-1)
for p,co in zip(spline.bezier_points,coords):p.co=co;p.handle_left_type=p.handle_right_type='AUTO'
wire=bpy.data.objects.new('Preview cable (generated in Unity later)',curve);studio.objects.link(wire);wire.data.materials.append(slate)
floor_mat=mat('StudioFloor','B8BDBB',.85)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.004));floor=link(bpy.context.object,studio);floor.data.materials.append(floor_mat)
def point(obj,target):obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
for name,pos,power,size,color in (('Key',(-1,-1.5,2),100,1.5,(1,.90,.78)),('Fill',(1,-.5,1),60,1,(.70,.84,1)),('Rim',(0,1,1.5),90,1,(1,.8,.6))):
    data=bpy.data.lights.new(name,'AREA');data.energy,data.size,data.color=power,size,color;obj=bpy.data.objects.new(name,data);studio.objects.link(obj);obj.location=pos;point(obj,(0,0,.08))
camera=bpy.data.objects.new('Preview camera',bpy.data.cameras.new('Preview camera'));studio.objects.link(camera)
camera.location=(.62,-.95,.68);camera.data.type='ORTHO';camera.data.ortho_scale=.89;point(camera,(.04,.04,.075));scene.camera=camera
scene.world=bpy.data.worlds.new('Soft studio');scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.4,.44,.46,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.5
scene.render.engine='CYCLES';scene.cycles.samples=40;scene.cycles.use_denoising=True;scene.render.resolution_x,scene.render.resolution_y=1200,950;scene.render.resolution_percentage=100;scene.view_settings.view_transform='AgX'
scene.render.filepath=str(ART/'PowerConnectors_Preview.png')
bpy.ops.object.select_all(action='DESELECT')
for obj in model.objects:obj.select_set(True)
bpy.context.view_layer.objects.active=plug
bpy.ops.wm.save_as_mainfile(filepath=str(ART/'PowerConnectors.blend'))
bpy.ops.render.render(write_still=True)
print('CONNECTORS_DONE',flush=True)
