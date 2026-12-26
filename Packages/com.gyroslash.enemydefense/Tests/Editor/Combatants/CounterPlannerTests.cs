using System;
using EnemyDefense.Combatants;
using NUnit.Framework;

namespace EnemyDefense.Tests.Combatants
{
    public class CounterPlannerTests
    {
        private static CounterPlanner Seeded(int seed = 7)
        {
            var random = new Random(seed);
            return new CounterPlanner(7, () => (float)random.NextDouble() * 0.9999f);
        }

        [Test]
        public void NeverRepeatsDirection_AndFeintDiffersFromRealBlow()
        {
            var planner = Seeded();
            var last = -1;
            for (var i = 0; i < 500; i++)
            {
                var move = planner.Plan(EnemyProfile.Champion);
                Assert.That(move.Direction, Is.InRange(0, 6).And.Not.EqualTo(last));
                Assert.That(move.FeintDirection, Is.Not.EqualTo(move.Direction));
                Assert.That(move.IsFeint && move.Chained, Is.False);
                last = move.Direction;
            }
        }

        [Test]
        public void WarriorNeverFeintsOrChains()
        {
            var planner = Seeded();
            for (var i = 0; i < 200; i++)
            {
                var move = planner.Plan(EnemyProfile.Warrior);
                Assert.That(move.IsFeint || move.Chained, Is.False);
            }
        }

        [Test]
        public void FailedParryMakesDirectionMoreLikely_ButBounded()
        {
            var planner = Seeded();
            for (var i = 0; i < 50; i++) planner.Record(2, false);
            Assert.That(planner.WeightOf(2), Is.EqualTo(CounterPlanner.MaxWeight));

            var picked = 0;
            for (var i = 0; i < 1000; i++)
                if (planner.Plan(EnemyProfile.Warrior).Direction == 2) picked++;
            Assert.That(picked, Is.InRange(200, 500), "Zayıf yön sıklaşmalı ama tek seçenek olmamalı.");

            for (var i = 0; i < 20; i++) planner.Record(2, true);
            Assert.That(planner.WeightOf(2), Is.EqualTo(1f));
        }
    }
}
