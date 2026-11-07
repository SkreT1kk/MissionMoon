import bpy, math, random, os
from mathutils import Vector, noise

ROOT = r'C:\Users\danil\ProjectUnity\Misssion Moon'
OUT = os.path.join(ROOT, 'Assets', 'MissionMoon', 'Models', 'CaveRockKit')
os.makedirs(OUT, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
rocks = []
for variant in range(6):
    rng = random.Random(511 + variant * 79)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1)
    obj = bpy.context.object
    obj.name = 'CaveRock_%02d' % (variant + 1)
    shift = Vector((variant * 7.3, 13.4, -8.1))
    planes = [(Vector((rng.uniform(-1,1),rng.uniform(-1,1),rng.uniform(-1,1))).normalized(), rng.uniform(.61,.9)) for _ in range(5)]
    for v in obj.data.vertices:
        p = v.co.copy()
        n = noise.noise_vector(p * 2.0 + shift)
        p += n * .105
        p *= 1 + .09 * noise.noise(p * 4.7 + shift)
        # Broad fracture planes create broken ledges instead of lumpy spheres.
        for normal, distance in planes:
            excess = p.dot(normal) - distance
            if excess > 0: p -= normal * excess
        p.x *= rng.uniform(.995,1.005) * (1.04 + variant%3*.05)
        p.y *= .84 + variant%2*.16
        v.co = p
    dec = obj.modifiers.new('Rock face simplification','DECIMATE')
    dec.ratio = .62
    bpy.ops.object.modifier_apply(modifier=dec.name)
    bevel = obj.modifiers.new('Soft chipped edges','BEVEL')
    bevel.width = .018
    bevel.segments = 2
    bevel.limit_method = 'ANGLE'
    bevel.angle_limit = .62
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for face in obj.data.polygons: face.use_smooth = True
    split = obj.modifiers.new('Keep fracture creases','EDGE_SPLIT')
    split.split_angle = math.radians(43)
    bpy.ops.object.modifier_apply(modifier=split.name)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(65), island_margin=.025)
    bpy.ops.object.mode_set(mode='OBJECT')
    obj.location = ((variant%3)*2.8, (variant//3)*2.8, 0)
    rocks.append(obj)

size = 256
height=[]
for y in range(size):
    for x in range(size):
        p=Vector((x/size*8, y/size*8, .42))
        h=.5 + noise.noise(p)*.19 + noise.noise(p*3.1)*.065 + noise.noise(p*12)*.018
        height.append(h)
pixels=[]; normals=[]
for y in range(size):
    for x in range(size):
        i=y*size+x;h=height[i]
        value=.81 + h*.28
        pixels.extend((value,value,value,1))
        dx=height[y*size+(x+1)%size]-height[y*size+(x-1)%size]
        dy=height[((y+1)%size)*size+x]-height[((y-1)%size)*size+x]
        n=Vector((-dx*.85,-dy*.85,1)).normalized()
        normals.extend((n.x*.5+.5,n.y*.5+.5,n.z*.5+.5,1))
for name, data in [('CaveStone_Detail',pixels),('CaveStone_Normal',normals)]:
    image=bpy.data.images.new(name,width=size,height=size)
    image.colorspace_settings.name='Non-Color'
    image.pixels=data
    image.filepath_raw=os.path.join(OUT,name+'.png');image.file_format='PNG';image.save()
    image.pack()

material=bpy.data.materials.new('Cave stone • subdued violet basalt')
material.use_nodes=True
bsdf=material.node_tree.nodes.get('Principled BSDF')
bsdf.inputs['Base Color'].default_value=(.32,.27,.31,1)
bsdf.inputs['Roughness'].default_value=.88
tex=material.node_tree.nodes.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=8
bump=material.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.17;bump.inputs['Distance'].default_value=.035
material.node_tree.links.new(tex.outputs['Fac'],bump.inputs['Height'])
material.node_tree.links.new(bump.outputs['Normal'],bsdf.inputs['Normal'])
for obj in rocks: obj.data.materials.append(material)
bpy.ops.object.select_all(action='DESELECT')
for obj in rocks: obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,'CaveRockKit.fbx'),use_selection=True,object_types={'MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT,'ArtSource','Blender','CaveRockKit.blend'))
print('CAVE_ROCK_KIT_READY',[(o.name,len(o.data.polygons)) for o in rocks])
