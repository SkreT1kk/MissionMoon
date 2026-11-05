# MM-07 Supply Saucer

Stylized airborne supply craft for Mission Moon. Warm ivory enamel, vermilion trim,
dark visor canopy and cyan hover nozzles match the astronaut palette.

- Source: `MM_07_SupplySaucer.blend` (Blender 5.2).
- Scene: `MM-07 | Supply Saucer`.
- Flight parts: collection `MM-07 • Flight assembly`, parent `MM_07_SUPPLY_SAUCER`.
- Studio, ground, camera and lights: separate presentation collection, excluded from a future game export.
- Approximate diameter: 7.2 m. Model axes: Z up, -Y forward. No landing gear.
- Cargo opening: approximately 2.2 m across, with an actual recessed interior.
- `Left cargo hatch • hinge` and `Right cargo hatch • hinge` have independent pivot transforms.
- `DROP_SPAWN • item release point` marks the centre of the release opening.

## Animation preview (30 fps)

Frames 1–35: doors closed. Frames 35–60: doors open. Frames 60–110: open for delivery.
Frames 110–140: doors close. Frame 75 is the saved delivery demonstration pose.
The orange parcel is a visual animation sample, not gameplay spawning logic.

Hero and underside renders are saved as PNG files in this directory.
Reproduce the base model using `Tools/build_supply_saucer.py` inside Blender.
The original startup scene is preserved as a separate scene.
