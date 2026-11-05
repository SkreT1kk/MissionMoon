"""Sealed iris, slow turn and an actual rigid-body parcel release."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector
OUT=Path('C:/Users/matve/ProjectUnity/MissionMoon/Art/Ships')
scene=bpy.context.scene
if bpy.context.object and bpy.context.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
if bpy.context.screen and bpy.context.screen.is_animation_playing:bpy.ops.screen.animation_cancel(restore_frame=False)
scene.frame_set(1)
root=bpy.data.objects['MM_07_SUPPLY_SAUCER']
ship=bpy.data.collections['MM-07 • Flight assembly']
stage=bpy.data.collections['Presentation • not part of game asset']
def fcurves(id):
    if not id.animation_data or not id.animation_data.action:return []
    action=id.animation_data.action
    if hasattr(action,'fcurves'):return list(action.fcurves)
    return [f for layer in action.layers for strip in layer.strips if hasattr(strip,'channelbags') for bag in strip.channelbags for f in bag.fcurves]

# The old disconnected leaves are kept out of the visible assembly.
archive=bpy.data.collections.new('Archive • replaced iris leaves');scene.collection.children.link(archive)
for i in range(8):
    pivot=bpy.data.objects.get('IRIS_%02d • eccentric pivot'%i)
    if pivot:
        for obj in [*pivot.children_recursive,pivot]:
            for collection in list(obj.users_collection):collection.objects.unlink(obj)
            archive.objects.link(obj)
archive.hide_render=True;archive.hide_viewport=True

# Adjacent spiral sectors share exactly the same edges at every aperture value.
# This removes gaps without a backing disc obstructing the cargo opening.
RADIAL=16;ANGULAR=12;OUTER=1.13
def vertices(part,opening):
    result=[]
    for j in range(RADIAL+1):
        t=j/RADIAL
        for k in range(ANGULAR+1):
            u=k/ANGULAR
            theta=(part+u)*math.tau/8+.58*(1-t)+.18*opening
            inner=opening*1.04
            radius=inner+(OUTER-inner)*t
            result.append((radius*math.cos(theta),radius*math.sin(theta),-1.032))
    return result
faces=[]
for j in range(RADIAL):
    for k in range(ANGULAR):
        n=j*(ANGULAR+1)+k
        faces.append((n,n+ANGULAR+1,n+ANGULAR+2,n+1))
keys=[]
for i in range(8):
    data=bpy.data.meshes.new('Sealed iris leaf %02d'%i);data.from_pydata(vertices(i,0),[],faces);data.update()
    obj=bpy.data.objects.new('IRIS_V3_%02d • sealed spiral leaf'%i,data);ship.objects.link(obj);obj.parent=root
    data.materials.append(bpy.data.materials['Iris • satin titanium '+('A' if i%2==0 else 'B')])
    obj.shape_key_add(name='Closed • no gaps');opening=obj.shape_key_add(name='Open aperture')
    for v,co in zip(opening.data,vertices(i,1)):v.co=co
    for frame,value in [(1,0),(35,0),(60,1),(110,1),(140,0),(360,0)]:
        opening.value=value;opening.keyframe_insert(data_path='value',frame=frame)
    obj['Seams']='Shared spiral boundaries; sealed at frames 1–35 and 140 onward.'
    keys.append(opening)

# Slow, constant rotation: one revolution per minute at 30 fps.
root.animation_data_clear();root.rotation_mode='XYZ'
base=root.rotation_euler.z
for frame,angle in [(1,base),(1801,base+math.tau)]:
    root.rotation_euler.z=angle;root.keyframe_insert(data_path='rotation_euler',index=2,frame=frame)
for curve in fcurves(root):
    for key in curve.keyframe_points:key.interpolation='LINEAR'
    curve.extrapolation='LINEAR'

# Remove only the presentation ground and its rocks, leaving studio illumination.
for obj in list(stage.objects):
    if obj.type=='MESH':bpy.data.objects.remove(obj,do_unlink=True)

# The cargo is held in the bay until frame 60, then Bullet takes over.
scene.frame_set(1);bpy.context.view_layer.update()
parcel=bpy.data.objects['Supply parcel • drop demonstration']
world=parcel.matrix_world.copy();parcel.animation_data_clear()
parcel.parent=None;parcel.matrix_world=world
hold=bpy.data.objects.new('PARCEL_HOLD • release at frame 61',None);ship.objects.link(hold);hold.parent=root
hold.matrix_basis=root.matrix_world.inverted() @ world
constraint=parcel.constraints.new('COPY_TRANSFORMS');constraint.name='Follow bay until release';constraint.target=hold
for frame,value in [(1,1),(60,1),(61,0),(360,0)]:
    constraint.influence=value;constraint.keyframe_insert(data_path='influence',frame=frame)
bpy.ops.object.select_all(action='DESELECT');parcel.select_set(True);bpy.context.view_layer.objects.active=parcel
if not parcel.rigid_body:bpy.ops.rigidbody.object_add()
body=parcel.rigid_body;body.type='ACTIVE';body.mass=8;body.collision_shape='BOX'
body.use_margin=True;body.collision_margin=.008;body.friction=.5;body.restitution=.06
for frame,held in [(1,True),(60,True),(61,False),(360,False)]:
    body.kinematic=held;body.keyframe_insert(data_path='kinematic',frame=frame)
for curve in fcurves(parcel):
    for key in curve.keyframe_points:key.interpolation='CONSTANT'
scene.gravity=(0,0,-1.62)
scene.frame_start=1;scene.frame_end=360;scene.render.fps=30
scene.rigidbody_world.substeps_per_frame=5;scene.rigidbody_world.solver_iterations=15
cache=scene.rigidbody_world.point_cache;cache.frame_start=1;cache.frame_end=360
root['Rotation']='Constant 6 degrees/second (one turn/minute).'
parcel['Motion']='Active rigid body. Kinematic until 60; free fall from 61. Lunar gravity 1.62 m/s². No landing platform.'
scene.timeline_markers.clear()
for name,frame in [('SEALED',1),('OPENING',35),('IRIS CLEAR',60),('PHYSICS RELEASE',61),('FREE FALL',100),('SEALED AGAIN',140)]:scene.timeline_markers.new(name,frame=frame)

# Verify neighbouring sector boundaries numerically in closed, middle and open poses.
max_gap=0
for opening in [0,.25,.5,.75,1]:
    for i in range(8):
        left=vertices(i,opening);right=vertices((i+1)%8,opening)
        for j in range(RADIAL+1):
            max_gap=max(max_gap,(Vector(left[j*(ANGULAR+1)+ANGULAR])-Vector(right[j*(ANGULAR+1)])).length)
assert max_gap<1e-6, 'Iris boundary mismatch'
cam=scene.camera
def aim(pos,target,scale):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
aim((10,-14,6.3),(0,0,3),10.7)
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer_v3.blend'))

def verify_and_render():
    # Bake physics rather than supplying position keyframes.
    with bpy.context.temp_override(point_cache=cache):bpy.ops.ptcache.bake(bake=True)
    samples={}
    for frame in [60,61,90,100,120,160]:
        scene.frame_set(frame);bpy.context.view_layer.update()
        samples[frame]=list(parcel.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world.translation)
    assert samples[120][2]<samples[90][2]-.3, 'Parcel is not falling freely'
    scene.frame_set(100);aim((10,-14,6.3),(0,0,3),10.7)
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v3_Hero.png');bpy.ops.render.render(write_still=True)
    scene.frame_set(169);aim((4,-6,-7),(0,0,2.8),7.8)
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v3_Sealed.png');bpy.ops.render.render(write_still=True)
    scene.frame_set(100);aim((10,-14,6.3),(0,0,3),10.7)
    scene.render.filepath=str(OUT/'MM_07_SupplySaucer_v3_Hero.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MM_07_SupplySaucer_v3.blend'))
    (OUT/'MM_07_v3_checks.json').write_text(json.dumps({'maximum_iris_gap_m':max_gap,'parcel_samples_world':samples,'gravity':list(scene.gravity),'physics_baked':cache.is_baked,'rotation_degrees_per_second':6,'platform_removed':True},indent=2))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type in {'CONSOLE','VIEW_3D'}:
                area.type='VIEW_3D';area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.shading.type='MATERIAL';area.spaces.active.overlay.show_overlays=False
    return None
if bpy.app.background:verify_and_render()
else:bpy.app.timers.register(verify_and_render,first_interval=2)
print('V3 built: shared-edge iris, slow rotation, no ground, rigid-body parcel.')
