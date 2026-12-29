using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Tests.TestDoubles;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    /// <summary>
    /// Temas → sonuç kuralı (docs/DECISIONS.md K11): Guarding → Blocked, Dodging → Missed, diğerleri → Hit.
    /// Süreler: tepki 250, kaldırma 80 (Guarding 330'da), blok 300, kaçınma 400, toparlanma 200 ms.
    /// </summary>
    public class ContactResolutionTests
    {
        private const float Above = 90f;
        private const float Below = 270f; // South → Dodge

        private FakeClock _clock;
        private EnemyDefenseFsm _fsm;
        private DefenseCoordinator _coordinator;

        [SetUp]
        public void Create()
        {
            _clock = new FakeClock();
            _fsm = new EnemyDefenseFsm(new DefenseTimingConfig(80, 400, 200, 2000), _clock);
            var config = new DecisionConfig(0.5f, 250, 300);
            _coordinator = new DefenseCoordinator(_fsm, new DirectDefenseStrategy(DefenseMapping.MvpDefault, config), config);
        }

        private void Send(long id, AttackPhase phase, float angle)
        {
            _coordinator.OnAttackEvent(new AttackEvent(
                id, phase, (angle + 180f) % 360f, angle, 0.7f, 0.9f, _clock.NowMs, _clock.NowMs, 0));
        }

        private void At(long ms)
        {
            _clock.NowMs = ms;
            _coordinator.Tick();
        }

        [Test]
        public void GivenOutsideRound_ContactReturnsNull()
        {
            Assert.That(_coordinator.OnContact(1), Is.Null);
        }

        [Test]
        public void GivenGuarding_ContactIsBlocked()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);
            At(400);
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));

            var result = _coordinator.OnContact(1);

            Assert.That(result.Outcome, Is.EqualTo(CombatOutcome.Blocked));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenDodging_ContactIsMissed()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Below);
            At(300);
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Dodging));

            Assert.That(_coordinator.OnContact(1).Outcome, Is.EqualTo(CombatOutcome.Missed));
        }

        [Test]
        public void GivenReacting_ContactIsHit()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);
            At(100);

            Assert.That(_coordinator.OnContact(1).Outcome, Is.EqualTo(CombatOutcome.Hit));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Recovering));
        }

        [Test]
        public void GivenObserving_ContactIsHit()
        {
            _coordinator.StartRound();

            Assert.That(_coordinator.OnContact(5).Outcome, Is.EqualTo(CombatOutcome.Hit));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Observing));
        }

        [Test]
        public void GivenGuardingAgainstAnotherAttack_ContactIsHit()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);
            At(400);

            Assert.That(_coordinator.OnContact(2).Outcome, Is.EqualTo(CombatOutcome.Hit));
            Assert.That(_fsm.CurrentState, Is.EqualTo(DefenseState.Guarding));
        }

        [Test]
        public void GivenSecondContactOfSameAttack_ReturnsNull()
        {
            _coordinator.StartRound();
            Send(1, AttackPhase.Started, Above);
            At(400);
            _coordinator.OnContact(1);

            Assert.That(_coordinator.OnContact(1), Is.Null);
        }

        [Test]
        public void GivenKnockedOut_ContactReturnsNull()
        {
            _coordinator.StartRound();
            _coordinator.OnKnockedOut();

            Assert.That(_coordinator.OnContact(1), Is.Null);
        }

        [Test]
        public void GivenNewRound_SameAttackIdCanBeResolvedAgain()
        {
            _coordinator.StartRound();
            _coordinator.OnContact(1);
            _coordinator.EndRound();
            _coordinator.StartRound();

            Assert.That(_coordinator.OnContact(1), Is.Not.Null);
        }
    }
}
