using UnityEngine;

namespace MissionMoon
{
    public sealed class MissionIntroAudio : ScriptableObject
    {
        public AudioClip[] pilot = new AudioClip[7];
        public AudioClip[] computer = new AudioClip[8];
        public float[] pilotStart = new float[7];
        public float[] computerStart = new float[8];

        public AudioClip Clip(bool onboard, int number) => onboard ? computer[number - 1] : pilot[number - 1];
        public float StartOffset(bool onboard, int number) => onboard ? computerStart[number - 1] : pilotStart[number - 1];
    }
}
