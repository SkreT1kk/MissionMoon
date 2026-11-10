using UnityEngine;

namespace MissionMoon
{
    public sealed class MissionAudioLibrary : ScriptableObject
    {
        public AudioClip breathe, brokenBones, itemDrop, itemPick, jetpack, menuAmbience, shipFly, shipLand;
    }

    public enum AudioCue { Pickup, Drop, Bones, Footstep, Landing, Strike, Repair, Use, Hatch, Ui, Success, Error, Explosion }
}
