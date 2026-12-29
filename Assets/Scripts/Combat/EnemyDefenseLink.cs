using System;
using System.Collections.Generic;
using EnemyDefense.Combatants;
using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Timing;
using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Benim çıktılarımı Atakan'ın paketine bağlayan kablo. Hesap yapmaz, sadece iletir:
    ///   AttackDetector.AttackEmitted → coordinator.OnAttackEvent
    ///   SwordContact.Contacted       → coordinator.OnContact → CombatResolved (Hit / Blocked / Missed)
    ///   her kare                     → coordinator.Tick
    ///
    /// Savunma kararı ve sonuç hesabı tamamen Atakan'ın paketinde. Raunt (StartRound/EndRound) ve
    /// hasar Latif'in: Latif'in RoundManager'ı gelene kadar autoStartRound ile raunt Play'de açılır.
    /// Latif sonuçları CombatResolved'dan dinler, düşman görseli için Fsm ve Strategy'yi okur.
    /// </summary>
    public class EnemyDefenseLink : MonoBehaviour
    {
        public AttackDetector detector;
        public SwordContact contact;

        [Tooltip("Latif'in raunt yöneticisi gelene kadar: Play'e basınca raunt kendiliğinden başlasın.")]
        public bool autoStartRound = true;

        [Header("Atakan'ın paketinin ayarları (gerçek sahne ~20-150 ms savuruş süresine göre)")]
        [Tooltip("Kalkanı kaldırma süresi. Düşman saldırı başladıktan reactionDelayMs + bu kadar ms sonra bloklamaya başlar.")]
        public int guardRaiseDurationMs = 1;
        public int dodgeDurationMs = 400;
        public int recoveryDurationMs = 200;
        public int respawnDurationMs = 2000;
        [Range(0f, 1f)] public float minConfidence = 0.5f;
        [Tooltip("Normal (tahmin tutmayan / yön değişen) tepki süresi. 90+1=91 ms: savuruşlar (10-80 ms) geçer (HIT).")]
        public int reactionDelayMs = 90;
        public int activeDurationMs = 300;

        [Header("Adaptif AI (Atakan)")]
        [Tooltip("Kapalıysa eski sabit DirectDefenseStrategy çalışır.")]
        public bool useAdaptiveStrategy = true;
        [Tooltip("Tahmin tutunca veya baskın yön kilitlenince tepki süresi. 45 ms: insan okunabilirliği için üstün tepki.")]
        public int preparedReactionDelayMs = 45;
        [Range(0f, 1f)] public float maxPreparedRatio = 0.75f;
        [Tooltip("Bu hız ve üstündeki savuruşlarda düşman sektörden bağımsız Dodge yapar (0 = kapalı).")]
        [Range(0f, 1f)] public float dodgeSpeedThreshold = 0f;
        [Tooltip("Son 10 saldırıda aynı sektör bu sayıya ulaşırsa %100 kilitlenir (0 = kapalı).")]
        public int lockdownWindowCount = 5;
        [Tooltip("Aynı sektöre üst üste bu kadar vurulursa %100 kilitlenir (0 = kapalı).")]
        public int lockdownStreak = 4;

        /// <summary>Temasın sonucu. Latif hasar/skoru buradan alır.</summary>
        public event Action<CombatResult> CombatResolved;

        public DefenseCoordinator Coordinator { get; private set; }
        public EnemyDefenseFsm Fsm { get; private set; }
        /// <summary>Adaptif strateji aktifse buradan AnticipatedSector, AnticipatedAction, LockedSector, LastPrediction okunur.</summary>
        public AdaptiveDefenseStrategy AdaptiveStrategy { get; private set; }
        public CombatResult LastResult { get; private set; }
        public AttackEventResult LastAttackEventResult { get; private set; }
        public bool DefensePaused { get; set; }
        /// <summary>Ekranda ok varken kılıcın teması sayılmaz; sonucu ok belirler. O sırada savrulan kılıç ok kapandıktan sonra değse de sayılmaz.</summary>
        public bool IgnoreContacts { get; set; }
        private long _ignoredAttackId = -1;

        /// <summary>Karşıdaki düşmanın tipi. Verilmemişse Inspector'daki ayarlar geçerlidir.</summary>
        public EnemyProfile Profile { get; private set; }
        private int _wave;
        private const float QuickReaction = 0.85f;
        // Savurma modunda kılıç, savunmaya iletilen saldırıdan 70 ms sonra varıyor. Hazırlıksız tepki bunun altına
        // inerse düşman her savuruşu bloklar.
        private const int FastestReactionMs = 76;
        // Uyanık düşman kalkanı hazır tutar; ama gardı her blokta yıprandığı için bu da sonsuza kadar sürmez.
        private const int AlertReactionMs = 15;
        private bool _alert;

        /// <summary>Düşman art arda gelen savuruşlara uyandı mı? Açıkken her yöne hemen kalkan kaldırır.</summary>
        public bool Alert
        {
            get => _alert;
            set
            {
                if (_alert == value) return;
                _alert = value;
                AdaptiveStrategy?.Retune(CurrentMapping, BuildDecision(), BuildAdaptation());
            }
        }

        /// <summary>Saldırı olayları savunmaya kaç ms geç iletilsin? Savurma modunda kılıç düşmana daha geç vardığı için kullanılır.</summary>
        [NonSerialized] public int attackDelayMs;
        /// <summary>Aynısı, saldırının bitiş/iptal olayları için.</summary>
        [NonSerialized] public int closeDelayMs;

        private readonly Queue<KeyValuePair<long, AttackEvent>> _delayedAttacks = new Queue<KeyValuePair<long, AttackEvent>>();

        private static readonly DefenseMapping BalancedMapping = new DefenseMapping(
            new Dictionary<AttackDirectionSector, DefenseAction>
            {
                { AttackDirectionSector.East, DefenseAction.GuardLeft },
                { AttackDirectionSector.NorthEast, DefenseAction.GuardUp },
                { AttackDirectionSector.North, DefenseAction.GuardUp },
                { AttackDirectionSector.NorthWest, DefenseAction.GuardUp },
                { AttackDirectionSector.West, DefenseAction.GuardRight },
                { AttackDirectionSector.SouthWest, DefenseAction.GuardRight },
                { AttackDirectionSector.South, DefenseAction.Dodge },
                { AttackDirectionSector.SouthEast, DefenseAction.GuardLeft }
            });

        private IClock _clock;
        private long _pausedResolvedAttackId = -1;

        private sealed class UnityClock : IClock
        {
            public long NowMs => (long)(Time.timeAsDouble * 1000.0);
        }

        private void Awake()
        {
            SceneRef.Require(this, detector, nameof(detector));
            SceneRef.Require(this, contact, nameof(contact));

            _clock = new UnityClock();
            Fsm = new EnemyDefenseFsm(
                new DefenseTimingConfig(guardRaiseDurationMs, dodgeDurationMs, recoveryDurationMs, respawnDurationMs),
                _clock);
            BuildCoordinator();
        }

        public void ConfigureDifficulty(int reactionMs, int preparedMs, float maxPrepared)
        {
            reactionDelayMs = reactionMs;
            preparedReactionDelayMs = preparedMs;
            maxPreparedRatio = maxPrepared;
            if (Fsm == null) return;
            if (_clock == null) _clock = new UnityClock();
            BuildCoordinator();
        }

        /// <summary>
        /// Yeni düşman geldi: tipinin savunması, seçili zorluğun üstüne uygulanır. Oyuncu hakkında öğrenilen
        /// tur içinde kalır. wave: kaçıncı düşman (0'dan başlar), ilerledikçe tepki hızlanır.
        /// </summary>
        public void ApplyProfile(EnemyProfile profile, int wave)
        {
            Profile = profile;
            _wave = wave;
            AdaptiveStrategy?.Retune(CurrentMapping, BuildDecision(), BuildAdaptation());
        }

        private DefenseMapping CurrentMapping => Profile != null ? Profile.Mapping : BalancedMapping;

        private DecisionConfig BuildDecision()
        {
            if (Profile == null) return new DecisionConfig(minConfidence, reactionDelayMs, activeDurationMs);
            if (_alert) return new DecisionConfig(minConfidence, AlertReactionMs, activeDurationMs);
            var scale = Profile.ReactionScale * EnemyProfile.WaveReactionScale(_wave) * QuickReaction;
            return new DecisionConfig(minConfidence, Mathf.Max(FastestReactionMs, Mathf.RoundToInt(reactionDelayMs * scale)), activeDurationMs);
        }

        private AdaptationConfig BuildAdaptation()
        {
            var def = AdaptationConfig.Default;
            var preparedScale = Profile != null
                ? Profile.PreparedReactionScale * EnemyProfile.WaveReactionScale(_wave) * QuickReaction
                : 1f;
            return new AdaptationConfig(
                windowSize: def.WindowSize,
                minSamples: def.MinSamples,
                minPredictionShare: def.MinPredictionShare,
                preparedReactionDelayMs: Mathf.RoundToInt(preparedReactionDelayMs * preparedScale),
                maxPreparedRatio: Profile != null ? Profile.PreparedRatioFor(maxPreparedRatio) : maxPreparedRatio,
                frequencyWeight: def.FrequencyWeight,
                sequenceWeight: def.SequenceWeight,
                rampDurationMs: def.RampDurationMs,
                rampStartFraction: def.RampStartFraction,
                decayFactor: def.DecayFactor,
                hitWeight: def.HitWeight,
                maxConsecutivePrepared: def.MaxConsecutivePrepared,
                rhythmBreakMultiplier: def.RhythmBreakMultiplier,
                lockdownWindowCount: Profile != null ? Profile.LockdownWindowCount : lockdownWindowCount,
                lockdownStreak: Profile != null ? Profile.LockdownStreak : lockdownStreak,
                dodgeSpeedThreshold: Profile != null ? Profile.DodgeSpeedThreshold : dodgeSpeedThreshold);
        }

        private void BuildCoordinator()
        {
            var decision = BuildDecision();

            IDefenseStrategy strategy;
            if (useAdaptiveStrategy)
            {
                AdaptiveStrategy = new AdaptiveDefenseStrategy(CurrentMapping, decision, BuildAdaptation(), _clock);
                strategy = AdaptiveStrategy;
            }
            else
            {
                AdaptiveStrategy = null;
                strategy = new DirectDefenseStrategy(CurrentMapping, decision);
            }

            Coordinator = new DefenseCoordinator(Fsm, strategy, decision);
        }

        private void OnEnable()
        {
            if (detector != null) detector.AttackEmitted += OnAttack;
            if (contact != null) contact.Contacted += OnContact;
        }

        private void OnDisable()
        {
            if (detector != null) detector.AttackEmitted -= OnAttack;
            if (contact != null) contact.Contacted -= OnContact;
        }

        private void Start()
        {
            if (autoStartRound)
                Coordinator.StartRound();
        }

        private void Update()
        {
            while (_delayedAttacks.Count > 0 && _delayedAttacks.Peek().Key <= _clock.NowMs)
                Deliver(_delayedAttacks.Dequeue().Value);
            Coordinator.Tick();
        }

        private void OnAttack(AttackEvent e)
        {
            if (IgnoreContacts) _ignoredAttackId = e.AttackId;
            var closing = e.Phase == AttackPhase.Ended || e.Phase == AttackPhase.Cancelled;
            var delay = closing ? closeDelayMs : attackDelayMs;
            // Sırayı bozma: bekleyen olay varken yenisi önüne geçmesin.
            if (delay <= 0 && _delayedAttacks.Count == 0)
                Deliver(e);
            else
                _delayedAttacks.Enqueue(new KeyValuePair<long, AttackEvent>(_clock.NowMs + delay, e));
        }

        private void Deliver(AttackEvent e)
        {
            if (DefensePaused) return;
            LastAttackEventResult = Coordinator.OnAttackEvent(e);
        }

        private void OnContact(long attackId, SwordTarget target)
        {
            if (IgnoreContacts || attackId == _ignoredAttackId) return;
            if (DefensePaused)
            {
                if (Fsm == null || Fsm.CurrentState == DefenseState.Inactive || Fsm.CurrentState == DefenseState.KnockedOut)
                    return;
                if (attackId == _pausedResolvedAttackId || (LastResult != null && LastResult.AttackId == attackId))
                    return;
                _pausedResolvedAttackId = attackId;
                var hit = new CombatResult(attackId, CombatOutcome.Hit);
                LastResult = hit;
                Debug.Log($"[EnemyDefenseLink] {hit}");
                CombatResolved?.Invoke(hit);
                return;
            }

            var result = Coordinator.OnContact(attackId);
            if (result == null)
                return; // raunt dışı, KO ya da aynı saldırının ikinci teması

            LastResult = result;
            Debug.Log($"[EnemyDefenseLink] {result}");
            CombatResolved?.Invoke(result);
        }
    }
}
