using System.Collections.Generic;
using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class TimeDipTests
    {
        [Test]
        public void StopFreezesThenReturnsToNormal()
        {
            var dip = new TimeDip();
            dip.Stop(10f, 0.1f);
            Assert.AreEqual(TimeDip.StopScale, dip.Evaluate(10.05f), 1e-5f);
            Assert.AreEqual(1f, dip.Evaluate(10.11f), 1e-5f);
            Assert.IsFalse(dip.IsActive(10.11f));
        }

        [Test]
        public void SlowMotionStartsAfterStopAndEasesOut()
        {
            var dip = new TimeDip();
            dip.Stop(0f, 0.1f);
            dip.Slow(0f, 0.4f, 0.2f, 0.25f);
            Assert.AreEqual(TimeDip.StopScale, dip.Evaluate(0.05f), 1e-5f);
            Assert.AreEqual(0.25f, dip.Evaluate(0.3f), 1e-4f);
            var easing = dip.Evaluate(0.6f);
            Assert.Greater(easing, 0.25f);
            Assert.Less(easing, 1f);
            Assert.AreEqual(1f, dip.Evaluate(0.71f), 1e-5f);
        }

        [Test]
        public void ShorterStopDoesNotCutLongerOne()
        {
            var dip = new TimeDip();
            dip.Stop(0f, 0.2f);
            dip.Stop(0.05f, 0.02f);
            Assert.AreEqual(TimeDip.StopScale, dip.Evaluate(0.15f), 1e-5f);
        }

        [Test]
        public void ClearEndsEverything()
        {
            var dip = new TimeDip();
            dip.Stop(0f, 1f);
            dip.Slow(0f, 1f, 1f, 0.2f);
            dip.Clear();
            Assert.AreEqual(1f, dip.Evaluate(0.5f));
            Assert.IsFalse(dip.IsActive(0.5f));
        }
    }

    public class BladeTrailTests
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<float> _fresh = new List<float>();
        private readonly List<int> _triangles = new List<int>();

        [Test]
        public void RibbonPassesThroughRecordedBlades()
        {
            var trail = new BladeTrail(1f);
            for (var i = 0; i < 3; i++) trail.Step(i * 0.1f, true, Vector3.right * i, Vector3.right * i + Vector3.up);
            trail.Build(0.2f, _vertices, _fresh, _triangles);

            Assert.AreEqual(2 * (BladeTrail.Subdivisions + 1) * 2, _vertices.Count);
            Assert.AreEqual(_vertices.Count, _fresh.Count);
            Assert.AreEqual(2 * BladeTrail.Subdivisions * 6, _triangles.Count);
            Assert.Less(Vector3.Distance(Vector3.zero, _vertices[0]), 1e-4f);
            Assert.Less(Vector3.Distance(new Vector3(2f, 1f, 0f), _vertices[_vertices.Count - 1]), 1e-4f);
            Assert.AreEqual(1f, _fresh[_fresh.Count - 1], 1e-4f);
            Assert.AreEqual(0.8f, _fresh[0], 1e-4f);
        }

        [Test]
        public void SeparateCutsAreNotJoined()
        {
            var trail = new BladeTrail(1f);
            trail.Step(0f, true, Vector3.zero, Vector3.up);
            trail.Step(0.1f, false, Vector3.zero, Vector3.up);
            trail.Step(0.2f, true, Vector3.right * 5f, Vector3.right * 5f + Vector3.up);
            trail.Build(0.2f, _vertices, _fresh, _triangles);
            Assert.AreEqual(0, _triangles.Count);
        }

        [Test]
        public void OldSamplesDisappear()
        {
            var trail = new BladeTrail(0.2f);
            trail.Step(0f, true, Vector3.zero, Vector3.up);
            trail.Step(0.05f, true, Vector3.right, Vector3.up);
            trail.Step(0.5f, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(0, trail.SampleCount);
        }
    }

    public class FightHeatTests
    {
        [Test]
        public void ComboKeepsHeatUpAndLosingItCoolsDown()
        {
            var heat = new FightHeat();
            heat.Step(0.1f, 10);
            Assert.AreEqual(0.8f, heat.Value, 1e-4f);
            for (var i = 0; i < 200; i++) heat.Step(0.1f, 0);
            Assert.AreEqual(0f, heat.Value, 1e-4f);
        }

        [Test]
        public void HeatStaysInRange()
        {
            var heat = new FightHeat();
            heat.Add(5f);
            Assert.AreEqual(1f, heat.Value);
            heat.Add(-9f);
            Assert.AreEqual(0f, heat.Value);
        }

        [Test]
        public void MenuPlaysOnlyMenuMusic()
        {
            var mix = FightHeat.Mix(false, 1f, 1f);
            Assert.AreEqual(1f, mix.menu);
            Assert.AreEqual(0f, mix.calm + mix.drive + mix.peak + mix.tension);
        }

        [Test]
        public void LayersOpenInOrder()
        {
            var cold = FightHeat.Mix(true, 0f, 0f);
            Assert.AreEqual(1f, cold.calm);
            Assert.AreEqual(0f, cold.drive);
            var warm = FightHeat.Mix(true, 0.45f, 0f);
            Assert.AreEqual(1f, warm.drive, 1e-4f);
            Assert.AreEqual(0f, warm.peak);
            Assert.AreEqual(1f, FightHeat.Mix(true, 1f, 0f).peak, 1e-4f);
        }

        [Test]
        public void SwordIgnitesAtFourthCombo()
        {
            Assert.AreEqual(0f, FightHeat.Flame(3));
            Assert.Greater(FightHeat.Flame(4), 0f);
            Assert.AreEqual(1f, FightHeat.Flame(8));
            Assert.AreEqual(1f, FightHeat.Flame(30));
        }
    }
}
