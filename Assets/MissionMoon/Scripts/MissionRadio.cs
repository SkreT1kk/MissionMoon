using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MissionMoon
{
    /// <summary>Brief, non-blocking onboard messages driven by actual mission progress.</summary>
    public sealed class MissionRadio : MonoBehaviour
    {
        [Min(1)] public float charactersPerSecond = 46;
        [Min(1)] public float minimumReadingSeconds = 7;
        public bool notificationSound = true;

        static readonly Color Cream = new Color32(246, 239, 221, 255);
        static readonly Color Copper = new Color32(255, 178, 77, 255);
        static readonly Color Teal = new Color32(143, 191, 195, 255);
        static readonly Color Muted = new Color32(163, 181, 184, 255);

        // Each transmission explains the next action in the journey home.
        static readonly string[] Titles = {
            "", "Вернуться домой", "Можно выдохнуть", "Нужен источник питания",
            "Собрать питание", "Руда станет деталями", "Заряд для вылазки",
            "Подготовиться к спуску", "Береги воздух", "Топливо найдено",
            "Вернуть корабль в строй", "Заправить корабль", "Перед возвращением", "Корабль снова в строю"
        };
        static readonly string[] Messages = {
            "",
            "Кабина уцелела, но до Земли на таком корабле не добраться. Сначала нужен воздух: найди запасной фильтр.",
            "Воздух в норме. Теперь забери луноход и привези его к кораблю: пешком всё это не перенести.",
            "Луноход у базы. Найди солнечную панель по сигналу. Она даст энергию для оборудования и ремонта.",
            "Панель есть. Закажи площадку и установи её на свету. Без энергии печь не заработает.",
            "Следующий шаг — печь. Подключи её к панели. Из руды получим металл для инструментов и ремонта.",
            "Металл есть. Подключи зарядную станцию и заряди аккумулятор. Он понадобится дрели, чтобы открыть пещеру.",
            "В пещере есть топливо для корабля. Подготовь дрель, запас кислорода и пустой баллон для метана.",
            "Разбери завал дрелью. Через пропасть придётся перелететь на кислороде. Оставь запас и на обратный путь.",
            "Набери метан в баллон и возвращайся к кораблю. Не задерживайся у озера: обратный путь тоже съест кислород.",
            "Метан доставлен. Осталось выправить две опоры, двигатель, баллон и корпус. На каждый ремонт уйдёт один слиток.",
            "Повреждения устранены. Возьми полный баллон метана и заправь корабль у кресла пилота.",
            "Топливо на борту. Закрой люк, пополни кислород и проверь системы из кресла пилота.",
            "Все проверки пройдены. Воздух есть, топливо на борту. Нажми запуск из кресла пилота. Возвращаемся домой."
        };

        MoonCrashDirector director;
        SupplyTablet tablet;
        CanvasGroup group;
        RectTransform root, timeBar;
        TextMeshProUGUI title, body, channel, status;
        readonly RectTransform[] bars = new RectTransform[11];
        AudioSource source;
        AudioClip notification;
        int observed, pending, shown;
        float elapsed, duration, initialDelay = 1.2f;
        bool visible;

        internal int ShownStage => shown;
        internal bool Visible => visible && group && group.alpha > .01f;

        internal static MissionRadio Create(MissionHud hud, TMP_FontAsset font)
        {
            var existing = hud.GetComponentInChildren<MissionRadio>(true);
            if (existing) return existing;
            var go = new GameObject("Onboard communications", typeof(RectTransform), typeof(CanvasGroup), typeof(MissionRadio));
            go.transform.SetParent(hud.transform, false);
            var radio = go.GetComponent<MissionRadio>();
            radio.Build(font, hud.RingSprite);
            return radio;
        }

        internal void Observe(MoonCrashDirector owner, int stage, bool finalCheck)
        {
            director = owner;
            if (finalCheck) stage = 13;
            stage = Mathf.Clamp(stage, 1, Messages.Length - 1);
            if (stage <= observed) return;
            observed = stage;
            pending = stage; // Early-completed steps never produce a backlog of old instructions.
        }

        void Build(TMP_FontAsset font, Sprite ring)
        {
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.sizeDelta = new Vector2(420, 276);
            root.anchoredPosition = new Vector2(40, -238);
            group = GetComponent<CanvasGroup>();
            group.alpha = 0; group.interactable = group.blocksRaycasts = false;
            Box("Shadow", 0, -5, 420, 276, new Color(0, 0, 0, .20f), true);
            Box("Communication plate", 0, 0, 420, 276, new Color32(11, 26, 34, 245), true);
            Box("Copper edge", 0, -22, 3, 45, Copper);
            Box("Header separator", 24, -65, 372, 1, new Color(.50f, .70f, .73f, .22f));
            var icon = Box("Onboard emblem", 24, -20, 34, 34, Teal).GetComponent<Image>();
            icon.sprite = ring;
            Label("Emblem initial", "Б", font, 24, -23, 34, 27, 16, Cream, TextAlignmentOptions.Center);
            var sender = Label("Sender", "БОРТ", font, 70, -18, 200, 20, 15, Cream);
            sender.characterSpacing = 5;
            var caption = Label("Channel caption", "СЛУЖЕБНАЯ СВЯЗЬ", font, 70, -39, 220, 18, 10, Muted);
            caption.characterSpacing = 1.3f;
            channel = Label("Transmission number", "СВ / 01", font, 314, -18, 82, 20, 12, Copper, TextAlignmentOptions.Right);
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = Box("Signal " + i, 332 + i * 6, -47, 3, 5, Teal);
                bars[i].pivot = new Vector2(.5f, .5f);
            }
            title = Label("Transmission heading", "", font, 24, -78, 372, 34, 25, Cream);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 21; title.fontSizeMax = 25;
            body = Label("Transmission text", "", font, 24, -116, 372, 120, 21, Cream);
            body.lineSpacing = 3;
            body.enableAutoSizing = false;
            Box("Reading track", 24, -247, 372, 1, new Color(.40f, .62f, .66f, .22f));
            timeBar = Box("Reading progress", 24, -247, 372, 1, new Color(1, .70f, .30f, .65f));
            status = Label("Reception status", "ПРИЁМ СООБЩЕНИЯ", font, 24, -256, 280, 15, 10, Muted);
            status.characterSpacing = 1.2f;
            Label("Channel identification", "01 / БОРТ", font, 306, -256, 90, 15, 10, Muted, TextAlignmentOptions.Right);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.volume = .12f;
            notification = MakeNotification();
        }

        internal void Present(int stage)
        {
            stage = Mathf.Clamp(stage, 1, Messages.Length - 1);
            shown = stage; pending = 0; elapsed = 0; visible = true;
            title.text = Titles[stage]; body.text = Messages[stage];
            body.maxVisibleCharacters = 0;
            channel.text = "СВ / " + stage.ToString("00");
            duration = Mathf.Max(minimumReadingSeconds, Messages[stage].Length / 15f) + 2f;
            if (notificationSound && source)
            {
                if (director && director.impactAudio) source.outputAudioMixerGroup = director.impactAudio.outputAudioMixerGroup;
                source.PlayOneShot(notification);
            }
        }

        void Update()
        {
            if (PauseMenu.IsPaused || !group || !director) return;
            if (!tablet) tablet = FindAnyObjectByType<SupplyTablet>();
            if (!director.InControl || director.PlayerFailed || tablet && tablet.IsOpen)
            { group.alpha = 0; return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            initialDelay -= dt;
            if (pending > 0 && initialDelay <= 0 && (!visible || elapsed >= 4.5f)) Present(pending);
            if (!visible) { group.alpha = 0; return; }
            elapsed += dt;
            float enter = 1 - Mathf.Pow(1 - Mathf.Clamp01(elapsed / .38f), 3);
            float exit = Mathf.Clamp01((duration - elapsed) / .5f);
            group.alpha = enter * exit;
            root.anchoredPosition = new Vector2(40 - 18 * (1 - enter) - 8 * (1 - exit), -238 - 4 * (1 - enter));
            int revealed = Mathf.Max(0, Mathf.FloorToInt((elapsed - .32f) * charactersPerSecond));
            body.maxVisibleCharacters = revealed;
            bool receiving = revealed < Messages[shown].Length;
            status.text = receiving ? "ПРИЁМ СООБЩЕНИЯ" : "СООБЩЕНИЕ ПРИНЯТО";
            timeBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 372 * Mathf.Clamp01(1 - elapsed / duration));
            for (int i = 0; i < bars.Length; i++)
            {
                float wave = .5f + .5f * Mathf.Sin(elapsed * 6.3f + i * .86f) * Mathf.Sin(elapsed * 3.7f + i * .4f);
                bars[i].SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, receiving ? 3 + wave * 12 : 3);
            }
            if (elapsed >= duration) visible = false;
        }

        RectTransform Box(string name, float x, float y, float width, float height, Color color, bool plate = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = Layout(go, x, y, width, height);
            Graphic graphic = plate ? (Graphic)go.AddComponent<HudPlateGraphic>() : go.AddComponent<Image>();
            graphic.color = color; graphic.raycastTarget = false;
            return rect;
        }

        TextMeshProUGUI Label(string name, string text, TMP_FontAsset font, float x, float y, float width, float height,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Layout(go, x, y, width, height);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = font; label.fontSize = size; label.color = color;
            label.alignment = alignment; label.text = text; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        RectTransform Layout(GameObject go, float x, float y, float width, float height)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static AudioClip MakeNotification()
        {
            const int rate = 22050;
            var samples = new float[(int)(rate * .18f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float local = t < .09f ? t : t - .09f;
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(local / .075f));
                samples[i] = Mathf.Sin(2 * Mathf.PI * (t < .09f ? 660 : 880) * local) * envelope * envelope * .3f;
            }
            var clip = AudioClip.Create("Onboard message arrival", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDisable()
        {
            observed = pending = shown = 0; visible = false; initialDelay = 1.2f;
            if (group) group.alpha = 0;
        }

        void OnDestroy() { if (notification) Destroy(notification); }
    }
}
