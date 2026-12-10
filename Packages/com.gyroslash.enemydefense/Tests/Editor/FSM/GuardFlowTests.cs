using EnemyDefense.Domain;
using EnemyDefense.FSM;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class GuardFlowTests : FsmTestFixture
    {
        [Test]
        public void GivenObserving_WhenCommandArrives_EntersReactingWithCommand()
        {
            DriveTo(DefenseState.Observing);
            var command = Guard(7);

            Assert.That(Fsm.TryBeginDefense(command), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
            Assert.That(Fsm.ActiveCommand, Is.SameAs(command));
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
        }

        [Test]
        public void GivenReacting_OneMsBeforeReactionPlusGuardRaise_StaysReacting()
        {
            DriveTo(DefenseState.Reacting);

            AdvanceAndTick(GuardUpMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
        }

        [Test]
        public void GivenReacting_AtReactionPlusGuardRaise_EntersGuardingAndOpensBlockWindow()
        {
            DriveTo(DefenseState.Reacting);

            AdvanceAndTick(GuardUpMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));
            Assert.That(Fsm.IsBlockWindowOpen, Is.True);
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.ReactionElapsed));
        }

        [Test]
        public void GivenGuarding_OneMsBeforeBlockWindowEnds_StaysGuarding()
        {
            DriveTo(DefenseState.Guarding);

            AdvanceAndTick(ActiveWindowMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));
        }

        [Test]
        public void GivenGuarding_WhenBlockWindowElapses_EntersRecoveringAndClosesWindow()
        {
            DriveTo(DefenseState.Guarding);

            AdvanceAndTick(ActiveWindowMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.BlockWindowElapsed));
        }

        [TestCase(CombatOutcome.Blocked, TransitionReason.Blocked)]
        [TestCase(CombatOutcome.Hit, TransitionReason.Hit)]
        [TestCase(CombatOutcome.Missed, TransitionReason.Missed)]
        public void GivenGuarding_WhenCombatResultArrives_EntersRecovering(
            CombatOutcome outcome, TransitionReason expectedReason)
        {
            DriveTo(DefenseState.Guarding);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, outcome)), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
            Assert.That(Transitions[0].Reason, Is.EqualTo(expectedReason));
        }

        [Test]
        public void GivenGuarding_WhenAttackEnds_EntersRecovering()
        {
            DriveTo(DefenseState.Guarding);

            Assert.That(Fsm.OnAttackEnded(1), Is.True);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenRecovering_OneMsBeforeRecoveryEnds_StaysRecovering()
        {
            DriveTo(DefenseState.Recovering);

            AdvanceAndTick(RecoveryMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenRecovering_WhenRecoveryElapses_EntersObservingAndClearsCommand()
        {
            DriveTo(DefenseState.Recovering);

            AdvanceAndTick(RecoveryMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Fsm.ActiveCommand, Is.Null);
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.RecoveryElapsed));
            Assert.That(Transitions[0].AttackId, Is.EqualTo(1));
        }

        [Test]
        public void GivenFullBlockedAttack_TransitionTraceMatchesTimeline()
        {
            DriveTo(DefenseState.Observing);

            Fsm.TryBeginDefense(Guard(7));
            AdvanceAndTick(GuardUpMs);
            Clock.Advance(90);
            Fsm.OnCombatResult(new CombatResult(7, CombatOutcome.Blocked));
            AdvanceAndTick(RecoveryMs);

            Assert.That(Transitions.ConvertAll(t => t.ToString()), Is.EqualTo(new[]
            {
                "t=0 Observing → Reacting: reason=DefenseCommand id=7",
                "t=330 Reacting → Guarding: reason=ReactionElapsed id=7",
                "t=420 Guarding → Recovering: reason=Blocked id=7",
                "t=620 Recovering → Observing: reason=RecoveryElapsed id=7"
            }));
        }
    }
}
