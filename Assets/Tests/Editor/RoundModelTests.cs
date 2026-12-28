using System.Linq;
using EnemyDefense.Domain;
using Gyroslash.Round;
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

        private static readonly EnemyStrike Jab = new EnemyStrike(40, 25f);

        private StrikeReport Struck(StrikeResponse response = StrikeResponse.None)
        {
            _run.TryTakeStrike(Jab, response, out var report);
            return report;
        }

        private void KillEnemy()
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
        public void LosingAllHealth_EndsRun()
        {
            Assert.IsFalse(Struck().Died);
            Assert.IsFalse(Struck().Died);
            Assert.IsTrue(Struck().Died);
            Assert.AreEqual(RoundOutcome.Defeated, _run.Outcome);
            Assert.AreEqual(RoundState.Finished, _run.State);
        }

        [Test]
        public void NoHealthIsLost_AfterTargetReached()
        {
            ReachTarget();
            Assert.IsFalse(_run.TryTakeStrike(Jab, StrikeResponse.None, out _));
            Assert.AreEqual(100, _run.Player.Health);
        }

        [Test]
        public void LastBreath_SavesOnlyOnce()
        {
            _run.StartRun(PlanOf(2), new[] { PerkId.LastBreath });
            for (var i = 0; i < 3; i++) Assert.IsFalse(Struck().Died);
            Assert.AreEqual(25, _run.Player.Health);
            Assert.IsTrue(Struck().Died);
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
