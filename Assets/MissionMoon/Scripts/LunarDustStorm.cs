using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon
{
    [DefaultExecutionOrder(300)]
    public sealed class LunarDustStorm : MonoBehaviour
    {
        [Min(1)] public float warningSeconds = 15;
        [Min(1)] public float stormSeconds = 30;
        [Header("Wind gusts")]
        [Min(.1f)] public float exposureBeforeGust = 2.5f;
        [Min(1)] public float gustInterval = 8;
        [Min(0)] public float gustSpeed = 10;
        [Min(0)] public float gustLift = 3.2f;
        public bool Warning => state == Weather.Warning;
        public bool Active => state == Weather.Storm;
        public float Remaining => remaining;
        public float Strength { get; private set; }
        enum Weather { Calm, Warning, Storm }
        Weather state;
        LunarDayNight cycle;
        MoonCrashDirector director;
        bool armed = true, fogOverridden, originalFog;
        float remaining, originalDensity;
        FogMode originalMode;
        Color originalFogColor;
        ParticleSystem dust, grains;
        Material particleMaterial;
        AudioSource wind, alert;
        AudioLowPassFilter muffler;
        AudioClip windClip, alertClip;
        int lastBeep = -1;
        float exposure, gustCooldown;
        int gustCount;
        FirstPersonPlayer player;
        CanvasGroup banner;
        UnityEngine.UI.Image haze;
        TextMeshProUGUI title, instruction;
        static readonly Vector3 WindDirection = new Vector3(1, -.025f, .43f).normalized;

        internal void Initialize(LunarDayNight daylight, MoonCrashDirector owner)
        {
            cycle = daylight; director = owner;
            originalFog = RenderSettings.fog; originalMode = RenderSettings.fogMode;
            originalDensity = RenderSettings.fogDensity; originalFogColor = RenderSettings.fogColor;
        }

        void Update()
        {
            if (!cycle || !director) return;
            if (PauseMenu.IsPaused) return;
            if (!director.InControl || director.PlayerFailed)
            {
                if (banner) banner.alpha = 0;
                if (haze) haze.color = Color.clear;
                if (wind) wind.volume = 0;
                return;
            }
            if (!banner) Build();
            Tick(Time.deltaTime);
            ApplyWindHazard(Time.deltaTime);
            ApplyEffects();
        }

        void ApplyWindHazard(float seconds)
        {
            gustCooldown = Mathf.Max(0, gustCooldown - seconds);
            if (!Active || Strength < .6f || director.InStormShelter || !director.player.enabled)
            { exposure = 0; return; }
            if (!player) player = director.player.GetComponent<FirstPersonPlayer>();
            exposure += Mathf.Max(0, seconds);
            if (exposure < exposureBeforeGust || gustCooldown > 0) return;
            var direction = Quaternion.Euler(0, Mathf.Sin(gustCount * 2.4f) * 20, 0) *
                new Vector3(WindDirection.x, 0, WindDirection.z).normalized;
            if (!player.ApplyStormGust(direction * gustSpeed + Vector3.up * gustLift)) return;
            exposure = 0; gustCooldown = gustInterval; gustCount++;
            var economy = director.GetComponent<LunarEconomy>();
            if (economy) economy.Notify("ПОРЫВ БУРИ · ВАС УНОСИТ");
        }

        internal void Tick(float seconds)
        {
            if (state == Weather.Calm)
            {
                if (cycle.SunVisibility > .6f) armed = true;
                if (armed && cycle.SunVisibility < .25f)
                { state = Weather.Warning; remaining = warningSeconds; armed = false; lastBeep = -1; }
            }
            else
            {
                remaining = Mathf.Max(0, remaining - Mathf.Max(0, seconds));
                if (remaining <= 0)
                {
                    if (state == Weather.Warning) { state = Weather.Storm; remaining = stormSeconds; }
                    else state = Weather.Calm;
                }
            }
            Strength = state == Weather.Storm
                ? Mathf.SmoothStep(0, 1, (stormSeconds - remaining) / 3) * Mathf.SmoothStep(0, 1, remaining / 4)
                : 0;
        }

        void ApplyEffects()
        {
            bool sheltered = director.InStormShelter;
            bool visible = state != Weather.Calm;
            banner.alpha = visible ? 1 : 0;
            if (visible)
            {
                int seconds = Mathf.CeilToInt(remaining);
                title.text = Warning ? $"БУРЯ ЧЕРЕЗ {seconds:00} С" : $"ПЫЛЕВАЯ БУРЯ · {seconds:00} С";
                instruction.text = Warning ? "Доберись до ближайшего укрытия" : sheltered
                    ? "В УКРЫТИИ · Дождись окончания бури" : "Порывы сносят с ног. Укройся в корабле";
                int beat = Warning && (seconds == Mathf.CeilToInt(warningSeconds) || seconds == 10 || seconds <= 5) ? seconds : -1;
                if (beat >= 0 && beat != lastBeep) { alert.PlayOneShot(alertClip); lastBeep = beat; }
            }
            var origin = director.view.transform.position - WindDirection * 16 + Vector3.up * 3;
            dust.transform.position = grains.transform.position = origin;
            float activity = Strength + (Warning ? .025f : 0);
            var clouds = dust.emission; clouds.rateOverTime = activity * 85;
            var sand = grains.emission; sand.rateOverTime = activity * 600;
            if (activity > 0)
            {
                if (!dust.isPlaying) dust.Play();
                if (!grains.isPlaying) grains.Play();
            }
            else
            {
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                grains.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            wind.volume = Strength * (sheltered ? .035f : .20f);
            if (Strength > 0 && !wind.isPlaying) wind.Play();
            muffler.cutoffFrequency = sheltered ? 650 : 6000;
            haze.color = new Color(.38f, .36f, .32f, sheltered ? 0 : Strength * .27f);
            if (Strength > 0)
            {
                fogOverridden = true;
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.Lerp(originalFogColor, new Color(.27f, .28f, .29f), Strength);
                RenderSettings.fogDensity = Mathf.Lerp(originalFog ? originalDensity : 0, .045f, Strength);
            }
            else RestoreFog();
        }

        void Build()
        {
            particleMaterial = new Material(director.dust.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            particleMaterial.name = "Storm dust · transparent";
            dust = MakeParticles("Storm dust sheets", .8f, 2.2f, .22f, 400);
            grains = MakeParticles("Storm airborne grains", .04f, .12f, .70f, 1600);
            windClip = MakeWind(); alertClip = MakeAlert();
            wind = gameObject.AddComponent<AudioSource>(); wind.clip = windClip;
            wind.loop = true; wind.playOnAwake = false; wind.volume = 0; wind.Play();
            muffler = gameObject.AddComponent<AudioLowPassFilter>();
            alert = new GameObject("Storm warning sound").AddComponent<AudioSource>();
            alert.transform.SetParent(transform, false); alert.playOnAwake = false; alert.volume = .16f;
            if (director.impactAudio)
                wind.outputAudioMixerGroup = alert.outputAudioMixerGroup = director.impactAudio.outputAudioMixerGroup;

            var canvas = director.status.GetComponentInParent<Canvas>();
            var fog = new GameObject("Storm visor haze", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fog.transform.SetParent(canvas.transform, false);
            var fogRect = (RectTransform)fog.transform; fogRect.anchorMin = Vector2.zero; fogRect.anchorMax = Vector2.one;
            fogRect.offsetMin = fogRect.offsetMax = Vector2.zero; fogRect.SetAsFirstSibling();
            haze = fog.GetComponent<UnityEngine.UI.Image>(); haze.raycastTarget = false; haze.color = Color.clear;
            var panel = new GameObject("Storm warning", typeof(RectTransform), typeof(CanvasGroup), typeof(HudPlateGraphic));
            var rect = (RectTransform)panel.transform; rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -154); rect.sizeDelta = new Vector2(680, 88);
            var plate = panel.GetComponent<HudPlateGraphic>(); plate.color = new Color(.08f, .05f, .035f, .94f); plate.raycastTarget = false;
            banner = panel.GetComponent<CanvasGroup>(); banner.alpha = 0; banner.blocksRaycasts = banner.interactable = false;
            Label(panel.transform, "Alarm symbol", "!", 18, -11, 32, 56, 42, new Color32(255, 178, 77, 255));
            title = Label(panel.transform, "Storm countdown", "", 66, -10, 590, 30, 25, new Color32(255, 178, 77, 255));
            instruction = Label(panel.transform, "Shelter instruction", "", 66, -46, 590, 30, 21, new Color32(247, 244, 236, 255));
        }

        ParticleSystem MakeParticles(string name, float minSize, float maxSize, float alpha, int limit)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.LookRotation(WindDirection);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(12, 19);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new Color(.64f, .61f, .54f, alpha); main.maxParticles = limit;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(38, 11, 7);
            var emission = ps.emission; emission.rateOverTime = 0;
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(1, .65f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var noise = ps.noise; noise.enabled = true; noise.strength = .7f; noise.frequency = .35f; noise.scrollSpeed = .6f;
            var collision = ps.collision; collision.enabled = true; collision.type = ParticleSystemCollisionType.World;
            collision.quality = ParticleSystemCollisionQuality.Low; collision.lifetimeLoss = 1;
            var renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return ps;
        }

        TextMeshProUGUI Label(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var rect = label.rectTransform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(w, h);
            label.font = director.status.font; label.fontSize = size; label.text = text; label.color = color;
            label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        static AudioClip MakeWind()
        {
            const int rate = 22050;
            var samples = new float[rate * 4]; var random = new System.Random(7401); float low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                low = Mathf.Lerp(low, (float)random.NextDouble() * 2 - 1, .09f);
                float t = (float)i / samples.Length;
                samples[i] = low * (.55f + .2f * Mathf.Sin(t * Mathf.PI * 4) + .15f * Mathf.Sin(t * Mathf.PI * 10));
            }
            // Cross-fade the end to the beginning to avoid a click at the loop seam.
            for (int i = 0; i < 400; i++) samples[samples.Length - 400 + i] = Mathf.Lerp(samples[samples.Length - 400 + i], samples[i], i / 399f);
            var clip = AudioClip.Create("Lunar storm rumble", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }

        static AudioClip MakeAlert()
        {
            const int rate = 22050; var samples = new float[3308];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Sin(i * 2 * Mathf.PI * 740 / rate) * Mathf.Sin(Mathf.PI * i / samples.Length) * .3f;
            var clip = AudioClip.Create("Storm warning pulse", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }

        void RestoreFog()
        {
            if (!fogOverridden) return;
            RenderSettings.fog = originalFog; RenderSettings.fogMode = originalMode;
            RenderSettings.fogDensity = originalDensity; RenderSettings.fogColor = originalFogColor; fogOverridden = false;
        }

        void OnDisable()
        {
            exposure = gustCooldown = 0;
            RestoreFog();
            if (banner) banner.alpha = 0;
            if (haze) haze.color = Color.clear;
            if (wind) wind.Stop();
            if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (grains) grains.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDestroy()
        {
            if (banner) Destroy(banner.gameObject);
            if (haze) Destroy(haze.gameObject);
            if (particleMaterial) Destroy(particleMaterial);
            if (windClip) Destroy(windClip);
            if (alertClip) Destroy(alertClip);
        }
    }
}
