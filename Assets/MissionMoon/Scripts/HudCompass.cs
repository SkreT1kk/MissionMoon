using TMPro;
using UnityEngine;

namespace MissionMoon
{
    /// <summary>A continuous bearing strip. Targets and graduations share the same angular scale.</summary>
    public sealed class HudCompass : MonoBehaviour
    {
        const float Center = 280, PixelsPerDegree = 4.25f;
        static readonly Color Amber = new Color32(255, 178, 77, 255);
        static readonly Color White = new Color32(247, 244, 236, 255);
        static readonly Color Muted = new Color32(183, 197, 197, 255);
        readonly RectTransform[] ticks = new RectTransform[72];
        readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[12];
        RectTransform viewport, marker;
        TextMeshProUGUI heading, edgeArrow;
        UnityEngine.UI.Image icon;
        string currentIcon;

        internal static HudCompass Create(Transform parent, TMP_FontAsset font, Sprite ring)
        {
            var existing = parent.GetComponentInChildren<HudCompass>(true);
            if (existing) return existing;
            var go = new GameObject("Bearing display", typeof(RectTransform), typeof(HudCompass));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var compass = go.GetComponent<HudCompass>();
            compass.Build(font, ring);
            return compass;
        }

        void Build(TMP_FontAsset font, Sprite ring)
        {
            viewport = Rect("Bearing viewport", transform, 20, -40, 520, 40);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>().softness = new Vector2Int(12, 0);
            for (int i = 0; i < ticks.Length; i++)
            {
                bool major = i % 6 == 0;
                var tick = Picture("Bearing tick " + i, viewport, 0, major ? -24 : -32,
                    major ? 2 : 1.5f, major ? 15 : 7, major ? Muted : new Color(.72f, .80f, .81f, .60f));
                ticks[i] = tick.rectTransform;
                ticks[i].pivot = new Vector2(.5f, 1);
                if (!major) continue;
                int degrees = i * 5;
                string caption = degrees == 0 ? "С" : degrees == 90 ? "В" : degrees == 180 ? "Ю" :
                    degrees == 270 ? "З" : degrees.ToString();
                var label = Text("Bearing label " + degrees, viewport, font, caption, 0, 0, 60, 24, 18,
                    degrees % 90 == 0 ? Amber : White);
                label.rectTransform.pivot = new Vector2(.5f, 1);
                labels[i / 6] = label;
            }
            Picture("Bearing baseline", transform, 20, -79, 520, 2, new Color(.72f, .80f, .81f, .5f));
            Picture("Fixed heading index", transform, Center - 1.5f, -65, 3, 20, Amber);
            heading = Text("Navigation heading", transform, font, "000°", 230, -86, 100, 32, 24, White);
            Picture("Heading left wing", transform, 209, -101, 14, 2, Amber);
            Picture("Heading right wing", transform, 337, -101, 14, 2, Amber);

            marker = Rect("Navigation target", transform, Center, -22, 36, 36);
            marker.pivot = Vector2.one * .5f;
            var outline = Picture("Navigation target ring", marker, 0, 0, 36, 36, Amber);
            outline.sprite = ring;
            icon = Picture("Navigation target icon", marker, 4, -4, 28, 28, Color.white);
            icon.preserveAspect = true;
            edgeArrow = Text("Navigation edge arrow", marker, font, "", 37, -1, 20, 34, 30, Amber);
            marker.gameObject.SetActive(false);
        }

        internal void Refresh(Transform eye, Transform target, string markerName)
        {
            if (!eye) return;
            float yaw = eye.eulerAngles.y;
            UpdateScale(yaw);
            marker.gameObject.SetActive(target);
            if (!target) return;
            string key = IconKey(markerName);
            if (currentIcon != key)
            {
                currentIcon = key;
                icon.sprite = Resources.Load<Sprite>("SupplyTablet/Icons/" + key);
            }
            Vector3 direction = target.position - eye.position;
            float bearing = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float offset = Mathf.DeltaAngle(yaw, bearing);
            marker.anchoredPosition = new Vector2(Mathf.Clamp(Center + offset * PixelsPerDegree, 38, 522), -22);
            bool left = offset < -57, right = offset > 57;
            edgeArrow.gameObject.SetActive(left || right);
            edgeArrow.text = left ? "‹" : "›";
            edgeArrow.rectTransform.anchoredPosition = new Vector2(left ? -17 : 33, -1);
        }

        void UpdateScale(float yaw)
        {
            // DeltaAngle keeps north continuous through 359° -> 0°. The jump is outside the mask.
            for (int i = 0; i < ticks.Length; i++)
            {
                float x = 260 + Mathf.DeltaAngle(yaw, i * 5) * PixelsPerDegree;
                var position = ticks[i].anchoredPosition;
                position.x = x; ticks[i].anchoredPosition = position;
                if (i % 6 != 0) continue;
                var label = labels[i / 6];
                label.rectTransform.anchoredPosition = new Vector2(x, 0);
                label.gameObject.SetActive(x >= 30 && x <= 490);
            }
            heading.SetText("{0:000}°", Mathf.RoundToInt(Mathf.Repeat(yaw, 360)) % 360);
        }

        static string IconKey(string markerName)
        {
            switch (markerName)
            {
                case "ПАНЕЛЬ": return "11-SolarPanel";
                case "ЛУНОХОД": return "18-Rover";
                case "ФИЛЬТР": return "10-Filter";
                case "ПЕЩЕРА": return "20-Cave";
                case "ОЗЕРО": return "02-CH4";
                case "УСТАНОВКА": return "06-Platform";
                default: return "19-Ship";
            }
        }

        static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static UnityEngine.UI.Image Picture(string name, Transform parent, float x, float y, float width, float height, Color color)
        {
            var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color; image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, string text,
            float x, float y, float width, float height, float size, Color color)
        {
            var label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.text = text; label.fontSize = size; label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }
    }
}
