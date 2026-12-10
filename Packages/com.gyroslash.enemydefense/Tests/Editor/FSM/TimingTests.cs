using System;
using EnemyDefense.Configuration;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Tests.TestDoubles;
using NUnit.Framework;

namespace EnemyDefense.Tests.FSM
{
    public class TimingTests : FsmTestFixture
    {
        [Test]
        public void GivenLargeTimeJump_TransitionsChainAtTheirOwnDeadlines()
        {
            DriveTo(DefenseState.Observing);
            Fsm.TryBeginDefense(Guard(1));

            AdvanceAndTick(5_000);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Transitions.ConvertAll(t => t.AtMs), Is.EqualTo(new long[] { 0, 330, 630, 830 }));
        }

        [Test]
        public void GivenNoTickSinceDeadline_WhenEventArrives_PendingTransitionsApplyFirst()
        {
            DriveTo(DefenseState.Reacting);
            Clock.Advance(GuardUpMs + 10);

            Assert.That(Fsm.OnCombatResult(new CombatResult(1, CombatOutcome.Blocked)), Is.True);

            Assert.That(Transitions.ConvertAll(t => t.ToString()), Is.EqualTo(new[]
            {
                "t=330 Reacting → Guarding: reason=ReactionElapsed id=1",
                "t=340 Guarding → Recovering: reason=Blocked id=1"
            }));
        }

        [Test]
        public void GivenNonZeroStartTime_DeadlinesAreRelativeToStateEntry()
        {
            var clock = new FakeClock(startMs: 10_000);
            var fsm = new EnemyDefenseFsm(new DefenseTimingConfig(GuardRaiseMs, DodgeMs, RecoveryMs, RespawnMs), clock);
            fsm.StartRound();
            fsm.TryBeginDefense(Guard(1));

            clock.NowMs = 10_000 + GuardUpMs - 1;
            fsm.Tick();
            Assert.That(fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));

            clock.NowMs = 10_000 + GuardUpMs;
            fsm.Tick();
            Assert.That(fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));
        }

        [Test]
        public void GivenClockMovesBackwards_TickThrows()
        {
            DriveTo(DefenseState.Reacting);
            AdvanceAndTick(100);

            Clock.NowMs = 50;

            Assert.Throws<InvalidOperationException>(() => Fsm.Tick());
        }

        [Test]
        public void GivenNullArguments_AreRejected()
        {
            var config = new DefenseTimingConfig(GuardRaiseMs, DodgeMs, RecoveryMs, RespawnMs);

            Assert.Throws<ArgumentNullException>(() => new EnemyDefenseFsm(null, Clock));
            Assert.Throws<ArgumentNullException>(() => new EnemyDefenseFsm(config, null));
            Assert.Throws<ArgumentNullException>(() => Fsm.TryBeginDefense(null));
            Assert.Throws<ArgumentNullException>(() => Fsm.OnCombatResult(null));
        }

        [Test]
        public void GivenObserving_WhenTimePasses_NothingHappens()
        {
            DriveTo(DefenseState.Observing);

            AdvanceAndTick(60_000);

            Assert.That(Fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Transitions, Is.Empty);
        }
    }
}
