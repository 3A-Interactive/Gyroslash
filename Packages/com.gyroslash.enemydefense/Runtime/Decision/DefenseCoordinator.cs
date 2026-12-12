using System;
using System.Collections.Generic;
using EnemyDefense.Domain;
using EnemyDefense.FSM;

namespace EnemyDefense.Decision
{
    /// <summary>
    /// Saldırı olaylarını izler ve ADR-0009 kurallarıyla FSM'e savunma komutu verir: tur kontrolü,
    /// tekrar eden ve tanınmayan olaylar, güven eşiği. Düşman meşgulken başlayan saldırı savunulmaz.
    /// Savunma modülünün dış dünyaya açılan girişidir; tur ve dövüş olayları da buradan geçer.
    /// </summary>
    public sealed class DefenseCoordinator
    {
        private readonly EnemyDefenseFsm _fsm;
        private readonly IDefenseStrategy _strategy;
        private readonly DecisionConfig _config;

        private readonly HashSet<long> _openAttackIds = new HashSet<long>();
        private readonly HashSet<long> _closedAttackIds = new HashSet<long>();
        private readonly HashSet<long> _resolvedAttackIds = new HashSet<long>();
        private readonly Dictionary<long, AttackDirectionSector> _attackSectors = new Dictionary<long, AttackDirectionSector>();
        private readonly HashSet<long> _outcomeNotifiedAttackIds = new HashSet<long>();

        public DefenseCoordinator(EnemyDefenseFsm fsm, IDefenseStrategy strategy, DecisionConfig config)
        {
            _fsm = fsm ?? throw new ArgumentNullException(nameof(fsm));
            _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public bool StartRound()
        {
            ResetRoundState();
            return _fsm.StartRound();
        }

        /// <summary>RoundEnded veya bağlantı kaybı.</summary>
        public bool EndRound()
        {
            ResetRoundState();
            return _fsm.EndRound();
        }

        public void Tick()
        {
            _fsm.Tick();
        }

        public bool OnCombatResult(CombatResult result)
        {
            var transitioned = _fsm.OnCombatResult(result);
            NotifyOutcome(result);
            return transitioned;
        }

        /// <summary>
        /// Kılıç düşmana değdi (plan-v2: Yiğit temas olayını attackId ile yollar). Sonuç, temas anındaki
        /// savunmaya göre belirlenir: bu saldırıya karşı Guarding → Blocked, Dodging → Missed, diğer
        /// durumlar → Hit. Sonuç FSM'e uygulanır ve hasar/skor için çağırana döner.
        /// Tur dışında, düşman KO iken veya aynı saldırının tekrar temasında null döner (çift hasar yok).
        /// </summary>
        public CombatResult OnContact(long attackId)
        {
            _fsm.Tick();
            var state = _fsm.CurrentState;
            if (state == DefenseState.Inactive || state == DefenseState.KnockedOut)
                return null;
            if (!_resolvedAttackIds.Add(attackId))
                return null;

            var isActiveAttack = _fsm.ActiveCommand != null && _fsm.ActiveCommand.AttackId == attackId;
            var outcome = CombatOutcome.Hit;
            if (isActiveAttack && state == DefenseState.Guarding)
                outcome = CombatOutcome.Blocked;
            else if (isActiveAttack && state == DefenseState.Dodging)
                outcome = CombatOutcome.Missed;

            var result = new CombatResult(attackId, outcome);
            _fsm.OnCombatResult(result);
            NotifyOutcome(result);
            return result;
        }

        public bool OnKnockedOut()
        {
            return _fsm.OnKnockedOut();
        }

        public AttackEventResult OnAttackEvent(AttackEvent attack)
        {
            if (attack == null)
                throw new ArgumentNullException(nameof(attack));

            // Süresi dolan geçişler önce uygulanır; düşman az önce boşa çıkmış olabilir.
            _fsm.Tick();
            if (_fsm.CurrentState == DefenseState.Inactive)
                return AttackEventResult.IgnoredOutsideRound;

            switch (attack.Phase)
            {
                case AttackPhase.Started:
                    return HandleStarted(attack);
                case AttackPhase.Active:
                    return _openAttackIds.Contains(attack.AttackId)
                        ? AttackEventResult.Updated
                        : AttackEventResult.IgnoredUnknownAttack;
                default:
                    return HandleClosed(attack);
            }
        }

        private AttackEventResult HandleStarted(AttackEvent attack)
        {
            if (_openAttackIds.Contains(attack.AttackId) || _closedAttackIds.Contains(attack.AttackId))
                return AttackEventResult.IgnoredDuplicate;

            _openAttackIds.Add(attack.AttackId);
            _attackSectors[attack.AttackId] = SectorClassifier.Classify(attack.IncomingAngle);
            if (attack.Confidence < _config.MinConfidence)
            {
                (_strategy as IAttackObserver)?.Observe(attack);
                return AttackEventResult.TrackedLowConfidence;
            }
            if (_fsm.CurrentState != DefenseState.Observing)
            {
                (_strategy as IAttackObserver)?.Observe(attack);
                return AttackEventResult.IgnoredWhileBusy;
            }

            return _fsm.TryBeginDefense(_strategy.Decide(attack))
                ? AttackEventResult.DefenseStarted
                : AttackEventResult.IgnoredDuplicate;
        }

        private AttackEventResult HandleClosed(AttackEvent attack)
        {
            if (!_openAttackIds.Remove(attack.AttackId))
                return AttackEventResult.IgnoredUnknownAttack;

            _closedAttackIds.Add(attack.AttackId);
            if (attack.Phase == AttackPhase.Ended)
                _fsm.OnAttackEnded(attack.AttackId);
            else
                _fsm.OnAttackCancelled(attack.AttackId);

            return AttackEventResult.Closed;
        }

        private void NotifyOutcome(CombatResult result)
        {
            if (result == null)
                return;
            if (!_attackSectors.TryGetValue(result.AttackId, out var sector))
                return;
            if (!_outcomeNotifiedAttackIds.Add(result.AttackId))
                return;
            (_strategy as ICombatOutcomeObserver)?.ObserveOutcome(sector, result.Outcome);
        }

        private void ResetRoundState()
        {
            _openAttackIds.Clear();
            _closedAttackIds.Clear();
            _resolvedAttackIds.Clear();
            _attackSectors.Clear();
            _outcomeNotifiedAttackIds.Clear();
            (_strategy as IRoundResettable)?.ResetRound();
        }
    }
}
