"""Export only the visible saucer assembly; leave the Blender source unchanged."""
import bpy, math, json
from pathlib import Path
from mathutils import Matrix
OUT=Path('C:/Users/matve/ProjectUnity/MissionMoon/Assets/Modules/SupplySaucer')
OUT.mkdir(parents=True,exist_ok=True)
source_scene=bpy.context.scene;source_frame=source_scene.frame_current
if bpy.context.screen and bpy.context.screen.is_animation_playing:bpy.ops.screen.animation_cancel(restore_frame=False)
source_scene.frame_set(1);bpy.context.view_layer.update()
assembly=bpy.data.collections['MM-07 • Flight assembly']
sources=[o for o in assembly.objects if o.type in {'MESH','EMPTY'} and not o.hide_render]
original_root=bpy.data.objects['MM_07_SUPPLY_SAUCER']
original_parcel=bpy.data.objects['Supply parcel • drop demonstration']
names={o:o.name for o in sources}
for o in sources:o.name=names[o]+'__SOURCE'
export_scene=bpy.data.scenes.new('TEMP • FBX export');bpy.context.window.scene=export_scene
mapping={};materials={}
# Evaluate bevels before export, but preserve the iris shape keys.
bpy.context.window.scene=source_scene
depsgraph=bpy.context.evaluated_depsgraph_get()
for original in sources:
    if original.type=='MESH':
        if original.data.shape_keys:data=original.data.copy()
        else:data=bpy.data.meshes.new_from_object(original.evaluated_get(depsgraph),depsgraph=depsgraph)
    else:data=None
    clone=bpy.data.objects.new(names[original],data);export_scene.collection.objects.link(clone);mapping[original]=clone
    clone.rotation_mode=original.rotation_mode;clone.matrix_basis=original.matrix_basis.copy()
    if original.animation_data and original.animation_data.action and original!=original_parcel:
        clone.animation_data_create();clone.animation_data.action=original.animation_data.action.copy()
    if data and data.materials:
        for mat in data.materials:
            if not mat:continue
            bs=mat.node_tree.nodes.get('Principled BSDF') if mat.use_nodes else None
            materials[mat.name]={'name':mat.name,'color':list(mat.diffuse_color),
                'metallic':float(bs.inputs['Metallic'].default_value) if bs else 0,
                'roughness':float(bs.inputs['Roughness'].default_value) if bs else .5,
                'emission':list(bs.inputs['Emission Color'].default_value) if bs else [0,0,0,1],
                'emissionStrength':float(bs.inputs['Emission Strength'].default_value) if bs else 0,
                'opacity':next((float(n.inputs[0].default_value) for n in mat.node_tree.nodes if n.type=='MIX_SHADER'),1) if mat.use_nodes else 1}
for original,clone in mapping.items():
    if original.parent in mapping:clone.parent=mapping[original.parent]
    elif original.parent:clone.matrix_world=original.matrix_world.copy()

# Bullet simulations must be sampled explicitly to become portable FBX transform curves.
parcel=mapping[original_parcel];parcel.rotation_mode='QUATERNION'
for frame in range(1,361):
    source_scene.frame_set(frame);bpy.context.view_layer.update()
    parcel.matrix_world=original_parcel.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world.copy()
    parcel.keyframe_insert(data_path='location',frame=frame)
    parcel.keyframe_insert(data_path='rotation_quaternion',frame=frame)
    parcel.keyframe_insert(data_path='scale',frame=frame)

material_file=OUT/'SupplySaucer_Materials.json'
material_file.write_text(json.dumps({'materials':list(materials.values())},indent=2),encoding='utf-8')
bpy.context.window.scene=export_scene
export_scene.frame_start=1;export_scene.frame_end=360;export_scene.render.fps=30;export_scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
for obj in mapping.values():obj.select_set(True)
bpy.context.view_layer.objects.active=mapping[original_root]
path=OUT/'MM_07_SupplySaucer.fbx'
bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH','EMPTY'},
    global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    use_space_transform=True,bake_space_transform=False,use_mesh_modifiers=False,mesh_smooth_type='FACE',
    add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0,path_mode='AUTO')
report={'file':str(path),'objects':len(mapping),'meshes':sum(o.type=='MESH' for o in mapping.values()),
    'shape_key_meshes':sum(bool(o.data.shape_keys) for o in mapping.values() if o.type=='MESH'),
    'frames':360,'fps':30,'bytes':path.stat().st_size}
(OUT/'ExportReport.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
bpy.context.window.scene=source_scene;source_scene.frame_set(source_frame)
for obj in list(export_scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
bpy.data.scenes.remove(export_scene)
for original,name in names.items():original.name=name
print('FBX EXPORT COMPLETE:',report)
