# Astronaut boy — first 3D version

Based on `Art/Concepts/Astronaut_Concept_v2_Boy.png`. This is a stylized manual
reconstruction using the reproducible Blender script in `Tools/build_astronaut_boy.py`.
It is not an exact conversion of the drawing.

- `AstronautBoy.blend`: editable meshes, named parts, materials, 16-bone skeleton and studio.
- `AstronautBoy_Preview.png`: actual render of the model, not AI concept artwork.
- Unity FBX and prefab: `Assets/MissionMoon/Characters/AstronautBoy/`.
- Model height: approximately 1.95 m including the oversized helmet; body much shorter.
- Blender front: -Y, up: Z. FBX export converts to Unity axes.
- The closed helmet uses an opaque blue visor. The suit has individually modeled
  glove fingers, rounded boots, and a hose seated in chest and backpack fittings.
- The suit parts remain editable as separate meshes in Blender.
  The FBX combines them into one skinned mesh with separate material slots.
- Rigid per-segment skin weights; a starting rig for stylized pose work.

The Blender Actions and FBX contain four in-place clips. `Walk` and `Float` loop in Unity.
`Jump` runs from anticipation through the airborne pose, and `Land` begins at
that pose, absorbs the impact and returns to neutral. `Float` continues limb movement
during thrust and extended airtime. Gameplay supplies translation
and jump height. The clips are available under the FBX in the Project window.
The model is imported as a separate visual prefab; the first-person
controller and collider are not replaced. Check deformation and proportions before
building gameplay animation. Studio camera, floor and lights are excluded from FBX.

Rebuild using Blender in background mode with `--python Tools/build_astronaut_boy.py`.
Then run Unity menu `Mission Moon/Import astronaut boy` to build URP materials/prefab.
