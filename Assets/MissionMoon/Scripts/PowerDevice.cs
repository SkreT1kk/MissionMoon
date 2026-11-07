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
        public float Generation => kind == PowerDeviceKind.Solar && switchedOn && isActiveAndEnabled ? solarRate : 0;
        public float Demand => kind == PowerDeviceKind.Furnace && switchedOn && Furnace && Furnace.Processing ? furnaceRate : 0;
        PlacedSupply Furnace => furnace ? furnace : furnace = GetComponent<PlacedSupply>();

        void OnEnable()
        {
            Network = FindAnyObjectByType<LunarPowerNetwork>();
            if (Network) Network.Register(this);
        }

        void OnDisable()
        {
            Powered = false;
            if (Network) Network.Unregister(this);
        }

        internal void ChangeEnergy(float amount) => storedEnergy = Mathf.Clamp(storedEnergy + amount, 0, capacity);
        internal void ResetEnergy() { storedEnergy = 0; Powered = false; NetworkGeneration = NetworkConsumption = 0; }
    }
}
