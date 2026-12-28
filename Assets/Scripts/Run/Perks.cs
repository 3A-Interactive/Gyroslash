using System;
using System.Collections.Generic;

namespace Gyroslash.Round
{
    public enum PerkId
    {
        SharpSteel,
        HeavyWrist,
        Riposte,
        Vitality,
        Hourglass,
        SteadyCombo,
        Showman,
        Hunter,
        BloodDebt,
        LastBreath,
        GloryPurse
    }

    public sealed class PerkDefinition
    {
        public PerkDefinition(PerkId id, string name, string description, int maxStacks, int unlockRank)
        {
            Id = id;
            Name = name;
            Description = description;
            MaxStacks = maxStacks;
            UnlockRank = unlockRank;
        }

        public PerkId Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>Bir koşuda en çok kaç kez alınabilir.</summary>
        public int MaxStacks { get; }
        /// <summary>Hangi rütbeden itibaren çıkar (0 = baştan açık).</summary>
        public int UnlockRank { get; }
    }

    public static class PerkCatalog
    {
        public const int GloryPursePoints = 1500;
        public const int VitalityMaxHealth = 25;
        public const int VitalityHeal = 40;
        public const float BloodDebtHealShare = 0.25f;
        public const float LastBreathShare = 0.25f;

        public static readonly IReadOnlyList<PerkDefinition> All = new[]
        {
            new PerkDefinition(PerkId.SharpSteel, "Keskin Çelik", "Her isabet +5 hasar", 4, 0),
            new PerkDefinition(PerkId.HeavyWrist, "Ağır Bilek", "Güçlü kesikler +10 hasar", 3, 0),
            new PerkDefinition(PerkId.Riposte, "Karşılık", "Savuşturma +25 hasar", 3, 0),
            new PerkDefinition(PerkId.Vitality, "Boğa Yüreği", "En fazla can +25, hemen 40 can kazan", 2, 0),
            new PerkDefinition(PerkId.Hourglass, "Kum Saati", "Her raunt +8 saniye", 3, 0),
            new PerkDefinition(PerkId.SteadyCombo, "Çelik Sinir", "Her rauntta ilk blok komboyu düşürmez", 1, 0),
            new PerkDefinition(PerkId.Showman, "Şovmen", "Kombo çarpanı sınırı +2", 2, 1),
            new PerkDefinition(PerkId.Hunter, "Avcı", "Düşen her düşman +4 saniye", 2, 1),
            new PerkDefinition(PerkId.BloodDebt, "Kan Borcu", "Her 3 düşmanda canın çeyreği dolar", 1, 2),
            new PerkDefinition(PerkId.LastBreath, "Son Nefes", "Canın bitince bir kez çeyrek canla ayağa kalk", 1, 3),
        };

        /// <summary>Seçenek kalmayınca boşluğu dolduran ödül.</summary>
        public static readonly PerkDefinition Filler =
            new PerkDefinition(PerkId.GloryPurse, "Altın Kesesi", "Hemen +1.500 puan", int.MaxValue, 0);

        public static PerkDefinition Get(PerkId id)
        {
            for (var i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return Filler;
        }

        /// <summary>Birbirinden farklı ödül seçenekleri. nextIndex(n) 0 ile n-1 arası sayı verir.</summary>
        public static List<PerkDefinition> Offer(RunPerks owned, int rank, int count, Func<int, int> nextIndex)
        {
            var pool = new List<PerkDefinition>();
            foreach (var perk in All)
                if (perk.UnlockRank <= rank && owned.TakenCount(perk.Id) < perk.MaxStacks)
                    pool.Add(perk);

            var offer = new List<PerkDefinition>(count);
            while (offer.Count < count && pool.Count > 0)
            {
                var i = nextIndex(pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            if (offer.Count < count) offer.Add(Filler);
            return offer;
        }
    }

    /// <summary>Seçilen yükseltmelerin toplam etkisi.</summary>
    public struct PerkModifiers
    {
        public int BonusDamage;
        public int PowerBonusDamage;
        public int ParryBonusDamage;
        public int ExtraComboMultiplier;
        public float ExtraSeconds;
        public float SecondsPerKill;
        public int HealEveryKills;
        public bool ForgiveFirstBlock;
    }

    /// <summary>Bir koşuda toplanan yükseltmeler.</summary>
    public sealed class RunPerks
    {
        private readonly Dictionary<PerkId, int> _taken = new Dictionary<PerkId, int>();
        private readonly HashSet<PerkId> _consumed = new HashSet<PerkId>();
        private readonly List<PerkId> _order = new List<PerkId>();

        /// <summary>Alınma sırasıyla, tekrarlar dahil.</summary>
        public IReadOnlyList<PerkId> Taken => _order;
        public PerkModifiers Modifiers { get; private set; }

        public int TakenCount(PerkId id) => _taken.TryGetValue(id, out var n) ? n : 0;

        public void Add(PerkId id)
        {
            _taken[id] = TakenCount(id) + 1;
            _order.Add(id);
            Modifiers = new PerkModifiers
            {
                BonusDamage = 5 * TakenCount(PerkId.SharpSteel),
                PowerBonusDamage = 10 * TakenCount(PerkId.HeavyWrist),
                ParryBonusDamage = 25 * TakenCount(PerkId.Riposte),
                ExtraComboMultiplier = 2 * TakenCount(PerkId.Showman),
                ExtraSeconds = 8f * TakenCount(PerkId.Hourglass),
                SecondsPerKill = 4f * TakenCount(PerkId.Hunter),
                HealEveryKills = TakenCount(PerkId.BloodDebt) > 0 ? 3 : 0,
                ForgiveFirstBlock = TakenCount(PerkId.SteadyCombo) > 0,
            };
        }

        /// <summary>Tek kullanımlık yükseltmeyi harcar.</summary>
        public bool TryConsume(PerkId id) => TakenCount(id) > 0 && _consumed.Add(id);
    }
}
