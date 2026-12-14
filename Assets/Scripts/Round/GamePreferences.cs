using System;
using UnityEngine;

namespace Gyroslash.Round
{
    public enum DifficultyPreset
    {
        Apprentice = 0,
        Warrior = 1,
        Champion = 2
    }

    public static class GamePreferences
    {
        private const string BestScoreKey = "Gyroslash.BestScore";
        private const string BestRoundKey = "Gyroslash.BestRound";
        private const string TotalDefeatsKey = "Gyroslash.TotalDefeats";
        private const string DurationKey = "Gyroslash.RoundDuration";
        private const string DifficultyKey = "Gyroslash.Difficulty";

        private static bool _loaded;

        public static int RoundDurationSeconds { get; private set; } = 60;
        public static DifficultyPreset Difficulty { get; private set; } = DifficultyPreset.Warrior;
        public static int BestScore { get; private set; }
        public static int BestRound { get; private set; }
        public static int TotalDefeats { get; private set; }

        public static event Action Changed;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var duration = PlayerPrefs.GetInt(DurationKey, 60);
            RoundDurationSeconds = duration == 45 || duration == 60 || duration == 90 ? duration : 60;
            var diff = PlayerPrefs.GetInt(DifficultyKey, (int)DifficultyPreset.Warrior);
            Difficulty = Enum.IsDefined(typeof(DifficultyPreset), diff) ? (DifficultyPreset)diff : DifficultyPreset.Warrior;
            BestScore = Mathf.Max(0, PlayerPrefs.GetInt(BestScoreKey, 0));
            BestRound = Mathf.Max(0, PlayerPrefs.GetInt(BestRoundKey, 0));
            TotalDefeats = Mathf.Max(0, PlayerPrefs.GetInt(TotalDefeatsKey, 0));
        }

        public static void CycleDuration()
        {
            EnsureLoaded();
            RoundDurationSeconds = RoundDurationSeconds == 45 ? 60 : RoundDurationSeconds == 60 ? 90 : 45;
            PlayerPrefs.SetInt(DurationKey, RoundDurationSeconds);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void CycleDifficulty()
        {
            EnsureLoaded();
            Difficulty = Difficulty == DifficultyPreset.Apprentice
                ? DifficultyPreset.Warrior
                : Difficulty == DifficultyPreset.Warrior
                    ? DifficultyPreset.Champion
                    : DifficultyPreset.Apprentice;
            PlayerPrefs.SetInt(DifficultyKey, (int)Difficulty);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static string DifficultyLabel(DifficultyPreset preset)
        {
            switch (preset)
            {
                case DifficultyPreset.Apprentice: return "Çırak (80 Can)";
                case DifficultyPreset.Champion: return "Şampiyon (140 Can)";
                default: return "Savaşçı (100 Can)";
            }
        }

        public static void ApplyTo(RoundSettings settings)
        {
            if (settings == null) return;
            EnsureLoaded();
            settings.durationSeconds = RoundDurationSeconds;
            settings.enemyHealthStepPerRound = 20;
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice:
                    settings.enemyMaxHealth = 80;
                    settings.enemyMaxHealthCap = 160;
                    break;
                case DifficultyPreset.Champion:
                    settings.enemyMaxHealth = 140;
                    settings.enemyMaxHealthCap = 240;
                    break;
                default:
                    settings.enemyMaxHealth = 100;
                    settings.enemyMaxHealthCap = 200;
                    break;
            }
        }

        public static bool RecordRoundResult(int score, int roundNumber, int defeats)
        {
            EnsureLoaded();
            var newRecord = score > BestScore;
            if (newRecord)
            {
                BestScore = score;
                PlayerPrefs.SetInt(BestScoreKey, BestScore);
            }
            if (roundNumber > BestRound)
            {
                BestRound = roundNumber;
                PlayerPrefs.SetInt(BestRoundKey, BestRound);
            }
            if (defeats > 0)
            {
                TotalDefeats += defeats;
                PlayerPrefs.SetInt(TotalDefeatsKey, TotalDefeats);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
            return newRecord;
        }
    }
}
