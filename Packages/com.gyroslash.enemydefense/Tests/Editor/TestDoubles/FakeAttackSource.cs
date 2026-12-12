using System.Collections.Generic;
using EnemyDefense.Domain;

namespace EnemyDefense.Tests.TestDoubles
{
    /// <summary>
    /// Gerçek Attack Detector yerine geçen sahte saldırı üreticisi (ADR-0006, ADR-0007).
    /// Her savuruş için yeni bir attackId ile Started → Active* → Ended|Cancelled dizisi
    /// üretir. Telefon ve Unity saatleri tek bir sahte saatten alınır.
    /// </summary>
    public sealed class FakeAttackSource
    {
        private long _nextAttackId = 1;
        private long _nextSequenceNumber = 1;
        private long _nowMs;

        public FakeAttackSource(long startTimeMs = 0)
        {
            _nowMs = startTimeMs;
        }

        /// <summary>Sektörün merkez açısı: sayısal değer × 45°.</summary>
        public static float SectorCenter(AttackDirectionSector sector)
        {
            return (int)sector * 45f;
        }

        /// <summary>
        /// Verilen geliş açısından tek bir savuruş üretir. Kılıç gelişin tersi yönde
        /// hareket eder: swingAngle = Normalize(incomingAngle + 180°).
        /// </summary>
        public IReadOnlyList<AttackEvent> Swing(
            float incomingAngle,
            int activeUpdates = 2,
            int stepMs = 16,
            float speed = 0.8f,
            float confidence = 0.9f,
            AttackPhase endPhase = AttackPhase.Ended)
        {
            var attackId = _nextAttackId++;
            var swingAngle = Normalize(incomingAngle + 180f);
            var events = new List<AttackEvent>();

            events.Add(Next(attackId, AttackPhase.Started, swingAngle, incomingAngle, speed, confidence));
            for (var i = 0; i < activeUpdates; i++)
            {
                _nowMs += stepMs;
                events.Add(Next(attackId, AttackPhase.Active, swingAngle, incomingAngle, speed, confidence));
            }

            _nowMs += stepMs;
            events.Add(Next(attackId, endPhase, swingAngle, incomingAngle, speed, confidence));
            return events;
        }

        /// <summary>Sekiz sektörün merkezinden birer savuruş üretir; East'ten başlar.</summary>
        public IReadOnlyList<IReadOnlyList<AttackEvent>> SwingFromEverySectorCenter()
        {
            var swings = new List<IReadOnlyList<AttackEvent>>();
            for (var sector = AttackDirectionSector.East; sector <= AttackDirectionSector.SouthEast; sector++)
                swings.Add(Swing(SectorCenter(sector)));
            return swings;
        }

        private AttackEvent Next(
            long attackId,
            AttackPhase phase,
            float swingAngle,
            float incomingAngle,
            float speed,
            float confidence)
        {
            return new AttackEvent(
                attackId,
                phase,
                swingAngle,
                incomingAngle,
                speed,
                confidence,
                sourceTimestampMs: _nowMs,
                receivedTimestampMs: _nowMs,
                sequenceNumber: _nextSequenceNumber++);
        }

        private static float Normalize(float degrees)
        {
            var result = degrees % 360f;
            return result < 0f ? result + 360f : result;
        }
    }
}
