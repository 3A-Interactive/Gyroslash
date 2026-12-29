namespace Gyroslash.UiLogic
{
    /// <summary>Sayılar kayıttaki bitlerdir. Kaldırılan derslerin (yürüme, blok, kaçma, savuşturma) numaraları yeniden kullanılmaz.</summary>
    public enum FightLesson
    {
        Strike = 1,
        Cut = 5
    }

    /// <summary>Eğitimi geçen de iki temel hareketi dövüşte öğrenir: aynı anda tek ipucu, yapınca biter.</summary>
    public sealed class FightLessons
    {
        /// <summary>Oyuncu dersi bu sürede yapmazsa ipucu çekilir, sonraki dövüşte yine sorulur.</summary>
        public const float GiveUpSeconds = 20f;
        /// <summary>Vurma dersinde düşman en çok bu kadar bekler.</summary>
        public const float StrikeHoldSeconds = 8f;

        private static readonly FightLesson[] Order = { FightLesson.Strike, FightLesson.Cut };

        private int _skipped;
        private float _shown;

        public FightLessons(int learned) => Learned = learned;

        /// <summary>Öğrenilenler, ders başına bir bit; kaydedilir.</summary>
        public int Learned { get; private set; }

        public FightLesson? Current { get; private set; }

        /// <summary>Düşman saldırmasın, oyuncu denesin.</summary>
        public bool HoldsEnemy => Current == FightLesson.Strike && _shown < StrikeHoldSeconds;

        public bool Knows(FightLesson lesson) => (Learned & Bit(lesson)) != 0;

        public void BeginFight()
        {
            _skipped = 0;
            Pick();
        }

        public void EndFight() => Current = null;

        public void Tick(float dt)
        {
            if (Current == null) return;
            _shown += dt;
            if (_shown < GiveUpSeconds) return;
            _skipped |= Bit(Current.Value);
            Pick();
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
            foreach (var lesson in Order)
            {
                if (Knows(lesson) || (_skipped & Bit(lesson)) != 0) continue;
                Current = lesson;
                return;
            }
        }

        private static int Bit(FightLesson lesson) => 1 << (int)lesson;
    }
}
