using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Kodla kurulan ekranların ortak parçaları.</summary>
    public static class UiKit
    {
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        public static readonly Color Good = new Color32(98, 200, 112, 255);
        public static readonly Color Warn = new Color32(230, 172, 62, 255);
        public static readonly Color Bad = new Color32(224, 92, 74, 255);
        public static readonly Color TextOutline = new Color(0.10f, 0.05f, 0.03f, 0.92f);

        private static Sprite _ring;
        private static Sprite _disc;

        /// <summary>İnce halka; Image.Type.Filled ile dolan sayaç olarak kullanılır.</summary>
        public static Sprite Ring => _ring != null ? _ring : _ring = BuildCircle(256, 0.80f);

        public static Sprite Disc => _disc != null ? _disc : _disc = BuildCircle(128, 0f);

        public static RectTransform MakeCanvas(Transform parent, string name, int sortingOrder, out CanvasGroup group)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();
            group = root.AddComponent<CanvasGroup>();
            return (RectTransform)root.transform;
        }

        public static Image Dim(RectTransform parent, float alpha)
        {
            var dim = HudStyle.MakeImage(parent, "Dim", null, new Color(0.05f, 0.035f, 0.025f, alpha));
            dim.raycastTarget = true;
            HudStyle.Stretch(dim.rectTransform);
            return dim;
        }

        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var panel = HudStyle.MakeImage(parent, name, HudStyle.WitcherPanel, Color.white);
            panel.type = Image.Type.Sliced;
            HudStyle.Place(panel.rectTransform, anchor, Center, position, size);
            return panel;
        }

        /// <summary>Kutusuna sığan, gerekirse satır atlayan yazı.</summary>
        public static Text Label(Transform parent, string name, string value, int size, Color color, Vector2 anchor, Vector2 position, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = HudStyle.MakeText(parent, name, size, color, align);
            HudStyle.Place(text.rectTransform, anchor, Center, position, box);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(16, size);
            text.resizeTextMaxSize = size;
            text.text = value;
            return text;
        }

        public static Image RadialFill(Transform parent, string name, Color color, float size)
        {
            var ring = HudStyle.MakeImage(parent, name, Ring, color);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillAmount = 0f;
            HudStyle.Place(ring.rectTransform, Center, Center, Vector2.zero, new Vector2(size, size));
            return ring;
        }

        public static MenuButton Button(Transform parent, string name, Vector2 anchor, Vector2 position, float width, string label, int size, System.Action clicked)
        {
            var button = MenuButton.Create(parent, name, width, label, size, clicked);
            var rect = (RectTransform)button.transform;
            HudStyle.Place(rect, anchor, Center, position, rect.sizeDelta);
            return button;
        }

        private static Sprite BuildCircle(int size, float innerRadius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            var soft = 2.5f / half;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                var a = Mathf.Clamp01((0.98f - d) / soft);
                if (innerRadius > 0f) a *= Mathf.Clamp01((d - innerRadius) / soft);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), Center, 100f);
        }
    }
}
