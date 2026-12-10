using System.Collections.Generic;
using EnemyDefense.Configuration;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Tests.TestDoubles;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    /// <summary>
    /// FSM testlerinin ortak kurulumu. Süreler örnek değerdir; ayar kararı değildir.
    /// Koruma zaman çizelgesi: Reacting 0 → Guarding 330 → Recovering 630 → Observing 830.
    /// </summary>
    public abstract class FsmTestFixture
    {
        protected const int GuardRaiseMs = 80;
        protected const int DodgeMs = 400;
        protected const int RecoveryMs = 200;
        protected const int RespawnMs = 2000;
        protected const int ReactionMs = 250;
        protected const int ActiveWindowMs = 300;
        protected const int GuardUpMs = ReactionMs + GuardRaiseMs;

        protected FakeClock Clock;
        protected EnemyDefenseFsm Fsm;
        protected List<StateTransition> Transitions;

        [SetUp]
        public void CreateFsm()
        {
            Clock = new FakeClock();
            Fsm = new EnemyDefenseFsm(new DefenseTimingConfig(GuardRaiseMs, DodgeMs, RecoveryMs, RespawnMs), Clock);
            Transitions = new List<StateTransition>();
            Fsm.Transitioned += Transitions.Add;
        }

        protected static DefenseCommand Guard(long attackId, int reactionMs = ReactionMs)
        {
            return new DefenseCommand(
                attackId, AttackDirectionSector.East, DefenseAction.GuardLeft, reactionMs, ActiveWindowMs, 0.9f);
        }

        protected static DefenseCommand Dodge(long attackId, int reactionMs = ReactionMs)
        {
            return new DefenseCommand(
                attackId, AttackDirectionSector.South, DefenseAction.Dodge, reactionMs, ActiveWindowMs, 0.9f);
        }

        protected void AdvanceAndTick(long ms)
        {
            Clock.Advance(ms);
            Fsm.Tick();
        }

        /// <summary>
        /// FSM'i istenen state'e getirir ve geçiş kaydını temizler. Etkin saldırının kimliği 1'dir.
        /// </summary>
        protected void DriveTo(DefenseState state)
        {
            switch (state)
            {
                case DefenseState.Inactive:
                    break;
                case DefenseState.Observing:
                    Fsm.StartRound();
                    break;
                case DefenseState.Reacting:
                    Fsm.StartRound();
                    Fsm.TryBeginDefense(Guard(1));
                    break;
                case DefenseState.Guarding:
                    DriveTo(DefenseState.Reacting);
                    AdvanceAndTick(GuardUpMs);
                    break;
                case DefenseState.Dodging:
                    Fsm.StartRound();
                    Fsm.TryBeginDefense(Dodge(1));
                    AdvanceAndTick(ReactionMs);
                    break;
                case DefenseState.Recovering:
                    DriveTo(DefenseState.Reacting);
                    Fsm.OnAttackEnded(1);
                    break;
                case DefenseState.KnockedOut:
                    Fsm.StartRound();
                    Fsm.OnKnockedOut();
                    break;
            }

            Assert.That(Fsm.CurrentState, Is.EqualTo(state), "Test kurulumu beklenen state'e ulaşamadı.");
            Transitions.Clear();
        }
    }
}
