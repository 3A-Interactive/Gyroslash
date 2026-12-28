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
    }
}
