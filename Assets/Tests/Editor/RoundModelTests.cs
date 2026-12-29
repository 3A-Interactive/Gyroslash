using System.Linq;
using EnemyDefense.Domain;
using Gyroslash.Round;
using Gyroslash.Story;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class RoundModelTests
    {
        private RoundSettings _settings;
        private RoundModel _run;

        [SetUp]
        public void SetUp()
        {
            _settings = new RoundSettings();
            _run = new RoundModel(_settings);
            _run.StartRun(PlanOf(2));
        }

        private static RoundPlan PlanOf(int enemies) => new RoundPlan(1, enemies, false, 100, 60f, 0f);

        private static readonly EnemyStrike Jab = new EnemyStrike(40);

        private StrikeReport Struck()
        {
            _run.TryTakeStrike(Jab, out var report);
            return report;
        }

        private void KillEnemy()
        {
            DownEnemy();
            _run.FinishEnemy(false);
        }

        private void DownEnemy()
        {
            while (!_run.Resolve(CombatOutcome.Hit)) { }
        }

        private void ReachTarget()
        {
            while (!_run.TargetReached)
            {
                KillEnemy();
                _run.Respawn();
            }
        }

        [Test]
        public void Clear_AfterTarget_WinsFight()
        {
            ReachTarget();
            _run.Clear();
            Assert.AreEqual(RoundOutcome.Cleared, _run.Outcome);
            Assert.AreEqual(2, _run.Defeats);
        }

        [Test]
        public void Clear_BeforeTarget_DoesNothing()
        {
            KillEnemy();
            _run.Clear();
            Assert.AreEqual(RoundState.Running, _run.State);
        }

        [Test]
        public void TimeUp_CostsHealth_AndGivesOvertime()
        {
            Assert.IsTrue(_run.Tick(100f));
            Assert.IsFalse(_run.TimeUp());
            Assert.AreEqual(75, _run.Player.Health);
            Assert.AreEqual(_settings.overtimeSeconds, _run.TimeRemaining);
            Assert.IsFalse(_run.Tick(1f));
        }

        [Test]
        public void LosingAllHealth_StartsLastStand_AndFailingItEndsRun()
        {
            Assert.IsFalse(Struck().Downed);
            Assert.IsFalse(Struck().Downed);
            Assert.IsTrue(Struck().Downed);
            Assert.IsTrue(_run.InLastStand);
            Assert.AreEqual(RoundState.Running, _run.State);
            Assert.IsFalse(_run.TryTakeStrike(Jab, out _), "Son şans sürerken vurulmaz.");
            Assert.IsFalse(_run.Tick(999f), "Son şans sürerken süre durur.");
            _run.ResolveLastStand(false);
            Assert.AreEqual(RoundOutcome.Defeated, _run.Outcome);
            Assert.AreEqual(RoundState.Finished, _run.State);
        }

        [Test]
        public void SurvivedLastStand_BringsPlayerBack()
        {
            for (var i = 0; i < 3; i++) Struck();
            _run.ResolveLastStand(true);
            Assert.AreEqual(40, _run.Player.Health);
            Assert.AreEqual(1, _run.Revives);
            Assert.AreEqual(RoundState.Running, _run.State);
            Assert.IsFalse(_run.InLastStand);
        }

        [Test]
        public void DownedEnemy_FallsOnlyAfterFinisher()
        {
            Struck();
            DownEnemy();
            Assert.IsTrue(_run.EnemyDowned);
            Assert.AreEqual(0, _run.Defeats);
            Assert.IsFalse(_run.TryTakeStrike(Jab, out _));
            Assert.Greater(_run.ApplyFinisherCut(), 0);
            _run.FinishEnemy(true);
            Assert.AreEqual(1, _run.Defeats);
            Assert.AreEqual(1, _run.PerfectFinishes);
            Assert.AreEqual(70, _run.Player.Health, "Kusursuz bitiriş can verir.");
        }

        [Test]
        public void Cut_AddsGearBonus_OnlyWhenFull()
        {
            _run.Stats = new PlayerCombatStats { cutBonusDamage = 7 };
            _run.ApplyCut(8, 0, false);
            Assert.AreEqual(92, _run.EnemyHealth);
            _run.ApplyCut(20, 0, true);
            Assert.AreEqual(65, _run.EnemyHealth);
            Assert.AreEqual(2, _run.Cuts);
        }

        [Test]
        public void EachKind_BringsItsOwnHealth()
        {
            _run.StartRun(new RoundPlan(1, 2, false, 100, 0f, 0f, enemies: new[] { EnemyKind.Dagger, EnemyKind.Hammer }));
            Assert.AreEqual(75, _run.EnemyMaxHealth);
            KillEnemy();
            _run.Respawn();
            Assert.AreEqual(130, _run.EnemyHealth);
        }

        [Test]
        public void NoHealthIsLost_AfterTargetReached()
        {
            ReachTarget();
            Assert.IsFalse(_run.TryTakeStrike(Jab, out _));
            Assert.AreEqual(100, _run.Player.Health);
        }

        [Test]
        public void LastBreath_SavesOnlyOnce()
        {
            _run.StartRun(PlanOf(2), new[] { PerkId.LastBreath });
            for (var i = 0; i < 3; i++) Assert.IsFalse(Struck().Downed);
            Assert.AreEqual(25, _run.Player.Health);
            Assert.IsTrue(Struck().Downed);
        }

        [Test]
        public void Block_HalvesCombo_AndSteadyComboForgivesFirst()
        {
            _run.StartRun(PlanOf(2), new[] { PerkId.SteadyCombo });
            for (var i = 0; i < 4; i++) _run.Resolve(CombatOutcome.Hit);
            _run.Resolve(CombatOutcome.Blocked);
            Assert.AreEqual(4, _run.Combo);
            _run.Resolve(CombatOutcome.Blocked);
            Assert.AreEqual(2, _run.Combo);
        }

        [Test]
        public void SharpSteel_RaisesHitDamage()
        {
            _run.StartRun(PlanOf(2), new[] { PerkId.SharpSteel });
            _run.Resolve(CombatOutcome.Hit);
            Assert.AreEqual(_run.EnemyMaxHealth - 25, _run.EnemyHealth);
        }

        [Test]
        public void BloodDebt_HealsOnThirdKill()
        {
            _run.StartRun(PlanOf(4), new[] { PerkId.BloodDebt });
            Struck();
            for (var kill = 1; kill <= 3; kill++)
            {
                Assert.AreEqual(60, _run.Player.Health);
                KillEnemy();
                _run.Respawn();
            }
            Assert.AreEqual(85, _run.Player.Health);
        }

        [Test]
        public void NewFight_StartsClean()
        {
            _run.StartRun(PlanOf(1), new[] { PerkId.SharpSteel });
            ReachTarget();
            _run.StartRun(PlanOf(2));
            Assert.AreEqual(0, _run.Perks.Taken.Count);
            Assert.AreEqual(0, _run.Defeats);
            Assert.AreEqual(0, _run.Score);
        }
    }

    public class PerkCatalogTests
    {
        [Test]
        public void Offer_IsDistinct_AndRespectsChapter()
        {
            for (var seed = 0; seed < 50; seed++)
            {
                var random = new System.Random(seed);
                var offer = PerkCatalog.Offer(new RunPerks(), 0, 3, random.Next);
                Assert.AreEqual(3, offer.Select(p => p.Id).Distinct().Count());
                Assert.IsTrue(offer.All(p => p.UnlockChapter == 0));
            }
        }

        [Test]
        public void Offer_IsEmpty_WhenEverythingIsMaxed()
        {
            var owned = new RunPerks();
            foreach (var perk in PerkCatalog.All)
                for (var i = 0; i < perk.MaxStacks; i++) owned.Add(perk.Id);
            Assert.IsEmpty(PerkCatalog.Offer(owned, 99, 3, _ => 0));
        }
    }
}
