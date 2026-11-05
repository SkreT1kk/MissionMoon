using UnityEngine;

namespace MissionMoon
{
    /// <summary>Resource authoring data. Extraction/input is intentionally owned by a future mining system.</summary>
    [DisallowMultipleComponent]
    public sealed class LunarRock : MonoBehaviour
    {
        public enum Resource { Stone, IronOre }
        public string variantId;
        public Resource resource;
        [Min(0)] public int ironYield;
        [Tooltip("Existing resource-kit visual to use when iron extraction is implemented.")]
        public GameObject ironDropModel;
        public bool ContainsIron => resource == Resource.IronOre && ironYield > 0;
    }
}
