using System;
using System.Collections.Generic;
using EnemyDefense.Configuration;
using EnemyDefense.Domain;
using EnemyDefense.Timing;

namespace EnemyDefense.FSM
{
    /// <summary>
    /// Seçilmiş savunmanın ne zaman başlayıp biteceğini yöneten saf FSM (ADR-0002, ADR-0009).
    /// Hangi savunmanın seçileceğine karar vermez; animasyon, can veya hasar bilmez.
    /// Olay metotları state değiştiyse true, olay uygun değilse veya etkisizse false döner.
    /// </summary>
    public sealed class EnemyDefenseFsm
    {
        private readonly DefenseTimingConfig _config;
        private readonly IClock _clock;
        private readonly HashSet<long> _defendedAttackIds = new HashSet<long>();

        private long _lastNowMs;
        private long? _deadlineMs;

        public EnemyDefenseFsm(DefenseTimingConfig config, IClock clock)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _lastNowMs = clock.NowMs;
            CurrentState = DefenseState.Inactive;
        }

        /// <summary>Her geçişten sonra, state tamamen güncellendiğinde yayımlanır.</summary>
        public event Action<StateTransition> Transitioned;

        public DefenseState CurrentState { get; private set; }

        /// <summary>Uygulanan savunma komutu; Inactive, Observing ve KnockedOut durumlarında null.</summary>
        public DefenseCommand ActiveCommand { get; private set; }

        /// <summary>Blok penceresi yalnızca Guarding durumunda açıktır.</summary>
        public bool IsBlockWindowOpen => CurrentState == DefenseState.Guarding;

        /// <summary>Süresi dolmuş geçişleri işler. Unity'de her karede çağrılır.</summary>
        public void Tick()
        {
            AdvanceTime();
        }

        /// <summary>RoundStarted: Inactive → Observing. Tur aktifken gelen tekrar yok sayılır.</summary>
        public bool StartRound()
        {
            var now = AdvanceTime();
            if (CurrentState != DefenseState.Inactive)
                return false;

            _defendedAttackIds.Clear();
            TransitionTo(DefenseState.Observing, TransitionReason.RoundStarted, now);
            return true;
        }

        /// <summary>RoundEnded veya bağlantı kaybı: her state'ten Inactive'e geçer.</summary>
        public bool EndRound()
        {
            var now = AdvanceTime();
            if (CurrentState == DefenseState.Inactive)
                return false;

            TransitionTo(DefenseState.Inactive, TransitionReason.RoundEnded, now);
            return true;
        }

        /// <summary>
        /// Savunmayı başlatır. Yalnızca Observing durumunda ve bu turda savunulmamış bir saldırı
        /// için kabul edilir; meşgulken gelen komut mevcut savunmayı kesmez (ADR-0009).
        /// </summary>
        public bool TryBeginDefense(DefenseCommand command)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            var now = AdvanceTime();
            if (CurrentState != DefenseState.Observing || _defendedAttackIds.Contains(command.AttackId))
                return false;

            _defendedAttackIds.Add(command.AttackId);
            ActiveCommand = command;
            TransitionTo(DefenseState.Reacting, TransitionReason.DefenseCommand, now);

            // Tepki süresi sıfır olan kaçınma aynı anda başlar.
            AdvanceTime();
            return true;
        }

        public bool OnAttackEnded(long attackId)
        {
            return EndDefenseForAttack(attackId, TransitionReason.AttackEnded);
        }

        public bool OnAttackCancelled(long attackId)
        {
            return EndDefenseForAttack(attackId, TransitionReason.AttackCancelled);
        }

        /// <summary>Yalnızca etkin savunmanın saldırısına ait sonuç geçiş oluşturur (ADR-0009).</summary>
        public bool OnCombatResult(CombatResult result)
        {
            if (result == null)
                throw new ArgumentNullException(nameof(result));

            var now = AdvanceTime();
            if (!IsActiveAttack(result.AttackId) || !ResultEndsDefense(CurrentState, result.Outcome))
                return false;

            TransitionTo(DefenseState.Recovering, ReasonFor(result.Outcome), now);
            return true;
        }

        /// <summary>EnemyKnockedOut: tur içindeki her state'ten KnockedOut'a geçer.</summary>
        public bool OnKnockedOut()
        {
            var now = AdvanceTime();
            if (CurrentState == DefenseState.Inactive || CurrentState == DefenseState.KnockedOut)
                return false;

            TransitionTo(DefenseState.KnockedOut, TransitionReason.KnockedOut, now);
            return true;
        }

        private bool EndDefenseForAttack(long attackId, TransitionReason reason)
        {
            var now = AdvanceTime();
            if (!IsActiveAttack(attackId))
                return false;

            // Dodging kaçınma süresini tamamlar; Recovering zaten bitiş yolundadır.
            if (CurrentState != DefenseState.Reacting && CurrentState != DefenseState.Guarding)
                return false;

            TransitionTo(DefenseState.Recovering, reason, now);
            return true;
        }

        private bool IsActiveAttack(long attackId)
        {
            return ActiveCommand != null && ActiveCommand.AttackId == attackId;
        }

        private static bool ResultEndsDefense(DefenseState state, CombatOutcome outcome)
        {
            switch (state)
            {
                case DefenseState.Reacting:
                    // Blok penceresi kapalıyken Blocked gelemez.
                    return outcome != CombatOutcome.Blocked;
                case DefenseState.Guarding:
                    return true;
                case DefenseState.Dodging:
                    // Missed başarılı kaçınmadır; kaçınma süresini tamamlar.
                    return outcome == CombatOutcome.Hit;
                default:
                    return false;
            }
        }

        private static TransitionReason ReasonFor(CombatOutcome outcome)
        {
            switch (outcome)
            {
                case CombatOutcome.Blocked:
                    return TransitionReason.Blocked;
                case CombatOutcome.Hit:
                    return TransitionReason.Hit;
                default:
                    return TransitionReason.Missed;
            }
        }

        /// <summary>Saati okur ve süresi dolan geçişleri sırayla uygular.</summary>
        private long AdvanceTime()
        {
            var now = _clock.NowMs;
            if (now < _lastNowMs)
                throw new InvalidOperationException(
                    FormattableString.Invariant($"Saat geriye gitti: {_lastNowMs} → {now} ms."));
            _lastNowMs = now;

            // Büyük zaman atlamasında geçişler zincirlenir; her biri kendi bitiş anında olur,
            // böylece sonraki state'in süresi kaymaz.
            while (_deadlineMs.HasValue && now >= _deadlineMs.Value)
                CompleteTimedState(_deadlineMs.Value);

            return now;
        }

        private void CompleteTimedState(long atMs)
        {
            switch (CurrentState)
            {
                case DefenseState.Reacting:
                {
                    var next = ActiveCommand.Action == DefenseAction.Dodge
                        ? DefenseState.Dodging
                        : DefenseState.Guarding;
                    TransitionTo(next, TransitionReason.ReactionElapsed, atMs);
                    break;
                }
                case DefenseState.Guarding:
                    TransitionTo(DefenseState.Recovering, TransitionReason.BlockWindowElapsed, atMs);
                    break;
                case DefenseState.Dodging:
                    TransitionTo(DefenseState.Recovering, TransitionReason.DodgeElapsed, atMs);
                    break;
                case DefenseState.Recovering:
                    TransitionTo(DefenseState.Observing, TransitionReason.RecoveryElapsed, atMs);
                    break;
                case DefenseState.KnockedOut:
                    TransitionTo(DefenseState.Observing, TransitionReason.RespawnElapsed, atMs);
                    break;
                default:
                    throw new InvalidOperationException($"{CurrentState} süreli bir state değil.");
            }
        }

        private void TransitionTo(DefenseState to, TransitionReason reason, long atMs)
        {
            var from = CurrentState;
            var attackId = ActiveCommand?.AttackId;

            CurrentState = to;
            _deadlineMs = DeadlineFor(to, atMs);
            if (to == DefenseState.Observing || to == DefenseState.Inactive || to == DefenseState.KnockedOut)
                ActiveCommand = null;

            Transitioned?.Invoke(new StateTransition(from, to, reason, atMs, attackId));
        }

        /// <summary>State'e giriş anından bitiş anını hesaplar; süresiz state'ler için null.</summary>
        private long? DeadlineFor(DefenseState state, long enteredAtMs)
        {
            switch (state)
            {
                case DefenseState.Reacting:
                    var guardRaiseMs = ActiveCommand.Action == DefenseAction.Dodge ? 0 : _config.GuardRaiseDurationMs;
                    return enteredAtMs + ActiveCommand.ReactionDelayMs + guardRaiseMs;
                case DefenseState.Guarding:
                    return enteredAtMs + ActiveCommand.ActiveDurationMs;
                case DefenseState.Dodging:
                    return enteredAtMs + _config.DodgeDurationMs;
                case DefenseState.Recovering:
                    return enteredAtMs + _config.RecoveryDurationMs;
                case DefenseState.KnockedOut:
                    return enteredAtMs + _config.RespawnDurationMs;
                default:
                    return null;
            }
        }
    }
}
