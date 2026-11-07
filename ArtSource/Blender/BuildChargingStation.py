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
    material = bpy.data.materials.new('Charge_'+name)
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

# Broad, low base and four rubber feet; the pivot is at floor level.
box('Lower rubber plinth',(0,0,.105),(1.46,.82,.14),rubber,.045)
box('Molded base',(0,0,.205),(1.42,.79,.15),ivory,.045)
for x in (-.57,.57):
    for y in (-.27,.27):
        box('Rubber foot',(x,y,.045),(.24,.20,.09),rubber,.024)
for x in (-.635,.635):
    box('Orange base bumper',(x,-.03,.235),(.16,.79,.14),orange,.035)
box('Front lower strip',(0,-.401,.208),(.93,.018,.074),teal,.014)

# Rear power electronics, with an open front rather than fake intersecting batteries.
box('Power spine',(0,.216,.82),(1.30,.31,1.19),ivory,.065)
box('Dock rear lining',(0,.046,.674),(1.24,.038,.79),teal,.022)
box('Central divider',(0,-.002,.674),(.058,.12,.78),ivory,.016)
for x in (-.654,.654):
    box('Outer protection rail',(x,.007,.69),(.064,.18,.82),ivory,.025)

for label,x in (('A',-.34),('B',.34)):
    dock=empty('Dock_'+label,parent=root)
    docks.append(dock)
    box('Dock tray '+label,(x,-.139,.305),(.60,.54,.075),teal,.023,parent=dock)
    box('Recessed rubber seat '+label,(x,-.139,.345),(.55,.47,.026),rubber,.015,parent=dock)
    for offset in (-.295,.295):
        box('Guide rail '+label,(x+offset,-.075,.68),(.035,.24,.65),rubber,.011,parent=dock)
        box('Orange retention shoe '+label,(x+offset,-.12,.43),(.037,.20,.13),orange,.011,parent=dock)
    for pinx in (-.13,0,.13):
        cyl('Spring contact '+label,(x+pinx,-.09,.365),.023,.022,gold,parent=dock)
    box('Dock status lamp '+label,(x,-.409,.306),(.16,.013,.018),mint,.006,parent=dock)
    # Marker corresponds to the existing battery prefab's bottom-centre pivot.
    empty('BatteryDock_'+label,(x,-.152,.36),root)
    empty('BatteryApproach_'+label,(x,-.66,.48),root)

# The upper control module leans back slightly, like the existing handheld tablet.
console=empty('ControlModule',(0,-.022,1.36),root,rot=(-10,0,0))
box('Orange console back',(0,.015,.018),(1.39,.34,.50),orange,.065,parent=console)
box('Ivory console face',(0,-.138,.025),(1.34,.08,.46),ivory,.041,parent=console)
box('Display rubber bezel',(-.105,-.186,.025),(1.065,.035,.35),rubber,.022,parent=console)
box('Display inner rim',(-.105,-.207,.025),(.924,.015,.315),teal,.012,parent=console)
screen=box('DisplayGlass',(-.115,-.218,.025),(.834,.010,.281),glass,.009,parent=console)
screen.parent=console
for x in (-.615,.615):
    for z in (-.164,.196):
        cyl('Console captive screw',(x,-.185,z),.012,.009,alloy,parent=console,rot=(90,0,0),vertices=12)
box('Control rubber spine',(.515,-.19,.022),(.15,.04,.35),teal,.019,parent=console)
cyl('Power key socket',(.515,-.218,.084),.052,.016,rubber,parent=console,rot=(90,0,0))
cyl('Orange power key',(.515,-.231,.084),.037,.018,orange,parent=console,rot=(90,0,0))
box('Power key white mark',(.515,-.242,.084),(.005,.002,.025),creamprint,.001,parent=console)
for z in (-.013,-.065):
    box('Status LED',(.515,-.215,z),(.067,.012,.015),mint,.005,parent=console)
for z in (-.116,-.138):
    box('Speaker slit',(.515,-.215,z),(.063,.009,.007),rubber,.002,parent=console)

# Screen artwork is a removable placeholder for a future world-space Canvas.
demo=empty('ScreenDemo',parent=console)
text('Screen title','ЗАРЯДКА',(-.464,-.226,.073),.054,mint,parent=demo)
text('Screen subtitle','ПОДКЛЮЧИТЕ АККУМУЛЯТОР',(-.464,-.226,-.091),.019,creamprint,parent=demo)
for x in (-.394,-.124):
    z=-.025
    for dx in (-.082,.082): box('Battery icon side',(x+dx,-.227,z),(.008,.002,.068),mint,.001,parent=demo)
    for dz in (-.034,.034): box('Battery icon edge',(x,-.227,z+dz),(.164,.002,.008),mint,.001,parent=demo)
    box('Battery icon cap',(x+.09,-.227,z),(.012,.002,.025),mint,.001,parent=demo)
    for dx in (-.048,-.010,.028): box('Battery icon level',(x+dx,-.229,z),(.024,.002,.043),mint,.001,parent=demo)
text('Screen ports','2 ПОРТА',(.098,-.226,.006),.027,creamprint,parent=demo)
empty('ScreenCenter',(-.115,-.226,.025),console)
empty('ScreenRight',(.291,-.226,.025),console)
empty('ScreenTop',(-.115,-.226,.159),console)

# Rear hatch and isolated vents: no holes into the charging bays.
hatch=empty('ServiceHatch',(0,.383,.78),root)
box('Service gasket',(0,0,0),(.98,.028,.73),rubber,.03,parent=hatch)
box('Service door',(0,.025,0),(.923,.032,.674),ivory,.026,parent=hatch)
for x in (-.407,.407):
    for z in (-.274,.274): cyl('Rear captive fastener',(x,.046,z),.014,.010,alloy,parent=hatch,rot=(90,0,0),vertices=12)
for z in (-.17,-.10,-.03,.04): box('Cooling louvre',(0,.047,z),(.55,.014,.023),teal,.007,parent=hatch)
box('Rear caution plate',(0,.048,.21),(.33,.012,.061),orange,.009,parent=hatch)
for x in (-.10,-.03,.04,.11):box('Caution slash',(x,.057,.21),(.019,.003,.047),rubber,.002,parent=hatch,rot=(0,22,0))
for z in (.48,.57,.66):box('Side vent',(-.663,.22,z),(.012,.18,.021),teal,.006)
empty('PowerInput',(.666,.20,.93),root)
empty('InteractionPoint',(0,-.64,1.34),root)

# Use the same modular, unlabelled socket as the other equipment.
with bpy.data.libraries.load(str(ART/'PowerConnectors.blend'),link=False) as (available,loaded):
    loaded.objects=[name for name in available.objects if name=='MM_PowerSocket' or name.startswith('MM_PowerSocket__') or name in {'SocketConnect','SocketOutward'}]
for obj in loaded.objects:
    if obj is None:continue
    model.objects.link(obj)
    if obj.type=='MESH':
        for slot in obj.material_slots:
            target=bpy.data.materials.get(slot.material.name.replace('Cable_','Charge_'))
            if target:slot.material=target
socket_root=next(obj for obj in loaded.objects if obj and obj.name=='MM_PowerSocket')
socket_root.parent=root
socket_root.location=(.666,.20,.93)
socket_root.rotation_euler=(0,0,math.pi/2)

# Convert text/curves, then batch static pieces by material within each functional group.
for obj in list(model.objects):
    if obj.type in {'FONT','CURVE'}:
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        bpy.ops.object.convert(target='MESH')
groups={}
for obj in list(model.objects):
    if obj.type=='MESH' and obj.name!='DisplayGlass':
        groups.setdefault((obj.parent,obj.data.materials[0]),[]).append(obj)
for (parent,material),objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects: obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    if len(objects)>1:bpy.ops.object.join()
    bpy.context.object.name=parent.name+'__'+material.name

def point(obj,target):obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
floor_mat=mat('StudioFloor','BABEBA',.85)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.008))
floor=link(bpy.context.object,studio)
floor.name='Preview floor (not exported)'
floor.data.materials.append(floor_mat)
for name,pos,power,size,color in (
 ('Key',(-3,-4,5),520,4,(1,.90,.77)),('Fill',(3,-2,3),330,3,(.68,.84,1)),('Rim',(2,3,4),500,3,(1,.79,.54))):
    data=bpy.data.lights.new(name,'AREA')
    data.energy,data.size,data.color=power,size,color
    obj=bpy.data.objects.new(name,data)
    studio.objects.link(obj)
    obj.location=pos
    point(obj,(0,0,.8))
camera=bpy.data.objects.new('Preview camera',bpy.data.cameras.new('Preview camera'))
studio.objects.link(camera)
camera.location=(2.8,-4.5,2.8)
camera.data.type='ORTHO'
camera.data.ortho_scale=2.45
point(camera,(0,0,.82))
scene.camera=camera
scene.world=bpy.data.worlds.new('Soft studio')
scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.36,.41,.43,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.5
scene.render.engine='CYCLES'
scene.cycles.samples=40
scene.cycles.use_denoising=True
scene.render.resolution_x,scene.render.resolution_y=1200,1100
scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for obj in model.objects:obj.select_set(True)
bpy.context.view_layer.objects.active=root
scene.render.filepath=str(ART/'ChargingStation_Preview.png')
bpy.ops.wm.save_as_mainfile(filepath=str(ART/'ChargingStation.blend'))
bpy.ops.export_scene.fbx(filepath=str(OUT/'MM_ChargingStation.fbx'),use_selection=True,object_types={'MESH','EMPTY'},
 axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,
 add_leaf_bones=False,mesh_smooth_type='FACE',use_mesh_modifiers=True)
(OUT/'Materials.json').write_text(json.dumps([m for m in palette if m['name']!='Charge_StudioFloor'],indent=2),encoding='utf-8')
meshes=[obj for obj in model.objects if obj.type=='MESH']
report={'meshes':len(meshes),'triangles':sum(sum(len(p.vertices)-2 for p in obj.data.polygons) for obj in meshes),
 'markers':[obj.name for obj in model.objects if obj.type=='EMPTY'],'size_notes':'1.46m main body width; existing 0.54 x 0.74 x 0.40m batteries; two open docks; UI plane separate'}
(OUT/'ModelReport.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('MODEL_EXPORTED '+json.dumps(report),flush=True)
bpy.ops.render.render(write_still=True)
camera.location=(-2.7,4.3,2.6)
point(camera,(0,0,.8))
scene.render.filepath=str(ART/'ChargingStation_Rear.png')
bpy.ops.render.render(write_still=True)
print('PREVIEWS_COMPLETE',flush=True)
