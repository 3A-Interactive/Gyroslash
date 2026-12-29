using System;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Phone;
using Gyroslash.UiLogic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public enum TutorialResult
    {
        Finished,
        Skipped,
        PhoneLost
    }

    /// <summary>
    /// Okutarak değil yaptırarak öğretir: arenada, raunt başlamadan, düşman dururken. Skor, can ve süre işlemez.
    /// Kurallar TutorialFlow'da; burası oku ve yazıları çizer, savurmaları AttackDetector'dan dinler.
    /// </summary>
    public sealed class TutorialScreen : MonoBehaviour
    {
        private const float DoneSeconds = 2.4f;
        private const float SuccessSeconds = 0.25f;
        private const float LostAfterMs = 2000f;
        private static readonly Vector2 ArrowRest = new Vector2(0f, -60f);

        private AttackDetector _detector;
        private PhoneReceiver _receiver;
        private TutorialFlow _flow;
        private RectTransform _canvas;
        private CanvasGroup _group;
        private Text _title;
        private Text _body;
        private Text _feedback;
        private RectTransform _arrow;
        private CanvasGroup _arrowGroup;
        private Image _arrowLine;
        private Image _arrowTip;
        private Image _timerTrack;
        private Image _timer;
        private readonly Image[] _dots = new Image[(int)TutorialStep.Done];
        private Action<TutorialResult> _done;
        private float _feedbackUntil;
        private float _successUntil;
        private float _successAngle;
        private float _doneAt;
        private bool _withPhone;

        public bool IsOpen => _flow != null;

        public static TutorialScreen Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<TutorialScreen>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<TutorialScreen>() : null;
        }

        /// <summary>Dövüş girdisi açık ve kamera arenadayken çağrılmalı.</summary>
        public void Open(Action<TutorialResult> done)
        {
            if (_canvas == null) Build();
            _done = done;
            _doneAt = 0f;
            _successUntil = 0f;
            _feedbackUntil = 0f;
            _withPhone = _receiver != null && _receiver.HasRealPhone;
            _flow = new TutorialFlow(_withPhone ? 0f : 0.6f);
            _group.alpha = 0f;
            _canvas.gameObject.SetActive(true);
            _detector.AttackEmitted += OnAttack;
            ShowStep();
        }

        private void Close(TutorialResult result)
        {
            Stop();
            var done = _done;
            _done = null;
            done?.Invoke(result);
        }

        private void Stop()
        {
            _flow = null;
            _detector.AttackEmitted -= OnAttack;
            _canvas.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (IsOpen) Stop();
        }

        private void Update()
        {
            if (!IsOpen) return;
            var dt = Time.unscaledDeltaTime;
            var now = Time.unscaledTime;
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 5f * dt);

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame)
            {
                Close(TutorialResult.Skipped);
                return;
            }
            if (_withPhone && _receiver.LastPacketAgeMs > LostAfterMs)
            {
                Close(TutorialResult.PhoneLost);
                return;
            }
            if (_flow.Step == TutorialStep.Done)
            {
                AnimateArrow(now, dt);
                if (now >= _doneAt) Close(TutorialResult.Finished);
                return;
            }

            var step = _flow.Step;
            if (_flow.Tick(dt))
            {
                Say(step == TutorialStep.Finisher ? "Kaçtı, sıradaki!" : step == TutorialStep.LastStand ? "Biri kaçtı, baştan!" : "Kaçırdın, bir daha geliyor", UiKit.Bad);
                ShowStep();
            }
            if (now >= _feedbackUntil) _feedback.text = string.Empty;
            AnimateArrow(now, dt);
        }

        private void OnAttack(AttackEvent e)
        {
            if (e.Phase != AttackPhase.Ended) return;
            var angle = _flow.TargetAngle;
            switch (_flow.OnSwing(e.SwingAngle))
            {
                case TutorialFeedback.Progress:
                    RoundAudio.PlayClick();
                    if (angle.HasValue) MarkSuccess(angle.Value);
                    ShowStep();
                    break;
                case TutorialFeedback.StepDone:
                    RoundAudio.PlayClick();
                    if (angle.HasValue) MarkSuccess(angle.Value);
                    ShowStep();
                    Say("Güzel!", UiKit.Good);
                    break;
                case TutorialFeedback.WrongDirection:
                    Say("Ters gitti, okun gösterdiği yöne kes", UiKit.Warn);
                    break;
            }
        }

        private void MarkSuccess(float angle)
        {
            _successAngle = angle;
            _successUntil = Time.unscaledTime + SuccessSeconds;
        }

        private void Say(string message, Color color)
        {
            _feedback.text = message;
            _feedback.color = color;
            _feedbackUntil = Time.unscaledTime + 1.6f;
        }

        private void ShowStep()
        {
            for (var i = 0; i < _dots.Length; i++)
                _dots[i].color = i < (int)_flow.Step ? UiKit.Good : i == (int)_flow.Step ? HudStyle.WitcherBrightGold : HudStyle.WithAlpha(HudStyle.WitcherMuted, 0.4f);

            switch (_flow.Step)
            {
                case TutorialStep.FreeSwing:
                    _title.text = _flow.FreeSwings == 0 ? "Kılıcını Savur!" : $"Savur! {_flow.FreeSwings} / {TutorialFlow.FreeSwingsNeeded}";
                    _body.text = _withPhone ? "Telefonu sıkı tut, kolunla geniş bir savurma yap." : "Sol tıkla: kılıç tıkladığın yere doğru savrulur.";
                    break;
                case TutorialStep.CutRight:
                    _title.text = "Sağa Kes";
                    _body.text = "Kılıç hangi yöne giderse oradan keser.";
                    break;
                case TutorialStep.CutLeft:
                    _title.text = "Şimdi Sola";
                    _body.text = "Hep aynı yönden vurursan düşman alışır ve bloklar.";
                    break;
                case TutorialStep.CutDown:
                    _title.text = "Yukarıdan Aşağı";
                    _body.text = "Durmadan sallarsan hepsi gardına çarpar. Vur, bekle, açığını kolla.";
                    break;
                case TutorialStep.CutDiagonal:
                    _title.text = "Çapraz: Sol Üste";
                    _body.text = "Çaprazlar da var. Sağ alttan başla, sol üste kes.";
                    break;
                case TutorialStep.Prompt:
                    _title.text = "Düşman Saldırıyor!";
                    _body.text = "Ok çıkınca o yöne savur. Tek hakkın var: geç kalırsan ya da yanlış yöne savurursan darbeyi yersin.";
                    break;
                case TutorialStep.Combo:
                    _title.text = $"Zincir  {_flow.ArrowNumber} / {_flow.ArrowCount}";
                    _body.text = "Bazıları peş peşe vurur. Hepsini kesersen uzun süre sersemler.";
                    break;
                case TutorialStep.Finisher:
                    _title.text = $"Bitir Onu!  {_flow.ArrowNumber} / {_flow.ArrowCount}";
                    _body.text = "Düşmanın canı bitince oklar hızlanır. Kaçırmanın cezası yok, kes geç.";
                    break;
                case TutorialStep.LastStand:
                    _title.text = $"Ölmeden Önce  {_flow.ArrowNumber} / {_flow.ArrowCount}";
                    _body.text = "Canın bitince son şansın: hepsini tuttur, ayağa kalk. Oyunda çok daha hızlı.";
                    break;
                case TutorialStep.Done:
                    _title.text = "Arenaya Hazırsın!";
                    _body.text = "Her düşman başka dövüşür: kimi hızlı vurur, kimi bir vurur pir vurur.";
                    _doneAt = Time.unscaledTime + DoneSeconds;
                    break;
            }
        }

        private void AnimateArrow(float now, float dt)
        {
            if (now < _successUntil)
            {
                var t = 1f - (_successUntil - now) / SuccessSeconds;
                _arrow.localRotation = Quaternion.Euler(0f, 0f, _successAngle);
                _arrow.localScale = new Vector3(1f + 0.35f * t, Mathf.Lerp(1.7f, 0.1f, t), 1f);
                _arrowGroup.alpha = 1f - t;
                _arrowLine.color = _arrowTip.color = UiKit.Good;
                return;
            }

            var timed = _flow.IsTimed;
            var angle = _flow.TargetAngle;
            var visible = angle.HasValue && (!timed || _flow.ArrowOpen);
            _arrowGroup.alpha = Mathf.MoveTowards(_arrowGroup.alpha, visible ? 1f : 0f, 7f * dt);
            _timerTrack.enabled = _timer.enabled = timed && visible;
            if (!visible) return;

            // Ok kesme yönünde akar, hareketi göstererek anlatır.
            var slide = Mathf.Repeat(now * 0.9f, 1f);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, angle.Value);
            _arrow.localScale = Vector3.one;
            _arrowTip.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-260f, 330f, slide), 0f);
            var urgent = timed && _flow.ArrowProgress > 0.65f;
            _arrowLine.color = urgent ? HudStyle.Ruby : HudStyle.Gold;
            _arrowTip.color = HudStyle.WithAlpha(HudStyle.Cream, Mathf.Clamp01(Mathf.Sin(slide * Mathf.PI) * 1.6f));
            _timer.fillAmount = 1f - _flow.ArrowProgress;
            _timer.color = urgent ? HudStyle.Ruby : HudStyle.Gold;
        }

        private void Build()
        {
            _detector = FindAnyObjectByType<AttackDetector>();
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _canvas = UiKit.MakeCanvas(transform, "Tutorial Canvas", 25, out _group);
            _group.blocksRaycasts = false;

            var panel = UiKit.Panel(_canvas, "Panel", UiKit.TopCenter, new Vector2(0f, -140f), new Vector2(1240f, 220f)).rectTransform;
            _title = UiKit.Label(panel, "Title", string.Empty, 80, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -66f), new Vector2(1180f, 96f));
            _body = UiKit.Label(panel, "Body", string.Empty, 40, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -146f), new Vector2(1180f, 60f));
            for (var i = 0; i < _dots.Length; i++)
            {
                _dots[i] = HudStyle.MakeImage(panel, $"Dot_{i}", HudStyle.WitcherDiamond, Color.white);
                HudStyle.Place(_dots[i].rectTransform, new Vector2(0.5f, 0f), UiKit.Center, new Vector2((i - (_dots.Length - 1) * 0.5f) * 44f, 24f), new Vector2(24f, 24f));
            }

            _arrow = HudStyle.MakeRect(_canvas, "Arrow");
            HudStyle.Place(_arrow, UiKit.Center, UiKit.Center, ArrowRest, new Vector2(760f, 90f));
            _arrowGroup = _arrow.gameObject.AddComponent<CanvasGroup>();
            _arrowGroup.alpha = 0f;
            _arrowLine = HudStyle.MakeImage(_arrow, "Line", HudStyle.SlashLine, HudStyle.Gold);
            HudStyle.Stretch(_arrowLine.rectTransform);
            _arrowTip = HudStyle.MakeImage(_arrow, "Tip", HudStyle.SlashArrow, HudStyle.Cream);
            HudStyle.Place(_arrowTip.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(120f, 120f));

            var bottom = new Vector2(0.5f, 0f);
            _timerTrack = HudStyle.MakeImage(_canvas, "TimerTrack", HudStyle.SliderTrack, Color.white);
            _timerTrack.type = Image.Type.Sliced;
            HudStyle.Place(_timerTrack.rectTransform, bottom, UiKit.Center, new Vector2(0f, 232f), new Vector2(620f, 30f));
            _timer = HudStyle.MakeImage(_timerTrack.rectTransform, "Fill", HudStyle.SliderFill, HudStyle.Gold);
            _timer.type = Image.Type.Filled;
            _timer.fillMethod = Image.FillMethod.Horizontal;
            HudStyle.Area(_timer.rectTransform, 0.01f, 0.16f, 0.99f, 0.84f);

            _feedback = UiKit.Label(_canvas, "Feedback", string.Empty, 54, UiKit.Good, bottom, new Vector2(0f, 160f), new Vector2(1400f, 74f));
            HudStyle.AddOutline(_feedback, UiKit.TextOutline, 3f);
            var skip = UiKit.Label(_canvas, "Skip", "Enter: eğitimi geç", 28, HudStyle.WitcherBone, bottom, new Vector2(0f, 50f), new Vector2(700f, 40f));
            HudStyle.AddOutline(skip, UiKit.TextOutline, 2f);
            _canvas.gameObject.SetActive(false);
        }
    }
}
