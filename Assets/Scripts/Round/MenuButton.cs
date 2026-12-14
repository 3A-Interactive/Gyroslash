using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public sealed class MenuButton : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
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
            var normal = HudStyle.Load("button_normal");
            var hover = HudStyle.Load("button_hover");

            var root = HudStyle.MakeRect(parent, name);
            HudStyle.FitWidth(root, normal, width);

            var hitArea = root.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;

            var visual = HudStyle.MakeImage(root, "Visual", normal, Color.white);
            HudStyle.Place(visual.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, root.sizeDelta);

            var button = root.gameObject.AddComponent<MenuButton>();
            button._visual = visual;
            button._normal = normal;
            button._hover = hover;
            button._pressedSprite = HudStyle.Load("button_pressed");
            button._clicked = clicked;
            button._normalSize = root.sizeDelta;
            button._hoverSize = new Vector2(
                button._normalSize.x * hover.rect.width / normal.rect.width,
                button._normalSize.y * hover.rect.height / normal.rect.height);

            var text = HudStyle.MakeText(root, "Label", labelSize, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Area(text.rectTransform, 0.10f, 0.14f, 0.90f, 0.86f);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = labelSize;
            text.text = label;
            button._label = text;
            return button;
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
