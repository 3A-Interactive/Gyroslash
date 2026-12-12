using System;
using System.Collections.Generic;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    public class DefenseMappingTests
    {
        [TestCase(AttackDirectionSector.East, DefenseAction.GuardLeft)]
        [TestCase(AttackDirectionSector.NorthEast, DefenseAction.GuardUp)]
        [TestCase(AttackDirectionSector.North, DefenseAction.GuardUp)]
        [TestCase(AttackDirectionSector.NorthWest, DefenseAction.GuardUp)]
        [TestCase(AttackDirectionSector.West, DefenseAction.GuardRight)]
        [TestCase(AttackDirectionSector.SouthWest, DefenseAction.GuardRight)]
        [TestCase(AttackDirectionSector.South, DefenseAction.Dodge)]
        [TestCase(AttackDirectionSector.SouthEast, DefenseAction.GuardLeft)]
        public void MvpDefault_MatchesAdr0003Table(AttackDirectionSector sector, DefenseAction expected)
        {
            Assert.That(DefenseMapping.MvpDefault.ActionFor(sector), Is.EqualTo(expected));
        }

        [Test]
        public void MvpDefault_AttackFromScreenRight_IsGuardedWithEnemysLeft()
        {
            var sector = SectorClassifier.Classify(0f);

            Assert.That(DefenseMapping.MvpDefault.ActionFor(sector), Is.EqualTo(DefenseAction.GuardLeft));
        }

        [Test]
        public void GivenTableMissingASector_IsRejected()
        {
            var incomplete = new Dictionary<AttackDirectionSector, DefenseAction>
            {
                { AttackDirectionSector.East, DefenseAction.GuardLeft }
            };

            Assert.Throws<ArgumentException>(() => new DefenseMapping(incomplete));
        }

        [Test]
        public void GivenNullTable_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new DefenseMapping(null));
        }
    }
}
