using System;
using Gyroslash.Combat;
using Gyroslash.Phone;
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
        private const string MouseSensitivityKey = "Gyroslash.MouseSensitivity";

        private static bool _loaded;

        public static int RoundDurationSeconds { get; private set; } = 60;
        public static DifficultyPreset Difficulty { get; private set; } = DifficultyPreset.Warrior;
        public static int MouseSensitivityLevel { get; private set; } = 1;
        public static int BestScore { get; private set; }
        public static int BestRound { get; private set; }
        public static int TotalDefeats { get; private set; }

        public static float MouseSensitivityValue =>
            MouseSensitivityLevel == 0 ? 0.18f : MouseSensitivityLevel == 2 ? 0.48f : 0.30f;

        public static event Action Changed;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var duration = PlayerPrefs.GetInt(DurationKey, 60);
            RoundDurationSeconds = duration == 45 || duration == 60 || duration == 90 ? duration : 60;
            var diff = PlayerPrefs.GetInt(DifficultyKey, (int)DifficultyPreset.Warrior);
            Difficulty = Enum.IsDefined(typeof(DifficultyPreset), diff) ? (DifficultyPreset)diff : DifficultyPreset.Warrior;
            var sens = PlayerPrefs.GetInt(MouseSensitivityKey, 1);
            MouseSensitivityLevel = Mathf.Clamp(sens, 0, 2);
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

        public static void CycleMouseSensitivity()
        {
            EnsureLoaded();
            MouseSensitivityLevel = (MouseSensitivityLevel + 1) % 3;
            PlayerPrefs.SetInt(MouseSensitivityKey, MouseSensitivityLevel);
            PlayerPrefs.Save();
            ApplyMouseSensitivity();
            Changed?.Invoke();
        }

        public static string MouseSensitivityLabel()
        {
            EnsureLoaded();
            switch (MouseSensitivityLevel)
            {
                case 0: return "Düşük (0,18)";
                case 2: return "Yüksek (0,48)";
                default: return "Orta (0,30)";
            }
        }

        public static string DifficultyLabel(DifficultyPreset preset)
        {
            switch (preset)
            {
                case DifficultyPreset.Apprentice: return "Çırak (Kolay · 80 Can)";
                case DifficultyPreset.Champion: return "Şampiyon (Zor · 140 Can)";
                default: return "Savaşçı (Orta · 100 Can)";
            }
        }

        public static float ParryWindowSeconds(int roundNumber)
        {
            EnsureLoaded();
            var step = Mathf.Max(0, roundNumber - 1) * 0.05f;
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice: return Mathf.Max(1.40f, 1.85f - step);
                case DifficultyPreset.Champion: return Mathf.Max(1.05f, 1.35f - step);
                default: return Mathf.Max(1.20f, 1.60f - step);
            }
        }

        public static float ParryCooldownSeconds(int roundNumber)
        {
            EnsureLoaded();
            var step = Mathf.Max(0, roundNumber - 1) * 0.15f;
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice: return Mathf.Max(3.6f, 5.8f - step);
                case DifficultyPreset.Champion: return Mathf.Max(2.8f, 3.6f - step);
                default: return Mathf.Max(3.2f, 4.6f - step);
            }
        }

        public static float ParryPeriodicSeconds(int roundNumber)
        {
            EnsureLoaded();
            var step = Mathf.Max(0, roundNumber - 1) * 0.25f;
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice: return Mathf.Max(6.2f, 9.5f - step);
                case DifficultyPreset.Champion: return Mathf.Max(4.8f, 6.5f - step);
                default: return Mathf.Max(5.2f, 8.0f - step);
            }
        }

        public static void ApplyMouseSensitivity()
        {
            EnsureLoaded();
            var fakePhone = UnityEngine.Object.FindAnyObjectByType<FakePhone>();
            if (fakePhone != null)
                fakePhone.mouseSensitivity = MouseSensitivityValue;
        }

        public static void ApplyDifficultyToDefense(EnemyDefenseLink defense)
        {
            if (defense == null) return;
            EnsureLoaded();
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice:
                    defense.ConfigureDifficulty(120, 65, 0.55f);
                    break;
                case DifficultyPreset.Champion:
                    defense.ConfigureDifficulty(75, 25, 0.80f);
                    break;
                default:
                    defense.ConfigureDifficulty(95, 45, 0.70f);
                    break;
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
