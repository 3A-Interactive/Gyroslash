using EnemyDefense.Domain;
using EnemyDefense.FSM;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class DodgeFlowTests : FsmTestFixture
    {
        [Test]
        public void GivenDodgeCommand_OneMsBeforeReactionDelay_StaysReacting()
        {
            DriveTo(DefenseState.Observing);
            Fsm.TryBeginDefense(Dodge(1));

            AdvanceAndTick(ReactionMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
        }

        [Test]
        public void GivenDodgeCommand_AtReactionDelay_EntersDodgingWithoutGuardRaise()
        {
            DriveTo(DefenseState.Observing);
            Fsm.TryBeginDefense(Dodge(1));

            AdvanceAndTick(ReactionMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
            Assert.That(Fsm.IsBlockWindowOpen, Is.False);
        }

        [Test]
        public void GivenDodgeWithZeroReactionDelay_EntersDodgingImmediately()
        {
            DriveTo(DefenseState.Observing);

            Fsm.TryBeginDefense(Dodge(1, reactionMs: 0));

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
        }

        [Test]
        public void GivenDodging_WhenAttackEnds_KeepsDodging()
        {
            DriveTo(DefenseState.Dodging);

            Assert.That(Fsm.OnAttackEnded(1), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
        }

        [Test]
        public void GivenDodging_WhenAttackCancelled_KeepsDodging()
        {
            DriveTo(DefenseState.Dodging);

            Assert.That(Fsm.OnAttackCancelled(1), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
        }

        [Test]
        public void GivenDodging_WhenMissed_KeepsDodging()
        {
            DriveTo(DefenseState.Dodging);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Missed)), Is.False);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
        }

        [Test]
        public void GivenDodging_WhenHit_EntersRecovering()
        {
            DriveTo(DefenseState.Dodging);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Hit)), Is.True);
            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenDodging_OneMsBeforeDodgeEnds_StaysDodging()
        {
            DriveTo(DefenseState.Dodging);

            AdvanceAndTick(DodgeMs - 1);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));
        }

        [Test]
        public void GivenDodging_WhenDodgeElapses_EntersRecovering()
        {
            DriveTo(DefenseState.Dodging);

            AdvanceAndTick(DodgeMs);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
            Assert.That(Transitions[0].Reason, Is.EqualTo(TransitionReason.DodgeElapsed));
        }
    }
}
