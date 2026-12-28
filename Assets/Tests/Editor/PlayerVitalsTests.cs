using Gyroslash.Round;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class PlayerVitalsTests
    {
        private static readonly EnemyStrike Light = new EnemyStrike(12, 22f);
        private static readonly EnemyStrike Heavy = new EnemyStrike(24, 48f, true);

        private static PlayerVitals Make(PlayerCombatStats stats = null) => new PlayerVitals(stats ?? new PlayerCombatStats());

        private static void BreakGuard(PlayerVitals v)
        {
            for (var i = 0; i < 20 && !v.IsGuardBroken; i++) v.Take(Heavy, StrikeResponse.Block);
            Assert.IsTrue(v.IsGuardBroken);
        }

        [Test]
        public void LightBlock_CostsGuard_NotHealth()
        {
            var v = Make();
            Assert.AreEqual(StrikeResult.Blocked, v.Take(Light, StrikeResponse.Block).Result);
            Assert.AreEqual(100, v.Health);
            Assert.AreEqual(78f, v.Guard, 0.01f);
        }

        [Test]
        public void OpenPlayer_TakesFullDamage()
        {
            var report = Make().Take(Light, StrikeResponse.None);
            Assert.AreEqual(StrikeResult.Hit, report.Result);
            Assert.AreEqual(12, report.Damage);
        }

        [Test]
        public void BrokenGuard_TakesCritical_ThenHalfGuardReturns()
        {
            var v = Make();
            BreakGuard(v);
            var report = v.Take(Light, StrikeResponse.Block);
            Assert.AreEqual(StrikeResult.Critical, report.Result);
            Assert.AreEqual(24, report.Damage);
            Assert.IsFalse(v.IsGuardBroken);
            Assert.AreEqual(50f, v.Guard, 0.01f);
        }

        [Test]
        public void BrokenGuard_OnlyPerfectParrySaves()
        {
            var v = Make();
            BreakGuard(v);
            Assert.AreEqual(StrikeResult.Critical, v.Take(Light, StrikeResponse.Parry).Result);
            BreakGuard(v);
            Assert.AreEqual(StrikeResult.PerfectParried, v.Take(Light, StrikeResponse.PerfectParry).Result);
            Assert.IsFalse(v.IsGuardBroken);
        }

        [Test]
        public void BrokenGuard_RecoversWithTime()
        {
            var v = Make();
            BreakGuard(v);
            v.Tick(PlayerVitals.BreakSeconds + 0.1f);
            Assert.IsFalse(v.IsGuardBroken);
            Assert.AreEqual(50f, v.Guard, 0.01f);
        }

        [Test]
        public void Guard_RegeneratesAfterDelay()
        {
            var v = Make();
            v.Take(Light, StrikeResponse.Block);
            v.Tick(PlayerVitals.RegenDelaySeconds);
            Assert.AreEqual(78f, v.Guard, 0.01f);
            v.Tick(1f);
            Assert.AreEqual(78f + PlayerVitals.RegenPerSecond, v.Guard, 0.01f);
        }

        [Test]
        public void Strain_NeverBreaksGuard()
        {
            var v = Make();
            for (var i = 0; i < 100; i++) v.Strain(6f);
            Assert.IsFalse(v.IsGuardBroken);
            Assert.AreEqual(10f, v.Guard, 0.01f);
        }

        [Test]
        public void EvadedStrike_CostsNothing()
        {
            var v = Make();
            Assert.AreEqual(StrikeResult.Evaded, v.Take(Heavy, StrikeResponse.Evade).Result);
            Assert.AreEqual(100, v.Health);
            Assert.AreEqual(100f, v.Guard);
        }

        [Test]
        public void Equipment_ChangesHealthGuardAndArmor()
        {
            var v = Make(new PlayerCombatStats { maxHealth = 150, maxGuard = 200f, armor = 0.5f });
            Assert.AreEqual(6, v.Take(Light, StrikeResponse.None).Damage);
            Assert.AreEqual(144, v.Health);
            Assert.AreEqual(200f, v.MaxGuard);
        }

        [Test]
        public void StartHealth_LetsTiredPlayerEnterHurt()
        {
            Assert.AreEqual(40, Make(new PlayerCombatStats { startHealth = 40 }).Health);
            Assert.AreEqual(100, Make(new PlayerCombatStats { startHealth = 900 }).Health);
        }

        [Test]
        public void Damage_ComesFromStats()
        {
            var run = new RoundModel(new RoundSettings(), new PlayerCombatStats { damage = 35 });
            run.StartRun(RunDirector.PlanFor(1, new RoundSettings()));
            run.Resolve(EnemyDefense.Domain.CombatOutcome.Hit);
            Assert.AreEqual(run.EnemyMaxHealth - 35, run.EnemyHealth);
        }
    }
}
