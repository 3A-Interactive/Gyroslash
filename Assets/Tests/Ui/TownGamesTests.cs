using System;
using Gyroslash.UiLogic;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class TownGamesTests
    {
        private const float Dt = 1f / 60f;

        private static float Wrestle(ArmWrestle game, Func<ArmWrestle, float> play)
        {
            var time = 0f;
            for (; !game.Finished && time < 120f; time += Dt) game.Step(play(game), Dt);
            return time;
        }

        private static float Smart(ArmWrestle g) => g.Surging || g.Stamina < 0.08f ? 0f : 1f;

        [Test]
        public void RestingWhileTheRivalSurgesWins([Values(1f, 1.2f, 1.4f)] float strength)
        {
            var game = new ArmWrestle(strength);
            var time = Wrestle(game, Smart);
            Assert.IsTrue(game.Won);
            Assert.Less(time, 30f);
        }

        [Test]
        public void DoingNothingLoses()
        {
            var game = new ArmWrestle(1f);
            Assert.Less(Wrestle(game, _ => 0f), 15f);
            Assert.IsFalse(game.Won);
        }

        [Test]
        public void PushingAllTheTimeLosesToAStrongRival()
        {
            var game = new ArmWrestle(1.4f);
            Wrestle(game, _ => 1f);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.Won);
        }

        [Test]
        public void EmptyStaminaStopsThePlayerUntilRested()
        {
            var game = new ArmWrestle(0.5f);
            while (!game.Exhausted && !game.Finished) game.Step(1f, Dt);
            Assert.IsTrue(game.Exhausted);
            var before = game.Position;
            game.Step(1f, Dt);
            Assert.Less(game.Position, before);
        }

        private static ForgeRhythm Forge(float offset)
        {
            var game = new ForgeRhythm();
            for (var i = 0; i < 10000 && !game.Finished; i++)
            {
                game.Tick(0.005f);
                if (game.Progress * game.Approach >= game.Approach + offset) game.Strike();
            }
            Assert.IsTrue(game.Finished);
            return game;
        }

        [Test]
        public void StrikingOnTheRingIsPerfect()
        {
            Assert.AreEqual(ForgeRhythm.Strikes * ForgeRhythm.PerfectPercent, Forge(0f).RefundPercent);
            Assert.AreEqual(ForgeRhythm.Strikes * ForgeRhythm.GoodPercent, Forge(0.18f).RefundPercent);
            Assert.AreEqual(0, Forge(-0.4f).RefundPercent);
        }

        [Test]
        public void NeverStrikingStillEndsTheForging()
        {
            Assert.AreEqual(0, Forge(99f).RefundPercent);
        }

        [Test]
        public void RaisingTheHammerEarlyIsNotAStrike()
        {
            var game = new ForgeRhythm();
            game.Tick(0.95f);
            Assert.AreEqual(ForgeStrike.None, game.Strike());
            Assert.AreEqual(0, game.Done);
        }
    }
}
