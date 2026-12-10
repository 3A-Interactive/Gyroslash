using EnemyDefense.FSM;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class RoundLifecycleTests : FsmTestFixture
    {
        [Test]
        public void GivenNewFsm_IsInactiveWithClosedBlockWindow()
        {
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Inactive));
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
            Assert.That(Fsm.ActiveCommand, Is.Null);
        }

        [Test]
        public void GivenInactive_WhenRoundStarts_EntersObserving()
        {
            Assert.That(Fsm.StartRound(), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.RoundStarted));
        }

        [Test]
        public void GivenObserving_WhenRoundStartsAgain_IsIgnored()
        {
            DriveTo(DefenseState.Observing);

            Assert.That(Fsm.StartRound(), Is.False);
            Assert.That(Transitions, Is.Empty);
        }

        [Test]
        public void GivenInactive_WhenDefenseRequested_IsRejected()
        {
            Assert.That(Fsm.TryBeginDefense(Guard(1)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Inactive));
        }

        [TestCase(DefenseState.Observing)]
        [TestCase(DefenseState.Reacting)]
        [TestCase(DefenseState.Guarding)]
        [TestCase(DefenseState.Dodging)]
        [TestCase(DefenseState.Recovering)]
        [TestCase(DefenseState.KnockedOut)]
        public void GivenAnyRoundState_WhenRoundEnds_EntersInactiveAndClearsDefense(DefenseState state)
        {
            DriveTo(state);

            Assert.That(Fsm.EndRound(), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Inactive));
            Assert.That(Fsm.ActiveCommand, Is.Null);
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.RoundEnded));
        }

        [Test]
        public void GivenInactive_WhenRoundEnds_IsIgnored()
        {
            Assert.That(Fsm.EndRound(), Is.False);
        }

        [Test]
        public void GivenRoundEnded_WhenTimePasses_NoTimedTransitionFires()
        {
            DriveTo(DefenseState.Reacting);
            Fsm.EndRound();
            Transitions.Clear();

            AdvanceAndTick(10_000);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Inactive));
            Assert.That(Transitions, Is.Empty);
        }

        [Test]
        public void GivenNewRound_AttackDefendedInPreviousRound_CanBeDefendedAgain()
        {
            DriveTo(DefenseState.Reacting);
            Fsm.EndRound();
            Fsm.StartRound();

            Assert.That(Fsm.TryBeginDefense(Guard(1)), Is.True);
        }
    }
}
