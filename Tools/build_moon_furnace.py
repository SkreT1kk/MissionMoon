import bpy, math, json
from pathlib import Path
from mathutils import Vector

OUT=Path(r'C:/Users/matve/ProjectUnity/MissionMoon/Art/Equipment')
OUT.mkdir(parents=True,exist_ok=True)
scene=bpy.data.scenes.new('Mission Moon | Furnace and Dock')
bpy.context.window.scene=scene
def collection(name):
    result=bpy.data.collections.new(name)
    scene.collection.children.link(result)
    return result
furnace=collection('01 • Furnace')
dock=collection('02 • Charging dock')
demo=collection('03 • Ore and ingot samples')
studio=collection('04 • Studio')
def empty(name, group, pos=(0,0,0)):
    result=bpy.data.objects.new(name,None)
    group.objects.link(result)
    result.location=pos
    result.empty_display_size=.10
    return result
heater=empty('FURNACE_ROOT',furnace,(0,0,.205))
station=empty('DOCK_ROOT',dock)
heater['Design']='Portable ore furnace. Top feed hopper, hot chamber, front output tray.'
station['Design']='Static dock. Align the furnace feet to the four contact pads.'
def material(name,rgb,metal=0,rough=.4,glow=0):
    result=bpy.data.materials.new(name)
    result.diffuse_color=(*rgb,1)
    result.use_nodes=True
    shader=result.node_tree.nodes.get('Principled BSDF')
    linear=tuple(c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4 for c in rgb)
    shader.inputs['Base Color'].default_value=(*linear,1)
    shader.inputs['Metallic'].default_value=metal
    shader.inputs['Roughness'].default_value=rough
    if glow:
        shader.inputs['Emission Color'].default_value=(*linear,1)
        shader.inputs['Emission Strength'].default_value=glow
    return result
ivory=material('Moon • ceramic ivory',(.89,.86,.76),.1,.31)
blue=material('Moon • cobalt enamel',(.08,.34,.73),.30,.27)
dark=material('Moon • graphite',(.075,.105,.14),.18,.42)
steel=material('Moon • titanium',(.48,.55,.61),.65,.31)
copper=material('Moon • copper contacts',(.89,.59,.25),.58,.30)
cyan=material('Moon • dock status',(.23,.86,1),.16,.28,2.7)
amber=material('Moon • furnace coils',(1,.36,.055),.04,.25,4)
hot=material('Moon • heated refractory',(.75,.23,.07),.1,.5,.8)
rubber=material('Moon • rubber feet',(.12,.14,.16),0,.67)
ore=material('Sample • lunar ore',(.26,.29,.36),.24,.58)
def finish(obj,name,mat,group,parent):
    obj.name=name
    for old in list(obj.users_collection):
        old.objects.unlink(obj)
    group.objects.link(obj)
    obj.parent=parent
    obj.data.materials.append(mat)
    return obj
def bevel(obj,width):
    if width:
        mod=obj.modifiers.new('Soft edges','BEVEL')
        mod.width=width
        mod.segments=3
        obj.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
    return obj
def box(name,pos,dimensions,mat,width=.025,group=furnace,parent=heater):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos)
    obj=bpy.context.object
    obj.dimensions=dimensions
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return bevel(finish(obj,name,mat,group,parent),width)
def rounded(w,d,r,segments=8):
    result=[]
    for cx,cy,a in [(w/2-r,d/2-r,0),(-w/2+r,d/2-r,90),(-w/2+r,-d/2+r,180),(w/2-r,-d/2+r,270)]:
        for i in range(segments+1):
            angle=math.radians(a+i*90/segments)
            result.append((cx+r*math.cos(angle),cy+r*math.sin(angle)))
    return result
def ring(name,profiles,mats,group=furnace,parent=heater,front=False,center=0):
    verts=[]
    for w,d,r,height in profiles:
        for x,y in rounded(w,d,r):
            verts.append((x,height,y+center) if front else (x,y,height))
    count=len(verts)//len(profiles)
    faces=[]
    for j in range(len(profiles)):
        for i in range(count):
            k=(i+1)%count
            n=(j+1)%len(profiles)
            faces.append((j*count+i,j*count+k,n*count+k,n*count+i))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    group.objects.link(obj)
    obj.parent=parent
    for mat in mats:
        mesh.materials.append(mat)
    for polygon in mesh.polygons:
        polygon.material_index=min(polygon.index//count,len(mats)-1)
        polygon.use_smooth=True
    return obj
def pipe(name,points,radius,mat,group=furnace,parent=heater):
    data=bpy.data.curves.new(name,'CURVE')
    data.dimensions='3D'
    data.bevel_depth=radius
    data.bevel_resolution=3
    spline=data.splines.new('POLY')
    spline.points.add(len(points)-1)
    for control,point in zip(spline.points,points):
        control.co=(*point,1)
    obj=bpy.data.objects.new(name,data)
    group.objects.link(obj)
    obj.parent=parent
    data.materials.append(mat)
    return obj

# Exterior shell leaves the feed and output channels open.
box('Rear ceramic casing',(0,.30,.66),(1.07,.32,.91),ivory,.092)
for side in [-1,1]:
    box('Ceramic side cheek',(side*.445,-.10,.64),(.22,.73,.88),ivory,.083)
    box('Cobalt heat-sink panel',(side*.553,.04,.70),(.063,.56,.54),blue,.030)
    for j in range(5):
        box('Cooling fin',(side*.591,.04,.53+j*.078),(.044,.43,.033),dark,.014)
    pipe('Delivery carry handle',[(side*.52,.27,.98),(side*.61,.26,1.04),(side*.65,.19,1.075),
        (side*.65,-.15,1.075),(side*.61,-.23,1.04),(side*.52,-.24,.98)],.028,steel)
box('Blue lower bumper',(0,.01,.17),(1.15,.95,.20),blue,.072)
box('Control brow',(0,-.375,1.008),(1.05,.18,.145),dark,.052)
box('Control glass',(-.22,-.474,1.01),(.43,.024,.092),blue,.020)
for i in range(4):
    box('Heat indicator',(-.35+i*.085,-.489,1.01),(.054,.012,.022+i*.011),cyan if i<3 else amber,.005)
box('Status lamp',(.343,-.474,1.013),(.105,.026,.047),cyan,.017)

# A hollow tapered chute and a thick, colored entry rim.
ring('HOPPER • open ore funnel',[(1.13,.97,.15,1.46),(.945,.785,.11,1.46),
    (.36,.31,.064,1.085),(.50,.44,.09,1.085)],[blue,dark,steel,ivory])
lip=[(x,y,1.465) for x,y in rounded(1.06,.90,.133)]
pipe('Hopper rim gasket',lip+[lip[0]],.014,steel)
empty('ORE_INPUT',furnace).parent=heater
bpy.data.objects['ORE_INPUT'].location.z=1.32
# Warm chamber sits behind the front frame.
ring('Hot chamber frame',[(.826,.465,.110,-.505),(.69,.333,.078,-.516),
    (.66,.315,.070,-.462),(.805,.445,.108,-.455)],[blue,dark,dark,steel],front=True,center=.739)
box('Dark refractory back',(0,-.315,.739),(.70,.045,.364),dark,.034)
for z in [.632,.737,.843]:
    pipe('Orange heating element',[(-.285,-.350,z),(-.245,-.367,z),(.245,-.367,z),(.285,-.350,z)],.017,amber)
for x in [-.238,0,.238]:
    box('Refractory ribs',(x,-.363,.738),(.027,.040,.32),hot,.007)
for x in [-.39,.39]:
    for z in [.555,.918]:
        box('Chamber frame fastener',(x,-.517,z),(.041,.026,.041),steel,.010)
# Pickup area is an open tray, with a lip and a locator for the game.
box('Output chute back',(0,-.265,.405),(.60,.13,.235),dark,.037)
box('Chute threshold',(0,-.445,.535),(.72,.19,.067),steel,.018)
box('INGOT TRAY • floor',(0,-.476,.266),(.68,.36,.062),dark,.027)
for x in [-.319,.319]:
    box('Output tray side',(x,-.486,.318),(.05,.337,.124),blue,.018)
box('Output tray front lip',(0,-.644,.294),(.67,.044,.082),blue,.013)
pickup=empty('INGOT_OUTPUT',furnace)
pickup.parent=heater
pickup.location=(0,-.53,.31)
for x in [-.427,.427]:
    for y in [-.303,.303]:
        box('Furnace rubber landing foot',(x,y,.054),(.16,.16,.108),rubber,.035)
        box('Furnace underside contact',(x,y,.015),(.088,.083,.031),copper,.012)

# Separate static docking station with a matching four-contact pattern.
def base(name,pos,size,mat,r=.025):
    return box(name,pos,size,mat,r,dock,station)
base('Dock • graphite skid',(0,0,.057),(1.69,1.47,.114),dark,.054)
base('Dock • cobalt edge',(0,0,.118),(1.76,1.54,.102),blue,.050)
base('Dock • ceramic deck',(0,0,.165),(1.66,1.44,.065),ivory,.028)
base('Central locating bed',(0,0,.199),(1.09,.924,.026),dark,.013)
for x in [-.427,.427]:
    for y in [-.303,.303]:
        base('Recessed contact cup',(x,y,.212),(.193,.175,.027),steel,.012)
        for dx in [-.034,.034]:
            base('Copper contact blade',(x+dx,y,.226),(.047,.097,.026),copper,.008)
for side in [-1,1]:
    base('Dock side rail',(side*.665,.0,.244),(.13,1.03,.124),blue,.035)
    base('Dock guide light',(side*.672,-.078,.307),(.045,.72,.018),cyan,.008)
    for y in [-.55,.55]:
        base('Replaceable corner bumper',(side*.72,y,.19),(.225,.198,.102),rubber,.045)
base('Rear contact tower',(0,.597,.313),(.49,.226,.316),blue,.067)
base('Tower contact panel',(0,.474,.329),(.332,.053,.16),dark,.025)
for x in [-.084,.084]:
    base('Tower copper terminal',(x,.440,.331),(.092,.027,.069),copper,.017)
base('Dock ready status',(0,-.712,.198),(.26,.038,.026),cyan,.010)
socket=empty('FURNACE_DOCK_ORIGIN',dock)
socket.parent=station
socket.location.z=.205

# Example materials are independent props, not part of either module.
for i,(x,y,z,s) in enumerate([(-.24,.13,1.49,.119),(.12,.10,1.54,.104),(.24,-.09,1.485,.071)]):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=s,location=(x,y,z))
    stone=finish(bpy.context.object,'Ore sample %d'%i,ore,demo,heater)
    stone.scale=(1,.84,.78)
    stone.rotation_euler=(.2+i*.4,.32,i*.86)
sample=box('Finished ingot sample',(0,-.532,.346),(.315,.154,.087),copper,.024,demo,heater)
sample.rotation_euler.z=-.13

# Studio presentation.
ground=material('Studio slate',(.19,.235,.31),0,.72)
box('Studio floor',(0,0,-.047),(200,200,.08),ground,0,studio,None)
def light(name,pos,target,power,size,color):
    data=bpy.data.lights.new(name,'AREA')
    data.energy=power
    data.shape='DISK'
    data.size=size
    data.color=color
    obj=bpy.data.objects.new(name,data)
    studio.objects.link(obj)
    obj.location=pos
    obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
light('Soft warm key',(1,-4,5),(0,0,.8),450,3,(1,.89,.74))
light('Blue fill',(-4,-1,3),(0,0,.7),320,3,(.57,.78,1))
light('Cool rim',(2,3,4),(0,0,.8),540,2,(.68,.84,1))
light('Chamber spill',(0,-.57,.94),(0,-.8,.52),12,.24,(1,.27,.04))
world=bpy.data.worlds.new('Moon workshop')
world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.06,.085,.125,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.35
scene.world=world
camera=bpy.data.objects.new('Product camera',bpy.data.cameras.new('Product camera'))
studio.objects.link(camera)
scene.camera=camera
camera.data.type='ORTHO'
def aim(pos,target,scale):
    camera.location=pos
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale=scale
aim((3.3,-5,3.45),(0,-.04,.81),2.92)
scene.render.engine='CYCLES'
scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.render.resolution_x=1250
scene.render.resolution_y=1100
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
scene.render.filepath=str(OUT/'MM_Furnace_Docked.png')
bpy.ops.object.select_all(action='DESELECT')
heater.select_set(True)
bpy.context.view_layer.objects.active=heater
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_Furnace_and_Dock.blend'))

def previews():
    bpy.ops.render.render(write_still=True)
    furnace.hide_render=True
    demo.hide_render=True
    aim((2.8,-3.7,3.1),(0,0,.21),2.58)
    scene.render.filepath=str(OUT/'MM_Furnace_Dock.png')
    bpy.ops.render.render(write_still=True)
    furnace.hide_render=False
    demo.hide_render=False
    aim((3.3,-5,3.45),(0,-.04,.81),2.92)
    scene.render.filepath=str(OUT/'MM_Furnace_Docked.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_Furnace_and_Dock.blend'))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type in {'VIEW_3D','CONSOLE'}:
                area.type='VIEW_3D'
                area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.shading.type='MATERIAL'
                area.spaces.active.overlay.show_overlays=False
    return None
bpy.app.timers.register(previews,first_interval=1)
print('Furnace and separate charging dock created.')
