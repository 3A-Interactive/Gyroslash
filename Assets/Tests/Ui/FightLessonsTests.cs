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
        public void FirstFight_TeachesStrikeThenCut_ThenStops()
        {
            var lessons = Begin();
            Assert.AreEqual(FightLesson.Strike, lessons.Current);
            Assert.IsTrue(lessons.Did(FightLesson.Strike));
            Assert.AreEqual(FightLesson.Cut, lessons.Current);
            lessons.Did(FightLesson.Cut);
            Assert.IsNull(lessons.Current);
        }

        [Test]
        public void OldSaves_StillLearnTheNewLesson()
        {
            // Eski sürümde yürüme, vurma, blok, kaçma ve savuşturma öğrenilmiş.
            Assert.AreEqual(FightLesson.Cut, Begin(0b11111).Current);
        }

        [Test]
        public void IgnoredLesson_IsAskedAgainNextFight()
        {
            var lessons = Begin();
            lessons.Tick(FightLessons.GiveUpSeconds);
            Assert.AreEqual(FightLesson.Cut, lessons.Current);
            lessons.BeginFight();
            Assert.AreEqual(FightLesson.Strike, lessons.Current);
        }
    }
}
