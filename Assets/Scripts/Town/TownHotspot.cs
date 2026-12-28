using System;
using Gyroslash.Round;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gyroslash.Town
{
    /// <summary>3B sahnedeki bir şeyin üstüne oturan, tıklanabilir isim levhası. Telefon imleciyle de çalışır.</summary>
    public sealed class TownHotspot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const float TopBarHeight = 118f;

        private Transform _target;
        private Bounds _bounds;
        private RectTransform _rect;
        private RectTransform _canvas;
        private RectTransform _plate;
        private Image _plateImage;
        private Text _label;
        private Action _clicked;
        private Action<bool> _hovered;
        private Vector3 _scale;
        private bool _over;

        /// <param name="bounds">Seçim alanı, target'ın yerelinde.</param>
        public static TownHotspot Create(RectTransform canvas, Transform target, Bounds bounds, string label, int size, Action clicked, Action<bool> hovered = null)
        {
            var hit = HudStyle.MakeImage(canvas, "Hotspot " + label, null, Color.clear);
            hit.raycastTarget = true;
            var spot = hit.gameObject.AddComponent<TownHotspot>();
            spot._rect = hit.rectTransform;
            spot._canvas = canvas;
            spot._target = target;
            spot._bounds = bounds;
            spot._clicked = clicked;
            spot._hovered = hovered;
            spot._scale = target.localScale;

            spot._plateImage = HudStyle.MakeImage(hit.rectTransform, "Plate", HudStyle.WitcherPanel, Color.white);
            spot._plateImage.type = Image.Type.Sliced;
            spot._plate = spot._plateImage.rectTransform;
            HudStyle.Place(spot._plate, UiKit.TopCenter, UiKit.Center, new Vector2(0f, 6f), new Vector2(Mathf.Max(150f, label.Length * size * 0.56f + 56f), size * 1.75f));
            spot._label = HudStyle.MakeText(spot._plate, "Label", size, HudStyle.WitcherBone, TextAnchor.MiddleCenter);
            HudStyle.Stretch(spot._label.rectTransform);
            spot._label.text = label;
            return spot;
        }

        /// <summary>Levhayı ekrandaki yerine taşır.</summary>
        public void Follow(Camera camera)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var origin = _target.position;
            for (var i = 0; i < 8; i++)
            {
                var corner = _bounds.center + Vector3.Scale(_bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                var p = (Vector2)camera.WorldToViewportPoint(origin + _target.rotation * corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            var size = _canvas.rect.size;
            HudStyle.Place(_rect, (min + max) * 0.5f, UiKit.Center, Vector2.zero, Vector2.Scale(max - min, size));
            // Uzun binaların levhası üst şeridin altına girmesin.
            var half = _plate.sizeDelta.y * 0.5f;
            var highest = size.y - TopBarHeight - half - max.y * size.y;
            _plate.anchoredPosition = new Vector2(0f, Mathf.Min(6f, highest));
        }

        private void Update()
        {
            var k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            _plate.localScale = Vector3.Lerp(_plate.localScale, Vector3.one * (_over ? 1.12f : 1f), k);
            if (_hovered != null) _target.localScale = Vector3.Lerp(_target.localScale, _scale * (_over ? 1.05f : 1f), k);
        }

        public void OnPointerEnter(PointerEventData eventData) => SetOver(true);

        public void OnPointerExit(PointerEventData eventData) => SetOver(false);

        public void OnPointerClick(PointerEventData eventData)
        {
            RoundAudio.PlayClick();
            _clicked?.Invoke();
        }

        private void SetOver(bool over)
        {
            if (_over == over) return;
            _over = over;
            _label.color = over ? HudStyle.WitcherBrightGold : HudStyle.WitcherBone;
            if (over) RoundAudio.PlayHover();
            _hovered?.Invoke(over);
        }

        private void OnDisable()
        {
            SetOver(false);
            _plate.localScale = Vector3.one;
            if (_target != null) _target.localScale = _scale;
        }
    }
}
