using System;
using System.Text;
using Gyroslash.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Dövüş sonu, ölüm ve hikâye sonu ekranı. Hepsi aynı panel: başlık, birkaç satır, iki düğme.</summary>
    public sealed class FightResultScreen : MonoBehaviour
    {
        /// <summary>Son vuruşun tıklaması düğmeye basmasın.</summary>
        private const float ClickDelay = 0.6f;

        private GameFlow _flow;
        private GameObject _root;
        private CanvasGroup _group;
        private Text _title;
        private Text _headline;
        private Text _body;
        private MenuButton _primary;
        private Action _onPrimary;
        private float _shownFor;

        public static FightResultScreen Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<FightResultScreen>();
            return existing != null ? existing : host.AddComponent<FightResultScreen>();
        }

        private void Start()
        {
            _flow = GameFlow.Ensure(gameObject);
            HudStyle.EnsureEventSystem();
            Build();
            _root.SetActive(false);
            _flow.StateChanged += OnState;
        }

        private void OnDestroy()
        {
            if (_flow != null) _flow.StateChanged -= OnState;
        }

        private void Update()
        {
            if (!_root.activeSelf) return;
            _shownFor += Time.unscaledDeltaTime;
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 2.5f * Time.unscaledDeltaTime);
            _group.interactable = _shownFor >= ClickDelay;
            if (_group.interactable && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) _onPrimary();
        }

        private void OnState(FlowState state)
        {
            switch (state)
            {
                case FlowState.Result: ShowWin(_flow.LastOutcome); break;
                case FlowState.GameOver: ShowDeath(); break;
                case FlowState.Epilogue: ShowEpilogue(); break;
                default: _root.SetActive(false); break;
            }
        }

        private void ShowWin(FightOutcome outcome)
        {
            var story = StorySession.Current;
            var body = new StringBuilder();
            body.Append($"Ödül {outcome.BaseGold} altın");
            if (outcome.StyleGold > 0) body.Append($", gösteri payı {outcome.StyleGold} altın");
            var report = _flow.Report;
            body.Append($"\nTutan ok {report.Cuts + report.FinisherCuts}, en iyi kombo x{report.BestCombo}");
            body.Append($"\nCanın {story.Health}/{story.MaxHealth}. Yaralar uyuyunca geçer.");
            foreach (var quest in outcome.ReadyQuests)
                body.Append($"\n\"{quest.Title}\" görevi tamam, handa teslim et.");

            var title = outcome.StoryCompleted ? "Brutus düştü!" : outcome.ChapterCompleted ? $"{story.Seals}. mühür senin!" : "Kazandın!";
            Show(title, $"+{outcome.Gold} altın", body.ToString(), outcome.StoryCompleted ? "Devam" : "Kasabaya Dön", _flow.OpenTown);
        }

        private void ShowDeath()
        {
            var story = StorySession.Current;
            Show("Öldün", "Hikâye burada bitmez",
                $"Seni hana taşımışlar, {story.Day}. güne döndün.\nKesende {story.Gold} altın var, canın {story.Health}/{story.MaxHealth}.\n" +
                "Dövüşten önce handa uyu, demirciye de bir uğra.",
                "Handa Uyan", _flow.RetryFromCheckpoint);
        }

        private void ShowEpilogue()
        {
            var story = StorySession.Current;
            Show("SON", $"{StoryContent.TownName} artık özgür",
                $"{story.Day} gün, {story.Data.fightsWon} zafer, {story.Data.deaths} ölüm.\n" +
                "Yeni turda ekipmanın ve yeteneklerin sende kalır, düşmanlar güçlenir.",
                "Yeni Tur", _flow.StartNextCycle);
        }

        private void Show(string title, string headline, string body, string primary, Action onPrimary)
        {
            _title.text = title;
            _headline.text = headline;
            _body.text = body;
            _primary.SetLabel(primary);
            _onPrimary = onPrimary;
            _shownFor = 0f;
            _group.alpha = 0f;
            _group.interactable = false;
            _root.SetActive(true);
        }

        private void Build()
        {
            var canvas = UiKit.MakeCanvas(transform, "FightResult Canvas", 25, out _group);
            _root = canvas.gameObject;
            UiKit.Dim(canvas, 0.62f);
            var panel = UiKit.Panel(canvas, "Panel", UiKit.Center, new Vector2(0f, 60f), new Vector2(1020f, 520f)).rectTransform;
            _title = UiKit.Label(panel, "Title", string.Empty, 84, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -95f), new Vector2(900f, 110f));
            _headline = UiKit.Label(panel, "Headline", string.Empty, 48, HudStyle.Gold, UiKit.TopCenter, new Vector2(0f, -190f), new Vector2(900f, 64f));
            _body = UiKit.Label(panel, "Body", string.Empty, 34, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -350f), new Vector2(880f, 220f), TextAnchor.UpperCenter);
            _primary = UiKit.Button(canvas, "Primary", UiKit.Center, new Vector2(-168f, -275f), 320f, string.Empty, 36, () => _onPrimary());
            UiKit.Button(canvas, "Menu", UiKit.Center, new Vector2(168f, -275f), 320f, "Ana Menü", 36, _flow.ReturnToMenu);
        }
    }
}
