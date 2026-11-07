using UnityEngine;

namespace MissionMoon
{
    public sealed class BatteryDock : MonoBehaviour
    {
        public ChargingStation station;
        public int index;
        public Vector3 Outward => -station.transform.forward;
    }
}
