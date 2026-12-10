using System;

namespace EnemyDefense.Domain
{
    /// <summary>
    /// Karar stratejisinin FSM'e verdiği savunma komutu (ADR-0005).
    /// <see cref="IncomingSector"/> saldırının nereden geldiğini, <see cref="Action"/>
    /// düşmanın ne yapacağını anlatır.
    /// </summary>
    public sealed class DefenseCommand
    {
        public DefenseCommand(
            long attackId,
            AttackDirectionSector incomingSector,
            DefenseAction action,
            int reactionDelayMs,
            int activeDurationMs,
            float confidence)
        {
            ContractGuard.Defined(incomingSector, nameof(incomingSector));
            ContractGuard.Defined(action, nameof(action));
            ContractGuard.NonNegative(reactionDelayMs, nameof(reactionDelayMs));
            ContractGuard.Positive(activeDurationMs, nameof(activeDurationMs));
            ContractGuard.UnitInterval(confidence, nameof(confidence));

            AttackId = attackId;
            IncomingSector = incomingSector;
            Action = action;
            ReactionDelayMs = reactionDelayMs;
            ActiveDurationMs = activeDurationMs;
            Confidence = confidence;
        }

        public long AttackId { get; }
        public AttackDirectionSector IncomingSector { get; }
        public DefenseAction Action { get; }

        /// <summary>Savunmaya başlamadan önce beklenecek süre.</summary>
        public int ReactionDelayMs { get; }

        /// <summary>Blok penceresinin süresi; yalnızca koruma eylemlerinde kullanılır.</summary>
        public int ActiveDurationMs { get; }

        public float Confidence { get; }

        public override string ToString()
        {
            return FormattableString.Invariant(
                $"DefenseCommand(id={AttackId}, sector={IncomingSector}, action={Action}, reaction={ReactionDelayMs}ms, active={ActiveDurationMs}ms, confidence={Confidence:0.##})");
        }
    }
}
