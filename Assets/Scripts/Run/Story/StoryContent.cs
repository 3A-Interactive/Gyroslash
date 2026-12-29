using System;
using System.Collections.Generic;

namespace Gyroslash.Story
{
    /// <summary>Kasabada konuşulabilen kişiler.</summary>
    public enum Npc
    {
        /// <summary>Hancı Safiye: görev verir, dedikodu bilir.</summary>
        Innkeeper,
        /// <summary>Demirci Mira: ekipman satar.</summary>
        Smith,
        /// <summary>Falcı Zerka: sıradaki patronun huyunu söyler.</summary>
        Oracle
    }

    /// <summary>Dövüş tarzı. Sayılar EnemyProfile.For ve düşman modelleriyle aynı.</summary>
    public enum EnemyKind
    {
        Warrior = 1,
        Gladiator = 2,
        Spearman = 3,
        Dagger = 4,
        Hammer = 5
    }

    public readonly struct StoryLine
    {
        public StoryLine(string speaker, string text)
        {
            Speaker = speaker;
            Text = text;
        }

        /// <summary>Boşsa anlatıcı konuşur.</summary>
        public string Speaker { get; }
        public string Text { get; }
    }

    public sealed class StoryChoice
    {
        public StoryChoice(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }
        public string Label { get; }
    }

    /// <summary>Ekrana sırayla gelen konuşma. Sonunda seçim olabilir.</summary>
    public sealed class StoryScene
    {
        public StoryScene(string id, StoryLine[] lines, params StoryChoice[] choices)
        {
            Id = id;
            Lines = lines;
            Choices = choices;
        }

        public string Id { get; }
        public IReadOnlyList<StoryLine> Lines { get; }
        public IReadOnlyList<StoryChoice> Choices { get; }
    }

    /// <summary>Tek bir dövüş: kimlerle, hangi şartla, ne ödülle.</summary>
    public sealed class FightDefinition
    {
        public FightDefinition(string id, string title, string description, int reward, params EnemyKind[] enemies)
        {
            Id = id;
            Title = title;
            Description = description;
            Reward = reward;
            Enemies = enemies;
        }

        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public int Reward { get; }
        /// <summary>Sırayla çıkacak düşmanlar.</summary>
        public IReadOnlyList<EnemyKind> Enemies { get; }
        public bool IsBoss { get; internal set; }
        /// <summary>Patron yaralandıkça sırayla geçtiği tarzlar; boşsa hep aynı dövüşür.</summary>
        public IReadOnlyList<EnemyKind> Phases { get; internal set; } = Array.Empty<EnemyKind>();
        /// <summary>Saniye; 0 ise süre sınırı yok.</summary>
        public float TimeLimit { get; internal set; }
        /// <summary>Düşman adı; boşsa tipinin adı kullanılır.</summary>
        public string EnemyName { get; internal set; }
        /// <summary>Hikâyeyi ilerletmeyen, günde bir kez yapılan dövüş.</summary>
        public bool IsSparring { get; internal set; }
    }

    public sealed class Chapter
    {
        public string Title;
        /// <summary>Haritada ve menüde görünen tek cümlelik amaç.</summary>
        public string Goal;
        public FightDefinition[] Fights;
        public string[] InnkeeperTalk;
        public string[] SmithTalk;
        public string[] OracleTalk;
        /// <summary>Bölüm açılınca oynayan sahne.</summary>
        public StoryScene Opening;
        /// <summary>Patron düşünce oynayan sahne.</summary>
        public StoryScene Closing;
    }

    /// <summary>
    /// Taşova'nın hikâyesi. Arena Efendisi Brutus kasabayı haraca bağlamış. Ustan Lucan ona meydan okumuş,
    /// bir daha dönmemiş; sana kılıcı kalmış. Brutus'a ancak dört şampiyonunun mührünü toplayan meydan okuyabilir.
    /// Beş bölüm, on beş dövüş, iki son.
    /// </summary>
    public static class StoryContent
    {
        public const string TownName = "Taşova";
        public const string SpareChoice = "affet";
        public const string FinishChoice = "bitir";
        private const string Safiye = "Hancı Safiye";
        private const string Mira = "Demirci Mira";
        private const string Zerka = "Falcı Zerka";
        private const string Lucan = "Lucan";
        private const string Brutus = "Brutus";

        public static string NameOf(Npc npc) => npc == Npc.Innkeeper ? Safiye : npc == Npc.Smith ? Mira : Zerka;

        public static readonly IReadOnlyList<Chapter> Chapters = new[]
        {
            new Chapter
            {
                Title = "Haraç",
                Goal = "Haraççı Kasap Varro'yu devir, ilk mührü al",
                Fights = new[]
                {
                    new FightDefinition("1a", "Kapıdaki Adam", "Varro'nun bir adamı arenaya çıkanı deniyor.", 40, EnemyKind.Warrior) { EnemyName = "Kapıcı Tito" },
                    new FightDefinition("1b", "İki Tahsildar", "Haraç toplayan iki kişi. Arada dinlenmek yok.", 50, EnemyKind.Warrior, EnemyKind.Dagger),
                    new FightDefinition("1c", "Kasap Varro", "Satırı ağır, yersen inletir. Düşerse haraç günleri biter.", 120, EnemyKind.Hammer) { EnemyName = "Kasap Varro", IsBoss = true },
                },
                InnkeeperTalk = new[]
                {
                    "Ustanın odası duruyor. Kimseye vermedim.",
                    "Varro her beş günde bir gelir, kesenin onda birini alır. Paranı biriktirme, harca.",
                    "Yaralı yatma, iyi uyu. Dinç adam iki kere vurur.",
                },
                SmithTalk = new[]
                {
                    "Bu kılıcı ustana ben yaptım. Ağzı körelmiş ama gövdesi sağlam.",
                    "Pazar kurulduğu gün gel, daha ucuza çıkar.",
                },
                OracleTalk = new[]
                {
                    "Kasap satırını uzun tutar, sonra birden indirir. Ok çıkınca düşünme, kes.",
                    "Beş günde bir gelen uğursuzluk, bir dövüşle bitecek.",
                },
                Opening = Scene("1-acilis",
                    (null, "Taşova. Bir arena, bir han, bir de korku."),
                    (null, "Ustan Lucan, Arena Efendisi Brutus'a meydan okudu. O gece dönmedi. Sana kılıcı kaldı."),
                    (Safiye, "Demek geldin. Brutus herkesle dövüşmez. Önce dört şampiyonunu devirip mühürlerini alacaksın."),
                    (Safiye, "İlki Kasap Varro. Haracı o topluyor. Hazır olunca arenaya git, yorulunca bana gel.")),
                Closing = Scene("1-kapanis",
                    ("Kasap Varro", "Al mührü... Drusus seni örsünde döver."),
                    (null, "O akşam Taşova'da kimse haraç ödemedi."),
                    (null, "Birinci mühür senin.")),
            },
            new Chapter
            {
                Title = "Örs",
                Goal = "Demir Drusus'u devir, Mira'nın örsünü geri al",
                Fights = new[]
                {
                    new FightDefinition("2a", "Ocak Bekçisi", "Drusus'un ocağını bekleyen zırhlı bir gladyatör.", 60, EnemyKind.Gladiator) { EnemyName = "Ocakçı Gallus" },
                    new FightDefinition("2b", "Gün Batmadan", "Kapılar gün batınca kapanır. 90 saniyen var.", 80, EnemyKind.Spearman, EnemyKind.Dagger) { TimeLimit = 90f },
                    new FightDefinition("2c", "Demir Drusus", "Zırhı kalın. Gardını kırmadan işin zor.", 180, EnemyKind.Gladiator) { EnemyName = "Demir Drusus", IsBoss = true },
                },
                InnkeeperTalk = new[]
                {
                    "Haraç bitti ya, millet yine gülmeye başladı. Alışık değiliz.",
                    "Drusus eskiden Mira'nın babasının çırağıydı. Örsü çalıp Brutus'a gitti.",
                },
                SmithTalk = new[]
                {
                    "Örsümü getirirsen sana gerçek çelik döverim.",
                    "Drusus zırhına güvenir. Aynı yere vurma, gardını yor.",
                },
                OracleTalk = new[]
                {
                    "Demir çok, sabır az. Gardı kırılınca çocuk gibi açık kalır.",
                    "Örsün sesi geri geliyor. Sen de duyacaksın.",
                },
                Opening = Scene("2-acilis",
                    (Mira, "Varro'yu devirmişsin. İyi. Şimdi beni dinle."),
                    (Mira, "Demir Drusus babamın örsünü çaldı. Onsuz elimden bu kadarı geliyor."),
                    (Mira, "Örsü geri al, sana kimsede olmayan bir kılıç döveyim.")),
                Closing = Scene("2-kapanis",
                    ("Demir Drusus", "Çeliğin iyi... Mira'nın elinden belli."),
                    (null, "Örs geri döndü. Mira o gece ocağı hiç söndürmedi."),
                    (null, "İkinci mühür senin.")),
            },
            new Chapter
            {
                Title = "Fısıltı",
                Goal = "Kızıl Nerva'yı devir, ustana ne olduğunu öğren",
                Fights = new[]
                {
                    new FightDefinition("3a", "Gölgeler", "Nerva'nın iki çırağı. Az acıtırlar ama hiç durmazlar.", 90, EnemyKind.Dagger, EnemyKind.Dagger),
                    new FightDefinition("3b", "Üç Kapı", "Üç kapıdan üç düşman, ara yok.", 110, EnemyKind.Warrior, EnemyKind.Spearman, EnemyKind.Hammer),
                    new FightDefinition("3c", "Kızıl Nerva", "Bıçakları göz açtırmaz. Oklar peş peşe gelir, kolunu durdurma.", 240, EnemyKind.Dagger) { EnemyName = "Kızıl Nerva", IsBoss = true },
                },
                InnkeeperTalk = new[]
                {
                    "Nerva geceleri handa otururdu. Ustanın gittiği gece de buradaydı.",
                    "Maskeli bir adam var, Cellat diyorlar. Hiç konuşmuyormuş.",
                },
                SmithTalk = new[]
                {
                    "Örs yerinde. Bak bakalım, tezgâhta yeni ne var.",
                    "Nerva'nın bıçakları hafiftir. Biri acıtmaz, onu bitirir.",
                },
                OracleTalk = new[]
                {
                    "Kızıl olan bir nefeste beş kere vurur. İlkini kesip rahatlama.",
                    "Bir yüz görüyorum. Üstünde başka bir yüz var.",
                },
                Opening = Scene("3-acilis",
                    (Safiye, "Sana söylemediğim bir şey var. Ustanın kaybolduğu gece Nerva da arenadaydı."),
                    (Safiye, "Ne olduğunu bir o biliyor. Ama Nerva lafla konuşmaz, kılıçla konuşur.")),
                Closing = Scene("3-kapanis",
                    ("Kızıl Nerva", "Ustan mı? Ölmedi ki."),
                    ("Kızıl Nerva", "Brutus onu yendi, sonra yüzüne maske taktı. Sıradaki rakibin odur."),
                    (null, "Üçüncü mühür senin. Keşke olmasaydı.")),
            },
            new Chapter
            {
                Title = "Maske",
                Goal = "Maskeli Cellat'ın karşısına çık",
                Fights = new[]
                {
                    new FightDefinition("4a", "Brutus'un Muhafızları", "Cellat'a giden yolu tutuyorlar.", 120, EnemyKind.Gladiator, EnemyKind.Hammer),
                    new FightDefinition("4b", "Son Uyarı", "Üç usta dövüşçü. 150 saniyen var.", 150, EnemyKind.Spearman, EnemyKind.Gladiator, EnemyKind.Dagger) { TimeLimit = 150f },
                    new FightDefinition("4c", "Maskeli Cellat", "Mızrağını bekletir, seni erken savurtur. Sana da o öğretti.", 300, EnemyKind.Spearman) { EnemyName = "Maskeli Cellat", IsBoss = true },
                },
                InnkeeperTalk = new[]
                {
                    "Lucan yaşıyor mu? Odasını iyi ki vermemişim.",
                    "Maskeyi düşürürsen altında hâlâ o adam var mı, bilmiyorum.",
                },
                SmithTalk = new[]
                {
                    "Ustana karşı ustanın kılıcı. Bunu dövdüğümde böyle düşünmemiştim.",
                    "Zırhını eksik bırakma. Lucan boşa vurmaz.",
                },
                OracleTalk = new[]
                {
                    "Maskenin altındaki seni tanıyor. Hep aynı yönden vurma, ezberledi.",
                    "İki yol var, ikisi de sana ait. Fal burada susar.",
                },
                Opening = Scene("4-acilis",
                    (null, "Maskeli Cellat. Dördüncü şampiyon. Ustan."),
                    (Mira, "Onu durdurmak ille de öldürmek değildir. Sıra geldiğinde sen karar vereceksin.")),
                Closing = new StoryScene("4-kapanis",
                    Lines(
                        (null, "Maske kuma düştü. Altından Lucan çıktı."),
                        (Lucan, "Çırak... Sana öğretmediğim bir şey kalmamış."),
                        (Lucan, "Dördüncü mühür bende. Ya al ve beni bitir, ya da bırak yanında yürüyeyim.")),
                    new StoryChoice(SpareChoice, "Affet"),
                    new StoryChoice(FinishChoice, "Bitir")),
            },
            new Chapter
            {
                Title = "Arena Efendisi",
                Goal = "Dört mühür sende. Brutus'u devir",
                Fights = new[]
                {
                    new FightDefinition("5a", "Tribünün Sustuğu Gün", "Brutus son adamlarını peş peşe yolluyor.", 180, EnemyKind.Dagger, EnemyKind.Hammer, EnemyKind.Spearman),
                    new FightDefinition("5b", "Efendinin Kapısı", "Kapıda bir duvar, bir balyoz. Ötesi Brutus.", 200, EnemyKind.Gladiator, EnemyKind.Hammer),
                    new FightDefinition("5c", "Brutus", "Yaralandıkça başka türlü dövüşür. Son dövüş.", 500, EnemyKind.Warrior)
                    {
                        EnemyName = "Efendi Brutus", IsBoss = true, Phases = new[] { EnemyKind.Dagger, EnemyKind.Hammer }
                    },
                },
                InnkeeperTalk = new[]
                {
                    "Bugün hesabı ben ödüyorum. Yarın sen ödersin, tamam mı?",
                    "Bütün kasaba arenaya gelecek. İlk defa kendi isteğiyle.",
                },
                SmithTalk = new[]
                {
                    "Bundan iyisini dövemem. Gerisi senin kolunda.",
                    "Brutus yorulmaz sanırlar. Yorulur, gardını izle.",
                },
                OracleTalk = new[]
                {
                    "Brutus yaralandıkça başka biri olur. Önce hızlanır, sonra ağırlaşır.",
                    "Yarını göremiyorum. İyiye işaret, demek ki yazılmamış.",
                },
                Opening = Scene("5-acilis",
                    (Brutus, "Dört mühür, bir çırak. Lucan'dan uzağa geldin."),
                    (Brutus, "Yarın bütün Taşova izleyecek. Kaybedersen maske sende kalır.")),
                Closing = Scene("5-kapanis",
                    (Brutus, "Bu arena... sahipsiz kalmaz..."),
                    (null, "Brutus düştü. Bir an kimse ses çıkarmadı. Sonra bütün Taşova ayağa kalktı.")),
            },
        };

        public static readonly StoryScene SpareEnding = Scene("son-affet",
            (null, "Arenanın kapıları söküldü, demiri Mira'nın ocağına gitti."),
            (Lucan, "Bir okul açalım. Sopayla başlarlar, kimse maske takmaz."),
            (Safiye, "İki oda hazırladım. Yan yana."),
            (null, "Taşova'da artık herkes kılıç tutmayı biliyor. Kimse çekmek zorunda kalmıyor. SON"));

        public static readonly StoryScene FinishEnding = Scene("son-bitir",
            (null, "Brutus'un koltuğu boş kaldı. Herkes sana baktı."),
            (Safiye, "Lucan'ın odasını kapattım. İstersen anahtarı sende dursun."),
            (Mira, "Koltuğa oturma. Otururlarsa Brutus olurlar."),
            (null, "Ustanın kılıcını arenanın ortasına sapladın ve yürüyüp gittin. Kimse yerinden çekemedi. SON"));

        private static readonly QuestDefinition[] QuestList =
        {
            new QuestDefinition("q-savustur", 0, "Safiye'nin Bahsi", "Düşman saldırırken üç oku tuttur, bahsi kazanayım.", QuestStat.Cuts, 3, 50),
            new QuestDefinition("q-tahsil", 0, "Geri Ödeme", "Haraç toplayan üç adamı devir.", QuestStat.Defeats, 3, 45),
            new QuestDefinition("q-kombo", 0, "Gösteri", "Tribün coşsun: 6'lık kombo yap.", QuestStat.BestCombo, 6, 45),
            new QuestDefinition("q-gard", 1, "Zırh Kıran", "Düşman gardını iki kez kır.", QuestStat.GuardBreaks, 2, 70),
            new QuestDefinition("q-guclu", 1, "Mira'nın Denemesi", "Yeni çeliği dene: 8 güçlü kesik.", QuestStat.PowerHits, 8, 70),
            new QuestDefinition("q-temiz", 2, "Gölgeye Dokunma", "Bir dövüşü hiç yara almadan kazan.", QuestStat.FlawlessWins, 1, 110),
            new QuestDefinition("q-kusursuz", 2, "Son An", "İki düşmanı hiç ok kaçırmadan bitir.", QuestStat.PerfectFinishes, 2, 100),
            new QuestDefinition("q-muhafiz", 3, "Yolu Aç", "Brutus'un altı adamını devir.", QuestStat.Defeats, 6, 130),
            new QuestDefinition("q-ustalik", 3, "Ustanın Dersi", "Düşman saldırırken on oku tuttur.", QuestStat.Cuts, 10, 150),
            new QuestDefinition("q-son", 4, "Taşova'nın Şerefine", "12'lik kombo yap, bunu anlatacağız.", QuestStat.BestCombo, 12, 180),
        };

        public static IReadOnlyList<QuestDefinition> Quests => QuestList;

        public static QuestDefinition Quest(string id) => Array.Find(QuestList, q => q.Id == id);

        /// <summary>Günde bir kez para için yapılan dövüş. Bölümle birlikte zorlaşır.</summary>
        public static FightDefinition Sparring(int chapter, int day)
        {
            var kind = (EnemyKind)(1 + Math.Max(0, day) % 5);
            return new FightDefinition("antrenman", "Meydan Dövüşü", "Hikâyeye saymaz, cebe sayar. Günde bir kez.", 25 + 15 * chapter, kind)
            {
                IsSparring = true
            };
        }

        private static StoryScene Scene(string id, params (string speaker, string text)[] lines) => new StoryScene(id, Lines(lines));

        private static StoryLine[] Lines(params (string speaker, string text)[] lines) =>
            Array.ConvertAll(lines, l => new StoryLine(l.speaker ?? string.Empty, l.text));
    }

    public enum QuestStat
    {
        Defeats,
        Cuts,
        PerfectFinishes,
        GuardBreaks,
        PowerHits,
        FlawlessWins,
        /// <summary>Birikmez; tek dövüşteki en iyi değer sayılır.</summary>
        BestCombo
    }

    public sealed class QuestDefinition
    {
        public QuestDefinition(string id, int chapter, string title, string text, QuestStat stat, int target, int reward)
        {
            Id = id;
            Chapter = chapter;
            Title = title;
            Text = text;
            Stat = stat;
            Target = target;
            Reward = reward;
        }

        public string Id { get; }
        /// <summary>Hangi bölümden itibaren handa çıkar (0'dan başlar).</summary>
        public int Chapter { get; }
        public string Title { get; }
        public string Text { get; }
        public QuestStat Stat { get; }
        public int Target { get; }
        public int Reward { get; }
    }
}
