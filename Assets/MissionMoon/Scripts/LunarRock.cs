using UnityEngine;

namespace MissionMoon
{
    [DisallowMultipleComponent]
    public sealed class LunarRock : MonoBehaviour
    {
        public enum Resource { Stone, IronOre }
        public const int HitsToMine = 3;
        public string variantId;
        public Resource resource;
        [Min(0)] public int ironYield;
        public GameObject ironDropModel;
        public bool ContainsIron => resource == Resource.IronOre && ironYield > 0;
        public int MiningHits { get; private set; }
        internal void RestoreMining(int hits)
        {
            MiningHits = Mathf.Clamp(hits, 0, HitsToMine);
            if (MiningHits == HitsToMine) ApplyDepletion();
        }
        public bool CanMineIron => ContainsIron && MiningHits < HitsToMine &&
            ironDropModel && ironDropModel.TryGetComponent<CarryableItem>(out _);

        MeshRenderer[] minedRenderers;
        Material[][] intactMaterials;

        internal void MineIron(Collider source, RightHandInventory inventory)
        {
            if (!CanMineIron || !source || !inventory) return;
            MiningHits++;
            if (MiningHits < HitsToMine) return;

            Bounds bounds = source.bounds;
            for (int i = 0; i < ironYield; i++)
            {
                float angle = i * 2.39996f;
                var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var origin = new Vector3(bounds.center.x, bounds.max.y + .24f + .07f * i, bounds.center.z);
                origin += outward * (.12f + .09f * Mathf.Sqrt(i));
                var drop = Instantiate(ironDropModel, origin, Quaternion.identity).GetComponent<CarryableItem>();
                drop.Drop(origin);
                if (drop.TryGetComponent<Rigidbody>(out var body))
                {
                    body.linearVelocity = outward * (1.05f + .12f * i) + Vector3.up * .45f;
                    body.angularVelocity = Vector3.Cross(Vector3.up, outward) * 3f;
                }
                inventory.RegisterSpawnedItem(drop);
            }

            ApplyDepletion();
        }

        void ApplyDepletion()
        {
            minedRenderers = GetComponentsInChildren<MeshRenderer>(true);
            intactMaterials = new Material[minedRenderers.Length][];
            for (int i = 0; i < minedRenderers.Length; i++)
            {
                var original = minedRenderers[i].sharedMaterials;
                intactMaterials[i] = original;
                var basalt = System.Array.Find(original, material => material && material.name == "MM_Ore_Basalt");
                if (!basalt) continue;
                var depleted = new Material[original.Length];
                for (int j = 0; j < depleted.Length; j++) depleted[j] = basalt;
                minedRenderers[i].sharedMaterials = depleted;
            }
        }

        internal void ResetMining()
        {
            MiningHits = 0;
            if (minedRenderers == null) return;
            for (int i = 0; i < minedRenderers.Length; i++)
                if (minedRenderers[i]) minedRenderers[i].sharedMaterials = intactMaterials[i];
            minedRenderers = null;
            intactMaterials = null;
        }
    }
}
