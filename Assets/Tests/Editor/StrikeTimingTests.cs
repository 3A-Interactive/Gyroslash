using Gyroslash.Motion;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    /// <summary>Silah, hazırlık kaç saniye sürerse sürsün tam zamanında inmeli ve klip geri sarmamalı.</summary>
    public class StrikeTimingTests
    {
        private const float Raised = 0.4f, Release = 0.8f, Contact = 1f;

        private static float At(float time, float windup) => StrikeTiming.ClipTime(time, windup, Raised, Release, Contact);

        [TestCase(0.15f)]
        [TestCase(0.65f)]
        [TestCase(1f)]
        [TestCase(2.5f)]
        public void LandsOnTimeAndNeverRunsBackwards(float windup)
        {
            Assert.That(At(windup, windup), Is.EqualTo(Contact).Within(0.001f));
            var last = At(0f, windup);
            for (var t = 0f; t < windup + 0.5f; t += 0.01f)
            {
                var now = At(t, windup);
                Assert.That(now, Is.GreaterThanOrEqualTo(last - 0.0001f), $"t={t}");
                last = now;
            }
        }

        [TestCase(0.65f)]
        [TestCase(2.5f)]
        public void SwingPlaysAtItsOwnSpeed(float windup)
        {
            Assert.That(At(windup - 0.1f, windup), Is.EqualTo(Contact - 0.1f).Within(0.001f));
            Assert.That(At(windup + 0.2f, windup), Is.EqualTo(Contact + 0.2f).Within(0.001f));
        }
    }
}
