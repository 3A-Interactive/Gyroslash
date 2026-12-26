using UnityEngine;

namespace Gyroslash.UiLogic
{
    public enum TutorialStep
    {
        FreeSwing,
        CutRight,
        CutLeft,
        CutDown,
        Parry,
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
        // Oyundaki savuşturma ~34 dereceye kadar affeder; burada öğretirken biraz daha geniş.
        private const float ParryTolerance = 40f;
        private const float ParryAngle = 145f;
        // Başarıdan sonra kılıcı geri getirme hareketi yeni bir kesik sayılmasın.
        private const float SettleSeconds = 0.7f;
        private const float RetryPauseSeconds = 1.1f;

        private float _ignoreUntil;
        private float _now;
        private float _parryStartedAt;
        private int _parryMisses;

        public TutorialStep Step { get; private set; } = TutorialStep.FreeSwing;
        public int FreeSwings { get; private set; }

        /// <summary>Savuşturma oku şu an ekranda mı?</summary>
        public bool ParryOpen => Step == TutorialStep.Parry && _now >= _parryStartedAt;

        /// <summary>Savuşturma süresinin geçen kısmı, 0-1.</summary>
        public float ParryProgress => ParryOpen ? Mathf.Clamp01((_now - _parryStartedAt) / ParryWindow) : 0f;

        /// <summary>Kaçırdıkça süre uzar, kimse eğitimde takılıp kalmasın.</summary>
        public float ParryWindow => 2.4f + 1.2f * Mathf.Min(_parryMisses, 3);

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
                    case TutorialStep.Parry: return ParryAngle;
                    default: return null;
                }
            }
        }

        /// <returns>Savuşturma süresi bu adımda dolduysa true.</returns>
        public bool Tick(float dt)
        {
            _now += dt;
            if (!ParryOpen || ParryProgress < 1f) return false;
            _parryMisses++;
            _parryStartedAt = _now + RetryPauseSeconds;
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

            if (Step == TutorialStep.Parry && !ParryOpen) return TutorialFeedback.None;

            var tolerance = Step == TutorialStep.Parry ? ParryTolerance : DirectionTolerance;
            if (Mathf.Abs(Mathf.DeltaAngle(swingAngle, TargetAngle.Value)) > tolerance)
                return TutorialFeedback.WrongDirection;

            Advance();
            return TutorialFeedback.StepDone;
        }

        private void Advance()
        {
            Step++;
            _ignoreUntil = _now + SettleSeconds;
            if (Step == TutorialStep.Parry) _parryStartedAt = _now + 2.2f;
        }
    }
}
