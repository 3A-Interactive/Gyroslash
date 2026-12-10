using System;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Domain
{
    public class DefenseCommandTests
    {
        private static DefenseCommand Create(
            AttackDirectionSector sector = AttackDirectionSector.North,
            DefenseAction action = DefenseAction.GuardUp,
            int reactionDelayMs = 250,
            int activeDurationMs = 300,
            float confidence = 0.8f)
        {
            return new DefenseCommand(42, sector, action, reactionDelayMs, activeDurationMs, confidence);
        }

        [Test]
        public void GivenValidValues_ExposesThemUnchanged()
        {
            var command = new DefenseCommand(42, AttackDirectionSector.South, DefenseAction.Dodge, 250, 300, 0.8f);

            Assert.That(command.AttackId, Is.EqualTo(42));
            Assert.That(command.IncomingSector, Is.EqualTo(AttackDirectionSector.South));
            Assert.That(command.Action, Is.EqualTo(DefenseAction.Dodge));
            Assert.That(command.ReactionDelayMs, Is.EqualTo(250));
            Assert.That(command.ActiveDurationMs, Is.EqualTo(300));
            Assert.That(command.Confidence, Is.EqualTo(0.8f));
        }

        [Test]
        public void GivenZeroReactionDelay_IsAccepted()
        {
            Assert.DoesNotThrow(() => Create(reactionDelayMs: 0));
        }

        [Test]
        public void GivenNegativeReactionDelay_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(reactionDelayMs: -1));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void GivenNonPositiveActiveDuration_IsRejected(int duration)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(activeDurationMs: duration));
        }

        [TestCase(-0.01f)]
        [TestCase(1.01f)]
        [TestCase(float.NaN)]
        public void GivenConfidenceOutsideUnitInterval_IsRejected(float value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(confidence: value));
        }

        [Test]
        public void GivenUndefinedActionOrSector_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(action: (DefenseAction)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(sector: (AttackDirectionSector)8));
        }
    }
}
