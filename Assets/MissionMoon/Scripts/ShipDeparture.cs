using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    /// <summary>Departure with a player-controlled oxygen boost. The checkpoint remains on the surface.</summary>
    public sealed class ShipDeparture : MonoBehaviour
    {
        public bool Active { get; private set; }
        public bool Finished { get; private set; }
        internal float Elapsed { get; private set; }
        MoonCrashDirector director;
        ShipPowerMission power;
        OxygenReserve oxygen;
        PauseMenu pause;
        Vector3 origin, forward, side, cockpitPosition;
        Quaternion initialRotation, cockpitRotation;
        Canvas canvas;
        CanvasGroup warning, ending;
        UnityEngine.UI.Image blackout, oxygenFill;
        TextMeshProUGUI chapter, caption, subtitle, countdown, oxygenLabel, telemetry, ventHint;
        UnityEngine.UI.Button menuButton;
        ParticleSystem launchDust;
        readonly ParticleSystem[] vents = new ParticleSystem[2];
        AudioSource gas;
        int previousStage = -1;
        bool originalFog;
        bool venting;
        float motionClock, boostBlend, ignitionKick;
        static readonly Color Cream = new Color32(246, 239, 221, 255);
        static readonly Color Amber = new Color32(255, 178, 77, 255);

        public bool TryBegin()
        {
            if (Active) return false;
            director = GetComponent<MoonCrashDirector>();
            power = GetComponent<ShipPowerMission>();
            if (!director || !power || !director.InControl || director.PlayerFailed ||
                !power.PilotSeated || !power.FinalSystemsChecked || !power.MethaneFueled ||
                !director.crashStates || !director.crashStates.AllRepaired || director.HatchOpen ||
                !director.airFilterMission.Installed) return false;
            oxygen = director.player.GetComponent<OxygenReserve>();
            if (!oxygen.Pressurized || oxygen.Amount < oxygen.capacity * .99f) return false;
            Active = true;
            // Stop interaction immediately; take the save before moving any ship part.
            director.enabled = false;
            StartCoroutine(Prepare());
            return true;
        }

        IEnumerator Prepare()
        {
            var checkpoint = GetComponent<MissionCheckpoint>();
            if (checkpoint) yield return checkpoint.SaveBeforeDeparture();
            origin = director.ship.position;
            initialRotation = director.ship.rotation;
            forward = Vector3.ProjectOnPlane(director.cockpitLook.position - director.cockpit.position, Vector3.up).normalized;
            side = Vector3.Cross(Vector3.up, forward).normalized;
            cockpitPosition = director.ship.InverseTransformPoint(director.view.transform.position);
            cockpitRotation = Quaternion.Inverse(director.ship.rotation) * director.view.transform.rotation;
            director.EnterDeparture();
            power.enabled = false;
            pause = FindAnyObjectByType<PauseMenu>();
            originalFog = RenderSettings.fog;
            RenderSettings.fog = false;
            BuildPresentation();
            BuildEffects();
            director.engineAudio.volume = .12f;
            director.engineAudio.Play();
            director.alarmAudio.Stop();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Evaluate(0);
        }

        void Update()
        {
            if (!Active || Finished || !canvas || PauseMenu.IsPaused) return;
            var keyboard = Keyboard.current;
            bool held = Application.isFocused && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            Advance(Time.deltaTime, held);
        }

        internal void Advance(float seconds, bool oxygenHeld)
        {
            if (!Active || Finished || !canvas || PauseMenu.IsPaused) return;
            float delta = Mathf.Max(0, seconds);
            bool wasVenting = venting;
            venting = Elapsed >= 10 && Elapsed < 15 && oxygenHeld;
            motionClock += delta;
            if (venting && !wasVenting) ignitionKick = 1;
            ignitionKick *= Mathf.Exp(-delta * 5);
            boostBlend = Mathf.Lerp(boostBlend, venting ? 1 : 0, 1 - Mathf.Exp(-delta * (venting ? 8 : 5)));
            float next = Elapsed < 10 ? Mathf.Min(10, Elapsed + delta) :
                Elapsed < 15 ? (venting ? Mathf.Min(15, Elapsed + delta) : Elapsed) :
                Mathf.Min(25, Elapsed + delta);
            Evaluate(next);
            if (Elapsed >= 25) Complete();
        }

        internal void Evaluate(float seconds)
        {
            if (!canvas) return;
            float t = Mathf.Clamp(seconds, 0, 25);
            Elapsed = t;
            int stage = t < 3 ? 0 : t < 7 ? 1 : t < 10 ? 2 : t < 15 ? 3 : t < 22 ? 4 : 5;
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 7, t));
            float vent = Mathf.InverseLerp(10, 15, t);
            float escape = Mathf.Clamp01((t - 15) / 8);
            float altitude = t < 7 ? lift * 5 : t < 10 ? 5 + Mathf.Sin((t - 7) * 3) * .35f :
                t < 15 ? Mathf.Lerp(5, 12, vent) : 12 + 260 * escape * escape;
            float distance = t < 10 ? lift * 3 : t < 15 ? Mathf.Lerp(3, 15, vent) : 15 + 380 * escape * escape;
            var pathPosition = origin + Vector3.up * altitude + forward * distance;
            float pitch = t < 7 ? -12 * lift : t < 10 ? -12 + Mathf.Sin(t * 4) * 4 :
                t < 15 ? Mathf.Lerp(-12, -18, vent) : Mathf.Lerp(-18, -43, escape);
            float roll = t >= 7 && t < 15 ? Mathf.Sin(t * 5) * (1 - vent) * 4 : 0;
            var flight = Quaternion.LookRotation(forward) * Quaternion.Euler(pitch, 0, roll);
            var pathRotation = Quaternion.Slerp(initialRotation, flight, Mathf.Clamp01((t - 2) / 3));
            // Keep real-time vibration independent of the oxygen-driven timeline, which can wait for Shift.
            float motionEnvelope = t >= 10 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(15, 16, t)) : 0;
            float vibration = boostBlend * motionEnvelope;
            float clock = motionClock;
            var bodyOffset = side * (Mathf.Sin(clock * 1.9f) * .035f * motionEnvelope
                    + (Mathf.Sin(clock * 37) + .45f * Mathf.Sin(clock * 61)) * .045f * vibration)
                + Vector3.up * ((Mathf.Sin(clock * 43) + .35f * Mathf.Sin(clock * 73)) * .065f * vibration
                    + Mathf.Sin(clock * 2.8f) * .055f * motionEnvelope
                    + .12f * ignitionKick * motionEnvelope);
            var bodyAngles = new Vector3(
                Mathf.Sin(clock * 2.1f) * .7f * motionEnvelope
                    + (Mathf.Sin(clock * 31) * 1.15f + Mathf.Sin(clock * 11) * .65f) * vibration - ignitionKick * 1.8f * motionEnvelope,
                Mathf.Sin(clock * 1.5f) * .25f * motionEnvelope + Mathf.Sin(clock * 23) * .45f * vibration,
                Mathf.Sin(clock * 1.7f) * 1.1f * motionEnvelope
                    + (Mathf.Sin(clock * 27) * 1.8f + Mathf.Sin(clock * 9) * .8f) * vibration);
            director.ship.SetPositionAndRotation(pathPosition + bodyOffset, pathRotation * Quaternion.Euler(bodyAngles));
            director.crashStates.Apply(1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5, 9, t)), 0);

            bool cockpit = t < 3 || t >= 7 && t < 10;
            // Exterior cameras track the flight path, so they do not cancel out the hull's vibration.
            var center = pathPosition + pathRotation * director.ship.InverseTransformPoint(
                director.visual.TransformPoint(new Vector3(0, 3.05f, 0)));
            var camera = director.view;
            if (cockpit)
            {
                camera.transform.SetPositionAndRotation(director.ship.TransformPoint(cockpitPosition),
                    director.ship.rotation * cockpitRotation);
                camera.fieldOfView = 68;
            }
            else
            {
                Vector3 location = t < 7 ? pathPosition - forward * 14 + side * 13 + Vector3.up * 7 :
                    t < 15 ? pathPosition + forward * 16 + side * 13 + Vector3.up * 6 :
                    t < 19 ? Vector3.Lerp(origin, pathPosition, .45f) - forward * 20 + side * 17 + Vector3.up * 9 :
                    origin - forward * 58 + side * 65 + Vector3.up * 38;
                camera.transform.SetPositionAndRotation(location, Quaternion.LookRotation(center - location));
                camera.fieldOfView = t < 19 ? 48 : 54;
            }
            float shake = stage == 2 ? .08f : stage == 3 ? .035f * (1 - vent) : stage < 2 ? .012f * lift : 0;
            camera.transform.position += camera.transform.rotation * new Vector3(Mathf.Sin(t * 47), Mathf.Sin(t * 61), 0) * shake;
            if (shake > 0) camera.transform.rotation *= Quaternion.Euler(Mathf.Sin(t * 53) * shake * 12, 0, Mathf.Sin(t * 41) * shake * 8);

            if (stage != previousStage)
            {
                if (stage == 1) { director.thruster.Play(); launchDust.Play(); }
                if (stage == 2) director.alarmAudio.Play();
                if (stage >= 4) { director.alarmAudio.Stop(); gas.Stop(); foreach (var ps in vents) ps.Stop(); launchDust.Stop(); }
                previousStage = stage;
            }
            bool release = stage == 3 && venting;
            if (release)
            {
                foreach (var ps in vents) if (!ps.isPlaying) ps.Play();
                if (!gas.isPlaying) gas.Play();
            }
            else
            {
                foreach (var ps in vents) if (ps.isPlaying) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (gas.isPlaying) gas.Stop();
            }
            oxygen.VentForDeparture(1 - vent);
            director.engineAudio.volume = (t < 3 ? Mathf.Lerp(.12f, .32f, t / 3) : stage == 2 ? .24f : .44f) * (1 - Mathf.InverseLerp(22, 25, t));
            director.engineAudio.pitch = stage == 2 ? .74f + .1f * Mathf.Sin(t * 13) : Mathf.Lerp(.8f, 1.2f, lift);
            director.engineLight.intensity = t < 3 ? 2 + t : 10 + Mathf.Sin(t * 29) * 2;
            director.warningLight.intensity = stage == 2 || stage == 3 ? (Mathf.Sin(t * 9) > 0 ? 4 : .4f) : .5f;
            if (t > 22) { var e = director.thruster.emission; e.rateOverTime = Mathf.Lerp(180, 0, Mathf.InverseLerp(22, 25, t)); }

            chapter.text = stage < 2 ? "ВОЗВРАЩЕНИЕ  /  ЗАПУСК" : stage < 4 ? "ВОЗВРАЩЕНИЕ  /  АВАРИЙНЫЙ РЕЖИМ" : "ВОЗВРАЩЕНИЕ  /  КУРС НА ЗЕМЛЮ";
            telemetry.text = $"ВЫСОТА  {altitude:000} м     •     ДВИГАТЕЛЬ  {(stage == 2 ? "НЕСТАБИЛЕН" : "ВКЛ.")}";
            countdown.text = stage == 0 ? Mathf.CeilToInt(3 - t).ToString() : "";
            caption.text = stage == 0 ? "ПРЕДСТАРТОВЫЙ ОТСЧЁТ" : stage == 1 ? "ОТРЫВ ОТ ПОВЕРХНОСТИ" :
                stage == 2 ? "ТЯГИ НЕ ХВАТАЕТ" : stage == 3 ?
                (release ? "СБРОС КИСЛОРОДА · УДЕРЖИВАЙ SHIFT" : "НУЖНА ДОПОЛНИТЕЛЬНАЯ ТЯГА") : "ТРАЕКТОРИЯ СТАБИЛЬНА";
            caption.color = stage == 2 || stage == 3 ? Amber : Cream;
            subtitle.text = stage == 0 ? "Люк закрыт. Топливо подано. Запускаем двигатель." :
                stage == 1 ? "Есть отрыв. Набираем высоту." :
                stage == 2 ? "Тяги не хватает. Корабль теряет устойчивость." :
                stage == 3 ? (release ? "Кислород выходит через нижние клапаны. Продолжай держать Shift." :
                    "Зажми Shift, чтобы выпустить кислород вниз и помочь кораблю набрать высоту.") :
                "Корпус выровнен. Основной двигатель выводит корабль с Луны.";
            warning.alpha = stage == 2 || stage == 3 ? 1 : 0;
            oxygenFill.fillAmount = 1 - vent;
            oxygenFill.rectTransform.sizeDelta = new Vector2(584 * (1 - vent), 10);
            oxygenLabel.text = $"КИСЛОРОД  {Mathf.RoundToInt((1 - vent) * 100)}%";
            ventHint.text = stage == 2 ? "ПРИГОТОВЬСЯ ВЫПУСТИТЬ КИСЛОРОД" :
                release ? "ДЕРЖИ SHIFT · ДОПОЛНИТЕЛЬНАЯ ТЯГА" : "УДЕРЖИВАЙ SHIFT — КИСЛОРОД ВНИЗ";
            blackout.color = new Color(0, 0, 0, Mathf.InverseLerp(22.5f, 25, t));
        }

        void Complete()
        {
            if (Finished) return;
            Finished = true;
            director.engineAudio.Stop(); director.alarmAudio.Stop(); gas.Stop();
            director.thruster.Stop(); director.engineLight.intensity = 0;
            chapter.gameObject.SetActive(false); telemetry.gameObject.SetActive(false);
            caption.transform.parent.gameObject.SetActive(false);
            ending.alpha = 1; ending.interactable = ending.blocksRaycasts = true;
            if (pause) pause.enabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            EventSystem.current?.SetSelectedGameObject(menuButton.gameObject);
        }

        void BuildEffects()
        {
            var main = director.thruster.main;
            main.startLifetime = .42f; main.startSpeed = 20; main.startSize = .38f;
            main.startColor = new Color(.25f, .65f, 1, .8f); main.loop = true;
            var shape = director.thruster.shape; shape.angle = 7; shape.radius = .19f;
            var emission = director.thruster.emission; emission.rateOverTime = 180;
            launchDust = Instantiate(director.dust, origin + Vector3.up * .35f, Quaternion.Euler(-90, 0, 0));
            launchDust.name = "Launch regolith";
            launchDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dustMain = launchDust.main; dustMain.loop = true; dustMain.startSpeed = 4;
            dustMain.startLifetime = 1.7f; dustMain.startSize = .65f;
            var dustEmission = launchDust.emission; dustEmission.rateOverTime = 90;
            var dustShape = launchDust.shape; dustShape.shapeType = ParticleSystemShapeType.Circle; dustShape.radius = 2.5f;
            for (int i = 0; i < vents.Length; i++)
            {
                var go = new GameObject("Downward oxygen vent " + i);
                go.transform.SetParent(director.visual, false);
                go.transform.localPosition = new Vector3(-1.4f, 1.3f, i == 0 ? -.85f : .85f);
                go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = ps.main; m.loop = true; m.startLifetime = .8f; m.startSpeed = 13;
                m.startSize = new ParticleSystem.MinMaxCurve(.3f, .6f); m.startColor = new Color(.75f, .9f, 1, 1);
                m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 400;
                var e = ps.emission; e.rateOverTime = 100;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 9; s.radius = .06f;
                var color = ps.colorOverLifetime; color.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white, 0),new GradientColorKey(new Color(.58f,.78f,1),1)},
                    new[]{new GradientAlphaKey(.9f,0),new GradientAlphaKey(.75f,.35f),new GradientAlphaKey(0,1)});
                color.color = gradient;
                var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .25f, 1, 1.8f));
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = director.thruster.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.4f; renderer.velocityScale = .03f;
                vents[i] = ps;
            }
            gas = gameObject.AddComponent<AudioSource>();
            gas.clip = Resources.Load<MissionAudioLibrary>("MissionAudio").jetpack;
            gas.outputAudioMixerGroup = director.engineAudio.outputAudioMixerGroup;
            gas.loop = true; gas.playOnAwake = false; gas.volume = .5f; gas.pitch = .8f;
        }

        void BuildPresentation()
        {
            var root = new GameObject("Departure presentation", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 80;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            blackout = Box("Flight fade", root.transform, Vector2.one * .5f, Vector2.zero, Vector2.zero, Color.clear);
            Stretch(blackout.rectTransform);
            Box("Top letterbox", root.transform, new Vector2(.5f, 1), new Vector2(0, -42), new Vector2(2600, 84), Color.black);
            Box("Bottom letterbox", root.transform, new Vector2(.5f, 0), new Vector2(0, 42), new Vector2(2600, 84), Color.black);
            chapter = Label("Flight chapter", root.transform, new Vector2(0, 1), new Vector2(56, -42), new Vector2(1200, 36), 20, Amber, TextAlignmentOptions.MidlineLeft);
            telemetry = Label("Flight telemetry", root.transform, new Vector2(1, 1), new Vector2(-56, -42), new Vector2(620, 30), 16, Cream, TextAlignmentOptions.MidlineRight);
            var strip = Plate("Transmission", root.transform, new Vector2(.5f, 0), new Vector2(0, 172), new Vector2(1140, 140));
            caption = Label("Flight status", strip, new Vector2(.5f,.5f), new Vector2(0, 34), new Vector2(1052, 36), 22, Cream, TextAlignmentOptions.Center);
            subtitle = Label("Flight subtitle", strip, new Vector2(.5f,.5f), new Vector2(0, -21), new Vector2(1052, 64), 21, Cream, TextAlignmentOptions.Center);
            countdown = Label("Ignition countdown", root.transform, Vector2.one * .5f, Vector2.zero, new Vector2(240, 150), 90, Cream, TextAlignmentOptions.Center);
            var warningRect = Plate("Oxygen release", root.transform, new Vector2(.5f, 1), new Vector2(0, -186), new Vector2(680, 148));
            warning = warningRect.gameObject.AddComponent<CanvasGroup>(); warning.alpha = 0; warning.blocksRaycasts = false;
            oxygenLabel = Label("Venting oxygen", warningRect, Vector2.one * .5f, new Vector2(0, 33), new Vector2(600, 38), 25, Amber, TextAlignmentOptions.Center);
            ventHint = Label("Oxygen boost control", warningRect, Vector2.one * .5f, new Vector2(0, -46), new Vector2(620, 30), 16, Cream, TextAlignmentOptions.Center);
            Box("Reserve track", warningRect, Vector2.one * .5f, new Vector2(0, -10), new Vector2(584, 10), new Color(.22f,.34f,.38f));
            oxygenFill = Box("Reserve level", warningRect, Vector2.one * .5f, new Vector2(0, -10), new Vector2(584, 10), Amber);
            oxygenFill.rectTransform.pivot = new Vector2(0, .5f);
            oxygenFill.rectTransform.anchoredPosition = new Vector2(-292, -10);

            var card = Plate("Return home", root.transform, Vector2.one * .5f, Vector2.zero, new Vector2(820, 430));
            ending = card.gameObject.AddComponent<CanvasGroup>(); ending.alpha = 0; ending.interactable = ending.blocksRaycasts = false;
            Label("Final chapter", card, Vector2.one * .5f, new Vector2(0, 152), new Vector2(720, 32), 17, Amber, TextAlignmentOptions.Center).text = "МИССИЯ ЛУНА  /  ФИНАЛ";
            Label("Final heading", card, Vector2.one * .5f, new Vector2(0, 82), new Vector2(720, 80), 48, Cream, TextAlignmentOptions.Center).text = "Курс на Землю";
            Label("Final message", card, Vector2.one * .5f, new Vector2(0, -6), new Vector2(700, 90), 23, Cream, TextAlignmentOptions.Center).text = "Луна осталась позади.\nКорабль держит курс домой.";
            var buttonImage = Box("Return to menu", card, Vector2.one * .5f, new Vector2(0, -130), new Vector2(660, 72), new Color32(37, 66, 77, 255));
            buttonImage.raycastTarget = true;
            menuButton = buttonImage.gameObject.AddComponent<UnityEngine.UI.Button>();
            menuButton.targetGraphic = buttonImage;
            var colors = menuButton.colors; colors.highlightedColor = new Color(1,.75f,.4f); colors.selectedColor = colors.highlightedColor; menuButton.colors = colors;
            menuButton.onClick.AddListener(ReturnToMenu);
            Label("Menu label", buttonImage.transform, Vector2.one * .5f, Vector2.zero, new Vector2(630, 60), 25, Cream, TextAlignmentOptions.Center).text = "Вернуться в меню";
        }

        void ReturnToMenu()
        {
            Time.timeScale = 1; AudioListener.pause = false;
            SceneManager.LoadScene("Main Menu");
        }

        RectTransform Plate(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HudPlateGraphic));
            var rect = Place(go, parent, anchor, position, size);
            var graphic = go.GetComponent<HudPlateGraphic>(); graphic.color = new Color32(12, 27, 35, 242); graphic.raycastTarget = false;
            return rect;
        }

        UnityEngine.UI.Image Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            Place(go, parent, anchor, position, size);
            var image = go.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false;
            return image;
        }

        TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int pointSize, Color color, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = Place(go, parent, anchor, position, size);
            if (anchor.x == 0) rect.pivot = new Vector2(0,.5f);
            if (anchor.x == 1) rect.pivot = new Vector2(1,.5f);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = director.status.font; text.fontSize = pointSize; text.color = color;
            text.alignment = alignment; text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow; text.raycastTarget = false;
            return text;
        }

        static RectTransform Place(GameObject go, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            if (launchDust) Destroy(launchDust.gameObject);
            if (Active && gameObject.scene == SceneManager.GetActiveScene()) RenderSettings.fog = originalFog;
        }
    }
}
