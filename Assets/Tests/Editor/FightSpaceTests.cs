using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class FightSpaceTests
    {
        private const float Dt = 1f / 60f;

        // Sahnedeki yerleşim: kamera -10'da, düşman -8.4'te, arena merkezi -8.6'da.
        private static FightSpace New()
        {
            var space = new FightSpace(new FightSpaceSettings()) { Center = new Vector3(0f, 1.6f, -8.6f) };
            space.Place(new Vector3(0f, 1.6f, -10f), new Vector3(0f, 0f, -8.4f));
            return space;
        }

        private static void Run(FightSpace space, Vector2 stick, float seconds, bool holds = false)
        {
            for (var t = 0f; t < seconds; t += Dt) space.Step(stick, holds, Dt);
        }

        [Test]
        public void StickAtRest_NothingMoves()
        {
            var space = New();
            Run(space, Vector2.zero, 5f);
            Assert.AreEqual(new Vector3(0f, 1.6f, -10f), space.Player);
            Assert.AreEqual(new Vector3(0f, 0f, -8.4f), space.Enemy);
        }

        [Test]
        public void Forward_NeverGetsCloserThanSwordRange()
        {
            var space = New();
            Run(space, Vector2.up, 2f);
            Assert.AreEqual(1.6f, space.Distance, 0.01f);
        }

        [Test]
        public void Right_CirclesAtSameDistance()
        {
            var space = New();
            Run(space, Vector2.right, 0.5f, holds: true);
            Assert.Greater(space.Player.x, 0.4f);
            Assert.AreEqual(1.6f, space.Distance, 0.01f);
        }

        [Test]
        public void Left_IsOpposite()
        {
            var space = New();
            Run(space, Vector2.left, 0.5f, holds: true);
            Assert.Less(space.Player.x, -0.4f);
        }

        [Test]
        public void EnemyComesBackToSwordRange()
        {
            var space = New();
            Run(space, Vector2.down, 1f, holds: true);
            Assert.Greater(space.Distance, 2.5f);
            Run(space, Vector2.zero, 3f);
            Assert.AreEqual(1.6f, space.Distance, 0.01f);
            Assert.AreEqual(0f, space.EnemySpeed);
        }

        [Test]
        public void SmallGapIsClosedToo_SwordStaysInReach()
        {
            var space = New();
            Run(space, Vector2.down, 0.15f, holds: true);
            Run(space, Vector2.zero, 1f);
            Assert.LessOrEqual(space.Distance, 1.64f);
        }

        [Test]
        public void RetreatingForever_DoesNotShakeOffEnemy()
        {
            var space = New();
            Run(space, Vector2.down, 10f);
            Assert.LessOrEqual(space.Distance, StrikeReach.Light);
        }

        [Test]
        public void EveryDirection_StaysInArenaAndOutOfEnemy()
        {
            for (var degrees = 0; degrees < 360; degrees += 15)
            {
                var space = New();
                var stick = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
                for (var i = 0; i < 1800; i++)
                {
                    space.Step(stick, i / 60 % 3 == 0, Dt);
                    Assert.GreaterOrEqual(space.Distance, 1.59f, $"{degrees}°");
                    var fromCenter = space.Player - space.Center;
                    fromCenter.y = 0f;
                    Assert.LessOrEqual(fromCenter.magnitude, 5.71f, $"{degrees}°");
                }
            }
        }

        [Test]
        public void HoldingEnemy_NeitherMovesNorTurns()
        {
            var space = New();
            var enemy = space.Enemy;
            var facing = space.EnemyFacing;
            Run(space, new Vector2(0.7f, -0.7f), 0.6f, holds: true);
            Assert.AreEqual(enemy, space.Enemy);
            Assert.AreEqual(facing, space.EnemyFacing);
        }

        /// <summary>En hızlı vuruşta (0.6 sn hazırlık) düşman 0.31 sn bağlı kalır.</summary>
        [Test]
        public void SteppingBackInTime_EscapesLightStrike()
        {
            var space = New();
            Assert.IsTrue(space.EnemyReaches(StrikeReach.Light, StrikeReach.HalfArc(0f)));
            Run(space, Vector2.down, 0.31f, holds: true);
            Assert.IsFalse(space.EnemyReaches(StrikeReach.Light, StrikeReach.HalfArc(0f)));
        }

        [Test]
        public void SideStep_EscapesChopButNotSweep()
        {
            var space = New();
            Run(space, Vector2.right, 0.4f, holds: true);
            Assert.IsFalse(space.EnemyReaches(StrikeReach.Light, StrikeReach.HalfArc(90f)));
            Assert.IsTrue(space.EnemyReaches(StrikeReach.Light, StrikeReach.HalfArc(0f)));
            Assert.IsTrue(space.EnemyReaches(StrikeReach.Light, StrikeReach.HalfArc(180f)));
        }

        [Test]
        public void Stick_HasDeadZoneAndFullRange()
        {
            var stick = new StickInput();
            Assert.AreEqual(Vector2.zero, stick.Step(new Vector2(0.15f, 0f), false, Dt));
            Assert.AreEqual(1f, stick.Step(Vector2.right, false, Dt).x, 1e-4f);
        }

        [Test]
        public void ThumbSlippingDuringSwing_IsIgnored()
        {
            var stick = new StickInput();
            stick.Step(Vector2.zero, false, Dt);
            Assert.AreEqual(Vector2.zero, stick.Step(new Vector2(0.9f, 0.2f), true, Dt));
            Assert.AreEqual(Vector2.zero, stick.Step(new Vector2(0.9f, 0.2f), false, Dt));

            stick.Reset();
            stick.Step(Vector2.left, false, Dt);
            Assert.AreEqual(-1f, stick.Step(Vector2.zero, true, Dt).x, 1e-4f);
        }

        [Test]
        public void ReleasedStick_StopsSoonAfterSwing()
        {
            var stick = new StickInput();
            stick.Step(Vector2.left, false, Dt);
            stick.Step(Vector2.zero, true, Dt);
            var move = Vector2.left;
            for (var t = 0f; t < StickInput.SettleSeconds + 3f * Dt; t += Dt) move = stick.Step(Vector2.zero, false, Dt);
            Assert.AreEqual(Vector2.zero, move);
        }
    }
}
