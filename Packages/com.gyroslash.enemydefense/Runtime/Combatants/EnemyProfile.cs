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

        /// <summary>İki saldırı arasındaki bekleme, saniye.</summary>
        public float AttackInterval { get; private set; }
        /// <summary>Kolunu kaldırmasıyla vuruşun inmesi arasındaki süre: oyuncunun savunma payı.</summary>
        public float WindupSeconds { get; private set; }
        public int LightDamage { get; private set; }
        public int HeavyDamage { get; private set; }
        /// <summary>Vuruş bloklanırsa oyuncunun gardından götürdüğü.</summary>
        public float LightGuardCost { get; private set; }
        public float HeavyGuardCost { get; private set; }
        public float HeavyChance { get; private set; }
        public float FeintChance { get; private set; }
        public float ChainChance { get; private set; }
        /// <summary>Oyuncunun savuruşunu blokladıktan ya da boşa çıkardıktan sonra hemen karşı saldırma ihtimali.</summary>
        public float RiposteChance { get; private set; }

        /// <summary>Hiçbir zorlukta hazırlık bundan kısa olmaz: insan görüp tepki verebilsin.</summary>
        public const float MinWindupSeconds = 0.6f;
        public const float HeavyWindupScale = 1.3f;

        /// <summary>Zorluk çarpanıyla vuruşun hazırlık süresi. Ağır vuruş daha uzun gelir.</summary>
        public float WindupFor(bool heavy, float scale) =>
            Math.Max(MinWindupSeconds, WindupSeconds * scale * (heavy ? HeavyWindupScale : 1f));

        /// <summary>Dengeli, okunaklı. Oyuncu temel kuralları bunda öğrenir.</summary>
        public static EnemyProfile Warrior { get; } = new EnemyProfile
        {
            Title = "Savaşçı",
            Mapping = DefenseMapping.NoLowDodge,
            LockdownWindowCount = 6,
            LockdownStreak = 4,
            GuardMax = 100f,
            GuardBreakSeconds = 2.0f,
            AttackInterval = 2.2f,
            WindupSeconds = 0.95f,
            LightDamage = 12,
            HeavyDamage = 22,
            LightGuardCost = 22f,
            HeavyGuardCost = 45f,
            HeavyChance = 0.25f,
            RiposteChance = 0.25f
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
            AttackInterval = 2.6f,
            WindupSeconds = 1.15f,
            LightDamage = 14,
            HeavyDamage = 28,
            LightGuardCost = 28f,
            HeavyGuardCost = 60f,
            HeavyChance = 0.5f,
            RiposteChance = 0.35f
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
            AttackInterval = 1.7f,
            WindupSeconds = 0.78f,
            LightDamage = 11,
            HeavyDamage = 20,
            LightGuardCost = 20f,
            HeavyGuardCost = 40f,
            HeavyChance = 0.2f,
            FeintChance = 0.3f,
            ChainChance = 0.45f,
            RiposteChance = 0.5f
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
            AttackInterval = 1.7f,
            WindupSeconds = 0.8f,
            LightDamage = 15,
            HeavyDamage = 28,
            LightGuardCost = 26f,
            HeavyGuardCost = 55f,
            HeavyChance = 0.35f,
            FeintChance = 0.3f,
            ChainChance = 0.5f,
            RiposteChance = 0.5f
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
