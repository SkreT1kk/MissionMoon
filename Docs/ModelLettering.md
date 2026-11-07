# Model lettering policy

Per user request, physical lettering is removed from models except the UFO (`Assets/Modules/SupplySaucer/`), which is preserved unchanged. Runtime HUD text and useful screen UI remain.

The station generator omits casing/brand lettering. The ingot body is rebuilt without its recessed Fe stamp. `ModelLetteringPostprocessor` clears only the known text meshes in ResourceKit imports, retaining mesh subasset identities used by existing hand/item prefabs. It leaves identification plates, status indicators and structural meshes intact. Source FBXs for the imported legacy equipment are retained; Unity performs this non-destructive cleanup on every import.

The exact suppressed mesh names are Battery label, CH4 label, Fill label, Oxygen label, Pressure label and Ingot mark, including Blender numeric suffixes. The postprocessor has no effect on the UFO, characters, rock geometry, animations, tablet UI or ship screens.
