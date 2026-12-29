using System;
using System.Collections.Generic;
using EnemyDefense.Domain;
using EnemyDefense.Timing;

namespace EnemyDefense.Decision
{
    /// <summary>Tur başında strateji durumunun sıfırlanması gerekiyorsa uygulanır.</summary>
    public interface IRoundResettable
    {
        void ResetRound();
    }

    /// <summary>
    /// Oyuncunun tur içindeki alışkanlığını öğrenen strateji (docs/DECISIONS.md K8). Savunma eylemi yine
    /// güncel saldırının açısından seçilir; adaptasyon yalnızca tepki süresini etkiler:
    /// bir sonraki saldırının sektörünü sıklık ve son sektörden sonra gelenlere göre tahmin eder,
    /// tahmin tutarsa kısa (hazırlıklı) tepki verir, tutmazsa normal tepki verir.
    /// Hazırlıklı savunma oranı üst sınırlıdır; böylece düşman her şeyi bloklamaz.
    /// </summary>
    public sealed class AdaptiveDefenseStrategy : IDefenseStrategy, IAttackObserver, ICombatOutcomeObserver, IRoundResettable
    {
        private DefenseMapping _mapping;
        private DecisionConfig _decision;
        private AdaptationConfig _adaptation;
        private readonly List<AttackDirectionSector> _history = new List<AttackDirectionSector>();
        private readonly List<AttackDirectionSector> _hitHistory = new List<AttackDirectionSector>();
        private readonly List<long> _intervalsMs = new List<long>();

        private readonly IClock _clock;
        private long _roundStartMs;
        private long? _lastEventMs;

        private int _decided;
        private int _prepared;

        public AdaptiveDefenseStrategy(DefenseMapping mapping, DecisionConfig decision, AdaptationConfig adaptation)
            : this(mapping, decision, adaptation, null)
        {
        }

        /// <summary>Saat verilirse hazırlıklı oran üst sınırı tur içinde rampa ile artar.</summary>
        public AdaptiveDefenseStrategy(
            DefenseMapping mapping, DecisionConfig decision, AdaptationConfig adaptation, IClock clock)
        {
            _clock = clock;
            _roundStartMs = clock?.NowMs ?? 0;
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _decision = decision ?? throw new ArgumentNullException(nameof(decision));
            _adaptation = adaptation ?? throw new ArgumentNullException(nameof(adaptation));
        }

        /// <summary>Son karardan önce yapılan tahmin; yeterli veri yoksa null. Debug göstergesi içindir.</summary>
        public AttackDirectionSector? LastPrediction { get; private set; }

        /// <summary>Tahminin skor payı, 0-1.</summary>
        public float LastPredictionShare { get; private set; }

        /// <summary>Son savunma hazırlıklı (kısa tepki) mıydı?</summary>
        public bool LastWasPrepared { get; private set; }

        /// <summary>Son saldırıda oyuncu ritim bozarak (feint/duraksama) hazırlığı iptal ettirdi mi?</summary>
        public bool LastRhythmBroken { get; private set; }

        /// <summary>Üst üste yapılan hazırlıklı savunma sayısı.</summary>
        public int ConsecutivePrepared { get; private set; }

        /// <summary>Bir sonraki saldırı gelmeden önce mevcut hafızadan anlık tahmin edilen sektör; yoksa null.</summary>
        public AttackDirectionSector? AnticipatedSector { get; private set; }

        /// <summary>Bir sonraki saldırı için beklenen savunma eylemi (ön-duruş sinyali); yoksa null.</summary>
        public DefenseAction? AnticipatedAction { get; private set; }

        /// <summary>Oyuncunun spamladığı ve düşmanın %100 hazırlıklı kilitlediği baskın sektör; kilit yoksa null.</summary>
        public AttackDirectionSector? LockedSector { get; private set; }

        public int SamplesSeen => _history.Count;

        public void ResetRound()
        {
            _history.Clear();
            _hitHistory.Clear();
            _intervalsMs.Clear();
            _roundStartMs = _clock?.NowMs ?? 0;
            _lastEventMs = null;
            _decided = 0;
            _prepared = 0;
            ConsecutivePrepared = 0;
            LastPrediction = null;
            LastPredictionShare = 0f;
            LastWasPrepared = false;
            LastRhythmBroken = false;
            LockedSector = null;
            AnticipatedSector = null;
            AnticipatedAction = null;
        }

        /// <summary>
        /// Tur içinde düşman değişince ayarları değiştirir. Hafıza ve rampa korunur: yeni düşman, oyuncunun
        /// alışkanlığını arenada izlemiş sayılır.
        /// </summary>
        public void Retune(DefenseMapping mapping, DecisionConfig decision, AdaptationConfig adaptation)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _decision = decision ?? throw new ArgumentNullException(nameof(decision));
            _adaptation = adaptation ?? throw new ArgumentNullException(nameof(adaptation));
            LockedSector = ComputeLockedSector();
            RefreshAnticipation();
        }

        public DefenseCommand Decide(AttackEvent attack)
        {
            if (attack == null)
                throw new ArgumentNullException(nameof(attack));

            var sector = SectorClassifier.Classify(attack.IncomingAngle);
            var isLockedHit = LockedSector.HasValue && LockedSector.Value == sector;
            var rhythmBroken = RecordInterval(checkBreak: !isLockedHit);

            var delay = _decision.ReactionDelayMs;
            var prepared = false;
            if (isLockedHit)
            {
                LastPrediction = LockedSector;
                LastPredictionShare = 1f;
                LastRhythmBroken = false;
                prepared = true;
                delay = Math.Min(_adaptation.PreparedReactionDelayMs, _decision.ReactionDelayMs);
            }
            else
            {
                LastRhythmBroken = rhythmBroken;
                Predict(out var predicted, out var share);
                LastPrediction = predicted;
                LastPredictionShare = share;

                var consecutiveCapReached = _adaptation.MaxConsecutivePrepared > 0
                    && ConsecutivePrepared >= _adaptation.MaxConsecutivePrepared;

                if (!rhythmBroken && !consecutiveCapReached
                    && predicted.HasValue && predicted.Value == sector && share >= _adaptation.MinPredictionShare)
                {
                    // Üst sınır: bu savunma da sayılınca hazırlıklı oran sınırı aşmamalı.
                    var ratioIfPrepared = (_prepared + 1f) / (_decided + 1f);
                    if (ratioIfPrepared <= CurrentMaxPreparedRatio())
                    {
                        prepared = true;
                        delay = Math.Min(_adaptation.PreparedReactionDelayMs, _decision.ReactionDelayMs);
                    }
                }
            }

            _decided++;
            if (prepared)
            {
                _prepared++;
                ConsecutivePrepared++;
            }
            else
            {
                ConsecutivePrepared = 0;
            }

            LastWasPrepared = prepared;
            Remember(sector);
            LockedSector = ComputeLockedSector();
            RefreshAnticipation();

            var action = _adaptation.DodgeSpeedThreshold > 0f && attack.Speed >= _adaptation.DodgeSpeedThreshold
                ? DefenseAction.Dodge
                : _mapping.ActionFor(sector);

            return new DefenseCommand(
                attack.AttackId, sector, action, delay, _decision.ActiveDurationMs, attack.Confidence);
        }

        /// <summary>Şu anki hazırlıklı oran üst sınırı; MaxPreparedRatio'yu asla aşmaz.</summary>
        public float CurrentMaxPreparedRatio()
        {
            var max = _adaptation.MaxPreparedRatio;
            if (_clock == null || _adaptation.RampDurationMs <= 0)
                return max;
            var t = (_clock.NowMs - _roundStartMs) / (float)_adaptation.RampDurationMs;
            t = Math.Max(0f, Math.Min(1f, t));
            var fraction = _adaptation.RampStartFraction + (1f - _adaptation.RampStartFraction) * t;
            return max * fraction;
        }

        /// <summary>Savunulmayan saldırıyı yalnızca hafızaya yazar; sayaçları değiştirmez.</summary>
        public void Observe(AttackEvent attack)
        {
            if (attack == null)
                throw new ArgumentNullException(nameof(attack));
            RecordInterval(checkBreak: false);
            Remember(SectorClassifier.Classify(attack.IncomingAngle));
            LockedSector = ComputeLockedSector();
            RefreshAnticipation();
        }

        /// <summary>Dövüş sonucunu kaydeder; alınan Hit'ler o sektörün tahmin ağırlığını artırır.</summary>
        public void ObserveOutcome(AttackDirectionSector sector, CombatOutcome outcome)
        {
            ContractGuard.Defined(sector, nameof(sector));
            ContractGuard.Defined(outcome, nameof(outcome));
            if (outcome == CombatOutcome.Hit)
            {
                _hitHistory.Add(sector);
                if (_hitHistory.Count > _adaptation.WindowSize)
                    _hitHistory.RemoveAt(0);
            }

            RefreshAnticipation();
        }

        private void Remember(AttackDirectionSector sector)
        {
            _history.Add(sector);
            if (_history.Count > _adaptation.WindowSize)
                _history.RemoveAt(0);
        }

        private bool RecordInterval(bool checkBreak)
        {
            if (_clock == null)
                return false;

            var now = _clock.NowMs;
            var rhythmBroken = false;
            if (_lastEventMs.HasValue)
            {
                var dt = now - _lastEventMs.Value;
                if (dt >= 0)
                {
                    if (checkBreak && _adaptation.RhythmBreakMultiplier > 0f && _intervalsMs.Count >= 2)
                    {
                        var sum = 0L;
                        for (var i = 0; i < _intervalsMs.Count; i++)
                            sum += _intervalsMs[i];
                        var avg = sum / (float)_intervalsMs.Count;
                        if (avg > 0f && dt > avg * _adaptation.RhythmBreakMultiplier)
                            rhythmBroken = true;
                    }

                    _intervalsMs.Add(dt);
                    if (_intervalsMs.Count > _adaptation.WindowSize)
                        _intervalsMs.RemoveAt(0);
                }
            }

            _lastEventMs = now;
            return rhythmBroken;
        }

        private AttackDirectionSector? ComputeLockedSector()
        {
            var n = _history.Count;
            if (n == 0)
                return null;

            if (_adaptation.LockdownStreak > 0 && n >= _adaptation.LockdownStreak)
            {
                var last = _history[n - 1];
                var streak = 1;
                for (var i = n - 2; i >= 0 && _history[i] == last; i--)
                    streak++;
                if (streak >= _adaptation.LockdownStreak)
                    return last;
            }

            if (_adaptation.LockdownWindowCount > 0 && n >= _adaptation.LockdownWindowCount)
            {
                var counts = new Dictionary<AttackDirectionSector, int>();
                var lastIndex = new Dictionary<AttackDirectionSector, int>();
                for (var i = 0; i < n; i++)
                {
                    var s = _history[i];
                    counts.TryGetValue(s, out var c);
                    counts[s] = c + 1;
                    lastIndex[s] = i;
                }

                AttackDirectionSector? best = null;
                var bestCount = 0;
                var bestLastIndex = -1;
                foreach (var pair in counts)
                {
                    if (pair.Value < _adaptation.LockdownWindowCount)
                        continue;
                    var idx = lastIndex[pair.Key];
                    if (pair.Value > bestCount || (pair.Value == bestCount && idx > bestLastIndex))
                    {
                        best = pair.Key;
                        bestCount = pair.Value;
                        bestLastIndex = idx;
                    }
                }

                if (best.HasValue)
                    return best;
            }

            return null;
        }

        private void RefreshAnticipation()
        {
            if (LockedSector.HasValue)
            {
                AnticipatedSector = LockedSector.Value;
                AnticipatedAction = _mapping.ActionFor(LockedSector.Value);
                return;
            }

            Predict(out var predicted, out var share);
            if (predicted.HasValue && share >= _adaptation.MinPredictionShare)
            {
                AnticipatedSector = predicted.Value;
                AnticipatedAction = _mapping.ActionFor(predicted.Value);
            }
            else
            {
                AnticipatedSector = null;
                AnticipatedAction = null;
            }
        }

        /// <summary>
        /// Skor = sönümlü sıklık payı × ağırlık + sönümlü sıra geçiş payı × ağırlık + sönümlü Hit payı × ağırlık.
        /// </summary>
        private void Predict(out AttackDirectionSector? best, out float share)
        {
            best = null;
            share = 0f;
            var n = _history.Count;
            if (n < _adaptation.MinSamples)
                return;

            var decay = _adaptation.DecayFactor;

            var frequency = new Dictionary<AttackDirectionSector, float>();
            var frequencyTotal = 0f;
            var weight = 1f;
            for (var i = n - 1; i >= 0; i--)
            {
                var s = _history[i];
                frequency.TryGetValue(s, out var c);
                frequency[s] = c + weight;
                frequencyTotal += weight;
                weight *= decay;
            }

            var following = new Dictionary<AttackDirectionSector, float>();
            var followingTotal = 0f;
            var last = _history[n - 1];
            weight = 1f;
            for (var i = n - 2; i >= 0; i--)
            {
                if (_history[i] == last)
                {
                    var next = _history[i + 1];
                    following.TryGetValue(next, out var c);
                    following[next] = c + weight;
                    followingTotal += weight;
                }

                weight *= decay;
            }

            var hits = new Dictionary<AttackDirectionSector, float>();
            var hitTotal = 0f;
            if (_adaptation.HitWeight > 0f && _hitHistory.Count > 0)
            {
                weight = 1f;
                for (var i = _hitHistory.Count - 1; i >= 0; i--)
                {
                    var s = _hitHistory[i];
                    hits.TryGetValue(s, out var c);
                    hits[s] = c + weight;
                    hitTotal += weight;
                    weight *= decay;
                }
            }

            var candidates = new HashSet<AttackDirectionSector>(frequency.Keys);
            if (hitTotal > 0f)
            {
                foreach (var key in hits.Keys)
                    candidates.Add(key);
            }

            var bestScore = -1f;
            var totalScore = 0f;
            foreach (var candidate in candidates)
            {
                var score = 0f;
                if (frequencyTotal > 0f && frequency.TryGetValue(candidate, out var freq))
                    score += _adaptation.FrequencyWeight * (freq / frequencyTotal);
                if (followingTotal > 0f && following.TryGetValue(candidate, out var f))
                    score += _adaptation.SequenceWeight * (f / followingTotal);
                if (hitTotal > 0f && hits.TryGetValue(candidate, out var h))
                    score += _adaptation.HitWeight * (h / hitTotal);
                totalScore += score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            share = totalScore > 0f ? bestScore / totalScore : 0f;
        }
    }
}
