using EnemyDefense.Combatants;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Combatants
{
    public class EnemyProfileTests
    {
        [Test]
        public void EveryKindStaysBeatable()
        {
            for (var kind = 1; kind <= EnemyProfile.KindCount; kind++)
            foreach (var profile in new[] { EnemyProfile.For(kind), EnemyProfile.BossOf(kind) })
            {
                Assert.That(profile.PreparedRatioFor(1f), Is.LessThanOrEqualTo(EnemyProfile.PreparedRatioCeiling));
                Assert.That(profile.GuardMax, Is.GreaterThan(0f));
                Assert.That(profile.GuardBreakSeconds, Is.GreaterThan(0f));
                Assert.That(profile.AttackInterval, Is.GreaterThan(0f));
                Assert.That(profile.MaxCombo, Is.GreaterThanOrEqualTo(profile.MinCombo));
                Assert.That(profile.PromptFor(false, 0.1f), Is.EqualTo(EnemyProfile.MinPromptSeconds), "Ok tepki verilemeyecek kadar kısalmasın.");
                Assert.That(profile.LeadFor(1f, 0.99f), Is.GreaterThanOrEqualTo(profile.LeadFor(1f, 0f)));
            }
            Assert.That(EnemyProfile.WaveReactionScale(1000), Is.EqualTo(0.8f));
            Assert.That(EnemyProfile.WaveReactionScale(0), Is.EqualTo(1f));
        }

        [Test]
        public void DaggerIsFastAndWeak_HammerIsSlowAndHurts()
        {
            var dagger = EnemyProfile.Dagger;
            var hammer = EnemyProfile.Hammer;
            Assert.That(dagger.AttackInterval, Is.LessThan(hammer.AttackInterval));
            Assert.That(dagger.MinCombo, Is.GreaterThan(hammer.MaxCombo));
            Assert.That(hammer.HeavyDamage, Is.GreaterThan(dagger.LightDamage * dagger.MaxCombo));
        }

        [Test]
        public void GladiatorNeverDodges()
        {
            for (var s = AttackDirectionSector.East; s <= AttackDirectionSector.SouthEast; s++)
                Assert.That(EnemyProfile.Gladiator.Mapping.ActionFor(s), Is.Not.EqualTo(DefenseAction.Dodge));
            Assert.That(EnemyProfile.Gladiator.DodgeSpeedThreshold, Is.EqualTo(0f));
        }

        [Test]
        public void RetuneKeepsWhatTheEnemyLearned()
        {
            var strategy = new AdaptiveDefenseStrategy(
                EnemyProfile.Warrior.Mapping, new DecisionConfig(0.5f, 200, 300), AdaptationConfig.Default);
            for (var i = 0; i < 4; i++) strategy.Decide(FromAbove(i + 1));

            strategy.Retune(EnemyProfile.Gladiator.Mapping, new DecisionConfig(0.5f, 180, 300), AdaptationConfig.Default);

            Assert.That(strategy.SamplesSeen, Is.EqualTo(4));
            Assert.That(strategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(strategy.Decide(FromAbove(5)).ReactionDelayMs, Is.EqualTo(60));
        }

        private static AttackEvent FromAbove(long id) =>
            new AttackEvent(id, AttackPhase.Started, 270f, 90f, 0.7f, 0.9f, 0, 0, 0);
    }
}
