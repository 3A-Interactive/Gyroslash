using System;

namespace Gyroslash.Round
{
    /// <summary>Bir rauntun hedefi ve zorluğu. RunDirector üretir.</summary>
    public readonly struct RoundPlan
    {
        public RoundPlan(int roundNumber, int targetDefeats, bool isBoss, int enemyHealth, float durationSeconds, float pressure)
        {
            RoundNumber = roundNumber;
            TargetDefeats = targetDefeats;
            IsBoss = isBoss;
            EnemyHealth = enemyHealth;
            DurationSeconds = durationSeconds;
            Pressure = pressure;
        }

        public int RoundNumber { get; }
        /// <summary>Rauntu bitirmek için düşürülecek düşman sayısı.</summary>
        public int TargetDefeats { get; }
        public bool IsBoss { get; }
        public int EnemyHealth { get; }
        public float DurationSeconds { get; }
        /// <summary>0 = koşunun başı, 1 = en zor hali. Düşmanın tepki süresi buna göre kısalır.</summary>
        public float Pressure { get; }
    }

    /// <summary>Raunt numarasından hedef ve zorluk çıkarır. Tüm eğri burada, tek yerden ayarlanır.</summary>
    public static class RunDirector
    {
        public const int BossEvery = 3;
        private const float BossHealthMultiplier = 1.75f;
        private const float BossPressure = 0.15f;
        private const float PressurePerRound = 0.09f;
        /// <summary>Hedefler bu süreye göre yazıldı; ayardan süre değişirse hedef de ölçeklenir.</summary>
        private const float ReferenceSeconds = 60f;

        private static readonly string[] BossNames = { "Kasap Varro", "Demir Drusus", "Kızıl Nerva", "Cellat Brutus" };

        /// <summary>Boss rauntunun rakibi; sırayla döner.</summary>
        public static string BossName(int roundNumber) =>
            BossNames[(Math.Max(BossEvery, roundNumber) / BossEvery - 1) % BossNames.Length];

        public static bool IsBossRound(int roundNumber) => roundNumber > 0 && roundNumber % BossEvery == 0;

        public static RoundPlan PlanFor(int roundNumber, RoundSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var round = Math.Max(1, roundNumber);
            var boss = IsBossRound(round);

            var health = Math.Min(
                Math.Max(settings.enemyMaxHealth, settings.enemyMaxHealthCap),
                settings.enemyMaxHealth + (round - 1) * Math.Max(0, settings.enemyHealthStepPerRound));
            if (boss) health = (int)(health * BossHealthMultiplier);

            var target = 1;
            if (!boss)
            {
                var wanted = round <= 2 ? 2 : round <= 5 ? 3 : 4;
                target = Math.Max(1, (int)Math.Round(wanted * settings.durationSeconds / ReferenceSeconds, MidpointRounding.AwayFromZero));
            }

            var pressure = Math.Min(1f, (round - 1) * PressurePerRound + (boss ? BossPressure : 0f));
            return new RoundPlan(round, target, boss, health, settings.durationSeconds, pressure);
        }

        /// <summary>Zorluk değerini baskıya göre en zor haline yaklaştırır.</summary>
        public static int Scale(int easy, int hardest, float pressure)
        {
            var t = Math.Max(0f, Math.Min(1f, pressure));
            return (int)Math.Round(easy + (hardest - easy) * t);
        }
    }
}
