using System;
using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>
    /// Adaptasyon kullanmayan temel strateji: eylemi yalnızca saldırının açısı belirler,
    /// tepki süresi sabittir.
    /// </summary>
    public sealed class DirectDefenseStrategy : IDefenseStrategy
    {
        private readonly DefenseMapping _mapping;
        private readonly DecisionConfig _config;

        public DirectDefenseStrategy(DefenseMapping mapping, DecisionConfig config)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public DefenseCommand Decide(AttackEvent attack)
        {
            if (attack == null)
                throw new ArgumentNullException(nameof(attack));

            var sector = SectorClassifier.Classify(attack.IncomingAngle);

            return new DefenseCommand(
                attack.AttackId,
                sector,
                _mapping.ActionFor(sector),
                _config.ReactionDelayMs,
                _config.ActiveDurationMs,
                attack.Confidence);
        }
    }
}
