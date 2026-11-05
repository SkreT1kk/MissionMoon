"""Current art direction: clean cartoon rocks, broad fractures, soft edges, no noisy textures.
Run with Blender --background --python Tools/Art/build_stylized_rocks.py
"""
import bpy,bmesh,math,json
from pathlib import Path
from mathutils import noise
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'ArtSource/Blender';EXPORT=ROOT/'Assets/MissionMoon/Models/LunarRocks'
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'LunarRocks.blend'))
scene=bpy.context.scene
def material(name,col,rough,metal):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True;m.node_tree.nodes.clear()
    p=m.node_tree.nodes.new('ShaderNodeBsdfPrincipled');p.inputs['Base Color'].default_value=(*col,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    out=m.node_tree.nodes.new('ShaderNodeOutputMaterial');m.node_tree.links.new(p.outputs[0],out.inputs['Surface']);m.diffuse_color=(*col,1);return m
stone=material('MM_Stylized_Basalt',(.18,.235,.285),.90,.015)
ore=material('MM_Stylized_Iron',(.46,.245,.080),.80,.12)
roots=[o for o in scene.objects if o.type=='EMPTY' and o.name.startswith(('MM_Basalt_','MM_IronOre_'))]
audit=[]
for root in sorted(roots,key=lambda o:o.name):
    lod0=next(c for c in root.children if c.name.endswith('_LOD0'))
    for child in list(root.children):
        if child!=lod0:bpy.data.objects.remove(child,do_unlink=True)
    bm=bmesh.new()
    for v in lod0.data.vertices:bm.verts.new(v.co)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0001)
    bmesh.ops.convex_hull(bm,input=list(bm.verts),use_existing_faces=False)
    unused=[v for v in bm.verts if not v.link_faces]
    if unused:bmesh.ops.delete(bm,geom=unused,context='VERTS')
    bmesh.ops.dissolve_limit(bm,angle_limit=math.radians(6),verts=[],edges=list(bm.edges),use_dissolve_boundaries=False)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    me=bpy.data.meshes.new(root.name+' cartoon mesh');bm.to_mesh(me);bm.free();lod0.data=me
    bpy.ops.object.select_all(action='DESELECT');lod0.hide_set(False);lod0.select_set(True);bpy.context.view_layer.objects.active=lod0
    bevel=lod0.modifiers.new('Soft cartoon chipped edges','BEVEL');bevel.width=.052;bevel.segments=2;bevel.limit_method='ANGLE';bevel.angle_limit=math.radians(22);bpy.ops.object.modifier_apply(modifier=bevel.name)
    for p in me.polygons:p.use_smooth=True
    me.set_sharp_from_angle(angle=math.radians(58));me.materials.append(stone)
    iron='IronOre' in root.name
    if iron:
        me.materials.append(ore)
        for p in me.polygons:
            c=p.center
            band=math.sin((c.x+.32*c.y-.22*c.z)*3.6)+.22*noise.noise(c*1.7)
            p.material_index=1 if abs(band)<.30 else 0
    tri=lod0.modifiers.new('Clean export triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=tri.name)
    lods=[lod0]
    for level,ratio in [(1,.48),(2,.20)]:
        low=lod0.copy();low.data=lod0.data.copy();low.name=root.name+'_LOD'+str(level);lod0.users_collection[0].objects.link(low);low.parent=root
        bpy.context.view_layer.objects.active=low
        dec=low.modifiers.new('Simplified distant silhouette','DECIMATE');dec.ratio=ratio;dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
        low.hide_render=True;lods.append(low)
    previous=root.location.copy();root.location=(0,0,0)
    bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
    for o in lods:o.hide_set(False);o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(EXPORT/(root.name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,use_custom_props=False)
    root.location=previous
    for o in lods[1:]:o.hide_set(True)
    bm=bmesh.new();bm.from_mesh(lod0.data);bad=sum(not e.is_manifold for e in bm.edges);bm.free()
    audit.append({'name':root.name,'resource':'iron' if iron else 'stone','lod_triangles':[len(o.data.polygons) for o in lods],'nonmanifold_edges':bad})
scene.cycles.samples=16;scene.render.resolution_x=1400;scene.render.resolution_y=920
scene.render.filepath=str(SOURCE/'LunarRocks_Preview.png')
(SOURCE/'LunarRocks_geometry.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'LunarRocks.blend'))
bpy.ops.render.render(write_still=True)
print('STYLIZED_ROCKS_DONE',json.dumps(audit),flush=True)
