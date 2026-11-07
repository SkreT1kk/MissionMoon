using UnityEditor;
using UnityEngine;

namespace MissionMoon.Editor
{
    // Keep source mesh IDs stable: held visuals and item prefabs reference these subassets.
    public sealed class ModelLetteringPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith("Assets/MissionMoon/Models/ResourceKit/", System.StringComparison.Ordinal)) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                string name = filter.name.Split('.')[0];
                if (name != "Battery label" && name != "CH4 label" && name != "Fill label" &&
                    name != "Oxygen label" && name != "Pressure label" && name != "Ingot mark") continue;
                if (filter.sharedMesh) filter.sharedMesh.Clear();
                if (filter.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
            }
        }
    }
}
