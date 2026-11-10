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
        static readonly Color Muted = new Color32(183, 197, 197, 255);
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
        readonly UnityEngine.UI.Image[] slotImages = new UnityEngine.UI.Image[3];
        readonly string[] slotImageKeys = new string[3];
        bool ownsRing;
        int selectedSlot;
        RectTransform throwMeter;
        UnityEngine.UI.Image throwFill, aimDot;
        GameObject throwReady;
        RightHandInventory throwInventory;
        LunarEconomy economy;
        TextMeshProUGUI supplyBalance, ingotBalance, supplyNotice;
        RectTransform missionRegion, compassRegion, inventoryRegion, controlsRegion, deliveryRegion, interactionRegion;
        TextMeshProUGUI missionNumber;
        TextMeshProUGUI saveLabel;
        UnityEngine.UI.Image saveSpinner;
        float saveNoticeUntil;
        bool saveError;

        internal void ShowSaving()
        {
            saveError = false;
            saveNoticeUntil = Time.unscaledTime + 2f;
            if (saveLabel) return;
            saveLabel = Label("Autosave status", "", Vector2.one, -132, -152, 180, 28, 14, White, TextAlignmentOptions.Right);
            saveSpinner = Image("Autosave spinner", Vector2.one, -242, -152, 22, 22, Amber, rings[0].sprite);
            saveSpinner.type = UnityEngine.UI.Image.Type.Filled;
            saveSpinner.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            saveSpinner.fillAmount = .75f;
            saveSpinner.raycastTarget = false;
            saveLabel.raycastTarget = false;
        }

        internal void ShowSaveError() { ShowSaving(); saveError = true; saveNoticeUntil = Time.unscaledTime + 5f; }
        RectTransform suitRegion, compactSuitRegion;
        TextMeshProUGUI compactOxygen;
        MoonCrashDirector director;
        SupplyTablet tablet;
        MissionRadio missionRadio;
        HudCompass navigation;
        UnityEngine.UI.Image deliveryProgress;
        readonly TextMeshProUGUI[] slotKeys = new TextMeshProUGUI[3];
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
            if (oxygenFill.GetSiblingIndex() > shell.GetSiblingIndex() &&
                oxygenFill.GetSiblingIndex() > cap.GetSiblingIndex()) return false;
            oxygenFill.SetAsLastSibling();
            return true;
        }

        public static MissionHud Create(TextMeshProUGUI style)
        {
            var canvas = style.GetComponentInParent<Canvas>();
            var existing = canvas.GetComponentInChildren<MissionHud>(true);
            if (existing)
            {
                existing.RestoreBindings(style.font);
                existing.ApplyHudStyle();
                existing.EnsureThrowMeter();
                existing.ApplyLayout();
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

        void RestoreBindings(TMP_FontAsset typeface)
        {
            font = typeface;
            TextMeshProUGUI Text(string name)
            {
                var rect = FindElement(name);
                return rect && rect.TryGetComponent<TextMeshProUGUI>(out var text) ? text :
                    Label(name, "", TopLeft, 0, 0, 160, 30, 18, White, TextAlignmentOptions.Left);
            }
            UnityEngine.UI.Image Picture(string name)
            {
                var rect = FindElement(name);
                return rect && rect.TryGetComponent<UnityEngine.UI.Image>(out var image) ? image :
                    Image(name, BottomCenter, 0, 0, 60, 60, White, ringSprite);
            }

            supplyBalance = Text("Supply balance");
            ingotBalance = Text("Metal balance");
            supplyNotice = Text("Supply notice");
            missionTitle = Text("Mission title");
            missionNumber = Text("Mission number");
            objective = Text("Current step");
            oxygenValue = Text("Oxygen value");
            oxygenState = Text("Suit status");
            heading = Text("Heading");
            action = Text("Interaction");
            hatchKey = Text("Hatch control");
            capsuleMarker = Text("Capsule bearing");
            oxygenFill = Picture("Tank fill").rectTransform;
            filterIcon = Picture("Filter cartridge").rectTransform;
            solarIcon = Picture("Solar panel inventory").rectTransform;
            rings = new UnityEngine.UI.Image[3];
            itemNames = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                rings[i] = Picture("Slot " + (i + 1));
                itemNames[i] = Text("Slot item " + (i + 1));
            }
            BodyStatus = GetComponentInChildren<AstronautStatusGraphic>(true);
            var used = new System.Collections.Generic.HashSet<Component>
            {
                missionTitle, objective, oxygenValue, oxygenState, heading, action, hatchKey, capsuleMarker,
                supplyBalance, ingotBalance, supplyNotice, oxygenFill.GetComponent<UnityEngine.UI.Image>(),
                filterIcon.GetComponent<UnityEngine.UI.Image>(), solarIcon.GetComponent<UnityEngine.UI.Image>()
            };
            foreach (var ring in rings) used.Add(ring);
            foreach (var label in itemNames) used.Add(label);
            foreach (var chosen in used)
            {
                if (!chosen) continue;
                foreach (var duplicate in GetComponentsInChildren(chosen.GetType(), true))
                    if (duplicate != chosen && duplicate.name == chosen.name) duplicate.gameObject.SetActive(false);
            }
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
            missionNumber = Label("Mission number", "01", Vector2.one, -423, -70, 60, 40, 24, White, TextAlignmentOptions.Center);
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
            ApplyLayout();
        }

        public void ApplyLayout()
        {
            EnsureThrowMeter();
            director = FindAnyObjectByType<MoonCrashDirector>();
            foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.fontStyle = FontStyles.Normal;
                // Inactive labels have not run Awake when the shared font material changes.
                _ = text.canvasRenderer;
                text.outlineWidth = .08f;
                text.color = Muted;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Ellipsis;
            }

            missionRegion = Region("Mission region", TopLeft, 40, -40, 420, 164);
            Move("Mission ring", missionRegion, 34, -39, 48, 48, true);
            Style("Mission number", missionRegion, 10, -22, 48, 32, 18, White, TextAlignmentOptions.Center);
            Caption(missionRegion, "Mission caption", "ЗАДАНИЕ", 76, -15, 260);
            Style("Mission title", missionRegion, 76, -36, 324, 58, 20, White);
            missionTitle.enableAutoSizing = true;
            missionTitle.fontSizeMin = 15; missionTitle.fontSizeMax = 20;
            missionTitle.overflowMode = TextOverflowModes.Overflow;
            Style("Current step", missionRegion, 20, -100, 380, 54, 16, Muted);
            objective.enableAutoSizing = true;
            objective.fontSizeMin = 13; objective.fontSizeMax = 16;
            objective.overflowMode = TextOverflowModes.Overflow;

            var resources = Region("Resources region", Vector2.one, -40, -40, 316, 78);
            Caption(resources, "Resources caption", "РЕСУРСЫ", 20, -13, 276);
            supplyBalance = Style("Supply balance", resources, 62, -38, 88, 32, 23, Amber);
            if (!ingotBalance)
                ingotBalance = Label("Metal balance", "", TopLeft, 0, 0, 88, 32, 23, Amber, TextAlignmentOptions.TopLeft);
            At(ingotBalance.rectTransform, resources, 208, -38, 88, 32);
            ingotBalance.fontSize = 23;
            ingotBalance.color = Amber;
            ResourceIcon(resources, "Ore resource icon", "12-IronOre", 20);
            ResourceIcon(resources, "Ingot resource icon", "13-IronIngot", 166);
            deliveryRegion = Region("Delivery region", Vector2.one, -40, -130, 316, 92);
            Caption(deliveryRegion, "Delivery caption", "ЛУННАЯ ДОСТАВКА", 20, -13, 276);
            Style("Supply notice", deliveryRegion, 20, -37, 276, 38, 16, White);
            var progress = transform.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            foreach (var image in progress) if (image.name == "Delivery progress") deliveryProgress = image;
            if (!deliveryProgress) deliveryProgress = Image("Delivery progress", TopLeft, 0, 0, 276, 2, Amber);
            Move("Delivery progress", deliveryRegion, 20, -80, 276, 2);
            deliveryProgress.type = UnityEngine.UI.Image.Type.Simple;

            var suit = Region("Suit region", Vector2.zero, 40, 40, 400, 212);
            suitRegion = suit;
            Move("Astronaut body status", suit, 12, -10, 96, 192);
            Caption(suit, "Suit caption", "СКАФАНДР", 130, -20, 210);
            Style("Oxygen title", suit, 130, -52, 178, 22, 13, Amber);
            Style("Oxygen value", suit, 126, -80, 180, 60, 42, White);
            Style("Suit status", suit, 130, -161, 246, 34, 13, Muted);
            Move("Tank shell", suit, 352, -102, 54, 94, true);
            Move("Tank cap", suit, 352, -47, 34, 24, true);
            Move("Tank fill", suit, 352, -103, 42, 80, true);
            RestoreOxygenFillOrder();

            compactSuitRegion = Region("Compact suit region", TopLeft, 40, -40, 164, 78);
            Caption(compactSuitRegion, "Compact suit caption", "КИСЛОРОД", 20, -13, 124);
            var compactValue = FindElement("Compact oxygen value");
            compactOxygen = compactValue ? compactValue.GetComponent<TextMeshProUGUI>()
                : Label("Compact oxygen value", "", TopLeft, 0, 0, 124, 32, 24, White, TextAlignmentOptions.Left);
            At(compactOxygen.rectTransform, compactSuitRegion, 20, -35, 124, 32);
            compactOxygen.fontStyle = FontStyles.Normal;
            compactOxygen.outlineWidth = .08f;

            inventoryRegion = Region("Inventory region", BottomCenter, 0, 20, 328, 146, false);
            var inventoryPlate = inventoryRegion.Find("Plate");
            if (inventoryPlate) inventoryPlate.gameObject.SetActive(false);
            for (int i = 0; i < rings.Length; i++)
            {
                float x = 64 + i * 100;
                Move($"Slot {i + 1}", inventoryRegion, x, -49, 76, 76, true);
                slotKeys[i] = Style($"Slot key {i + 1}", inventoryRegion, x - 10, -86, 20, 18, 12, White, TextAlignmentOptions.Center);
                Style($"Slot item {i + 1}", inventoryRegion, x - 45, -111, 90, 31, 13, Muted, TextAlignmentOptions.Top);
                string iconName = "Slot icon " + i;
                var existing = FindElement(iconName);
                slotImages[i] = existing ? existing.GetComponent<UnityEngine.UI.Image>() :
                    Image(iconName, BottomCenter, 0, 0, 38, 38, Color.white);
                At(slotImages[i].rectTransform, inventoryRegion, x, -49, 38, 38, true);
                slotImages[i].preserveAspect = true;
                slotImages[i].raycastTarget = false;
                slotImages[i].color = Color.white;
                slotImageKeys[i] = null;
                itemNames[i].enableAutoSizing = true;
                itemNames[i].fontSizeMin = 11;
                itemNames[i].fontSizeMax = 13;
            }
            Move("Filter cartridge", inventoryRegion, 64, -49, 38, 26, true);
            Move("Solar panel inventory", inventoryRegion, 164, -49, 38, 26, true);

            controlsRegion = Region("Controls region", BottomRight, -40, 40, 292, 174);
            Caption(controlsRegion, "Controls caption", "УПРАВЛЕНИЕ", 20, -14, 250);
            var controls = Style("Controls", controlsRegion, 20, -40, 252, 98, 16, Muted);
            controls.text = "<color=#FFB24D>SHIFT</color>   Струя кислорода\n"
                + "<color=#FFB24D>ПРОБЕЛ</color>   Заряд прыжка\n"
                + "<color=#FFB24D>Q</color>   Бросить / удержать\n"
                + "<color=#FFB24D>TAB</color>   Планшет";
            controls.lineSpacing = 5;
            Style("Hatch control", controlsRegion, 20, -143, 252, 23, 14, Amber);

            compassRegion = Region("Navigation region", TopCenter, 0, -24, 560, 118);
            foreach (var image in GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (image.name == "Compass tick" || image.name == "Compass baseline" || image.name == "Heading index")
                    image.gameObject.SetActive(false);
            heading.gameObject.SetActive(false);
            capsuleMarker.gameObject.SetActive(false);
            navigation = HudCompass.Create(compassRegion, font, ringSprite);

            interactionRegion = Region("Interaction region", BottomCenter, 0, 170, 640, 64);
            Style("Interaction", interactionRegion, 16, -10, 608, 44, 17, White, TextAlignmentOptions.Center);
            var jump = transform.parent.Find("Jump Charge") as RectTransform;
            if (jump) { jump.anchoredPosition = new Vector2(0, 210); jump.sizeDelta = new Vector2(220, 6); }
            SelectSlot(selectedSlot);
        }

        RectTransform Region(string name, Vector2 anchor, float x, float y, float width, float height, bool plate = true)
        {
            var rect = transform.Find(name) as RectTransform;
            if (!rect)
            {
                rect = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
                rect.SetParent(transform, false);
            }
            rect.pivot = anchor;
            Place(rect, anchor, x, y, width, height);
            if (plate && !rect.Find("Plate"))
            {
                var background = new GameObject("Plate", typeof(RectTransform), typeof(HudPlateGraphic));
                var fill = background.GetComponent<HudPlateGraphic>();
                fill.color = new Color(.045f, .075f, .085f, .72f);
                fill.raycastTarget = false;
                var area = (RectTransform)background.transform;
                area.SetParent(rect, false);
                area.anchorMin = Vector2.zero;
                area.anchorMax = Vector2.one;
                area.offsetMin = area.offsetMax = Vector2.zero;
                area.SetAsFirstSibling();
            }
            return rect;
        }

        RectTransform FindElement(string name)
        {
            foreach (var rect in GetComponentsInChildren<RectTransform>(true))
                if (rect.name == name) return rect;
            return null;
        }

        void Move(string name, Transform parent, float x, float y, float width, float height, bool center = false)
        {
            var rect = FindElement(name);
            if (rect) At(rect, parent, x, y, width, height, center);
        }

        static void At(RectTransform rect, Transform parent, float x, float y, float width, float height, bool center = false)
        {
            rect.SetParent(parent, false);
            rect.pivot = center ? Vector2.one * .5f : TopLeft;
            Place(rect, TopLeft, x, y, width, height);
        }

        TextMeshProUGUI Style(string name, Transform parent, float x, float y, float width, float height, int size,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var label = FindElement(name).GetComponent<TextMeshProUGUI>();
            At(label.rectTransform, parent, x, y, width, height);
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            return label;
        }

        void ResourceIcon(Transform parent, string name, string sprite, float x)
        {
            var rect = FindElement(name);
            var image = rect ? rect.GetComponent<UnityEngine.UI.Image>() :
                Image(name, TopLeft, 0, 0, 36, 36, Color.white);
            At(image.rectTransform, parent, x, -33, 36, 36);
            image.sprite = Resources.Load<Sprite>("SupplyTablet/Icons/" + sprite);
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        void Caption(Transform parent, string name, string text, float x, float y, float width)
        {
            var rect = FindElement(name);
            var label = rect ? rect.GetComponent<TextMeshProUGUI>() : Label(name, text, TopLeft, 0, 0, width, 18, 11, Muted, TextAlignmentOptions.TopLeft);
            At(label.rectTransform, parent, x, y, width, 18);
            label.fontSize = 12;
            label.characterSpacing = 2;
            label.outlineWidth = .08f;
            label.fontStyle = FontStyles.Normal;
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
            if (!economy) economy = FindAnyObjectByType<LunarEconomy>();
            if (!supplyBalance)
            {
                supplyBalance = Label("Supply balance", "", TopLeft, 252, -215, 352, 26, 18, Amber, TextAlignmentOptions.Left);
                supplyNotice = Label("Supply notice", "", TopLeft, 296, -248, 440, 34, 18, White, TextAlignmentOptions.Left);
            }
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
            bool nearDoor, bool hatchOpen, bool refillEnabled, string prompt, Transform capsule, Transform panel = null, ShipPowerMission power = null, RightHandInventory equipment = null,
            string currentMission = null, string currentStep = null, string markerName = null)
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
            if (currentMission != null) missionTitle.text = currentMission;
            if (currentStep != null) objective.text = currentStep;
            if (missionNumber && director) missionNumber.text = director.CurrentMissionNumber.ToString("00");
            if (director)
            {
                if (!missionRadio) missionRadio = MissionRadio.Create(this, font);
                missionRadio.Observe(director, director.CurrentMissionNumber, power && power.FinalSystemsChecked);
            }
            solarIcon.gameObject.SetActive(false);
            filterIcon.gameObject.SetActive(false);
            for (int i = 0; i < slotImages.Length; i++)
            {
                string key = i == 0 && mission && mission.Carrying ? "10-Filter" :
                    i == 1 && power && power.Carrying ? "11-SolarPanel" : SlotIcon(equipment ? equipment.SlotItem(i) : null);
                if (!slotImages[i]) continue;
                if (slotImageKeys[i] != key)
                {
                    slotImageKeys[i] = key;
                    slotImages[i].sprite = key == null ? null : Resources.Load<Sprite>("SupplyTablet/Icons/" + key);
                }
                slotImages[i].gameObject.SetActive(slotImages[i].sprite != null && key != null);
                if (key == "10-Filter") itemNames[i].text = "Фильтр";
                if (key == "11-SolarPanel") itemNames[i].text = "Панель";
            }
            hatchKey.text = nearDoor ? (hatchOpen ? "F  Закрыть люк" : "F  Открыть люк") : "";
            action.text = prompt.Trim();
            if (interactionRegion) interactionRegion.anchoredPosition = new Vector2(0, 170);
            if (navigation)
            {
                string target = !string.IsNullOrEmpty(markerName) ? markerName : panel ? (power && power.Carrying ? "УСТАНОВКА" : "ПАНЕЛЬ") : "КАПСУЛА";
                navigation.Refresh(eye, panel ? panel : mission && mission.Carrying ? capsule : null, target);
            }
        }

        void LateUpdate()
        {
            if (saveLabel)
            {
                bool visible = Time.unscaledTime < saveNoticeUntil;
                saveLabel.gameObject.SetActive(visible);
                saveSpinner.gameObject.SetActive(visible && !saveError);
                bool writing = saveNoticeUntil - Time.unscaledTime > .8f;
                saveLabel.text = saveError ? "ОШИБКА СОХРАНЕНИЯ" : writing ? "СОХРАНЕНИЕ…" : "СОХРАНЕНО";
                if (writing) saveSpinner.rectTransform.Rotate(0, 0, -200 * Time.unscaledDeltaTime);
            }
            if (!tablet) tablet = FindAnyObjectByType<SupplyTablet>();
            bool tabletOpen = tablet && tablet.IsOpen;
            if (missionRegion) missionRegion.gameObject.SetActive(!tabletOpen);
            if (compassRegion) compassRegion.gameObject.SetActive(!tabletOpen);
            if (inventoryRegion) inventoryRegion.gameObject.SetActive(!tabletOpen);
            if (controlsRegion)
            {
                controlsRegion.gameObject.SetActive(!tabletOpen);
                controlsRegion.sizeDelta = new Vector2(292, string.IsNullOrEmpty(hatchKey.text) ? 146 : 174);
            }
            if (suitRegion) suitRegion.gameObject.SetActive(!tabletOpen);
            if (compactSuitRegion) compactSuitRegion.gameObject.SetActive(tabletOpen);
            if (compactOxygen)
            {
                compactOxygen.text = oxygenValue.text;
                compactOxygen.color = oxygenValue.color;
            }
            if (economy && supplyBalance)
            {
                supplyBalance.SetText("×{0}", (float)economy.RawIron);
                if (ingotBalance) ingotBalance.SetText("×{0}", (float)economy.Ingots);
                supplyNotice.text = economy.Status;
                if (deliveryRegion) deliveryRegion.gameObject.SetActive(!string.IsNullOrWhiteSpace(supplyNotice.text));
                if (deliveryProgress)
                {
                    deliveryProgress.gameObject.SetActive(economy.DeliveryBusy);
                    float progress = 1 - Mathf.Clamp01((float)economy.DeliverySecondsRemaining / Mathf.Max(6, economy.Catalog.deliverySeconds));
                    deliveryProgress.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 276 * progress);
                }
            }
            if (!throwMeter) return;
            bool show=throwInventory && throwInventory.ShowThrowCharge;
            throwMeter.gameObject.SetActive(show);
            aimDot.gameObject.SetActive(!tabletOpen && (!director || director.FirstPersonView));
            if (action) action.gameObject.SetActive(!show);
            if (interactionRegion) interactionRegion.gameObject.SetActive(!show && !tabletOpen && !string.IsNullOrWhiteSpace(action.text));
            if (!show) return;
            float amount = throwInventory.ThrowCharge01;
            bool full = Mathf.Approximately(amount, 1f);
            throwFill.fillAmount = full ? 1f : amount;
            throwReady.SetActive(full);
        }

        static string SlotIcon(CarryableItem item)
        {
            if (!item) return null;
            if (item.material == IronMaterial.Ore) return "12-IronOre";
            if (item.material == IronMaterial.Ingot) return "13-IronIngot";
            switch (item.supplyItem)
            {
                case SupplyItemId.Furnace: return "01-Furnace";
                case SupplyItemId.MethaneTank: return item.charge > .001f ? "15-CH4-Full" : "02-CH4";
                case SupplyItemId.OxygenTank: return item.charge > .001f ? "14-O2-Full" : "03-O2";
                case SupplyItemId.Drill: return "04-Drill";
                case SupplyItemId.Battery: return item.charge > .001f ? "16-Battery-Full" : "05-Battery";
                case SupplyItemId.Platform: return "06-Platform";
                case SupplyItemId.ChargingStation: return "07-Charging-Station";
                case SupplyItemId.Hammer: return "08-Hammer";
                case SupplyItemId.Medkit: return "17-Medkit";
                default: return item.canMineIron ? "09-Pickaxe" : null;
            }
        }

        public void SelectSlot(int index)
        {
            selectedSlot = index;
            for (int i = 0; i < rings.Length; i++)
            {
                bool selected = i == selectedSlot;
                rings[i].sprite = selected ? selectedRingSprite : idleRingSprite;
                rings[i].color = selected ? Color.white : new Color(1, 1, 1, .38f);
                if (slotKeys[i]) slotKeys[i].color = selected ? Amber : Muted;
                if (itemNames[i]) itemNames[i].color = selected ? White : Muted;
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
