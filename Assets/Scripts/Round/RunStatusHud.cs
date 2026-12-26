using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Koşu göstergeleri: canlar, raunt hedefi, görev, alınan yükseltmeler ve can/uzatma bildirimi.</summary>
    public sealed class RunStatusHud : MonoBehaviour
    {
        private const float HeartSize = 46f;
        private const float NoticeSeconds = 1.8f;

        private static readonly Color HeartLost = new Color(0.45f, 0.38f, 0.32f, 0.45f);
        private static readonly Color Outline = new Color(0.16f, 0.06f, 0.05f, 0.9f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private readonly List<Image> _hearts = new List<Image>();
        private RoundManager _round;
        private PauseMenu _pauseMenu;
        private GameObject _root;
        private CanvasScaler _scaler;
        private RectTransform _heartRow;
        private Text _target;
        private Text _mission;
        private Text _perks;
        private Text _notice;
        private float _noticeLeft;
        private float _punch;
        private RunPerks _shownPerks;
        private int _shownPerkCount = -1;

        private void Start()
        {
            _round = GetComponent<RoundManager>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            Build();
            _round.LivesChanged += OnLivesChanged;
            _round.OvertimeStarted += OnOvertime;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (_round == null) return;
            _round.LivesChanged -= OnLivesChanged;
            _round.OvertimeStarted -= OnOvertime;
        }

        private void OnLivesChanged(int lives, int delta)
        {
            _punch = 1f;
            if (delta < 0) ShowNotice(lives == 1 ? "Son can!" : $"{delta} can", HudStyle.Ruby);
            else ShowNotice($"+{delta} can", HudStyle.Gold);
        }

        private void OnOvertime() =>
            ShowNotice($"Süre doldu! -1 can, +{_round.settings.overtimeSeconds:0} sn uzatma", HudStyle.Ruby);

        private void ShowNotice(string message, Color color)
        {
            _notice.text = message;
            _notice.color = color;
            _noticeLeft = NoticeSeconds;
        }

        private void Update()
        {
            var model = _round.Model;
            var visible = model.State == RoundState.Running && (_pauseMenu == null || !_pauseMenu.CoversScreen);
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible)
            {
                _noticeLeft = 0f;
                return;
            }

            for (var i = _hearts.Count; i < model.MaxLives; i++) AddHeart();
            for (var i = 0; i < _hearts.Count; i++)
            {
                // Baştan kazanılmamış canlar boş yuva olarak görünür.
                _hearts[i].gameObject.SetActive(i < model.MaxLives);
                _hearts[i].color = i < model.Lives ? HudStyle.Ruby : HeartLost;
            }

            _punch = Mathf.MoveTowards(_punch, 0f, 2.5f * Time.unscaledDeltaTime);
            _heartRow.localScale = Vector3.one * (1f + 0.3f * _punch);

            _target.text = model.Plan.IsBoss
                ? "Hedef: Boss'u devir"
                : $"Hedef: {Mathf.Min(model.Defeats, model.TargetDefeats)}/{model.TargetDefeats} düşman";
            var mission = _round.Career.CurrentMission;
            var progress = _round.Career.MissionProgress(model);
            _mission.text = progress >= mission.Target
                ? $"Görev tamam: {mission.Text}"
                : $"Görev: {mission.Text} ({progress}/{mission.Target})";

            _noticeLeft = Mathf.Max(0f, _noticeLeft - Time.unscaledDeltaTime);
            _notice.color = HudStyle.WithAlpha(_notice.color, Mathf.Clamp01(_noticeLeft * 2f));
            RefreshPerks(model);
        }

        private void RefreshPerks(RoundModel model)
        {
            if (_shownPerks == model.Perks && _shownPerkCount == model.Perks.Taken.Count) return;
            _shownPerks = model.Perks;
            _shownPerkCount = model.Perks.Taken.Count;

            var text = new StringBuilder();
            foreach (var perk in PerkCatalog.All)
            {
                var count = model.Perks.TakenCount(perk.Id);
                if (count == 0) continue;
                text.Append(perk.Name);
                if (count > 1) text.Append(" x").Append(count);
                text.Append('\n');
            }
            _perks.text = text.ToString();
        }

        private void Build()
        {
            _root = new GameObject("RunStatus Canvas", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _scaler = scaler;
            ApplyScale();
            UiPreferences.Changed += ApplyScale;

            var back = HudStyle.MakeImage(_root.transform, "Back", null, new Color(0.08f, 0.05f, 0.03f, 0.55f));
            HudStyle.Place(back.rectTransform, TopLeft, TopLeft, new Vector2(20f, -418f), new Vector2(530f, 178f));

            _heartRow = HudStyle.MakeRect(_root.transform, "Lives");
            HudStyle.Place(_heartRow, TopLeft, new Vector2(0f, 0.5f), new Vector2(34f, -452f), new Vector2(400f, HeartSize));

            _target = Line("Target", 40, HudStyle.Cream, -484f);
            _mission = Line("Mission", 28, HudStyle.Gold, -544f);
            _perks = Line("Perks", 26, HudStyle.Cream, -608f);

            _notice = HudStyle.MakeText(_root.transform, "Notice", 60, HudStyle.Ruby, TextAnchor.MiddleCenter);
            HudStyle.Place(_notice.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -530f), new Vector2(1200f, 80f));
            HudStyle.AddOutline(_notice, Outline, 2.5f);
            _root.SetActive(false);
        }

        private Text Line(string name, int size, Color color, float y)
        {
            var text = HudStyle.MakeText(_root.transform, name, size, color, TextAnchor.UpperLeft);
            HudStyle.Place(text.rectTransform, TopLeft, TopLeft, new Vector2(34f, y), new Vector2(580f, 54f));
            HudStyle.AddOutline(text, Outline, 2f);
            return text;
        }

        private void AddHeart()
        {
            var heart = HudStyle.MakeImage(_heartRow, $"Life_{_hearts.Count}", HudStyle.WitcherDiamond, HudStyle.Ruby);
            HudStyle.Place(heart.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(_hearts.Count * (HeartSize + 6f), 0f), new Vector2(HeartSize, HeartSize));
            _hearts.Add(heart);
        }
    }
}
