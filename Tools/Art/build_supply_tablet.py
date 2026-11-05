import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


project = Path(sys.argv[sys.argv.index('--') + 1])
art = project / 'ArtSource' / 'Blender'
assets = project / 'Assets' / 'MissionMoon' / 'Resources' / 'SupplyTablet'
art.mkdir(parents=True, exist_ok=True)
assets.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
device = bpy.data.collections.new('01 · Supply terminal')
hands = bpy.data.collections.new('02 · First person glove')
stage = bpy.data.collections.new('03 · Preview lights')
for collection in (device, hands, stage):
    scene.collection.children.link(collection)


def linear(value):
    return value / 12.92 if value <= .04045 else ((value + .055) / 1.055) ** 2.4


def material(name, hex_color, roughness=.55, emission=0):
    rgba = tuple(linear(int(hex_color[i:i+2], 16) / 255) for i in (0, 2, 4)) + (1,)
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = rgba
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = rgba
    shader.inputs['Roughness'].default_value = roughness
    shader.inputs['Emission Color'].default_value = rgba
    shader.inputs['Emission Strength'].default_value = emission
    return mat


cream = material('Tablet_Ivory', 'E6D8BC')
orange = material('Tablet_Orange', 'F49B4E')
rubber = material('Tablet_Graphite', '24323A', .76)
teal = material('Tablet_Teal', '345662')
metal = material('Tablet_Metal', 'A2ABB2', .42)
glass = material('Tablet_Glass', '0C252B', .38, .18)
led = material('Tablet_Led', '77E0C1', .42, .75)
fabric = material('Tablet_Suit', 'CEC8B7', .8)


def link(obj, collection):
    for owner in tuple(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def part(name, loc, dims, mat, bevel=.008, tilt=0, collection=device):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = link(bpy.context.object, collection)
    obj.name = name
    obj.dimensions = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler.y = math.radians(tilt)
    obj.data.materials.append(mat)
    mod = obj.modifiers.new('Rounded molding', 'BEVEL')
    mod.width = bevel
    mod.segments = 3
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    normal = obj.modifiers.new('Weighted normals', 'WEIGHTED_NORMAL')
    normal.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=normal.name)
    return obj


part('Molded ivory case', (0, .006, 0), (.638, .075, .387), cream, .028)
part('Rear shock plate', (0, .043, 0), (.601, .027, .352), teal, .014)
part('Front rubber gasket', (-.025, -.034, .011), (.543, .023, .325), rubber, .011)
part('Display glass', (-.025, -.045, .011), (.513, .013, .302), glass, .005)
for side in (-1, 1):
    for vertical in (-1, 1):
        part('Orange corner bumper', (side * .29, -.007, vertical * .176),
             (.077, .089, .049), orange, .014, side * vertical * 6)
    for z in (-.117, -.091, -.065):
        part('Recessed side rib', (side * .319, .001, z), (.013, .045, .014), rubber, .004)

part('Control spine', (.278, -.031, -.003), (.055, .025, .253), teal, .011)
part('Power key', (.278, -.049, .069), (.038, .017, .035), orange, .007, -5)
for z in (.018, -.025, -.068):
    part('Rubber shortcut key', (.278, -.049, z), (.041, .016, .025), rubber, .006)
for z in (.105, .121):
    part('Link lamp', (.278, -.045, z), (.023, .008, .006), led, .0025)
for x in (-.119, -.080, -.041, -.002, .037):
    part('Speaker slot', (x, -.034, -.169), (.028, .008, .005), teal, .002)
for x in (.095, .115, .135):
    part('Service stripe', (x, -.034, -.168), (.009, .009, .018), orange, .002, -20)
for x in (-.292, .291):
    for z in (-.131, .131):
        part('Fastener', (x, -.036, z), (.012, .008, .012), metal, .003)

part('Forearm', (-.269, -.002, -.287), (.116, .113, .208), fabric, .041, -24, hands)
part('Suit cuff', (-.233, .003, -.227), (.125, .117, .057), teal, .021, -24, hands)
part('Grip palm', (-.214, .021, -.216), (.098, .074, .099), fabric, .026, -14, hands)
for i, x in enumerate((-.242, -.214, -.186)):
    part('Padded finger', (x, -.036, -.196 - .003 * i), (.026, .047, .036),
         fabric, .010, -8, hands)
part('Grip thumb', (-.163, -.009, -.226), (.052, .055, .028), fabric, .012, -28, hands)

def bounds(obj):
    corners = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    return tuple((min(v[i] for v in corners), max(v[i] for v in corners)) for i in range(3))


def fit_contact(base, detail):
    # Trim the hidden overlap to make a matching seat while preserving the visible joint.
    if not all(a[0] < b[1] and b[0] < a[1] for a, b in zip(bounds(base), bounds(detail))):
        return
    bpy.context.view_layer.objects.active = base
    modifier = base.modifiers.new('Fitted seat', 'BOOLEAN')
    modifier.operation = 'DIFFERENCE'
    modifier.solver = 'EXACT'
    modifier.object = detail
    bpy.ops.object.modifier_apply(modifier=modifier.name)


bpy.context.view_layer.update()
housing = list(device.objects)
case = device.objects['Molded ivory case']
gasket = device.objects['Front rubber gasket']
spine = device.objects['Control spine']
for detail in housing:
    if detail != case:
        fit_contact(case, detail)
for detail in housing:
    if detail.name.startswith(('Display glass', 'Orange corner bumper')):
        fit_contact(gasket, detail)
    if detail.name.startswith(('Power key', 'Rubber shortcut key', 'Link lamp', 'Fastener')):
        fit_contact(spine, detail)
for sleeve_part in hands.objects:
    for detail in housing:
        fit_contact(sleeve_part, detail)
# Rebuild normals after cutting the fitted recesses.
for obj in (case, gasket, spine, *hands.objects):
    bpy.context.view_layer.objects.active = obj
    normal = obj.modifiers.new('Final weighted normals', 'WEIGHTED_NORMAL')
    normal.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=normal.name)



for name, location in (
    ('DisplayCenter', (-.025, -.0528, .011)),
    ('DisplayRight', (.224, -.0528, .011)),
    ('DisplayTop', (-.025, -.0528, .157)),
):
    marker = bpy.data.objects.new(name, None)
    marker.empty_display_size = .014
    marker.location = location
    device.objects.link(marker)


def point(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat('-Z', 'Y').to_euler()


for name, pos, power, size, color in (
    ('Softbox', (-1.0, -1.4, 1.7), 120, 1.3, (1, .88, .75)),
    ('Fill', (1, -.85, .35), 80, 1.25, (.65, .85, 1)),
    ('Rim', (.8, .5, 1.2), 95, .85, (1, .65, .35)),
):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy, data.size, data.color = power, size, color
    lamp = bpy.data.objects.new(name, data)
    stage.objects.link(lamp)
    lamp.location = pos
    point(lamp, (0, 0, 0))

camera = bpy.data.objects.new('Preview camera', bpy.data.cameras.new('Preview camera'))
stage.objects.link(camera)
camera.location = (.5, -1.85, .48)
camera.data.type = 'ORTHO'
camera.data.ortho_scale = .95
point(camera, (0, 0, -.037))
scene.camera = camera
scene.world = bpy.data.worlds.new('Slate backdrop')
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.038, .051, .068, 1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value = .6
scene.render.engine = 'CYCLES'
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 960, 640
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = 'AgX'

bpy.ops.object.select_all(action='DESELECT')
for obj in device.objects:
    obj.select_set(True)
bpy.context.view_layer.objects.active = device.objects.get('Molded ivory case')
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(art / 'SupplyTablet.blend'))

for obj in hands.objects:
    obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(assets / 'SupplyTablet.fbx'), use_selection=True,
                         object_types={'MESH', 'EMPTY'}, axis_forward='-Z', axis_up='Y',
                         bake_anim=False, add_leaf_bones=False, mesh_smooth_type='FACE')

scene.render.filepath = str(art / 'SupplyTablet_Preview.png')
bpy.ops.render.render(write_still=True)
