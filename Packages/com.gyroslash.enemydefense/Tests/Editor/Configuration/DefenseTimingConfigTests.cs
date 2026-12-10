using System;
using EnemyDefense.Configuration;
using NUnit.Framework;

namespace EnemyDefense.Tests.Configuration
{
    public class DefenseTimingConfigTests
    {
        [Test]
        public void GivenPositiveDurations_ExposesThemUnchanged()
        {
            var config = new DefenseTimingConfig(80, 400, 200, 2000);

            Assert.That(config.GuardRaiseDurationMs, Is.EqualTo(80));
            Assert.That(config.DodgeDurationMs, Is.EqualTo(400));
            Assert.That(config.RecoveryDurationMs, Is.EqualTo(200));
            Assert.That(config.RespawnDurationMs, Is.EqualTo(2000));
        }

        [TestCase(0, 400, 200, 2000)]
        [TestCase(80, 0, 200, 2000)]
        [TestCase(80, 400, 0, 2000)]
        [TestCase(80, 400, 200, 0)]
        [TestCase(-1, 400, 200, 2000)]
        public void GivenNonPositiveDuration_IsRejected(int guardRaise, int dodge, int recovery, int respawn)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DefenseTimingConfig(guardRaise, dodge, recovery, respawn));
        }
    }
}
