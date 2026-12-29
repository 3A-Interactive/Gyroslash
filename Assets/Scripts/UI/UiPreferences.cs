using System;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Sadece arayüzü ilgilendiren kayıtlı tercihler.</summary>
    public static class UiPreferences
    {
        private const string HudSizeKey = "Gyroslash.HudSize";
        private const string SwordPointerKey = "Gyroslash.SwordPointer";
        private const string TutorialSeenKey = "Gyroslash.TutorialSeen";
        private const string LessonsKey = "Gyroslash.Lessons";

        private static readonly float[] HudScales = { 1f, 1.1f, 1.2f };
        private static readonly string[] HudLabels = { "Normal", "Büyük", "Çok Büyük" };

        private static bool _loaded;
        private static int _hudSize;
        private static bool _swordPointer = true;
        private static bool _tutorialSeen;
        private static int _lessons;

        public static event Action Changed;

        public static int HudSizeCount => HudScales.Length;
        public static int HudSize { get { EnsureLoaded(); return _hudSize; } }
        public static string HudSizeLabel => HudLabels[HudSize];

        /// <summary>Menülerde telefonla düğme seçme.</summary>
        public static bool SwordPointer { get { EnsureLoaded(); return _swordPointer; } }

        public static bool TutorialSeen { get { EnsureLoaded(); return _tutorialSeen; } }

        /// <summary>Dövüşte öğrenilen hareketler, bkz. FightLessons.Learned.</summary>
        public static int Lessons { get { EnsureLoaded(); return _lessons; } }

        public static void SaveLessons(int learned)
        {
            if (Lessons == learned) return;
            _lessons = learned;
            Save();
        }

        public static void StepHudSize(int delta)
        {
            _hudSize = (HudSize + delta + HudScales.Length) % HudScales.Length;
            Save();
        }

        public static void ToggleSwordPointer()
        {
            _swordPointer = !SwordPointer;
            Save();
        }

        public static void MarkTutorialSeen()
        {
            if (TutorialSeen) return;
            _tutorialSeen = true;
            Save();
        }

        public static void ResetDefaults()
        {
            EnsureLoaded();
            _hudSize = 0;
            _swordPointer = true;
            Save();
        }

        /// <summary>Oyun içi göstergeleri oyuncunun seçtiği boyuta getirir. 1920x1080'e göre dizilmiş canvas'lar için.</summary>
        public static void ApplyHudScale(CanvasScaler scaler)
        {
            if (scaler != null) scaler.referenceResolution = new Vector2(1920f, 1080f) / HudScales[HudSize];
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _hudSize = Mathf.Clamp(PlayerPrefs.GetInt(HudSizeKey, 0), 0, HudScales.Length - 1);
            _swordPointer = PlayerPrefs.GetInt(SwordPointerKey, 1) != 0;
            _tutorialSeen = PlayerPrefs.GetInt(TutorialSeenKey, 0) != 0;
            _lessons = PlayerPrefs.GetInt(LessonsKey, 0);
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(HudSizeKey, _hudSize);
            PlayerPrefs.SetInt(SwordPointerKey, _swordPointer ? 1 : 0);
            PlayerPrefs.SetInt(TutorialSeenKey, _tutorialSeen ? 1 : 0);
            PlayerPrefs.SetInt(LessonsKey, _lessons);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
