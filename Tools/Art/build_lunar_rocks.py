"""Blender 5.2: original fractured rocks, packed PBR atlas, FBX LODs and source .blend.
Run: blender --background --python Tools/Art/build_lunar_rocks.py
"""
import bpy, bmesh, math, random, json
from pathlib import Path
from mathutils import Vector, noise

ROOT=Path(__file__).resolve().parents[2]
EXPORT=ROOT/'Assets/MissionMoon/Models/LunarRocks'
TEX=EXPORT/'Textures'; TEX.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'ArtSource/Blender'; SOURCE.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=8
scene.cycles.use_denoising=True
asset_collection=bpy.data.collections.new('Lunar rocks | production assets');scene.collection.children.link(asset_collection)
presentation=bpy.data.collections.new('Presentation | not exported');scene.collection.children.link(presentation)

def assign_collection(obj,collection):
    for c in list(obj.users_collection):c.objects.unlink(obj)
    collection.objects.link(obj)

def node(nodes,kind,name):
    n=nodes.new(kind);n.label=name;return n

def surface(name,iron=False):
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    mat.diffuse_color=(.24,.25,.26,1) if not iron else (.25,.18,.11,1)
    nt=mat.node_tree;nt.nodes.clear();ns=nt.nodes;link=nt.links.new
    coord=node(ns,'ShaderNodeTexCoord','Local rock coordinates')
    broad=node(ns,'ShaderNodeTexNoise','Stone strata');broad.inputs['Scale'].default_value=5.8;broad.inputs['Detail'].default_value=5;broad.inputs['Roughness'].default_value=.73;link(coord.outputs['Generated'],broad.inputs['Vector'])
    ramp=node(ns,'ShaderNodeValToRGB','Basalt colour variation');ramp.color_ramp.elements[0].position=.22;ramp.color_ramp.elements[0].color=(.070,.078,.090,1);ramp.color_ramp.elements[1].position=.8;ramp.color_ramp.elements[1].color=(.27,.28,.29,1)
    mid=ramp.color_ramp.elements.new(.51);mid.color=(.155,.165,.177,1) if not iron else (.145,.132,.112,1);link(broad.outputs['Fac'],ramp.inputs['Fac'])
    grain=node(ns,'ShaderNodeTexNoise','Fine chipped grain');grain.inputs['Scale'].default_value=115;grain.inputs['Detail'].default_value=3;grain.inputs['Roughness'].default_value=.7;link(coord.outputs['Generated'],grain.inputs['Vector'])
    colour=node(ns,'ShaderNodeMixRGB','Rock grain');colour.blend_type='MULTIPLY';colour.inputs[0].default_value=.34;link(ramp.outputs['Color'],colour.inputs[1]);link(grain.outputs['Fac'],colour.inputs[2])
    edges=node(ns,'ShaderNodeTexVoronoi','Fracture network');edges.feature='DISTANCE_TO_EDGE';edges.inputs['Scale'].default_value=4.2;link(coord.outputs['Generated'],edges.inputs['Vector'])
    thin=node(ns,'ShaderNodeMath','Hairline fractures');thin.operation='LESS_THAN';thin.inputs[1].default_value=.017;link(edges.outputs['Distance'],thin.inputs[0])
    cracks=node(ns,'ShaderNodeMixRGB','Dark seams');cracks.inputs[2].default_value=(.035,.041,.047,1);link(thin.outputs[0],cracks.inputs[0]);link(colour.outputs[0],cracks.inputs[1])
    mask=node(ns,'ShaderNodeValue','Ore mask');mask.outputs[0].default_value=0
    if iron:
        wide=node(ns,'ShaderNodeMath','Embedded iron veins');wide.operation='LESS_THAN';wide.inputs[1].default_value=.095;link(edges.outputs['Distance'],wide.inputs[0])
        gate=node(ns,'ShaderNodeMath','Discontinuous mineralisation');gate.operation='GREATER_THAN';gate.inputs[1].default_value=.38;link(broad.outputs['Fac'],gate.inputs[0])
        mask=node(ns,'ShaderNodeMath','Iron-only patches');mask.operation='MULTIPLY';link(wide.outputs[0],mask.inputs[0]);link(gate.outputs[0],mask.inputs[1])
    mineral=node(ns,'ShaderNodeValToRGB','Rust / dark metal variation');mineral.color_ramp.elements[0].position=.25;mineral.color_ramp.elements[0].color=(.10,.045,.018,1);mineral.color_ramp.elements[1].position=.75;mineral.color_ramp.elements[1].color=(.32,.14,.040,1)
    mm=mineral.color_ramp.elements.new(.54);mm.color=(.16,.175,.185,1);link(grain.outputs['Fac'],mineral.inputs[0])
    base=node(ns,'ShaderNodeMixRGB','Embedded ore colour');link(mask.outputs[0],base.inputs[0]);link(cracks.outputs[0],base.inputs[1]);link(mineral.outputs[0],base.inputs[2])
    metallic=node(ns,'ShaderNodeMath','Metal fraction');metallic.operation='MULTIPLY';metallic.inputs[1].default_value=.62;link(mask.outputs[0],metallic.inputs[0])
    rough=node(ns,'ShaderNodeMapRange','Rough stone / worn metal');rough.inputs['From Min'].default_value=0;rough.inputs['From Max'].default_value=1;rough.inputs['To Min'].default_value=.91;rough.inputs['To Max'].default_value=.49;link(mask.outputs[0],rough.inputs['Value'])
    height=node(ns,'ShaderNodeMixRGB','Pits and fissures');height.blend_type='SUBTRACT';height.inputs[0].default_value=.48;link(grain.outputs['Fac'],height.inputs[1]);link(thin.outputs[0],height.inputs[2])
    bump=node(ns,'ShaderNodeBump','Baked granular surface');bump.inputs['Strength'].default_value=.6;bump.inputs['Distance'].default_value=.030;link(height.outputs[0],bump.inputs['Height'])
    bs=node(ns,'ShaderNodeBsdfPrincipled','Rock PBR');link(base.outputs[0],bs.inputs['Base Color']);link(metallic.outputs[0],bs.inputs['Metallic']);link(rough.outputs[0],bs.inputs['Roughness']);link(bump.outputs[0],bs.inputs['Normal'])
    packed=node(ns,'ShaderNodeCombineXYZ','R metallic / G roughness / B ore');link(metallic.outputs[0],packed.inputs[0]);link(rough.outputs[0],packed.inputs[1]);link(mask.outputs[0],packed.inputs[2])
    emit=node(ns,'ShaderNodeEmission','Atlas baking only');emit.inputs['Strength'].default_value=1
    out=node(ns,'ShaderNodeOutputMaterial','Output');link(bs.outputs[0],out.inputs[0])
    target=node(ns,'ShaderNodeTexImage','Atlas bake target');ns.active=target
    return {'material':mat,'out':out,'pbr':bs,'emit':emit,'base':base,'packed':packed,'target':target}

materials=[surface('MM_Basalt_Surface'),surface('MM_IronOre_Surface',True)]
variants=[
    ('MM_Basalt_A',(1.35,1.02,.94),301),('MM_Basalt_B',(1.55,.95,.57),509),
    ('MM_Basalt_C',(.95,1.0,1.3),713),('MM_Basalt_D',(1.3,.83,.8),919),
    ('MM_Basalt_E',(1.15,1.1,1.0),1121),('MM_Basalt_F',(1.35,.72,.54),1327),
    ('MM_IronOre_A',(1.35,1.05,.82),1523),('MM_IronOre_B',(1.05,.9,1.12),1723),
    ('MM_IronOre_C',(1.6,.95,.66),1931),('MM_IronOre_D',(1.3,.83,.95),2137)]
objects=[]
for name,scale,seed in variants:
    rng=random.Random(seed);bm=bmesh.new();bmesh.ops.create_icosphere(bm,subdivisions=3,radius=1)
    offset=Vector((rng.uniform(-20,20),rng.uniform(-20,20),rng.uniform(-20,20)))
    for v in bm.verts:
        p=v.co.copy();n=noise.noise_vector(p*1.75+offset);f=noise.fractal(p*2.3+offset,1,2,3)
        v.co=p*(1+.20*f)+n*.13;v.co.x+=.12*v.co.z;v.co.y+=.06*math.sin(v.co.z*3)
    # Broad fracture planes create actual broken geometry, not a deformed UV sphere.
    for j in range(7):
        a=j*2.399963+seed*.03
        normal=Vector((math.cos(a),math.sin(a),rng.uniform(-.45,.65))).normalized()
        cutoff=rng.uniform(.67,.94)
        result=bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,plane_co=normal*cutoff,plane_no=normal,clear_outer=True,clear_inner=False)
        boundary=[e for e in bm.edges if e.is_boundary]
        if boundary:bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
    bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,plane_co=(0,0,-.70),plane_no=(0,0,-1),clear_outer=True)
    boundary=[e for e in bm.edges if e.is_boundary]
    if boundary:bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
    # Reconstruct a clean convex fracture shell. Cutting a noisy triangulated surface directly
    # can leave folded cap polygons, despite still having manifold edge connectivity.
    points=[v.co.copy() for v in bm.verts];bm.free();bm=bmesh.new()
    for p in points:bm.verts.new(p)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00005)
    bmesh.ops.convex_hull(bm,input=list(bm.verts),use_existing_faces=False)
    unused=[v for v in bm.verts if not v.link_faces]
    if unused:bmesh.ops.delete(bm,geom=unused,context='VERTS')
    bmesh.ops.dissolve_limit(bm,angle_limit=.006,verts=[],edges=list(bm.edges),use_dissolve_boundaries=False)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));me=bpy.data.meshes.new(name);bm.to_mesh(me);bm.free()
    o=bpy.data.objects.new(name+'_LOD0',me);asset_collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
    bevel=o.modifiers.new('Worn fracture edges','BEVEL');bevel.width=.028;bevel.segments=1;bevel.affect='EDGES';bevel.limit_method='ANGLE';bevel.angle_limit=math.radians(24);bpy.ops.object.modifier_apply(modifier=bevel.name)
    sub=o.modifiers.new('Surface tessellation','SUBSURF');sub.subdivision_type='SIMPLE';sub.levels=2;bpy.ops.object.modifier_apply(modifier=sub.name)
    for v in o.data.vertices:
        p=v.co.copy();f=noise.fractal(p*12+offset,1,2,3);v.co+=v.normal*(f*.004)
        v.co.x*=scale[0];v.co.y*=scale[1];v.co.z*=scale[2]
    lowest=min(v.co.z for v in o.data.vertices)
    for v in o.data.vertices:v.co.z-=lowest
    tri=o.modifiers.new('Export triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=tri.name)
    for p in o.data.polygons:p.use_smooth=True
    o.data.set_sharp_from_angle(angle=math.radians(42))
    o.data.materials.append(materials[1 if 'IronOre' in name else 0]['material'])
    objects.append(o);o.select_set(False)
    print('GEOMETRY',name,len(o.data.polygons),'triangles',flush=True)

# Pack all ten UV sets together, so every LOD shares just one 2K PBR atlas.
bpy.ops.object.select_all(action='DESELECT')
for o in objects:o.select_set(True)
for o in objects:
    bm=bmesh.new();bm.from_mesh(o.data);bm.normal_update()
    def region(face):
        axis=max(range(3),key=lambda j:abs(face.normal[j]))
        return axis*2+(1 if face.normal[axis]>0 else 0)
    for edge in bm.edges:edge.seam=len(edge.link_faces)!=2 or region(edge.link_faces[0])!=region(edge.link_faces[1])
    bm.to_mesh(o.data);bm.free()
bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=.002)
bpy.ops.uv.pack_islands(rotate=True,scale=True,margin=.002,margin_method='FRACTION')
bpy.ops.object.mode_set(mode='OBJECT')

def bake(mode,file_name):
    image=bpy.data.images.new(file_name,width=2048,height=2048,alpha=False)
    image.colorspace_settings.name='sRGB' if mode=='albedo' else 'Non-Color'
    for data in materials:
        nt=data['material'].node_tree;nt.nodes.active=data['target'];data['target'].image=image
        for link in list(data['out'].inputs[0].links):nt.links.remove(link)
        if mode=='normal':nt.links.new(data['pbr'].outputs[0],data['out'].inputs[0])
        else:
            for link in list(data['emit'].inputs[0].links):nt.links.remove(link)
            nt.links.new(data['base' if mode=='albedo' else 'packed'].outputs[0],data['emit'].inputs[0]);nt.links.new(data['emit'].outputs[0],data['out'].inputs[0])
    print('BAKING',mode,flush=True)
    bpy.ops.object.bake(type='NORMAL' if mode=='normal' else 'EMIT',use_clear=True,margin=6,normal_space='TANGENT')
    image.filepath_raw=str(TEX/file_name);image.file_format='PNG';image.save();image.pack()
    return image

albedo=bake('albedo','LunarRock_Albedo.png')
normal=bake('normal','LunarRock_Normal.png')
mask=bake('packed','LunarRock_MetalRoughOre.png')
# Preview the same baked maps that will be used in Unity.
for data in materials:
    nt=data['material'].node_tree;ns=nt.nodes
    for n in [data['pbr'].inputs['Base Color'],data['pbr'].inputs['Normal'],data['pbr'].inputs['Metallic'],data['pbr'].inputs['Roughness'],data['out'].inputs[0]]:
        for link in list(n.links):nt.links.remove(link)
    colour=ns.new('ShaderNodeTexImage');colour.image=albedo;nt.links.new(colour.outputs['Color'],data['pbr'].inputs['Base Color'])
    nm=ns.new('ShaderNodeTexImage');nm.image=normal;mapper=ns.new('ShaderNodeNormalMap');nt.links.new(nm.outputs['Color'],mapper.inputs['Color']);nt.links.new(mapper.outputs['Normal'],data['pbr'].inputs['Normal'])
    pk=ns.new('ShaderNodeTexImage');pk.image=mask;sep=ns.new('ShaderNodeSeparateXYZ');nt.links.new(pk.outputs['Color'],sep.inputs[0]);nt.links.new(sep.outputs[0],data['pbr'].inputs['Metallic']);nt.links.new(sep.outputs[1],data['pbr'].inputs['Roughness']);nt.links.new(data['pbr'].outputs[0],data['out'].inputs[0])

audit=[]
for i,o in enumerate(objects):
    name=variants[i][0];root=bpy.data.objects.new(name,None);asset_collection.objects.link(root);o.parent=root;lods=[o]
    for level,ratio in [(1,.25),(2,.065)]:
        low=o.copy();low.data=o.data.copy();low.name=name+'_LOD'+str(level);asset_collection.objects.link(low);low.parent=root
        bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
        dec=low.modifiers.new('Distance LOD reduction','DECIMATE');dec.ratio=ratio;dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
        low.hide_render=True;low.hide_set(True);lods.append(low)
    root['resource']='iron' if 'IronOre' in name else 'stone';root['variant']=name
    bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
    for lod in lods:lod.hide_set(False);lod.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(EXPORT/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,use_custom_props=False)
    for lod in lods[1:]:lod.hide_set(True)
    root.location=((i%5-2)*3.2,(i//5-.5)*3.5,0)
    bm=bmesh.new();bm.from_mesh(o.data);nonmanifold=sum(not e.is_manifold for e in bm.edges);bm.free()
    audit.append({'name':name,'resource':root['resource'],'lod_triangles':[len(x.data.polygons) for x in lods],'nonmanifold_edges':nonmanifold,'bounds':[list(o.bound_box[0]),list(o.bound_box[6])]})
    bpy.ops.object.text_add(location=(root.location.x,root.location.y-1.33,.015));text=bpy.context.object;text.name='Label '+name;text.data.body=name.replace('MM_','').replace('_',' ');text.data.align_x='CENTER';text.data.size=.22;assign_collection(text,presentation)

(SOURCE/'LunarRocks_geometry.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
# Neutral studio presentation for assessing silhouette and mineral veins.
def simple_mat(name,col):
    m=bpy.data.materials.new(name);m.diffuse_color=(*col,1);m.use_nodes=True;m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*col,1);return m
bpy.ops.mesh.primitive_plane_add(size=200);ground=bpy.context.object;ground.name='Studio ground';ground.data.materials.append(simple_mat('Studio charcoal',(.045,.055,.065)));assign_collection(ground,presentation)
for loc,power,size in [((-4,-6,12),2400,8),((5,4,8),2000,7),((-10,4,5),1100,6)]:
    bpy.ops.object.light_add(type='AREA',location=loc);lamp=bpy.context.object;lamp.data.energy=power;lamp.data.size=size;lamp.rotation_euler=(Vector((0,0,.5))-lamp.location).to_track_quat('-Z','Y').to_euler();assign_collection(lamp,presentation)
bpy.ops.object.camera_add(location=(8,-14,16));camera=bpy.context.object;camera.rotation_euler=(Vector((0,0,.3))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=18.7;scene.camera=camera;assign_collection(camera,presentation)
scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.4,.47,.57,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.4
scene.render.resolution_x=1600;scene.render.resolution_y=1050;scene.render.resolution_percentage=100;scene.cycles.samples=48;scene.view_settings.view_transform='AgX'
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL'
bpy.ops.object.select_all(action='DESELECT');objects[6].select_set(True);bpy.context.view_layer.objects.active=objects[6]
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'LunarRocks.blend'))
scene.render.filepath=str(SOURCE/'LunarRocks_Preview.png');bpy.ops.render.render(write_still=True)
print('LUNAR_ROCKS_COMPLETE',json.dumps(audit),flush=True)
