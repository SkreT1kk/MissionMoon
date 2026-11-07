import bpy, json
from pathlib import Path

modules = Path('C:/Users/matve/ProjectUnity/MissionMoon/Assets/Modules')
scene = bpy.context.scene
scene.frame_set(1)
floor = bpy.data.objects.get('Studio floor')
if floor:
    bpy.data.objects.remove(floor, do_unlink=True)
def export_module(folder, group_name, root_name):
    output = modules / folder
    output.mkdir(parents=True, exist_ok=True)
    group = bpy.data.collections[group_name]
    root = bpy.data.objects[root_name]
    location = root.location.copy()
    original_selection = list(bpy.context.selected_objects)
    active = bpy.context.view_layer.objects.active
    materials = {}
    try:
        root.location = (0,0,0)
        bpy.context.view_layer.update()
        bpy.ops.object.select_all(action='DESELECT')
        for obj in group.objects:
            obj.select_set(True)
            if obj.type in {'MESH','CURVE'}:
                for mat in obj.data.materials:
                    if not mat or mat.name in materials:
                        continue
                    bs = mat.node_tree.nodes.get('Principled BSDF')
                    materials[mat.name] = dict(name=mat.name, color=list(mat.diffuse_color),
                        metallic=bs.inputs['Metallic'].default_value, roughness=bs.inputs['Roughness'].default_value,
                        emission=list(bs.inputs['Emission Color'].default_value),
                        emissionStrength=bs.inputs['Emission Strength'].default_value)
        bpy.context.view_layer.objects.active = root
        path = output / (folder + '.fbx')
        bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True,
            object_types={'MESH','EMPTY','OTHER'}, axis_forward='-Z', axis_up='Y',
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', use_mesh_modifiers=True,
            mesh_smooth_type='FACE', bake_anim=False, add_leaf_bones=False)
        (output / 'MaterialsSource.json').write_text(json.dumps({'materials':list(materials.values())}, indent=2), encoding='utf-8')
        print('EXPORTED', path, path.stat().st_size)
    finally:
        root.location = location
        bpy.ops.object.select_all(action='DESELECT')
        for obj in original_selection:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = active
export_module('MoonFurnace', '01 • Furnace', 'FURNACE_ROOT')
export_module('FurnaceDock', '02 • Charging dock', 'DOCK_ROOT')
scene.frame_set(32)
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)

def restore_view():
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

bpy.app.timers.register(restore_view, first_interval=1)
