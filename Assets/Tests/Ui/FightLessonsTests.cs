using Gyroslash.UiLogic;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    /// <summary>Mekanikler tek tek öğretilir.</summary>
    public class FightLessonsTests
    {
        private static FightLessons Begin(int learned = 0)
        {
            var lessons = new FightLessons(learned);
            lessons.BeginFight();
            return lessons;
        }

        [Test]
        public void FirstFight_TeachesMoveStrikeBlock_ThenStops()
        {
            var lessons = Begin();
            Assert.AreEqual(FightLesson.Move, lessons.Current);
            Assert.IsTrue(lessons.HoldsEnemy);
            Assert.IsFalse(lessons.Walk(0.3f));
            Assert.IsTrue(lessons.Walk(0.4f));
            Assert.AreEqual(FightLesson.Strike, lessons.Current);
            Assert.IsTrue(lessons.Did(FightLesson.Strike));
            Assert.AreEqual(FightLesson.Block, lessons.Current);
            Assert.IsFalse(lessons.HoldsEnemy);
            lessons.Did(FightLesson.Block);
            Assert.IsNull(lessons.Current);
        }

        [Test]
        public void LaterFights_TeachOneEach()
        {
            var lessons = Begin(0b00111);
            Assert.AreEqual(FightLesson.Evade, lessons.Current);
            lessons.Did(FightLesson.Evade);
            Assert.IsNull(lessons.Current);
            lessons.BeginFight();
            Assert.AreEqual(FightLesson.Parry, lessons.Current);
            lessons.Did(FightLesson.Parry);
            lessons.BeginFight();
            Assert.IsNull(lessons.Current);
        }

        [Test]
        public void AlreadyDone_IsNotAsked()
        {
            var lessons = Begin();
            Assert.IsFalse(lessons.Did(FightLesson.Strike), "Ekrandaki ders yürümeydi.");
            lessons.Walk(1f);
            Assert.AreEqual(FightLesson.Block, lessons.Current);
        }

        [Test]
        public void EnemyWaitsOnlyForAWhile()
        {
            var lessons = Begin();
            lessons.Tick(FightLessons.MoveHoldSeconds + 0.1f);
            Assert.AreEqual(FightLesson.Move, lessons.Current);
            Assert.IsFalse(lessons.HoldsEnemy);
        }

        [Test]
        public void SkippedBasic_ReturnsNextFight()
        {
            var lessons = Begin();
            lessons.Tick(FightLessons.GiveUpSeconds);
            Assert.AreEqual(FightLesson.Strike, lessons.Current);
            Assert.IsFalse(lessons.Knows(FightLesson.Move));
            lessons.BeginFight();
            Assert.AreEqual(FightLesson.Move, lessons.Current);
        }

        [Test]
        public void SkippedAdvanced_DoesNotNag()
        {
            var lessons = Begin(0b00111);
            lessons.Tick(FightLessons.GiveUpSeconds);
            Assert.IsNull(lessons.Current);
            lessons.BeginFight();
            Assert.AreEqual(FightLesson.Parry, lessons.Current);
        }
    }
}
