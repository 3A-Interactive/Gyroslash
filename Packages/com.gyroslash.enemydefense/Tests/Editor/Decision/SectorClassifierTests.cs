using System;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    public class SectorClassifierTests
    {
        [TestCase(0f, AttackDirectionSector.East)]
        [TestCase(45f, AttackDirectionSector.NorthEast)]
        [TestCase(90f, AttackDirectionSector.North)]
        [TestCase(135f, AttackDirectionSector.NorthWest)]
        [TestCase(180f, AttackDirectionSector.West)]
        [TestCase(225f, AttackDirectionSector.SouthWest)]
        [TestCase(270f, AttackDirectionSector.South)]
        [TestCase(315f, AttackDirectionSector.SouthEast)]
        public void GivenSectorCenter_ReturnsThatSector(float angle, AttackDirectionSector expected)
        {
            Assert.That(SectorClassifier.Classify(angle), Is.EqualTo(expected));
        }

        [TestCase(22.49f, AttackDirectionSector.East)]
        [TestCase(22.5f, AttackDirectionSector.NorthEast)]
        [TestCase(67.49f, AttackDirectionSector.NorthEast)]
        [TestCase(67.5f, AttackDirectionSector.North)]
        [TestCase(337.49f, AttackDirectionSector.SouthEast)]
        [TestCase(337.5f, AttackDirectionSector.East)]
        [TestCase(359.99f, AttackDirectionSector.East)]
        public void GivenAngleAroundBoundary_BoundaryBelongsToCounterClockwiseSector(float angle, AttackDirectionSector expected)
        {
            Assert.That(SectorClassifier.Classify(angle), Is.EqualTo(expected));
        }

        [TestCase(-90f, AttackDirectionSector.South)]
        [TestCase(450f, AttackDirectionSector.North)]
        [TestCase(720f, AttackDirectionSector.East)]
        [TestCase(-0.0001f, AttackDirectionSector.East)]
        public void GivenAngleOutsideZeroTo360_IsNormalizedFirst(float angle, AttackDirectionSector expected)
        {
            Assert.That(SectorClassifier.Classify(angle), Is.EqualTo(expected));
        }

        [TestCase(-0.0001f)]
        [TestCase(-360f)]
        [TestCase(1080f)]
        public void Normalize_AlwaysReturnsZeroTo360(float angle)
        {
            var normalized = SectorClassifier.Normalize(angle);

            Assert.That(normalized, Is.GreaterThanOrEqualTo(0f).And.LessThan(360f));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void GivenNonFiniteAngle_Throws(float angle)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SectorClassifier.Classify(angle));
        }

        [Test]
        public void CenterOf_IsSectorIndexTimes45()
        {
            Assert.That(SectorClassifier.CenterOf(AttackDirectionSector.SouthWest), Is.EqualTo(225f));
        }
    }
}
