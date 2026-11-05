# Lunar rocks — current cartoon style

Blender source: LunarRocks.blend. Created for Mission Moon, 5 November 2026.

- 6 basalt forms and 4 iron-ore forms with broad chips and softened edges.
- Matte blue-grey stone; large ochre inclusions identify iron ore.
- No granular albedo/normal textures are used in the current art direction.
- Three LOD meshes and a simplified collision mesh per Unity prefab.
- Current generator: Tools/Art/build_stylized_rocks.py.
- Tools/Art/build_lunar_rocks.py is the earlier realistic experiment, superseded by the cartoon style.
- Tools/Art/finalize_rock_caps.py checks and closes all LOD meshes after generation.

Unity prefabs: Assets/MissionMoon/Prefabs/LunarRocks.
Models/materials: Assets/MissionMoon/Models/LunarRocks.
Editor commands: Mission Moon > Rocks > Import Blender rock kit / Replace spheres in active scene.

193 field and route spheres were replaced; 31 are iron deposits. The two filter-trap stones
have new visuals with their original quest colliders and positions preserved.
LunarRock carries resource metadata (type, yield and an existing iron-chunk drop-model reference).
Mining input and extraction gameplay are not part of this asset change.
