using Gyroslash.Round;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class PlayerDefenseTests
    {
        /// <summary>Sağa yaw, yukarı pitch dönük kılıcın ekran düzlemindeki yönü.</summary>
        private static Vector2 Blade(float yaw, float pitch)
        {
            var d = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            return new Vector2(d.x, d.y);
        }

        [TestCase(0f, 45f, 0f)]
        [TestCase(0f, 45f, 25f)]
        [TestCase(180f, -45f, 25f)]
        [TestCase(90f, 0f, 55f)]
        [TestCase(45f, 40f, 40f)]
        [TestCase(135f, -40f, 40f)]
        public void HoldingTowardTheSide_Covers(float side, float yaw, float pitch)
        {
            Assert.IsTrue(BlockJudge.Covers(side, Blade(yaw, pitch), Vector2.zero));
        }

        [TestCase(0f)]
        [TestCase(45f)]
        [TestCase(90f)]
        [TestCase(135f)]
        [TestCase(180f)]
        public void RelaxedGrip_BlocksNothing(float side)
        {
            Assert.IsFalse(BlockJudge.Covers(side, Blade(0f, 25f), Vector2.zero));
            Assert.IsFalse(BlockJudge.Covers(side, Vector2.zero, Vector2.zero));
        }

        [Test]
        public void WrongSide_DoesNotCover()
        {
            Assert.IsFalse(BlockJudge.Covers(180f, Blade(45f, 0f), Vector2.zero));
            Assert.IsFalse(BlockJudge.Covers(0f, Blade(0f, 60f), Vector2.zero));
        }

        [Test]
        public void HandMovedToTheSide_Helps()
        {
            var blade = Blade(12f, 0f);
            Assert.IsFalse(BlockJudge.Covers(0f, blade, Vector2.zero));
            Assert.IsTrue(BlockJudge.Covers(0f, blade, new Vector2(0.15f, 0f)));
        }

        [Test]
        public void SweepingThrough_IsNotABlock()
        {
            var judge = new BlockJudge();
            judge.Step(0f, Blade(45f, 0f), Vector2.zero, 0.05f);
            Assert.IsFalse(judge.IsBlocking);
            judge.Step(0f, Blade(45f, 0f), Vector2.zero, 0.06f);
            Assert.IsTrue(judge.IsBlocking);
            judge.Step(0f, Blade(-45f, 0f), Vector2.zero, 0.01f);
            Assert.IsFalse(judge.IsBlocking);
        }

        [Test]
        public void SwingInWindow_Parries_AndLateIsPerfect()
        {
            Assert.AreEqual(StrikeResponse.Parry, new ParryJudge().Judge(1, 20f, true, false, 0f, 0.5f, 1f));
            Assert.AreEqual(StrikeResponse.PerfectParry, new ParryJudge().Judge(1, 340f, true, false, 0f, 0.8f, 1f));
        }

        [Test]
        public void DirectionMaySettle_DuringTheSwing()
        {
            var judge = new ParryJudge();
            Assert.AreEqual(StrikeResponse.None, judge.Judge(1, 90f, false, false, 0f, 0.6f, 1f));
            // Kusursuzluğu savuruşun başladığı an belirler.
            Assert.AreEqual(StrikeResponse.Parry, judge.Judge(1, 10f, true, false, 0f, 0.7f, 1.1f));
            Assert.AreEqual(StrikeResponse.None, judge.Judge(1, 10f, true, true, 0f, 0.8f, 1.2f), "Aynı savuruş iki kez savuşturmaz.");
        }

        [Test]
        public void EarlySwing_IsSpent_AndLocksTheNextOne()
        {
            var judge = new ParryJudge();
            Assert.AreEqual(StrikeResponse.None, judge.Judge(1, 0f, true, false, 0f, 0.2f, 1f));
            Assert.AreEqual(StrikeResponse.None, judge.Judge(1, 0f, true, true, 0f, 0.5f, 1.1f));
            Assert.AreEqual(StrikeResponse.None, judge.Judge(2, 0f, true, false, 0f, 0.6f, 1.2f));
            Assert.AreEqual(StrikeResponse.PerfectParry, judge.Judge(3, 0f, true, false, 0f, 0.8f, 1.6f));
        }

        [Test]
        public void WrongWay_LocksParry()
        {
            var judge = new ParryJudge();
            judge.Judge(1, 180f, true, true, 0f, 0.5f, 1f);
            Assert.AreEqual(StrikeResponse.None, judge.Judge(2, 0f, true, false, 0f, 0.7f, 1.1f));
        }
    }
}
