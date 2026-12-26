using EnemyDefense.Combatants;
using EnemyDefense.Domain;
using NUnit.Framework;

namespace EnemyDefense.Tests.Combatants
{
    public class GuardStaminaTests
    {
        private static int BlocksUntilBreak(GuardStamina guard, params AttackDirectionSector[] pattern)
        {
            for (var i = 0; i < 100; i++)
                if (guard.Block(pattern[i % pattern.Length], 0.5f)) return i + 1;
            return int.MaxValue;
        }

        [Test]
        public void VariedAttacksBreakGuardFasterThanSpam()
        {
            var spam = BlocksUntilBreak(new GuardStamina(100f, 2f), AttackDirectionSector.North);
            var varied = BlocksUntilBreak(new GuardStamina(100f, 2f), AttackDirectionSector.North, AttackDirectionSector.East);

            Assert.That(varied, Is.LessThan(spam));
            Assert.That(spam, Is.LessThan(int.MaxValue), "Tek yöne vuran da eninde sonunda gardı kırmalı.");
        }

        [Test]
        public void FasterBlowCostsMore()
        {
            var slow = new GuardStamina(100f, 2f);
            var fast = new GuardStamina(100f, 2f);
            slow.Block(AttackDirectionSector.North, 0f);
            fast.Block(AttackDirectionSector.North, 1f);
            Assert.That(fast.Current, Is.LessThan(slow.Current));
        }

        [Test]
        public void BrokenGuard_RecoversFullAfterDuration_AndCannotBreakTwice()
        {
            var guard = new GuardStamina(50f, 2f);
            Assert.That(guard.Drain(60f), Is.True);
            Assert.That(guard.Drain(60f), Is.False);

            guard.Tick(1.9f);
            Assert.That(guard.IsBroken, Is.True);
            guard.Tick(0.2f);
            Assert.That(guard.IsBroken, Is.False);
            Assert.That(guard.Fraction, Is.EqualTo(1f));
        }

        [Test]
        public void RegenWaitsAfterBlock_AndStopsAtMax()
        {
            var guard = new GuardStamina(100f, 2f);
            guard.Drain(30f);
            guard.Tick(GuardStamina.RegenDelaySeconds);
            Assert.That(guard.Current, Is.EqualTo(70f).Within(0.001f));
            guard.Tick(1f);
            Assert.That(guard.Current, Is.EqualTo(70f + GuardStamina.RegenPerSecond).Within(0.001f));
            guard.Tick(100f);
            Assert.That(guard.Current, Is.EqualTo(100f));
        }
    }
}
