using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    public sealed class MissionHud : MonoBehaviour
    {
        static readonly Color Amber = new Color32(255, 178, 77, 255);
        static readonly Color Ink = new Color32(15, 19, 25, 235);
        static readonly Color White = new Color32(247, 244, 236, 255);
        static readonly Color Muted = new Color32(210, 213, 218, 255);
        static readonly Vector2 TopLeft = new Vector2(0, 1);
        static readonly Vector2 BottomCenter = new Vector2(.5f, 0);
        static readonly Vector2 TopCenter = new Vector2(.5f, 1);
        static readonly Vector2 BottomRight = new Vector2(1, 0);

        [SerializeField] TMP_FontAsset font;
        [SerializeField] Texture2D ringTexture;
        [SerializeField] Sprite ringSprite, idleRingSprite, selectedRingSprite;
        [SerializeField] TextMeshProUGUI missionTitle, objective, oxygenValue, oxygenState, heading, action, hatchKey;
        [SerializeField] RectTransform oxygenFill, filterIcon, solarIcon;
        [SerializeField] TextMeshProUGUI capsuleMarker;
        [SerializeField] UnityEngine.UI.Image[] rings = new UnityEngine.UI.Image[3];
        bool ownsRing;
        int selectedSlot;
        RectTransform throwMeter;
        UnityEngine.UI.Image throwFill, aimDot;
        GameObject throwReady;
        RightHandInventory throwInventory;
        [SerializeField] TextMeshProUGUI[] itemNames = new TextMeshProUGUI[3];
        [field: SerializeField] public AstronautStatusGraphic BodyStatus { get; private set; }

        public Texture2D RingTexture => ringTexture;
        public Sprite RingSprite => ringSprite;

        void Awake() => RestoreOxygenFillOrder();

        public bool RestoreOxygenFillOrder()
        {
            if (!oxygenFill) return false;
            var parent = oxygenFill.parent;
            var shell = parent.Find("Tank shell");
            var cap = parent.Find("Tank cap");
            if (!shell || !cap) return false;
            bool changed = false;
            var layers = new[] { shell, cap, oxygenFill };
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].GetSiblingIndex() == i) continue;
                layers[i].SetSiblingIndex(i);
                changed = true;
            }
            return changed;
        }

        public static MissionHud Create(TextMeshProUGUI style)
        {
            var canvas = style.GetComponentInParent<Canvas>();
            var existing = canvas.GetComponentInChildren<MissionHud>(true);
            if (existing)
            {
                if (!existing.selectedRingSprite || existing.oxygenFill.parent.Find("Tank interior") ||
                    existing.oxygenFill.GetComponent<UnityEngine.UI.Image>().type != UnityEngine.UI.Image.Type.Filled)
                    existing.ApplyHudStyle();
                existing.EnsureThrowMeter();
                return existing;
            }
            var go = new GameObject("Mission HUD", typeof(RectTransform), typeof(MissionHud));
            var root = (RectTransform)go.transform;
            root.SetParent(canvas.transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.sizeDelta = Vector2.zero;
            root.anchoredPosition = Vector2.zero;
            var hud = go.GetComponent<MissionHud>();
            hud.Build(style.font);
            go.SetActive(false);
            return hud;
        }

        void Build(TMP_FontAsset typeface)
        {
            font = typeface;
            const int size = 96;
            ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            ringTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x - 47.5f, y - 47.5f).magnitude;
                float alpha = Mathf.Clamp01(47f - radius) * Mathf.Clamp01(radius - 43f);
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            ringTexture.SetPixels32(pixels);
            ringTexture.Apply(false, true);
            ringSprite = Sprite.Create(ringTexture, new Rect(0, 0, size, size), Vector2.one * .5f);
            ownsRing = Application.isPlaying;

            Image("Mission ring", Vector2.one, -423, -70, 60, 60, Amber, ringSprite);
            Label("Mission number", "01", Vector2.one, -423, -70, 60, 40, 24, White, TextAlignmentOptions.Center);
            missionTitle = Label("Mission title", "ВОССТАНОВИТЬ ВОЗДУХ", Vector2.one, -225, -54, 320, 30, 20, White, TextAlignmentOptions.Left);
            objective = Label("Current step", "", Vector2.one, -225, -88, 320, 44, 18, Muted, TextAlignmentOptions.Left);

            Image("Tank shell", BottomRight, -100, 108, 47, 99, Muted);
            Image("Tank cap", BottomRight, -100, 163, 18, 11, Muted);
            oxygenFill = Image("Tank fill", BottomRight, -100, 63, 35, 90, Amber).rectTransform;
            Label("Oxygen title", "КИСЛОРОД", BottomRight, -249, 148, 206, 28, 20, Muted, TextAlignmentOptions.Right);
            oxygenValue = Label("Oxygen value", "100%", BottomRight, -252, 109, 212, 54, 49, White, TextAlignmentOptions.Right);
            oxygenState = Label("Suit status", "ЗАПАС СКАФАНДРА", BottomRight, -315, 66, 338, 27, 17, Muted, TextAlignmentOptions.Right);

            var bodyStatus = new GameObject("Astronaut body status", typeof(RectTransform), typeof(AstronautStatusGraphic));
            var bodyRect = (RectTransform)bodyStatus.transform;
            bodyRect.SetParent(transform, false);
            bodyRect.anchorMin = bodyRect.anchorMax = Vector2.zero;
            bodyRect.pivot = Vector2.zero;
            bodyRect.anchoredPosition = new Vector2(76, 46);
            bodyRect.sizeDelta = new Vector2(120, 240);
            BodyStatus = bodyStatus.GetComponent<AstronautStatusGraphic>();
            BodyStatus.raycastTarget = false;

            for (int i = 0; i < rings.Length; i++)
            {
                float x = (i - 1) * 110;
                rings[i] = Image($"Slot {i + 1}", BottomCenter, x, 96, 88, 88, Muted, ringSprite);
                itemNames[i] = Label($"Slot item {i + 1}","",BottomCenter,x,16,120,22,14,White,TextAlignmentOptions.Center);
                Label($"Slot key {i + 1}", (i + 1).ToString(), BottomCenter, x, 40, 40, 24, 19, White, TextAlignmentOptions.Center);
            }
            filterIcon = Image("Filter cartridge", BottomCenter, -110, 96, 44, 30, Amber).rectTransform;
            filterIcon.localRotation = Quaternion.Euler(0, 0, 18);
            for (int i = 0; i < 3; i++)
            {
                var vent = FirstPersonPlayer.MakeMeterImage("Cartridge vent", filterIcon, Ink);
                vent.sizeDelta = new Vector2(5, 18);
                vent.anchoredPosition = new Vector2((i - 1) * 10, 0);
            }

            solarIcon = Image("Solar panel inventory",BottomCenter,0,96,42,30,new Color(.25f,.56f,.83f)).rectTransform;
            for (int i = 0; i < 3; i++)
            {
                var line = FirstPersonPlayer.MakeMeterImage("Solar cell divider",solarIcon,White);
                line.sizeDelta = new Vector2(1,24);
                line.anchoredPosition = new Vector2((i-1)*10,0);
            }
            Image("Compass baseline", TopCenter, 0, -49, 516, 2, Muted);
            for (int i = -12; i <= 12; i++)
            {
                float height = i % 4 == 0 ? 13 : 6;
                Image("Compass tick", TopCenter, i * 21, -49 + height * .5f, 2, height, Muted);
            }
            Image("Heading index", TopCenter, 0, -44, 3, 14, Amber);
            heading = Label("Heading", "", TopCenter, 0, -68, 110, 24, 18, White, TextAlignmentOptions.Center);
            capsuleMarker = Label("Capsule bearing", "", TopCenter, 0, -26, 130, 24, 16, Amber, TextAlignmentOptions.Center);
            Label("Controls", "", TopLeft, 196, -110, 240, 67, 21, White, TextAlignmentOptions.Left);
            hatchKey = Label("Hatch control", "", TopLeft, 196, -50, 240, 30, 21, Amber, TextAlignmentOptions.Left);
            action = Label("Interaction", "", new Vector2(.5f, .5f), 0, -100, 600, 42, 26, White, TextAlignmentOptions.Center);
            ApplyHudStyle();
            EnsureThrowMeter();
        }

        public void ApplyHudStyle()
        {
            idleRingSprite = Resources.Load<Sprite>("ThrowReticle/Track");
            selectedRingSprite = Resources.Load<Sprite>("ThrowReticle/Fill");
            var tankShellSprite = Resources.Load<Sprite>("ThrowReticle/TankShell");
            var tankValveSprite = Resources.Load<Sprite>("ThrowReticle/TankValve");
            var tankLevelSprite = Resources.Load<Sprite>("ThrowReticle/TankLevel");
            foreach (var image in GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                switch (image.name)
                {
                    case "Mission ring":
                        image.sprite = selectedRingSprite;
                        image.color = Color.white;
                        image.rectTransform.sizeDelta = new Vector2(72, 72);
                        break;
                    case "Tank shell":
                        image.sprite = tankShellSprite;
                        image.color = Color.white;
                        Place(image.rectTransform, BottomRight, -100, 113, 64, 112);
                        break;
                    case "Tank cap":
                        image.sprite = tankValveSprite;
                        image.color = Color.white;
                        Place(image.rectTransform, BottomRight, -100, 181, 42, 32);
                        break;
                    case "Tank interior":
                        image.enabled = false;
                        break;
                    case "Tank fill":
                        image.sprite = tankLevelSprite;
                        image.type = UnityEngine.UI.Image.Type.Filled;
                        image.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                        image.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Bottom;
                        image.fillAmount = 1f;
                        image.color = Amber;
                        image.rectTransform.pivot = new Vector2(.5f, .5f);
                        Place(image.rectTransform, BottomRight, -100, 112, 50, 96);
                        break;
                }
            }

            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                switch (label.name)
                {
                    case "Controls":
                        PlaceTopLabel(label, TopLeft, 76, -83, 312, 110);
                        label.fontSize = 20;
                        label.text = "<color=#FFB24D>SHIFT</color>  Струя\n"
                            + "<color=#FFB24D>ПРОБЕЛ</color>  Заряд прыжка\n"
                            + "<color=#FFB24D>Q</color>  Бросок с зарядом\n"
                            + "<color=#FFB24D>TAB</color>  Планшет";
                        break;
                    case "Hatch control":
                        PlaceTopLabel(label, TopLeft, 76, -42, 312, 30);
                        break;
                    case "Mission title":
                        PlaceTopLabel(label, Vector2.one, -379, -43, 326, 29);
                        break;
                    case "Current step":
                        PlaceTopLabel(label, Vector2.one, -379, -79, 326, 72);
                        break;
                    case "Oxygen title":
                        Place(label.rectTransform, BottomRight, -249, 158, 206, 26);
                        break;
                    case "Oxygen value":
                        Place(label.rectTransform, BottomRight, -252, 111, 212, 53);
                        break;
                    case "Suit status":
                        Place(label.rectTransform, BottomRight, -315, 67, 338, 24);
                        break;
                    case "Interaction":
                        label.rectTransform.sizeDelta = new Vector2(720, 60);
                        break;
                }
            }

            for (int i = 0; i < rings.Length; i++)
            {
                rings[i].rectTransform.sizeDelta = new Vector2(98, 98);
                var label = itemNames[i];
                label.rectTransform.sizeDelta = new Vector2(104, 20);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.enableAutoSizing = true;
                label.fontSizeMin = 11;
                label.fontSizeMax = 14;
            }
            SelectSlot(selectedSlot);
        }

        static void PlaceTopLabel(TextMeshProUGUI label, Vector2 anchor, float x, float y, float width, float height)
        {
            label.rectTransform.pivot = TopLeft;
            Place(label.rectTransform, anchor, x, y, width, height);
            label.alignment = TextAlignmentOptions.TopLeft;
        }

        void EnsureThrowMeter()
        {
            if (throwMeter) return;
            const float ringSize = 112f;
            var center = new Vector2(.5f, .5f);
            aimDot = Image("Throw aim dot", center, 0, 0, 4, 4, White);
            var trackSprite = Resources.Load<Sprite>("ThrowReticle/Track");
            var fillSprite = Resources.Load<Sprite>("ThrowReticle/Fill");
            throwMeter = Image("Throw charge ring", center, 0, 0, ringSize, ringSize, Color.white, trackSprite).rectTransform;

            var fill = FirstPersonPlayer.MakeMeterImage("Throw strength", throwMeter, Color.white);
            Place(fill, center, 0, 0, ringSize, ringSize);
            throwFill = fill.GetComponent<UnityEngine.UI.Image>();
            throwFill.sprite = fillSprite;
            throwFill.type = UnityEngine.UI.Image.Type.Filled;
            throwFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            throwFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            throwFill.fillClockwise = true;
            throwFill.fillAmount = 0;

            throwReady = new GameObject("Throw ready marks", typeof(RectTransform));
            throwReady.transform.SetParent(throwMeter, false);
            var markColor = new Color32(255, 186, 103, 255);
            foreach (var direction in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
            {
                var mark = FirstPersonPlayer.MakeMeterImage("Ready tick", throwReady.transform, markColor);
                Vector2 offset = direction * (ringSize * .46f);
                bool horizontal = direction.x != 0;
                Place(mark, center, offset.x, offset.y, horizontal ? 5 : 2, horizontal ? 2 : 5);
            }
            throwReady.SetActive(false);
            throwMeter.gameObject.SetActive(false);
            aimDot.gameObject.SetActive(false);
        }

        public void Refresh(OxygenReserve oxygen, AirFilterMission mission, Transform eye, Keyboard keys,
            bool nearDoor, bool hatchOpen, bool refillEnabled, string prompt, Transform capsule, Transform panel = null, ShipPowerMission power = null, RightHandInventory equipment = null)
        {
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) SelectSlot(0);
                if (keys.digit2Key.wasPressedThisFrame) SelectSlot(1);
                if (keys.digit3Key.wasPressedThisFrame) SelectSlot(2);
            }
            throwInventory=equipment;
            if (equipment)
            {
                SelectSlot(equipment.Selected);
                for(int i=0;i<itemNames.Length;i++) itemNames[i].text = equipment.SlotName(i);
            }
            float fraction = Mathf.Clamp01(oxygen.Amount / oxygen.capacity);
            var reserveColor = fraction < .2f ? (Color)new Color32(255, 99, 85, 255) : Amber;
            var gauge = oxygenFill.GetComponent<UnityEngine.UI.Image>();
            gauge.fillAmount = fraction;
            gauge.color = reserveColor;
            oxygenValue.color = fraction < .2f ? reserveColor : White;
            oxygenValue.SetText("{0:0}%", fraction * 100);
            if (BodyStatus)
                BodyStatus.color = oxygen.SuitLeak
                    ? Color.Lerp(Color.white, new Color(1f, .12f, .08f), Mathf.PingPong(Time.time * 3f, 1f))
                    : Color.white;
            oxygenState.text = oxygen.SuitLeak && !oxygen.Pressurized ? "АВАРИЯ · УТЕЧКА O2" : oxygen.Thrusting ? "СТРУЯ · РАСХОД O2" :
                oxygen.Pressurized ? (refillEnabled ? "ПОПОЛНЕНИЕ O2" : "ПОПОЛНЕНИЕ НЕДОСТУПНО") : "ЗАПАС СКАФАНДРА";
            missionTitle.text = power && mission && mission.Installed ? (power.EngineChecked ? "ПРОВЕРИТЬ ДВИГАТЕЛЬ" : "ВОССТАНОВИТЬ ПИТАНИЕ") : "ВОССТАНОВИТЬ ВОЗДУХ";
            objective.text = power && mission && mission.Installed ? power.Goal : mission ? mission.HudStep(hatchOpen) : "";
            solarIcon.gameObject.SetActive(power && power.Carrying);
            filterIcon.gameObject.SetActive(mission && mission.Carrying);
            hatchKey.text = nearDoor ? (hatchOpen ? "F  Закрыть люк" : "F  Открыть люк") : "";
            action.text = prompt.Trim();
            action.rectTransform.anchoredPosition = new Vector2(0,power && power.PilotSeated ? 125 : -100);
            int degrees = Mathf.RoundToInt(eye.eulerAngles.y) % 360;
            heading.SetText("{0:000}°", degrees);
            bool returning = panel || (mission && mission.Carrying);
            capsuleMarker.gameObject.SetActive(returning);
            if (returning)
            {
                var toTarget = (panel ? panel : capsule).position - eye.position;
                float bearing = Mathf.Atan2(toTarget.x,toTarget.z) * Mathf.Rad2Deg;
                float offset = Mathf.DeltaAngle(eye.eulerAngles.y,bearing);
                capsuleMarker.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(offset*4,-225,225),-26);
                                string target = panel ? (power && power.Carrying ? "УСТАНОВКА" : "ПАНЕЛЬ") : "КАПСУЛА";
                capsuleMarker.text = offset < -56 ? "‹  " + target : offset > 56 ? target + "  ›" : "|  " + target;
            }
        }

        void LateUpdate()
        {
            if (!throwMeter) return;
            bool show=throwInventory && throwInventory.ShowThrowCharge;
            throwMeter.gameObject.SetActive(show);
            aimDot.gameObject.SetActive(throwInventory && throwInventory.Holding);
            if (action) action.gameObject.SetActive(!show);
            if (!show) return;
            float amount = throwInventory.ThrowCharge01;
            bool full = Mathf.Approximately(amount, 1f);
            throwFill.fillAmount = full ? 1f : amount;
            throwReady.SetActive(full);
        }

        public void SelectSlot(int index)
        {
            selectedSlot = index;
            for (int i = 0; i < rings.Length; i++)
            {
                bool selected = i == selectedSlot;
                rings[i].sprite = selected ? selectedRingSprite : idleRingSprite;
                rings[i].color = Color.white;
            }
        }

        UnityEngine.UI.Image Image(string name, Vector2 anchor, float x, float y, float width, float height, Color color, Sprite sprite = null)
        {
            var rect = FirstPersonPlayer.MakeMeterImage(name, transform, color);
            Place(rect, anchor, x, y, width, height);
            var image = rect.GetComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            return image;
        }

        TextMeshProUGUI Label(string name, string text, Vector2 anchor, float x, float y, float width, float height,
            int size, Color color, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var label = go.GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(transform, false);
            Place(label.rectTransform, anchor, x, y, width, height);
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = alignment;
            label.text = text;
            label.raycastTarget = false;
            label.outlineColor = Ink;
            label.outlineWidth = .22f;
            return label;
        }

        static void Place(RectTransform rect, Vector2 anchor, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        void OnDestroy()
        {
            if (!ownsRing || !Application.isPlaying) return;
            if (ringSprite) Destroy(ringSprite);
            if (ringTexture) Destroy(ringTexture);
        }
    }
}
