using System.Linq;
using TMPro;
using UnityEngine;

namespace MissionMoon
{
    public sealed class ChargingStation : MonoBehaviour
    {
        const float BatteryEnergy = 25;
        const float BatteryChargeRate = 2;
        readonly CarryableItem[] batteries = new CarryableItem[2];
        readonly Transform[] mounts = new Transform[2];
        readonly GameObject[] visuals = new GameObject[2];
        readonly GameObject[] visualSources = new GameObject[2];
        readonly TextMeshProUGUI[] batteryLabels = new TextMeshProUGUI[2];
        readonly UnityEngine.UI.Image[] batteryBars = new UnityEngine.UI.Image[2];
        TextMeshProUGUI reserve, rates;
        UnityEngine.UI.Image reserveBar;
        public PowerDevice Device { get; private set; }
        LunarPowerNetwork network;
        TMP_FontAsset font;
        public CarryableItem BatteryAt(int index) => batteries[index];
        internal void RestoreBattery(int index, CarryableItem battery)
        { batteries[index] = battery; battery.Store(transform); UpdateVisual(index); }

        internal void Initialize(PowerDevice device, LunarPowerNetwork owner, TMP_FontAsset typeface)
        {
            Device = device;
            network = owner;
            font = typeface;
            var all = GetComponentsInChildren<Transform>(true);
            var socket = all.FirstOrDefault(t => t.name == "MM_PowerSocket");
            if (!socket) throw new System.InvalidOperationException("Charging station has no power socket");
            var input = socket.gameObject.AddComponent<PowerPort>();
            input.Initialize(device, PowerPortDirection.Input, "СТАНЦИЯ · ВХОД ОТ ПАНЕЛИ");
            var inputLocal = transform.InverseTransformPoint(input.Position);
            for (int i = 0; i < 3; i++)
                owner.AddPort(device, transform.TransformPoint(new Vector3(-Mathf.Abs(inputLocal.x) + .025f,
                    .49f + i * .27f, inputLocal.z)), -transform.right, PowerPortDirection.Output, "СТАНЦИЯ · ВЫХОД " + (i + 1));
            for (int i = 0; i < 2; i++)
            {
                mounts[i] = all.Single(t => t.name == "BatteryDock_" + (i == 0 ? "A" : "B"));
                var target = new GameObject("Battery slot " + (i + 1));
                target.transform.SetParent(transform, false);
                var local = transform.InverseTransformPoint(mounts[i].position);
                local.y = .40f;
                local.z = -GetComponent<PlacedSupply>().footprint.z * .5f - .035f;
                target.transform.localPosition = local;
                var dock = target.AddComponent<BatteryDock>();
                dock.station = this;
                dock.index = i;
                var sphere = target.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.radius = .13f;
            }
            var demo = all.FirstOrDefault(t => t.name == "ScreenDemo");
            if (demo) demo.gameObject.SetActive(false);
            BuildScreen(all);
        }

        public bool Insert(int index, CarryableItem battery, RightHandInventory inventory)
        {
            if (index < 0 || index >= 2 || batteries[index] || !battery || battery.supplyItem != SupplyItemId.Battery) return false;
            if (!inventory.TransferSelectedTo(battery, transform)) return false;
            batteries[index] = battery;
            if (battery.charge >= .99f && network) network.GetComponent<MoonCrashDirector>()?.RecordChargedBattery();
            UpdateVisual(index);
            return true;
        }

        public bool Take(int index, RightHandInventory inventory)
        {
            if (index < 0 || index >= 2 || !batteries[index] || !inventory.ReceiveStoredItem(batteries[index])) return false;
            batteries[index] = null;
            ClearVisual(index);
            return true;
        }

        internal string InteractDock(int index, bool pressed, RightHandInventory inventory)
        {
            var battery = batteries[index];
            if (battery)
            {
                if (pressed && !Take(index, inventory)) return "ИНВЕНТАРЬ ПОЛОН · ОСВОБОДИТЕ СЛОТ";
                return $"E — ЗАБРАТЬ АККУМУЛЯТОР · {battery.charge * 100:0}%";
            }
            var held = inventory.VisibleItem;
            if (!held || held.supplyItem != SupplyItemId.Battery) return "СЛОТ " + (index + 1) + " · ВОЗЬМИТЕ АККУМУЛЯТОР В РУКУ";
            if (pressed) Insert(index, held, inventory);
            return "E — УСТАНОВИТЬ АККУМУЛЯТОР В СЛОТ " + (index + 1);
        }

        internal float ChargingDemand(int index, float seconds) => batteries[index] ?
            Mathf.Min((1 - batteries[index].charge) * BatteryEnergy, BatteryChargeRate * seconds) : 0;

        internal void Charge(int index, float energy)
        {
            if (!batteries[index] || energy <= 0) return;
            batteries[index].SetCharge(batteries[index].charge + energy / BatteryEnergy);
            if (batteries[index].charge >= .99f && network) network.GetComponent<MoonCrashDirector>()?.RecordChargedBattery();
        }

        void ClearVisual(int index)
        {
            if (visuals[index]) Destroy(visuals[index]);
            visuals[index] = visualSources[index] = null;
        }

        void UpdateVisual(int index)
        {
            var battery = batteries[index];
            if (!battery || battery.model == visualSources[index]) return;
            ClearVisual(index);
            var holder = new GameObject("Docked battery visual");
            holder.transform.SetParent(transform, false);
            holder.transform.SetPositionAndRotation(mounts[index].position, transform.rotation);
            var model = Instantiate(battery.model, holder.transform);
            model.transform.localPosition = battery.model.transform.localPosition;
            model.transform.localRotation = battery.model.transform.localRotation;
            model.transform.localScale = battery.model.transform.localScale;
            model.SetActive(true);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            visuals[index] = holder;
            visualSources[index] = battery.model;
        }

        void LateUpdate()
        {
            if (!Device || !reserve) return;
            reserve.SetText("{0:0} / {1:0}", Device.Energy, Device.capacity);
            rates.SetText("СЕТЬ  +{0:0.0} / с     РАСХОД  {1:0.0} / с", Device.NetworkGeneration, Device.NetworkConsumption);
            reserveBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 920 * Mathf.Clamp01(Device.Energy / Device.capacity));
            for (int i = 0; i < 2; i++)
            {
                UpdateVisual(i);
                batteryLabels[i].text = batteries[i] ? $"СЛОТ {i + 1}   {batteries[i].charge * 100:0}%" : $"СЛОТ {i + 1}   ПУСТО";
                batteryBars[i].rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, batteries[i] ? batteries[i].charge * 420 : 0);
            }
        }

        internal void ReleaseAll()
        {
            for (int i = 0; i < batteries.Length; i++)
            {
                if (batteries[i]) batteries[i].Drop(transform.position - transform.forward + Vector3.up * .4f);
                batteries[i] = null;
                ClearVisual(i);
            }
        }

        // Keep docked items parented during scene unload. ResetState releases them
        // explicitly before disabling the station; reparenting in OnDisable is unsafe.

        void BuildScreen(Transform[] transforms)
        {
            Transform center = transforms.Single(t => t.name == "ScreenCenter");
            Vector3 right = transforms.Single(t => t.name == "ScreenRight").position - center.position;
            Vector3 up = transforms.Single(t => t.name == "ScreenTop").position - center.position;
            Vector3 normal = Vector3.Cross(right, up).normalized;
            var screen = new GameObject("Station live display", typeof(RectTransform), typeof(Canvas));
            var rect = screen.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.SetPositionAndRotation(center.position - normal * .003f, Quaternion.LookRotation(normal, up));
            rect.sizeDelta = new Vector2(1000, 330);
            float width = right.magnitude * 2;
            rect.localScale = Vector3.one * (width / 1000 / transform.lossyScale.x);
            screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            Label(rect, "Energy caption", "ЭНЕРГИЯ", 40, 25, 500, 44, 35, new Color32(255, 178, 77, 255));
            reserve = Label(rect, "Energy reserve", "", 550, 20, 410, 60, 46, Color.white, TextAlignmentOptions.Right);
            var track = Bar(rect, "Reserve track", 40, 96, 920, 9, new Color(.14f, .25f, .28f));
            reserveBar = Bar(rect, "Reserve fill", 40, 96, 0, 9, new Color(1, .7f, .3f));
            rates = Label(rect, "Network rates", "", 40, 122, 920, 36, 25, new Color(.69f, .83f, .82f));
            for (int i = 0; i < 2; i++)
            {
                float x = 40 + i * 500;
                batteryLabels[i] = Label(rect, "Slot " + (i + 1) + " label", "", x, 197, 420, 40, 29, Color.white);
                Bar(rect, "Slot track", x, 250, 420, 10, new Color(.14f, .25f, .28f));
                batteryBars[i] = Bar(rect, "Slot fill", x, 250, 0, 10, new Color(.4f, 1, .78f));
            }
            Label(rect, "Slot control", "E НА ГНЕЗДО — УСТАНОВИТЬ / ЗАБРАТЬ", 40, 286, 920, 28, 22, new Color(.69f, .83f, .82f));
        }

        TextMeshProUGUI Label(Transform parent, string name, string text, float x, float y, float width, float height,
            int size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var label = go.GetComponent<TextMeshProUGUI>();
            Place(label.rectTransform, parent, x, y, width, height);
            label.font = font;
            label.fontSize = size;
            label.text = text;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        static UnityEngine.UI.Image Bar(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var image = go.GetComponent<UnityEngine.UI.Image>();
            Place(image.rectTransform, parent, x, y, width, height);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Place(RectTransform rect, Transform parent, float x, float y, float width, float height)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
