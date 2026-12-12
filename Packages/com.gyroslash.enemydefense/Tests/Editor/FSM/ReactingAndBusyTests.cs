using EnemyDefense.Domain;
using EnemyDefense.FSM;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class ReactingAndBusyTests : FsmTestFixture
    {
        [Test]
        public void GivenReacting_WhenAttackEnds_EntersRecovering()
        {
            DriveTo(DefenseState.Reacting);

            Assert.That(Fsm.OnAttackEnded(1), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.AttackEnded));
        }

        [Test]
        public void GivenReacting_WhenAttackCancelled_EntersRecovering()
        {
            DriveTo(DefenseState.Reacting);

            Assert.That(Fsm.OnAttackCancelled(1), Is.True);

            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.AttackCancelled));
        }

        [TestCase(CombatOutcome.Hit)]
        [TestCase(CombatOutcome.Missed)]
        public void GivenReacting_WhenHitOrMissed_EntersRecovering(CombatOutcome outcome)
        {
            DriveTo(DefenseState.Reacting);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, outcome)), Is.True);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenReacting_WhenBlockedArrives_IsIgnoredBecauseWindowIsClosed()
        {
            DriveTo(DefenseState.Reacting);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Blocked)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
        }

        [TestCase(DefenseState.Reacting)]
        [TestCase(DefenseState.Guarding)]
        [TestCase(DefenseState.Dodging)]
        [TestCase(DefenseState.Recovering)]
        [TestCase(DefenseState.KnockedOut)]
        public void GivenBusy_WhenAnotherAttackCommandArrives_IsRejectedAndCurrentDefenseKept(DefenseState state)
        {
            DriveTo(state);
            var activeBefore = Fsm.ActiveCommand;

            Assert.That(Fsm.TryBeginDefense(Guard(2)), Is.False);

            Assert.That(Fsm.CurrentState, Is.EqualTo(state));
            Assert.That(Fsm.ActiveCommand, Is.SameAs(activeBefore));
            Assert.That(Transitions, Is.Empty);
        }

        [Test]
        public void GivenAttackAlreadyDefended_WhenSameAttackCommandedAgain_IsRejected()
        {
            DriveTo(DefenseState.Recovering);
            AdvanceAndTick(RecoveryMs);

            Assert.That(Fsm.TryBeginDefense(Guard(1)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
        }

        [Test]
        public void GivenGuarding_WhenResultForAnotherAttackArrives_IsIgnored()
        {
            DriveTo(DefenseState.Guarding);

            Assert.That(Fsm.OnCombatResult(new CombatResult(99, CombatOutcome.Hit)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));
        }

        [Test]
        public void GivenReacting_WhenAnotherAttackEnds_IsIgnored()
        {
            DriveTo(DefenseState.Reacting);

            Assert.That(Fsm.OnAttackEnded(99), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
        }

        [Test]
        public void GivenRecovering_WhenLateResultForFinishedAttackArrives_IsIgnored()
        {
            DriveTo(DefenseState.Recovering);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Hit)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenObserving_WhenResultArrivesWithoutDefense_IsIgnored()
        {
            DriveTo(DefenseState.Observing);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Hit)), Is.False);
            Assert.That(Fsm.OnAttackEnded(1), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
        }
    }
}
