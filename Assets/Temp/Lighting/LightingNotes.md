# Lunar lighting pass

Scope: surface lighting, cabin lights, cave readability, eclipse ambient, PC shadows and camera grading. Existing scene geometry, materials and palette retained. No packages installed.

Existing direction: cool grey regolith and navy shadows, ivory/orange equipment, cyan oxygen/methane accents. A separate art bible was not introduced.

## Restore point

Original scene, look profile, PC renderer/pipeline, quality settings and day/night script were copied to `Temp/lighting-restore-1794253635047`. That folder also contains the pre-pass tracked working changes as a binary Git patch. The original `LunarLook.asset` and PC pipeline assets were retained; the scene uses a new look profile and PC quality pipeline clone.

## Result

- Lighting depth: 3/5 before → 4/5 after. More distinct sunlight/shadow separation; warm cabin key and cooler instrument fill; local cave bounce reveals the floor and chamber surfaces.
- Cave readability: 3/5 after the fix pass. Kept a dark mineral chamber while lifting ground and ceiling detail; the methane/oxygen accents remain the focal points.
- Eclipse readability: 3/5 after the fix pass. Surface still darkens, terrain silhouettes and the warm cabin entrance remain visible.

These are subjective scores for the touched lighting, not a whole-game art review.

## Changes and verification

- Sun intensity 2.1 → 2.65, restrained warm tint. Earthshine 0.64 → 0.30.
- Day and eclipse use separate sky/equator/ground ambient colors with continuous blending by SunVisibility. Previously only the flat ambient property was animated while the scene used gradient ambient.
- ACES retained; mild color contrast/split toning, bloom 0.22 at threshold 1.25, vignette 0.14, high-quality SMAA.
- PC shadow atlas 2048 → 4096, additional shadow atlas 2048, shadow distance 50 → 85 m. Original Mobile pipeline is unchanged. This raises the PC shadow rendering budget; a full-playthrough FPS benchmark was not performed.
- Cabin overhead key and methane light cast soft shadows. Decorative fills remain unshadowed. One local cave fill was added below ground.
- Verified after a fresh Play Mode start: saved profile has five active overrides, camera post-processing is enabled, 4096/85 PC shadow settings are active, day SunVisibility=1 and eclipse SunVisibility=0 produce the configured ambient colors.
- Sampled mean absolute RGB delta in the ground/ship image area: before/after 9.56/255; new Volume on/off 10.71/255. Post-processing has a measurable visible effect.
- Final console: zero current errors or warnings. Editor returned to stopped Play Mode and original background-run setting.
- Screenshots: `before.png`, `after.png`, `comparison.png`, `eclipse.png`, `cabin.png`, `cave-final.png`. Comparison captures use a temporary 62-degree scene camera at a fixed viewpoint; no HUD is shown because the pass concerns scene lighting.

## References consulted

- `craft-game-floors/SKILL.md`, `references/scene-lighting.md`, `references/visual-scorecard.md`.
- `urp-postprocessing/SKILL.md`, `references/effect-reference.md`.
- [Unity 6.6 Volume framework](https://docs.unity.com/en-us/engine/6000.6/manual/post-processing-and-full-screen-effects/urp/volumes-landing-page).
- [Unity Bloom reference](https://docs.unity.com/en-us/engine/6000.0/manual/post-processing-and-full-screen-effects/urp/effect-list/bloom).
- Installed URP 17.6 source for shadow atlas/cascade properties. The requested shadow-document URL was unavailable, so API names were verified against the installed package.
