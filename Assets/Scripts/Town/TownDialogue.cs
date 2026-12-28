using System;
using System.Collections.Generic;
using Gyroslash.Round;
using Gyroslash.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Town
{
    /// <summary>
    /// Hikâye sahnesi: altta konuşma kutusu. Satırlar okunacak süre kadar durup kendiliğinden ilerler, çünkü oyuncu
    /// ekrandan uzakta olabilir; düğme ya da Enter beklemeyi atlar. Seçimli sahne sonunda karar bekler.
    /// </summary>
    public sealed class TownDialogue : MonoBehaviour
    {
        private const float LettersPerSecond = 42f;

        private StoryScene _scene;
        private Action<string> _done;
        private Action<string> _speakerChanged;
        private Text _speaker;
        private Text _text;
        private Image _timer;
        private MenuButton _next;
        private readonly List<MenuButton> _choices = new List<MenuButton>();
        private RectTransform _box;
        private int _line;
        private float _age;

        public bool IsOpen => _scene != null;

        public static TownDialogue Create(RectTransform canvas)
        {
            var root = HudStyle.MakeRect(canvas, "Dialogue");
            HudStyle.Stretch(root);
            var view = root.gameObject.AddComponent<TownDialogue>();
            foreach (var top in new[] { true, false })
            {
                var bar = HudStyle.MakeImage(root, "Letterbox", null, new Color(0.03f, 0.02f, 0.015f, 1f));
                HudStyle.Area(bar.rectTransform, 0f, top ? 0.91f : 0f, 1f, top ? 1f : 0.05f);
            }
            var bottom = new Vector2(0.5f, 0f);
            view._box = UiKit.Panel(root, "Box", bottom, new Vector2(0f, 200f), new Vector2(1500f, 260f)).rectTransform;
            view._speaker = UiKit.Label(view._box, "Speaker", string.Empty, 36, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -44f), new Vector2(1400f, 48f), TextAnchor.MiddleLeft);
            view._text = UiKit.Label(view._box, "Text", string.Empty, 38, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -118f), new Vector2(1400f, 104f), TextAnchor.UpperLeft);
            view._next = UiKit.Button(view._box, "Next", new Vector2(1f, 0f), new Vector2(-150f, 48f), 220f, "Devam", 28, view.Advance);
            view._timer = HudStyle.MakeImage(view._box, "Timer", HudStyle.WitcherSliderFill, Color.white);
            view._timer.type = Image.Type.Filled;
            view._timer.fillMethod = Image.FillMethod.Horizontal;
            HudStyle.Place(view._timer.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(50f, 48f), new Vector2(1120f, 6f));
            for (var i = 0; i < 2; i++)
            {
                var index = i;
                view._choices.Add(UiKit.Button(view._box, $"Choice_{i}", bottom, new Vector2(i == 0 ? -170f : 170f, 52f), 310f, string.Empty, 34, () => view.Choose(index)));
            }
            root.gameObject.SetActive(false);
            return view;
        }

        /// <param name="speakerChanged">Konuşan değişti; kamera ona dönsün.</param>
        /// <param name="done">Seçilen StoryChoice.Id, seçim yoksa null.</param>
        public void Play(StoryScene scene, Action<string> speakerChanged, Action<string> done)
        {
            _scene = scene;
            _done = done;
            _speakerChanged = speakerChanged;
            _line = 0;
            gameObject.SetActive(true);
            ShowLine();
        }

        public void Stop()
        {
            _scene = null;
            _done = null;
            gameObject.SetActive(false);
        }

        private bool AtChoice => _line == _scene.Lines.Count - 1 && _scene.Choices.Count > 0;
        private string Line => _scene.Lines[_line].Text;
        private float ReadSeconds => Line.Length / LettersPerSecond + 1.6f + Line.Length * 0.035f;

        private void ShowLine()
        {
            var line = _scene.Lines[_line];
            _age = 0f;
            _speaker.text = line.Speaker;
            _text.text = string.Empty;
            _text.fontStyle = string.IsNullOrEmpty(line.Speaker) ? FontStyle.Italic : FontStyle.Normal;
            _next.gameObject.SetActive(!AtChoice);
            _timer.gameObject.SetActive(!AtChoice);
            foreach (var choice in _choices) choice.gameObject.SetActive(false);
            _speakerChanged?.Invoke(line.Speaker);
        }

        private void Update()
        {
            if (_scene == null) return;
            _age += Time.unscaledDeltaTime;
            var letters = Mathf.FloorToInt(_age * LettersPerSecond);
            var line = Line;
            // Görünmeyen harfler de yer kaplasın ki satırlar yazılırken kaymasın.
            _text.text = letters >= line.Length ? line : $"{line.Substring(0, letters)}<color=#00000000>{line.Substring(letters)}</color>";
            if (AtChoice)
            {
                if (letters < line.Length) return;
                for (var i = 0; i < _scene.Choices.Count && i < _choices.Count; i++)
                {
                    if (_choices[i].gameObject.activeSelf) continue;
                    _choices[i].SetLabel(_scene.Choices[i].Label);
                    _choices[i].gameObject.SetActive(true);
                }
                return;
            }
            _timer.fillAmount = Mathf.Clamp01(_age / ReadSeconds);
            var keyboard = Keyboard.current;
            var skip = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
            if (skip || _age >= ReadSeconds) Advance();
        }

        private void Advance()
        {
            if (_scene == null || AtChoice) return;
            if (_line + 1 < _scene.Lines.Count)
            {
                _line++;
                ShowLine();
                return;
            }
            Finish(null);
        }

        private void Choose(int index)
        {
            if (_scene != null && AtChoice) Finish(_scene.Choices[index].Id);
        }

        private void Finish(string choice)
        {
            var done = _done;
            Stop();
            done?.Invoke(choice);
        }
    }
}
