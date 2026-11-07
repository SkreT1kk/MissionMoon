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

        static readonly Color ScreenColor = new Color32(13, 30, 35, 255);
        static readonly Color PanelColor = new Color32(25, 47, 52, 255);
        static readonly Color FocusColor = new Color32(43, 70, 68, 255);
        static readonly Color Accent = new Color32(255, 172, 91, 255);
        static readonly Color Pale = new Color32(246, 238, 218, 255);
        static readonly Color Muted = new Color32(167, 192, 189, 255);

        LunarEconomy economy;
        SupplyCatalog Catalog => economy.Catalog;
        Image[] rows, highlights;
        Image checkout;
        TextMeshProUGUI checkoutLabel, walletLabel, statusLabel;
        Camera playerCamera, deviceCamera;
        Transform pivot;
        UniversalAdditionalCameraData cameraData;
        TMP_FontAsset font;
        TextMeshProUGUI itemTitle, itemDescription, itemPrice, itemMark;
        float progress;
        int selection, layer, layerMask;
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
                }
            }
            return wasOpen || IsOpen;
        }

        void ReadPointer(Mouse mouse)
        {
            if (mouse == null || !deviceCamera.enabled) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (RectTransformUtility.RectangleContainsScreenPoint(checkout.rectTransform, pointer, deviceCamera) &&
                mouse.leftButton.wasPressedThisFrame)
                economy.TryOrder(selection);
            for (int i = 0; i < rows.Length; i++)
            {
                bool hovered = RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, pointer, deviceCamera);
                if (hovered && mouse.leftButton.wasPressedThisFrame) Select(i);
                rows[i].color = i == selection ? FocusColor : hovered ? Color.Lerp(PanelColor, FocusColor, .6f) : PanelColor;
            }
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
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
            if (IsOpen || progress > 0) UpdateShop();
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
            if (cameraData && deviceCamera) cameraData.cameraStack.Remove(deviceCamera);
            if (playerCamera && cameraPreviouslySawLayer) playerCamera.cullingMask |= layerMask;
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

            Panel(rect, "Display background", 0, 0, ScreenWidth, ScreenHeight, ScreenColor);
            Panel(rect, "Header line", 34, 117, 932, 2, FocusColor);
            Panel(rect, "Signal lamp", 36, 31, 11, 11, Accent);
            Label(rect, "Network", "ЛУННАЯ ДОСТАВКА", 55, 25, 550, 31, 21, Accent);
            Label(rect, "Title", "Магазин", 34, 54, 620, 58, 46, Pale);
            walletLabel = Label(rect, "Currency", "", 590, 54, 375, 52, 20, Pale, TextAlignmentOptions.Right);
            Label(rect, "Catalog", "КАТАЛОГ", 36, 135, 480, 34, 22, Muted);
            Label(rect, "Delivery", "ОРБИТАЛЬНАЯ ДОСТАВКА", 550, 135, 416, 34, 22, Muted);

            for (int i = 0; i < Catalog.products.Length; i++)
            {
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
