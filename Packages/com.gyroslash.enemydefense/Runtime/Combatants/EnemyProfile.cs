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

        /// <summary>Karşı saldırı süresi çarpanı; büyükse vuruş yavaş ve okunaklıdır.</summary>
        public float CounterWindowScale { get; private set; } = 1f;
        /// <summary>Karşı saldırılar arasındaki bekleme çarpanı; küçükse düşman daha saldırgandır.</summary>
        public float CounterCooldownScale { get; private set; } = 1f;
        public float FeintChance { get; private set; }
        public float ChainChance { get; private set; }
        /// <summary>Boşa çıkardığı savuruştan sonra hemen karşı saldırma ihtimali.</summary>
        public float RiposteChance { get; private set; }
        public float StunSeconds { get; private set; }

        /// <summary>Dengeli, okunaklı. Oyuncu temel kuralları bunda öğrenir.</summary>
        public static EnemyProfile Warrior { get; } = new EnemyProfile
        {
            Title = "Savaşçı",
            Mapping = DefenseMapping.NoLowDodge,
            LockdownWindowCount = 6,
            LockdownStreak = 4,
            GuardMax = 100f,
            GuardBreakSeconds = 2.0f,
            StunSeconds = 2.0f
        };

        /// <summary>Duvar gibi: kaçmaz, gardı kalın, vuruşu yavaş ama ağır. Gardını kırmak gerekir.</summary>
        public static EnemyProfile Gladiator { get; } = new EnemyProfile
        {
            Title = "Zırhlı Gladyatör",
            Mapping = DefenseMapping.GuardOnly,
            ReactionScale = 1.1f,
            PreparedReactionScale = 0.9f,
            PreparedRatioBonus = 0.08f,
            LockdownWindowCount = 5,
            LockdownStreak = 3,
            GuardMax = 150f,
            GuardBreakSeconds = 2.8f,
            CounterWindowScale = 1.15f,
            CounterCooldownScale = 1.15f,
            StunSeconds = 2.6f
        };

        /// <summary>Çevik ve hileci: hızlı savuruştan kaçar, yanıltır, art arda vurur. Gardı incedir.</summary>
        public static EnemyProfile Champion { get; } = new EnemyProfile
        {
            Title = "Arena Şampiyonu",
            Mapping = DefenseMapping.NoLowDodge,
            ReactionScale = 0.9f,
            PreparedReactionScale = 0.85f,
            PreparedRatioBonus = -0.05f,
            LockdownWindowCount = 5,
            LockdownStreak = 4,
            DodgeSpeedThreshold = 0.5f,
            GuardMax = 75f,
            GuardBreakSeconds = 1.7f,
            CounterWindowScale = 0.95f,
            CounterCooldownScale = 0.8f,
            FeintChance = 0.35f,
            ChainChance = 0.35f,
            RiposteChance = 0.5f,
            StunSeconds = 1.8f
        };

        /// <summary>Patron: kalın gard, aldatma, zincir ve riposte bir arada. Tek zayıflığı uzun açılan gardı.</summary>
        public static EnemyProfile Boss { get; } = new EnemyProfile
        {
            Title = "Arena Efendisi",
            Mapping = DefenseMapping.NoLowDodge,
            PreparedReactionScale = 0.9f,
            PreparedRatioBonus = 0.05f,
            LockdownWindowCount = 5,
            LockdownStreak = 3,
            DodgeSpeedThreshold = 0.6f,
            GuardMax = 170f,
            GuardBreakSeconds = 3.2f,
            CounterCooldownScale = 0.75f,
            FeintChance = 0.3f,
            ChainChance = 0.5f,
            RiposteChance = 0.5f,
            StunSeconds = 2.2f
        };

        /// <summary>Görünüm seviyesi (1-3) → tip.</summary>
        public static EnemyProfile ForTier(int tier)
        {
            return tier >= 3 ? Champion : tier == 2 ? Gladiator : Warrior;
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
