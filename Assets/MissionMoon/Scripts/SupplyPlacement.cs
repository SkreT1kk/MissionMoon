using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    public sealed class SupplyPlacement : MonoBehaviour
    {
        RightHandInventory inventory;
        LunarEconomy economy;
        CarryableItem package;
        SupplyCatalog.Product product;
        GameObject ghost;
        LineRenderer outline;
        Material ghostMaterial;
        Vector3 point;
        Quaternion rotation;
        float yaw;
        bool valid;
        public bool Active => package != null;
        public string Hint { get; private set; } = "";

        void Awake()
        {
            inventory = GetComponent<RightHandInventory>();
            economy = FindAnyObjectByType<LunarEconomy>();
        }

        internal bool ReadInput(Keyboard keys, Mouse mouse, bool allowed)
        {
            bool wasActive = Active;
            if (!allowed || (Active && inventory.VisibleItem != package))
            {
                Cancel();
                return wasActive;
            }
            if (keys == null) return Active;
            if (Active && (keys.escapeKey.wasPressedThisFrame ||
                mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                Cancel();
                return true;
            }
            bool began = false;
            if (!Active && keys.eKey.wasPressedThisFrame)
            {
                var held = inventory.VisibleItem;
                var entry = held ? economy.Catalog.Find(held.supplyItem) : null;
                if (entry != null && entry.Placeable) { Begin(held, entry); began = true; }
            }
            if (!Active) return wasActive;
            if (keys.tKey.wasPressedThisFrame) yaw += 45;
            UpdatePreview();
            if (!began && keys.eKey.wasPressedThisFrame)
                TryPlace();
            return true;
        }

        void Begin(CarryableItem item, SupplyCatalog.Product entry)
        {
            GetComponent<AstronautPlayerVisual>().ForceFirstPerson();
            package = item;
            product = entry;
            inventory.CancelThrowCharge();
            yaw = transform.eulerAngles.y;
            ghost = new GameObject("Placement preview");
            outline = ghost.AddComponent<LineRenderer>();
            ghostMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            outline.sharedMaterial = ghostMaterial;
            outline.widthMultiplier = .012f;
            outline.useWorldSpace = false;
            var h = product.footprint * .5f;
            float top = product.footprint.y;
            var a = new Vector3(-h.x, 0, -h.z);
            var b = new Vector3(-h.x, 0, h.z);
            var c = new Vector3(h.x, 0, h.z);
            var d = new Vector3(h.x, 0, -h.z);
            var up = Vector3.up * top;
            var path = new[] { a, b, c, d, a, a + up, b + up, b, b + up, c + up,
                c, c + up, d + up, d, d + up, a + up };
            outline.positionCount = path.Length;
            outline.SetPositions(path);
        }

        void UpdatePreview()
        {
            var camera = economy.View.transform;
            valid = false;
            if (economy.TryAim(4, out var hit))
            {
                point = hit.point;
                rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0, yaw, 0);
                var platform = hit.collider.GetComponentInParent<PlacedSupply>();
                bool support = product.id == SupplyItemId.Platform
                    ? hit.collider == economy.Ground
                    : platform && platform.kind == SupplyItemId.Platform;
                valid = support && Vector3.Dot(hit.normal, Vector3.up) >= .94f;
                if (valid)
                {
                    Vector3 size = product.footprint;
                    Vector3 center = point + rotation * (Vector3.up * (size.y * .5f + .025f));
                    foreach (var collider in Physics.OverlapBox(center, size * .5f - Vector3.one * .01f,
                        rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (collider == hit.collider) continue;
                        valid = false;
                        break;
                    }
                    foreach (var offset in new[] { new Vector3(-.48f, 0, -.48f), new Vector3(.48f, 0, -.48f),
                        new Vector3(-.48f, 0, .48f), new Vector3(.48f, 0, .48f) })
                    {
                        var sample = point + rotation * Vector3.Scale(offset, size);
                        if (!hit.collider.Raycast(new Ray(sample + hit.normal * .3f, -hit.normal), out var corner, .6f) ||
                            Mathf.Abs(Vector3.Dot(corner.point - sample, hit.normal)) > .17f)
                            valid = false;
                    }
                }
            }
            else
            {
                point = camera.position + camera.forward * 3;
                rotation = Quaternion.Euler(0, yaw, 0);
            }
            ghost.transform.SetPositionAndRotation(point + Vector3.up * .015f, rotation);
            ghostMaterial.SetColor("_BaseColor", valid ? new Color(.3f, 1, .65f) : new Color(1, .3f, .2f));
            Hint = valid ? "E — ПОСТАВИТЬ · T — ПОВЕРНУТЬ · ESC / ПКМ — ОТМЕНА" :
                (product.id == SupplyItemId.Platform
                    ? "НУЖНО СВОБОДНОЕ РОВНОЕ МЕСТО · ESC / ПКМ — ОТМЕНА"
                    : "НУЖНА СВОБОДНАЯ ПЛОЩАДКА · ESC / ПКМ — ОТМЕНА");
        }

        internal bool TryPlace()
        {
            if (!Active || inventory.VisibleItem != package) return false;
            UpdatePreview();
            if (!valid) return false;
            var root = new GameObject(product.title);
            try
            {
                root.transform.SetPositionAndRotation(point + Vector3.up * .02f, rotation);
                var visual = new GameObject("Placed model");
                visual.transform.SetParent(root.transform, false);
                var content = Instantiate(product.placedModel ? product.placedModel : package.model, visual.transform);
                content.SetActive(true);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
                var bounds = new Bounds();
                bool first = true;
                foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
                {
                    var source = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                        var v = root.transform.InverseTransformPoint(filter.transform.TransformPoint(source.center + Vector3.Scale(source.extents, sign)));
                        if (first) { bounds = new Bounds(v, Vector3.zero); first = false; }
                        else bounds.Encapsulate(v);
                    }
                }
                if (!first)
                {
                    Vector3 size = product.footprint;
                    var scale = new Vector3(size.x / Mathf.Max(.01f, bounds.size.x),
                        size.y / Mathf.Max(.01f, bounds.size.y), size.z / Mathf.Max(.01f, bounds.size.z));
                    visual.transform.localScale = scale;
                    Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    foreach(var marker in visual.GetComponentsInChildren<Transform>(true))
                        if(marker.name=="FURNACE_ROOT"||marker.name=="DOCK_ROOT")
                        {
                            var origin=root.transform.InverseTransformPoint(marker.position);
                            // Coordinates were measured before applying the wrapper scale.
                            pivot.x=origin.x/Mathf.Max(.001f,scale.x);pivot.z=origin.z/Mathf.Max(.001f,scale.z);
                            break;
                        }
                    visual.transform.localPosition = -Vector3.Scale(pivot, scale);
                }
                var box = root.AddComponent<BoxCollider>();
                box.size = product.footprint;
                box.center = Vector3.up * product.footprint.y * .5f;
                if(product.id==SupplyItemId.Platform)
                    foreach(var marker in visual.GetComponentsInChildren<Transform>(true))
                        if(marker.name=="FURNACE_DOCK_ORIGIN")
                        {
                            float deck=root.transform.InverseTransformPoint(marker.position).y;
                            if(deck>.05f&&deck<product.footprint.y)
                            {box.size=new Vector3(product.footprint.x,deck,product.footprint.z);box.center=Vector3.up*deck*.5f;}
                            break;
                        }
                var station = root.AddComponent<PlacedSupply>();
                station.Initialize(product, economy);
                if (!inventory.ConsumeSelected(package)) { Destroy(root); return false; }
                economy.RegisterStructure(station);
                economy.Notify(product.title + " · УСТАНОВЛЕНО");
                Cancel();
                return true;
            }
            catch
            {
                Destroy(root);
                throw;
            }
        }

        internal void Cancel()
        {
            package = null;
            product = null;
            Hint = "";
            if (ghost) Destroy(ghost);
            if (ghostMaterial) Destroy(ghostMaterial);
            ghost = null;
        }

        void OnDisable() => Cancel();
    }
}
