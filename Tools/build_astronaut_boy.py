"""Blender source generator for the Mission Moon astronaut boy. Units: metres, front: -Y."""
import bpy, math, json
from mathutils import Euler, Vector
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Art/Characters'; OUT.mkdir(parents=True,exist_ok=True)
FBX=ROOT/'Assets/MissionMoon/Characters/AstronautBoy'; FBX.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
parts=[]; bindings={}
def mat(name,color,rough=.5,metal=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    linear=tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in color)
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*linear,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    return m
ivory=mat('Suit_Ivory',(.86,.82,.69));orange=mat('Suit_Orange',(.95,.23,.035));teal=mat('Suit_Teal',(.035,.15,.18));rubber=mat('Boot_Rubber',(.025,.035,.045));skin=mat('Skin_Peach',(.95,.53,.31));inner=mat('Ear_Inner',(.80,.29,.20));white=mat('Eye_White',(.98,.96,.85));black=mat('Eyes_Mouth',(.025,.014,.009));hair=mat('Hair_Ginger',(.53,.12,.018));hairlight=mat('Hair_Highlight',(.86,.25,.035));steel=mat('Buckles',(.4,.47,.48),.3,.55)
visor=mat('Visor_Opaque',(.085,.26,.36),.19,.38)
palm_pad=mat('Glove_Padding',(.09,.24,.27),.75)
palm_core=mat('Palm_Nozzle_Core',(.23,.73,.79),.32,.35)

def finish(o,name,m,bone):
    o.name=name;o.data.materials.append(m)
    if o.type=='MESH':
        for p in o.data.polygons:p.use_smooth=True
    parts.append(o);bindings[o.name]=bone;return o
def uv(name,p,s,m,bone='Head',seg=24,rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rings,location=p)
    o=bpy.context.object;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return finish(o,name,m,bone)
def box(name,p,s,m,bone='Chest',bevel=.025):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=o.modifiers.new('Soft manufactured edges','BEVEL');mod.width=bevel;mod.segments=3;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(o,name,m,bone)
def link(name,a,b,r,m,bone):
    a,b=Vector(a),Vector(b);o=uv(name,(a+b)/2,(r,r,(b-a).length/2+r*.25),m,bone)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
def tube(name,coords,r,m,bone='Chest'):
    c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=3
    s=c.splines.new('BEZIER');s.bezier_points.add(len(coords)-1)
    for i,(p,co) in enumerate(zip(s.bezier_points,coords)):
        p.co=co;p.handle_left_type='AUTO';p.handle_right_type='AUTO'
        if name.startswith('Wild ginger'):p.radius=max(.035,1-i/(len(coords)-1))
    o=bpy.data.objects.new(name,c);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False);return finish(o,name,m,bone)
def ring(name,p,r,thickness,m,bone='Head',scale=(1,1,1),rotation=(0,0,0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=thickness,major_segments=48,minor_segments=8,location=p,rotation=rotation)
    o=bpy.context.object;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,name,m,bone)
def shell(name,phi0,phi1,m):
    v=[];f=[];n=32;k=24
    for j in range(k+1):
        theta=.04+(math.pi-.08)*j/k
        for i in range(n+1):
            phi=math.radians(phi0+(phi1-phi0)*i/n)
            v.append((.445*math.sin(theta)*math.sin(phi),-.385*math.sin(theta)*math.cos(phi),1.50+.435*math.cos(theta)))
    for j in range(k):
        for i in range(n):
            a=j*(n+1)+i;f.append((a,a+n+1,a+n+2,a+1))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(v,[],f);mesh.update();o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);return finish(o,name,m,'Head')

def arm_joints(side):
    return (side*.245,0,1.09),(side*.38,0,.895),(side*.505,-.025,.685)

def palm_nozzle(side):
    return (side*.526,-.096,.645)

# Oversized padded suit, short legs and rounded boots.
uv('Padded torso',(0,-.018,.88),(.325,.246,.33),ivory,'Chest')
uv('Suit pelvis',(0,0,.65),(.275,.19,.18),ivory,'Hips')
ring('Waist pressure seal',(0,-.013,.711),.292,.026,teal,'Hips',scale=(1,.80,1))
box('Chest service console',(0,-.224,.99),(.255,.075,.20),ivory)
box('Chest orange screen',(0,-.268,1.035),(.10,.015,.045),orange,bevel=.009)
link('Chest hose socket',(.065,-.257,.94),(.065,-.321,.94),.036,steel,'Chest')
box('Oxygen backpack',(0,.195,.95),(.34,.18,.39),teal)
box('Backpack orange insert',(0,.292,.98),(.22,.025,.22),orange)
for side in [-1,1]:
    suffix='L' if side<0 else 'R';x=side*.14
    uv('Padded thigh '+suffix,(x,0,.55),(.133,.159,.20),ivory,'UpperLeg.'+suffix)
    uv('Flexible knee '+suffix,(x,.006,.40),(.113,.134,.09),teal,'LowerLeg.'+suffix)
    uv('Curved knee guard '+suffix,(x,-.142,.425),(.095,.039,.101),orange,'LowerLeg.'+suffix)
    uv('Padded calf '+suffix,(x,.008,.29),(.122,.142,.163),ivory,'LowerLeg.'+suffix)
    foot='Foot.'+suffix
    uv('Rounded boot sole '+suffix,(x,-.093,.050),(.139,.223,.049),rubber,foot)
    uv('Rounded orange welt '+suffix,(x,-.096,.079),(.137,.217,.035),orange,foot)
    uv('Rounded boot toe '+suffix,(x,-.109,.121),(.134,.208,.095),teal,foot)
    uv('Padded ankle cuff '+suffix,(x,.008,.178),(.126,.128,.096),teal,foot)
    uv('Instep reinforcement '+suffix,(x,-.123,.188),(.108,.104,.039),teal,foot)
    for j in range(4):
        width=(.145,.195,.201,.155)[j]
        box('Recessed boot tread '+suffix+str(j),(x,-.230+j*.078,.014),(width,.030,.026),rubber,foot,.012)
    shoulder,elbow,hand=arm_joints(side)
    uv('Shoulder seal '+suffix,shoulder,(.105,.11,.105),teal,'UpperArm.'+suffix)
    link('Upper sleeve '+suffix,shoulder,elbow,.121,ivory,'UpperArm.'+suffix)
    uv('Orange shoulder plate '+suffix,(side*.285,-.085,1.06),(.085,.045,.085),orange,'UpperArm.'+suffix)
    uv('Elbow joint '+suffix,elbow,(.083,.09,.077),teal,'Forearm.'+suffix)
    link('Forearm sleeve '+suffix,elbow,hand,.108,ivory,'Forearm.'+suffix)
    glove='Hand.'+suffix
    wrist_axis=(Vector(hand)-Vector(elbow)).to_track_quat('Z','Y').to_euler()
    link('Glove cuff '+suffix,(side*.479,-.02,.729),hand,.074,teal,glove)
    ring('Pressure cuff '+suffix,hand,.071,.014,rubber,glove,rotation=wrist_axis)
    ring('Cuff rim '+suffix,(side*.497,-.023,.704),.074,.009,steel,glove,rotation=wrist_axis)
    box('Padded glove palm '+suffix,(side*.526,-.037,.648),(.145,.093,.127),teal,glove,.032)
    uv('Back of glove '+suffix,(side*.531,.010,.650),(.061,.014,.052),palm_pad,glove)
    uv('Palm grip pad '+suffix,(side*.526,-.082,.645),(.057,.014,.054),rubber,glove)
    for finger, length in enumerate((.081,.096,.089,.068)):
        offset=(finger-1.5)*.034
        base=(side*(.526+offset),-.036,.602)
        joint=(side*(.530+offset*1.10),-.043,.602-length*.53)
        tip=(side*(.531+offset*1.12),-.065,.602-length*.89)
        link(f'Finger {finger+1} base {suffix}',base,joint,.019,teal,glove)
        link(f'Finger {finger+1} tip {suffix}',joint,tip,.016,palm_pad,glove)
        uv(f'Finger {finger+1} joint {suffix}',joint,(.016,.017,.014),rubber,glove,seg=16,rings=10)
    thumb_joint=(side*.454,-.065,.628)
    link('Glove thumb base '+suffix,(side*.474,-.050,.657),thumb_joint,.024,teal,glove)
    link('Glove thumb tip '+suffix,thumb_joint,(side*.453,-.088,.596),.019,palm_pad,glove)
    nozzle=palm_nozzle(side)
    ring('Palm nozzle housing '+suffix,nozzle,.026,.008,steel,glove,rotation=(math.pi/2,0,0))
    uv('Palm nozzle core '+suffix,(nozzle[0],nozzle[1]-.008,nozzle[2]),(.020,.007,.020),palm_core,'PalmNozzle.'+suffix)
    for j in range(3):
        fold_center=Vector(elbow).lerp(Vector(hand),.32+j*.16)
        uv('Sleeve fold '+suffix+str(j),fold_center,(.103,.107,.019),ivory,'Forearm.'+suffix)
    box('Harness strap '+suffix,(side*.17,-.19,1.05),(.045,.045,.25),teal,bevel=.014)
    box('Harness buckle '+suffix,(side*.17,-.22,1.0),(.060,.026,.050),orange,bevel=.01)
    uv('Back oxygen bottle '+suffix,(side*.175,.23,.96),(.065,.065,.20),ivory,'Chest')
link('Backpack hose socket',(-.17,.218,.91),(-.275,.218,.91),.039,steel,'Chest')
tube('Oxygen supply hose',[(.065,-.308,.94),(.065,-.376,.935),(.01,-.384,.81),(-.265,-.335,.77),(-.341,-.124,.79),(-.335,.12,.875),(-.326,.218,.91),(-.261,.218,.91)],.024,rubber)
ring('Collar seal',(0,0,1.19),.205,.045,teal,'Chest',scale=(1,.88,1))
ring('Collar ivory rim',(0,0,1.225),.22,.025,ivory,'Head',scale=(1,.9,1))
# Sealed helmet with opaque visor.
shell('Helmet rear shell',95,265,ivory)
shell('Helmet sealed blue visor',-95,95,visor)
ring('Helmet face gasket',(0,.034,1.50),.43,.022,teal,'Head',scale=(1,1,1.015),rotation=(math.pi/2,0,0))
ring('Helmet ivory opening rim',(0,.046,1.50),.45,.021,ivory,'Head',rotation=(math.pi/2,0,0))
for side in [-1,1]:
    uv('Helmet orange ear module '+str(side),(side*.448,.09,1.52),(.04,.12,.12),orange)
    uv('Helmet teal ear module '+str(side),(side*.478,.09,1.52),(.019,.075,.075),teal)
box('Helmet forehead orange strip',(0,.015,1.938),(.19,.20,.025),orange,'Head',.012)
box('Helmet chin vent',(0,-.23,1.18),(.17,.07,.065),ivory,'Head',.015)
for x in [-.045,0,.045]:box('Chin vent slot',(x,-.268,1.18),(.025,.006,.018),teal,'Head',.004)

# A simple deform skeleton with rigid weights per padded segment; ready for pose work.
bpy.ops.object.select_all(action='DESELECT');bpy.ops.object.armature_add(location=(0,0,0))
arm=bpy.context.object;arm.name='AstronautBoy_Rig';arm.show_in_front=True
bpy.ops.object.mode_set(mode='EDIT');arm.data.edit_bones.remove(arm.data.edit_bones[0])
def bone(name,a,b,parent=None):
    b0=arm.data.edit_bones.new(name);b0.head=a;b0.tail=b
    if parent:b0.parent=arm.data.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2));bone('Hips',(0,0,.64),(0,0,.78),'Root');bone('Chest',(0,0,.78),(0,0,1.18),'Hips');bone('Head',(0,0,1.18),(0,0,1.70),'Chest')
for s in [-1,1]:
    n='L' if s<0 else 'R'
    bone('UpperLeg.'+n,(s*.14,0,.66),(s*.14,0,.4),'Hips');bone('LowerLeg.'+n,(s*.14,0,.4),(s*.14,0,.17),'UpperLeg.'+n);bone('Foot.'+n,(s*.14,0,.17),(s*.14,-.2,.1),'LowerLeg.'+n)
    shoulder,elbow,hand=arm_joints(s)
    bone('UpperArm.'+n,shoulder,elbow,'Chest')
    bone('Forearm.'+n,elbow,hand,'UpperArm.'+n)
    bone('Hand.'+n,hand,(s*.54,-.035,.60),'Forearm.'+n)
    nozzle=palm_nozzle(s)
    bone('PalmNozzle.'+n,(nozzle[0],nozzle[1]-.013,nozzle[2]),(nozzle[0],nozzle[1]-.05,nozzle[2]),'Hand.'+n)
bpy.ops.object.mode_set(mode='OBJECT')
for o in parts:
    o.parent=arm
    group=o.vertex_groups.new(name=bindings[o.name]);group.add(list(range(len(o.data.vertices))),1,'REPLACE')
    mod=o.modifiers.new('Astronaut skeleton','ARMATURE');mod.object=arm

# In-place locomotion. The game controller supplies translation and jump height.
scene=bpy.context.scene
scene.render.fps=30
arm.animation_data_create()

def key_pose(frame, rotations, drop=0):
    for joint in arm.pose.bones:
        joint.rotation_mode='XYZ'
        angles=rotations.get(joint.name,(0,0,0))
        # Convert model-space rotation axes to the bone's rest basis.
        rest=joint.bone.matrix_local.to_quaternion()
        rotation=Euler(tuple(math.radians(angle) for angle in angles)).to_quaternion()
        joint.rotation_euler=(rest.inverted() @ rotation @ rest).to_euler()
        joint.location=rest.inverted() @ Vector((0,0,drop if joint.name=='Hips' else 0))
        joint.keyframe_insert(data_path='rotation_euler',frame=frame,group=joint.name)
        if joint.name=='Hips':
            joint.keyframe_insert(data_path='location',frame=frame,group=joint.name)

def walk_leg(target_y, lift, drop):
    upper,lower=.26,.23
    down=upper+lower+drop-lift
    distance=min(math.hypot(target_y,down),upper+lower-.0001)
    knee=math.acos((distance**2-upper**2-lower**2)/(2*upper*lower))
    thigh=math.atan2(target_y,down)-math.atan2(lower*math.sin(knee),upper+lower*math.cos(knee))
    return math.degrees(thigh),math.degrees(knee)

walk=bpy.data.actions.new('Walk')
walk.use_fake_user=True
arm.animation_data.action=walk
for frame in range(1,20):
    phase=(frame-1)/18
    drop=-.103-.013*math.cos(phase*4*math.pi)
    sway=math.sin(phase*2*math.pi)
    rotations={'Chest':(7,2*sway,5*sway),'Head':(-5,-1.5*sway,-3*sway)}
    for name, offset in [('L',0),('R',.5)]:
        step=(phase+offset)%1
        if step<.50:
            foot_y=-.29+.58*step/.50
            lift=0
        else:
            swing=(step-.50)/.50
            smooth=swing*swing*(3-2*swing)
            foot_y=.29-.58*smooth+.58*swing*(1-swing)*(1-2*swing)
            lift=.105*math.sin(swing*math.pi)**2
        thigh,knee=walk_leg(foot_y,lift,drop)
        rotations['UpperLeg.'+name]=(thigh,0,0)
        rotations['LowerLeg.'+name]=(knee,0,0)
        rotations['Foot.'+name]=(-thigh-knee,0,0)
        rotations['UpperArm.'+name]=(23*math.cos(2*math.pi*(step-.04)),0,0)
        rotations['Forearm.'+name]=(-13-5*math.cos(step*2*math.pi),0,0)
    key_pose(frame,rotations,drop)

def stride_offset(step, distance):
    if step < .5:
        return distance*(2*step-.5),0
    swing=(step-.5)*2
    smooth=swing*swing*(3-2*swing)
    offset=distance*(.5-smooth+swing*(1-swing)*(1-2*swing))
    return offset,.10*math.sin(math.pi*swing)**2

def directional_leg(x,y,lift,drop):
    upper,lower=.26,.23
    target=Vector((x,y,-(upper+lower+drop-lift)))
    distance=min(target.length,upper+lower-.0001)
    direction=target.normalized()
    target=direction*distance
    # Keep the knee bending toward the front of the boot during a side step.
    front=Vector((0,-1,0))
    bend=(front-direction*front.dot(direction)).normalized()
    along=(upper**2-lower**2+distance**2)/(2*distance)
    knee=direction*along+bend*math.sqrt(max(0,upper**2-along**2))
    down=Vector((0,0,-1))
    thigh=down.rotation_difference(knee.normalized())
    shin=down.rotation_difference((target-knee).normalized())
    return [tuple(math.degrees(a) for a in rotation.to_euler())
        for rotation in (thigh,thigh.inverted()@shin,shin.inverted())]

for name, axis, stride in [('StrafeLeft',(-1,0),.32),('StrafeRight',(1,0),.32),('WalkBack',(0,-1),.46)]:
    action=bpy.data.actions.new(name)
    action.use_fake_user=True
    arm.animation_data.action=action
    sideways=axis[0]!=0
    for frame in range(1,20):
        phase=(frame-1)/18
        sway=math.sin(2*math.pi*phase)
        drop=(-.126 if sideways else -.105)-.009*math.cos(4*math.pi*phase)
        rotations={'Chest':(-4 if not sideways else 5,axis[0]*(-6+2*sway),3*sway),
                   'Head':(2,-axis[0]*(-4+1.5*sway),-2*sway)}
        for side, sign, offset in [('L',-1,0),('R',1,.5)]:
            step=(phase+offset)%1
            travel,lift=stride_offset(step,stride)
            spread=sign*.155 if sideways else 0
            thigh,shin,foot=directional_leg(axis[0]*travel+spread,axis[1]*travel,lift,drop)
            rotations['UpperLeg.'+side]=thigh
            rotations['LowerLeg.'+side]=shin
            rotations['Foot.'+side]=foot
            swing=math.cos(2*math.pi*(step-.04))
            rotations['UpperArm.'+side]=((-10 if sideways else -19)*swing,-sign*9 if sideways else 0,0)
            rotations['Forearm.'+side]=(-17-6*swing,0,0)
        key_pose(frame,rotations,drop)

def symmetric_pose(thigh,knee,arm_swing,elbow,lean=0):
    rotations={'Chest':(lean,0,0),'Head':(-lean*.65,0,0)}
    for side in ('L','R'):
        rotations['UpperLeg.'+side]=(thigh,0,0)
        rotations['LowerLeg.'+side]=(knee,0,0)
        rotations['Foot.'+side]=(-thigh-knee,0,0)
        rotations['UpperArm.'+side]=(arm_swing,0,0)
        rotations['Forearm.'+side]=(elbow,0,0)
    return rotations

jump=bpy.data.actions.new('Jump')
jump.use_fake_user=True
arm.animation_data.action=jump
key_pose(1,{})
for frame in range(2,74):
    phase=(frame-1)/73
    envelope=math.sin(math.pi*phase)
    # Smooth attack with an earlier lift of the arms than the knee tuck.
    lift_progress=min(1,phase/.28)
    lift=lift_progress**2*(3-2*lift_progress)
    lower_progress=max(0,(phase-.56)/.44)
    lift*=1-lower_progress**2*(3-2*lower_progress)
    flutter=math.sin(4*math.pi*phase)*envelope
    rotations=symmetric_pose(-8*phase-18*envelope,14*phase+27*envelope,-8*phase-11*envelope,-14*phase-10*envelope,-4*phase)
    for side, sign in [('L',-1),('R',1)]:
        thigh=rotations['UpperLeg.'+side][0]
        knee=rotations['LowerLeg.'+side][0]+sign*8*flutter
        thigh+=sign*12*flutter
        leg_spread=-sign*(14*envelope+sign*12*flutter)
        rotations['UpperLeg.'+side]=(thigh,leg_spread,0)
        rotations['LowerLeg.'+side]=(knee,0,0)
        rotations['Foot.'+side]=(-thigh-knee,-leg_spread*.65,0)
        arm_swing=rotations['UpperArm.'+side][0]+sign*16*flutter
        rotations['UpperArm.'+side]=(arm_swing,-sign*(67*lift+sign*13*flutter),0)
        rotations['Forearm.'+side]=(-14*phase-12*lift-sign*8*flutter,0,0)
    rotations['Chest']=(-4*phase,5*flutter,4*flutter)
    rotations['Head']=(2.6*phase,-3*flutter,-3*flutter)
    key_pose(frame,rotations,-.012*envelope)
key_pose(74,symmetric_pose(-8,14,-8,-14,-4))

floating=bpy.data.actions.new('Float')
floating.use_fake_user=True
arm.animation_data.action=floating
for frame in range(1,49):
    phase=2*math.pi*(frame-1)/47
    swing=math.sin(phase)
    counter=math.cos(phase)
    rotations={'Chest':(-5,4*swing,4*counter),'Head':(3,-2*swing,-3*counter)}
    for side, sign in [('L',-1),('R',1)]:
        thigh=-18+sign*16*swing
        knee=34-sign*12*swing
        spread=-sign*(15+sign*10*counter)
        rotations['UpperLeg.'+side]=(thigh,spread,0)
        rotations['LowerLeg.'+side]=(knee,0,0)
        rotations['Foot.'+side]=(-thigh-knee,-spread*.55,0)
        rotations['UpperArm.'+side]=(-19+sign*15*counter,-sign*(39+sign*19*swing),0)
        rotations['Forearm.'+side]=(-22-sign*13*counter,0,0)
    key_pose(frame,rotations,-.02+.009*counter)

land=bpy.data.actions.new('Land')
land.use_fake_user=True
arm.animation_data.action=land
key_pose(1,symmetric_pose(-8,14,-8,-14,-4))
key_pose(5,symmetric_pose(-29,55,-24,-23,-16),-.076)
key_pose(10,symmetric_pose(-17,32,8,-15,-8),-.033)
key_pose(18,{})

# Native editable source and FBX without the presentation studio.
bpy.context.scene.unit_settings.system='METRIC'
bpy.ops.object.select_all(action='DESELECT')
copies=[]
for o in parts:
    duplicate=o.copy();duplicate.data=o.data.copy();bpy.context.collection.objects.link(duplicate);duplicate.select_set(True);copies.append(duplicate)
bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();combined=bpy.context.object;combined.name='AstronautBoy_SkinnedMesh'
arm.select_set(True);bpy.context.view_layer.objects.active=arm
bpy.ops.export_scene.fbx(filepath=str(FBX/'AstronautBoy.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,mesh_smooth_type='FACE')
bpy.data.objects.remove(combined,do_unlink=True)
arm.animation_data.action=walk
scene.frame_start=1
scene.frame_end=19
scene.frame_set(1)
(FBX/'materials.json').write_text(json.dumps([{'name':m.name,'color':list(m.diffuse_color)} for m in bpy.data.materials],indent=2))

# Presentation studio stays out of the FBX export.
floor=mat('Studio floor',(.16,.20,.23))
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.006));bpy.context.object.name='STUDIO floor';bpy.context.object.data.materials.append(floor)
world=bpy.context.scene.world or bpy.data.worlds.new('World');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.23,.28,.35,1);world.node_tree.nodes['Background'].inputs[1].default_value=.45
def area(name,pos,power,size):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;o=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
area('STUDIO key',(-3,-4,5),450,4);area('STUDIO fill',(3,-2,3),260,3);area('STUDIO rim',(1,3,4),500,3)
data=bpy.data.cameras.new('Preview Camera');cam=bpy.data.objects.new('STUDIO camera',data);bpy.context.collection.objects.link(cam);cam.location=(2.6,-5,2.25);cam.rotation_euler=(Vector((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=2.35;bpy.context.scene.camera=cam
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1000;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG';scene.render.filepath=str(OUT/'AstronautBoy_Preview.png')
bpy.ops.object.select_all(action='DESELECT');arm.select_set(True);bpy.context.view_layer.objects.active=arm
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'AstronautBoy.blend'))
bpy.ops.render.render(write_still=True)
print('ASTRONAUT_DONE',len(parts),'parts',sum(len(o.data.polygons) for o in parts),'polygons')
