namespace Gyroslash.UiLogic
{
    public enum FightLesson
    {
        Move,
        Strike,
        Block,
        Evade,
        Parry
    }

    /// <summary>
    /// Mekanikleri dövüşte tek tek öğretir: aynı anda tek ders, yapınca biter. İlk üçü ilk dövüşün konusu;
    /// kaçma ve savuşturma sonraki dövüşlere, her dövüşe en çok biri kalır. Kendiliğinden yapılan ders sorulmaz.
    /// </summary>
    public sealed class FightLessons
    {
        /// <summary>Oyuncu dersi bu sürede yapmazsa ipucu çekilir.</summary>
        public const float GiveUpSeconds = 20f;
        /// <summary>Joystick dersinde düşman en çok bu kadar bekler.</summary>
        public const float MoveHoldSeconds = 12f;
        public const float StrikeHoldSeconds = 8f;
        /// <summary>Yürümeyi öğrenmiş sayılmak için gereken yol, metre.</summary>
        public const float WalkMeters = 0.6f;

        private const int BasicsCount = 3;
        private const int LessonCount = 5;

        private int _skipped;
        private bool _taughtBasics;
        private bool _taughtAdvanced;
        private float _shown;
        private float _walked;

        public FightLessons(int learned) => Learned = learned;

        /// <summary>Öğrenilenler, ders başına bir bit; kaydedilir.</summary>
        public int Learned { get; private set; }

        public FightLesson? Current { get; private set; }

        /// <summary>Düşman saldırmasın, oyuncu denesin.</summary>
        public bool HoldsEnemy =>
            Current == FightLesson.Move && _shown < MoveHoldSeconds ||
            Current == FightLesson.Strike && _shown < StrikeHoldSeconds;

        public bool Knows(FightLesson lesson) => (Learned & Bit(lesson)) != 0;

        public void BeginFight()
        {
            _skipped = 0;
            _taughtBasics = false;
            _taughtAdvanced = false;
            Pick();
        }

        public void EndFight() => Current = null;

        public void Tick(float dt)
        {
            if (Current == null) return;
            _shown += dt;
            if (_shown < GiveUpSeconds) return;
            var lesson = Current.Value;
            _skipped |= Bit(lesson);
            // Temel dersler sonraki dövüşte yine sorulur, ötekiler ısrar etmez.
            if ((int)lesson >= BasicsCount) Learned |= Bit(lesson);
            Pick();
        }

        /// <returns>Yürüme dersi bununla bittiyse true.</returns>
        public bool Walk(float meters)
        {
            if (Knows(FightLesson.Move)) return false;
            _walked += meters;
            return _walked >= WalkMeters && Did(FightLesson.Move);
        }

        /// <returns>Ekrandaki ders bununla bittiyse true.</returns>
        public bool Did(FightLesson lesson)
        {
            Learned |= Bit(lesson);
            if (Current != lesson) return false;
            Pick();
            return true;
        }

        private void Pick()
        {
            Current = null;
            _shown = 0f;
            for (var i = 0; i < LessonCount; i++)
            {
                var lesson = (FightLesson)i;
                if (Knows(lesson) || (_skipped & Bit(lesson)) != 0) continue;
                if (i < BasicsCount) _taughtBasics = true;
                else if (_taughtBasics || _taughtAdvanced) return;
                else _taughtAdvanced = true;
                Current = lesson;
                return;
            }
        }

        private static int Bit(FightLesson lesson) => 1 << (int)lesson;
    }
}
