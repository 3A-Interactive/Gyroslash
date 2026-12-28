using System;
using UnityEngine;

namespace Gyroslash.Story
{
    /// <summary>
    /// Açık hikâye ve kaydı. Her değişiklik kaydedilir; ayrıca uyuyunca ve bölüm başında bir dönüş noktası alınır.
    /// Oyuncu ölürse oyun son dönüş noktasına döner.
    /// </summary>
    public static class StorySession
    {
        private const string SaveKey = "Gyroslash.Story";
        private const string CheckpointKey = "Gyroslash.Story.Checkpoint";

        private static StoryGame _current;

        /// <summary>Başka bir hikâye yüklendi (yeni oyun, dönüş noktası). Ekranlar baştan okumalı.</summary>
        public static event Action Loaded;

        public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

        /// <summary>Açık hikâye; yoksa kayıttan yükler, kayıt da yoksa yeni başlatır.</summary>
        public static StoryGame Current
        {
            get
            {
                if (_current == null) Use(Parse(PlayerPrefs.GetString(SaveKey, string.Empty)));
                return _current;
            }
        }

        public static void StartNew() => Begin(new StoryData());

        /// <summary>Bitmiş hikâyeden sonra ekipmanla daha zor tur.</summary>
        public static void StartNextCycle() => Begin(Current.NextCycle());

        private static void Begin(StoryData data)
        {
            Use(data);
            SaveCheckpoint();
        }

        /// <summary>Uyur ve dönüş noktası kaydeder. Para yetmezse null.</summary>
        public static SleepResult Sleep(Bed bed)
        {
            var result = Current.Sleep(bed);
            if (result != null) SaveCheckpoint();
            return result;
        }

        public static void SaveCheckpoint()
        {
            PlayerPrefs.SetString(CheckpointKey, JsonUtility.ToJson(Current.Data));
            Save();
        }

        /// <summary>Ölünce: son uykuya (ya da bölüm başına) döner, can en az yarım olur. Ölüm sayısı, görülen sahneler ve verilen karar kaybolmaz.</summary>
        public static void LoadCheckpoint()
        {
            var lost = Current.Data;
            var data = Parse(PlayerPrefs.GetString(CheckpointKey, string.Empty));
            data.deaths = lost.deaths + 1;
            data.seenScenes = lost.seenScenes;
            data.sparedMaster = lost.sparedMaster;
            Use(data);
            Current.Recover();
            SaveCheckpoint();
        }

        public static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Current.Data));
            PlayerPrefs.Save();
        }

        private static void Use(StoryData data)
        {
            if (_current != null) _current.Changed -= Save;
            _current = new StoryGame(data);
            _current.Changed += Save;
            Loaded?.Invoke();
        }

        /// <summary>Bozuk ya da boş kayıt oyunu kilitlemesin: okunamazsa yeni hikâye verir.</summary>
        public static StoryData Parse(string json)
        {
            StoryData data = null;
            try
            {
                data = JsonUtility.FromJson<StoryData>(json);
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"[StorySession] Kayıt okunamadı, yeni hikâye başlıyor: {e.Message}");
            }
            if (data == null) return new StoryData();

            data.chapter = Mathf.Clamp(data.chapter, 0, StoryContent.Chapters.Count - 1);
            data.fight = Mathf.Clamp(data.fight, 0, StoryContent.Chapters[data.chapter].Fights.Length - 1);
            if (data.gear == null || data.gear.Length != Shop.Slots.Count) data.gear = new int[Shop.Slots.Count];
            for (var i = 0; i < data.gear.Length; i++)
                data.gear[i] = Mathf.Clamp(data.gear[i], 0, Shop.Levels((GearSlot)i).Count - 1);
            data.gold = Mathf.Max(0, data.gold);
            data.day = Mathf.Max(1, data.day);
            return data;
        }
    }
}
