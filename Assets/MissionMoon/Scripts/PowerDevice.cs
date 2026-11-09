using UnityEngine;

namespace MissionMoon
{
    public enum PowerDeviceKind { Solar, Storage, Furnace }

    public sealed class PowerDevice : MonoBehaviour
    {
        public PowerDeviceKind kind;
        public bool switchedOn = true;
        [Min(0)] public float solarRate = 5;
        [Min(1)] public float capacity = 100;
        [Min(0)] public float transferRate = 5;
        [Min(0)] public float furnaceRate = 3;
        [SerializeField] float storedEnergy;
        public float Energy => storedEnergy;
        public bool Powered { get; internal set; }
        public float NetworkGeneration { get; internal set; }
        public float NetworkConsumption { get; internal set; }
        internal int DemandOrder;
        internal bool WasDemanding;
        public LunarPowerNetwork Network { get; private set; }
        public ChargingStation Station { get; internal set; }
        PlacedSupply furnace;
        float sunlight = 1, nextExposureCheck;
        public float Sunlight => sunlight;
        public float Generation => kind == PowerDeviceKind.Solar && switchedOn && isActiveAndEnabled ? solarRate * sunlight : 0;
        public float Demand => kind == PowerDeviceKind.Furnace && switchedOn && Furnace && Furnace.Processing ? furnaceRate : 0;
        PlacedSupply Furnace => furnace ? furnace : furnace = GetComponent<PlacedSupply>();

        void OnEnable()
        {
            Network = FindAnyObjectByType<LunarPowerNetwork>();
            if (Network) Network.Register(this);
            if (kind == PowerDeviceKind.Solar) RefreshSunlight();
        }

        void Update()
        {
            if (kind != PowerDeviceKind.Solar || Time.time < nextExposureCheck) return;
            nextExposureCheck = Time.time + .2f;
            RefreshSunlight();
        }

        public void RefreshSunlight()
        {
            var cycle = LunarDayNight.Instance;
            if (!cycle) { sunlight = 1; return; }
            sunlight = 0;
            if (cycle.SunVisibility <= .001f || cycle.SunDirection.y <= 0) return;
            int samples = 0;
            float light = 0;
            foreach (var mesh in GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.name.StartsWith("Solar cell", System.StringComparison.Ordinal) || !mesh.sharedMesh) continue;
                var bounds = mesh.sharedMesh.bounds;
                var size = bounds.size;
                Vector3 normal = size.x < size.y && size.x < size.z ? Vector3.right :
                    size.y < size.z ? Vector3.up : Vector3.forward;
                normal = mesh.transform.TransformDirection(normal).normalized;
                if (normal.y < 0) normal = -normal;
                var origin = mesh.transform.TransformPoint(bounds.center) + normal * .04f;
                bool blocked = false;
                foreach (var hit in Physics.RaycastAll(origin, cycle.SunDirection, 2000,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(transform)) { blocked = true; break; }
                if (!blocked) light += Mathf.Max(0, Vector3.Dot(normal, cycle.SunDirection));
                samples++;
            }
            sunlight = samples > 0 ? cycle.SunVisibility * light / samples : 0;
        }

        void OnDisable()
        {
            Powered = false;
            if (Network) Network.Unregister(this);
        }

        internal void ChangeEnergy(float amount) => storedEnergy = Mathf.Clamp(storedEnergy + amount, 0, capacity);
        internal void ResetEnergy() { storedEnergy = 0; Powered = false; NetworkGeneration = NetworkConsumption = 0; }
        internal void RestoreEnergy(float amount) => storedEnergy = Mathf.Clamp(amount, 0, capacity);
    }
}
