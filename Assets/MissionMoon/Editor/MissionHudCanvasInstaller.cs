using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MissionMoon.Editor
{
    // One-time migration from a runtime-only HUD to editable Canvas objects.
    [InitializeOnLoad]
    public static class MissionHudCanvasInstaller
    {
        const string Folder = "Assets/MissionMoon/Generated";
        const string PrefabPath = Folder + "/Mission HUD.prefab";

        static MissionHudCanvasInstaller()
        {
            EditorApplication.delayCall += InstallIfMissing;
            EditorApplication.delayCall += RepairSavedHud;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.delayCall += InstallIfMissing;
                    EditorApplication.delayCall += RepairSavedHud;
                }
            };
        }

        static void RepairSavedHud()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var director = Object.FindAnyObjectByType<MoonCrashDirector>();
            if (director && director.status)
            {
                var hud = director.status.GetComponentInParent<Canvas>().GetComponentInChildren<MissionHud>(true);
                if (hud && hud.RestoreOxygenFillOrder())
                {
                    EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
                    EditorSceneManager.SaveScene(hud.gameObject.scene);
                    Debug.Log("[Mission Moon] Oxygen fill restored above the battery background.");
                }
            }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)) return;
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                if (prefab.GetComponent<MissionHud>().RestoreOxygenFillOrder())
                    PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        static void InstallIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)) return;
            var director = Object.FindAnyObjectByType<MoonCrashDirector>();
            if (director && director.gameObject.scene.path == "Assets/MissionMoon/Scenes/MoonCrash_Intro.unity")
                Install();
        }

        [MenuItem("Mission Moon/Save HUD in Canvas")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var director = Object.FindAnyObjectByType<MoonCrashDirector>();
            if (!director || !director.status) return;
            var canvas = director.status.GetComponentInParent<Canvas>();
            if (!canvas) return;

            var hud = MissionHud.Create(director.status);
            if (!AssetDatabase.Contains(hud.RingTexture))
            {
                hud.RingTexture.name = "HUD Ring";
                hud.RingSprite.name = "HUD Ring Sprite";
                string texturePath = AssetDatabase.GenerateUniqueAssetPath(Folder + "/HUD Ring.asset");
                AssetDatabase.CreateAsset(hud.RingTexture, texturePath);
                AssetDatabase.AddObjectToAsset(hud.RingSprite, hud.RingTexture);
            }

            Group(hud.transform, "Oxygen", new[] { "Tank shell", "Tank cap", "Tank interior", "Tank fill",
                "Oxygen title", "Oxygen value", "Suit status" });
            Group(hud.transform, "Controls and prompts", new[] { "Controls", "Hatch control", "Interaction" });
            Group(hud.transform, "Body status", new[] { "Astronaut body status" });
            Group(hud.transform, "Mission", new[] { "Mission ring", "Mission number", "Mission title", "Current step" });
            Group(hud.transform, "Compass", new[] { "Compass baseline", "Compass tick", "Heading index", "Heading", "Capsule bearing" });
            Group(hud.transform, "Inventory", new[] { "Slot 1", "Slot 2", "Slot 3", "Slot item 1", "Slot item 2",
                "Slot item 3", "Slot key 1", "Slot key 2", "Slot key 3", "Filter cartridge", "Solar panel inventory" });

            var player = director.player.GetComponent<FirstPersonPlayer>();
            player.CreateJumpMeter(canvas);
            hud.gameObject.SetActive(true);
            EditorUtility.SetDirty(hud);
            EditorUtility.SetDirty(player);
            PrefabUtility.SaveAsPrefabAsset(hud.gameObject, PrefabPath);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            EditorSceneManager.SaveScene(director.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Mission Moon] HUD saved in Canvas. Edit its groups and RectTransforms outside Play Mode.");
        }

        static void Group(Transform root, string name, string[] members)
        {
            if (root.Find(name)) return;
            var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            group.SetParent(root, false);
            group.anchorMin = Vector2.zero;
            group.anchorMax = Vector2.one;
            group.offsetMin = group.offsetMax = Vector2.zero;
            // Matching full-size parent rects preserves every child's existing anchors and offsets.
            var children = new Transform[root.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = root.GetChild(i);
            foreach (var child in children)
            {
                if (System.Array.IndexOf(members, child.name) >= 0)
                    child.SetParent(group, false);
            }
        }
    }
}
