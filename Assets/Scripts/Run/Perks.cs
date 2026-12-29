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
        SteadyCombo,
        Showman,
        BloodDebt,
        LastBreath
    }

    public sealed class PerkDefinition
    {
        public PerkDefinition(PerkId id, string name, string description, int maxStacks, int unlockChapter)
        {
            Id = id;
            Name = name;
            Description = description;
            MaxStacks = maxStacks;
            UnlockChapter = unlockChapter;
        }

        public PerkId Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>En çok kaç kez alınabilir.</summary>
        public int MaxStacks { get; }
        /// <summary>Hangi bölümden itibaren çıkar (0'dan başlar).</summary>
        public int UnlockChapter { get; }
    }

    public static class PerkCatalog
    {
        public const int VitalityMaxHealth = 25;
        public const float BloodDebtHealShare = 0.25f;
        public const float LastBreathShare = 0.25f;

        public static readonly IReadOnlyList<PerkDefinition> All = new[]
        {
            new PerkDefinition(PerkId.SharpSteel, "Keskin Çelik", "Her isabet +5 hasar", 4, 0),
            new PerkDefinition(PerkId.HeavyWrist, "Ağır Bilek", "Güçlü kesikler +10 hasar", 3, 0),
            new PerkDefinition(PerkId.Riposte, "Karşılık", "Saldırıyı okla karşılayınca +25 hasar", 3, 0),
            new PerkDefinition(PerkId.Vitality, "Boğa Yüreği", "En fazla can +25", 2, 0),
            new PerkDefinition(PerkId.SteadyCombo, "Çelik Sinir", "Her dövüşte kalkana çarpan ilk vuruş komboyu düşürmez", 1, 0),
            new PerkDefinition(PerkId.Showman, "Şovmen", "Kombo çarpanı sınırı +2", 2, 1),
            new PerkDefinition(PerkId.BloodDebt, "Kan Borcu", "Her 3 düşmanda canın çeyreği dolar", 1, 2),
            new PerkDefinition(PerkId.LastBreath, "Son Nefes", "Her dövüşte bir kez, canın bitince son şansa kalmadan çeyrek canla kalk", 1, 3),
        };

        /// <summary>Birbirinden farklı yetenek seçenekleri; hepsi alındıysa boş. nextIndex(n) 0 ile n-1 arası sayı verir.</summary>
        public static List<PerkDefinition> Offer(RunPerks owned, int chapter, int count, Func<int, int> nextIndex)
        {
            var pool = new List<PerkDefinition>();
            foreach (var perk in All)
                if (perk.UnlockChapter <= chapter && owned.TakenCount(perk.Id) < perk.MaxStacks)
                    pool.Add(perk);

            var offer = new List<PerkDefinition>(count);
            while (offer.Count < count && pool.Count > 0)
            {
                var i = nextIndex(pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return offer;
        }
    }

    /// <summary>Seçilen yükseltmelerin toplam etkisi.</summary>
    public struct PerkModifiers
    {
        public int BonusDamage;
        public int PowerBonusDamage;
        public int CutBonusDamage;
        public int ExtraComboMultiplier;
        public int HealEveryKills;
        public bool ForgiveFirstBlock;
    }

    /// <summary>Oyuncunun dövüşe getirdiği yetenekler.</summary>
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
                CutBonusDamage = 25 * TakenCount(PerkId.Riposte),
                ExtraComboMultiplier = 2 * TakenCount(PerkId.Showman),
                HealEveryKills = TakenCount(PerkId.BloodDebt) > 0 ? 3 : 0,
                ForgiveFirstBlock = TakenCount(PerkId.SteadyCombo) > 0,
            };
        }

        /// <summary>Tek kullanımlık yükseltmeyi harcar.</summary>
        public bool TryConsume(PerkId id) => TakenCount(id) > 0 && _consumed.Add(id);
    }
}
