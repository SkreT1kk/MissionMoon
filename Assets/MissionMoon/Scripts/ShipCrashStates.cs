using System;
using UnityEngine;

namespace MissionMoon
{
    // Applied after the baked hatch clip, which also contains keys for static FBX parts.
    public sealed class ShipCrashStates : MonoBehaviour
    {
        [Serializable]
        public sealed class Part
        {
            public Transform target;
            public Vector3 position, scale, pivot;
            public Quaternion rotation;
            public bool landingGear, brokenGear;
            public MeshFilter filter;
            public Mesh intactMesh, damagedMesh;
            public Renderer renderer;
            public Material[] intactMaterials, damagedMaterials;
            public Vector3 damageOffset, damageAngles;
            public bool hasLandedPose;
            public Vector3 landedPosition, landedScale;
            public Quaternion landedRotation;
        }

        public Part[] parts;
        public GameObject exposedEquipment;
        public GameObject groundFragments;
        public Transform debris;
        public Vector3 debrisAttachedPosition, debrisLandedPosition;
        public Quaternion debrisAttachedRotation, debrisLandedRotation;
        [Range(0, 1)] public float deployment = 1;
        [Range(0, 1)] public float damage;

        // Capture the scene-authored pose before the FBX clip or intro changes transforms.
        // This keeps direct Scene view edits authoritative for the post-crash landing gear.
        public void CaptureLandedGearPose()
        {
            foreach (var p in parts)
            {
                if (!p.landingGear || !p.target) continue;
                p.landedPosition = p.target.localPosition;
                p.landedRotation = p.target.localRotation;
                p.landedScale = p.target.localScale;
                p.hasLandedPose = true;
            }
        }

        public void Apply(float gear, float crash, float debrisTravel = 1)
        {
            deployment = Mathf.Clamp01(gear);
            damage = Mathf.Clamp01(crash);
            foreach (var p in parts)
            {
                if (!p.target) continue;
                var position = p.position;
                var rotation = p.rotation;
                if (p.landingGear)
                {
                    // Rotate each assembly about its original shoulder; the folded pose is inside the hull.
                    var fold = Quaternion.AngleAxis(Mathf.Sign(p.pivot.z) * 125 * (1 - deployment), Vector3.right);
                    position = p.pivot + fold * (position - p.pivot);
                    rotation = fold * rotation;
                    p.target.gameObject.SetActive(deployment > .015f);
                    if (p.brokenGear)
                    {
                        var buckle = Quaternion.Euler(38 * damage, 0, -12 * damage);
                        position = p.pivot + buckle * (position - p.pivot);
                        rotation = buckle * rotation;
                    }
                }
                p.target.localPosition = position + p.damageOffset * damage;
                p.target.localRotation = Quaternion.Euler(p.damageAngles * damage) * rotation;
                p.target.localScale = p.scale;
                if (p.landingGear && p.hasLandedPose)
                {
                    p.target.localPosition = Vector3.Lerp(p.target.localPosition, p.landedPosition, damage);
                    p.target.localRotation = Quaternion.Slerp(p.target.localRotation, p.landedRotation, damage);
                    p.target.localScale = Vector3.Lerp(p.scale, p.landedScale, damage);
                }
                bool damaged = damage > .03f;
                if (p.filter && p.damagedMesh)
                {
                    var mesh = damaged ? p.damagedMesh : p.intactMesh;
                    if (p.filter.sharedMesh != mesh)
                    {
                        p.filter.sharedMesh = mesh;
                        if (p.target.TryGetComponent<MeshCollider>(out var collider)) collider.sharedMesh = mesh;
                    }
                }
                if (p.renderer && p.damagedMaterials != null && p.damagedMaterials.Length > 0)
                    p.renderer.sharedMaterials = damaged ? p.damagedMaterials : p.intactMaterials;
            }
            if (groundFragments) groundFragments.SetActive(damage > .03f && debrisTravel > .75f);
            if (exposedEquipment) exposedEquipment.SetActive(damage > .03f);
            if (debris)
            {
                debris.gameObject.SetActive(damage > .03f);
                float u = Mathf.Clamp01(debrisTravel);
                debris.localPosition = Vector3.Lerp(debrisAttachedPosition, debrisLandedPosition, u)
                    + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 1.8f);
                debris.localRotation = Quaternion.Slerp(debrisAttachedRotation, debrisLandedRotation, u)
                    * Quaternion.Euler(0, 0, Mathf.Sin(u * Mathf.PI) * 140);
                // The hull can list after the crash; detached armour rests on the ground independently.
                if (u > .7f && debris.TryGetComponent<Renderer>(out var fragmentRenderer))
                    debris.position += Vector3.up * ((.025f - fragmentRenderer.bounds.min.y)
                        * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 1, u)));
            }
        }

        public void EvaluateIntro(float seconds)
        {
            float gear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7.0f, 9.5f, seconds));
            float crash = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(10, 10.65f, seconds));
            Apply(gear, crash, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(10, 12.1f, seconds)));
        }

        // Future repair objectives can restore these systems separately.
        public void RestoreShip() { Apply(1, 0); }
    }
}
