using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>Savunma kararının ayarları (ADR-0009). Değerler oyun testleriyle ayarlanır.</summary>
    public sealed class DecisionConfig
    {
        public DecisionConfig(float minConfidence, int reactionDelayMs, int activeDurationMs)
        {
            ContractGuard.UnitInterval(minConfidence, nameof(minConfidence));
            ContractGuard.NonNegative(reactionDelayMs, nameof(reactionDelayMs));
            ContractGuard.Positive(activeDurationMs, nameof(activeDurationMs));

            MinConfidence = minConfidence;
            ReactionDelayMs = reactionDelayMs;
            ActiveDurationMs = activeDurationMs;
        }

        /// <summary>Bu güvenin altındaki saldırı savunma başlatmaz.</summary>
        public float MinConfidence { get; }

        /// <summary>Temel strateji için sabit tepki süresi.</summary>
        public int ReactionDelayMs { get; }

        /// <summary>Koruma eylemlerinde blok penceresinin süresi.</summary>
        public int ActiveDurationMs { get; }
    }
}
