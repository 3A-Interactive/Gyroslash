using System;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Domain
{
    public class CombatResultTests
    {
        [Test]
        public void GivenValidValues_ExposesThemUnchanged()
        {
            var result = new CombatResult(42, CombatOutcome.Blocked);

            Assert.That(result.AttackId, Is.EqualTo(42));
            Assert.That(result.Outcome, Is.EqualTo(CombatOutcome.Blocked));
        }

        [Test]
        public void GivenUndefinedOutcome_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CombatResult(42, (CombatOutcome)99));
        }
    }
}
