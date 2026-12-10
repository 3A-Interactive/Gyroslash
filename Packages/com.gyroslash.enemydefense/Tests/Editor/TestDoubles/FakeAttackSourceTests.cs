using System.Linq;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.TestDoubles
{
    public class FakeAttackSourceTests
    {
        [Test]
        public void WhenSwinging_ProducesStartedActiveEndedWithSameAttackId()
        {
            var source = new FakeAttackSource();

            var swing = source.Swing(incomingAngle: 90f, activeUpdates: 2);

            Assert.That(swing.Select(e => e.Phase), Is.EqualTo(new[]
            {
                AttackPhase.Started, AttackPhase.Active, AttackPhase.Active, AttackPhase.Ended
            }));
            Assert.That(swing.Select(e => e.AttackId).Distinct().Count(), Is.EqualTo(1));
        }

        [Test]
        public void WhenSwinging_SequenceNumbersIncreaseAndTimeNeverGoesBack()
        {
            var source = new FakeAttackSource(startTimeMs: 1000);

            var events = source.Swing(0f).Concat(source.Swing(180f)).ToList();

            for (var i = 1; i < events.Count; i++)
            {
                Assert.That(events[i].SequenceNumber, Is.GreaterThan(events[i - 1].SequenceNumber));
                Assert.That(events[i].ReceivedTimestampMs, Is.GreaterThanOrEqualTo(events[i - 1].ReceivedTimestampMs));
            }
        }

        [Test]
        public void WhenSwingingTwice_EachSwingGetsNewAttackId()
        {
            var source = new FakeAttackSource();

            var first = source.Swing(0f);
            var second = source.Swing(0f);

            Assert.That(second[0].AttackId, Is.Not.EqualTo(first[0].AttackId));
        }

        [TestCase(0f, 180f)]
        [TestCase(90f, 270f)]
        [TestCase(180f, 0f)]
        [TestCase(270f, 90f)]
        [TestCase(315f, 135f)]
        public void WhenSwinging_SwingAngleIsOppositeOfIncomingAngle(float incoming, float expectedSwing)
        {
            var source = new FakeAttackSource();

            var started = source.Swing(incoming)[0];

            Assert.That(started.SwingAngle, Is.EqualTo(expectedSwing));
        }

        [Test]
        public void WhenCancelled_LastEventIsCancelled()
        {
            var source = new FakeAttackSource();

            var swing = source.Swing(45f, endPhase: AttackPhase.Cancelled);

            Assert.That(swing.Last().Phase, Is.EqualTo(AttackPhase.Cancelled));
        }

        [Test]
        public void WhenSwingingFromEverySector_IncomingAnglesAreTheEightSectorCenters()
        {
            var source = new FakeAttackSource();

            var startedAngles = source.SwingFromEverySectorCenter().Select(s => s[0].IncomingAngle);

            Assert.That(startedAngles, Is.EqualTo(new[] { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f }));
        }

        [TestCase(AttackDirectionSector.East, 0f)]
        [TestCase(AttackDirectionSector.North, 90f)]
        [TestCase(AttackDirectionSector.West, 180f)]
        [TestCase(AttackDirectionSector.South, 270f)]
        public void SectorCenters_FollowCounterClockwiseAngleStandard(AttackDirectionSector sector, float expected)
        {
            Assert.That(FakeAttackSource.SectorCenter(sector), Is.EqualTo(expected));
        }
    }
}
