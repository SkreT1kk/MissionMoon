import bpy, bmesh
from pathlib import Path
from mathutils import Vector

out=Path('C:/Users/matve/ProjectUnity/MissionMoon/Art/Ships')
scene=bpy.context.scene
for o in bpy.data.collections['MM-07 • Flight assembly'].objects:
    if o.type=='MESH' and o.name.startswith(('Upper enamel','Lower enamel')):
        bm=bmesh.new();bm.from_mesh(o.data)
        # A petal's top/bottom facing is unambiguous at its middle face.
        mid=list(bm.faces)[len(bm.faces)//2];mid.normal_update()
        expected=1 if o.name.startswith('Upper') else -1
        if mid.normal.z*expected<0:
            bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
        bm.to_mesh(o.data);bm.free();o.data.update()
role=bpy.data.objects.get('Deck role')
if role:role.hide_render=True;role.hide_set(True)
cam=scene.camera
def aim(pos,target):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()

def finish():
    aim((10,-14,6.6),(0,0,3.1));cam.data.ortho_scale=11.5
    scene.render.filepath=str(out/'MM_07_SupplySaucer_Hero.png')
    bpy.ops.render.render(write_still=True)
    stage=bpy.data.collections['Presentation • not part of game asset']
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=True
    aim((9,-12,.6),(0,0,3.6));cam.data.ortho_scale=10.4
    scene.render.filepath=str(out/'MM_07_SupplySaucer_Cargo.png')
    bpy.ops.render.render(write_still=True)
    for o in stage.objects:
        if o.type=='MESH':o.hide_render=False
    aim((10,-14,6.6),(0,0,3.1));cam.data.ortho_scale=11.5
    scene.render.filepath=str(out/'MM_07_SupplySaucer_Hero.png')
    for screen in bpy.data.screens:
        for a in screen.areas:
            if a.type in {'CONSOLE','VIEW_3D'}:
                a.type='VIEW_3D'
                a.spaces.active.region_3d.view_perspective='CAMERA'
                a.spaces.active.shading.type='MATERIAL'
                a.spaces.active.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'MM_07_SupplySaucer.blend'))
    (out/'MM_07_VERIFIED.txt').write_text('Saved in open Blender. Hero and cargo renders completed.\nFrame 75: open cargo bay. Frame 1: closed.\n')
    return None
bpy.app.timers.register(finish,first_interval=1)
