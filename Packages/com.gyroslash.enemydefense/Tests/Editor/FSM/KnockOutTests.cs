using EnemyDefense.FSM;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class KnockOutTests : FsmTestFixture
    {
        [TestCase(DefenseState.Observing)]
        [TestCase(DefenseState.Reacting)]
        [TestCase(DefenseState.Guarding)]
        [TestCase(DefenseState.Dodging)]
        [TestCase(DefenseState.Recovering)]
        public void GivenAnyActiveState_WhenKnockedOut_EntersKnockedOutAndClearsDefense(DefenseState state)
        {
            DriveTo(state);

            Assert.That(Fsm.OnKnockedOut(), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.KnockedOut));
            Assert.That(Fsm.ActiveCommand, Is.Null);
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.KnockedOut));
        }

        [TestCase(DefenseState.Inactive)]
        [TestCase(DefenseState.KnockedOut)]
        public void GivenInactiveOrAlreadyKnockedOut_WhenKnockedOut_IsIgnored(DefenseState state)
        {
            DriveTo(state);

            Assert.That(Fsm.OnKnockedOut(), Is.False);
            Assert.That(Transitions, Is.Empty);
        }

        [Test]
        public void GivenKnockedOut_OneMsBeforeRespawn_StaysKnockedOut()
        {
            DriveTo(DefenseState.KnockedOut);

            AdvanceAndTick(RespawnMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.KnockedOut));
        }

        [Test]
        public void GivenKnockedOut_WhenRespawnElapses_EntersObserving()
        {
            DriveTo(DefenseState.KnockedOut);

            AdvanceAndTick(RespawnMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.RespawnElapsed));
        }
    }
}
