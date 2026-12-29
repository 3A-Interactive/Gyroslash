using System;
using Gyroslash.Round;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    public class QteTests
    {
        private static Func<float> Seeded(int seed = 3)
        {
            var random = new Random(seed);
            return () => (float)random.NextDouble() * 0.9999f;
        }

        // ---- Yön

        [Test]
        public void OnlyTheShownDirection_Counts()
        {
            var judge = new QteJudge();
            judge.Open(0f, 1f);
            Assert.IsFalse(judge.OnSwing(1, 180f, 0.8f, 0.9f, 1.2f), "Ok sağdayken sola savurmak sayılmaz.");
            Assert.IsTrue(judge.IsOpen);
            Assert.IsTrue(judge.OnSwing(2, 350f, 0.8f, 0.9f, 1.5f));
            Assert.IsFalse(judge.IsOpen);
        }

        [Test]
        public void LeftThenRightPrompt_LeftSwingNeverCutsTheRightOne()
        {
            var judge = new QteJudge();
            judge.Open(180f, 1f);
            Assert.IsTrue(judge.OnSwing(1, 180f, 0.8f, 0.9f, 1.3f));
            judge.Open(0f, 1.5f);
            Assert.IsFalse(judge.OnSwing(1, 180f, 0.9f, 0.9f, 1.55f));
            Assert.IsFalse(judge.OnSwing(1, 0f, 0.9f, 0.9f, 1.6f), "Bir oku kesmiş savuruş ikincisini kesemez.");
            Assert.IsFalse(judge.OnSwing(2, 180f, 0.9f, 0.9f, 1.7f));
            Assert.IsTrue(judge.OnSwing(3, 0f, 0.9f, 0.9f, 1.9f));
        }

        [Test]
        public void SwingStartedBeforePrompt_DoesNotCount()
        {
            var judge = new QteJudge();
            judge.OnSwing(1, 0f, 0.8f, 0.9f, 1f);
            judge.Open(0f, 1.3f);
            Assert.IsFalse(judge.OnSwing(1, 0f, 0.8f, 0.9f, 1.35f));
            Assert.IsTrue(judge.OnSwing(2, 0f, 0.8f, 0.9f, 1.4f));
        }

        [Test]
        public void SlowSwing_DoesNotCount()
        {
            var judge = new QteJudge();
            judge.Open(90f, 0f);
            Assert.IsFalse(judge.OnSwing(1, 90f, 0.2f, 0.9f, 0.3f));
        }

        [Test]
        public void ConsecutiveDirections_LetTheArmSwingBack()
        {
            var random = Seeded();
            var last = -1;
            for (var i = 0; i < 500; i++)
            {
                var next = QteDirections.Next(last, random);
                if (last >= 0) Assert.GreaterOrEqual(QteDirections.Distance(QteDirections.AngleOf(last), QteDirections.AngleOf(next)), 120f);
                last = next;
            }
            for (var d = 0; d < QteDirections.Count; d++) Assert.IsNotEmpty(QteDirections.LabelOf(d));
        }

        // ---- Diziler

        /// <summary>Diziyi sonuna kadar oynatır; cut(kaçıncı ok) true ise o ok kesilir.</summary>
        private static int Play(QteSequence sequence, Func<int, bool> cut)
        {
            var opened = 0;
            for (var i = 0; i < 100000; i++)
            {
                var step = sequence.Step(0.01f);
                if (step == QteStep.Ended) return opened;
                if (step != QteStep.Opened) continue;
                opened++;
                if (cut(opened)) sequence.Cut();
            }
            Assert.Fail("Dizi bitmedi.");
            return 0;
        }

        [Test]
        public void Finisher_GoesOnAfterMiss()
        {
            var sequence = QtePlan.Finisher(false, 1f, false, Seeded());
            Assert.AreEqual(QtePlan.FinisherCuts, Play(sequence, n => n != 2));
            Assert.AreEqual(QtePlan.FinisherCuts - 1, sequence.Hits);
            Assert.IsFalse(sequence.AllHit);
        }

        [Test]
        public void Finisher_IsLongerForBoss()
        {
            var sequence = QtePlan.Finisher(true, 1f, false, Seeded());
            Assert.AreEqual(QtePlan.BossFinisherCuts, Play(sequence, _ => true));
            Assert.IsTrue(sequence.AllHit);
        }

        [Test]
        public void LastStand_EndsAtFirstMiss()
        {
            var sequence = QtePlan.LastStand(0, 1f, false, Seeded());
            Assert.AreEqual(3, Play(sequence, n => n != 3));
            Assert.IsFalse(sequence.AllHit);
        }

        [Test]
        public void LastStand_NeedsEveryCut_AndGetsHarder()
        {
            var first = QtePlan.LastStand(0, 1f, false, Seeded());
            var third = QtePlan.LastStand(2, 1f, false, Seeded());
            Assert.Greater(third.Count, first.Count);
            Assert.Less(third.Window, first.Window);
            Play(first, _ => true);
            Assert.IsTrue(first.AllHit);
        }

        [Test]
        public void MouseWindow_IsNeverShorterThanASwing()
        {
            Assert.AreEqual(QtePlan.MinMouseWindow, QtePlan.Fit(0.5f, true));
            Assert.AreEqual(0.5f, QtePlan.Fit(0.5f, false));
        }
    }
}
