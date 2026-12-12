namespace EnemyDefense.Domain
{
    /// <summary>Combat Resolver'ın bir saldırı için verdiği sonuç (ADR-0005).</summary>
    public enum CombatOutcome
    {
        Blocked,
        Hit,
        Missed
    }
}
