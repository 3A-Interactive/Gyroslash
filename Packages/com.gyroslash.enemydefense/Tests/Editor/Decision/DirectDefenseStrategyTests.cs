using System;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    public class DirectDefenseStrategyTests
    {
        private readonly DirectDefenseStrategy _strategy = new DirectDefenseStrategy(
            DefenseMapping.MvpDefault, new DecisionConfig(0.5f, 250, 300));

        private static AttackEvent Started(float incomingAngle, float confidence = 0.8f)
        {
            return new AttackEvent(7, AttackPhase.Started, 0f, incomingAngle, 0.7f, confidence, 0, 0, 0);
        }

        [Test]
        public void GivenSwingFromAbove_CommandsGuardUpWithConfigTiming()
        {
            var command = _strategy.Decide(Started(90f, confidence: 0.8f));

            Assert.That(command.AttackId, Is.EqualTo(7));
            Assert.That(command.IncomingSector, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(command.Action, Is.EqualTo(DefenseAction.GuardUp));
            Assert.That(command.ReactionDelayMs, Is.EqualTo(250));
            Assert.That(command.ActiveDurationMs, Is.EqualTo(300));
            Assert.That(command.Confidence, Is.EqualTo(0.8f));
        }

        [Test]
        public void GivenSwingFromBelow_CommandsDodge()
        {
            var command = _strategy.Decide(Started(270f));

            Assert.That(command.IncomingSector, Is.EqualTo(AttackDirectionSector.South));
            Assert.That(command.Action, Is.EqualTo(DefenseAction.Dodge));
        }

        [Test]
        public void GivenNullAttack_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _strategy.Decide(null));
        }

        [TestCase(-0.1f, 250, 300)]
        [TestCase(1.1f, 250, 300)]
        [TestCase(0.5f, -1, 300)]
        [TestCase(0.5f, 250, 0)]
        public void GivenInvalidDecisionConfig_IsRejected(float minConfidence, int reaction, int active)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DecisionConfig(minConfidence, reaction, active));
        }
    }
}
