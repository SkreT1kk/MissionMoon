"""Mission Moon / MM-07 parcel saucer. Run in Blender, preserves existing scenes."""
import bpy, math, random, json
from pathlib import Path
from mathutils import Vector, Quaternion

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Art' / 'Ships'
OUT.mkdir(parents=True, exist_ok=True)
scene = bpy.data.scenes.new('MM-07 | Supply Saucer')
bpy.context.window.scene = scene
ship = bpy.data.collections.new('MM-07 • Flight assembly')
stage = bpy.data.collections.new('Presentation • not part of game asset')
scene.collection.children.link(ship); scene.collection.children.link(stage)
bpy.ops.object.empty_add(type='PLAIN_AXES')
root = bpy.context.object; root.name = 'MM_07_SUPPLY_SAUCER'
for c in list(root.users_collection): c.objects.unlink(root)
ship.objects.link(root)
root.location.z = 3.6
root['Role'] = 'Hovering supply delivery craft. No landing gear.'
root['Cargo hatch'] = 'Frames 1–35 closed / 60–110 open / 140 closed'

def material(name, rgb, metal=0, rough=.4, glow=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,1);m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    linear=tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb)
    bs.inputs['Base Color'].default_value=(*linear,1)
    bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
    if glow:
        bs.inputs['Emission Color'].default_value=(*linear,1);bs.inputs['Emission Strength'].default_value=glow
    return m
ivory=material('MM • warm suit ceramic',(.86,.82,.69),.15,.32)
cream=material('MM • alternate enamel',(.76,.74,.64),.17,.38)
red=material('MM • rescue vermilion',(.83,.16,.065),.25,.3)
dark=material('MM • graphite seals',(.055,.085,.10),.28,.42)
steel=material('MM • brushed titanium',(.38,.45,.46),.7,.3)
visor=material('MM • deep blue visor',(.065,.23,.31),.55,.17)
cyan=material('MM • ion cyan',(.22,.84,.94),.3,.24,3)
amber=material('MM • cargo amber', (1,.52,.09),.1,.3,2)
crateMat=material('MM • delivery orange',(.93,.34,.075),.05,.45)
white=material('MM • stencil cream',(.96,.92,.80),0,.55)

def finish(o,name,mat,parent=root,collection=ship):
    o.name=name
    for c in list(o.users_collection): c.objects.unlink(o)
    collection.objects.link(o)
    if mat and hasattr(o.data,'materials'): o.data.materials.append(mat)
    if o.type=='MESH':
        for p in o.data.polygons:p.use_smooth=True
    o.parent=parent
    return o

def mesh(name,verts,faces,mat,parent=root):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    obj=bpy.data.objects.new(name,data);ship.objects.link(obj);obj.parent=parent
    obj.data.materials.append(mat)
    for p in data.polygons:p.use_smooth=True
    return obj

def lathe(name,profile,mat,start=0,end=math.tau,steps=96):
    verts=[];faces=[]
    for r,z in profile:
        for i in range(steps+1):
            a=start+(end-start)*i/steps;verts.append((r*math.cos(a),r*math.sin(a),z))
    for j in range(len(profile)-1):
        for i in range(steps):
            n=j*(steps+1)+i;faces.append((n,n+1,n+steps+2,n+steps+1))
    if name.startswith(('Upper enamel', 'Lower enamel')):
        faces=[tuple(reversed(f)) for f in faces]
    return mesh(name,verts,faces,mat)

def torus(name,r,t,z,mat,xy=(0,0),parent=root):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=t,major_segments=80,minor_segments=12,location=(*xy,z))
    return finish(bpy.context.object,name,mat,parent)

def uv(name,pos,scale,mat,parent=root):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40,ring_count=24,location=pos)
    o=finish(bpy.context.object,name,mat,parent);o.scale=scale
    return o

def box(name,pos,size,mat,bevel=.06,parent=root):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos)
    o=finish(bpy.context.object,name,mat,parent);o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        m=o.modifiers.new('Soft manufactured corners','BEVEL');m.width=bevel;m.segments=3
        n=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
    return o

def cyl(name,pos,r,depth,mat,parent=root):
    bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=r,depth=depth,location=pos)
    o=finish(bpy.context.object,name,mat,parent)
    m=o.modifiers.new('Rounded lip','BEVEL');m.width=.045;m.segments=3
    o.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
    return o

def tube(name,points,thick,mat,parent=root):
    data=bpy.data.curves.new(name,'CURVE');data.dimensions='3D';data.bevel_depth=thick;data.bevel_resolution=3
    sp=data.splines.new('POLY');sp.points.add(len(points)-1)
    for p,v in zip(sp.points,points):p.co=(*v,1)
    o=bpy.data.objects.new(name,data);ship.objects.link(o);o.parent=parent;o.data.materials.append(mat);return o

def text(name,body,pos,size,mat,rotation=(0,0,0),parent=root):
    data=bpy.data.curves.new(name,'FONT');data.body=body;data.align_x='CENTER';data.align_y='CENTER'
    data.size=size;data.extrude=.001;data.bevel_depth=.0005
    o=bpy.data.objects.new(name,data);ship.objects.link(o);o.location=pos;o.rotation_euler=rotation;o.parent=parent;data.materials.append(mat)
    return o

# Ceramic plates sit over a continuous sealed inner hull; no razor-sharp disc edges.
lathe('01 • graphite pressure hull',[(1.15,-.74),(1.7,-.6),(2.65,-.34),(3.26,-.13),(3.5,.04),(3.48,.2),(3.12,.39),(2.5,.69),(1.65,.96)],dark)
for i in range(12):
    a=i*math.tau/12+.008;b=(i+1)*math.tau/12-.008
    lathe('Upper enamel petal %02d'%i,[(1.49,.95),(1.95,.92),(2.55,.72),(3.14,.42),(3.43,.25),(3.49,.15)],ivory if i%3 else cream,a,b,12)
    lathe('Lower enamel petal %02d'%i,[(3.44,-.02),(3.2,-.17),(2.7,-.38),(1.7,-.64),(1.17,-.79)],ivory if i%3 else cream,a,b,12)
torus('02 • rounded perimeter bumper',3.44,.125,.08,red)
torus('03 • cyan navigation seam',3.48,.027,.24,cyan)
torus('04 • canopy rubber seal',1.47,.115,.96,dark)
torus('05 • canopy titanium seat',1.5,.047,1.03,steel)
lathe('06 • oversized blue canopy',[(1.46,1),(1.44,1.19),(1.35,1.49),(1.15,1.79),(.82,2.02),(.4,2.17),(0,2.22)],visor)
torus('Canopy crown collar',.27,.055,2.15,red)
uv('Telemetry beacon',(0,0,2.32),(.12,.12,.16),amber)

# Bold shoulder stripes and deck fasteners, restrained enough for the game style.
for i in range(12):
    a=(i+.5)*math.tau/12
    uv('Deck bolt %02d'%i,(2.84*math.cos(a),2.84*math.sin(a),.57),(.075,.075,.04),steel)
for a in [0,math.pi]:
    for j in range(3):
        r=2.1+j*.21
        plate=box('Red deck identification stripe',(r*math.cos(a),r*math.sin(a),.9-j*.08),(.14,.62,.035),red,.025)
        plate.rotation_euler.z=a
text('Deck serial','MM-07',(0,-2.36,.84),.38,dark,(math.radians(20),0,0))

# Four independent hover nacelles with recessed luminous nozzles; never landing feet.
for i in range(4):
    a=math.tau*i/4+math.pi/4;x,y=2.62*math.cos(a),2.62*math.sin(a)
    uv('Hover nacelle %d • red fairing'%i,(x,y,-.32),(.60,.60,.42),red)
    cyl('Hover nacelle %d • graphite nozzle'%i,(x,y,-.59),.40,.23,dark)
    torus('Hover nacelle %d • nozzle lip'%i,.36,.065,-.71,steel,(x,y))
    cyl('Hover nacelle %d • ion core'%i,(x,y,-.72),.27,.035,cyan)
    for k in range(3):
        ang=a+(k-1)*.15
        v=box('Nacelle cooling slot',(2.93*math.cos(ang),2.93*math.sin(ang),-.38),(.08,.22,.055),dark,.025)
        v.rotation_euler.z=ang
    bpy.ops.object.light_add(type='POINT',location=(x,y,-.85))
    l=finish(bpy.context.object,'Ion spill %d'%i,None);l.data.energy=45;l.data.color=(.1,.68,1);l.data.shadow_soft_size=.65

# A genuine recessed belly bay, open through the centre of the annular hull.
lathe('07 • deep cargo throat',[(1.12,-1.03),(1.12,.18),(1.02,.3)],dark)
torus('08 • reinforced cargo rim',1.18,.11,-.92,red)
torus('09 • loading status light',1.11,.035,-1.015,amber)
cyl('Bay ceiling',(0,0,.25),1.05,.08,dark)
for x in [-.89,.89]:
    box('Cargo guide rail',(x,0,-.3),(.10,.95,.95),steel,.04)
    box('Cargo guide amber strip',(x*.97,-.06,-.43),(.035,.6,.06),amber,.012)

doors=[]
for side in [-1,1]:
    bpy.ops.object.empty_add(type='PLAIN_AXES',location=(side*1.14,0,-.99))
    pivot=finish(bpy.context.object,('Left' if side<0 else 'Right')+' cargo hatch • hinge',None)
    pivot.empty_display_size=.18;doors.append(pivot)
    # Half-disc shape with local coordinates measured from the mechanical hinge.
    angles=[(-math.pi/2 + math.pi*k/40) if side>0 else (math.pi/2+math.pi*k/40) for k in range(41)]
    coords=[(1.08*math.cos(a)-side*1.14,1.08*math.sin(a),0) for a in angles]
    door=mesh(('Left' if side<0 else 'Right')+' cargo door',coords,[tuple(range(len(coords)))],ivory,pivot)
    sol=door.modifiers.new('Door thickness','SOLIDIFY');sol.thickness=.085
    bev=door.modifiers.new('Door soft edges','BEVEL');bev.width=.035;bev.segments=3
    for yy in [-.57,.57]:
        h=cyl('Cargo hinge barrel',(0,yy,0),.105,.32,steel,pivot);h.rotation_euler.x=math.pi/2
    stripe=box('Door rescue stripe',(-side*.46,0,-.055),(.18,1.3,.035),red,.025,pivot)
    for f,ang in [(1,0),(35,0),(60,side*-math.radians(72)),(110,side*-math.radians(72)),(140,0),(180,0)]:
        pivot.rotation_euler.y=ang;pivot.keyframe_insert(data_path='rotation_euler',frame=f)
    pivot['Purpose']='Independently animated drop hatch, hinge pivot retained for Unity.'

def crate(name,pos,scale=.58,parent=root):
    o=box(name,pos,(scale,scale,scale),crateMat,.08,parent)
    # Attach straps in crate-local coordinates so the parcel can drop as one object.
    for x in [-.18,.18]:box(name+' • belt',(x,0,0),(.065,scale+.014,scale+.014),dark,.015,o)
    box(name+' • front label',(0,-scale/2-.01,0),(.19,.02,.17),white,.018,o)
    return o
crate('Supply canister • stored',(.0,.3,-.2),.6)
parcel=crate('Supply parcel • drop demonstration',(0,-.18,-.3),.64)
for f,z in [(1,-.30),(55,-.30),(75,-2.42),(100,-2.82),(180,-2.82)]:
    parcel.location.z=z;parcel.keyframe_insert(data_path='location',frame=f)
bpy.ops.object.empty_add(type='ARROWS',location=(0,0,-1.15))
spawn=finish(bpy.context.object,'DROP_SPAWN • item release point',None);spawn.empty_display_size=.28
spawn['Unity']='Spawn items here in local coordinates. Flight forward = -Y, up = +Z.'

# Reusable studio presentation, kept separate from the flight assembly.
ground=material('Stage • lunar slate',(.23,.27,.30),0,.95)
o=cyl('Lunar display ground',(0,0,-.13),6.5,.22,ground,None)
ship.objects.unlink(o);stage.objects.link(o)
random.seed(7)
for i in range(25):
    a=random.random()*math.tau;r=random.uniform(3.9,6.0);s=random.uniform(.09,.27)
    o=uv('Stage basalt %02d'%i,(r*math.cos(a),r*math.sin(a),.02),(s,s*.8,s*.58),ground,None)
    ship.objects.unlink(o);stage.objects.link(o)
def area(name,pos,power,size,color):
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.name=name
    for c in list(o.users_collection):c.objects.unlink(o)
    stage.objects.link(o);o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=color
    o.rotation_euler=(Vector((0,0,3.5))-o.location).to_track_quat('-Z','Y').to_euler()
area('Studio • warm key',(2,-8,11),2200,7,(1,.85,.67))
area('Studio • cool fill',(-7,-3,6),1600,6,(.52,.78,1))
area('Studio • rim',(3,6,9),2700,5,(.61,.86,1))
area('Studio • cargo fill',(0,-5,1),450,4,(1,.64,.3))
world=bpy.data.worlds.new('MM • dark orbital studio');world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.025,.04,.065,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.45;scene.world=world
bpy.ops.object.camera_add(location=(10,-14,6.6));cam=bpy.context.object;cam.name='Hero • hovering delivery'
for c in list(cam.users_collection):c.objects.unlink(cam)
stage.objects.link(cam);scene.camera=cam
def aim(pos,target):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
aim((10,-14,6.6),(0,0,3.1));cam.data.type='ORTHO';cam.data.ortho_scale=11.5
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1400;scene.render.resolution_y=1150;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
scene.view_settings.view_transform='AgX'
scene.frame_start=1;scene.frame_end=180;scene.render.fps=30;scene.frame_set(75)
scene.timeline_markers.new('SEALED / HOVER',frame=1);scene.timeline_markers.new('OPEN DROP BAY',frame=60)
scene.timeline_markers.new('RELEASE SUPPLIES',frame=75);scene.timeline_markers.new('SEALED AGAIN',frame=140)
bpy.ops.object.select_all(action='DESELECT');root.select_set(True);bpy.context.view_layer.objects.active=root
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_distance=13
            a.spaces.active.region_3d.view_location=(0,0,3.6)
            a.spaces.active.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
            a.spaces.active.shading.type='MATERIAL'
scene.render.filepath=str(OUT/'MM_07_SupplySaucer_Hero.png')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer.blend'))
(OUT/'MM_07_BUILD_COMPLETE.json').write_text(json.dumps({'objects':len(ship.objects),'scene':scene.name,'blend':str(OUT/'MM_07_SupplySaucer.blend')}))
# Render as a deferred callback so the UI command can complete first.
def render_previews():
    bpy.ops.render.render(write_still=True)
    aim((9,-12,.6),(0,0,3.6));cam.data.ortho_scale=10.4
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=True
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_Cargo.png')
    bpy.ops.render.render(write_still=True)
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=False
    aim((10,-14,6.6),(0,0,3.1));cam.data.ortho_scale=11.5
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_Hero.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer.blend'))
    return None
bpy.app.timers.register(render_previews,first_interval=2)
print('MM-07 supply saucer created; cargo doors open at frame 75.')
