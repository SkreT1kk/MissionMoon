using UnityEngine;

namespace MissionMoon
{
    public sealed class ShipRepair : MonoBehaviour
    {
        static readonly string[] Names = { "ЛЕВАЯ ОПОРА", "ПРАВАЯ ОПОРА", "ДВИГАТЕЛЬ И КРЫШКА", "БАЛЛОН", "КОРПУС" };
        MoonCrashDirector director;
        LunarEconomy economy;
        ShipCrashStates states;
        LineRenderer outline;
        Material material;
        readonly Vector3[] points = new Vector3[16];

        void Awake()
        {
            director = GetComponent<MoonCrashDirector>();
            economy = GetComponent<LunarEconomy>();
            states = director.crashStates;
            var marker = new GameObject("Repair • green outline");
            marker.transform.SetParent(transform, false);
            outline = marker.AddComponent<LineRenderer>();
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(.15f, 1f, .35f));
            outline.sharedMaterial = material;
            outline.useWorldSpace = true;
            outline.widthMultiplier = .012f;
            outline.positionCount = points.Length;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Clear();
        }

        public void Clear() { if (outline) outline.enabled = false; }

        public string TickRepair(RightHandInventory inventory, bool pressed)
        {
            Clear();
            if (!inventory) return "";
            var held = inventory.VisibleItem;
            if (!states || !held || held.supplyItem != SupplyItemId.Hammer || !economy.TryAim(3.2f, out var hit)) return "";
            int group = states.FindRepair(hit.transform, hit.point, out var bounds);
            if (group < 0 || states.IsRepaired(group)) return "";
            ShowOutline(bounds);
            if (pressed)
            {
                if (!economy.TrySpend(IronMaterial.Ingot, 1))
                {
                    economy.Notify("ДЛЯ РЕМОНТА НУЖЕН 1 СЛИТОК");
                    return Names[group] + " · НУЖЕН 1 СЛИТОК";
                }
                inventory.PlayRepairSwing();
                states.Repair(group);
                Clear();
                economy.Notify(Names[group] + " · ИСПРАВЛЕНО · " + states.RepairCount + "/5");
                return states.AllRepaired ? "КОРАБЛЬ ВОССТАНОВЛЕН" : "РЕМОНТ " + states.RepairCount + "/5";
            }
            return "ЛКМ — ПОЧИНИТЬ " + Names[group] + " · 1 СЛИТОК";
        }

        void ShowOutline(Bounds bounds)
        {
            bounds.Expand(.06f);
            Vector3 a = bounds.min, b = bounds.max;
            var c = new Vector3(a.x,a.y,b.z);
            var d = new Vector3(b.x,a.y,a.z);
            var up = Vector3.up * bounds.size.y;
            var path = new[] { a,c,new Vector3(b.x,a.y,b.z),d,a,a+up,c+up,c,c+up,b,
                new Vector3(b.x,a.y,b.z),b,d+up,d,d+up,a+up };
            path.CopyTo(points,0);
            outline.SetPositions(points);
            outline.enabled = true;
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
