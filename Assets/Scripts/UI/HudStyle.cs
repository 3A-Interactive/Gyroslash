using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public static class HudStyle
    {
        public static readonly Color Ink = new Color32(59, 42, 26, 255);
        public static readonly Color Cream = new Color32(255, 244, 218, 255);
        public static readonly Color Ruby = new Color32(214, 74, 66, 255);
        public static readonly Color Sapphire = new Color32(91, 143, 214, 255);
        public static readonly Color Amber = new Color32(224, 160, 58, 255);
        public static readonly Color Gold = new Color32(255, 214, 120, 255);
        public static readonly Color Warning = new Color32(179, 38, 30, 255);
        public static readonly Color WitcherGold = new Color32(217, 170, 82, 255);
        public static readonly Color WitcherBrightGold = new Color32(244, 212, 134, 255);
        public static readonly Color WitcherBronze = new Color32(138, 106, 54, 255);
        public static readonly Color WitcherBone = new Color32(236, 227, 208, 255);
        public static readonly Color WitcherMuted = new Color32(174, 164, 146, 255);

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static Font _serif;
        private static Sprite _radial;
        private static Sprite _knob;
        private static Sprite _leftVignette;
        private static Sprite _divider;
        private static Sprite _card;
        private static Sprite _slicedPanel;
        private static Sprite _sliderTrack;
        private static Sprite _sliderFill;
        private static Sprite _slashLine;
        private static Sprite _slashArrow;
        private static Sprite _witcherPanel;
        private static Sprite _witcherRowHover;
        private static Sprite _witcherTabActive;
        private static Sprite _witcherButton;
        private static Sprite _witcherKeyBadge;
        private static Sprite _witcherDiamond;
        private static Sprite _witcherChevron;
        private static Sprite _witcherSliderTrack;
        private static Sprite _witcherSliderFill;
        private static Sprite _witcherVerticalDivider;

        public static Font Serif
        {
            get
            {
                if (_serif == null) _serif = Resources.Load<Font>("Hud/Fonts/EBGaramond-Bold");
                return _serif;
            }
        }

        public static Sprite Radial
        {
            get
            {
                if (_radial == null) _radial = BuildRadial(128);
                return _radial;
            }
        }

        public static Sprite Knob
        {
            get
            {
                if (_knob == null) _knob = BuildKnob(64);
                return _knob;
            }
        }

        public static Sprite LeftVignette
        {
            get
            {
                if (_leftVignette == null) _leftVignette = BuildLeftVignette(256, 16);
                return _leftVignette;
            }
        }

        public static Sprite Divider
        {
            get
            {
                if (_divider == null) _divider = BuildDivider(256, 8);
                return _divider;
            }
        }

        public static Sprite Card
        {
            get
            {
                if (_card == null) _card = BuildCard(32);
                return _card;
            }
        }

        public static Sprite SlicedPanel
        {
            get
            {
                if (_slicedPanel == null)
                {
                    var source = Load("pause_panel");
                    if (source != null)
                        _slicedPanel = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(56f, 42f, 56f, 42f));
                }
                return _slicedPanel;
            }
        }

        public static Sprite SliderTrack
        {
            get
            {
                if (_sliderTrack == null) _sliderTrack = BuildSliderTrack(64, 24);
                return _sliderTrack;
            }
        }

        public static Sprite SliderFill
        {
            get
            {
                if (_sliderFill == null) _sliderFill = BuildSliderFill(64, 20);
                return _sliderFill;
            }
        }

        public static Sprite SlashLine
        {
            get
            {
                if (_slashLine == null) _slashLine = BuildSlashLine(256, 32);
                return _slashLine;
            }
        }

        public static Sprite SlashArrow
        {
            get
            {
                if (_slashArrow == null) _slashArrow = BuildSlashArrow(64);
                return _slashArrow;
            }
        }

        public static Sprite WitcherPanel
        {
            get
            {
                if (_witcherPanel == null) _witcherPanel = BuildWitcherPanel(64, 64);
                return _witcherPanel;
            }
        }

        public static Sprite WitcherRowHover
        {
            get
            {
                if (_witcherRowHover == null) _witcherRowHover = BuildWitcherRowHover(128, 32);
                return _witcherRowHover;
            }
        }

        public static Sprite WitcherTabActive
        {
            get
            {
                if (_witcherTabActive == null) _witcherTabActive = BuildWitcherTabActive(128, 32);
                return _witcherTabActive;
            }
        }

        public static Sprite WitcherButton
        {
            get
            {
                if (_witcherButton == null) _witcherButton = BuildWitcherButton(64, 32);
                return _witcherButton;
            }
        }

        public static Sprite WitcherKeyBadge
        {
            get
            {
                if (_witcherKeyBadge == null) _witcherKeyBadge = BuildWitcherKeyBadge(32, 32);
                return _witcherKeyBadge;
            }
        }

        public static Sprite WitcherDiamond
        {
            get
            {
                if (_witcherDiamond == null) _witcherDiamond = BuildWitcherDiamond(32);
                return _witcherDiamond;
            }
        }

        public static Sprite WitcherChevron
        {
            get
            {
                if (_witcherChevron == null) _witcherChevron = BuildWitcherChevron(32);
                return _witcherChevron;
            }
        }

        public static Sprite WitcherSliderTrack
        {
            get
            {
                if (_witcherSliderTrack == null) _witcherSliderTrack = BuildWitcherSliderTrack(64, 16);
                return _witcherSliderTrack;
            }
        }

        public static Sprite WitcherSliderFill
        {
            get
            {
                if (_witcherSliderFill == null) _witcherSliderFill = BuildWitcherSliderFill(32, 16);
                return _witcherSliderFill;
            }
        }

        public static Sprite WitcherVerticalDivider
        {
            get
            {
                if (_witcherVerticalDivider == null) _witcherVerticalDivider = BuildWitcherVerticalDivider(8, 256);
                return _witcherVerticalDivider;
            }
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static Sprite Load(string name)
        {
            if (Sprites.TryGetValue(name, out var cached) && cached != null) return cached;
            var sprite = Resources.Load<Sprite>("Hud/" + name);
            if (sprite == null) Debug.LogError($"[HudStyle] Resources/Hud/{name} sprite olarak yüklenemedi");
            Sprites[name] = sprite;
            return sprite;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        public static RectTransform MakeRect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Stretch(RectTransform rect)
        {
            Area(rect, 0f, 0f, 1f, 1f);
        }

        public static void Area(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void FitWidth(RectTransform rect, Sprite sprite, float width)
        {
            rect.sizeDelta = new Vector2(width, width * sprite.rect.height / sprite.rect.width);
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var image = MakeRect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image MakeSprite(Transform parent, string name, string spriteName)
        {
            return MakeImage(parent, name, Load(spriteName), Color.white);
        }

        public static Text MakeText(Transform parent, string name, int size, Color color, TextAnchor anchor)
        {
            var rect = MakeRect(parent, name);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Serif;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -2f);
            return text;
        }

        public static void AddOutline(Text text, Color color, float distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
        }

        private static Sprite BuildRadial(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    var alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.1f, distance));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildKnob(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            var rimDark = new Color32(74, 48, 22, 255);
            var brass = new Color32(194, 146, 64, 255);
            var centerLit = new Color32(246, 214, 134, 255);
            var centerDark = new Color32(176, 128, 52, 255);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var offset = new Vector2(x + 0.5f - half, y + 0.5f - half) / half;
                    var dist = offset.magnitude;
                    if (dist >= 0.96f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    var aa = Mathf.Clamp01((0.96f - dist) / 0.08f);
                    Color c;
                    if (dist > 0.80f)
                        c = rimDark;
                    else if (dist > 0.62f)
                        c = brass;
                    else
                    {
                        var light = Mathf.Clamp01(0.5f + (-offset.x + offset.y) * 0.65f);
                        c = Color.Lerp(centerDark, centerLit, light);
                    }
                    c.a = aa;
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildLeftVignette(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var baseColor = new Color32(20, 13, 9, 255);
            for (var x = 0; x < width; x++)
            {
                var t = x / (float)(width - 1);
                float alpha;
                if (t < 0.32f)
                    alpha = Mathf.Lerp(0.90f, 0.74f, t / 0.32f);
                else if (t < 0.58f)
                    alpha = Mathf.Lerp(0.74f, 0.20f, Mathf.SmoothStep(0f, 1f, (t - 0.32f) / 0.26f));
                else
                    alpha = Mathf.Lerp(0.20f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.58f) / 0.24f));
                var c = new Color(baseColor.r / 255f, baseColor.g / 255f, baseColor.b / 255f, alpha);
                for (var y = 0; y < height; y++)
                    pixels[y * width + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildDivider(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var gold = new Color32(217, 170, 82, 255);
            var halfH = (height - 1) * 0.5f;
            for (var y = 0; y < height; y++)
            {
                var vy = 1f - Mathf.Clamp01(Mathf.Abs(y - halfH) / halfH);
                for (var x = 0; x < width; x++)
                {
                    var tx = x / (float)(width - 1);
                    var hx = tx < 0.2f ? tx / 0.2f : tx > 0.8f ? (1f - tx) / 0.2f : 1f;
                    var a = Mathf.SmoothStep(0f, 1f, hx) * vy * 0.9f;
                    pixels[y * width + x] = new Color(gold.r / 255f, gold.g / 255f, gold.b / 255f, a);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildCard(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var fill = new Color(36f / 255f, 25f / 255f, 17f / 255f, 0.86f);
            var border = new Color(184f / 255f, 139f / 255f, 66f / 255f, 0.92f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var edge = x < 2 || x >= size - 2 || y < 2 || y >= size - 2;
                    pixels[y * size + x] = edge ? border : fill;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4f, 4f, 4f, 4f));
        }

        private static Sprite BuildSliderTrack(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var outer = new Color32(82, 54, 26, 255);
            var brass = new Color32(168, 126, 58, 255);
            var grooveTop = new Color32(28, 18, 12, 255);
            var grooveBot = new Color32(52, 35, 22, 255);
            for (var y = 0; y < height; y++)
            {
                var vt = y / (float)(height - 1);
                var groove = Color.Lerp(grooveBot, grooveTop, vt);
                for (var x = 0; x < width; x++)
                {
                    var border = x <= 1 || x >= width - 2 || y <= 1 || y >= height - 2;
                    var rim = !border && (x <= 3 || x >= width - 4 || y <= 3 || y >= height - 4);
                    pixels[y * width + x] = border ? outer : rim ? brass : groove;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10f, 8f, 10f, 8f));
        }

        private static Sprite BuildSliderFill(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var top = new Color32(246, 206, 110, 255);
            var mid = new Color32(214, 158, 56, 255);
            var bot = new Color32(154, 104, 30, 255);
            for (var y = 0; y < height; y++)
            {
                var t = y / (float)(height - 1);
                var c = t > 0.55f ? Color.Lerp(mid, top, (t - 0.55f) / 0.45f) : Color.Lerp(bot, mid, t / 0.55f);
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(8f, 6f, 8f, 6f));
        }

        private static Sprite BuildSlashLine(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var halfH = (height - 1) * 0.5f;
            var whiteGold = new Color(1f, 0.96f, 0.84f, 1f);
            var warmGold = new Color(1f, 0.78f, 0.24f, 1f);
            for (var y = 0; y < height; y++)
            {
                var ny = Mathf.Abs((y - halfH) / halfH);
                for (var x = 0; x < width; x++)
                {
                    var nx = x / (float)(width - 1);
                    var endTaper = Mathf.SmoothStep(0f, 1f, Mathf.Min(nx / 0.14f, (1f - nx) / 0.10f));
                    var thickness = Mathf.Lerp(0.18f, 1f, endTaper);
                    var dy = ny / Mathf.Max(0.05f, thickness);
                    var a = Mathf.Pow(Mathf.Clamp01(1f - dy), 1.65f) * endTaper;
                    var core = Mathf.Clamp01(1f - dy * 2.1f);
                    var c = Color.Lerp(warmGold, whiteGold, core);
                    c.a = a;
                    pixels[y * width + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildSlashArrow(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var outline = new Color(0.24f, 0.12f, 0.04f, 1f);
            var fill = new Color(1f, 0.93f, 0.72f, 1f);
            for (var y = 0; y < size; y++)
            {
                var py = (y + 0.5f) / size * 2f - 1f;
                var ay = Mathf.Abs(py);
                for (var x = 0; x < size; x++)
                {
                    var px = (x + 0.5f) / size * 2f - 1f;
                    var spineX = 0.58f - ay * 1.15f;
                    var perpDist = Mathf.Abs(px - spineX) * 0.66f;
                    var capDist = Mathf.Max(0f, ay - 0.72f);
                    var dist = Mathf.Sqrt(perpDist * perpDist + capDist * capDist);
                    if (dist >= 0.28f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }
                    var aa = Mathf.Clamp01((0.28f - dist) / 0.05f);
                    var isFill = Mathf.Clamp01((0.17f - dist) / 0.04f);
                    var c = Color.Lerp(outline, fill, isFill);
                    c.a = aa;
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildWitcherPanel(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var outerRim = new Color(4f / 255f, 3f / 255f, 2f / 255f, 0.96f);
            var goldBorder = new Color(196f / 255f, 152f / 255f, 72f / 255f, 0.80f);
            var innerBevel = new Color(4f / 255f, 3f / 255f, 2f / 255f, 0.95f);
            var cornerAccent = new Color(217f / 255f, 170f / 255f, 82f / 255f, 0.65f);
            var fillTop = new Color(18f / 255f, 15f / 255f, 12f / 255f, 0.94f);
            var fillBot = new Color(12f / 255f, 10f / 255f, 8f / 255f, 0.95f);
            for (var y = 0; y < height; y++)
            {
                var vt = y / (float)(height - 1);
                var fill = Color.Lerp(fillBot, fillTop, vt);
                for (var x = 0; x < width; x++)
                {
                    if (x == 0 || x == width - 1 || y == 0 || y == height - 1)
                    {
                        pixels[y * width + x] = outerRim;
                        continue;
                    }
                    if (x == 1 || x == width - 2 || y == 1 || y == height - 2)
                    {
                        pixels[y * width + x] = goldBorder;
                        continue;
                    }
                    if (x == 2 || x == width - 3 || y == 2 || y == height - 3)
                    {
                        pixels[y * width + x] = innerBevel;
                        continue;
                    }
                    var dx = Mathf.Min(x, width - 1 - x);
                    var dy = Mathf.Min(y, height - 1 - y);
                    var isCornerL = (dx == 5 && dy >= 5 && dy <= 10) || (dy == 5 && dx >= 5 && dx <= 10);
                    var isCornerPip = dx >= 5 && dx <= 6 && dy >= 5 && dy <= 6;
                    if (isCornerL || isCornerPip)
                    {
                        pixels[y * width + x] = Color.Lerp(fill, cornerAccent, cornerAccent.a);
                        continue;
                    }
                    pixels[y * width + x] = fill;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12f, 12f, 12f, 12f));
        }

        private static Sprite BuildWitcherRowHover(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                var isEdge = y == 0 || y == height - 1;
                for (var x = 0; x < width; x++)
                {
                    var t = x / (float)(width - 1);
                    if (isEdge)
                    {
                        var lineAlpha = Mathf.Lerp(0.82f, 0.16f, t * t);
                        pixels[y * width + x] = new Color(222f / 255f, 178f / 255f, 88f / 255f, lineAlpha);
                    }
                    else
                    {
                        var fillAlpha = Mathf.Lerp(0.24f, 0.06f, t);
                        pixels[y * width + x] = new Color(217f / 255f, 170f / 255f, 82f / 255f, fillAlpha);
                    }
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16f, 4f, 16f, 4f));
        }

        private static Sprite BuildWitcherTabActive(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var bar = new Color(244f / 255f, 206f / 255f, 118f / 255f, 1f);
            for (var y = 0; y < height; y++)
            {
                var isEdge = y == 0 || y == height - 1;
                for (var x = 0; x < width; x++)
                {
                    if (x < 3)
                    {
                        pixels[y * width + x] = bar;
                        continue;
                    }
                    var t = (x - 3) / (float)(width - 4);
                    if (isEdge)
                    {
                        var lineAlpha = Mathf.Lerp(0.85f, 0.15f, t * t);
                        pixels[y * width + x] = new Color(217f / 255f, 170f / 255f, 82f / 255f, lineAlpha);
                    }
                    else
                    {
                        var fillAlpha = Mathf.Lerp(0.28f, 0.05f, t);
                        pixels[y * width + x] = new Color(217f / 255f, 170f / 255f, 82f / 255f, fillAlpha);
                    }
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16f, 4f, 16f, 4f));
        }

        private static Sprite BuildWitcherButton(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var border = new Color(194f / 255f, 150f / 255f, 74f / 255f, 0.80f);
            var fill = new Color(24f / 255f, 21f / 255f, 18f / 255f, 0.95f);
            var topHighlight = new Color(
                Mathf.Lerp(fill.r, 1f, 0.14f),
                Mathf.Lerp(fill.g, 232f / 255f, 0.14f),
                Mathf.Lerp(fill.b, 178f / 255f, 0.14f),
                0.95f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    if (x == 0 || x == width - 1 || y == 0 || y == height - 1)
                        pixels[y * width + x] = border;
                    else if (y == height - 2)
                        pixels[y * width + x] = topHighlight;
                    else
                        pixels[y * width + x] = fill;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10f, 6f, 10f, 6f));
        }

        private static Sprite BuildWitcherKeyBadge(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var border = new Color(176f / 255f, 148f / 255f, 96f / 255f, 0.82f);
            var fill = new Color(20f / 255f, 18f / 255f, 16f / 255f, 0.95f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var isBorder = x == 0 || x == width - 1 || y == 0 || y == height - 1;
                    pixels[y * width + x] = isBorder ? border : fill;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6f, 6f, 6f, 6f));
        }

        private static Sprite BuildWitcherDiamond(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var py = (y + 0.5f) / size * 2f - 1f;
                for (var x = 0; x < size; x++)
                {
                    var px = (x + 0.5f) / size * 2f - 1f;
                    var dist = Mathf.Abs(px) + Mathf.Abs(py);
                    var aa = Mathf.Clamp01((0.82f - dist) / 0.08f);
                    var shade = Mathf.Clamp01(0.84f + (-px + py) * 0.16f);
                    pixels[y * size + x] = new Color(shade, shade, shade, aa);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildWitcherChevron(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var py = (y + 0.5f) / size * 2f - 1f;
                var ay = Mathf.Abs(py);
                for (var x = 0; x < size; x++)
                {
                    var px = (x + 0.5f) / size * 2f - 1f;
                    var spineX = 0.44f - ay * 0.92f;
                    var perpDist = Mathf.Abs(px - spineX) * 0.72f;
                    var capDist = Mathf.Max(0f, ay - 0.68f);
                    var dist = Mathf.Sqrt(perpDist * perpDist + capDist * capDist);
                    var aa = Mathf.Clamp01((0.20f - dist) / 0.06f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, aa);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildWitcherSliderTrack(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var border = new Color(138f / 255f, 106f / 255f, 54f / 255f, 0.85f);
            var groove = new Color(10f / 255f, 9f / 255f, 8f / 255f, 0.95f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var isBorder = x == 0 || x == width - 1 || y == 0 || y == height - 1;
                    pixels[y * width + x] = isBorder ? border : groove;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6f, 4f, 6f, 4f));
        }

        private static Sprite BuildWitcherSliderFill(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var top = new Color32(242, 202, 116, 255);
            var bot = new Color32(201, 144, 52, 255);
            for (var y = 0; y < height; y++)
            {
                var c = Color.Lerp(bot, top, y / (float)(height - 1));
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4f, 4f, 4f, 4f));
        }

        private static Sprite BuildWitcherVerticalDivider(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var gold = new Color32(217, 170, 82, 255);
            var halfW = (width - 1) * 0.5f;
            for (var y = 0; y < height; y++)
            {
                var ty = y / (float)(height - 1);
                var vy = ty < 0.18f ? ty / 0.18f : ty > 0.82f ? (1f - ty) / 0.18f : 1f;
                var fadeY = Mathf.SmoothStep(0f, 1f, vy);
                for (var x = 0; x < width; x++)
                {
                    var vx = 1f - Mathf.Clamp01(Mathf.Abs(x - halfW) / halfW);
                    var a = fadeY * vx * 0.9f;
                    pixels[y * width + x] = new Color(gold.r / 255f, gold.g / 255f, gold.b / 255f, a);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
