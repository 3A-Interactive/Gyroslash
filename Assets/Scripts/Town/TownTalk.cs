using System.Collections.Generic;
using Gyroslash.Story;

namespace Gyroslash.Town
{
    /// <summary>Handaki müşterilerin lafları ve kâhinin falı. Hikâyeyi ilerletmez, kasabaya can ve ipucu katar.</summary>
    public static class TownTalk
    {
        public static readonly string[] GuestNames = { "Yaşlı Asker", "Avcı", "Kukuletalı" };

        // [bölüm][kişi]
        private static readonly string[][] Rumors =
        {
            new[]
            {
                "Ben otuz dövüş gördüm evlat. Kazananlar hızlı olanlar değildi, gelen kılıcı görenlerdi.",
                "Geyik de adam da aynı: vuracağı yöne önce omzu döner. Omza bak.",
                "Sessiz konuş. Varro'nun kulağı bu handa da var.",
            },
            new[]
            {
                "Zırhlı adama hep aynı yerden vurma. Sağ, sol, yukarı... Üçüncüde gardı dağılır.",
                "Örs gittiğinden beri ok ucum bile kör. Mira'ya yardım et be.",
                "Drusus geceleri ocağın başında tek başına oturur. Örsle konuşur.",
            },
            new[]
            {
                "Vuruş gelirken donup kalma. O kılıcı karşıya savuracaksın.",
                "Tilki sağa bakar sola kaçar. Nerva da tilkidir.",
                "Ustan iyi adamdı. İyiydi dedim, öldü demedim.",
            },
            new[]
            {
                "Cellat'ı izledim. O ayak oyununu ben bu kasabada bir tek kişide gördüm.",
                "Maskeli geçerken köpekler havlamıyor. Tanıyorlar gibi.",
                "Maskeyi Brutus taktı, anahtarı da onda. Ama maske kırılır.",
            },
            new[]
            {
                "Yarın en önde oturacağım. Otuz birinci dövüşüm bu olsun.",
                "Kurt yaşlanınca sürüyü önden yollar. Brutus da öyle yapacak.",
                "Kukuletamı ilk defa indireceğim, sen kazanınca.",
            },
        };

        public static string Rumor(int chapter, int guest) => Rumors[chapter % Rumors.Length][guest % GuestNames.Length];

        public static string KindName(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Warrior: return "Savaşçı";
                case EnemyKind.Gladiator: return "Gladyatör";
                case EnemyKind.Spearman: return "Mızrakçı";
                case EnemyKind.Dagger: return "Hançerci";
                case EnemyKind.Hammer: return "Balyozcu";
                default: return "Patron";
            }
        }

        public static string Enemies(FightDefinition fight)
        {
            if (!string.IsNullOrEmpty(fight.EnemyName)) return fight.EnemyName;
            var names = new List<string>();
            foreach (var kind in fight.Enemies) names.Add(KindName(kind));
            return string.Join(", ", names);
        }

        /// <summary>Kâhinin sıradaki dövüş için gördüğü.</summary>
        public static string Fortune(FightDefinition fight)
        {
            if (fight == null) return "Kürede artık kan yok. İlk defa böyle görüyorum.";
            var time = fight.TimeLimit > 0f ? $" Kum saati dönüyor: {fight.TimeLimit:0} saniyen olacak." : string.Empty;
            if (fight.IsBoss) return $"Kürede tek bir gölge var: {fight.EnemyName}. Buraya yaralı gitme, eksik zırhla hiç gitme.{time}";
            var count = fight.Enemies.Count;
            return count == 1
                ? $"Bir gölge görüyorum: {Enemies(fight)}. Tek başına ama aç.{time}"
                : $"{count} gölge görüyorum, peş peşe: {Enemies(fight)}. Canını ilkinde harcama.{time}";
        }

        public static string TimeName(float hour)
        {
            if (hour < 5f || hour >= 21f) return "gece";
            if (hour < 11f) return "sabah";
            return hour < 17f ? "öğle" : "akşam";
        }
    }
}
