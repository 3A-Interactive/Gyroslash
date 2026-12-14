using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public sealed class VolumeControl : MonoBehaviour
    {
        private Slider _slider;
        private Text _percent;
        private MenuButton _muteButton;

        public static VolumeControl Create(Transform parent, string name, Vector2 position, float width = 560f)
        {
            AudioPreferences.EnsureLoaded();

            var row = HudStyle.MakeRect(parent, name);
            HudStyle.Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), position, new Vector2(width, 64f));

            var label = HudStyle.MakeText(row, "Label", 26, HudStyle.Ink, TextAnchor.MiddleLeft);
            HudStyle.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(58f, 40f));
            label.text = "Ses";

            var sliderWidth = Mathf.Max(180f, width - 270f);
            var sliderRect = HudStyle.MakeRect(row, "Slider");
            HudStyle.Place(sliderRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(sliderWidth, 24f));

            var background = HudStyle.MakeImage(sliderRect, "Background", HudStyle.SliderTrack, Color.white);
            background.type = Image.Type.Sliced;
            background.raycastTarget = true;
            HudStyle.Stretch(background.rectTransform);

            var fillArea = HudStyle.MakeRect(sliderRect, "FillArea");
            HudStyle.Area(fillArea, 0.02f, 0.16f, 0.98f, 0.84f);
            var fill = HudStyle.MakeImage(fillArea, "Fill", HudStyle.SliderFill, Color.white);
            fill.type = Image.Type.Sliced;
            HudStyle.Stretch(fill.rectTransform);

            var handleArea = HudStyle.MakeRect(sliderRect, "HandleArea");
            HudStyle.Area(handleArea, 0.03f, 0f, 0.97f, 1f);
            var handle = HudStyle.MakeImage(handleArea, "Handle", HudStyle.Knob, Color.white);
            handle.preserveAspect = true;
            handle.raycastTarget = true;
            HudStyle.Place(handle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));

            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;

            var percent = HudStyle.MakeText(row, "Percent", 24, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Place(percent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f + sliderWidth + 14f, 0f), new Vector2(72f, 40f));

            var muteButton = MenuButton.Create(row, "Mute", 118f, "Açık", 21, AudioPreferences.ToggleMute);
            var muteRect = muteButton.GetComponent<RectTransform>();
            HudStyle.Place(muteRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, muteRect.sizeDelta);

            var control = row.gameObject.AddComponent<VolumeControl>();
            control._slider = slider;
            control._percent = percent;
            control._muteButton = muteButton;
            slider.onValueChanged.AddListener(control.OnSliderChanged);
            control.Sync();
            return control;
        }

        private void OnEnable()
        {
            AudioPreferences.Changed += Sync;
            Sync();
        }

        private void OnDisable()
        {
            AudioPreferences.Changed -= Sync;
        }

        private void OnSliderChanged(float value)
        {
            AudioPreferences.SetVolume(value);
        }

        private void Sync()
        {
            if (_slider == null) return;
            AudioPreferences.EnsureLoaded();
            _slider.SetValueWithoutNotify(AudioPreferences.EffectiveVolume);
            _percent.text = $"%{Mathf.RoundToInt(AudioPreferences.EffectiveVolume * 100f)}";
            _muteButton.SetLabel(AudioPreferences.Muted ? "Kapalı" : "Açık");
        }
    }
}
