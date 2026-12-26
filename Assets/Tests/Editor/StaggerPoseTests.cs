using Gyroslash.Motion;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    /// <summary>Sersemleyen düşman kılıcın menzilinde kalmalı (gard kırma, savuşturma, kusursuz savuşturma, patron).</summary>
    public class StaggerPoseTests
    {
        [TestCase(0.9f)]
        [TestCase(1.5f)]
        [TestCase(2.8f)]
        [TestCase(3.2f)]
        public void StaggeredEnemyNeverBacksOutOfReach(float duration)
        {
            for (var t = 0f; t <= duration; t += 0.01f)
            {
                var pose = StaggerPose.Evaluate(t, duration);
                Assert.That(pose.Forward, Is.GreaterThanOrEqualTo(-StaggerPose.JoltBack), $"t={t}");
                Assert.That(pose.Lean, Is.GreaterThanOrEqualTo(0f), $"t={t}");
                if (t >= StaggerPose.JoltSeconds)
                    Assert.That(pose.Forward, Is.GreaterThanOrEqualTo(0f), $"t={t}");
            }
        }

        [TestCase(0.9f)]
        [TestCase(3.2f)]
        public void StartsAndEndsStanding_AndLeansInBetween(float duration)
        {
            Assert.That(StaggerPose.Evaluate(0f, duration).Forward, Is.EqualTo(0f).Within(0.001f));
            Assert.That(StaggerPose.Evaluate(duration, duration).Forward, Is.EqualTo(0f).Within(0.001f));
            Assert.That(StaggerPose.Evaluate(duration, duration).Lean, Is.EqualTo(0f).Within(0.001f));
            var open = StaggerPose.Evaluate(StaggerPose.JoltSeconds, duration);
            Assert.That(open.Forward, Is.EqualTo(StaggerPose.SlumpForward).Within(0.001f));
            Assert.That(open.Open, Is.EqualTo(1f).Within(0.001f));
        }
    }
}
