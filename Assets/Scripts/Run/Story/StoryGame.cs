using System;
using System.Collections.Generic;
using Gyroslash.Round;

namespace Gyroslash.Story
{
    /// <summary>Diske yazılan hikâye durumu.</summary>
    [Serializable]
    public sealed class StoryData
    {
        public int version = 1;
        public int chapter;
        public int fight;
        public int day = 1;
        public int gold = 30;
        public int health = 100;
        public int[] gear = new int[4];
        public int sparredDay;
        public int wrestledDay;
        public bool whetstone;
        public bool stew;
        public bool sparedMaster;
        public bool finished;
        /// <summary>Kaçıncı tur; 0 ilk oyun. Her turda düşmanlar güçlenir.</summary>
        public int cycle;
        public int deaths;
        public int fightsWon;
        public List<string> seenScenes = new List<string>();
        public List<QuestState> quests = new List<QuestState>();
        public List<string> doneQuests = new List<string>();
        public List<PerkId> perks = new List<PerkId>();
        /// <summary>Boss sonrası henüz seçilmemiş yetenek hakkı.</summary>
        public int pendingPerks;
    }

    [Serializable]
    public sealed class QuestState
    {
        public string id;
        public int progress;
    }

    public enum BuyResult
    {
        Ok,
        NotEnoughGold,
        /// <summary>En üst seviye ya da zaten var.</summary>
        AlreadyOwned,
        /// <summary>Bu bölümde henüz satılmıyor.</summary>
        Locked,
        /// <summary>Can zaten dolu.</summary>
        NotNeeded
    }

    /// <summary>Oyuncunun dövüşe girerken sahip olduğu değerler. Dövüş sistemi bunları okur.</summary>
    public readonly struct FighterStats
    {
        public FighterStats(int maxHealth, int startHealth, int promptTimePercent, int damage, int cutBonusDamage)
        {
            MaxHealth = maxHealth;
            StartHealth = startHealth;
            PromptTimePercent = promptTimePercent;
            Damage = damage;
            CutBonusDamage = cutBonusDamage;
        }

        public int MaxHealth { get; }
        /// <summary>Yaralar uyuyana kadar kalır; dövüş bu canla başlar.</summary>
        public int StartHealth { get; }
        /// <summary>Oklar ekranda yüzde kaç daha uzun kalır.</summary>
        public int PromptTimePercent { get; }
        public int Damage { get; }
        public int CutBonusDamage { get; }
    }

    /// <summary>Biten dövüşün dökümü.</summary>
    public struct FightReport
    {
        public bool Won;
        public int HealthLeft;
        public int DamageTaken;
        public int Defeats;
        public int Cuts;
        public int FinisherCuts;
        public int PerfectFinishes;
        public int GuardBreaks;
        public int PowerHits;
        public int BestCombo;
    }

    /// <summary>Dövüşün hikâyeye etkisi; sonuç ekranı bunu gösterir.</summary>
    public sealed class FightOutcome
    {
        public FightDefinition Fight;
        public bool Won;
        public int BaseGold;
        public int StyleGold;
        public int Gold => BaseGold + StyleGold;
        public bool ChapterCompleted;
        public bool StoryCompleted;
        /// <summary>Bu dövüşle hedefi dolan, handa teslim edilecek görevler.</summary>
        public List<QuestDefinition> ReadyQuests = new List<QuestDefinition>();
    }

    public enum Bed
    {
        /// <summary>Handa oda: tam iyileşir.</summary>
        Room,
        /// <summary>Ahır: bedava, yarı yarıya iyileşir.</summary>
        Stable
    }

    public enum DayEvent
    {
        None,
        /// <summary>Pazar kuruldu: dükkân %20 ucuz.</summary>
        MarketDay,
        /// <summary>Varro'nun adamları haraç aldı. Varro düşünce biter.</summary>
        TaxDay
    }

    public sealed class SleepResult
    {
        public int Day;
        public int Healed;
        public int Paid;
        public DayEvent Event;
        public int TaxPaid;
        /// <summary>Sabah gösterilecek tek cümle.</summary>
        public string Message;
    }

    public sealed class QuestView
    {
        public QuestDefinition Quest;
        public int Progress;
        public bool Accepted;
        public bool Ready => Accepted && Progress >= Quest.Target;
    }

    /// <summary>
    /// Hikâye modunun bütün kuralları: para, ekipman, görev, uyku, dövüş sırası. Unity sahnesini bilmez.
    /// Kasaba ekranları buradan okur ve buradaki metotları çağırır; her değişiklikte Changed gelir.
    /// </summary>
    public sealed class StoryGame
    {
        public const int MaxActiveQuests = 3;
        private const int MarketEvery = 4;
        private const int TaxEvery = 5;
        private const int MarketDiscountPercent = 20;

        public StoryGame(StoryData data)
        {
            Data = data ?? new StoryData();
        }

        public event Action Changed;

        public StoryData Data { get; }
        public int Gold => Data.gold;
        public int Day => Data.day;
        public int Health => Data.health;
        public int MaxHealth => GearValue(GearSlot.Armor) + PerkCatalog.VitalityMaxHealth * PerkCount(PerkId.Vitality);
        public bool IsFinished => Data.finished;

        /// <summary>0'dan başlar.</summary>
        public int ChapterIndex => Data.chapter;
        public Chapter Chapter => StoryContent.Chapters[Data.chapter];
        /// <summary>Toplanan mühür, 0-4.</summary>
        public int Seals => Math.Min(4, Data.chapter);

        /// <summary>Hikâyenin ne kadarı bitti, 0-1.</summary>
        public float Progress
        {
            get
            {
                if (Data.finished) return 1f;
                var done = Data.fight;
                var total = 0;
                for (var i = 0; i < StoryContent.Chapters.Count; i++)
                {
                    var fights = StoryContent.Chapters[i].Fights.Length;
                    total += fights;
                    if (i < Data.chapter) done += fights;
                }
                return (float)done / total;
            }
        }

        /// <summary>Kasaba tek tek açılır: ilk dövüşten önce yalnızca arena, han ve talim var. Ölen oyuncu demirciyi beklemez.</summary>
        public bool SmithOpen => Data.fightsWon >= 1 || Data.deaths > 0 || Data.chapter > 0 || Data.cycle > 0;
        public bool OracleOpen => Data.fightsWon >= 2 || Data.chapter > 0 || Data.cycle > 0;

        private void Notify() => Changed?.Invoke();

        // ---- Hikâye sahneleri

        /// <summary>Kasabaya dönünce gösterilecek sahne; yoksa null.</summary>
        public StoryScene PendingScene
        {
            get
            {
                if (Data.finished)
                    return Unseen(StoryContent.Chapters[Data.chapter].Closing) ??
                           Unseen(Data.sparedMaster ? StoryContent.SpareEnding : StoryContent.FinishEnding);
                return (Data.chapter > 0 ? Unseen(StoryContent.Chapters[Data.chapter - 1].Closing) : null) ?? Unseen(Chapter.Opening);
            }
        }

        private StoryScene Unseen(StoryScene scene) => Data.seenScenes.Contains(scene.Id) ? null : scene;

        /// <summary>Sahne bitti. Seçimli sahnede seçilen StoryChoice.Id verilir.</summary>
        public void CompleteScene(StoryScene scene, string choiceId = null)
        {
            if (scene == null || Data.seenScenes.Contains(scene.Id)) return;
            if (scene.Choices.Count > 0)
            {
                if (choiceId != StoryContent.SpareChoice && choiceId != StoryContent.FinishChoice)
                    throw new ArgumentException($"'{scene.Id}' sahnesi seçim bekliyor.", nameof(choiceId));
                Data.sparedMaster = choiceId == StoryContent.SpareChoice;
            }
            Data.seenScenes.Add(scene.Id);
            Notify();
        }

        /// <summary>Kasabalının bu bölümde söyledikleri; güne göre değişir.</summary>
        public string Talk(Npc npc)
        {
            var lines = npc == Npc.Innkeeper ? Chapter.InnkeeperTalk : npc == Npc.Smith ? Chapter.SmithTalk : Chapter.OracleTalk;
            return lines[Data.day % lines.Length];
        }

        // ---- Ekipman ve dükkân

        public int GearLevelOf(GearSlot slot) => Data.gear[(int)slot];
        public GearLevel Gear(GearSlot slot) => Shop.Levels(slot)[GearLevelOf(slot)];
        private int GearValue(GearSlot slot) => Gear(slot).Value;

        /// <summary>Sıradaki seviye; en üstteyse null.</summary>
        public GearLevel? NextGear(GearSlot slot)
        {
            var levels = Shop.Levels(slot);
            var next = GearLevelOf(slot) + 1;
            return next < levels.Count ? levels[next] : (GearLevel?)null;
        }

        public DayEvent TodayEvent => EventOn(Data.day);
        /// <summary>Bugünkü fiyat; pazar günü indirimlidir.</summary>
        public int PriceOf(int basePrice) =>
            TodayEvent == DayEvent.MarketDay ? basePrice * (100 - MarketDiscountPercent) / 100 : basePrice;

        public BuyResult CanUpgrade(GearSlot slot)
        {
            var next = NextGear(slot);
            if (next == null) return BuyResult.AlreadyOwned;
            if (GearLevelOf(slot) + 1 > Shop.MaxLevelIn(Data.chapter)) return BuyResult.Locked;
            return Data.gold >= PriceOf(next.Value.Price) ? BuyResult.Ok : BuyResult.NotEnoughGold;
        }

        public BuyResult Upgrade(GearSlot slot)
        {
            var result = CanUpgrade(slot);
            if (result != BuyResult.Ok) return result;
            var maxBefore = MaxHealth;
            Data.gold -= PriceOf(NextGear(slot).Value.Price);
            Data.gear[(int)slot]++;
            Data.health += MaxHealth - maxBefore;
            Notify();
            return BuyResult.Ok;
        }

        /// <summary>Örste iyi çekiç sallayana ödediğinin bir kısmı geri verilir.</summary>
        /// <returns>Geri verilen altın.</returns>
        public int UpgradeForged(GearSlot slot, int refundPercent)
        {
            if (CanUpgrade(slot) != BuyResult.Ok) return 0;
            var refund = PriceOf(NextGear(slot).Value.Price) * Math.Max(0, Math.Min(100, refundPercent)) / 100;
            Data.gold += refund;
            Upgrade(slot);
            return refund;
        }

        public BuyResult CanBuy(ItemId id)
        {
            if (id == ItemId.Herb && Data.health >= MaxHealth) return BuyResult.NotNeeded;
            if (id == ItemId.Whetstone && Data.whetstone || id == ItemId.Stew && Data.stew) return BuyResult.AlreadyOwned;
            return Data.gold >= PriceOf(Shop.Item(id).Price) ? BuyResult.Ok : BuyResult.NotEnoughGold;
        }

        public BuyResult Buy(ItemId id)
        {
            var result = CanBuy(id);
            if (result != BuyResult.Ok) return result;
            Data.gold -= PriceOf(Shop.Item(id).Price);
            switch (id)
            {
                case ItemId.Herb: Data.health = Math.Min(MaxHealth, Data.health + Shop.HerbHeal); break;
                case ItemId.Whetstone: Data.whetstone = true; break;
                case ItemId.Stew: Data.stew = true; break;
            }
            Notify();
            return BuyResult.Ok;
        }

        // ---- Han: uyku

        public int BedPrice(Bed bed) => bed == Bed.Stable ? 0 : 10 + 5 * Data.chapter;
        public bool CanSleep(Bed bed) => Data.gold >= BedPrice(bed);

        /// <summary>Gün geçer, yaralar iyileşir. StorySession uykudan sonra dönüş noktası kaydeder.</summary>
        public SleepResult Sleep(Bed bed)
        {
            if (!CanSleep(bed)) return null;
            var before = Data.health;
            var result = new SleepResult { Paid = BedPrice(bed) };
            Data.gold -= result.Paid;
            Data.health = bed == Bed.Room ? MaxHealth : Math.Min(MaxHealth, Math.Max(Data.health, 1) + MaxHealth / 2);
            Data.day++;
            result.Day = Data.day;
            result.Healed = Data.health - before;
            result.Event = TodayEvent;
            result.Message = bed == Bed.Room ? "Dinlenmiş uyandın." : "Saman battı ama uyudun.";
            if (result.Event == DayEvent.TaxDay)
            {
                result.TaxPaid = Data.gold / 10;
                Data.gold -= result.TaxPaid;
                result.Message = result.TaxPaid > 0
                    ? $"Varro'nun adamları gelmiş: {result.TaxPaid} altın haraç aldılar."
                    : "Varro'nun adamları gelmiş, alacak bir şey bulamamışlar.";
            }
            else if (result.Event == DayEvent.MarketDay)
            {
                result.Message = $"Bugün pazar kuruldu: dükkânda her şey %{MarketDiscountPercent} ucuz.";
            }
            Notify();
            return result;
        }

        private DayEvent EventOn(int day)
        {
            if (day % TaxEvery == 0 && Data.chapter == 0) return DayEvent.TaxDay;
            return day % MarketEvery == 0 ? DayEvent.MarketDay : DayEvent.None;
        }

        // ---- Han: bilek güreşi, günde bir kez

        public int WrestleStake => 10 + 5 * Data.chapter;
        public bool WrestledToday => Data.wrestledDay == Data.day;
        public bool CanWrestle => !WrestledToday && Data.gold >= WrestleStake;

        /// <returns>Kazanılan ya da kaybedilen altın.</returns>
        public int FinishWrestle(bool won)
        {
            if (!CanWrestle) return 0;
            var change = won ? WrestleStake : -WrestleStake;
            Data.wrestledDay = Data.day;
            Data.gold += change;
            Notify();
            return change;
        }

        // ---- Han: görevler

        /// <summary>Han panosu: alınmış olanlar ve alınabilecekler. Teslim edilenler bir daha çıkmaz.</summary>
        public List<QuestView> QuestBoard()
        {
            var board = new List<QuestView>();
            foreach (var quest in StoryContent.Quests)
            {
                if (quest.Chapter > Data.chapter || Data.doneQuests.Contains(quest.Id)) continue;
                var state = StateOf(quest.Id);
                board.Add(new QuestView { Quest = quest, Accepted = state != null, Progress = state != null ? state.progress : 0 });
            }
            return board;
        }

        private QuestState StateOf(string id) => Data.quests.Find(q => q.id == id);

        public bool CanAcceptQuest(string id)
        {
            var quest = StoryContent.Quest(id);
            return quest != null && quest.Chapter <= Data.chapter && Data.quests.Count < MaxActiveQuests &&
                   StateOf(id) == null && !Data.doneQuests.Contains(id);
        }

        public bool AcceptQuest(string id)
        {
            if (!CanAcceptQuest(id)) return false;
            Data.quests.Add(new QuestState { id = id });
            Notify();
            return true;
        }

        /// <summary>Biten görevi teslim eder. Verilen altını döndürür; hazır değilse 0.</summary>
        public int TurnInQuest(string id)
        {
            var state = StateOf(id);
            var quest = StoryContent.Quest(id);
            if (state == null || quest == null || state.progress < quest.Target) return 0;
            Data.quests.Remove(state);
            Data.doneQuests.Add(id);
            Data.gold += quest.Reward;
            Notify();
            return quest.Reward;
        }

        // ---- Dövüş

        /// <summary>Sıradaki hikâye dövüşü; hikâye bittiyse null.</summary>
        public FightDefinition StoryFight => Data.finished ? null : Chapter.Fights[Data.fight];
        /// <summary>Bugünkü meydan dövüşü; bugün yapıldıysa null.</summary>
        public FightDefinition SparringFight =>
            Data.finished || Data.sparredDay == Data.day ? null : StoryContent.Sparring(Data.chapter, Data.day);

        /// <summary>Ekipman ve yiyecekten gelen değerler. Yeteneklerin dövüş etkisini dövüş sistemi ekler.</summary>
        public FighterStats Fighter
        {
            get
            {
                var damage = GearValue(GearSlot.Sword);
                if (Data.whetstone) damage += damage * Shop.WhetstoneDamagePercent / 100;
                var promptTime = GearValue(GearSlot.Bracer) + (Data.stew ? Shop.StewPromptPercent : 0);
                return new FighterStats(MaxHealth, Math.Max(1, Data.health), promptTime, damage, GearValue(GearSlot.Charm));
            }
        }

        /// <summary>Düşmanın can ve hasar çarpanı: bölüm, tur ve Lucan'ın kaderi.</summary>
        public float EnemyScale(FightDefinition fight)
        {
            var scale = (1f + 0.3f * Data.chapter) * (1f + 0.35f * Data.cycle);
            // Affedilen Lucan son dövüşten önce Brutus'u yormuş olur.
            return fight.IsBoss && Data.chapter == 4 && Data.sparedMaster ? scale * 0.85f : scale;
        }

        /// <summary>Kazanılan dövüşü işler. Kaybedilen dövüşte StorySession.LoadCheckpoint kullanılır.</summary>
        public FightOutcome CompleteFight(FightDefinition fight, FightReport report)
        {
            var outcome = new FightOutcome { Fight = fight, Won = report.Won };
            Data.whetstone = false;
            Data.stew = false;
            if (!report.Won)
            {
                Notify();
                return outcome;
            }

            Data.health = Math.Max(1, Math.Min(MaxHealth, report.HealthLeft));
            Data.fightsWon++;
            AdvanceQuests(report, outcome);

            outcome.BaseGold = fight.Reward;
            outcome.StyleGold = Math.Min(8, report.Cuts) * 5 + report.FinisherCuts + (report.DamageTaken == 0 ? fight.Reward / 4 : 0);
            Data.gold += outcome.Gold;

            if (fight.IsSparring) Data.sparredDay = Data.day;
            else AdvanceStory(outcome);
            Notify();
            return outcome;
        }

        /// <summary>Ölünce hana taşınır: can yarının altında kalmaz.</summary>
        public void Recover()
        {
            Data.health = Math.Max(Data.health, MaxHealth / 2);
            Notify();
        }

        /// <summary>Dövüşten kaçınca: yaralar kalır, yenen içilen boşa gider.</summary>
        public void Flee(int healthLeft)
        {
            Data.health = Math.Max(1, Math.Min(MaxHealth, healthLeft));
            Data.whetstone = false;
            Data.stew = false;
            Notify();
        }

        private void AdvanceStory(FightOutcome outcome)
        {
            if (Data.fight + 1 < Chapter.Fights.Length)
            {
                Data.fight++;
                return;
            }
            outcome.ChapterCompleted = true;
            if (Data.chapter + 1 >= StoryContent.Chapters.Count)
            {
                Data.finished = true;
                outcome.StoryCompleted = true;
                return;
            }
            Data.chapter++;
            Data.fight = 0;
            Data.pendingPerks++;
        }

        private void AdvanceQuests(FightReport report, FightOutcome outcome)
        {
            foreach (var state in Data.quests)
            {
                var quest = StoryContent.Quest(state.id);
                if (quest == null || state.progress >= quest.Target) continue;
                state.progress = ProgressWith(quest, state.progress, report);
                if (state.progress >= quest.Target) outcome.ReadyQuests.Add(quest);
            }
        }

        /// <summary>Görev bu dövüşle nereye gelir? Dövüş göstergesi canlı ilerlemeyi bununla yazar.</summary>
        public static int ProgressWith(QuestDefinition quest, int progress, FightReport report)
        {
            var value = StatOf(quest.Stat, report);
            return Math.Min(quest.Target, quest.Stat == QuestStat.BestCombo ? Math.Max(progress, value) : progress + value);
        }

        private static int StatOf(QuestStat stat, FightReport report)
        {
            switch (stat)
            {
                case QuestStat.Defeats: return report.Defeats;
                case QuestStat.Cuts: return report.Cuts;
                case QuestStat.PerfectFinishes: return report.PerfectFinishes;
                case QuestStat.GuardBreaks: return report.GuardBreaks;
                case QuestStat.PowerHits: return report.PowerHits;
                case QuestStat.FlawlessWins: return report.Won && report.DamageTaken == 0 ? 1 : 0;
                default: return report.BestCombo;
            }
        }

        // ---- Yetenekler: her patrondan sonra bir tane

        public int PerkCount(PerkId id)
        {
            var count = 0;
            foreach (var perk in Data.perks)
                if (perk == id) count++;
            return count;
        }

        /// <summary>Patron sonrası üç yetenek seçeneği. nextIndex(n) 0 ile n-1 arası sayı verir.</summary>
        public List<PerkDefinition> OfferPerks(Func<int, int> nextIndex)
        {
            var owned = new RunPerks();
            foreach (var perk in Data.perks) owned.Add(perk);
            return PerkCatalog.Offer(owned, Data.cycle > 0 ? StoryContent.Chapters.Count : Data.chapter, 3, nextIndex);
        }

        /// <summary>Alınacak yetenek kalmadıysa hak boşa beklemesin.</summary>
        public void SkipPerk()
        {
            Data.pendingPerks = 0;
            Notify();
        }

        public void TakePerk(PerkId id)
        {
            if (Data.pendingPerks <= 0) return;
            var maxBefore = MaxHealth;
            Data.pendingPerks--;
            Data.perks.Add(id);
            Data.health += MaxHealth - maxBefore;
            Notify();
        }

        /// <summary>Hikâye bitince: ekipman ve yetenekler kalır, düşmanlar güçlenir.</summary>
        public StoryData NextCycle()
        {
            return new StoryData
            {
                cycle = Data.cycle + 1,
                gear = (int[])Data.gear.Clone(),
                perks = new List<PerkId>(Data.perks),
                gold = Data.gold,
                health = MaxHealth,
            };
        }
    }
}
