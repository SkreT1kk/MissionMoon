# Supply saucer revision 2

Open `MM_07_SupplySaucer_v2.blend` for the current blue version.

- Blue enamel replaces the red accents. Model lettering is removed.
- The visor canopy is compressed to 44% of its previous height above its mounting seal.
- Cargo hatch: eight curved, rigid iris leaves on eccentric pivots.
- Frames 1–35: closed. Frames 35–60: opening. Frames 60–110: fully open. Frames 110–140: closing.
- Cargo rays and blue spill light fade with aperture opening. They are off while closed.
- Four short blue jet plumes have a subtle repeating length variation.
- Frame 80 is the saved delivery demonstration pose. The parcel is only an animation example.
- The replaced flap mechanism is retained in a hidden archive collection.
- Hero, partially open iris and closed iris PNG renders accompany the Blender source.

Revisions are implemented in `Tools/update_supply_saucer_v2.py` and
`Tools/polish_supply_saucer_v2.py`, run in that order against the original saucer scene.
The studio collection is separate from the ship and should be excluded from game export.
Light and flame materials are authored for Blender; Unity will need its own VFX/material setup.
