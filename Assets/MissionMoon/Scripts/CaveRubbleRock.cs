using UnityEngine;

namespace MissionMoon
{
    [DisallowMultipleComponent]
    public sealed class CaveRubbleRock : MonoBehaviour
    {
        public CaveRubbleBarrier barrier;
        [Min(1)] public int cutsRequired = 4;
        public int Cuts { get; private set; }
        public bool Broken => Cuts >= cutsRequired;
        internal void RestoreCuts(int cuts) { Cuts = Mathf.Clamp(cuts, 0, cutsRequired); gameObject.SetActive(!Broken); }
        public float Progress => Mathf.Clamp01(Cuts / (float)cutsRequired);
        MaterialPropertyBlock damage;

        internal void Cut(Vector3 point, Vector3 normal)
        {
            if (Broken || !barrier) return;
            Cuts++;
            barrier.EmitCut(this, point, normal, Broken);
            if (Broken) gameObject.SetActive(false);
            else
            {
                if (damage == null) damage = new MaterialPropertyBlock();
                var renderer = GetComponent<MeshRenderer>();
                damage.SetColor("_BaseColor", renderer.sharedMaterial.GetColor("_BaseColor") * (1 - Progress * .16f));
                renderer.SetPropertyBlock(damage);
            }
        }

        internal void ResetRock()
        {
            Cuts = 0;
            GetComponent<MeshRenderer>().SetPropertyBlock(null);
            gameObject.SetActive(true);
        }
    }
}
