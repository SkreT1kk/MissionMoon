# Supply Saucer

`MM_07_SupplySaucer.fbx` contains the saucer, eight iris blend shapes and a baked delivery animation.
Studio cameras, lights and the lunar platform are excluded.

Drag `SupplySaucer.prefab` into a scene for the configured URP materials and Animator.
`Supply_Delivery.anim` includes rotation, iris opening/closing, jet variation and the baked parcel drop.
The parcel motion is baked from Blender physics; FBX does not carry an interactive rigid-body simulation.
The delivery animation plays once. Materials are stored in `Materials/` and remapped on the FBX importer.
