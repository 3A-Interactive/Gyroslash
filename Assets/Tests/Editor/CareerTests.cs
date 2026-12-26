using EnemyDefense.Domain;
using Gyroslash.Round;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class CareerTests
    {
        private static RoundModel RunWithKills(int kills)
        {
            var settings = new RoundSettings();
            var run = new RoundModel(settings);
            run.StartRun(RunDirector.PlanFor(1, settings));
            for (var round = 1; run.Totals.Defeats < kills;)
            {
                while (!run.Resolve(CombatOutcome.Hit)) { }
                if (run.TargetReached) run.StartNextRound(RunDirector.PlanFor(++round, settings));
                else run.Respawn();
            }
            return run;
        }

        [Test]
        public void FinishRun_RecordsBest_AndGivesGlory()
        {
            var career = new Career(new CareerData());
            var run = RunWithKills(1);
            var summary = career.FinishRun(run, 1f);

            Assert.IsTrue(summary.NewRecord);
            Assert.AreEqual(run.Score, career.Data.bestScore);
            Assert.AreEqual(run.Score / 100, summary.GloryGained);
            Assert.AreEqual(summary.GloryGained, career.Glory);
            Assert.IsNull(summary.CompletedMission);
        }

        [Test]
        public void CompletingMission_PaysReward_AndMovesOn()
        {
            var career = new Career(new CareerData());
            var mission = career.CurrentMission;
            var summary = career.FinishRun(RunWithKills(mission.Target), 1f);
            Assert.AreSame(mission, summary.CompletedMission);
            Assert.AreNotSame(mission, career.CurrentMission);
            Assert.AreEqual(summary.Score / 100 + mission.Reward, summary.GloryGained);
        }

        [Test]
        public void CumulativeMission_KeepsProgressBetweenRuns()
        {
            // 6: "Toplam 30 düşman düşür"
            var career = new Career(new CareerData { missionIndex = 6 });
            Assert.IsTrue(career.CurrentMission.Cumulative);
            career.FinishRun(RunWithKills(2), 1f);
            career.FinishRun(RunWithKills(3), 1f);
            Assert.AreEqual(5, career.MissionProgress(null));
        }

        [Test]
        public void Rank_FollowsGlory()
        {
            Assert.AreEqual(0, new Career(new CareerData { glory = 99 }).Rank);
            Assert.AreEqual(1, new Career(new CareerData { glory = 100 }).Rank);
            var top = new Career(new CareerData { glory = 999999 });
            Assert.IsTrue(top.IsMaxRank);
            Assert.AreEqual(1f, top.RankProgress);
        }

        [Test]
        public void Save_RoundTrips_AndBrokenSaveStartsFresh()
        {
            var json = JsonUtility.ToJson(new CareerData { glory = 42, missionIndex = 3 });
            Assert.AreEqual(42, CareerStore.Parse(json).glory);
            Assert.AreEqual(3, CareerStore.Parse(json).missionIndex);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Kayıt okunamadı"));
            Assert.AreEqual(0, CareerStore.Parse("{bozuk").glory);
            Assert.AreEqual(0, CareerStore.Parse("").glory);
        }
    }

    public class SwingChoiceTests
    {
        private const float Dt = 0.02f;

        private static bool Hold(SwingChoice choice, Vector2 velocity, float seconds)
        {
            for (var t = 0f; t < seconds; t += Dt)
                if (choice.Step(velocity, Dt)) return true;
            return false;
        }

        [Test]
        public void SwingThenCalm_ConfirmsDirection()
        {
            var choice = new SwingChoice(1f, 1f);
            Hold(choice, Vector2.zero, 1.2f);
            Hold(choice, new Vector2(-10f, 1f), 0.1f);
            Assert.AreEqual(SwingDirection.Left, choice.Highlighted);
            Assert.IsTrue(Hold(choice, Vector2.zero, 1.2f));
        }

        [Test]
        public void FollowThroughOfLastHit_IsIgnored()
        {
            var choice = new SwingChoice(1f, 1f);
            Hold(choice, new Vector2(10f, 0f), 0.5f);
            Assert.IsFalse(Hold(choice, Vector2.zero, 3f));
            Assert.AreEqual(SwingDirection.None, choice.Highlighted);
        }

        [Test]
        public void NewSwing_ChangesChoice_BeforeConfirm()
        {
            var choice = new SwingChoice(0f, 1f);
            Hold(choice, Vector2.zero, 0.5f);
            Hold(choice, new Vector2(10f, 0f), 0.1f);
            Hold(choice, Vector2.zero, 0.5f);
            Hold(choice, new Vector2(0f, 10f), 0.1f);
            Assert.AreEqual(SwingDirection.Up, choice.Highlighted);
        }
    }
}
