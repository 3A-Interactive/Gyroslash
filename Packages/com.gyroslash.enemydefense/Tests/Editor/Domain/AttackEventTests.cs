using System;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Domain
{
    public class AttackEventTests
    {
        private static AttackEvent Create(
            AttackPhase phase = AttackPhase.Started,
            float swingAngle = 270f,
            float incomingAngle = 90f,
            float speed = 0.5f,
            float confidence = 0.9f)
        {
            return new AttackEvent(42, phase, swingAngle, incomingAngle, speed, confidence, 100, 200, 7);
        }

        [Test]
        public void GivenValidValues_ExposesThemUnchanged()
        {
            var attack = new AttackEvent(42, AttackPhase.Active, 270f, 90f, 0.5f, 0.9f, 100, 200, 7);

            Assert.That(attack.AttackId, Is.EqualTo(42));
            Assert.That(attack.Phase, Is.EqualTo(AttackPhase.Active));
            Assert.That(attack.SwingAngle, Is.EqualTo(270f));
            Assert.That(attack.IncomingAngle, Is.EqualTo(90f));
            Assert.That(attack.Speed, Is.EqualTo(0.5f));
            Assert.That(attack.Confidence, Is.EqualTo(0.9f));
            Assert.That(attack.SourceTimestampMs, Is.EqualTo(100));
            Assert.That(attack.ReceivedTimestampMs, Is.EqualTo(200));
            Assert.That(attack.SequenceNumber, Is.EqualTo(7));
        }

        [TestCase(0f)]
        [TestCase(359.99f)]
        public void GivenAngleAtRangeBoundary_IsAccepted(float angle)
        {
            Assert.DoesNotThrow(() => Create(incomingAngle: angle, swingAngle: angle));
        }

        [TestCase(-0.01f)]
        [TestCase(360f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void GivenIncomingAngleOutsideRange_IsRejected(float angle)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(incomingAngle: angle));
        }

        [TestCase(-0.01f)]
        [TestCase(360f)]
        [TestCase(float.NaN)]
        public void GivenSwingAngleOutsideRange_IsRejected(float angle)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(swingAngle: angle));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void GivenConfidenceAndSpeedAtBoundary_AreAccepted(float value)
        {
            Assert.DoesNotThrow(() => Create(confidence: value, speed: value));
        }

        [TestCase(-0.01f)]
        [TestCase(1.01f)]
        [TestCase(float.NaN)]
        public void GivenConfidenceOutsideUnitInterval_IsRejected(float value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(confidence: value));
        }

        [TestCase(-0.01f)]
        [TestCase(1.01f)]
        [TestCase(float.NaN)]
        public void GivenSpeedOutsideUnitInterval_IsRejected(float value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(speed: value));
        }

        [Test]
        public void GivenUndefinedPhase_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(phase: (AttackPhase)99));
        }

        [Test]
        public void ToString_UsesInvariantDecimalSeparator()
        {
            var text = Create(incomingAngle: 22.5f).ToString();

            StringAssert.Contains("incoming=22.5°", text);
        }
    }
}
