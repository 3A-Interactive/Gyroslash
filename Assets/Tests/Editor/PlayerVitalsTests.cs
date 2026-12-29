using Gyroslash.Round;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class PlayerVitalsTests
    {
        private static readonly EnemyStrike Light = new EnemyStrike(12);

        private static PlayerVitals Make(PlayerCombatStats stats = null) => new PlayerVitals(stats ?? new PlayerCombatStats());

        [Test]
        public void Strike_TakesHealth_UntilDowned()
        {
            var v = Make();
            var report = v.Take(Light);
            Assert.AreEqual(12, report.Damage);
            Assert.IsFalse(report.Downed);
            Assert.IsTrue(v.Take(new EnemyStrike(500)).Downed);
            Assert.AreEqual(0, v.Health);
        }

        [Test]
        public void Equipment_ChangesHealthAndArmor()
        {
            var v = Make(new PlayerCombatStats { maxHealth = 150, armor = 0.5f });
            Assert.AreEqual(6, v.Take(Light).Damage);
            Assert.AreEqual(144, v.Health);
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
            run.StartRun(new RoundPlan(1, 1, false, 100, 60f, 0f));
            run.Resolve(EnemyDefense.Domain.CombatOutcome.Hit);
            Assert.AreEqual(run.EnemyMaxHealth - 35, run.EnemyHealth);
        }
    }
}
