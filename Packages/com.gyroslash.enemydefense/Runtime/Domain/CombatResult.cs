namespace EnemyDefense.Domain
{
    /// <summary>
    /// Combat Resolver'ın bir saldırı için bildirdiği sonuç (ADR-0005). FSM yalnızca
    /// etkin savunmasının kimliğine ait sonuçla geçiş yapar (ADR-0009).
    /// </summary>
    public sealed class CombatResult
    {
        public CombatResult(long attackId, CombatOutcome outcome)
        {
            ContractGuard.Defined(outcome, nameof(outcome));

            AttackId = attackId;
            Outcome = outcome;
        }

        public long AttackId { get; }
        public CombatOutcome Outcome { get; }

        public override string ToString()
        {
            return $"CombatResult(id={AttackId}, outcome={Outcome})";
        }
    }
}
