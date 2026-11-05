import bpy, math
from pathlib import Path
from mathutils import Vector
out=Path('C:/Users/matve/ProjectUnity/MissionMoon/Art/Ships')
scene=bpy.context.scene;cam=scene.camera
stage=bpy.data.collections['Presentation • not part of game asset']
def lin(rgb):return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb)
for name,rgb in [('Iris • satin titanium A',(.53,.63,.72)),('Iris • satin titanium B',(.65,.74,.81))]:
    mat=bpy.data.materials[name];mat.diffuse_color=(*rgb,1)
    bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*lin(rgb),1);bs.inputs['Metallic'].default_value=.35
for i in range(8):bpy.data.objects['IRIS_%02d • eccentric pivot'%i].location.z=-.97+i*.015
for name,opacity in [('Cargo • translucent blue light',.018),('Cargo • narrow light rays',.12)]:
    mat=bpy.data.materials[name]
    for n in mat.node_tree.nodes:
        if n.type=='MIX_SHADER':n.inputs[0].default_value=opacity
for o in bpy.data.objects:
    if o.type=='MESH' and ' • shaft' in o.name:
        for v in o.data.vertices:v.co.x*=.6;v.co.y*=.6
        o.data.update()
data=bpy.data.lights.new('Studio • iris detail fill','AREA');data.energy=380;data.shape='DISK';data.size=4;data.color=(.70,.85,1)
light=bpy.data.objects.new('Studio • iris detail fill',data);stage.objects.link(light);light.location=(1,-4,-.5)
light.rotation_euler=(Vector((0,0,2.6))-light.location).to_track_quat('-Z','Y').to_euler()
def aim(pos,target,scale):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
def render():
    scene.frame_set(80);aim((10,-14,6.3),(0,0,3),11.2)
    scene.render.filepath=str(out/'MM_07_SupplySaucer_v2_Hero.png');bpy.ops.render.render(write_still=True)
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=True
    scene.frame_set(42);aim((4,-6,-7),(0,0,2.8),7.8)
    scene.render.filepath=str(out/'MM_07_SupplySaucer_v2_Iris.png');bpy.ops.render.render(write_still=True)
    scene.frame_set(1)
    scene.render.filepath=str(out/'MM_07_SupplySaucer_v2_IrisClosed.png');bpy.ops.render.render(write_still=True)
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=False
    scene.frame_set(80);aim((10,-14,6.3),(0,0,3),11.2)
    scene.render.filepath=str(out/'MM_07_SupplySaucer_v2_Hero.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'MM_07_SupplySaucer_v2.blend'))
    for screen in bpy.data.screens:
        for a in screen.areas:
            if a.type in {'CONSOLE','VIEW_3D'}:
                a.type='VIEW_3D';a.spaces.active.region_3d.view_perspective='CAMERA'
                a.spaces.active.shading.type='MATERIAL';a.spaces.active.overlay.show_overlays=False
    return None
bpy.app.timers.register(render,first_interval=1)
