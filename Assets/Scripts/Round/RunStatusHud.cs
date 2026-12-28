using System.Text;
using Gyroslash.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Dövüş göstergeleri: hedef, han görevi, yetenekler ve can/uzatma bildirimi. Can çubuğu PlayerVitalsHud'da.</summary>
    public sealed class RunStatusHud : MonoBehaviour
    {
        private const float NoticeSeconds = 1.8f;

        private static readonly Color Outline = new Color(0.16f, 0.06f, 0.05f, 0.9f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private RoundManager _round;
        private PauseMenu _pauseMenu;
        private GameFlow _flow;
        private GameObject _root;
        private CanvasScaler _scaler;
        private Text _target;
        private Text _mission;
        private Text _perks;
        private Text _notice;
        private float _noticeLeft;
        private RunPerks _shownPerks;
        private int _shownPerkCount = -1;

        private void Start()
        {
            _round = GetComponent<RoundManager>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            _flow = GameFlow.Ensure(gameObject);
            Build();
            _round.HealthChanged += OnHealthChanged;
            _round.OvertimeStarted += OnOvertime;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (_round == null) return;
            _round.HealthChanged -= OnHealthChanged;
            _round.OvertimeStarted -= OnOvertime;
        }

        private void OnHealthChanged(int health, int delta)
        {
            if (delta > 0) ShowNotice($"+{delta} can", HudStyle.Gold);
        }

        private void OnOvertime() =>
            ShowNotice($"Süre doldu! Can kaybettin, +{_round.settings.overtimeSeconds:0} sn uzatma", HudStyle.Ruby);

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

            _target.text = model.Plan.IsBoss
                ? $"Hedef: {_round.EnemyTitle}"
                : $"Hedef: {Mathf.Min(model.Defeats, model.TargetDefeats)}/{model.TargetDefeats} düşman";
            _mission.text = QuestLine();

            _noticeLeft = Mathf.Max(0f, _noticeLeft - Time.unscaledDeltaTime);
            _notice.color = HudStyle.WithAlpha(_notice.color, Mathf.Clamp01(_noticeLeft * 2f));
            RefreshPerks(model);
        }

        /// <summary>Handa alınmış ilk bitmemiş görev, bu dövüşteki ilerlemesiyle.</summary>
        private string QuestLine()
        {
            foreach (var state in StorySession.Current.Data.quests)
            {
                var quest = StoryContent.Quest(state.id);
                if (quest == null || state.progress >= quest.Target) continue;
                var progress = StoryGame.ProgressWith(quest, state.progress, _flow.Report);
                return progress >= quest.Target ? $"Görev tamam: {quest.Title}" : $"{quest.Title}: {progress}/{quest.Target}";
            }
            return string.Empty;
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
            HudStyle.Place(back.rectTransform, TopLeft, TopLeft, new Vector2(20f, -418f), new Vector2(530f, 124f));

            _target = Line("Target", 40, HudStyle.Cream, -430f);
            _mission = Line("Mission", 28, HudStyle.Gold, -490f);
            _perks = Line("Perks", 26, HudStyle.Cream, -554f);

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
    }
}
