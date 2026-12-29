using Gyroslash.Round;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class SwingPressureTests
    {
        private static SwingPressure Alerted()
        {
            var p = new SwingPressure();
            p.OnSwing(1f);
            for (var i = 0; i < SwingPressure.HitsToAlert; i++) p.OnHit();
            p.Step(1.5f);
            Assert.IsTrue(p.IsAlert);
            return p;
        }

        [Test]
        public void SwingsAlone_DoNotAlert()
        {
            var p = new SwingPressure();
            for (var i = 0; i < 5; i++) p.OnSwing(i);
            Assert.IsFalse(p.IsAlert);
        }

        [Test]
        public void Alert_LastsWhileSwingingContinues()
        {
            var p = Alerted();
            p.OnSwing(2f);
            p.Step(3f);
            Assert.IsTrue(p.IsAlert);
        }

        [Test]
        public void Alert_FadesWhenPlayerWaits()
        {
            var p = Alerted();
            p.Step(1f + SwingPressure.CalmSeconds);
            Assert.IsFalse(p.IsAlert);
        }

        [Test]
        public void Opening_EndsAlert()
        {
            var p = Alerted();
            p.Reset();
            Assert.IsFalse(p.IsAlert);
        }

        private static SwingPressure Flailing()
        {
            var p = new SwingPressure();
            for (var i = 0; i < SwingPressure.SwingsToFlurry; i++) p.OnSwingStarted(1f + i * 0.3f);
            return p;
        }

        [Test]
        public void NonStopSwinging_IsFlurry_AndMeasuredSwingingIsNot()
        {
            Assert.IsTrue(Flailing().IsFlurry);
            var calm = new SwingPressure();
            for (var i = 0; i < 10; i++) calm.OnSwingStarted(i * (SwingPressure.FlurryGapSeconds + 0.05f));
            Assert.IsFalse(calm.IsFlurry);
        }

        [Test]
        public void Flurry_EndsOnlyWhenPlayerStops_OrEnemyOpensUp()
        {
            var p = Flailing();
            p.OnSwingStarted(2.4f);
            p.Step(2.5f);
            Assert.IsTrue(p.IsFlurry, "Arayı biraz açmak yetmez.");
            p.Step(2.4f + SwingPressure.CalmSeconds);
            Assert.IsFalse(p.IsFlurry);

            p = Flailing();
            p.Reset();
            Assert.IsFalse(p.IsFlurry);
        }
    }
}
