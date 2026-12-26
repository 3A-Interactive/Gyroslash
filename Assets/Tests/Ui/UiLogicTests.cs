using Gyroslash.UiLogic;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class UiLogicTests
    {
        [Test]
        public void Dwell_FiresOnce_AndNeedsToLeaveBeforeFiringAgain()
        {
            var dwell = new DwellTimer(1f);
            Assert.IsFalse(dwell.Step(7, 0.5f), "hedefe yeni girildi");
            Assert.IsFalse(dwell.Step(7, 0.6f));
            Assert.IsTrue(dwell.Step(7, 0.5f));
            for (var i = 0; i < 10; i++)
                Assert.IsFalse(dwell.Step(7, 0.5f), "düğmeden çıkmadan ikinci kez basılmamalı");
            dwell.Step(0, 0.1f);
            dwell.Step(7, 0.1f);
            Assert.IsTrue(dwell.Step(7, 1f));
        }

        [Test]
        public void Dwell_StartsOver_WhenTargetChanges()
        {
            var dwell = new DwellTimer(1f);
            dwell.Step(1, 0f);
            dwell.Step(1, 0.9f);
            dwell.Step(2, 0.9f);
            Assert.AreEqual(0f, dwell.Progress);
            Assert.IsFalse(dwell.Step(2, 0.9f));
        }

        [Test]
        public void Stillness_CompletesWhenStill_AndRewindsWhenMoving()
        {
            var still = new StillnessTimer(1f, 0.5f);
            Assert.IsFalse(still.Step(0.1f, true, 0.6f));
            Assert.IsFalse(still.Step(3f, true, 0.1f));
            Assert.AreEqual(0.3f, still.Progress, 1e-4f);
            Assert.IsTrue(still.Step(0.1f, true, 0.7f));
        }

        [Test]
        public void Stillness_DoesNotCount_WhenPhonePointsAway()
        {
            var still = new StillnessTimer(1f, 0.5f);
            Assert.IsFalse(still.Step(0f, false, 5f));
            Assert.AreEqual(0f, still.Progress);
        }

        [Test]
        public void Pointer_NeutralIsCenter_AndFollowsTheBlade()
        {
            var up30 = Quaternion.Euler(-30f, 0f, 0f) * Vector3.forward;
            var center = PointerMapping.ToViewport(up30, 30f);
            Assert.AreEqual(0.5f, center.x, 1e-3f);
            Assert.AreEqual(0.5f, center.y, 1e-3f);

            var rightAndUp = Quaternion.Euler(-37f, 10f, 0f) * Vector3.forward;
            var p = PointerMapping.ToViewport(rightAndUp, 30f);
            Assert.Greater(p.x, 0.55f);
            Assert.Greater(p.y, 0.55f);
        }

        [Test]
        public void Pointer_StaysOnScreen()
        {
            var p = PointerMapping.ToViewport(Quaternion.Euler(60f, -100f, 0f) * Vector3.forward, 0f);
            Assert.AreEqual(0f, p.x);
            Assert.AreEqual(0f, p.y);
        }

        private static TutorialFlow At(TutorialStep step)
        {
            var flow = new TutorialFlow();
            while (flow.Step != step)
            {
                flow.Tick(1f);
                flow.OnSwing(flow.TargetAngle ?? 90f);
            }
            return flow;
        }

        [Test]
        public void Tutorial_FreeSwings_CountInAnyDirection()
        {
            var flow = new TutorialFlow();
            Assert.AreEqual(TutorialFeedback.Progress, flow.OnSwing(10f));
            Assert.AreEqual(TutorialFeedback.Progress, flow.OnSwing(200f));
            Assert.AreEqual(TutorialFeedback.StepDone, flow.OnSwing(95f));
            Assert.AreEqual(TutorialStep.CutRight, flow.Step);
        }

        [Test]
        public void Tutorial_ReturnMotionAfterSuccess_IsIgnored()
        {
            var flow = At(TutorialStep.CutRight);
            flow.Tick(1f);
            Assert.AreEqual(TutorialFeedback.StepDone, flow.OnSwing(350f));
            flow.Tick(0.2f);
            Assert.AreEqual(TutorialFeedback.None, flow.OnSwing(180f), "geri dönüş sola kesik sayılmamalı");
            Assert.AreEqual(TutorialStep.CutLeft, flow.Step);
        }

        [Test]
        public void Tutorial_WrongDirection_DoesNotAdvance()
        {
            var flow = At(TutorialStep.CutDown);
            flow.Tick(1f);
            Assert.AreEqual(TutorialFeedback.WrongDirection, flow.OnSwing(90f));
            Assert.AreEqual(TutorialStep.CutDown, flow.Step);
        }

        [Test]
        public void Tutorial_MissedParry_RetriesWithMoreTime()
        {
            var flow = At(TutorialStep.Parry);
            Assert.IsFalse(flow.ParryOpen, "ok hemen çıkmamalı, önce yazı okunsun");
            Assert.AreEqual(TutorialFeedback.None, flow.OnSwing(145f));
            flow.Tick(2.3f);
            Assert.IsTrue(flow.ParryOpen);
            var window = flow.ParryWindow;
            Assert.IsTrue(flow.Tick(window));
            Assert.IsFalse(flow.ParryOpen);
            Assert.Greater(flow.ParryWindow, window);
            flow.Tick(1.2f);
            Assert.AreEqual(TutorialFeedback.StepDone, flow.OnSwing(150f));
            Assert.AreEqual(TutorialStep.Done, flow.Step);
        }
    }
}
