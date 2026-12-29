using System.Collections.Generic;
using System.Linq;
using Gyroslash.Round;
using Gyroslash.Story;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class StoryGameTests
    {
        private static readonly FightReport CleanWin = new FightReport { Won = true, HealthLeft = 100, Defeats = 1 };

        private static StoryGame NewGame(int gold = 0) => new StoryGame(new StoryData { gold = gold });

        [Test]
        public void Plan_CarriesFightAndPlayer_IntoCombat()
        {
            var game = NewGame(100);
            game.Upgrade(GearSlot.Sword);
            game.Data.health = 60;
            game.Data.chapter = 1;
            game.Data.fight = 1;
            var settings = new RoundSettings();
            var plan = StoryPlan.For(game, game.StoryFight, settings);
            Assert.AreEqual(2, plan.TargetDefeats);
            Assert.AreEqual(EnemyKind.Dagger, plan.EnemyAt(1));
            Assert.AreEqual(130, plan.EnemyHealth);

            var model = new RoundModel(settings, StoryPlan.StatsOf(game.Fighter));
            model.StartRun(plan, new[] { PerkId.SharpSteel });
            Assert.AreEqual(60, model.Player.Health);
            model.Resolve(EnemyDefense.Domain.CombatOutcome.Hit);
            Assert.AreEqual(plan.HealthOf(0) - 24 - 5, model.EnemyHealth);
            Assert.IsTrue(model.Tick(90f));
        }

        [Test]
        public void FightWithoutTimeLimit_NeverTimesOut()
        {
            var game = NewGame();
            var model = new RoundModel(new RoundSettings());
            model.StartRun(StoryPlan.For(game, game.StoryFight, new RoundSettings()));
            Assert.IsFalse(model.Tick(9999f));
        }

        [Test]
        public void Recover_LiftsHealthToHalf_ButNeverLowersIt()
        {
            var game = NewGame();
            game.Data.health = 5;
            game.Recover();
            Assert.AreEqual(50, game.Health);
            game.Data.health = 80;
            game.Recover();
            Assert.AreEqual(80, game.Health);
        }

        [Test]
        public void Progress_GoesFromZeroToOne()
        {
            var game = NewGame();
            Assert.AreEqual(0f, game.Progress);
            WinChapter(game);
            Assert.AreEqual(0.2f, game.Progress, 0.001f);
            while (!game.IsFinished) game.CompleteFight(game.StoryFight, CleanWin);
            Assert.AreEqual(1f, game.Progress);
        }

        [Test]
        public void Flee_KeepsWounds_AndFight()
        {
            var game = NewGame();
            var fight = game.StoryFight;
            game.Flee(35);
            Assert.AreEqual(35, game.Health);
            Assert.AreSame(fight, game.StoryFight);
        }

        private static void WinChapter(StoryGame game)
        {
            var chapter = game.ChapterIndex;
            while (!game.IsFinished && game.ChapterIndex == chapter) game.CompleteFight(game.StoryFight, CleanWin);
        }

        [Test]
        public void Story_IsFinite_AndEndsAfterEveryFight()
        {
            var game = NewGame();
            var total = StoryContent.Chapters.Sum(c => c.Fights.Length);
            for (var i = 1; i <= total; i++)
            {
                Assert.IsNotNull(game.StoryFight);
                Assert.AreEqual(i == total, game.CompleteFight(game.StoryFight, CleanWin).StoryCompleted);
            }
            Assert.IsTrue(game.IsFinished);
            Assert.IsNull(game.StoryFight);
            Assert.AreEqual(4, game.Seals);
        }

        [Test]
        public void EveryChapter_EndsWithItsOnlyBoss()
        {
            foreach (var chapter in StoryContent.Chapters)
            {
                Assert.IsTrue(chapter.Fights.Last().IsBoss, chapter.Title);
                Assert.AreEqual(1, chapter.Fights.Count(f => f.IsBoss), chapter.Title);
            }
        }

        [Test]
        public void Story_UsesEveryKind_AndEveryBossFightsDifferently()
        {
            var fights = StoryContent.Chapters.SelectMany(c => c.Fights).ToList();
            var kinds = System.Enum.GetValues(typeof(EnemyKind)).Cast<EnemyKind>();
            CollectionAssert.IsSubsetOf(kinds, fights.Where(f => !f.IsBoss).SelectMany(f => f.Enemies));
            CollectionAssert.AllItemsAreUnique(fights.Where(f => f.IsBoss).Select(f => f.Enemies[0]));
        }

        [Test]
        public void Ids_AreUnique()
        {
            CollectionAssert.AllItemsAreUnique(StoryContent.Quests.Select(q => q.Id));
            CollectionAssert.AllItemsAreUnique(StoryContent.Chapters.SelectMany(c => c.Fights).Select(f => f.Id));
            CollectionAssert.AllItemsAreUnique(StoryContent.Chapters.SelectMany(c => new[] { c.Opening.Id, c.Closing.Id }));
        }

        [Test]
        public void Scenes_PlayOnce_InOrder()
        {
            var game = NewGame();
            Assert.AreSame(StoryContent.Chapters[0].Opening, game.PendingScene);
            game.CompleteScene(game.PendingScene);
            Assert.IsNull(game.PendingScene);

            WinChapter(game);
            Assert.AreSame(StoryContent.Chapters[0].Closing, game.PendingScene);
            game.CompleteScene(game.PendingScene);
            Assert.AreSame(StoryContent.Chapters[1].Opening, game.PendingScene);
        }

        [TestCase(StoryContent.SpareChoice, true)]
        [TestCase(StoryContent.FinishChoice, false)]
        public void ChoiceAboutMaster_DecidesEnding(string choice, bool spared)
        {
            var game = NewGame();
            for (var i = 0; i < 4; i++) WinChapter(game);
            while (game.PendingScene != null)
                game.CompleteScene(game.PendingScene, game.PendingScene.Choices.Count > 0 ? choice : null);

            var boss = StoryContent.Chapters[4].Fights.Last();
            Assert.AreEqual(spared ? 2.2f * 0.85f : 2.2f, game.EnemyScale(boss), 0.001f);
            WinChapter(game);
            game.CompleteScene(game.PendingScene);
            Assert.AreSame(spared ? StoryContent.SpareEnding : StoryContent.FinishEnding, game.PendingScene);
            game.CompleteScene(game.PendingScene);
            Assert.IsNull(game.PendingScene);
        }

        [Test]
        public void ChoiceScene_RefusesToEndWithoutChoice()
        {
            Assert.Throws<System.ArgumentException>(() => NewGame().CompleteScene(StoryContent.Chapters[3].Closing));
        }

        [Test]
        public void Upgrade_NeedsGold_AndChapter()
        {
            var game = NewGame(59);
            Assert.AreEqual(BuyResult.NotEnoughGold, game.Upgrade(GearSlot.Sword));
            game.Data.gold = 1000;
            Assert.AreEqual(BuyResult.Ok, game.Upgrade(GearSlot.Sword));
            Assert.AreEqual(940, game.Gold);
            Assert.AreEqual(24, game.Fighter.Damage);
            Assert.AreEqual(BuyResult.Locked, game.Upgrade(GearSlot.Sword));

            game.Data.chapter = 4;
            while (game.NextGear(GearSlot.Sword) != null)
            {
                game.Data.gold = 1000;
                Assert.AreEqual(BuyResult.Ok, game.Upgrade(GearSlot.Sword));
            }
            Assert.AreEqual(BuyResult.AlreadyOwned, game.Upgrade(GearSlot.Sword));
        }

        [Test]
        public void Armor_RaisesHealth_ButDoesNotHealWounds()
        {
            var game = NewGame(100);
            game.Data.health = 40;
            game.Upgrade(GearSlot.Armor);
            Assert.AreEqual(125, game.MaxHealth);
            Assert.AreEqual(65, game.Health);
        }

        [Test]
        public void Items_LastOneFight()
        {
            var game = NewGame(100);
            Assert.AreEqual(BuyResult.NotNeeded, game.Buy(ItemId.Herb));
            Assert.AreEqual(BuyResult.Ok, game.Buy(ItemId.Whetstone));
            Assert.AreEqual(BuyResult.AlreadyOwned, game.Buy(ItemId.Whetstone));
            Assert.AreEqual(BuyResult.Ok, game.Buy(ItemId.Stew));
            Assert.AreEqual(24, game.Fighter.Damage);
            Assert.AreEqual(Shop.StewPromptPercent, game.Fighter.PromptTimePercent);
            game.CompleteFight(game.StoryFight, CleanWin);
            Assert.AreEqual(20, game.Fighter.Damage);
            Assert.AreEqual(0, game.Fighter.PromptTimePercent);
        }

        [Test]
        public void Wounds_StayUntilSleep()
        {
            var game = NewGame(100);
            game.CompleteFight(game.StoryFight, new FightReport { Won = true, HealthLeft = 30, DamageTaken = 70 });
            Assert.AreEqual(30, game.Fighter.StartHealth);
            var night = game.Sleep(Bed.Room);
            Assert.AreEqual(70, night.Healed);
            Assert.AreEqual(2, game.Day);
        }

        [Test]
        public void BrokePlayer_CanAlwaysRecover()
        {
            var game = NewGame(0);
            game.Data.health = 1;
            Assert.IsNull(game.Sleep(Bed.Room));
            Assert.AreEqual(50, game.Sleep(Bed.Stable).Healed);
            Assert.IsNotNull(game.SparringFight);
        }

        [Test]
        public void Tax_ComesOnFifthDay_UntilVarroFalls()
        {
            var game = NewGame(200);
            game.Data.day = 4;
            Assert.AreEqual(20, game.Sleep(Bed.Stable).TaxPaid);
            Assert.AreEqual(180, game.Gold);

            game.Data.day = 4;
            game.Data.chapter = 1;
            Assert.AreEqual(DayEvent.None, game.Sleep(Bed.Stable).Event);
        }

        [Test]
        public void MarketDay_IsCheaper()
        {
            var game = NewGame(50);
            game.Data.day = 4;
            Assert.AreEqual(48, game.PriceOf(60));
            Assert.AreEqual(BuyResult.Ok, game.Upgrade(GearSlot.Sword));
            Assert.AreEqual(2, game.Gold);
        }

        [Test]
        public void Quest_IsTaken_Filled_TurnedIn_AndNeverComesBack()
        {
            var game = NewGame();
            Assert.IsTrue(game.AcceptQuest("q-savustur"));
            Assert.IsFalse(game.AcceptQuest("q-savustur"));
            Assert.AreEqual(0, game.TurnInQuest("q-savustur"));

            var outcome = game.CompleteFight(game.StoryFight, new FightReport { Won = true, HealthLeft = 10, DamageTaken = 5, Cuts = 4 });
            Assert.AreEqual("q-savustur", outcome.ReadyQuests.Single().Id);
            var gold = game.Gold;
            Assert.AreEqual(50, game.TurnInQuest("q-savustur"));
            Assert.AreEqual(gold + 50, game.Gold);
            Assert.IsFalse(game.QuestBoard().Any(q => q.Quest.Id == "q-savustur"));
            Assert.IsFalse(game.AcceptQuest("q-savustur"));
        }

        [Test]
        public void Quests_OpenWithChapters()
        {
            Assert.IsFalse(NewGame().AcceptQuest("q-gard"));
        }

        [Test]
        public void ComboQuest_CountsBestNotSum()
        {
            var game = NewGame();
            game.AcceptQuest("q-kombo");
            for (var i = 0; i < 2; i++)
                game.CompleteFight(game.StoryFight, new FightReport { Won = true, HealthLeft = 50, BestCombo = 4 });
            Assert.AreEqual(4, game.QuestBoard().Single(q => q.Quest.Id == "q-kombo").Progress);
        }

        [Test]
        public void LostFight_GivesNothing()
        {
            var game = NewGame();
            var fight = game.StoryFight;
            var outcome = game.CompleteFight(fight, new FightReport { Won = false, Cuts = 9 });
            Assert.AreEqual(0, outcome.Gold);
            Assert.AreSame(fight, game.StoryFight);
        }

        [Test]
        public void Sparring_IsOncePerDay_AndDoesNotAdvanceStory()
        {
            var game = NewGame();
            var story = game.StoryFight;
            game.CompleteFight(game.SparringFight, CleanWin);
            Assert.IsNull(game.SparringFight);
            Assert.AreSame(story, game.StoryFight);
            game.Sleep(Bed.Stable);
            Assert.IsNotNull(game.SparringFight);
        }

        [Test]
        public void Boss_GivesOnePerk()
        {
            var game = NewGame();
            game.TakePerk(PerkId.Vitality);
            Assert.AreEqual(100, game.MaxHealth);
            WinChapter(game);
            game.TakePerk(PerkId.Vitality);
            game.TakePerk(PerkId.Vitality);
            Assert.AreEqual(125, game.MaxHealth);
        }

        [Test]
        public void NextCycle_KeepsGear_AndHardensEnemies()
        {
            var game = NewGame(100);
            game.Upgrade(GearSlot.Sword);
            var next = new StoryGame(game.NextCycle());
            Assert.AreEqual(24, next.Fighter.Damage);
            Assert.AreEqual(0, next.ChapterIndex);
            Assert.Greater(next.EnemyScale(next.StoryFight), 1f);
        }

        [Test]
        public void Save_RoundTrips_AndBrokenSaveStartsFresh()
        {
            var data = new StoryData { gold = 77, chapter = 2, perks = new List<PerkId> { PerkId.Riposte } };
            data.quests.Add(new QuestState { id = "q-temiz", progress = 1 });
            var loaded = StorySession.Parse(JsonUtility.ToJson(data));
            Assert.AreEqual(77, loaded.gold);
            Assert.AreEqual(PerkId.Riposte, loaded.perks.Single());
            Assert.AreEqual(1, loaded.quests.Single().progress);

            Assert.AreEqual(1, StorySession.Parse("").day);
            Assert.AreEqual(StoryContent.Chapters.Count - 1, StorySession.Parse("{\"chapter\":99,\"gear\":[9,0,0,0]}").chapter);
        }
    }
}
