using System;
using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>Adaptif stratejinin ayarları (docs/DECISIONS.md K8, ADR-0011). Sayılar oyun testiyle ayarlanır.</summary>
    public sealed class AdaptationConfig
    {
        public AdaptationConfig(
            int windowSize,
            int minSamples,
            float minPredictionShare,
            int preparedReactionDelayMs,
            float maxPreparedRatio,
            float frequencyWeight,
            float sequenceWeight,
            int rampDurationMs = 0,
            float rampStartFraction = 0.5f,
            float decayFactor = 0.85f,
            float hitWeight = 0.35f,
            int maxConsecutivePrepared = 3,
            float rhythmBreakMultiplier = 1.8f,
            int lockdownWindowCount = 5,
            int lockdownStreak = 4,
            float dodgeSpeedThreshold = 0f)
        {
            ContractGuard.Positive(windowSize, nameof(windowSize));
            ContractGuard.Positive(minSamples, nameof(minSamples));
            ContractGuard.UnitInterval(minPredictionShare, nameof(minPredictionShare));
            ContractGuard.NonNegative(preparedReactionDelayMs, nameof(preparedReactionDelayMs));
            ContractGuard.UnitInterval(maxPreparedRatio, nameof(maxPreparedRatio));
            ContractGuard.UnitInterval(frequencyWeight, nameof(frequencyWeight));
            ContractGuard.UnitInterval(sequenceWeight, nameof(sequenceWeight));
            ContractGuard.NonNegative(rampDurationMs, nameof(rampDurationMs));
            ContractGuard.UnitInterval(rampStartFraction, nameof(rampStartFraction));
            ContractGuard.UnitInterval(decayFactor, nameof(decayFactor));
            if (decayFactor <= 0f)
                throw new ArgumentOutOfRangeException(nameof(decayFactor), decayFactor, "Değer (0, 1] aralığında olmalı.");
            ContractGuard.UnitInterval(hitWeight, nameof(hitWeight));
            ContractGuard.NonNegative(maxConsecutivePrepared, nameof(maxConsecutivePrepared));
            if (float.IsNaN(rhythmBreakMultiplier) || float.IsInfinity(rhythmBreakMultiplier) || rhythmBreakMultiplier < 0f)
                throw new ArgumentOutOfRangeException(nameof(rhythmBreakMultiplier), rhythmBreakMultiplier, "Değer negatif olamaz.");
            ContractGuard.NonNegative(lockdownWindowCount, nameof(lockdownWindowCount));
            ContractGuard.NonNegative(lockdownStreak, nameof(lockdownStreak));
            ContractGuard.UnitInterval(dodgeSpeedThreshold, nameof(dodgeSpeedThreshold));

            WindowSize = windowSize;
            MinSamples = minSamples;
            MinPredictionShare = minPredictionShare;
            PreparedReactionDelayMs = preparedReactionDelayMs;
            MaxPreparedRatio = maxPreparedRatio;
            FrequencyWeight = frequencyWeight;
            SequenceWeight = sequenceWeight;
            RampDurationMs = rampDurationMs;
            RampStartFraction = rampStartFraction;
            DecayFactor = decayFactor;
            HitWeight = hitWeight;
            MaxConsecutivePrepared = maxConsecutivePrepared;
            RhythmBreakMultiplier = rhythmBreakMultiplier;
            LockdownWindowCount = lockdownWindowCount;
            LockdownStreak = lockdownStreak;
            DodgeSpeedThreshold = dodgeSpeedThreshold;
        }

        /// <summary>Yalnızca son N saldırı hatırlanır; eski alışkanlık böylece zayıflar.</summary>
        public int WindowSize { get; }

        /// <summary>Bu kadar saldırı görülmeden tahmin yapılmaz.</summary>
        public int MinSamples { get; }

        /// <summary>Tahmin edilen sektörün skor payı bunun altındaysa hazırlık yapılmaz.</summary>
        public float MinPredictionShare { get; }

        /// <summary>Tahmin tutarsa uygulanan kısa tepki süresi.</summary>
        public int PreparedReactionDelayMs { get; }

        /// <summary>Saldırıların en fazla bu oranında hazırlıklı (hızlı) savunma yapılır; düşman yenilmez olmaz.</summary>
        public float MaxPreparedRatio { get; }

        public float FrequencyWeight { get; }
        public float SequenceWeight { get; }

        /// <summary>
        /// Hazırlıklı oran üst sınırının turun başından MaxPreparedRatio'ya çıkma süresi (ms).
        /// 0 = rampa yok, üst sınır baştan tam. Saat verilmezse de rampa uygulanmaz.
        /// </summary>
        public int RampDurationMs { get; }

        /// <summary>Tur başındaki üst sınırın MaxPreparedRatio'ya oranı (0-1).</summary>
        public float RampStartFraction { get; }

        /// <summary>Üssel sönümleme katsayısı (0, 1]; 1 = tüm hafıza eşit ağırlıklı.</summary>
        public float DecayFactor { get; }

        /// <summary>Son pencerede Hit alınan sektörlerin tahmin skoruna ek ağırlığı [0, 1].</summary>
        public float HitWeight { get; }

        /// <summary>Üst üste en fazla bu kadar hazırlıklı savunma yapılır; 0 = sınırsız.</summary>
        public int MaxConsecutivePrepared { get; }

        /// <summary>Saldırı aralığı ortalamanın bu katını aşarsa ritim bozulur ve hazırlık iptal olur; 0 = kapalı.</summary>
        public float RhythmBreakMultiplier { get; }

        /// <summary>Son WindowSize saldırıda aynı sektör bu sayıya ulaşırsa kilitlenir; 0 = kapalı.</summary>
        public int LockdownWindowCount { get; }

        /// <summary>Aynı sektör arka arkaya bu kadar kez gelirse kilitlenir; 0 = kapalı.</summary>
        public int LockdownStreak { get; }

        /// <summary>Saldırı hızı bu eşiğe ulaşırsa sektörden bağımsız Dodge seçilir [0, 1]; 0 = kapalı.</summary>
        public float DodgeSpeedThreshold { get; }

        /// <summary>Başlangıç değerleri: 10 saldırılık hafıza, 60 ms hazırlıklı tepki, %75 üst sınır (turun başında %37,5; 60 sn'de tam), 5/10 veya 4 seri kilit, 0.85 hız Dodge eşiği.</summary>
        public static AdaptationConfig Default =>
            new AdaptationConfig(windowSize: 10, minSamples: 3, minPredictionShare: 0.4f,
                preparedReactionDelayMs: 60, maxPreparedRatio: 0.75f,
                frequencyWeight: 0.6f, sequenceWeight: 0.4f,
                rampDurationMs: 60000, rampStartFraction: 0.5f,
                decayFactor: 0.85f, hitWeight: 0.35f,
                maxConsecutivePrepared: 3, rhythmBreakMultiplier: 1.8f,
                lockdownWindowCount: 5, lockdownStreak: 4,
                dodgeSpeedThreshold: 0f);
    }
}
