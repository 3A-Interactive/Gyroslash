using System;
using System.Collections.Generic;
using EnemyDefense.Combatants;
using Gyroslash.Story;

namespace Gyroslash.Round
{
    /// <summary>Bir dövüşün hedefi ve zorluğu. Hikâyede StoryPlan üretir.</summary>
    public readonly struct RoundPlan
    {
        public RoundPlan(int roundNumber, int targetDefeats, bool isBoss, int enemyHealth, float durationSeconds, float pressure,
            string title = null, string enemyName = null, IReadOnlyList<EnemyKind> enemies = null, float enemyDamageScale = 1f,
            IReadOnlyList<EnemyKind> phases = null)
        {
            RoundNumber = roundNumber;
            TargetDefeats = targetDefeats;
            IsBoss = isBoss;
            EnemyHealth = enemyHealth;
            DurationSeconds = durationSeconds;
            Pressure = pressure;
            Title = title;
            EnemyName = enemyName;
            Enemies = enemies;
            EnemyDamageScale = enemyDamageScale;
            Phases = phases;
        }

        public int RoundNumber { get; }
        /// <summary>Rauntu bitirmek için düşürülecek düşman sayısı.</summary>
        public int TargetDefeats { get; }
        public bool IsBoss { get; }
        /// <summary>Düşman başına can; tipin payı HealthOf'ta.</summary>
        public int EnemyHealth { get; }
        /// <summary>0 ise süre sınırı yok.</summary>
        public float DurationSeconds { get; }
        public bool HasTimeLimit => DurationSeconds > 0f;
        /// <summary>0 = koşunun başı, 1 = en zor hali. Düşmanın tepki süresi buna göre kısalır.</summary>
        public float Pressure { get; }
        /// <summary>Dövüşün adı; hikâye dışında null.</summary>
        public string Title { get; }
        /// <summary>Düşmanın adı; null ise tipinin adı kullanılır.</summary>
        public string EnemyName { get; }
        public IReadOnlyList<EnemyKind> Enemies { get; }
        public float EnemyDamageScale { get; }
        /// <summary>Patronun yaralandıkça geçtiği tarzlar; yoksa null ya da boş.</summary>
        public IReadOnlyList<EnemyKind> Phases { get; }

        /// <summary>Kaçıncı düşmanın hangi tip olduğu; plan söylemiyorsa null.</summary>
        public EnemyKind? EnemyAt(int index) =>
            Enemies == null || Enemies.Count == 0 ? (EnemyKind?)null : Enemies[Math.Max(0, Math.Min(index, Enemies.Count - 1))];

        public int HealthOf(int index)
        {
            var kind = EnemyAt(index);
            return kind.HasValue && !IsBoss ? (int)Math.Round(EnemyHealth * EnemyProfile.For((int)kind.Value).HealthScale) : EnemyHealth;
        }
    }
}
