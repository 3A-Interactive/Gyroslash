using EnemyDefense.Domain;

namespace EnemyDefense.Configuration
{
    /// <summary>
    /// Düşmanın animasyon/fizik özelliklerine bağlı sabit süreler (ADR-0005).
    /// Saldırı kararına bağlı olmadığı için her komutta taşınmaz.
    /// </summary>
    public sealed class DefenseTimingConfig
    {
        public DefenseTimingConfig(
            int guardRaiseDurationMs,
            int dodgeDurationMs,
            int recoveryDurationMs,
            int respawnDurationMs)
        {
            ContractGuard.Positive(guardRaiseDurationMs, nameof(guardRaiseDurationMs));
            ContractGuard.Positive(dodgeDurationMs, nameof(dodgeDurationMs));
            ContractGuard.Positive(recoveryDurationMs, nameof(recoveryDurationMs));
            ContractGuard.Positive(respawnDurationMs, nameof(respawnDurationMs));

            GuardRaiseDurationMs = guardRaiseDurationMs;
            DodgeDurationMs = dodgeDurationMs;
            RecoveryDurationMs = recoveryDurationMs;
            RespawnDurationMs = respawnDurationMs;
        }

        public int GuardRaiseDurationMs { get; }
        public int DodgeDurationMs { get; }
        public int RecoveryDurationMs { get; }
        public int RespawnDurationMs { get; }
    }
}
