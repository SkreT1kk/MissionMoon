using System;
using UnityEditor;
using UnityEngine;

namespace MissionMoon.Editor
{
    public static class MedkitInstaller
    {
        const string Folder = "Assets/MissionMoon/Generated/Medkit";

        [MenuItem("Mission Moon/Install medkit")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Install the medkit outside Play Mode");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/MissionMoon/Generated", "Medkit");
            var catalog = AssetDatabase.LoadAssetAtPath<SupplyCatalog>("Assets/MissionMoon/Generated/SupplyShop/SupplyCatalog.asset");
            if (!catalog) throw new InvalidOperationException("Supply catalog not found");
            var shell = Material("Shell", new Color32(110, 146, 148, 255));
            var trim = Material("Trim", new Color32(39, 62, 73, 255));
            var white = Material("Medical symbol", new Color32(229, 228, 215, 255));
            var orange = Material("Latches", new Color32(212, 154, 100, 255));
            var root = new GameObject("Lunar Medkit");
            try
            {
                var model = new GameObject("Medical case");
                model.transform.SetParent(root.transform, false);
                Part(model.transform, "Case", new Vector3(0, .105f, 0), new Vector3(.28f, .19f, .095f), shell);
                Part(model.transform, "Rubber base", new Vector3(0, .018f, 0), new Vector3(.285f, .026f, .1f), trim);
                Part(model.transform, "Front panel", new Vector3(0, .108f, -.05f), new Vector3(.242f, .145f, .012f), trim);
                Part(model.transform, "Medical vertical", new Vector3(0, .108f, -.06f), new Vector3(.029f, .09f, .01f), white);
                Part(model.transform, "Medical horizontal", new Vector3(0, .108f, -.06f), new Vector3(.09f, .029f, .01f), white);
                Part(model.transform, "Left latch", new Vector3(-.085f, .182f, -.057f), new Vector3(.027f, .043f, .018f), orange);
                Part(model.transform, "Right latch", new Vector3(.085f, .182f, -.057f), new Vector3(.027f, .043f, .018f), orange);
                Part(model.transform, "Handle left", new Vector3(-.041f, .216f, 0), new Vector3(.016f, .044f, .026f), trim);
                Part(model.transform, "Handle right", new Vector3(.041f, .216f, 0), new Vector3(.016f, .044f, .026f), trim);
                Part(model.transform, "Handle grip", new Vector3(0, .238f, 0), new Vector3(.098f, .017f, .026f), trim);
                var item = root.AddComponent<CarryableItem>();
                item.displayName = "Аптечка"; item.supplyItem = SupplyItemId.Medkit; item.model = model;
                item.grip = new Vector3(0, .238f, 0);
                item.gripAxis = Vector3.right; item.palmDirection = Vector3.down;
                item.gripModel = catalog.Find(SupplyItemId.Battery).itemPrefab.gripModel;
                item.viewPosition = new Vector3(.29f, -.16f, .64f);
                item.heldEuler = new Vector3(0, 12, -8);
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0, .12f, 0); box.size = new Vector3(.29f, .25f, .105f);
                var body = root.AddComponent<Rigidbody>();
                body.useGravity = false; body.mass = .6f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/LunarMedkit.prefab");
                var product = catalog.Find(SupplyItemId.Medkit);
                if (product == null)
                {
                    product = new SupplyCatalog.Product { id = SupplyItemId.Medkit };
                    var products = catalog.products;
                    Array.Resize(ref products, products.Length + 1);
                    products[products.Length - 1] = product; catalog.products = products;
                }
                product.title = "Аптечка"; product.mark = "MED";
                product.description = "E — вылечить ноги и восстановить скорость. Одноразовая. Если ноги здоровы, не расходуется.";
                product.price = 1; product.payment = IronMaterial.Ingot;
                product.itemPrefab = prefab.GetComponent<CarryableItem>();
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static Material Material(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color; material.SetFloat("_Smoothness", .3f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }
    }
}
