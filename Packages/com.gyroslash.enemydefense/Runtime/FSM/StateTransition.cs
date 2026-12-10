using System;

namespace EnemyDefense.FSM
{
    /// <summary>Gerçekleşmiş tek bir state geçişi; debug izinin bir satırıdır.</summary>
    public sealed class StateTransition
    {
        public StateTransition(DefenseState from, DefenseState to, TransitionReason reason, long atMs, long? attackId)
        {
            From = from;
            To = to;
            Reason = reason;
            AtMs = atMs;
            AttackId = attackId;
        }

        public DefenseState From { get; }
        public DefenseState To { get; }
        public TransitionReason Reason { get; }

        /// <summary>Geçişin gerçekleştiği an. Süre dolmasıyla olan geçişlerde bitiş anıdır.</summary>
        public long AtMs { get; }

        /// <summary>Geçişin ilgili olduğu saldırı; yoksa null.</summary>
        public long? AttackId { get; }

        public override string ToString()
        {
            var attack = AttackId.HasValue ? FormattableString.Invariant($" id={AttackId.Value}") : string.Empty;
            return FormattableString.Invariant($"t={AtMs} {From} → {To}: reason={Reason}{attack}");
        }
    }
}
