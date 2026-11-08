using UnityEngine;

namespace MissionMoon
{
    public sealed class CaveFallTrigger : MonoBehaviour
    {
        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<FirstPersonPlayer>();
            if (!player) return;
            FindAnyObjectByType<MoonCrashDirector>().EndCaveFall();
        }
    }
}
