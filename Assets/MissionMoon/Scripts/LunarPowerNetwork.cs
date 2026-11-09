using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    [DefaultExecutionOrder(-50)]
    public sealed class LunarPowerNetwork : MonoBehaviour
    {
        public GameObject socketPrefab, plugPrefab;
        public Material cableMaterial;
        [Min(1)] public float maximumCableLength = 8;
        readonly List<PowerDevice> devices = new();
        readonly List<PowerCable> cables = new();
        PowerPort start;
        PowerCable preview;
        MoonCrashDirector director;
        LunarEconomy economy;
        int nextDemandOrder;
        public bool Active => start != null;
        public string Hint { get; private set; } = "";
        public IReadOnlyList<PowerCable> Cables => cables;

        void Awake() { director = GetComponent<MoonCrashDirector>(); economy = GetComponent<LunarEconomy>(); }
        void Start() { foreach (var node in FindObjectsByType<PowerDevice>()) Register(node); }
        internal void Register(PowerDevice device) { if (!devices.Contains(device)) devices.Add(device); }
        internal void Unregister(PowerDevice device)
        {
            foreach (var cable in cables.ToArray())
                if (cable && (cable.Output.device == device || cable.Input.device == device)) Disconnect(cable);
            if (start && start.device == device) Cancel();
            devices.Remove(device);
        }

        public PowerPort AddPort(PowerDevice owner, Vector3 position, Vector3 outward, PowerPortDirection direction, string title)
        {
            var go = new GameObject(title);
            go.transform.SetParent(owner.transform, false);
            Instantiate(socketPrefab, go.transform);
            go.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.back, outward));
            var port = go.AddComponent<PowerPort>();
            port.Initialize(owner, direction, title);
            return port;
        }

        internal void AttachStructure(PlacedSupply structure)
        {
            if (structure.kind == SupplyItemId.Platform) return;
            var device = structure.gameObject.AddComponent<PowerDevice>();
            if (structure.kind == SupplyItemId.ChargingStation)
            {
                device.kind = PowerDeviceKind.Storage;
                var station = structure.gameObject.AddComponent<ChargingStation>();
                station.Initialize(device, this, economy.Typeface);
                device.Station = station;
            }
            else
            {
                device.kind = PowerDeviceKind.Furnace;
                AddPort(device, structure.transform.TransformPoint(new Vector3(structure.footprint.x * .5f + .015f,
                    structure.footprint.y * .6f, 0)), structure.transform.right, PowerPortDirection.Input, "ПЕЧЬ · ВХОД");
            }
        }

        static bool Contains(PowerDevice device, Collider collider) => device && collider.transform.IsChildOf(device.transform);
        bool IgnoreForCable(Collider collider, PowerPort a, PowerPort b) => Contains(a ? a.device : null, collider) ||
            Contains(b ? b.device : null, collider) || collider.transform.IsChildOf(director.player.transform) ||
            collider.GetComponentInParent<CarryableItem>();

        internal float SurfaceHeight(Vector3 point, PowerPort a, PowerPort b)
        {
            float floor = -100;
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * 20, Vector3.down, 80,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (IgnoreForCable(hit.collider, a, b) || Vector3.Dot(hit.normal, Vector3.up) < .35f) continue;
                floor = Mathf.Max(floor, hit.point.y);
            }
            return floor;
        }

        internal Vector3[] PlanRoute(Vector3 a, Vector3 b, PowerPort first, PowerPort second)
        {
            var obstacles = new List<Rect>();
            foreach (var device in new[] { first ? first.device : null, second ? second.device : null }.Where(d => d).Distinct())
            {
                var colliders = device.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled).ToArray();
                Bounds bounds;
                if (colliders.Length > 0)
                {
                    bounds = colliders[0].bounds;
                    foreach (var collider in colliders) bounds.Encapsulate(collider.bounds);
                }
                else
                {
                    var renderers = device.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) continue;
                    bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                }
                const float margin = .055f;
                obstacles.Add(Rect.MinMaxRect(bounds.min.x - margin, bounds.min.z - margin, bounds.max.x + margin, bounds.max.z + margin));
            }
            Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
            bool Crosses(Vector2 from, Vector2 to, Rect rect)
            {
                Vector2 delta = to - from;
                float enter = 0, exit = 1;
                for (int axis = 0; axis < 2; axis++)
                {
                    float lo = (axis == 0 ? rect.xMin : rect.yMin) + .001f;
                    float hi = (axis == 0 ? rect.xMax : rect.yMax) - .001f;
                    if (Mathf.Abs(delta[axis]) < .000001f)
                    { if (from[axis] <= lo || from[axis] >= hi) return false; }
                    else
                    {
                        float t0 = (lo - from[axis]) / delta[axis], t1 = (hi - from[axis]) / delta[axis];
                        enter = Mathf.Max(enter, Mathf.Min(t0, t1));
                        exit = Mathf.Min(exit, Mathf.Max(t0, t1));
                        if (enter >= exit) return false;
                    }
                }
                return exit > .0001f && enter < .9999f;
            }
            var points = new List<Vector2> { Flat(a), Flat(b) };
            foreach (var rect in obstacles)
                points.AddRange(new[] { rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin) });
            var distance = Enumerable.Repeat(float.PositiveInfinity, points.Count).ToArray();
            var previous = Enumerable.Repeat(-1, points.Count).ToArray();
            var visited = new bool[points.Count];
            distance[0] = 0;
            for (int step = 0; step < points.Count; step++)
            {
                int current = -1;
                for (int i = 0; i < points.Count; i++) if (!visited[i] && (current < 0 || distance[i] < distance[current])) current = i;
                if (current < 0 || float.IsPositiveInfinity(distance[current]) || current == 1) break;
                visited[current] = true;
                for (int i = 0; i < points.Count; i++)
                {
                    if (visited[i] || obstacles.Any(r => Crosses(points[current], points[i], r))) continue;
                    float candidate = distance[current] + Vector2.Distance(points[current], points[i]);
                    if (candidate >= distance[i]) continue;
                    distance[i] = candidate; previous[i] = current;
                }
            }
            if (previous[1] < 0) return null;
            var path = new List<Vector3>();
            for (int i = 1; i >= 0; i = previous[i]) { path.Add(new Vector3(points[i].x, 0, points[i].y)); if (i == 0) break; }
            path.Reverse();
            return path.ToArray();
        }

        internal bool SegmentClear(Vector3 a, Vector3 b, PowerPort startPort, PowerPort endPort)
        {
            Vector3 delta = b - a;
            if (delta.sqrMagnitude < .000001f) return true;
            foreach (var hit in Physics.SphereCastAll(a, .012f, delta.normalized, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (IgnoreForCable(hit.collider, startPort, endPort) || hit.collider == economy.Ground) continue;
                var support = hit.collider.GetComponentInParent<PlacedSupply>();
                if (support && support.kind == SupplyItemId.Platform) continue;
                return false;
            }
            return true;
        }

        T Aim<T>(IEnumerable<T> candidates, System.Func<T, Vector3> position, System.Func<T, Vector3> outward,
            System.Func<T, PowerDevice> owner) where T : Component
        {
            var camera = director.view.transform;
            var eye = director.player.GetComponent<FirstPersonPlayer>().eye;
            T target = null;
            float best = float.MaxValue;
            foreach (var candidate in candidates)
            {
                if (!candidate || !candidate.gameObject.activeInHierarchy) continue;
                Vector3 p = position(candidate), toCamera = camera.position - p;
                if (Vector3.Distance(eye.position, p) > 3.8f || Vector3.Dot(outward(candidate), toCamera.normalized) < -.15f) continue;
                float along = Vector3.Dot(p - camera.position, camera.forward);
                if (along < 0 || along > 7) continue;
                float miss = Vector3.Distance(camera.position + camera.forward * along, p);
                float score = miss + along * .008f;
                if (miss > .24f || score > best) continue;
                bool visible = true;
                foreach (var hit in Physics.RaycastAll(camera.position, (p - camera.position).normalized, toCamera.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!Contains(owner(candidate), hit.collider) && !hit.collider.transform.IsChildOf(director.player.transform))
                    { visible = false; break; }
                if (!visible) continue;
                best = score;
                target = candidate;
            }
            return target;
        }

        public bool CanConnect(PowerPort a, PowerPort b, out string reason)
        {
            reason = "";
            if (!a || !b || !a.Available || !b.Available) reason = "ВЫБЕРИТЕ РАЗЪЁМ";
            else if (a == b || a.device == b.device) reason = "НУЖНО ДРУГОЕ УСТРОЙСТВО";
            else if (a.Cable || b.Cable) reason = "РАЗЪЁМ УЖЕ ЗАНЯТ";
            else if (a.direction == b.direction) reason = "СОЕДИНИТЕ ВЫХОД СО ВХОДОМ";
            else
            {
                var output = a.direction == PowerPortDirection.Output ? a : b;
                var input = output == a ? b : a;
                if (input.device.kind == PowerDeviceKind.Storage && output.device.kind != PowerDeviceKind.Solar)
                    reason = "ВХОД СТАНЦИИ ПОДКЛЮЧАЕТСЯ К СОЛНЕЧНОЙ ПАНЕЛИ";
                else if (Reaches(input.device, output.device, new HashSet<PowerDevice>())) reason = "НЕЛЬЗЯ ЗАМКНУТЬ ЦЕПЬ В КОЛЬЦО";
            }
            return reason.Length == 0;
        }

        bool Reaches(PowerDevice from, PowerDevice target, HashSet<PowerDevice> seen)
        {
            if (from == target) return true;
            if (!seen.Add(from)) return false;
            return cables.Any(c => c && c.Output.device == from && Reaches(c.Input.device, target, seen));
        }

        internal void Begin(PowerPort port)
        {
            Cancel();
            if (!port || !port.Available || port.Cable) return;
            start = port;
            var go = new GameObject("Cable connection preview");
            go.transform.SetParent(transform, false);
            preview = go.AddComponent<PowerCable>();
            preview.Initialize(this);
            director.player.GetComponent<RightHandInventory>().CancelThrowCharge();
        }

        public bool TryConnect(PowerPort a, PowerPort b, out string reason)
        {
            if (!CanConnect(a, b, out reason)) return false;
            bool created = !preview || start != a;
            PowerCable wire = preview;
            if (created)
            {
                var go = new GameObject("Power cable");
                go.transform.SetParent(transform, false);
                wire = go.AddComponent<PowerCable>();
                wire.Initialize(this);
            }
            wire.Preview(a, b, b.Position);
            if (wire.Length > maximumCableLength) reason = $"ПРОВОД ДЛИННЕЕ {maximumCableLength:0} м";
            else if (!wire.PathClear) reason = "ПРОВОДУ МЕШАЕТ ПРЕПЯТСТВИЕ";
            if (reason.Length > 0)
            {
                if (created) Destroy(wire.gameObject);
                return false;
            }
            var output = a.direction == PowerPortDirection.Output ? a : b;
            var input = output == a ? b : a;
            output.Cable = input.Cable = wire;
            wire.Complete(output, input);
            wire.name = "Power cable · " + output.displayName + " → " + input.displayName;
            cables.Add(wire);
            if (wire == preview) { preview = null; start = null; }
            economy.Notify("ПРОВОД ПОДКЛЮЧЁН");
            return true;
        }

        internal bool RestoreConnection(PowerPort output, PowerPort input)
        {
            if (!CanConnect(output, input, out _)) return false;
            var go = new GameObject("Restored power cable");
            go.transform.SetParent(transform, false);
            var wire = go.AddComponent<PowerCable>();
            wire.Initialize(this);
            wire.Preview(output, input, input.Position);
            output.Cable = input.Cable = wire;
            wire.Complete(output, input);
            cables.Add(wire);
            return true;
        }

        public void Disconnect(PowerCable wire)
        {
            if (!wire) return;
            if (wire.Output && wire.Output.Cable == wire) wire.Output.Cable = null;
            if (wire.Input && wire.Input.Cable == wire) wire.Input.Cable = null;
            cables.Remove(wire);
            wire.gameObject.SetActive(false);
            Destroy(wire.gameObject);
        }

        internal bool HandleInput(Keyboard keys, Mouse mouse, bool allowed)
        {
            Hint = "";
            if (!allowed || keys == null || Cursor.lockState != CursorLockMode.Locked)
            { Cancel(); return false; }
            var ports = devices.Where(d => d && d.isActiveAndEnabled).SelectMany(d => d.GetComponentsInChildren<PowerPort>()).ToArray();
            foreach (var port in ports) port.SetIndicator();
            var target = Aim(ports, p => p.Position, p => p.Outward, p => p.device);
            if (Active)
            {
                if (keys.escapeKey.wasPressedThisFrame || mouse != null && mouse.rightButton.wasPressedThisFrame)
                { Cancel(); return true; }
                Vector3 loose = director.player.GetComponent<FirstPersonPlayer>().eye.position + director.view.transform.forward * .45f - Vector3.up * .22f;
                preview.Preview(start, target, loose);
                bool valid = CanConnect(start, target, out string reason);
                if (preview.Length > maximumCableLength) { valid = false; reason = $"ПРОВОД ДЛИННЕЕ {maximumCableLength:0} м"; }
                else if (!preview.PathClear) { valid = false; reason = "ПРОВОДУ МЕШАЕТ ПРЕПЯТСТВИЕ"; }
                preview.Tint(valid, target != null);
                if (target) target.SetIndicator(valid ? new Color(.25f, 1, .6f) : new Color(1, .3f, .15f));
                Hint = valid ? $"E — ПОДКЛЮЧИТЬ · {preview.Length:0.0} / {maximumCableLength:0} м · ПКМ — ОТМЕНА" :
                    (target ? reason : $"ВЫБЕРИТЕ ВТОРОЙ РАЗЪЁМ · {preview.Length:0.0} / {maximumCableLength:0} м") + " · ПКМ — ОТМЕНА";
                if (keys.eKey.wasPressedThisFrame && target)
                {
                    if (target == start) Cancel();
                    else if (!TryConnect(start, target, out reason)) economy.Notify(reason);
                }
                return true;
            }
            if (target)
            {
                target.SetIndicator(new Color(1, .7f, .3f));
                Hint = target.Cable ? "E — ОТСОЕДИНИТЬ ПРОВОД" : $"E — ПРОТЯНУТЬ ПРОВОД · {target.displayName}";
                if (keys.eKey.wasPressedThisFrame)
                {
                    if (target.Cable) { Disconnect(target.Cable); economy.Notify("ПРОВОД ОТСОЕДИНЁН"); }
                    else Begin(target);
                }
                return true;
            }
            var dock = Aim(devices.Where(d => d && d.Station).SelectMany(d => d.GetComponentsInChildren<BatteryDock>()),
                d => d.transform.position, d => d.Outward, d => d.station.Device);
            if (!dock) return false;
            Hint = dock.station.InteractDock(dock.index, keys.eKey.wasPressedThisFrame, director.player.GetComponent<RightHandInventory>());
            return true;
        }

        internal void Cancel()
        {
            start = null;
            if (preview) { preview.gameObject.SetActive(false); Destroy(preview.gameObject); }
            preview = null;
            Hint = "";
        }

        List<PowerDevice> Component(PowerDevice seed)
        {
            var seen = new HashSet<PowerDevice> { seed };
            var queue = new Queue<PowerDevice>(); queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                if (!node.switchedOn) continue;
                foreach (var cable in cables)
                {
                    if (!cable || !cable.Output.Available || !cable.Input.Available) continue;
                    var other = cable.Output.device == node ? cable.Input.device : cable.Input.device == node ? cable.Output.device : null;
                    if (other && other.switchedOn && seen.Add(other)) queue.Enqueue(other);
                }
            }
            return seen.ToList();
        }

        public bool CanSupplyNow(PowerDevice device, float rate)
        {
            if (!device || !device.switchedOn) return false;
            var component = Component(device);
            float supply = component.Sum(d => d.Generation) + component.Where(d => d.kind == PowerDeviceKind.Storage && d.switchedOn)
                .Sum(d => Mathf.Min(d.transferRate, d.Energy / .1f));
            return supply - component.Where(d => d != device).Sum(d => d.Demand) + .0001f >= rate;
        }

        void Update() => Simulate(Time.deltaTime);

        public void Simulate(float seconds)
        {
            if (seconds <= 0) return;
            devices.RemoveAll(d => !d);
            var visited = new HashSet<PowerDevice>();
            foreach (var seed in devices.ToArray())
            {
                if (!seed.isActiveAndEnabled || visited.Contains(seed)) continue;
                var component = Component(seed);
                foreach (var node in component) visited.Add(node);
                float generation = component.Sum(d => d.Generation), renewable = generation * seconds, served = 0;
                var storage = component.Where(d => d.kind == PowerDeviceKind.Storage && d.switchedOn).ToArray();
                var budget = storage.ToDictionary(d => d, d => Mathf.Min(d.Energy, d.transferRate * seconds));
                float Available() => renewable + budget.Sum(p => p.Value);
                float Draw(float demand)
                {
                    float actual = Mathf.Min(demand, Available());
                    float remaining = actual, solar = Mathf.Min(renewable, remaining);
                    renewable -= solar; remaining -= solar;
                    foreach (var store in storage)
                    {
                        float taken = Mathf.Min(remaining, budget[store]);
                        store.ChangeEnergy(-taken); budget[store] -= taken; remaining -= taken;
                    }
                    served += actual;
                    return actual;
                }
                foreach (var node in component)
                {
                    bool demanding = node.Demand > 0;
                    if (demanding && !node.WasDemanding) node.DemandOrder = ++nextDemandOrder;
                    node.WasDemanding = demanding;
                    node.Powered = node.switchedOn && Available() > .00001f;
                }
                foreach (var consumer in component.Where(d => d.Demand > 0).OrderBy(d => d.DemandOrder))
                {
                    float demand = consumer.Demand * seconds;
                    consumer.Powered = Available() + .000001f >= demand;
                    if (consumer.Powered) Draw(demand);
                }
                foreach (var store in storage)
                    if (store.Station)
                        for (int slot = 0; slot < 2; slot++)
                        {
                            float demand = store.Station.ChargingDemand(slot, seconds);
                            if (demand > 0) store.Station.Charge(slot, Draw(demand));
                        }
                foreach (var store in storage)
                {
                    float accepted = Mathf.Min(renewable, Mathf.Min(store.capacity - store.Energy, store.transferRate * seconds));
                    store.ChangeEnergy(accepted); renewable -= accepted;
                    store.Powered = store.Energy > .00001f || generation > 0;
                }
                foreach (var node in component) { node.NetworkGeneration = generation; node.NetworkConsumption = served / seconds; }
            }
        }

        internal void ResetState()
        {
            Cancel();
            foreach (var device in devices.ToArray())
                if (device) { if (device.Station) device.Station.ReleaseAll(); device.ResetEnergy(); }
            foreach (var cable in cables.ToArray()) Disconnect(cable);
            nextDemandOrder = 0;
        }

        void OnDisable() => Cancel();
    }
}
