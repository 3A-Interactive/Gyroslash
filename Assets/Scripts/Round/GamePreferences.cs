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

    /// <summary>Direct: kılıç telefonu hep birebir takip eder. Swing: saldırı algılanınca o yönde hazır savurma oynar.</summary>
    public enum SwordMode
    {
        Direct = 0,
        Swing = 1
    }

    public static class GamePreferences
    {
        private const string DurationKey = "Gyroslash.RoundDuration";
        private const string DifficultyKey = "Gyroslash.Difficulty";
        private const string MouseSensitivityKey = "Gyroslash.MouseSensitivity";
        private const string MouseSensitivityFloatKey = "Gyroslash.MouseSensitivityFloat";
        private const string FullscreenKey = "Gyroslash.Fullscreen";
        private const string VSyncKey = "Gyroslash.VSync";
        private const string TargetFpsKey = "Gyroslash.TargetFps";
        private const string SwordModeKey = "Gyroslash.SwordMode";
        private const string LeftHandedKey = "Gyroslash.LeftHanded";
        private const string ImpactShakeKey = "Gyroslash.ImpactShake";
        private const string PhoneVibrationKey = "Gyroslash.PhoneVibration";

        private static readonly int[] DurationChoices = { 45, 60, 90 };
        private static readonly int[] TargetFpsChoices = { 0, 60, 120, 144 };

        private static bool _loaded;
        private static Career _career;

        public static int RoundDurationSeconds { get; private set; } = 60;
        public static DifficultyPreset Difficulty { get; private set; } = DifficultyPreset.Warrior;
        public static int MouseSensitivityLevel { get; private set; } = 1;
        public static float MouseSensitivity { get; private set; } = 0.30f;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSyncEnabled { get; private set; } = true;
        public static int TargetFrameRate { get; private set; }
        public static SwordMode SwordMode { get; private set; } = SwordMode.Direct;
        /// <summary>Solak: kılıç sol elde durur.</summary>
        public static bool LeftHanded { get; private set; }
        /// <summary>Vuruş duraklaması ve kamera itmesi.</summary>
        public static bool ImpactShakeEnabled { get; private set; } = true;
        /// <summary>Vuruşlarda telefonun titremesi.</summary>
        public static bool PhoneVibrationEnabled { get; private set; } = true;
        /// <summary>Kalıcı ilerleme: rütbe, şan, görev, rekorlar.</summary>
        public static Career Career
        {
            get
            {
                EnsureLoaded();
                return _career;
            }
        }
        public static int BestScore => Career.Data.bestScore;
        public static int BestRound => Career.Data.bestRound;
        public static int TotalDefeats => Career.Data.totalDefeats;

        public static float MouseSensitivityValue => MouseSensitivity;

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
            if (PlayerPrefs.HasKey(MouseSensitivityFloatKey))
                MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MouseSensitivityFloatKey, 0.30f), 0.10f, 0.60f);
            else
                MouseSensitivity = MouseSensitivityLevel == 0 ? 0.18f : MouseSensitivityLevel == 2 ? 0.48f : 0.30f;
            Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
            VSyncEnabled = PlayerPrefs.GetInt(VSyncKey, 1) != 0;
            var fps = PlayerPrefs.GetInt(TargetFpsKey, 0);
            TargetFrameRate = System.Array.IndexOf(TargetFpsChoices, fps) >= 0 ? fps : 0;
            SwordMode = PlayerPrefs.GetInt(SwordModeKey, 0) == (int)SwordMode.Swing ? SwordMode.Swing : SwordMode.Direct;
            LeftHanded = PlayerPrefs.GetInt(LeftHandedKey, 0) != 0;
            ImpactShakeEnabled = PlayerPrefs.GetInt(ImpactShakeKey, 1) != 0;
            PhoneVibrationEnabled = PlayerPrefs.GetInt(PhoneVibrationKey, 1) != 0;
            _career = CareerStore.Load();
            ApplyDisplaySettings();
        }

        public static void CycleDuration()
        {
            StepDuration(1);
        }

        public static void StepDuration(int delta)
        {
            EnsureLoaded();
            var idx = System.Array.IndexOf(DurationChoices, RoundDurationSeconds);
            if (idx < 0) idx = 1;
            idx = (idx + delta % DurationChoices.Length + DurationChoices.Length) % DurationChoices.Length;
            RoundDurationSeconds = DurationChoices[idx];
            PlayerPrefs.SetInt(DurationKey, RoundDurationSeconds);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void CycleDifficulty()
        {
            StepDifficulty(1);
        }

        public static void StepDifficulty(int delta)
        {
            EnsureLoaded();
            var val = ((int)Difficulty + delta % 3 + 3) % 3;
            Difficulty = (DifficultyPreset)val;
            PlayerPrefs.SetInt(DifficultyKey, (int)Difficulty);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void CycleMouseSensitivity()
        {
            EnsureLoaded();
            MouseSensitivityLevel = (MouseSensitivityLevel + 1) % 3;
            MouseSensitivity = MouseSensitivityLevel == 0 ? 0.18f : MouseSensitivityLevel == 2 ? 0.48f : 0.30f;
            PlayerPrefs.SetInt(MouseSensitivityKey, MouseSensitivityLevel);
            PlayerPrefs.SetFloat(MouseSensitivityFloatKey, MouseSensitivity);
            PlayerPrefs.Save();
            ApplyMouseSensitivity();
            Changed?.Invoke();
        }

        public static void SetMouseSensitivity(float value)
        {
            EnsureLoaded();
            MouseSensitivity = Mathf.Clamp(value, 0.10f, 0.60f);
            MouseSensitivityLevel = MouseSensitivity < 0.24f ? 0 : MouseSensitivity > 0.39f ? 2 : 1;
            PlayerPrefs.SetInt(MouseSensitivityKey, MouseSensitivityLevel);
            PlayerPrefs.SetFloat(MouseSensitivityFloatKey, MouseSensitivity);
            PlayerPrefs.Save();
            ApplyMouseSensitivity();
            Changed?.Invoke();
        }

        public static void ToggleSwordMode()
        {
            EnsureLoaded();
            SwordMode = SwordMode == SwordMode.Direct ? SwordMode.Swing : SwordMode.Direct;
            PlayerPrefs.SetInt(SwordModeKey, (int)SwordMode);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static string SwordModeLabel()
        {
            EnsureLoaded();
            return SwordMode == SwordMode.Swing ? "Savurma" : "Birebir";
        }

        public static void ToggleSwordHand()
        {
            EnsureLoaded();
            LeftHanded = !LeftHanded;
            PlayerPrefs.SetInt(LeftHandedKey, LeftHanded ? 1 : 0);
            PlayerPrefs.Save();
            ApplySwordHand();
            Changed?.Invoke();
        }

        public static void ApplySwordHand()
        {
            EnsureLoaded();
            var sword = UnityEngine.Object.FindAnyObjectByType<SwordController>();
            if (sword != null) sword.leftHanded = LeftHanded;
        }

        public static void ToggleImpactShake()
        {
            EnsureLoaded();
            ImpactShakeEnabled = !ImpactShakeEnabled;
            PlayerPrefs.SetInt(ImpactShakeKey, ImpactShakeEnabled ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void TogglePhoneVibration()
        {
            EnsureLoaded();
            PhoneVibrationEnabled = !PhoneVibrationEnabled;
            PlayerPrefs.SetInt(PhoneVibrationKey, PhoneVibrationEnabled ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void SetFullscreen(bool enabled)
        {
            EnsureLoaded();
            Fullscreen = enabled;
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplaySettings();
            Changed?.Invoke();
        }

        public static void SetVSync(bool enabled)
        {
            EnsureLoaded();
            VSyncEnabled = enabled;
            PlayerPrefs.SetInt(VSyncKey, VSyncEnabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplaySettings();
            Changed?.Invoke();
        }

        public static void StepTargetFrameRate(int delta)
        {
            EnsureLoaded();
            var idx = System.Array.IndexOf(TargetFpsChoices, TargetFrameRate);
            if (idx < 0) idx = 0;
            idx = (idx + delta % TargetFpsChoices.Length + TargetFpsChoices.Length) % TargetFpsChoices.Length;
            TargetFrameRate = TargetFpsChoices[idx];
            PlayerPrefs.SetInt(TargetFpsKey, TargetFrameRate);
            PlayerPrefs.Save();
            ApplyDisplaySettings();
            Changed?.Invoke();
        }

        public static string TargetFrameRateLabel()
        {
            EnsureLoaded();
            return TargetFrameRate <= 0 ? "Sınırsız" : $"{TargetFrameRate} FPS";
        }

        public static void ApplyDisplaySettings()
        {
            Screen.fullScreen = Fullscreen;
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            Application.targetFrameRate = TargetFrameRate <= 0 ? -1 : TargetFrameRate;
        }

        public static void ResetRecords()
        {
            EnsureLoaded();
            _career = new Career(new CareerData());
            CareerStore.Save(_career);
            Changed?.Invoke();
        }

        public static void ResetAllDefaults()
        {
            EnsureLoaded();
            RoundDurationSeconds = 60;
            Difficulty = DifficultyPreset.Warrior;
            MouseSensitivityLevel = 1;
            MouseSensitivity = 0.30f;
            VSyncEnabled = true;
            TargetFrameRate = 0;
            SwordMode = SwordMode.Direct;
            LeftHanded = false;
            ImpactShakeEnabled = true;
            PhoneVibrationEnabled = true;
            PlayerPrefs.SetInt(LeftHandedKey, 0);
            PlayerPrefs.SetInt(SwordModeKey, (int)SwordMode);
            PlayerPrefs.SetInt(ImpactShakeKey, 1);
            PlayerPrefs.SetInt(PhoneVibrationKey, 1);
            PlayerPrefs.SetInt(DurationKey, RoundDurationSeconds);
            PlayerPrefs.SetInt(DifficultyKey, (int)Difficulty);
            PlayerPrefs.SetInt(MouseSensitivityKey, MouseSensitivityLevel);
            PlayerPrefs.SetFloat(MouseSensitivityFloatKey, MouseSensitivity);
            PlayerPrefs.SetInt(VSyncKey, 1);
            PlayerPrefs.SetInt(TargetFpsKey, 0);
            PlayerPrefs.Save();
            ApplyMouseSensitivity();
            ApplySwordHand();
            ApplyDisplaySettings();
            AudioPreferences.ResetDefaults();
            Changed?.Invoke();
        }

        public static string DifficultyShortLabel(DifficultyPreset preset)
        {
            switch (preset)
            {
                case DifficultyPreset.Apprentice: return "Çırak";
                case DifficultyPreset.Champion: return "Şampiyon";
                default: return "Savaşçı";
            }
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

        /// <summary>
        /// Düşmanın temel tepkisini ayarlar. pressure 0 = koşunun başı, 1 = en zor hali. EnemyProfile bunun
        /// üstüne tip ve dalga çarpanı koyduğu için aralık bilerek dar.
        /// </summary>
        public static void ApplyDifficultyToDefense(EnemyDefenseLink defense, float pressure)
        {
            if (defense == null) return;
            EnsureLoaded();
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice:
                    Configure(120, 105, 65, 50, 0.55f, 0.65f);
                    break;
                case DifficultyPreset.Champion:
                    Configure(75, 65, 25, 15, 0.80f, 0.85f);
                    break;
                default:
                    Configure(95, 80, 45, 30, 0.70f, 0.80f);
                    break;
            }

            void Configure(int reaction, int reactionHard, int prepared, int preparedHard, float ratio, float ratioHard)
            {
                defense.ConfigureDifficulty(
                    RunDirector.Scale(reaction, reactionHard, pressure),
                    RunDirector.Scale(prepared, preparedHard, pressure),
                    Mathf.Lerp(ratio, ratioHard, pressure));
            }
        }

        public static void ApplyTo(RoundSettings settings)
        {
            if (settings == null) return;
            EnsureLoaded();
            settings.durationSeconds = RoundDurationSeconds;
            settings.enemyHealthStepPerRound = 10;
            switch (Difficulty)
            {
                case DifficultyPreset.Apprentice:
                    settings.enemyMaxHealth = 80;
                    settings.enemyDamageScale = 0.75f;
                    settings.enemyMaxHealthCap = 160;
                    break;
                case DifficultyPreset.Champion:
                    settings.enemyMaxHealth = 140;
                    settings.enemyDamageScale = 1.3f;
                    settings.enemyMaxHealthCap = 240;
                    break;
                default:
                    settings.enemyMaxHealth = 100;
                    settings.enemyDamageScale = 1f;
                    settings.enemyMaxHealthCap = 200;
                    break;
            }
        }

        /// <summary>Biten koşuyu kariyere işler ve kaydeder. Zor seviye daha çok şan verir.</summary>
        public static RunSummary RecordRun(RoundModel run)
        {
            var multiplier = Difficulty == DifficultyPreset.Champion ? 1.5f : Difficulty == DifficultyPreset.Apprentice ? 0.75f : 1f;
            var summary = Career.FinishRun(run, multiplier);
            CareerStore.Save(_career);
            Changed?.Invoke();
            return summary;
        }
    }
}
