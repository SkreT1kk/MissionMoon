using System;
using System.Linq;
using TMPro;
using UnityEngine;

namespace MissionMoon
{
    [DisallowMultipleComponent]
    public sealed class LunarEconomy : MonoBehaviour
    {
        [SerializeField] SupplyCatalog catalog;
        [SerializeField] Collider ground;
        MoonCrashDirector director;
        RightHandInventory inventory;
        GameObject courier;
        SupplyCatalog.Product pending;
        Vector3 deliveryPoint;
        SaucerCourierVisual courierVisual;
        float flightTime, noticeUntil, dropAt;
        readonly RaycastHit[] aimHits = new RaycastHit[32];
        bool released;
        string notice;
        readonly System.Collections.Generic.List<PlacedSupply> structures = new();

        public SupplyCatalog Catalog => catalog;
        public Collider Ground => ground;
        public Camera View => director.view;
        public TMP_FontAsset Typeface => director.status.font;
        public int RawIron { get; private set; }
        public int Ingots { get; private set; }
        public int TotalIngotsCollected { get; private set; }
        internal void RestoreBalances(int ore, int ingots, int total)
        { RawIron = Mathf.Max(0, ore); Ingots = Mathf.Max(0, ingots); TotalIngotsCollected = Mathf.Max(0, total); }
        internal SupplyItemId UndeliveredOrder => pending != null && !released ? pending.id : SupplyItemId.None;
        public float DrillCharge => inventory && inventory.VisibleItem && inventory.VisibleItem.supplyItem == SupplyItemId.Drill ? inventory.VisibleItem.charge : 0;
        public bool DeliveryBusy => pending != null;
        public int DeliverySecondsRemaining => DeliveryBusy && !released ? Mathf.CeilToInt(Mathf.Max(0, dropAt - flightTime)) : 0;
        public string Status => DeliveryBusy
            ? released ? "ГРУЗ ДОСТАВЛЕН · НЛО УЛЕТАЕТ" : $"ДОСТАВКА ЧЕРЕЗ {DeliverySecondsRemaining} с"
            : Time.unscaledTime < noticeUntil ? notice : "";

        internal bool TryAim(float reach, out RaycastHit hit)
        {
            var aim = View.transform;
            var eye = director.player.GetComponent<FirstPersonPlayer>().eye;
            Vector3 origin = eye ? eye.position : director.player.transform.position + Vector3.up * 1.5f;
            float rayLength = reach + Vector3.Distance(aim.position, origin);
            int count = Physics.RaycastNonAlloc(aim.position, aim.forward, aimHits, rayLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            hit = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = aimHits[i];
                if (candidate.collider.transform.IsChildOf(director.player.transform) || candidate.distance >= nearest) continue;
                nearest = candidate.distance;
                hit = candidate;
            }
            return hit.collider && Vector3.Distance(origin, hit.point) <= reach;
        }

        void Awake()
        {
            director = GetComponent<MoonCrashDirector>();
            inventory = director.player.GetComponent<RightHandInventory>();
        }

        public void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 3;
        }

        internal bool Collect(CarryableItem item)
        {
            if (!item || item.material == IronMaterial.None || item.Stored) return false;
            if (item.material == IronMaterial.Ore) RawIron++;
            else { Ingots++; TotalIngotsCollected++; }
            item.Store(inventory.transform);
            Notify(item.material == IronMaterial.Ore ? "РУДА +1" : "СЛИТОК +1");
            return true;
        }

        public bool TrySpend(IronMaterial material, int count)
        {
            if (count <= 0) return false;
            if (material == IronMaterial.Ore && RawIron >= count) { RawIron -= count; return true; }
            if (material == IronMaterial.Ingot && Ingots >= count) { Ingots -= count; return true; }
            return false;
        }

        public bool CanOrder(int index, out string reason)
        {
            reason = "";
            if (!catalog || index < 0 || index >= catalog.products.Length) reason = "ТОВАР НЕДОСТУПЕН";
            else if (DeliveryBusy) reason = "ДОЖДИТЕСЬ ДОСТАВКИ";
            else
            {
                var product = catalog.products[index];
                if (!product.itemPrefab || !catalog.saucerPrefab) reason = "ДОСТАВКА НЕ НАСТРОЕНА";
                else if (product.price <= 0 || product.payment == IronMaterial.None) reason = "ЦЕНА НЕ НАСТРОЕНА";
                else if ((product.payment == IronMaterial.Ore ? RawIron : Ingots) < product.price)
                    reason = product.payment == IronMaterial.Ore ? "НЕ ХВАТАЕТ РУДЫ" : "НЕ ХВАТАЕТ СЛИТКОВ";
            }
            return reason.Length == 0;
        }

        public bool TryOrder(int index)
        {
            if (!CanOrder(index, out string reason)) { Notify(reason); GameAudio.Play(AudioCue.Error); return false; }
            var product = catalog.products[index];
            if (!FindDeliverySite(out var site))
            {
                Notify("НЕТ СВОБОДНОГО МЕСТА ДЛЯ ГРУЗА");
                GameAudio.Play(AudioCue.Error);
                return false;
            }
            courier = new GameObject("UFO courier");
            try
            {
                var model = Instantiate(catalog.saucerPrefab, courier.transform).transform;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var animation in model.GetComponentsInChildren<Animation>(true)) animation.enabled = false;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                var body = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MM_07_SUPPLY_SAUCER");
                if (body) model.localPosition -= courier.transform.InverseTransformPoint(body.position);
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                    if (part.name.StartsWith("Supply parcel", StringComparison.Ordinal))
                        part.gameObject.SetActive(false);
                courierVisual = courier.AddComponent<SaucerCourierVisual>();
                courierVisual.Initialize(model, catalog.saucerEffects, catalog.warpMaterial, View, site, catalog.saucerHoverHeight);
                if (!TrySpend(product.payment, product.price)) throw new InvalidOperationException("Balance changed during order");
            }
            catch (Exception exception)
            {
                Destroy(courier);
                courier = null;
                Debug.LogException(exception);
                Notify("НЕ УДАЛОСЬ ВЫЗВАТЬ КУРЬЕРА");
                return false;
            }
            deliveryPoint = site;
            pending = product;
            flightTime = 0;
            dropAt = Mathf.Max(6, catalog.deliverySeconds);
            released = false;
            courierVisual.Evaluate(0, dropAt, deliveryPoint);
            Notify("ЗАКАЗ ПРИНЯТ");
            GameAudio.Play(AudioCue.Success, null, .65f);
            return true;
        }

        bool FindDeliverySite(out Vector3 site)
        {
            foreach (var platform in structures)
                if (platform && platform.kind == SupplyItemId.Platform && FreeDrop(platform.Surface, platform.GetComponent<Collider>()))
                { site = platform.Surface; return true; }
            Vector3 forward = Vector3.ProjectOnPlane(director.view.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
            for (int i = 0; i < 12; i++)
            {
                var direction = Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * (i / 2) * 36, 0) * forward;
                var center = director.player.transform.position + direction * (7 + i / 4 * 3);
                if (ground && ground.Raycast(new Ray(center + Vector3.up * 100, Vector3.down), out var hit, 220) &&
                    Vector3.Dot(hit.normal, Vector3.up) > .8f && FreeDrop(hit.point, ground))
                { site = hit.point; return true; }
            }
            site = default;
            return false;
        }

        static bool FreeDrop(Vector3 point, Collider support)
        {
            return !Physics.OverlapBox(point + Vector3.up * .65f, new Vector3(.6f, .6f, .6f),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(c => c != support);
        }

        void Update()
        {
            if (!DeliveryBusy) return;
            if (!courier)
            {
                RefundPending();
                Notify("ДОСТАВКА ПРЕРВАНА · ОПЛАТА ВОЗВРАЩЕНА");
                return;
            }
            flightTime += Time.deltaTime;
            bool finished = courierVisual.Evaluate(flightTime, dropAt, deliveryPoint);
            if (!released && flightTime >= dropAt)
            {
                var drop = SpawnItem(pending.itemPrefab, deliveryPoint + Vector3.up * 2.1f, Vector3.down * .4f);
                if (!drop) { RefundPending(); Destroy(courier); return; }
                released = true;
            }
            if (finished)
            {
                Destroy(courier);
                courier = null;
                pending = null;
            }
        }

        void RefundPending()
        {
            if (pending != null && !released)
            {
                if (pending.payment == IronMaterial.Ore) RawIron += pending.price;
                else Ingots += pending.price;
            }
            pending = null;
        }

        public CarryableItem SpawnItem(CarryableItem prefab, Vector3 position, Vector3 velocity)
        {
            if (!prefab) return null;
            var item = Instantiate(prefab, position, Quaternion.identity);
            item.Drop(position);
            if (item.TryGetComponent<Rigidbody>(out var body))
            {
                body.linearVelocity = velocity;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            inventory.RegisterSpawnedItem(item);
            return item;
        }

        internal void RegisterStructure(PlacedSupply structure)
        {
            structures.Add(structure);
            var network = GetComponent<LunarPowerNetwork>();
            if (network) network.AttachStructure(structure);
        }

        internal string Interact(bool pressed)
        {
            if (!TryAim(3, out var hit)) return "";
            var station = hit.collider.GetComponentInParent<PlacedSupply>();
            if (!station) return "";
            if (station.kind == SupplyItemId.Platform) return "УДЕРЖИВАЙ E — ПЕРЕНЕСТИ ПЛОЩАДКУ";
            if (station.kind == SupplyItemId.ChargingStation) return "УДЕРЖИВАЙ E — ПЕРЕНЕСТИ СТАНЦИЮ";
            if (station.Processing) return "ПЕЧЬ · ИДЁТ ПЛАВКА · УДЕРЖИВАЙ E — ПЕРЕНЕСТИ";
            if (pressed)
            {
                station.TrySmelt(out string message);
                Notify(message);
            }
            return $"E — ПЛАВКА · УДЕРЖИВАЙ E — ПЕРЕНЕСТИ";
        }

        internal bool UsePortable(CarryableItem item)
        {
            if (!item) return false;
            var reserve = director.player.GetComponent<OxygenReserve>();
            bool canCharge = reserve.Pressurized && director.airFilterMission && director.airFilterMission.Installed;
            if (item.supplyItem == SupplyItemId.Medkit)
            {
                var rig = director.player.GetComponent<FirstPersonPlayer>();
                if (!rig.LegsInjured) Notify("НОГИ ЗДОРОВЫ · АПТЕЧКА НЕ ПОТРАЧЕНА");
                else if (inventory.ConsumeSelected(item))
                {
                    rig.HealLegs();
                    Notify("НОГИ ВЫЛЕЧЕНЫ · СКОРОСТЬ ВОССТАНОВЛЕНА");
                    GameAudio.Play(AudioCue.Use);
                }
            }
            else if (item.supplyItem == SupplyItemId.OxygenTank)
            {
                if (item.charge < 1 && canCharge)
                {
                    item.SetCharge(1);
                    Notify("БАЛЛОН O2 ЗАПОЛНЕН");
                }
                else if (item.charge > 0 && reserve.Amount < reserve.capacity)
                {
                    float amount = Mathf.Min(reserve.capacity - reserve.Amount, item.charge * reserve.capacity);
                    reserve.AddReserve(amount);
                    item.SetCharge(item.charge - amount / reserve.capacity);
                    Notify("КИСЛОРОД ПОПОЛНЕН");
                }
                else Notify("ЗАПРАВКА O2 · В ГЕРМЕТИЧНОЙ БАЗЕ С РАБОТАЮЩИМ ФИЛЬТРОМ");
            }
            else if (item.supplyItem == SupplyItemId.Battery)
            {
                if (!TryAim(3f, out var drillHit)) return false;
                var drill = drillHit.collider.GetComponentInParent<CarryableItem>();
                if (!drill || drill.supplyItem != SupplyItemId.Drill) return false;
                if (item.charge <= 0) { Notify("АККУМУЛЯТОР ПУСТ"); return true; }
                if (drill.charge > 0) { Notify("В ДРЕЛИ УЖЕ ЕСТЬ ЗАРЯД"); return true; }
                drill.SetCharge(item.charge);
                director.RecordPreparedDrill();
                AttachDrillBatteryVisual(drill, item.model);
                inventory.ConsumeSelected(item);
                Notify("АККУМУЛЯТОР УСТАНОВЛЕН В ДРЕЛЬ");
                GameAudio.Play(AudioCue.Use);
            }
            else if (item.supplyItem == SupplyItemId.MethaneTank)
            {
                if (TryAim(3, out var hit) &&
                    hit.collider.GetComponentInParent<PlacedSupply>() is PlacedSupply furnace && item.charge > 0 && furnace.AddMethane())
                { item.SetCharge(0); Notify("МЕТАН · ПЛАВКА УСКОРЕНА"); }
                else
                {
                    Notify("МЕТАН · УДЕРЖИВАЙ E У ОЗЕРА В ШАХТЕ · E НА ПЕЧЬ — ЗАПРАВИТЬ");
                }
            }
            else return false;
            director.player.GetComponent<AstronautPlayerVisual>().ForceFirstPerson();
            inventory.RefreshHeldVisual();
            return true;
        }

        internal void AttachDrillBatteryVisual(CarryableItem drill, GameObject batteryModel)
        {
                var previous = drill.model.transform.Find("Installed drill battery");
                if (previous) Destroy(previous.gameObject);
                var battery = Instantiate(batteryModel, drill.model.transform);
                battery.name = "Installed drill battery";
                var socket = drill.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Drill battery socket");
                battery.transform.position = socket ? socket.position : drill.transform.position;
                battery.transform.localRotation = Quaternion.identity;
                var renderers = battery.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    battery.transform.localScale *= .16f / Mathf.Max(b.size.x, b.size.y, b.size.z);
                    var after = renderers[0].bounds;
                    foreach (var r in renderers) after.Encapsulate(r.bounds);
                    battery.transform.position += (socket ? socket.position : drill.transform.position) - after.center;
                }
                foreach (var c in battery.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        internal bool ConsumeDrillCharge(float amount = .04f)
        {
            if (DrillCharge + .00001f < amount) { Notify("БУР РАЗРЯЖЕН · ЗАРЯДИТЕ АККУМУЛЯТОР"); return false; }
            inventory.VisibleItem.SetCharge(Mathf.Max(0, DrillCharge - amount));
            return true;
        }

        void OnDisable()
        {
            RefundPending();
            if (courier) Destroy(courier);
            courier = null;
        }

        internal void ResetState()
        {
            if (courier) Destroy(courier);
            courier = null;
            pending = null;
            foreach (var structure in structures)
                if (structure) { structure.gameObject.SetActive(false); Destroy(structure.gameObject); }
            structures.Clear();
            RawIron = Ingots = 0;
            TotalIngotsCollected = 0;

            notice = "";
            noticeUntil = 0;
        }
    }
}
