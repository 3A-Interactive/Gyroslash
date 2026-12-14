using System;
using UnityEngine;

namespace Gyroslash.Round
{
    public static class AudioPreferences
    {
        private const string VolumeKey = "Gyroslash.MasterVolume";
        private const string MutedKey = "Gyroslash.Muted";

        private static bool _loaded;

        public static float Volume { get; private set; } = 1f;
        public static bool Muted { get; private set; }
        public static float EffectiveVolume => Muted ? 0f : Volume;

        public static event Action Changed;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            Muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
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

        public static void ToggleMute()
        {
            EnsureLoaded();
            Muted = !Muted;
            if (!Muted && Volume <= 0.001f) Volume = 0.5f;
            Save();
            Apply();
            Changed?.Invoke();
        }

        private static void Save()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void Apply()
        {
            AudioListener.volume = EffectiveVolume;
        }
    }
}
