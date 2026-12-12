using System;

namespace EnemyDefense.Domain
{
    /// <summary>
    /// Attack Detector'ın ürettiği normalleştirilmiş saldırı olayı (ADR-0005).
    /// Oluşturulduktan sonra değiştirilemez.
    /// </summary>
    public sealed class AttackEvent
    {
        public AttackEvent(
            long attackId,
            AttackPhase phase,
            float swingAngle,
            float incomingAngle,
            float speed,
            float confidence,
            long sourceTimestampMs,
            long receivedTimestampMs,
            long sequenceNumber)
        {
            ContractGuard.Defined(phase, nameof(phase));
            ContractGuard.Angle(swingAngle, nameof(swingAngle));
            ContractGuard.Angle(incomingAngle, nameof(incomingAngle));
            ContractGuard.UnitInterval(speed, nameof(speed));
            ContractGuard.UnitInterval(confidence, nameof(confidence));

            AttackId = attackId;
            Phase = phase;
            SwingAngle = swingAngle;
            IncomingAngle = incomingAngle;
            Speed = speed;
            Confidence = confidence;
            SourceTimestampMs = sourceTimestampMs;
            ReceivedTimestampMs = receivedTimestampMs;
            SequenceNumber = sequenceNumber;
        }

        public long AttackId { get; }
        public AttackPhase Phase { get; }

        /// <summary>Kılıcın hareket ettiği yön, derece.</summary>
        public float SwingAngle { get; }

        /// <summary>Saldırının düşmana geldiği taraf, derece. Savunma kararı yalnızca bunu kullanır.</summary>
        public float IncomingAngle { get; }

        public float Speed { get; }
        public float Confidence { get; }

        /// <summary>Telefonun monoton saati; yalnızca kayıt oynatma sırası için (ADR-0009).</summary>
        public long SourceTimestampMs { get; }

        /// <summary>Unity'nin alım zamanı; yalnızca teşhis için (ADR-0009).</summary>
        public long ReceivedTimestampMs { get; }

        public long SequenceNumber { get; }

        public override string ToString()
        {
            return FormattableString.Invariant(
                $"AttackEvent(id={AttackId}, phase={Phase}, incoming={IncomingAngle:0.##}°, swing={SwingAngle:0.##}°, speed={Speed:0.##}, confidence={Confidence:0.##}, seq={SequenceNumber})");
        }
    }
}
