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
            _settings = new RoundSettings { startLives = 3, maxLives = 4 };
            _run = new RoundModel(_settings);
            _run.StartRun(RunDirector.PlanFor(1, _settings));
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
        public void ReachingTarget_ClearsRound_AndScoreCarriesOver()
        {
            ReachTarget();
            var info = _run.Clear();
            var score = _run.Score;

            Assert.AreEqual(RoundOutcome.Cleared, _run.Outcome);
            Assert.AreEqual(60 * _settings.pointsPerSecondLeft, info.TimeBonus);
            Assert.AreEqual(_settings.flawlessBonus, info.FlawlessBonus);

            _run.StartNextRound(RunDirector.PlanFor(2, _settings));
            Assert.AreEqual(score, _run.Score);
            Assert.AreEqual(0, _run.Defeats);
            Assert.AreEqual(2, _run.Totals.Defeats);
        }

        [Test]
        public void Clear_BeforeTarget_DoesNothing()
        {
            KillEnemy();
            _run.Clear();
            Assert.AreEqual(RoundState.Running, _run.State);
        }

        [Test]
        public void TimeUp_CostsLife_AndGivesOvertime()
        {
            Assert.IsTrue(_run.Tick(100f));
            Assert.IsFalse(_run.LoseLife(LifeLossReason.TimeUp));
            Assert.AreEqual(2, _run.Lives);
            Assert.AreEqual(_settings.overtimeSeconds, _run.TimeRemaining);
            Assert.IsFalse(_run.Tick(1f));
        }

        [Test]
        public void LosingLastLife_EndsRun()
        {
            _run.LoseLife(LifeLossReason.EnemyStrike);
            _run.LoseLife(LifeLossReason.EnemyStrike);
            Assert.IsTrue(_run.LoseLife(LifeLossReason.EnemyStrike));
            Assert.AreEqual(RoundOutcome.Defeated, _run.Outcome);
            Assert.AreEqual(RoundState.Finished, _run.State);
        }

        [Test]
        public void NoLifeIsLost_AfterTargetReached()
        {
            ReachTarget();
            _run.LoseLife(LifeLossReason.EnemyStrike);
            Assert.AreEqual(3, _run.Lives);
        }

        [Test]
        public void LastBreath_SavesOnlyOnce()
        {
            _run.TakePerk(PerkId.LastBreath);
            for (var i = 0; i < 3; i++) Assert.IsFalse(_run.LoseLife(LifeLossReason.EnemyStrike));
            Assert.AreEqual(1, _run.Lives);
            Assert.IsTrue(_run.LoseLife(LifeLossReason.EnemyStrike));
        }

        [Test]
        public void Block_HalvesCombo_AndSteadyComboForgivesFirst()
        {
            _run.TakePerk(PerkId.SteadyCombo);
            for (var i = 0; i < 4; i++) _run.Resolve(CombatOutcome.Hit);
            _run.Resolve(CombatOutcome.Blocked);
            Assert.AreEqual(4, _run.Combo);
            _run.Resolve(CombatOutcome.Blocked);
            Assert.AreEqual(2, _run.Combo);
        }

        [Test]
        public void SharpSteel_RaisesHitDamage()
        {
            _run.TakePerk(PerkId.SharpSteel);
            _run.Resolve(CombatOutcome.Hit);
            Assert.AreEqual(_run.EnemyMaxHealth - 25, _run.EnemyHealth);
        }

        [Test]
        public void BloodDebt_HealsEveryThirdKill()
        {
            _run.TakePerk(PerkId.BloodDebt);
            _run.LoseLife(LifeLossReason.EnemyStrike);
            for (var round = 1; _run.Totals.Defeats < 3; round++)
            {
                KillEnemy();
                if (_run.Totals.Defeats == 2) Assert.AreEqual(2, _run.Lives);
                if (_run.TargetReached) _run.StartNextRound(RunDirector.PlanFor(round + 1, _settings));
                else _run.Respawn();
            }
            Assert.AreEqual(3, _run.Lives);
        }

        [Test]
        public void NewRun_ForgetsPerksAndTotals()
        {
            _run.TakePerk(PerkId.Vitality);
            Assert.AreEqual(5, _run.MaxLives);
            ReachTarget();
            _run.StartRun(RunDirector.PlanFor(1, _settings));
            Assert.AreEqual(4, _run.MaxLives);
            Assert.AreEqual(0, _run.Perks.Taken.Count);
            Assert.AreEqual(0, _run.Totals.Defeats);
            Assert.AreEqual(0, _run.Score);
        }
    }

    public class RunDirectorTests
    {
        [Test]
        public void EveryThirdRound_IsSingleTougherBoss()
        {
            var settings = new RoundSettings();
            var normal = RunDirector.PlanFor(2, settings);
            var boss = RunDirector.PlanFor(3, settings);
            Assert.IsFalse(normal.IsBoss);
            Assert.IsTrue(boss.IsBoss);
            Assert.AreEqual(1, boss.TargetDefeats);
            Assert.Greater(boss.EnemyHealth, normal.EnemyHealth);
        }

        [Test]
        public void Pressure_GrowsAndStaysInRange()
        {
            var settings = new RoundSettings();
            Assert.AreEqual(0f, RunDirector.PlanFor(1, settings).Pressure);
            Assert.Greater(RunDirector.PlanFor(5, settings).Pressure, RunDirector.PlanFor(4, settings).Pressure);
            Assert.AreEqual(1f, RunDirector.PlanFor(100, settings).Pressure);
        }

        [TestCase(45f, 2)]
        [TestCase(60f, 2)]
        [TestCase(90f, 3)]
        public void Target_ScalesWithDuration(float seconds, int expected)
        {
            Assert.AreEqual(expected, RunDirector.PlanFor(1, new RoundSettings { durationSeconds = seconds }).TargetDefeats);
        }
    }

    public class PerkCatalogTests
    {
        [Test]
        public void Offer_IsDistinct_AndRespectsRank()
        {
            for (var seed = 0; seed < 50; seed++)
            {
                var random = new System.Random(seed);
                var offer = PerkCatalog.Offer(new RunPerks(), 0, 3, random.Next);
                Assert.AreEqual(3, offer.Select(p => p.Id).Distinct().Count());
                Assert.IsTrue(offer.All(p => p.UnlockRank == 0));
            }
        }

        [Test]
        public void Offer_FallsBackToFiller_WhenEverythingIsMaxed()
        {
            var owned = new RunPerks();
            foreach (var perk in PerkCatalog.All)
                for (var i = 0; i < perk.MaxStacks; i++) owned.Add(perk.Id);
            var offer = PerkCatalog.Offer(owned, 99, 3, _ => 0);
            Assert.AreEqual(1, offer.Count);
            Assert.AreEqual(PerkId.GloryPurse, offer[0].Id);
        }
    }
}
