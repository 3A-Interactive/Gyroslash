using System;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>Diske yazılan kalıcı ilerleme.</summary>
    [Serializable]
    public sealed class CareerData
    {
        public int version = 1;
        public int glory;
        public int bestScore;
        public int bestRound;
        public int totalDefeats;
        public int runs;
        public int bossKills;
        public int missionIndex;
        public int missionProgress;
    }

    public enum MissionStat
    {
        Defeats,
        Parries,
        BossKills,
        RoundReached,
        BestCombo,
        FlawlessRounds,
        Score
    }

    public sealed class Mission
    {
        public Mission(string text, MissionStat stat, int target, int reward, bool cumulative)
        {
            Text = text;
            Stat = stat;
            Target = target;
            Reward = reward;
            Cumulative = cumulative;
        }

        public string Text { get; }
        public MissionStat Stat { get; }
        public int Target { get; }
        /// <summary>Tamamlanınca verilen şan.</summary>
        public int Reward { get; }
        /// <summary>true: koşular arasında birikir. false: tek koşuda yapılmalı.</summary>
        public bool Cumulative { get; }
    }

    /// <summary>Biten koşunun özeti; sonuç ekranı bunu gösterir.</summary>
    public sealed class RunSummary
    {
        public int Score;
        public int RoundReached;
        public int BestCombo;
        public RunTotals Totals;
        public bool NewRecord;
        public int GloryGained;
        public Mission CompletedMission;
        public int RankBefore;
        public int RankAfter;
        public bool RankedUp => RankAfter > RankBefore;
    }

    /// <summary>Kalıcı ilerleme kuralları: şan, rütbe, görev, rekor.</summary>
    public sealed class Career
    {
        private static readonly int[] RankGlory = { 0, 100, 400, 1000, 2500, 6000 };
        private static readonly string[] RankNames = { "Çaylak", "Arenacı", "Kılıç Ustası", "Gladyatör", "Arena Şampiyonu", "Efsane" };

        private static readonly Mission[] Missions =
        {
            new Mission("Bir koşuda 4 düşman düşür", MissionStat.Defeats, 4, 40, false),
            new Mission("Bir koşuda 3 savuşturma yap", MissionStat.Parries, 3, 50, false),
            new Mission("Bir boss devir", MissionStat.BossKills, 1, 80, true),
            new Mission("Kombo x10 yap", MissionStat.BestCombo, 10, 80, false),
            new Mission("Can kaybetmeden 3 raunt bitir", MissionStat.FlawlessRounds, 3, 100, true),
            new Mission("5. raunda ulaş", MissionStat.RoundReached, 5, 120, false),
            new Mission("Toplam 30 düşman düşür", MissionStat.Defeats, 30, 150, true),
            new Mission("Bir koşuda 10 savuşturma yap", MissionStat.Parries, 10, 180, false),
            new Mission("Bir koşuda 50.000 puan topla", MissionStat.Score, 50000, 200, false),
            new Mission("5 boss devir", MissionStat.BossKills, 5, 250, true),
        };

        public Career(CareerData data)
        {
            Data = data ?? new CareerData();
        }

        public CareerData Data { get; }
        public int Rank => RankFor(Data.glory);
        public string RankName => RankNames[Rank];
        public int Glory => Data.glory;
        public bool IsMaxRank => Rank >= RankGlory.Length - 1;
        /// <summary>Sonraki rütbe için gereken toplam şan (en üstteyse şimdiki şan).</summary>
        public int NextRankGlory => IsMaxRank ? Data.glory : RankGlory[Rank + 1];
        /// <summary>Bu rütbeden sonrakine ne kadar yol alındı, 0-1.</summary>
        public float RankProgress => IsMaxRank
            ? 1f
            : (Data.glory - RankGlory[Rank]) / (float)(RankGlory[Rank + 1] - RankGlory[Rank]);

        /// <summary>Sıradaki görev. Liste bitince başa döner.</summary>
        public Mission CurrentMission => Missions[Math.Max(0, Data.missionIndex) % Missions.Length];

        public static string RankNameOf(int rank) => RankNames[Math.Max(0, Math.Min(RankNames.Length - 1, rank))];

        private static int RankFor(int glory)
        {
            var rank = 0;
            for (var i = 1; i < RankGlory.Length; i++)
                if (glory >= RankGlory[i]) rank = i;
            return rank;
        }

        /// <summary>Görevin, sürmekte olan koşu dahil ilerlemesi (hedefi aşmaz).</summary>
        public int MissionProgress(RoundModel run)
        {
            var mission = CurrentMission;
            var value = run != null && run.Totals != null ? StatOf(mission.Stat, run) : 0;
            if (mission.Cumulative) value += Data.missionProgress;
            return Math.Min(mission.Target, value);
        }

        /// <summary>Biten koşuyu işler: rekorlar, şan, görev, rütbe.</summary>
        public RunSummary FinishRun(RoundModel run, float gloryMultiplier)
        {
            var summary = new RunSummary
            {
                Score = run.Score,
                RoundReached = run.RoundNumber,
                BestCombo = run.BestCombo,
                Totals = run.Totals,
                RankBefore = Rank,
                NewRecord = run.Score > Data.bestScore,
            };

            Data.runs++;
            Data.bestScore = Math.Max(Data.bestScore, run.Score);
            Data.bestRound = Math.Max(Data.bestRound, run.RoundNumber);
            Data.totalDefeats += run.Totals.Defeats;
            Data.bossKills += run.Totals.BossKills;

            var glory = (int)Math.Round((run.Score / 100 + run.Totals.RoundsCleared * 20) * Math.Max(0f, gloryMultiplier));
            var mission = CurrentMission;
            var progress = MissionProgress(run);
            if (progress >= mission.Target)
            {
                summary.CompletedMission = mission;
                glory += mission.Reward;
                Data.missionIndex = (Math.Max(0, Data.missionIndex) + 1) % Missions.Length;
                Data.missionProgress = 0;
            }
            else
            {
                Data.missionProgress = mission.Cumulative ? progress : 0;
            }

            Data.glory += glory;
            summary.GloryGained = glory;
            summary.RankAfter = Rank;
            return summary;
        }

        private static int StatOf(MissionStat stat, RoundModel run)
        {
            switch (stat)
            {
                case MissionStat.Defeats: return run.Totals.Defeats;
                case MissionStat.Parries: return run.Totals.Parries;
                case MissionStat.BossKills: return run.Totals.BossKills;
                case MissionStat.RoundReached: return run.RoundNumber;
                case MissionStat.BestCombo: return run.BestCombo;
                case MissionStat.FlawlessRounds: return run.Totals.FlawlessRounds;
                default: return run.Score;
            }
        }
    }

    /// <summary>Career'ı PlayerPrefs'te JSON olarak saklar. Eski sürümün rekorlarını ilk açılışta taşır.</summary>
    public static class CareerStore
    {
        private const string Key = "Gyroslash.Career";

        // Koşu sisteminden önceki kayıt anahtarları.
        private const string OldBestScoreKey = "Gyroslash.BestScore";
        private const string OldBestRoundKey = "Gyroslash.BestRound";
        private const string OldTotalDefeatsKey = "Gyroslash.TotalDefeats";

        public static Career Load()
        {
            if (PlayerPrefs.HasKey(Key))
                return new Career(Parse(PlayerPrefs.GetString(Key)));

            return new Career(new CareerData
            {
                bestScore = Math.Max(0, PlayerPrefs.GetInt(OldBestScoreKey, 0)),
                bestRound = Math.Max(0, PlayerPrefs.GetInt(OldBestRoundKey, 0)),
                totalDefeats = Math.Max(0, PlayerPrefs.GetInt(OldTotalDefeatsKey, 0)),
            });
        }

        public static void Save(Career career)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(career.Data));
            PlayerPrefs.Save();
        }

        /// <summary>Bozuk kayıt oyunu açılmaz hale getirmesin: okunamazsa sıfırdan başlar.</summary>
        public static CareerData Parse(string json)
        {
            CareerData data = null;
            try
            {
                data = JsonUtility.FromJson<CareerData>(json);
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"[Career] Kayıt okunamadı, sıfırdan başlanıyor: {e.Message}");
            }
            if (data == null) return new CareerData();

            data.glory = Math.Max(0, data.glory);
            data.bestScore = Math.Max(0, data.bestScore);
            data.bestRound = Math.Max(0, data.bestRound);
            data.totalDefeats = Math.Max(0, data.totalDefeats);
            data.missionIndex = Math.Max(0, data.missionIndex);
            data.missionProgress = Math.Max(0, data.missionProgress);
            return data;
        }
    }
}
