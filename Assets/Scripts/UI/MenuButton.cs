using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Taş düğme. Görsel dokuz parçaya bölünerek gerilir; yükseklik yazı boyundan gelir, genişlikle birlikte büyümez.
    /// </summary>
    public sealed class MenuButton : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        /// <summary>Alt alta ya da yan yana düğmeler arasında bırakılacak boşluk.</summary>
        public const float Gap = 16f;

        private const float HeightPerLabelSize = 2.1f;
        private const float NormalBorder = 20f;
        private const float HoverBorder = 34f;

        private static Sprite _normalSliced;
        private static Sprite _hoverSliced;
        private static Sprite _pressedSliced;

        private Image _visual;
        private Sprite _normal;
        private Sprite _hover;
        private Sprite _pressedSprite;
        private Vector2 _normalSize;
        private Vector2 _hoverSize;
        private Text _label;
        private Action _clicked;
        private bool _over;
        private bool _pressed;
        private float _targetScale = 1f;

        public static MenuButton Create(Transform parent, string name, float width, string label, int labelSize, Action clicked)
        {
            var normal = Sliced(ref _normalSliced, "button_normal", NormalBorder);
            var hover = Sliced(ref _hoverSliced, "button_hover", HoverBorder);
            var height = Mathf.Round(labelSize * HeightPerLabelSize);
            var artScale = height / normal.rect.height;

            var root = HudStyle.MakeRect(parent, name);
            root.sizeDelta = new Vector2(width, height);

            var hitArea = root.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;
            // Aradaki boşluk da seçilsin ama komşu düğmeye taşmasın: nişan alması kolay olur.
            hitArea.raycastPadding = Vector4.one * (-0.5f * Gap);

            var visual = HudStyle.MakeImage(root, "Visual", normal, Color.white);
            HudStyle.Place(visual.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, root.sizeDelta);
            visual.type = Image.Type.Sliced;
            visual.pixelsPerUnitMultiplier = 1f / artScale;

            var button = root.gameObject.AddComponent<MenuButton>();
            button._visual = visual;
            button._normal = normal;
            button._hover = hover;
            button._pressedSprite = Sliced(ref _pressedSliced, "button_pressed", NormalBorder);
            button._clicked = clicked;
            button._normalSize = root.sizeDelta;
            // Parlama görselin dışına taşar; düğmenin kendisi yerinde kalsın diye fark kadar büyütülür.
            button._hoverSize = button._normalSize + (hover.rect.size - normal.rect.size) * artScale;

            var text = HudStyle.MakeText(root, "Label", labelSize, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Area(text.rectTransform, 0.10f, 0.14f, 0.90f, 0.86f);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = labelSize;
            text.text = label;
            button._label = text;
            return button;
        }

        private static Sprite Sliced(ref Sprite cache, string name, float border)
        {
            if (cache != null) return cache;
            var source = HudStyle.Load(name);
            return cache = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
        }

        private void Update()
        {
            var current = transform.localScale.x;
            var next = Mathf.Lerp(current, _targetScale, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (Mathf.Abs(next - _targetScale) < 0.002f) next = _targetScale;
            transform.localScale = Vector3.one * next;
        }

        public void SetLabel(string text)
        {
            if (_label != null) _label.text = text;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _over = true;
            _targetScale = _pressed ? 0.97f : 1.025f;
            Show(_hover, _hoverSize);
            RoundAudio.PlayHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _over = false;
            _pressed = false;
            _targetScale = 1f;
            Show(_normal, _normalSize);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pressed = true;
            _targetScale = 0.97f;
            Show(_pressedSprite, _normalSize);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
            _targetScale = _over ? 1.025f : 1f;
            if (_over) Show(_hover, _hoverSize);
            else Show(_normal, _normalSize);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            RoundAudio.PlayClick();
            _clicked?.Invoke();
        }

        private void OnDisable()
        {
            _over = false;
            _pressed = false;
            _targetScale = 1f;
            transform.localScale = Vector3.one;
            if (_visual != null) Show(_normal, _normalSize);
        }

        private void Show(Sprite sprite, Vector2 size)
        {
            _visual.sprite = sprite;
            _visual.rectTransform.sizeDelta = size;
        }
    }
}
