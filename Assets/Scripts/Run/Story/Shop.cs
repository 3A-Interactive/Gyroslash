using System.Collections.Generic;

namespace Gyroslash.Story
{
    public enum GearSlot
    {
        Sword,
        Armor,
        Bracer,
        Charm
    }

    /// <summary>Bir ekipmanın bir seviyesi.</summary>
    public readonly struct GearLevel
    {
        public GearLevel(string name, int value, int price)
        {
            Name = name;
            Value = value;
            Price = price;
        }

        public string Name { get; }
        /// <summary>Kılıçta hasar, zırhta can, kollukta okların yüzde kaç uzun kaldığı, muskada ok hasarı.</summary>
        public int Value { get; }
        public int Price { get; }
    }

    public enum ItemId
    {
        /// <summary>Hemen can verir.</summary>
        Herb,
        /// <summary>Sıradaki dövüşte hasar artar.</summary>
        Whetstone,
        /// <summary>Sıradaki dövüşte oklar ekranda uzun kalır.</summary>
        Stew
    }

    public sealed class ItemDefinition
    {
        public ItemDefinition(ItemId id, string name, string description, int price)
        {
            Id = id;
            Name = name;
            Description = description;
            Price = price;
        }

        public ItemId Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int Price { get; }
    }

    public static class Shop
    {
        public const int HerbHeal = 50;
        public const int WhetstoneDamagePercent = 20;
        public const int StewPromptPercent = 15;

        private static readonly GearLevel[] Swords =
        {
            new GearLevel("Ustanın Kılıcı", 20, 0), new GearLevel("Bilenmiş Kılıç", 24, 60), new GearLevel("Çelik Kılıç", 29, 140),
            new GearLevel("Şam Çeliği", 35, 260), new GearLevel("Gökdemir", 42, 420),
        };

        private static readonly GearLevel[] Armors =
        {
            new GearLevel("Yamalı Yelek", 100, 0), new GearLevel("Deri Zırh", 125, 60), new GearLevel("Zincir Zırh", 155, 140),
            new GearLevel("Pullu Zırh", 190, 250), new GearLevel("Şampiyon Zırhı", 230, 400),
        };

        private static readonly GearLevel[] Bracers =
        {
            new GearLevel("Bez Sargı", 0, 0), new GearLevel("Deri Kolluk", 6, 50), new GearLevel("Demir Kolluk", 12, 120),
            new GearLevel("Çelik Kolluk", 18, 220), new GearLevel("Ejder Kolluk", 25, 350),
        };

        private static readonly GearLevel[] Charms =
        {
            new GearLevel("Muska yok", 0, 0), new GearLevel("Boncuk Muska", 10, 40), new GearLevel("Gümüş Muska", 20, 100),
            new GearLevel("Kan Taşı", 35, 200), new GearLevel("Lucan'ın Yüzüğü", 50, 320),
        };

        public static readonly IReadOnlyList<GearSlot> Slots = new[] { GearSlot.Sword, GearSlot.Armor, GearSlot.Bracer, GearSlot.Charm };

        public static readonly IReadOnlyList<ItemDefinition> Items = new[]
        {
            new ItemDefinition(ItemId.Herb, "Şifalı Ot", $"Hemen {HerbHeal} can verir", 20),
            new ItemDefinition(ItemId.Whetstone, "Bileme Taşı", $"Sıradaki dövüşte hasar +%{WhetstoneDamagePercent}", 25),
            new ItemDefinition(ItemId.Stew, "Safiye'nin Yahnisi", $"Sıradaki dövüşte ok süresi +%{StewPromptPercent}", 25),
        };

        public static IReadOnlyList<GearLevel> Levels(GearSlot slot)
        {
            switch (slot)
            {
                case GearSlot.Sword: return Swords;
                case GearSlot.Armor: return Armors;
                case GearSlot.Bracer: return Bracers;
                default: return Charms;
            }
        }

        public static string SlotName(GearSlot slot)
        {
            switch (slot)
            {
                case GearSlot.Sword: return "Kılıç";
                case GearSlot.Armor: return "Zırh";
                case GearSlot.Bracer: return "Kolluk";
                default: return "Muska";
            }
        }

        public static string ValueLabel(GearSlot slot)
        {
            switch (slot)
            {
                case GearSlot.Sword: return "hasar";
                case GearSlot.Armor: return "can";
                case GearSlot.Bracer: return "ok süresi bonusu";
                default: return "ok hasarı";
            }
        }

        /// <summary>Bu bölümde alınabilecek en yüksek seviye. İyi çelik, örs geri gelince (2. bölüm sonu) çıkar.</summary>
        public static int MaxLevelIn(int chapter) => chapter >= 3 ? 4 : chapter >= 2 ? 3 : chapter + 1;

        public static ItemDefinition Item(ItemId id)
        {
            foreach (var item in Items)
                if (item.Id == id) return item;
            return null;
        }
    }
}
