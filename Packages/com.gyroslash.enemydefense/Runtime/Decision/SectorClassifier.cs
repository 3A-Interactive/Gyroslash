using System;
using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>
    /// Sürekli geliş açısını sekiz sektörden birine çevirir (ADR-0003). Her sektör merkezinin
    /// ±22.5° çevresini kapsar; tam sınır açısı saat yönünün tersindeki sektöre aittir
    /// (22.5° → NorthEast).
    /// </summary>
    /// <remarks>
    /// Karar saldırı başına bir kez verildiği için sınırda titreme oluşmaz; histerezis
    /// gerekmez. Sürekli izleme eklenirse yeniden değerlendirilmelidir.
    /// </remarks>
    public static class SectorClassifier
    {
        public const float SectorWidthDegrees = 45f;
        private const float HalfSectorDegrees = SectorWidthDegrees / 2f;
        private const int SectorCount = 8;

        /// <summary>Açıyı [0, 360) aralığına getirir.</summary>
        public static float Normalize(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees))
                throw new ArgumentOutOfRangeException(nameof(degrees), degrees, "Açı sonlu olmalı.");

            var result = degrees % 360f;
            if (result < 0f)
                result += 360f;
            // Çok küçük negatif değerler yuvarlamayla tam 360'a çıkabilir.
            return result >= 360f ? 0f : result;
        }

        public static AttackDirectionSector Classify(float incomingAngle)
        {
            var angle = Normalize(incomingAngle);
            var index = (int)Math.Floor((angle + HalfSectorDegrees) / SectorWidthDegrees) % SectorCount;
            return (AttackDirectionSector)index;
        }

        public static float CenterOf(AttackDirectionSector sector)
        {
            return (int)sector * SectorWidthDegrees;
        }
    }
}
