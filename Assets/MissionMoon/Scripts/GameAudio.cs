using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    /// <summary>Bounded audio voices, helmet loops and world emitters. Master volume remains GamePreferences.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        [Range(0, 1)] public float effectsVolume = .75f;
        [Range(0, 1)] public float ambienceVolume = .65f;
        [Range(0, 1)] public float menuVolume = .14f;
        static GameAudio instance;
        MissionAudioLibrary library;
        readonly Dictionary<AudioCue, AudioClip> cues = new();
        readonly List<AudioClip> generated = new();
        readonly AudioSource[] voices = new AudioSource[10];
        readonly float[] lastCue = new float[13];
        int nextVoice, mission;
        float drillingUntil, nextMachineScan;
        Vector3 drillPoint;
        AudioSource music, breathing, jet, vehicle, drill, machine, ui;
        MoonCrashDirector director;
        MissionCheckpoint checkpoint;
        OxygenReserve oxygen;
        LunarCargoRover rover;
        ShipPowerMission power;
        SupplyTablet tablet;
        RightHandInventory inventory;
        PowerDevice activeMachine;
        bool menuScene, tabletOpen, hatchOpen, filterCarried, filterInstalled, panelCarried, panelInstalled, seated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            if (!instance) new GameObject("Mission audio").AddComponent<GameAudio>();
        }

        void Awake()
        {
            if (instance) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject);
            library = Resources.Load<MissionAudioLibrary>("MissionAudio");
            if (!library) { enabled = false; return; }
            foreach (var clip in new[] { library.breathe, library.brokenBones, library.itemDrop, library.itemPick,
                library.jetpack, library.shipFly, library.shipLand }) if (clip) clip.LoadAudioData();
            cues[AudioCue.Pickup] = library.itemPick; cues[AudioCue.Drop] = library.itemDrop; cues[AudioCue.Bones] = library.brokenBones;
            Synth(AudioCue.Landing, .24f, 45, .75f);
            Synth(AudioCue.Strike, .22f, 920, .7f);
            Synth(AudioCue.Repair, .24f, 470, .45f);
            Synth(AudioCue.Use, .12f, 560, .3f);
            Synth(AudioCue.Hatch, .8f, 110, .65f);
            Synth(AudioCue.Ui, .035f, 1150, .25f);
            Synth(AudioCue.Success, .38f, 523, .06f);
            Synth(AudioCue.Error, .15f, 180, .12f);
            Synth(AudioCue.Explosion, 1.1f, 35, .85f);
            var drillClip = MakeMotor(); generated.Add(drillClip);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source("Effect voice " + i, null, false, false);
            for (int i = 0; i < lastCue.Length; i++) lastCue[i] = -10;
            music = Source("Menu ambience", library.menuAmbience, true, false); music.ignoreListenerPause = true;
            breathing = Source("Helmet breathing", library.breathe, true, false);
            jet = Source("Oxygen jets", library.jetpack, true, false);
            vehicle = Source("Rover engine", library.shipFly, true, true);
            drill = Source("Drill contact", drillClip, true, true);
            machine = Source("Powered equipment", drillClip, true, true); machine.pitch = .45f;
            ui = Source("Interface feedback", null, false, false); ui.ignoreListenerPause = true;
            SceneManager.sceneLoaded += Bind;
        }

        AudioSource Source(string name, AudioClip clip, bool loop, bool spatial)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = loop; source.clip = clip; source.volume = 0;
            source.spatialBlend = spatial ? 1 : 0; source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2.5f; source.maxDistance = 55; source.dopplerLevel = 0;
            return source;
        }

        void Bind(Scene scene, LoadSceneMode mode)
        {
            foreach (var voice in voices) voice.Stop();
            foreach (var loop in new[] { breathing, jet, vehicle, drill, machine }) { loop.Stop(); loop.volume = 0; }
            director = FindAnyObjectByType<MoonCrashDirector>();
            bool listening = false;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener.isActiveAndEnabled) listening = true;
            var camera = director ? director.view : Camera.main;
            if (!listening && camera)
            {
                var listener = camera.GetComponent<AudioListener>();
                if (!listener) listener = camera.gameObject.AddComponent<AudioListener>();
                listener.enabled = true;
            }
            menuScene = scene.path == "Assets/MissionMoon/Scenes/Main Menu.unity";
            checkpoint = null; oxygen = null; power = null; tablet = null; activeMachine = null; inventory = null;
            rover = FindAnyObjectByType<LunarCargoRover>();
            mission = 0; drillingUntil = 0;
            if (director)
            {
                director.engineAudio.clip = library.shipFly;
                director.impactAudio.clip = library.shipLand;
                director.impactAudio.volume = .65f;
            }
            foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!button.GetComponent<UiAudioFeedback>()) button.gameObject.AddComponent<UiAudioFeedback>();
            foreach (var slider in FindObjectsByType<UnityEngine.UI.Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                slider.onValueChanged.AddListener(_ => Play(AudioCue.Ui, null, .35f));
        }

        bool Ready => director && director.InControl && !director.PlayerFailed && !PauseMenu.IsPaused && !MissionIntroSequence.Running &&
            !(checkpoint && checkpoint.Restoring);

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            Fade(music, menuScene && !MissionIntroSequence.Running ? menuVolume : 0, dt * .45f);
            if (director)
            {
                if (!checkpoint) checkpoint = director.GetComponent<MissionCheckpoint>();
                if (!oxygen) oxygen = director.player.GetComponent<OxygenReserve>();
                if (!power) power = director.GetComponent<ShipPowerMission>();
                if (!tablet) tablet = FindAnyObjectByType<SupplyTablet>();
                if (!inventory) inventory = director.player.GetComponent<RightHandInventory>();
            }
            bool alive = director && director.InControl && !director.PlayerFailed && !MissionIntroSequence.Running;
            float stress = oxygen ? 1 - Mathf.Clamp01(oxygen.Amount / 25) : 0;
            breathing.pitch = 1 + stress * .13f;
            Fade(breathing, alive && oxygen && oxygen.SuitLeak && !oxygen.Pressurized
                ? ambienceVolume * (.17f + stress * .09f) : 0, dt * .5f);
            Fade(jet, alive && oxygen && oxygen.Thrusting ? effectsVolume * .42f : 0, dt * 3);
            float speed = rover ? rover.CrashVelocity.magnitude : 0;
            if (rover) vehicle.transform.position = rover.transform.position;
            vehicle.pitch = .52f + Mathf.Clamp01(speed / 7) * .33f;
            Fade(vehicle, alive && rover && rover.Riding && !rover.Crashed ? effectsVolume * (.055f + Mathf.Clamp01(speed / 7) * .19f) : 0, dt * .8f);
            drill.transform.position = drillPoint;
            Fade(drill, Ready && Time.time < drillingUntil ? effectsVolume * .35f : 0, dt * 3);
            if (Time.unscaledTime >= nextMachineScan)
            {
                nextMachineScan = Time.unscaledTime + .5f; activeMachine = null;
                float nearest = 35;
                if (Ready)
                    foreach (var device in FindObjectsByType<PowerDevice>(FindObjectsSortMode.None))
                    {
                        if (device.kind == PowerDeviceKind.Solar || !device.Powered || device.NetworkConsumption < .01f) continue;
                        float distance = Vector3.Distance(device.transform.position, director.view.transform.position);
                        if (distance < nearest) { nearest = distance; activeMachine = device; }
                    }
            }
            if (activeMachine) machine.transform.position = activeMachine.transform.position;
            Fade(machine, Ready && activeMachine ? effectsVolume * .07f : 0, dt * .5f);
            ObserveActions();
        }

        void ObserveActions()
        {
            if (!Ready) { mission = 0; return; }
            var filter = director.airFilterMission;
            bool nowSeated = rover && rover.Riding || power && power.PilotSeated;
            if (mission > 0)
            {
                if (director.CurrentMissionNumber > mission) Play(AudioCue.Success, null, .6f);
                if (director.HatchOpen != hatchOpen) Play(AudioCue.Hatch, director.exitPoint.position, .6f);
                if (filter && filter.Carrying != filterCarried && filter.Carrying) Play(AudioCue.Pickup);
                if (filter && filter.Installed != filterInstalled && filter.Installed) Play(AudioCue.Use);
                if (power && power.Carrying != panelCarried && power.Carrying) Play(AudioCue.Pickup);
                if (power && power.PanelInstalled != panelInstalled && power.PanelInstalled) Play(AudioCue.Drop, power.installedPanel.transform.position, .65f);
                if (power && panelCarried && !power.Carrying && !power.PanelInstalled) Play(AudioCue.Drop, power.loosePanel.transform.position, .55f);
                if (tablet && tablet.IsOpen != tabletOpen) Play(AudioCue.Ui, null, .65f);
                if (nowSeated != seated) Play(AudioCue.Use);
            }
            mission = director.CurrentMissionNumber; hatchOpen = director.HatchOpen; seated = nowSeated;
            filterCarried = filter && filter.Carrying; filterInstalled = filter && filter.Installed;
            panelCarried = power && power.Carrying; panelInstalled = power && power.PanelInstalled;
            tabletOpen = tablet && tablet.IsOpen;
        }

        static void Fade(AudioSource source, float target, float step)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (target > 0 && !source.isPlaying) source.Play();
            else if (target == 0 && source.volume <= .0001f && source.isPlaying) source.Stop();
        }

        public static void Play(AudioCue cue, Vector3? position = null, float gain = 1)
        {
            var audio = instance;
            if (!audio || !audio.library || cue != AudioCue.Ui && !audio.Ready) return;
            int index = (int)cue;
            float delay = cue == AudioCue.Ui ? .07f : cue == AudioCue.Drop ? .12f : .045f;
            if (Time.unscaledTime - audio.lastCue[index] < delay) return;
            audio.lastCue[index] = Time.unscaledTime;
            if (!audio.cues.TryGetValue(cue, out var clip) || !clip) return;
            if (cue == AudioCue.Ui)
            {
                audio.ui.volume = audio.effectsVolume * .28f;
                audio.ui.PlayOneShot(clip, gain); return;
            }
            AudioSource voice = null;
            for (int i = 0; i < audio.voices.Length; i++)
            {
                var candidate = audio.voices[(audio.nextVoice + i) % audio.voices.Length];
                if (!candidate.isPlaying) { voice = candidate; break; }
            }
            voice ??= audio.voices[audio.nextVoice]; audio.nextVoice = (audio.nextVoice + 1) % audio.voices.Length;
            voice.Stop(); voice.clip = clip; voice.spatialBlend = position.HasValue ? 1 : 0;
            if (position.HasValue) voice.transform.position = position.Value;
            voice.volume = audio.effectsVolume * Mathf.Clamp01(gain) * .58f;
            voice.pitch = cue == AudioCue.Bones || cue == AudioCue.Success ? 1 : 1 + Mathf.Sin(Time.unscaledTime * 17) * .055f;
            voice.Play();
        }

        internal static void DrillAt(Vector3 position)
        {
            if (!instance) return;
            instance.drillPoint = position; instance.drillingUntil = Time.time + .24f;
        }

        internal static AudioSource CourierEngine(Transform parent)
        {
            if (!instance || !instance.library) return null;
            var source = instance.Source("Courier propulsion", instance.library.shipFly, true, true);
            source.transform.SetParent(parent, false); source.volume = 0; source.maxDistance = 150;
            return source;
        }

        void Synth(AudioCue cue, float duration, float frequency, float noise)
        {
            const int rate = 22050; var samples = new float[Mathf.CeilToInt(rate * duration)];
            var random = new System.Random(1701 + (int)cue); float low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate, progress = t / duration;
                low = Mathf.Lerp(low, (float)random.NextDouble() * 2 - 1, .3f);
                float pitch = cue == AudioCue.Success ? frequency * (progress < .33f ? 1 : progress < .66f ? 1.2599f : 1.4983f) : frequency * (1 - progress * .25f);
                float envelope = Mathf.Min(1, t / .005f) * Mathf.Min(1, (duration - t) / .005f) * Mathf.Exp(-progress * 4);
                samples[i] = (Mathf.Sin(2 * Mathf.PI * pitch * t) * (1 - noise) + low * noise) * envelope * .65f;
            }
            var clip = AudioClip.Create(cue.ToString(), samples.Length, 1, rate, false); clip.SetData(samples, 0);
            cues[cue] = clip; generated.Add(clip);
        }

        static AudioClip MakeMotor()
        {
            const int rate = 22050; var samples = new float[rate]; var random = new System.Random(928);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = (Mathf.Sin(2 * Mathf.PI * 90 * t) * .22f + Mathf.Sin(2 * Mathf.PI * 180 * t) * .12f + ((float)random.NextDouble() * 2 - 1) * .07f) * (.85f + .15f * Mathf.Sin(2 * Mathf.PI * 5 * t));
            }
            var clip = AudioClip.Create("Drill and machinery motor", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Bind;
            foreach (var clip in generated) if (clip) Destroy(clip);
            if (instance == this) instance = null;
        }
    }
}
