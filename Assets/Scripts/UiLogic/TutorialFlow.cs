using UnityEngine;

namespace Gyroslash.UiLogic
{
    public enum TutorialStep
    {
        FreeSwing,
        CutRight,
        CutLeft,
        CutDown,
        CutDiagonal,
        /// <summary>Süreli tek ok: düşmanın saldırısı.</summary>
        Prompt,
        /// <summary>Peş peşe üç ok; kaçan ok yeniden gelir.</summary>
        Combo,
        /// <summary>Bitiriş: hızlı oklar, kaçırmanın cezası yok.</summary>
        Finisher,
        /// <summary>Son şans: biri kaçarsa baştan.</summary>
        LastStand,
        Done
    }

    public enum TutorialFeedback
    {
        None,
        Progress,
        StepDone,
        WrongDirection
    }

    /// <summary>
    /// Eğitimin kuralları: hangi adımdayız, bu savurma sayılır mı? Ekranı ve sesi bilmez.
    /// Açılar oyundakiyle aynı: 0 = sağa, saat yönünün tersine artar.
    /// </summary>
    public sealed class TutorialFlow
    {
        public const int FreeSwingsNeeded = 3;
        private const float DirectionTolerance = 45f;
        // Başarıdan sonra kılıcı geri getirme hareketi yeni bir kesik sayılmasın.
        private const float SettleSeconds = 0.7f;
        private const float RetryPauseSeconds = 1.1f;
        private const float ArrowGapSeconds = 0.35f;
        /// <summary>Adımın yazısı okunsun diye ilk ok bu kadar bekler.</summary>
        private const float ReadSeconds = 2.8f;

        private static readonly float[] PromptArrows = { 135f };
        private static readonly float[] ComboArrows = { 0f, 180f, 45f };
        private static readonly float[] FinisherArrows = { 225f, 45f, 180f, 0f, 135f };
        private static readonly float[] LastStandArrows = { 0f, 180f, 45f, 270f };

        private readonly float _extraSeconds;
        private float _ignoreUntil;
        private float _now;
        private float _opensAt;
        private int _index;
        private int _misses;

        /// <param name="extraSeconds">Her okun süresine eklenir; fareyle savurmak daha uzun sürer.</param>
        public TutorialFlow(float extraSeconds = 0f) => _extraSeconds = extraSeconds;

        public TutorialStep Step { get; private set; } = TutorialStep.FreeSwing;
        public int FreeSwings { get; private set; }

        private float[] Arrows
        {
            get
            {
                switch (Step)
                {
                    case TutorialStep.Prompt: return PromptArrows;
                    case TutorialStep.Combo: return ComboArrows;
                    case TutorialStep.Finisher: return FinisherArrows;
                    case TutorialStep.LastStand: return LastStandArrows;
                    default: return null;
                }
            }
        }

        /// <summary>Bu adımın okları süreli mi?</summary>
        public bool IsTimed => Arrows != null;
        /// <summary>Süreli ok şu an ekranda mı?</summary>
        public bool ArrowOpen => IsTimed && _now >= _opensAt;
        /// <summary>Okun geçen süresi, 0-1.</summary>
        public float ArrowProgress => ArrowOpen ? Mathf.Clamp01((_now - _opensAt) / ArrowWindow) : 0f;
        /// <summary>Kaçıncı ok, 1'den başlar.</summary>
        public int ArrowNumber => _index + 1;
        public int ArrowCount => IsTimed ? Arrows.Length : 0;

        /// <summary>Kaçırdıkça süre uzar, kimse eğitimde takılıp kalmasın.</summary>
        public float ArrowWindow
        {
            get
            {
                var window = Step == TutorialStep.Prompt ? 2.2f : Step == TutorialStep.Combo ? 1.7f : Step == TutorialStep.Finisher ? 1.2f : 1.1f;
                return window + _extraSeconds + 0.4f * Mathf.Min(_misses, 5);
            }
        }

        /// <summary>Bu adımda gösterilecek ok; yönsüz adımlarda null.</summary>
        public float? TargetAngle
        {
            get
            {
                switch (Step)
                {
                    case TutorialStep.CutRight: return 0f;
                    case TutorialStep.CutLeft: return 180f;
                    case TutorialStep.CutDown: return 270f;
                    case TutorialStep.CutDiagonal: return 135f;
                    default: return IsTimed ? Arrows[_index] : (float?)null;
                }
            }
        }

        /// <returns>Okun süresi bu adımda dolduysa true. Bitirişin son okuysa adım da ilerlemiştir.</returns>
        public bool Tick(float dt)
        {
            _now += dt;
            if (!ArrowOpen || ArrowProgress < 1f) return false;
            if (Step == TutorialStep.Finisher)
            {
                NextArrow();
                return true;
            }
            _misses++;
            if (Step == TutorialStep.LastStand) _index = 0;
            _opensAt = _now + RetryPauseSeconds;
            return true;
        }

        public TutorialFeedback OnSwing(float swingAngle)
        {
            if (Step == TutorialStep.Done || _now < _ignoreUntil) return TutorialFeedback.None;

            if (Step == TutorialStep.FreeSwing)
            {
                FreeSwings++;
                if (FreeSwings < FreeSwingsNeeded) return TutorialFeedback.Progress;
                Advance();
                return TutorialFeedback.StepDone;
            }

            if (IsTimed && !ArrowOpen) return TutorialFeedback.None;
            if (Mathf.Abs(Mathf.DeltaAngle(swingAngle, TargetAngle.Value)) > DirectionTolerance)
                return TutorialFeedback.WrongDirection;

            if (IsTimed) return NextArrow() ? TutorialFeedback.StepDone : TutorialFeedback.Progress;
            Advance();
            return TutorialFeedback.StepDone;
        }

        /// <returns>Adım bittiyse true.</returns>
        private bool NextArrow()
        {
            if (_index + 1 >= Arrows.Length)
            {
                Advance();
                return true;
            }
            _index++;
            _opensAt = _now + ArrowGapSeconds;
            return false;
        }

        private void Advance()
        {
            Step++;
            _index = 0;
            _misses = 0;
            _ignoreUntil = _now + SettleSeconds;
            _opensAt = _now + ReadSeconds;
        }
    }
}
