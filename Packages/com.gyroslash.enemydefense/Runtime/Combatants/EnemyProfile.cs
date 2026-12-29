using System;
using EnemyDefense.Decision;
using EnemyDefense.Domain;

namespace EnemyDefense.Combatants
{
    /// <summary>
    /// Bir düşman tipinin dövüş kişiliği: ne kadar hızlı tepki verdiği, neyi nasıl savunduğu, gardının
    /// ne kadar dayandığı ve nasıl karşı saldırdığı. Süreler zorluk ayarının çarpanıdır; zorluk seçimi korunur.
    /// </summary>
    public sealed class EnemyProfile
    {
        /// <summary>Hazırlıklı savunma oranı hiçbir tipte ve seviyede bunu aşmaz: düşman her şeyi bloklayamaz.</summary>
        public const float PreparedRatioCeiling = 0.85f;

        public string Title { get; private set; }
        public DefenseMapping Mapping { get; private set; }

        public float ReactionScale { get; private set; } = 1f;
        public float PreparedReactionScale { get; private set; } = 1f;
        public float PreparedRatioBonus { get; private set; }
        public int LockdownWindowCount { get; private set; }
        public int LockdownStreak { get; private set; }

        /// <summary>Bu hız ve üstündeki savuruştan kaçar (0 = kaçmaz). Hız, saldırının BAŞLADIĞI andaki hızdır.</summary>
        public float DodgeSpeedThreshold { get; private set; }

        public float GuardMax { get; private set; }
        public float GuardBreakSeconds { get; private set; }

        /// <summary>Tipin canı, dövüşün verdiği canın çarpanı.</summary>
        public float HealthScale { get; private set; } = 1f;

        /// <summary>İki saldırı arasındaki bekleme, saniye.</summary>
        public float AttackInterval { get; private set; }
        /// <summary>Silahını kaldırmasıyla okun çıkması arasındaki süre.</summary>
        public float LeadSeconds { get; private set; }
        /// <summary>Ok çıkmadan önce en çok bu kadar daha bekler; her seferinde değişir, ezberlenmez.</summary>
        public float MaxHoldSeconds { get; private set; }
        /// <summary>Okun ekranda kalma süresi: bitince vuruş iner.</summary>
        public float PromptSeconds { get; private set; }
        /// <summary>Zincirin sonraki oklarının süresi, ilk okun oranı.</summary>
        public float ComboPromptScale { get; private set; } = 0.9f;
        /// <summary>Zincirin iki vuruşu arasındaki boşluk.</summary>
        public float ComboPauseSeconds { get; private set; } = 0.25f;
        public int LightDamage { get; private set; }
        public int HeavyDamage { get; private set; }
        /// <summary>Tek vuruşun ağır olma ihtimali; 1 ise zincirdekiler de ağırdır.</summary>
        public float HeavyChance { get; private set; }
        /// <summary>Tek saldırıda art arda en az ve en çok kaç vuruş gelir.</summary>
        public int MinCombo { get; private set; } = 1;
        public int MaxCombo { get; private set; } = 1;
        /// <summary>Oyuncunun savuruşunu blokladıktan ya da boşa çıkardıktan sonra hemen karşı saldırma ihtimali.</summary>
        public float RiposteChance { get; private set; }

        /// <summary>Hiçbir zorlukta ok bundan kısa kalmaz: insan görüp savurabilsin.</summary>
        public const float MinPromptSeconds = 0.62f;

        /// <param name="pace">Zorluğun tempo çarpanı; küçüldükçe zorlaşır.</param>
        public float PromptFor(bool followUp, float pace) =>
            Math.Max(MinPromptSeconds, PromptSeconds * pace * (followUp ? ComboPromptScale : 1f));

        /// <param name="random01">[0, 1) aralığında; bekleyişin ne kadar uzayacağı.</param>
        public float LeadFor(float pace, float random01) => LeadSeconds * pace + MaxHoldSeconds * random01;

        /// <summary>Balta ve yuvarlak kalkan. Dengeli, okunaklı; oyuncu temel kuralları bunda öğrenir.</summary>
        public static EnemyProfile Warrior { get; } = new EnemyProfile
        {
            Title = "Savaşçı",
            Mapping = DefenseMapping.NoLowDodge,
            LockdownWindowCount = 6,
            LockdownStreak = 4,
            GuardMax = 100f,
            GuardBreakSeconds = 2.0f,
            AttackInterval = 1.9f,
            LeadSeconds = 0.25f,
            PromptSeconds = 1.25f,
            LightDamage = 12,
            HeavyDamage = 22,
            HeavyChance = 0.25f,
            RiposteChance = 0.25f
        };

        /// <summary>Kılıç ve büyük kalkan. Duvar gibi: kaçmaz, gardı çok kalın. Gardını kırmak gerekir.</summary>
        public static EnemyProfile Gladiator { get; } = new EnemyProfile
        {
            Title = "Zırhlı Gladyatör",
            Mapping = DefenseMapping.GuardOnly,
            ReactionScale = 1.1f,
            PreparedReactionScale = 0.9f,
            PreparedRatioBonus = 0.08f,
            LockdownWindowCount = 5,
            LockdownStreak = 3,
            HealthScale = 1.1f,
            GuardMax = 170f,
            GuardBreakSeconds = 2.8f,
            AttackInterval = 2.3f,
            LeadSeconds = 0.35f,
            PromptSeconds = 1.2f,
            LightDamage = 14,
            HeavyDamage = 26,
            HeavyChance = 0.4f,
            MaxCombo = 2,
            RiposteChance = 0.35f
        };

        /// <summary>Uzun mızrak, kalkansız. Vurmadan önce her seferinde başka süre bekler: ok ezbere kesilmez.</summary>
        public static EnemyProfile Spearman { get; } = new EnemyProfile
        {
            Title = "Mızrakçı",
            Mapping = DefenseMapping.NoLowDodge,
            ReactionScale = 0.95f,
            LockdownWindowCount = 5,
            LockdownStreak = 4,
            DodgeSpeedThreshold = 0.6f,
            HealthScale = 0.9f,
            GuardMax = 75f,
            GuardBreakSeconds = 1.8f,
            AttackInterval = 1.7f,
            LeadSeconds = 0.3f,
            MaxHoldSeconds = 1.2f,
            PromptSeconds = 1.0f,
            ComboPauseSeconds = 0.35f,
            LightDamage = 16,
            HeavyDamage = 24,
            MaxCombo = 2,
            RiposteChance = 0.4f
        };

        /// <summary>İki hançer, kalkansız. Az acıtır ama durmadan vurur: üç dört ok peş peşe, kısacık sürelerle.</summary>
        public static EnemyProfile Dagger { get; } = new EnemyProfile
        {
            Title = "Hançerci",
            Mapping = DefenseMapping.NoLowDodge,
            ReactionScale = 0.9f,
            PreparedReactionScale = 0.85f,
            PreparedRatioBonus = -0.05f,
            LockdownWindowCount = 5,
            LockdownStreak = 4,
            DodgeSpeedThreshold = 0.45f,
            HealthScale = 0.75f,
            GuardMax = 50f,
            GuardBreakSeconds = 1.6f,
            AttackInterval = 1.0f,
            LeadSeconds = 0.12f,
            PromptSeconds = 0.88f,
            ComboPromptScale = 0.88f,
            ComboPauseSeconds = 0.16f,
            LightDamage = 6,
            HeavyDamage = 10,
            MinCombo = 3,
            MaxCombo = 4,
            RiposteChance = 0.55f
        };

        /// <summary>İki elli balyoz, kalkansız. Uzun uzun kaldırır, ok geç ve kısa çıkar. Yerse inletir.</summary>
        public static EnemyProfile Hammer { get; } = new EnemyProfile
        {
            Title = "Balyozcu",
            Mapping = DefenseMapping.GuardOnly,
            ReactionScale = 1.25f,
            PreparedReactionScale = 1.1f,
            LockdownWindowCount = 6,
            LockdownStreak = 4,
            HealthScale = 1.3f,
            GuardMax = 110f,
            GuardBreakSeconds = 2.4f,
            AttackInterval = 2.4f,
            LeadSeconds = 1.1f,
            MaxHoldSeconds = 0.5f,
            PromptSeconds = 0.8f,
            LightDamage = 38,
            HeavyDamage = 38,
            HeavyChance = 1f,
            RiposteChance = 0.1f
        };

        // Sıra kasaba ve hikâyedeki EnemyKind ile aynı.
        private static readonly EnemyProfile[] Kinds = { Warrior, Gladiator, Spearman, Dagger, Hammer };

        private static readonly EnemyProfile[] Bosses =
        {
            Warrior.AsBoss(200f, 3.0f, 3, 5, b => { b.PromptSeconds = 1.05f; b.AttackInterval = 1.5f; }),
            Gladiator.AsBoss(240f, 3.4f, 3, 4, b => { b.PromptSeconds = 1.1f; b.LightDamage = 12; b.AttackInterval = 1.9f; }),
            Spearman.AsBoss(150f, 2.6f, 3, 5, b => { b.PromptSeconds = 0.95f; b.LightDamage = 13; b.AttackInterval = 1.4f; }),
            Dagger.AsBoss(110f, 2.4f, 4, 6, b => { b.PromptSeconds = 0.85f; b.LightDamage = 7; b.AttackInterval = 0.9f; }),
            Hammer.AsBoss(150f, 2.8f, 3, 3, b =>
            {
                b.LeadSeconds = 0.7f;
                b.PromptSeconds = 0.95f;
                b.ComboPauseSeconds = 0.4f;
                b.HeavyDamage = 24;
                b.AttackInterval = 1.9f;
            })
        };

        public static int KindCount => Kinds.Length;

        /// <param name="kind">1 savaşçı, 2 gladyatör, 3 mızrakçı, 4 hançerci, 5 balyozcu.</param>
        public static EnemyProfile For(int kind) => Kinds[IndexOf(kind)];

        /// <summary>Aynı tarzın patronu: gardı kalın, zinciri uzun.</summary>
        public static EnemyProfile BossOf(int kind) => Bosses[IndexOf(kind)];

        private static int IndexOf(int kind) => Math.Max(1, Math.Min(Kinds.Length, kind)) - 1;

        private EnemyProfile AsBoss(float guard, float breakSeconds, int minCombo, int maxCombo, Action<EnemyProfile> tune)
        {
            var boss = (EnemyProfile)MemberwiseClone();
            boss.HealthScale = 1f;
            boss.GuardMax = guard;
            boss.GuardBreakSeconds = breakSeconds;
            boss.MinCombo = minCombo;
            boss.MaxCombo = maxCombo;
            boss.LockdownStreak = 3;
            boss.PreparedRatioBonus += 0.05f;
            boss.RiposteChance = Math.Max(0.4f, boss.RiposteChance);
            tune(boss);
            return boss;
        }

        /// <summary>Kaçıncı düşman olduğuna göre tepki çarpanı: her düşmanda %3 hızlanır, en fazla %20.</summary>
        public static float WaveReactionScale(int wave)
        {
            return Math.Max(0.8f, 1f - 0.03f * Math.Max(0, wave));
        }

        /// <summary>Zorluk ayarının oranına tipin payını ekler; üst sınırı aşmaz.</summary>
        public float PreparedRatioFor(float baseRatio)
        {
            return Math.Max(0f, Math.Min(PreparedRatioCeiling, baseRatio + PreparedRatioBonus));
        }
    }
}
