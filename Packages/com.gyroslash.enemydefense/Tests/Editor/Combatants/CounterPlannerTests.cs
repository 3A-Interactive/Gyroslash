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
        public void NeverRepeatsDirection()
        {
            var planner = Seeded();
            var last = -1;
            for (var i = 0; i < 500; i++)
            {
                var move = planner.Plan(EnemyProfile.Spearman);
                Assert.That(move.Direction, Is.InRange(0, 6).And.Not.EqualTo(last));
                last = move.Direction;
            }
        }

        [Test]
        public void ComboLength_StaysInsideTheProfile()
        {
            var planner = Seeded();
            for (var kind = 1; kind <= EnemyProfile.KindCount; kind++)
                foreach (var profile in new[] { EnemyProfile.For(kind), EnemyProfile.BossOf(kind) })
                    for (var i = 0; i < 200; i++)
                        Assert.That(planner.Plan(profile).Combo, Is.InRange(profile.MinCombo, profile.MaxCombo));
        }

        [Test]
        public void HammerIsAlwaysHeavy_DaggerNever()
        {
            var planner = Seeded();
            for (var i = 0; i < 100; i++)
            {
                Assert.That(planner.Plan(EnemyProfile.BossOf(5)).Heavy, Is.True);
                Assert.That(planner.Plan(EnemyProfile.Dagger).Heavy, Is.False);
            }
        }

        [Test]
        public void Combo_FollowsTheGivenRule()
        {
            var random = new Random(4);
            var planner = new CounterPlanner(7, () => (float)random.NextDouble() * 0.9999f, (last, next) => next == (last + 3) % 7);
            var direction = planner.Plan(EnemyProfile.Dagger).Direction;
            for (var i = 0; i < 20; i++)
            {
                var next = planner.NextInCombo();
                Assert.That(next, Is.EqualTo((direction + 3) % 7));
                direction = next;
            }
        }

        [Test]
        public void MissedPromptMakesDirectionMoreLikely_ButBounded()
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
