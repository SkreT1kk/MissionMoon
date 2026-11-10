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
        const float MaxCardHeight = 52f;
        const float HoverScale = 1.016f;

        static readonly Color ScreenColor = new Color32(13, 30, 35, 255);
        static readonly Color PanelColor = new Color32(25, 47, 52, 255);
        static readonly Color FocusColor = new Color32(43, 70, 68, 255);
        static readonly Color Accent = new Color32(255, 172, 91, 255);
        static readonly Color Pale = new Color32(246, 238, 218, 255);
        static readonly Color Muted = new Color32(167, 192, 189, 255);

        LunarEconomy economy;
        SupplyCatalog Catalog => economy.Catalog;
        Image[] rows, highlights, orderButtons;
        Camera playerCamera, deviceCamera;
        Transform pivot;
        UniversalAdditionalCameraData cameraData;
        TMP_FontAsset font;
        Material displayFont;
        Texture2D casingWear, displayGrain;
        TextMeshProUGUI walletLabel, ingotWalletLabel, orderStatus;
        float progress;
        int selection, layer, layerMask;
        int hoveredCard = -1, hoveredOrder = -1, pressedOrder = -1, clickedOrder = -1;
        float orderFeedbackUntil;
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
            orderButtons = new Image[Catalog.products.Length];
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
                    ReadPointer(Mouse.current, keys.enterKey.wasPressedThisFrame);
                }
            }
            return wasOpen || IsOpen;
        }

        void ReadPointer(Mouse mouse, bool confirmSelection)
        {
            hoveredCard = -1;
            hoveredOrder = -1;
            if (!Application.isFocused || !deviceCamera.enabled)
            {
                pressedOrder = -1;
                return;
            }

            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                for (int i = 0; i < rows.Length; i++)
                {
                    if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, pointer, deviceCamera))
                        continue;

                    hoveredCard = i;
                    if (RectTransformUtility.RectangleContainsScreenPoint(orderButtons[i].rectTransform, pointer, deviceCamera))
                        hoveredOrder = i;
                    break;
                }

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    pressedOrder = hoveredOrder;
                    if (hoveredCard >= 0) Select(hoveredCard);
                }
            }

            if (confirmSelection)
            {
                pressedOrder = -1;
                SubmitOrder(selection);
            }
            else if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                int order = pressedOrder;
                pressedOrder = -1;
                if (order >= 0 && order == hoveredOrder)
                {
                    Select(order);
                    SubmitOrder(order);
                }
            }
            else if (mouse == null || !mouse.leftButton.isPressed)
            {
                pressedOrder = -1;
            }
        }

        void SubmitOrder(int index)
        {
            clickedOrder = index;
            orderFeedbackUntil = Time.unscaledTime + .16f;
            economy.TryOrder(index);
        }

        void UpdateShop()
        {
            walletLabel.text = "×" + economy.RawIron;
            ingotWalletLabel.text = "×" + economy.Ingots;
            string status = economy.Status;
            if (IsOpen && hoveredOrder >= 0 && string.IsNullOrEmpty(status))
                economy.CanOrder(hoveredOrder, out status);
            orderStatus.text = status;
            for (int i = 0; i < rows.Length; i++)
            {
                bool hovered = IsOpen && i == hoveredCard;
                Color baseColor = i == selection ? FocusColor : PanelColor;
                rows[i].color = hovered ? Color.Lerp(baseColor, Muted, .16f) : baseColor;
                bool allowed = economy.CanOrder(i, out _);
                bool buttonHovered = IsOpen && i == hoveredOrder;
                bool buttonPressed = IsOpen && ((buttonHovered && i == pressedOrder) ||
                    (i == clickedOrder && Time.unscaledTime < orderFeedbackUntil));
                Color buttonColor = allowed ? Accent : Color.Lerp(Accent, PanelColor, .18f);
                if (buttonPressed)
                    buttonColor = Color.Lerp(buttonColor, ScreenColor, .23f);
                else if (buttonHovered)
                    buttonColor = Color.Lerp(buttonColor, Pale, .45f);
                orderButtons[i].color = buttonColor;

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
            hoveredCard = hoveredOrder = pressedOrder = clickedOrder = -1;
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
            if (IsOpen || progress > 0f) UpdateShop();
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
            var contentObject = new GameObject("Catalog content", typeof(RectTransform));
            float inset = (1f - ContentScale) * .5f;
            var content = Place(contentObject, rect, ScreenWidth * inset, ScreenHeight * inset,
                ScreenWidth, ScreenHeight);
            content.localScale = new Vector3(ContentScale, ContentScale, 1f);
            Panel(content, "Header line", 34, 111, 932, 2, FocusColor);
            var deliveryIcon = Panel(content, "Lunar delivery icon", 33, 24, 29, 29, Color.white);
            deliveryIcon.sprite = Resources.Load<Sprite>("SupplyTablet/Icons/21-Delivery");
            deliveryIcon.preserveAspect = true;
            Label(content, "Network", "ЛУННАЯ ДОСТАВКА", 72, 25, 533, 31, 21, Accent);
            Label(content, "Title", "Магазин", 34, 51, 620, 58, 44, Pale);
            PaymentIcon(content, "Ore balance icon", IronMaterial.Ore, 656, 59, 42);
            walletLabel = Label(content, "Currency", "", 703, 54, 78, 52, 25, Pale, TextAlignmentOptions.Left);
            PaymentIcon(content, "Ingot balance icon", IronMaterial.Ingot, 795, 59, 42);
            ingotWalletLabel = Label(content, "Metal currency", "", 842, 54, 123, 52, 25, Pale, TextAlignmentOptions.Left);
            Label(content, "Catalog", "КАТАЛОГ  /  ОРБИТАЛЬНАЯ ДОСТАВКА", 36, 114, 550, 24, 17, Muted);

            float cardHeight = Mathf.Min(MaxCardHeight, 384f / Catalog.products.Length - 4f);
            for (int i = 0; i < Catalog.products.Length; i++)
            {
                var product = Catalog.products[i];
                string iconName = ProductIcon(product.id);
                float y = 143 + (cardHeight + 4f) * i;
                rows[i] = Panel(content, product.title, 30, y, CardWidth, cardHeight, PanelColor);
                var card = rows[i].rectTransform;
                card.pivot = new Vector2(.5f, .5f);
                card.anchoredPosition += new Vector2(CardWidth * .5f, -cardHeight * .5f);

                highlights[i] = Panel(card, "Selection bar", 0, 0, 4, cardHeight, Accent);
                Panel(card, "Icon background", 12, 3, 63, cardHeight - 6, ScreenColor);
                var iconObject = new GameObject("Product icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                Place(iconObject, card, (87f - cardHeight) * .5f, 1, cardHeight - 2, cardHeight - 2);
                var icon = iconObject.GetComponent<UnityEngine.UI.Image>();
                icon.sprite = iconName == null ? null : Resources.Load<Sprite>($"SupplyTablet/Icons/{iconName}");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = icon.sprite != null;
                if (!icon.sprite)
                    Label(card, "Product mark", product.mark, 12, 3, 63, cardHeight - 6, 20, Accent, TextAlignmentOptions.Center);

                Label(card, "Product name", product.title, 88, 0, 488, cardHeight, 27, Pale);
                PaymentIcon(card, "Price resource icon", product.payment, 600, 1, cardHeight - 2);
                Label(card, "Price", "×" + product.price, 646, 0, 104, cardHeight, 25, Accent, TextAlignmentOptions.Left);
                orderButtons[i] = Panel(card, "Order", 782, 4, 146, cardHeight - 8, Accent);
                Label(card, "Order label", "Заказать", 782, 4, 146, cardHeight - 8, 20, ScreenColor, TextAlignmentOptions.Center);
            }

            Panel(content, "Footer line", 34, 538, 932, 2, FocusColor);
            Label(content, "Browse", "МЫШЬ / A / D   ВЫБОР", 34, 543, 340, 34, 20, Pale);
            orderStatus = Label(content, "Order status", "", 374, 543, 350, 34, 19, Accent, TextAlignmentOptions.Center);
            Label(content, "Close", "TAB   УБРАТЬ", 724, 543, 242, 34, 22, Pale, TextAlignmentOptions.Right);
            AddDisplayGrain(rect);
            Select(0);
            UpdateShop();
        }

        void Select(int index)
        {
            selection = (index + Catalog.products.Length) % Catalog.products.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].color = i == selection ? FocusColor : PanelColor;
                highlights[i].enabled = i == selection;
            }
        }

        static string ProductIcon(SupplyItemId id) => id switch
        {
            SupplyItemId.Furnace => "01-Furnace",
            SupplyItemId.MethaneTank => "02-CH4",
            SupplyItemId.OxygenTank => "03-O2",
            SupplyItemId.Drill => "04-Drill",
            SupplyItemId.Battery => "05-Battery",
            SupplyItemId.Platform => "06-Platform",
            SupplyItemId.ChargingStation => "07-Charging-Station",
            SupplyItemId.Hammer => "08-Hammer",
            SupplyItemId.Medkit => "17-Medkit",
            _ => null
        };

        static void PaymentIcon(Transform parent, string name, IronMaterial resource, float x, float y, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            Place(go, parent, x, y, size, size);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.sprite = Resources.Load<Sprite>("SupplyTablet/Icons/" +
                (resource == IronMaterial.Ore ? "12-IronOre" : "13-IronIngot"));
            image.preserveAspect = true;
            image.raycastTarget = false;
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
