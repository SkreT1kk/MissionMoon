# Supply saucer v3

Current file: `MM_07_SupplySaucer_v3.blend`.

- Iris sectors share continuous spiral boundaries; no openings between closed leaves.
- Iris aperture animation uses shape keys; it remains fully open for cargo release.
- Constant saucer rotation: 6 degrees/second, one revolution per minute.
- Lunar presentation platform and its rocks are removed from the scene.
- The orange parcel is an active rigid body, held until frame 60 and released on frame 61.
- After release it is independent of the rotating ship and falls with lunar gravity (1.62 m/s²).
- No ground plane or collision floor is present, so the parcel continues falling.
- The physics cache spans frames 1–360. Restart playback from frame 1 for a fresh simulation.

Frame 100 shows the parcel below the craft. Frame 169 shows the iris fully sealed.
`MM_07_v3_checks.json` records iris-boundary and physics verification results.
The studio collection contains only camera and lights, separate from the model.
