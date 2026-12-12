using System.Collections.Generic;
using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Tests.TestDoubles;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    /// <summary>
    /// ADR-0009 olay kuralları. Süreler örnektir: tepki 250, kaldırma 80, blok penceresi 300,
    /// kaçınma 400, toparlanma 200 ms.
    /// </summary>
    public class DefenseCoordinatorTests
    {
        private const float Above = 90f;
        private const float ScreenRight = 0f;

        private FakeClock _clock;
        private EnemyDefenseFsm _fsm;
        private DefenseCoordinator _coordinator;
        private List<StateTransition> _transitions;

        [SetUp]
        public void CreateCoordinator()
        {
            _clock = new FakeClock();
            _fsm = new EnemyDefenseFsm(new DefenseTimingConfig(80, 400, 200, 2000), _clock);
            var config = new DecisionConfig(minConfidence: 0.5f, reactionDelayMs: 250, activeDurationMs: 300);
            _coordinator = new DefenseCoordinator(_fsm, new DirectDefenseStrategy(DefenseMapping.MvpDefault, config), config);
            _transitions = new List<StateTransition>();
            _fsm.Transitioned += _transitions.Add;
        }

        private AttackEventResult Send(long id, AttackPhase phase, float angle = Above, float confidence = 0.9f)
        {
            var attack = new AttackEvent(
                id, phase, (angle + 180f) % 360f, angle, 0.7f, confidence, _clock.NowMs, _clock.NowMs, 0);
            return _coordinator.OnAttackEvent(attack);
        }

        private void At(long timeMs)
        {
            _clock.NowMs = timeMs;
            _coordinator.Tick();
        }

        [Test]
        public void GivenNoRound_StartedIsIgnored()
        {
            Assert.That(Send(1, AttackPhase.Started), Is.EqualTo(AttackEventResult.IgnoredOutsideRound));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Inactive));
        }

        [Test]
        public void GivenObserving_WhenAttackFromScreenRightStarts_DefendsWithGuardLeft()
        {
            _coordinator.StartRound();

            Assert.That(Send(1, AttackPhase.Started, ScreenRight), Is.EqualTo(AttackEventResult.DefenseStarted));

            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Reacting));
            Assert.That(_fsm.ActiveCommand.Action, Is.EqualTo(DefenseAction.GuardLeft));
            Assert.That(_fsm.ActiveCommand.IncomingSector, Is.EqualTo(AttackDirectionSector.East));
        }

        [Test]
        public void GivenSameStartedTwice_SecondIsIgnored()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started);
            _transitions.Clear();

            Assert.That(Send(1, AttackPhase.Started), Is.EqualTo(AttackEventResult.IgnoredDuplicate));
            Assert.That(_transitions, Is.Empty);
        }

        [Test]
        public void GivenClosedAttack_WhenStartedArrivesAgain_IsIgnored()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started);
            Send(1, AttackPhase.Ended);
            At(1000);

            Assert.That(Send(1, AttackPhase.Started), Is.EqualTo(AttackEventResult.IgnoredDuplicate));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
        }

        [Test]
        public void GivenLowConfidence_AttackIsTrackedWithoutDefense()
        {
            _coordinator.StartRound();

            Assert.That(Send(1, AttackPhase.Started, confidence: 0.3f), Is.EqualTo(AttackEventResult.TrackedLowConfidence));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(Send(1, AttackPhase.Ended), Is.EqualTo(AttackEventResult.Closed));
        }

        [Test]
        public void GivenOpenAttack_ActiveUpdateIsAccepted()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started);

            Assert.That(Send(1, AttackPhase.Active), Is.EqualTo(AttackEventResult.Updated));
        }

        [Test]
        public void GivenUnknownAttack_ActiveAndEndedAreIgnored()
        {
            _coordinator.StartRound();

            Assert.That(Send(99, AttackPhase.Active), Is.EqualTo(AttackEventResult.IgnoredUnknownAttack));
            Assert.That(Send(99, AttackPhase.Ended), Is.EqualTo(AttackEventResult.IgnoredUnknownAttack));
        }

        [TestCase(AttackPhase.Ended, TransitionReason.AttackEnded)]
        [TestCase(AttackPhase.Cancelled, TransitionReason.AttackCancelled)]
        public void GivenDefendedAttack_WhenItCloses_FsmRecovers(AttackPhase closing, TransitionReason expectedReason)
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started);

            Assert.That(Send(1, closing), Is.EqualTo(AttackEventResult.Closed));

            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
            Assert.That(_transitions[_transitions.Count - 1].Reason, Is.EqualTo(expectedReason));
        }

        [Test]
        public void GivenBusy_WhenNewAttackStarts_ItIsNeverDefended()
        {
            _coordinator.StartRound();
            Send(10, AttackPhase.Started);
            At(120);
            Send(10, AttackPhase.Ended); // Recovering 120-320

            At(150);
            Assert.That(Send(11, AttackPhase.Started), Is.EqualTo(AttackEventResult.IgnoredWhileBusy));

            At(320);
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
            Assert.That(_fsm.ActiveCommand, Is.Null);
        }

        [Test]
        public void GivenRecoveryJustEnded_WhenAttackStartsBeforeTick_AttackIsDefended()
        {
            _coordinator.StartRound();
            Send(10, AttackPhase.Started);
            Send(10, AttackPhase.Ended); // Recovering 0-200
            _clock.NowMs = 200; // Tick çağrılmadan

            Assert.That(Send(11, AttackPhase.Started), Is.EqualTo(AttackEventResult.DefenseStarted));
            Assert.That(_fsm.ActiveCommand.AttackId, Is.EqualTo(11));
        }

        [Test]
        public void GivenOpenAttack_WhenRoundEndsAndRestarts_ItIsForgotten()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started);

            _coordinator.EndRound();
            _coordinator.StartRound();

            Assert.That(Send(1, AttackPhase.Active), Is.EqualTo(AttackEventResult.IgnoredUnknownAttack));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
        }

        private sealed class RecordingStrategy : IDefenseStrategy, IAttackObserver, ICombatOutcomeObserver
        {
            private readonly DirectDefenseStrategy _inner;
            public readonly List<long> Decided = new List<long>();
            public readonly List<long> Observed = new List<long>();
            public readonly List<(AttackDirectionSector Sector, CombatOutcome Outcome)> Outcomes
                = new List<(AttackDirectionSector, CombatOutcome)>();

            public RecordingStrategy(DirectDefenseStrategy inner) { _inner = inner; }

            public DefenseCommand Decide(AttackEvent attack)
            {
                Decided.Add(attack.AttackId);
                return _inner.Decide(attack);
            }

            public void Observe(AttackEvent attack) { Observed.Add(attack.AttackId); }

            public void ObserveOutcome(AttackDirectionSector sector, CombatOutcome outcome)
            {
                Outcomes.Add((sector, outcome));
            }
        }

        private RecordingStrategy UseRecordingStrategy()
        {
            var config = new DecisionConfig(minConfidence: 0.5f, reactionDelayMs: 250, activeDurationMs: 300);
            var strategy = new RecordingStrategy(new DirectDefenseStrategy(DefenseMapping.MvpDefault, config));
            _coordinator = new DefenseCoordinator(_fsm, strategy, config);
            return strategy;
        }

        [Test]
        public void GivenBusy_WhenAttackStarts_ItIsObservedButNotDecided()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();
            Send(10, AttackPhase.Started);
            At(120);
            Send(10, AttackPhase.Ended);

            At(150);
            Send(11, AttackPhase.Started);

            Assert.That(strategy.Decided, Is.EqualTo(new long[] { 10 }));
            Assert.That(strategy.Observed, Is.EqualTo(new long[] { 11 }));
        }

        [Test]
        public void GivenLowConfidence_AttackIsObservedNotDecided()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();

            Send(1, AttackPhase.Started, confidence: 0.3f);

            Assert.That(strategy.Decided, Is.Empty);
            Assert.That(strategy.Observed, Is.EqualTo(new long[] { 1 }));
        }

        [Test]
        public void GivenDefendedAttackAndDuplicates_NothingIsObservedTwice()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();

            Send(1, AttackPhase.Started);
            Send(1, AttackPhase.Started);
            Send(1, AttackPhase.Active);

            Assert.That(strategy.Decided, Is.EqualTo(new long[] { 1 }));
            Assert.That(strategy.Observed, Is.Empty);
        }

        [Test]
        public void GivenOnContact_OutcomeIsForwardedOnceEvenIfFollowedByOnCombatResult()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, ScreenRight);

            var result = _coordinator.OnContact(1);
            _coordinator.OnContact(1);
            _coordinator.OnCombatResult(new CombatResult(1, CombatOutcome.Hit));

            Assert.That(result.Outcome, Is.EqualTo(CombatOutcome.Hit));
            Assert.That(strategy.Outcomes, Is.EqualTo(new[] { (AttackDirectionSector.East, CombatOutcome.Hit) }));
        }

        [Test]
        public void GivenOnCombatResult_OutcomeIsForwardedOnce()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);

            _coordinator.OnCombatResult(new CombatResult(1, CombatOutcome.Hit));
            _coordinator.OnCombatResult(new CombatResult(1, CombatOutcome.Hit));

            Assert.That(strategy.Outcomes, Is.EqualTo(new[] { (AttackDirectionSector.North, CombatOutcome.Hit) }));
        }

        [Test]
        public void GivenNewRound_PreviousAttackSectorsAreCleared()
        {
            var strategy = UseRecordingStrategy();
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);

            _coordinator.EndRound();
            _coordinator.StartRound();
            _coordinator.OnCombatResult(new CombatResult(1, CombatOutcome.Hit));

            Assert.That(strategy.Outcomes, Is.Empty);
        }
    }
}
