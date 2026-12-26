using System;
using UnityEngine;

namespace Gyroslash.Round
{
    public static class AudioPreferences
    {
        private const string VolumeKey = "Gyroslash.MasterVolume";
        private const string MutedKey = "Gyroslash.Muted";
        private const string AmbienceVolumeKey = "Gyroslash.AmbienceVolume";
        private const string MusicVolumeKey = "Gyroslash.MusicVolume";
        private const string UiSoundsKey = "Gyroslash.UiSounds";

        private static bool _loaded;

        public static float Volume { get; private set; } = 1f;
        public static bool Muted { get; private set; }
        public static float AmbienceVolume { get; private set; } = 0.75f;
        public static float MusicVolume { get; private set; } = 0.7f;
        public static bool UiSoundsEnabled { get; private set; } = true;
        public static float EffectiveVolume => Muted ? 0f : Volume;

        public static event Action Changed;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            Muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
            AmbienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceVolumeKey, 0.75f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f));
            UiSoundsEnabled = PlayerPrefs.GetInt(UiSoundsKey, 1) != 0;
            Apply();
        }

        public static void SetVolume(float value)
        {
            EnsureLoaded();
            Volume = Mathf.Clamp01(value);
            if (Volume > 0.001f) Muted = false;
            Save();
            Apply();
            Changed?.Invoke();
        }

        public static void SetMuted(bool muted)
        {
            EnsureLoaded();
            if (Muted == muted) return;
            Muted = muted;
            if (!Muted && Volume <= 0.001f) Volume = 0.5f;
            Save();
            Apply();
            Changed?.Invoke();
        }

        public static void ToggleMute()
        {
            EnsureLoaded();
            Muted = !Muted;
            if (!Muted && Volume <= 0.001f) Volume = 0.5f;
            Save();
            Apply();
            Changed?.Invoke();
        }

        public static void SetAmbienceVolume(float value)
        {
            EnsureLoaded();
            AmbienceVolume = Mathf.Clamp01(value);
            Save();
            Changed?.Invoke();
        }

        public static void SetMusicVolume(float value)
        {
            EnsureLoaded();
            MusicVolume = Mathf.Clamp01(value);
            Save();
            Changed?.Invoke();
        }

        public static void SetUiSoundsEnabled(bool enabled)
        {
            EnsureLoaded();
            if (UiSoundsEnabled == enabled) return;
            UiSoundsEnabled = enabled;
            Save();
            Changed?.Invoke();
        }

        public static void ToggleUiSounds()
        {
            EnsureLoaded();
            UiSoundsEnabled = !UiSoundsEnabled;
            Save();
            Changed?.Invoke();
        }

        public static void ResetDefaults()
        {
            EnsureLoaded();
            Volume = 1f;
            Muted = false;
            AmbienceVolume = 0.75f;
            MusicVolume = 0.7f;
            UiSoundsEnabled = true;
            Save();
            Apply();
            Changed?.Invoke();
        }

        private static void Save()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
            PlayerPrefs.SetFloat(AmbienceVolumeKey, AmbienceVolume);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            PlayerPrefs.SetInt(UiSoundsKey, UiSoundsEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void Apply()
        {
            AudioListener.volume = EffectiveVolume;
        }
    }
}
