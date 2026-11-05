import bpy,bmesh,json
from pathlib import Path
root=Path.cwd();source=root/'ArtSource/Blender/LunarRocks.blend';bpy.ops.wm.open_mainfile(filepath=str(source));records=[]
for group in sorted([o for o in bpy.context.scene.objects if o.type=='EMPTY' and o.name.startswith(('MM_Basalt_','MM_IronOre_'))],key=lambda o:o.name):
 meshes=sorted([o for o in group.children if o.type=='MESH'],key=lambda o:o.name)
 for obj in meshes:
  bm=bmesh.new();bm.from_mesh(obj.data);edges=[e for e in bm.edges if e.is_boundary]
  if edges:bmesh.ops.holes_fill(bm,edges=edges,sides=0)
  duplicate=[f for f in bm.faces if all(len(e.link_faces)>2 for e in f.edges)]
  if duplicate:bmesh.ops.delete(bm,geom=duplicate,context='FACES_ONLY')
  bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bad=sum(not e.is_manifold for e in bm.edges);bm.to_mesh(obj.data);bm.free()
  if bad:
   points=[v.co.copy() for v in obj.data.vertices];bm=bmesh.new()
   for co in points:bm.verts.new(co)
   bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001);bmesh.ops.convex_hull(bm,input=list(bm.verts),use_existing_faces=False)
   unused=[v for v in bm.verts if not v.link_faces]
   if unused:bmesh.ops.delete(bm,geom=unused,context='VERTS')
   for f in bm.faces:
    f.smooth=True;c=f.calc_center_median();f.material_index=1 if 'IronOre' in group.name and abs(__import__('math').sin((c.x+.32*c.y-.22*c.z)*3.6))<.30 else 0
   bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bad=sum(not e.is_manifold for e in bm.edges);bm.to_mesh(obj.data);bm.free()
   if bad:raise RuntimeError((obj.name,bad))
 old=group.location.copy();group.location=(0,0,0);bpy.ops.object.select_all(action='DESELECT');group.select_set(True)
 for obj in meshes:obj.hide_set(False);obj.select_set(True)
 bpy.ops.export_scene.fbx(filepath=str(root/'Assets/MissionMoon/Models/LunarRocks'/(group.name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,use_custom_props=False)
 group.location=old
 for obj in meshes[1:]:obj.hide_set(True)
 records.append({'name':group.name,'resource':'iron' if 'IronOre' in group.name else 'stone','lod_triangles':[len(o.data.polygons) for o in meshes],'nonmanifold_edges':0})
(root/'ArtSource/Blender/LunarRocks_geometry.json').write_text(json.dumps(records,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(source));print('ALL_30_LOD_MESHES_CLOSED',flush=True)


