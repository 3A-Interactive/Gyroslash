using System.Collections.Generic;
using System.Globalization;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Raunt arası: üç yükseltmeden biri seçilir. Tıklama, 1/2/3 ya da telefonla sol/yukarı/sağ savurma.
    /// Koşu bitince de yukarı savurmak yeni koşu başlatır; oyuncu klavyeye dönmek zorunda kalmaz.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class RewardScreen : MonoBehaviour
    {
        private const float KeyDelay = 0.4f;

        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Color CardIdle = new Color(0.86f, 0.82f, 0.74f, 1f);
        private static readonly Key[] ChoiceKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };
        private static readonly Key[] ChoiceNumpad = { Key.Numpad1, Key.Numpad2, Key.Numpad3 };
        private static readonly string[] ChoiceHints = { "1 · sola savur", "2 · yukarı savur", "3 · sağa savur" };
        private static readonly SwingDirection[] ChoiceDirections = { SwingDirection.Left, SwingDirection.Up, SwingDirection.Right };

        private sealed class Card
        {
            public RectTransform Rect;
            public Image Background;
            public Image Fill;
            public Text Name;
            public Text Description;
            public Text Owned;
            public bool Hovered;
        }

        private readonly List<Card> _cards = new List<Card>();
        private RoundManager _round;
        private SwordController _sword;
        private GameObject _root;
        private CanvasGroup _group;
        private Text _title;
        private Text _subtitle;
        private SwingChoice _swing;
        private float _shownFor;

        private void Start()
        {
            _round = GetComponent<RoundManager>();
            _sword = FindAnyObjectByType<SwordController>();
            HudStyle.EnsureEventSystem();
            Build();
            _root.SetActive(false);
            _round.RewardsOffered += Show;
            _round.RunEnded += OnRunEnded;
        }

        private void OnDestroy()
        {
            if (_round == null) return;
            _round.RewardsOffered -= Show;
            _round.RunEnded -= OnRunEnded;
        }

        private void OnRunEnded(RunSummary _) => _swing = new SwingChoice(2.5f, 1.4f);

        private void Show(IReadOnlyList<PerkDefinition> offer)
        {
            _swing = new SwingChoice();
            _shownFor = 0f;
            var clear = _round.LastClear;
            _title.text = clear.WasBoss ? "Boss devrildi!" : $"Raunt {clear.RoundNumber} geçildi!";
            var flawless = clear.FlawlessBonus > 0 ? $"  ·  Hasarsız +{clear.FlawlessBonus.ToString("N0", Culture)}" : string.Empty;
            var healed = clear.HealthHealed > 0 ? $"  ·  +{clear.HealthHealed} can" : string.Empty;
            _subtitle.text = $"Puan {_round.Model.Score.ToString("N0", Culture)}  ·  Süre bonusu +{clear.TimeBonus.ToString("N0", Culture)}{flawless}{healed}\nBir yükseltme seç";

            for (var i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                card.Rect.gameObject.SetActive(i < offer.Count);
                card.Hovered = false;
                if (i >= offer.Count) continue;
                card.Name.text = offer[i].Name;
                card.Description.text = offer[i].Description;
                var owned = _round.Model.Perks.TakenCount(offer[i].Id);
                card.Owned.text = owned > 0 ? $"Sende {owned} tane var" : string.Empty;
            }
            _group.alpha = 0f;
            _root.SetActive(true);
        }

        private void Update()
        {
            if (_round == null || _round.Model == null || _round.Model.State != RoundState.Finished)
            {
                Hide();
                return;
            }

            var dt = Time.unscaledDeltaTime;
            if (_round.Offer.Count > 0) UpdateRewards(dt);
            else if (_round.Model.Outcome == RoundOutcome.Defeated) UpdateRestart(dt);
        }

        private void UpdateRewards(float dt)
        {
            _shownFor += dt;
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 4f * dt);
            var confirmed = StepSwing(dt);

            for (var i = 0; i < _round.Offer.Count && i < _cards.Count; i++)
            {
                var card = _cards[i];
                var marked = _swing.Highlighted == ChoiceDirections[i];
                var active = marked || card.Hovered;
                card.Background.color = active ? Color.white : CardIdle;
                card.Fill.fillAmount = marked ? _swing.ConfirmProgress : 0f;
                card.Rect.localScale = Vector3.one * Mathf.Lerp(card.Rect.localScale.x, active ? 1.06f : 1f, 1f - Mathf.Exp(-16f * dt));

                if ((marked && confirmed) || KeyPressed(i))
                {
                    Choose(i);
                    return;
                }
            }
        }

        private void UpdateRestart(float dt)
        {
            // Kılıç imleç olarak kullanılıyorsa düğmeye doğrultmak koşuyu yanlışlıkla başlatmasın.
            if (SwordPointer.IsUsable) return;
            if (_swing == null || !StepSwing(dt)) return;
            if (_swing.Highlighted == SwingDirection.Up) _round.Restart();
            else _swing = new SwingChoice(0f, 1.4f);
        }

        private bool StepSwing(float dt)
        {
            // Yalnızca gerçek telefon: fare modu seçim sırasında kapalı, veri akmaz.
            if (_swing == null || _sword == null || !_sword.HasLiveData) return false;
            var view = _sword.reference != null ? _sword.reference : Camera.main != null ? Camera.main.transform : null;
            if (view == null) return false;
            var tip = Vector3.Cross(_sword.AngularVelocity, _sword.BladeDirection);
            return _swing.Step(new Vector2(Vector3.Dot(tip, view.right), Vector3.Dot(tip, view.up)), dt);
        }

        private bool KeyPressed(int index)
        {
            var keyboard = Keyboard.current;
            return keyboard != null && _shownFor >= KeyDelay &&
                   (keyboard[ChoiceKeys[index]].wasPressedThisFrame || keyboard[ChoiceNumpad[index]].wasPressedThisFrame);
        }

        private void Choose(int index)
        {
            // Son vuruşun tıklaması kartı seçmesin.
            if (_shownFor < KeyDelay) return;
            RoundAudio.PlayClick();
            Hide();
            _round.ChoosePerk(index);
        }

        private void Hide()
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
        }

        private void Build()
        {
            _root = new GameObject("RewardScreen Canvas", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root.AddComponent<GraphicRaycaster>();
            _group = _root.AddComponent<CanvasGroup>();

            var dim = HudStyle.MakeImage(_root.transform, "Dim", null, new Color(0.08f, 0.05f, 0.03f, 0.62f));
            dim.raycastTarget = true;
            HudStyle.Stretch(dim.rectTransform);

            _title = HudStyle.MakeText(_root.transform, "Title", 88, HudStyle.Gold, TextAnchor.MiddleCenter);
            HudStyle.Place(_title.rectTransform, Center, Center, new Vector2(0f, 385f), new Vector2(1600f, 110f));
            _subtitle = HudStyle.MakeText(_root.transform, "Subtitle", 40, HudStyle.Cream, TextAnchor.MiddleCenter);
            HudStyle.Place(_subtitle.rectTransform, Center, Center, new Vector2(0f, 270f), new Vector2(1600f, 110f));

            for (var i = 0; i < ChoiceKeys.Length; i++)
                _cards.Add(BuildCard(i));
        }

        private Card BuildCard(int index)
        {
            var background = HudStyle.MakeImage(_root.transform, $"Card_{index}", HudStyle.SlicedPanel, CardIdle);
            background.type = Image.Type.Sliced;
            background.raycastTarget = true;
            var rect = background.rectTransform;
            HudStyle.Place(rect, Center, Center, new Vector2((index - 1) * 520f, -60f), new Vector2(480f, 440f));

            var card = new Card { Rect = rect, Background = background };
            card.Name = CardText(rect, "Name", 52, HudStyle.Ink, 0.62f, 0.86f);
            card.Description = CardText(rect, "Description", 38, HudStyle.Ink, 0.34f, 0.62f);
            card.Owned = CardText(rect, "Owned", 28, HudStyle.Warning, 0.24f, 0.34f);
            CardText(rect, "Hint", 34, HudStyle.Ink, 0.12f, 0.24f).text = ChoiceHints[index];

            card.Fill = HudStyle.MakeImage(rect, "Confirm", HudStyle.SliderFill, HudStyle.Gold);
            card.Fill.type = Image.Type.Filled;
            card.Fill.fillMethod = Image.FillMethod.Horizontal;
            card.Fill.fillAmount = 0f;
            HudStyle.Place(card.Fill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(340f, 14f));

            var trigger = background.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => { card.Hovered = true; RoundAudio.PlayHover(); });
            AddTrigger(trigger, EventTriggerType.PointerExit, () => card.Hovered = false);
            AddTrigger(trigger, EventTriggerType.PointerClick, () => Choose(index));
            return card;
        }

        private static Text CardText(Transform parent, string name, int size, Color color, float yMin, float yMax)
        {
            var text = HudStyle.MakeText(parent, name, size, color, TextAnchor.MiddleCenter);
            HudStyle.Area(text.rectTransform, 0.12f, yMin, 0.88f, yMax);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
            return text;
        }

        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }
    }
}
