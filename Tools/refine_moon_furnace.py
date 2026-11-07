import bpy
from pathlib import Path
from mathutils import Vector

scene = bpy.context.scene
furnace = bpy.data.objects['FURNACE_ROOT']
dock = bpy.data.objects['DOCK_ROOT']
furnace.location = (-1.05, 0, 0)
dock.location = (1.08, 0, 0)
samples = bpy.data.collections.get('03 • Ore and ingot samples')
if samples:
    for obj in list(samples.objects):
        if obj.name.startswith(('Ore sample', 'Finished ingot sample')):
            bpy.data.objects.remove(obj, do_unlink=True)
    if not samples.objects and not samples.children:
        bpy.data.collections.remove(samples)

spill = bpy.data.objects['Chamber spill']
spill.location.x = furnace.location.x
spill.location.z = .735
spill.rotation_euler = (Vector((furnace.location.x, -.8, .315)) - spill.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.fps = 30
scene.frame_start = 1
scene.frame_end = 96
for name, low, high in [('Moon • furnace coils', 3.1, 4.4), ('Moon • heated refractory', .65, .95)]:
    nodes = bpy.data.materials[name].node_tree
    strength = nodes.nodes.get('Principled BSDF').inputs['Emission Strength']
    for frame, value in [(1, low), (49, high), (97, low)]:
        strength.default_value = value
        strength.keyframe_insert(data_path='default_value', frame=frame, group='Heat pulse')
for frame, value in [(1, 8), (49, 13), (97, 8)]:
    spill.data.energy = value
    spill.data.keyframe_insert(data_path='energy', frame=frame, group='Heat pulse')
furnace['Heat preview'] = 'Soft heat cycle. Frames 1–96 at 30 fps. Emission and chamber light.'
scene.frame_set(32)
cam = scene.camera
cam.location = (2.8, -7, 4.7)
cam.rotation_euler = (Vector((.07, -.04, .57)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.ortho_scale = 4.38
scene.render.resolution_x = 1500
scene.render.resolution_y = 900
scene.render.filepath = str(Path(bpy.data.filepath).parent / 'MM_Furnace_and_Dock_Separated.png')
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)

def render_preview():
    bpy.ops.render.render(write_still=True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type in {'CONSOLE', 'VIEW_3D'}:
                area.type = 'VIEW_3D'
                view = area.spaces.active
                view.region_3d.view_perspective = 'CAMERA'
                view.shading.type = 'MATERIAL'
                view.shading.use_scene_lights = True
                view.overlay.show_overlays = False
    return None

bpy.app.timers.register(render_preview, first_interval=1)
print('Furnace and dock separated. Empty feed and output. Heat cycle frames 1–96.')
