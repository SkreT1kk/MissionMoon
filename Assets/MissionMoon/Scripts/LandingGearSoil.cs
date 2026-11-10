using UnityEngine;

namespace MissionMoon
{
    /// <summary>Decorative regolith stays on the surface; it never changes the ship or its collisions.</summary>
    [DisallowMultipleComponent]
    public sealed class LandingGearSoil : MonoBehaviour
    {
        public MoonCrashDirector director;
        public GameObject piles;

        void LateUpdate()
        {
            if (!director || !piles) return;
            bool visible = director.HasImpacted && (director.InControl || director.Elapsed >= 11.6f);
            if (piles.activeSelf != visible) piles.SetActive(visible);
        }
    }
}
