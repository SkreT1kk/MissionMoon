using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MissionMoon
{
    public sealed class SupplyTablet : MonoBehaviour
    {
        const string ModelPath = "SupplyTablet/SupplyTablet";
        const string LayerName = "TabletView";
        const float ScreenWidth = 1000f;
        const float ScreenHeight = 586f;
        const float ContentScale = .92f;
        const float CardWidth = 940f;
        const float CardHeight = 52f;
        const float HoverScale = 1.016f;

        static readonly Color ScreenColor = new Color32(13, 30, 35, 255);
        static readonly Color PanelColor = new Color32(25, 47, 52, 255);
        static readonly Color FocusColor = new Color32(43, 70, 68, 255);
        static readonly Color Accent = new Color32(255, 172, 91, 255);
        static readonly Color Pale = new Color32(246, 238, 218, 255);
        static readonly Color Muted = new Color32(167, 192, 189, 255);

<<<<<<< Updated upstream
        LunarEconomy economy;
        SupplyCatalog Catalog => economy.Catalog;
        Image[] rows, highlights;
        Image checkout;
        TextMeshProUGUI checkoutLabel, walletLabel, statusLabel;
=======
        static readonly (string Icon, string Name, string Summary, string Price)[] Catalog =
        {
            ("01-Furnace", "Печь", "Переплавляет руду", "3 руды"),
            ("02-CH4", "Пустой баллон CH4", "Для метана", "2 слитка"),
            ("03-O2", "Пустой баллон O2", "Для кислорода", "2 слитка"),
            ("04-Drill", "Дрель", "Добывает руду", "4 слитка"),
            ("05-Battery", "Пустой аккумулятор", "Хранит заряд", "1 слиток"),
            ("06-Platform", "Площадка", "Основание для модулей", "2 руды"),
            ("07-Charging-Station", "Зарядная станция", "Заряжает аккумуляторы", "4 слитка")
        };

        readonly Image[] rows = new Image[Catalog.Length];
        readonly Image[] highlights = new Image[Catalog.Length];
        readonly Image[] orderButtons = new Image[Catalog.Length];
>>>>>>> Stashed changes
        Camera playerCamera, deviceCamera;
        Transform pivot;
        UniversalAdditionalCameraData cameraData;
        TMP_FontAsset font;
        Material displayFont;
        Texture2D casingWear, displayGrain;
        TextMeshProUGUI orderStatus;
        float progress;
        int selection, layer, layerMask;
        int hoveredCard = -1;
        bool cameraPreviouslySawLayer;

        public bool IsOpen { get; private set; }

        internal static SupplyTablet Create(Camera camera, TMP_FontAsset typeface)
        {
            var economy = FindAnyObjectByType<LunarEconomy>();
            if (!economy || !economy.Catalog || economy.Catalog.products.Length == 0)
            {
                Debug.LogError("Supply tablet requires a configured LunarEconomy catalog.");
                return null;
            }
            var model = Resources.Load<GameObject>(ModelPath);
            int viewLayer = LayerMask.NameToLayer(LayerName);
            if (!model || viewLayer < 0)
            {
                Debug.LogError("Supply tablet requires its model and the TabletView layer.");
                return null;
            }

            var root = new GameObject("Supply tablet");
            root.transform.SetParent(camera.transform, false);
            var tablet = root.AddComponent<SupplyTablet>();
            if (tablet.Initialize(camera, typeface, model, viewLayer, economy)) return tablet;
            Destroy(root);
            return null;
        }

        bool Initialize(Camera camera, TMP_FontAsset typeface, GameObject model, int viewLayer, LunarEconomy owner)
        {
            economy = owner;
            rows = new Image[Catalog.products.Length];
            highlights = new Image[Catalog.products.Length];
            playerCamera = camera;
            font = typeface;
            layer = viewLayer;
            layerMask = 1 << layer;
            pivot = new GameObject("Tablet lift").transform;
            pivot.SetParent(transform, false);
            var housing = Instantiate(model, pivot).transform;
            housing.name = "Supply terminal and glove";
            var center = housing.Find("DisplayCenter");
            var right = housing.Find("DisplayRight");
            var top = housing.Find("DisplayTop");
            if (!center || !right || !top)
            {
                Debug.LogError("Supply tablet model is missing its screen markers.");
                return false;
            }
            Vector3 displayRight = pivot.InverseTransformVector(right.position - center.position);
            Vector3 displayUp = pivot.InverseTransformVector(top.position - center.position);
            var rotation = Quaternion.LookRotation(Vector3.Cross(displayRight, displayUp), displayUp);
            housing.localRotation = Quaternion.Inverse(rotation) * housing.localRotation;
            housing.localPosition -= pivot.InverseTransformPoint(center.position);

            foreach (var renderer in housing.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            ApplyCasingWear(housing);
            BuildScreen(displayRight.magnitude * 2f);
            foreach (var child in pivot.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
            SetupCamera();
            SetVisible(false);
            return true;
        }

        void SetupCamera()
        {
            var cameraObject = new GameObject("Tablet overlay camera");
            cameraObject.transform.SetParent(transform, false);
            deviceCamera = cameraObject.AddComponent<Camera>();
            deviceCamera.enabled = false;
            deviceCamera.cullingMask = layerMask;
            deviceCamera.nearClipPlane = .025f;
            deviceCamera.farClipPlane = 3f;
            deviceCamera.allowHDR = playerCamera.allowHDR;
            var overlayData = deviceCamera.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderPostProcessing = false;
            overlayData.renderShadows = false;
            cameraData = playerCamera.GetUniversalAdditionalCameraData();
            cameraData.cameraStack.Add(deviceCamera);
            cameraPreviouslySawLayer = (playerCamera.cullingMask & layerMask) != 0;
            playerCamera.cullingMask &= ~layerMask;
            pivot.Find("Catalog screen").GetComponent<Canvas>().worldCamera = deviceCamera;

            var lamp = new GameObject("Tablet key light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(-.45f, .48f, .03f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 1.7f;
            light.intensity = .65f;
            light.cullingMask = layerMask;
        }

        internal bool ReadInput(Keyboard keys, bool canOpen)
        {
            bool wasOpen = IsOpen;
            if (!canOpen) Close();
            else if (keys != null)
            {
                if (keys.tabKey.wasPressedThisFrame)
                {
                    if (IsOpen) Close();
                    else
                    {
                        IsOpen = true;
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                    }
                }
                else if (IsOpen && keys.escapeKey.wasPressedThisFrame) Close();
                else if (IsOpen)
                {
                    if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame)
                        Select(selection - 1);
                    if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame)
                        Select(selection + 1);
                    if (keys.enterKey.wasPressedThisFrame) economy.TryOrder(selection);
                    ReadPointer(Mouse.current);
                    if (keys.enterKey.wasPressedThisFrame) ShowOrderStatus();
                }
            }
            return wasOpen || IsOpen;
        }

        void ReadPointer(Mouse mouse)
        {
            hoveredCard = -1;
            if (mouse == null || !deviceCamera.enabled) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (RectTransformUtility.RectangleContainsScreenPoint(checkout.rectTransform, pointer, deviceCamera) &&
                mouse.leftButton.wasPressedThisFrame)
                economy.TryOrder(selection);
            for (int i = 0; i < rows.Length; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, pointer, deviceCamera))
                    continue;

                hoveredCard = i;
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Select(i);
                    if (RectTransformUtility.RectangleContainsScreenPoint(orderButtons[i].rectTransform, pointer, deviceCamera))
                        ShowOrderStatus();
                }
                break;
            }
        }

        void UpdateCardHover()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                bool hovered = IsOpen && i == hoveredCard;
                Color baseColor = i == selection ? FocusColor : PanelColor;
                rows[i].color = hovered ? Color.Lerp(baseColor, Muted, .16f) : baseColor;
                orderButtons[i].color = hovered ? Color.Lerp(Accent, Pale, .18f) : Accent;

                var card = rows[i].rectTransform;
                float scale = Mathf.MoveTowards(card.localScale.x, hovered ? HoverScale : 1f,
                    .22f * Time.unscaledDeltaTime);
                card.localScale = new Vector3(scale, scale, 1f);
            }
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            hoveredCard = -1;
            Cursor.lockState = Application.isFocused ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !Application.isFocused;
        }

        internal void ResetView()
        {
            Close();
            progress = 0;
            if (deviceCamera) SetVisible(false);
        }

        void LateUpdate()
        {
            if (!deviceCamera) return;
<<<<<<< Updated upstream
            if (IsOpen || progress > 0) UpdateShop();
=======
            if (IsOpen || progress > 0f) UpdateCardHover();
>>>>>>> Stashed changes
            progress = Mathf.MoveTowards(progress, IsOpen ? 1 : 0,
                Time.unscaledDeltaTime / (IsOpen ? .26f : .19f));
            if (progress <= 0)
            {
                SetVisible(false);
                return;
            }

            float fov = playerCamera.fieldOfView;
            deviceCamera.fieldOfView = fov;
            deviceCamera.rect = playerCamera.rect;
            float halfFovTangent = Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
            float verticalDistance = .39f / (2 * halfFovTangent * .70f);
            float horizontalDistance = .67f / (2 * halfFovTangent * playerCamera.aspect * .84f);
            float distance = Mathf.Max(verticalDistance, horizontalDistance);
            float remaining = progress - 1f;
            float eased = IsOpen
                ? 1f + remaining * remaining * (2.25f * remaining + 1.25f)
                : Mathf.SmoothStep(0, 1, progress);
            pivot.localPosition = Vector3.LerpUnclamped(new Vector3(.16f, -.61f, distance * .88f),
                new Vector3(.014f, .006f, distance), eased);
            pivot.localRotation = Quaternion.SlerpUnclamped(
                Quaternion.Euler(29, -22, -18), Quaternion.Euler(4, -5, 1), eased);
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            if (pivot.gameObject.activeSelf != visible) pivot.gameObject.SetActive(visible);
            if (deviceCamera.enabled != visible) deviceCamera.enabled = visible;
        }

        void OnDestroy()
        {
            Close();
            Destroy(displayFont);
            Destroy(casingWear);
            Destroy(displayGrain);
            if (cameraData && deviceCamera) cameraData.cameraStack.Remove(deviceCamera);
            if (playerCamera && cameraPreviouslySawLayer) playerCamera.cullingMask |= layerMask;
        }

        void ApplyCasingWear(Transform housing)
        {
            casingWear = new Texture2D(128, 128, TextureFormat.RGBA32, true)
            {
                name = "Tablet dust and wear",
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float dust = Mathf.PerlinNoise(x * .046f, y * .046f);
                float grain = Mathf.PerlinNoise(x * .63f, y * .63f);
                float scuff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.63f, .8f,
                    Mathf.PerlinNoise(x * .42f + y * .18f, y * .034f)));
                float shade = Mathf.Clamp01(.68f + .21f * dust + .14f * grain + .15f * scuff);
                pixels[y * 128 + x] = new Color(shade, shade * .98f, shade * .94f, 1f);
            }
            casingWear.SetPixels(pixels);
            casingWear.Apply(true, true);

            var properties = new MaterialPropertyBlock();
            foreach (var renderer in housing.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var material = materials[slot];
                    if (!material || (material.name != "Tablet_Ivory" && material.name != "Tablet_Orange"
                        && material.name != "Tablet_Graphite" && material.name != "Tablet_Teal"
                        && material.name != "Tablet_Metal")) continue;

                    properties.Clear();
                    renderer.GetPropertyBlock(properties, slot);
                    properties.SetTexture("_BaseMap", casingWear);
                    properties.SetFloat("_Smoothness", .24f);
                    renderer.SetPropertyBlock(properties, slot);
                }
            }
        }

        void AddDisplayGrain(RectTransform screen)
        {
            const int width = 128;
            const int height = 512;
            displayGrain = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Tablet scanlines and glass",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = x / (width - 1f) * 2f - 1f;
                float v = y / (height - 1f) * 2f - 1f;
                float edge = Mathf.SmoothStep(0f, .18f, (u * u + v * v) * .5f);
                float scanline = y % 4 == 0 ? .12f : .015f;
                float grain = Mathf.PerlinNoise(x * .81f, y * .72f) * .07f;
                pixels[y * width + x] = new Color(.04f, .045f, .052f, edge + scanline + grain);
            }
            displayGrain.SetPixels(pixels);
            displayGrain.Apply(false, true);

            var overlay = new GameObject("Display scanlines", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            Place(overlay, screen, 0, 0, ScreenWidth, ScreenHeight);
            var image = overlay.GetComponent<UnityEngine.UI.RawImage>();
            image.texture = displayGrain;
            image.raycastTarget = false;
        }

        void BuildScreen(float width)
        {
            var screen = new GameObject("Catalog screen", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)screen.transform;
            rect.SetParent(pivot, false);
            rect.sizeDelta = new Vector2(ScreenWidth, ScreenHeight);
            rect.localPosition = new Vector3(0, 0, -.0007f);
            rect.localScale = Vector3.one * (width / ScreenWidth);
            screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            displayFont = new Material(font.material);
            displayFont.SetFloat("_OutlineSoftness", .12f);

            Panel(rect, "Display background", 0, 0, ScreenWidth, ScreenHeight, ScreenColor);
<<<<<<< Updated upstream
            Panel(rect, "Header line", 34, 117, 932, 2, FocusColor);
            Panel(rect, "Signal lamp", 36, 31, 11, 11, Accent);
            Label(rect, "Network", "ЛУННАЯ ДОСТАВКА", 55, 25, 550, 31, 21, Accent);
            Label(rect, "Title", "Магазин", 34, 54, 620, 58, 46, Pale);
            walletLabel = Label(rect, "Currency", "", 590, 54, 375, 52, 20, Pale, TextAlignmentOptions.Right);
            Label(rect, "Catalog", "КАТАЛОГ", 36, 135, 480, 34, 22, Muted);
            Label(rect, "Delivery", "ОРБИТАЛЬНАЯ ДОСТАВКА", 550, 135, 416, 34, 22, Muted);
=======
            var contentObject = new GameObject("Catalog content", typeof(RectTransform));
            float inset = (1f - ContentScale) * .5f;
            var content = Place(contentObject, rect, ScreenWidth * inset, ScreenHeight * inset,
                ScreenWidth, ScreenHeight);
            content.localScale = new Vector3(ContentScale, ContentScale, 1f);
            Panel(content, "Header line", 34, 117, 932, 2, FocusColor);
            Panel(content, "Signal lamp", 36, 31, 11, 11, Accent);
            Label(content, "Network", "ЛУННАЯ ДОСТАВКА", 55, 25, 550, 31, 21, Accent);
            Label(content, "Title", "Магазин", 34, 54, 620, 58, 46, Pale);
            Label(content, "Currency", "РАСЧЁТ РУДОЙ И СЛИТКАМИ", 590, 57, 376, 45, 20, Muted, TextAlignmentOptions.Right);
            Label(content, "Catalog", "КАТАЛОГ  /  ОРБИТАЛЬНАЯ ДОСТАВКА", 36, 118, 550, 19, 17, Muted);
>>>>>>> Stashed changes

            for (int i = 0; i < Catalog.products.Length; i++)
            {
<<<<<<< Updated upstream
                var product = Catalog.products[i];
                float rowStep = Mathf.Min(52, 312f / Catalog.products.Length);
                float rowHeight = rowStep - 4;
                float y = 173 + rowStep * i;
                rows[i] = Panel(rect, product.title, 34, y, 492, rowHeight, PanelColor);
                highlights[i] = Panel(rect, "Selection bar", 34, y, 5, rowHeight, Accent);
                Panel(rect, "Product badge", 46, y + 4, 48, rowHeight - 8, ScreenColor);
                Label(rect, "Product mark", product.mark, 46, y + 4, 48, rowHeight - 8, 18, Accent, TextAlignmentOptions.Center);
                Label(rect, "Product name", product.title, 107, y + 1, 404, 23, 20, Pale);
                Label(rect, "Price", Price(product), 107, y + 23, 404, 17, 15, Muted);
            }

            Panel(rect, "Selected product", 550, 173, 416, 302, PanelColor);
            Panel(rect, "Detail badge", 575, 196, 68, 58, ScreenColor);
            itemMark = Label(rect, "Selected mark", "", 575, 196, 68, 58, 24, Accent, TextAlignmentOptions.Center);
            itemPrice = Label(rect, "Selected price", "", 670, 196, 264, 58, 31, Accent, TextAlignmentOptions.Right);
            itemTitle = Label(rect, "Selected title", "", 575, 266, 363, 40, 31, Pale);
            itemDescription = Label(rect, "Selected description", "", 575, 313, 354, 79, 23, Muted, TextAlignmentOptions.TopLeft);
            itemDescription.textWrappingMode = TextWrappingModes.Normal;
            checkout = Panel(rect, "Order button", 575, 411, 366, 41, Accent);
            checkoutLabel = Label(rect, "Order label", "ЗАКАЗАТЬ", 575, 411, 366, 41, 19, ScreenColor, TextAlignmentOptions.Center);
            statusLabel = Label(rect, "Order status", "", 550, 480, 416, 22, 17, Muted);
            Panel(rect, "Footer line", 34, 503, 932, 2, FocusColor);
            Label(rect, "Browse", "МЫШЬ / A / D   ВЫБОР", 34, 522, 490, 43, 22, Pale);
            Label(rect, "Close", "TAB   УБРАТЬ", 552, 522, 414, 43, 22, Pale, TextAlignmentOptions.Right);
=======
                var product = Catalog[i];
                float y = 137 + (CardHeight + 4f) * i;
                rows[i] = Panel(content, product.Name, 30, y, CardWidth, CardHeight, PanelColor);
                var card = rows[i].rectTransform;
                card.pivot = new Vector2(.5f, .5f);
                card.anchoredPosition += new Vector2(CardWidth * .5f, -CardHeight * .5f);

                highlights[i] = Panel(card, "Selection bar", 0, 0, 4, CardHeight, Accent);
                Panel(card, "Icon background", 12, 3, 63, 46, ScreenColor);
                var iconObject = new GameObject("Product icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                Place(iconObject, card, 19, 1, 49, 50);
                var icon = iconObject.GetComponent<UnityEngine.UI.Image>();
                icon.sprite = Resources.Load<Sprite>($"SupplyTablet/Icons/{product.Icon}");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = icon.sprite != null;

                Label(card, "Product name", product.Name, 88, 0, 309, CardHeight, 27, Pale);
                Label(card, "Summary", product.Summary, 405, 0, 256, CardHeight, 20, Muted);
                Label(card, "Price", product.Price, 667, 0, 96, CardHeight, 23, Accent, TextAlignmentOptions.Right);
                orderButtons[i] = Panel(card, "Order", 782, 4, 146, 44, Accent);
                Label(card, "Order label", "Заказать", 782, 4, 146, 44, 24, ScreenColor, TextAlignmentOptions.Center);
            }

            Panel(content, "Footer line", 34, 533, 932, 2, FocusColor);
            Label(content, "Browse", "МЫШЬ / A / D   ВЫБОР", 34, 539, 340, 34, 20, Pale);
            orderStatus = Label(content, "Order status", "", 374, 539, 350, 34, 19, Accent, TextAlignmentOptions.Center);
            Label(content, "Close", "TAB   УБРАТЬ", 724, 539, 242, 34, 22, Pale, TextAlignmentOptions.Right);
            AddDisplayGrain(rect);
>>>>>>> Stashed changes
            Select(0);
        }

        void Select(int index)
        {
            selection = (index + Catalog.products.Length) % Catalog.products.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].color = i == selection ? FocusColor : PanelColor;
                highlights[i].enabled = i == selection;
            }
<<<<<<< Updated upstream
            var product = Catalog.products[selection];
            itemMark.text = product.mark;
            itemTitle.text = product.title;
            itemDescription.text = product.description;
            itemPrice.text = Price(product);
            UpdateShop();
        }

        static string Price(SupplyCatalog.Product product) =>
            $"{(product.payment == IronMaterial.Ore ? "РУДА" : "СЛИТКИ")} · {product.price}";

        void UpdateShop()
        {
            walletLabel.text = $"РУДА  {economy.RawIron}   |   СЛИТКИ  {economy.Ingots}";
            bool allowed = economy.CanOrder(selection, out string reason);
            checkout.color = allowed ? Accent : PanelColor;
            checkoutLabel.color = allowed ? ScreenColor : Muted;
            checkoutLabel.text = allowed ? "ЗАКАЗАТЬ" : reason;
            statusLabel.text = economy.Status;
=======
            orderStatus.text = "";
        }

        void ShowOrderStatus()
        {
            orderStatus.text = "ДОСТАВКА НЕДОСТУПНА";
>>>>>>> Stashed changes
        }

        static RectTransform Place(GameObject item, Transform parent, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static Image Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(Image));
            Place(item, parent, x, y, width, height);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        TextMeshProUGUI Label(Transform parent, string name, string text, float x, float y, float width,
            float height, int size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(item, parent, x, y, width, height);
            var label = item.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = displayFont;
            label.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(y * .041f) * .35f);
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = text;
            label.raycastTarget = false;
            return label;
        }
    }
}
