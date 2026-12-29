using System;
using System.Collections.Generic;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Phone;
using Gyroslash.Story;
using UnityEngine;

namespace Gyroslash.Round
{
    public class RoundManager : MonoBehaviour
    {
        private const int GuardBreakPoints = 250;
        /// <summary>Gardı kırık düşmana inen her darbenin ek hasarı.</summary>
        private const int OpenGuardDamage = 10;

        public EnemyDefenseLink defense;
        public RoundSettings settings = new RoundSettings();
        [Tooltip("Son düşman düştükten sonra raunt kapanmadan beklenen süre; düşüş görünsün.")]
        public float clearDelaySeconds = 1.2f;

        private readonly Dictionary<long, AttackDirectionSector> _attackSectors = new Dictionary<long, AttackDirectionSector>();
        private readonly Queue<long> _sectorOrder = new Queue<long>();
        private readonly List<AttackDirectionSector> _recentHitSectors = new List<AttackDirectionSector>();

        private AttackDetector _detector;
        private SwingJudge _swingJudge;
        private EnemyCombatTelegraph _telegraph;
        private QteRunner _qte;
        private float _clearDelay;

        [SerializeField] private PlayerCombatStats playerStats = new PlayerCombatStats();

        public RoundModel Model { get; private set; }
        /// <summary>
        /// Oyuncunun canı, hasarı, zırhı ve ok süresi. Dükkan/ekipman sistemi koşu başlamadan (Restart'tan önce) verir.
        /// Hasar hemen, geri kalanı sonraki koşuda işler.
        /// </summary>
        public PlayerCombatStats PlayerStats
        {
            get => playerStats;
            set
            {
                playerStats = value ?? new PlayerCombatStats();
                if (Model != null) Model.Stats = playerStats;
            }
        }
        /// <summary>Oyuncunun o anki canı.</summary>
        public PlayerVitals Player => Model.Player;
        public RoundPlan Plan => Model.Plan;
        public string EnemyTitle => Plan.EnemyName ?? (_telegraph != null ? _telegraph.Profile.Title : string.Empty);

        /// <summary>Ok süresinin çarpanı: zorluk, bölüm ve oyuncunun kolluğu.</summary>
        public float PromptScale => GamePreferences.EnemyAttackPace(Plan.Pressure) * Model.Stats.promptTime;

        /// <summary>Oyuncunun ok dışındaki savuruşu sonuçlandı: sonuç, kazanılan puan.</summary>
        public event Action<CombatResult, int> ResultApplied;
        /// <summary>Dövüş kapandı; kazanıldı ya da oyuncu öldü. Ayrıntı için FightEnded.</summary>
        public event Action RoundFinished;
        /// <summary>Oyuncunun canı değişti: yeni can, fark (- kayıp, + kazanç).</summary>
        public event Action<int, int> HealthChanged;
        /// <summary>Oyuncu düşmanın vuruşunu yedi.</summary>
        public event Action<StrikeReport> PlayerStruck;
        /// <summary>Bir ok tuttu: türü, savuruşun yönü, kazanılan puan.</summary>
        public event Action<QteKind, float, int> PromptCut;
        /// <summary>Düşmanın canı bitti, bitiriş okları başlıyor.</summary>
        public event Action EnemyDowned;
        /// <summary>Bitiriş bitti, düşman yere düştü.</summary>
        public event Action EnemyFell;
        /// <summary>Oyuncunun canı bitti, son şans okları başlıyor.</summary>
        public event Action LastStandStarted;
        /// <summary>Son şans bitti; true: oyuncu ayağa kalktı.</summary>
        public event Action<bool> LastStandEnded;
        /// <summary>Dövüş bitti: kazandı mı, öldü mü, kaç canı kaldı. Raunt geçilince de ölünce de tam bir kez gelir.</summary>
        public event Action<FightResult> FightEnded;
        /// <summary>Süre doldu ama can kaldı: raunt uzatmaya girdi.</summary>
        public event Action OvertimeStarted;
        public event Action WeakSwingRejected;
        /// <summary>Oyuncu durmadan salladı, savuruşu garda çarptı.</summary>
        public event Action FlurryBlocked;
        public event Action<bool, bool> SpecialHitTriggered;

        private void Awake()
        {
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();
            defense.autoStartRound = false;
            _detector = FindAnyObjectByType<AttackDetector>();

            CombatInputGate.Ensure(gameObject);
            FightMessageHud.Ensure(gameObject);
            if (GetComponent<PlayerVitalsHud>() == null) gameObject.AddComponent<PlayerVitalsHud>();
            if (GetComponent<RewardScreen>() == null) gameObject.AddComponent<RewardScreen>();
            ArenaCameraDirector.Ensure(gameObject);
            if (FindAnyObjectByType<RoundAudio>() == null) gameObject.AddComponent<RoundAudio>();
            ArenaMusic.Ensure(gameObject);
            if (FindAnyObjectByType<ArenaEnvironment>() == null) gameObject.AddComponent<ArenaEnvironment>();
            _swingJudge = SwingJudge.Ensure(gameObject);
            SwordSwingAnimator.Ensure(gameObject);
            SwordModeNotice.Ensure(gameObject);
            SwordSlashFx.Ensure(gameObject);
            CombatImpactFx.Ensure(gameObject);
            PhoneHaptics.Ensure(gameObject);
            _qte = QteRunner.Ensure(gameObject);
            _telegraph = EnemyCombatTelegraph.Ensure(gameObject);
            EnemyLook.Ensure(gameObject);
            EnemyPose.Ensure(gameObject);
            EnemyApproach.Ensure(gameObject);

            GamePreferences.ApplyTo(settings);
            GamePreferences.ApplyDifficultyToDefense(defense, 0f);
            GamePreferences.ApplyMouseSensitivity();
            GamePreferences.ApplySwordHand();
            Model = new RoundModel(settings, playerStats);
        }

        private void OnEnable()
        {
            if (defense != null) defense.CombatResolved += OnCombatResolved;
            if (_detector == null) _detector = FindAnyObjectByType<AttackDetector>();
            if (_detector != null) _detector.AttackEmitted += OnAttackEmitted;
            _qte.Cut += OnPromptCut;
            _qte.SequenceEnded += OnSequenceEnded;
        }

        private void OnDisable()
        {
            if (defense != null) defense.CombatResolved -= OnCombatResolved;
            if (_detector != null) _detector.AttackEmitted -= OnAttackEmitted;
            if (_qte == null) return;
            _qte.Cut -= OnPromptCut;
            _qte.SequenceEnded -= OnSequenceEnded;
        }

        private void Start()
        {
            defense.Fsm.Transitioned += OnTransitioned;
        }

        private void OnDestroy()
        {
            if (defense != null && defense.Fsm != null)
                defense.Fsm.Transitioned -= OnTransitioned;
        }

        private void Update()
        {
            if (Model.State == RoundState.Running)
            {
                if (Model.TargetReached)
                {
                    _clearDelay -= Time.deltaTime;
                    if (_clearDelay <= 0f) ClearRound();
                }
                else if (Model.Tick(Time.deltaTime))
                {
                    OnTimeUp();
                }
            }
        }

        public void ReturnToMenu()
        {
            _qte.StopAll();
            defense.Coordinator.EndRound();
            _recentHitSectors.Clear();
            if (_swingJudge != null) _swingJudge.ResetHistory();
            Model.ResetToMenu();
        }

        /// <summary>Düşmanın saldırısı okla karşılandı.</summary>
        /// <param name="full">Tek vuruş ya da hiç kaçırılmamış zincirin sonu: ekipman ve yetenek hasarı eklenir.</param>
        public void ApplyCut(int damage, int points, bool full, float angle)
        {
            var scoreBefore = Model.Score;
            var downed = Model.ApplyCut(damage, points, full);
            PromptCut?.Invoke(QteKind.Attack, angle, Model.Score - scoreBefore);
            Debug.Log($"[RoundManager] Ok tuttu: skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth}");
            if (downed) BeginFinisher();
        }

        /// <summary>Düşmanın vuruşu indi.</summary>
        public void TakeStrike(EnemyStrike strike)
        {
            var healthBefore = Model.Player.Health;
            if (!Model.TryTakeStrike(strike, out var report)) return;
            _recentHitSectors.Clear();
            PlayerStruck?.Invoke(report);
            NotifyHealth(healthBefore);
            Debug.Log($"[RoundManager] Düşman vurdu: hasar={report.Damage}, can={Model.Player.Health}/{Model.Player.MaxHealth}");
            if (report.Downed) BeginLastStand();
        }

        private void BeginFinisher()
        {
            _qte.BeginFinisher(Plan.IsBoss, PromptScale);
            EnemyDowned?.Invoke();
        }

        private void BeginLastStand()
        {
            _qte.BeginLastStand(Model.Revives, PromptScale);
            LastStandStarted?.Invoke();
            Debug.Log("[RoundManager] Can bitti, son şans");
        }

        private void OnPromptCut(QteKind kind, float angle, long attackId)
        {
            // Saldırı okunu telegraph sonuçlandırır, ApplyCut ile döner.
            if (kind == QteKind.Attack) return;
            var points = kind == QteKind.Finisher ? Model.ApplyFinisherCut() : 0;
            PromptCut?.Invoke(kind, angle, points);
        }

        private void OnSequenceEnded(QteKind kind, int hits, bool allHit)
        {
            var healthBefore = Model.Player.Health;
            if (kind == QteKind.Finisher)
            {
                Model.FinishEnemy(allHit);
                EnemyFell?.Invoke();
                NotifyHealth(healthBefore);
                defense.Coordinator.OnKnockedOut();
                Debug.Log($"[RoundManager] Düşman düştü, bitirişte tutan ok={hits}");
                return;
            }

            Model.ResolveLastStand(allHit);
            LastStandEnded?.Invoke(allHit);
            NotifyHealth(healthBefore);
            if (!allHit) EndRun();
        }

        /// <summary>Gard okla kırıldı; efekt ve HUD isabetle kırılmadaki gibi tepki versin.</summary>
        public void AnnounceGuardBreak() => SpecialHitTriggered?.Invoke(false, true);

        /// <summary>Başlayacak dövüşün ilk düşmanını sahneye çıkarır.</summary>
        public void StageEnemy(EnemyKind kind, bool boss) => _telegraph.Stage((int)kind, boss);

        /// <summary>Hikâye dövüşünü başlatır. PlayerStats önceden verilmiş olmalı; bitince FightEnded gelir.</summary>
        public void StartFight(RoundPlan plan, IEnumerable<PerkId> perks)
        {
            _qte.StopAll();
            defense.Coordinator.EndRound();
            Model.StartRun(plan, perks);
            BeginFight();
        }

        private void BeginFight()
        {
            _clearDelay = clearDelaySeconds;
            if (_telegraph != null) _telegraph.BossRound = Plan.IsBoss;
            _recentHitSectors.Clear();
            if (_swingJudge != null) _swingJudge.ResetHistory();
            GamePreferences.ApplyDifficultyToDefense(defense, Plan.Pressure);
            GamePreferences.ApplyMouseSensitivity();
            GamePreferences.ApplySwordHand();
            defense.Coordinator.StartRound();
            Debug.Log($"[RoundManager] {Plan.Title} başladı: hedef={Plan.TargetDefeats}{(Plan.IsBoss ? " (boss)" : string.Empty)}, süre={Plan.DurationSeconds:0}, düşman canı={Model.EnemyMaxHealth}, can={Model.Player.Health}");
        }

        private void OnTimeUp()
        {
            var healthBefore = Model.Player.Health;
            var downed = Model.TimeUp();
            NotifyHealth(healthBefore);
            if (downed)
            {
                BeginLastStand();
                return;
            }
            OvertimeStarted?.Invoke();
            Debug.Log($"[RoundManager] Süre doldu, uzatma: can={Model.Player.Health}");
        }

        private void ClearRound()
        {
            Model.Clear();
            StopFight();
            RoundFinished?.Invoke();
            FightEnded?.Invoke(new FightResult(true, Model));
            Debug.Log($"[RoundManager] Dövüş kazanıldı: skor={Model.Score}");
        }

        private void EndRun()
        {
            StopFight();
            RoundFinished?.Invoke();
            FightEnded?.Invoke(new FightResult(false, Model));
            Debug.Log($"[RoundManager] Oyuncu düştü: skor={Model.Score}, düşürülen={Model.Defeats}");
        }

        private void StopFight()
        {
            _qte.StopAll();
            defense.Coordinator.EndRound();
        }

        private void NotifyHealth(int before)
        {
            if (Model.Player.Health != before) HealthChanged?.Invoke(Model.Player.Health, Model.Player.Health - before);
        }

        private void OnAttackEmitted(AttackEvent e)
        {
            _attackSectors[e.AttackId] = SectorClassifier.Classify(e.IncomingAngle);
            _sectorOrder.Enqueue(e.AttackId);
            while (_sectorOrder.Count > 64)
                _attackSectors.Remove(_sectorOrder.Dequeue());
        }

        private void OnCombatResolved(CombatResult result)
        {
            var effectiveResult = result;
            if (_telegraph != null && _telegraph.IsStaggered && result.Outcome == CombatOutcome.Blocked)
                effectiveResult = new CombatResult(result.AttackId, CombatOutcome.Hit);

            // Durmadan sallayana gard kırılmaz, isabet yazmaz.
            var flurry = _telegraph != null && _telegraph.IsFlurry && effectiveResult.Outcome != CombatOutcome.Missed;
            if (flurry)
            {
                effectiveResult = new CombatResult(result.AttackId, CombatOutcome.Blocked);
                FlurryBlocked?.Invoke();
            }

            var isPower = false;
            var isGuardBreak = false;
            var bonusDamage = 0;
            var bonusPoints = 0;
            // Bu darbeden ÖNCE açıktaysa ceza hasarı alır; gardı kıran darbenin kendisi almaz.
            var wasOpen = _telegraph != null && _telegraph.IsGuardBroken;

            var verdict = SwingVerdict.Valid;
            if (_swingJudge != null && effectiveResult.Outcome != CombatOutcome.Missed)
                verdict = _swingJudge.EvaluateHit(effectiveResult.AttackId);
            isPower = verdict == SwingVerdict.Power;

            // Kalkana inen gerçek darbe gardı yıpratır (sallamak yıpratmaz). Gard kırılırsa darbe geçer.
            if (effectiveResult.Outcome == CombatOutcome.Blocked)
            {
                if (!flurry && verdict != SwingVerdict.WeakOrCircular && _telegraph != null &&
                    _telegraph.AbsorbBlock(SectorOf(effectiveResult.AttackId), isPower ? 1f : SpeedOf(effectiveResult.AttackId)))
                {
                    isGuardBreak = true;
                    effectiveResult = new CombatResult(effectiveResult.AttackId, CombatOutcome.Hit);
                }
                else
                {
                    isPower = false;
                }
            }

            if (effectiveResult.Outcome == CombatOutcome.Hit)
            {
                if (verdict == SwingVerdict.WeakOrCircular)
                {
                    WeakSwingRejected?.Invoke();
                    return;
                }

                if (isGuardBreak)
                    _recentHitSectors.Clear();
                else if (HitFromThreeSides(effectiveResult.AttackId))
                    isGuardBreak = _telegraph != null && _telegraph.PressureGuard();
                if (wasOpen) bonusDamage += OpenGuardDamage;
                if (isPower)
                {
                    bonusDamage += 5 + Model.Perks.Modifiers.PowerBonusDamage;
                    bonusPoints += 50;
                }
                if (isGuardBreak)
                    bonusPoints += GuardBreakPoints;
            }
            else
            {
                _recentHitSectors.Clear();
            }

            var scoreBefore = Model.Score;
            var downed = Model.Resolve(effectiveResult.Outcome, bonusDamage, bonusPoints);
            if (isPower || isGuardBreak)
                SpecialHitTriggered?.Invoke(isPower, isGuardBreak);
            ResultApplied?.Invoke(effectiveResult, Model.Score - scoreBefore);
            Debug.Log($"[RoundManager] {effectiveResult.Outcome} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth} süre={Model.TimeRemaining:0}");
            if (downed) BeginFinisher();
        }

        private AttackDirectionSector? SectorOf(long attackId) =>
            _attackSectors.TryGetValue(attackId, out var sector) ? sector : (AttackDirectionSector?)null;

        private float SpeedOf(long attackId)
        {
            var last = _detector != null ? _detector.LastEvent : null;
            return last != null && last.AttackId == attackId ? last.Speed : 0.5f;
        }

        /// <summary>Son üç isabet üç ayrı yönden mi geldi?</summary>
        private bool HitFromThreeSides(long attackId)
        {
            if (!_attackSectors.TryGetValue(attackId, out var sector))
                return false;

            _recentHitSectors.Add(sector);
            if (_recentHitSectors.Count < 3) return false;
            if (_recentHitSectors.Count > 3) _recentHitSectors.RemoveAt(0);

            var a = _recentHitSectors[0];
            var b = _recentHitSectors[1];
            var c = _recentHitSectors[2];
            if (a != b && b != c && a != c)
            {
                _recentHitSectors.Clear();
                return true;
            }
            return false;
        }

        private void OnTransitioned(StateTransition transition)
        {
            if (transition.From == DefenseState.KnockedOut)
                Model.Respawn();
        }
    }
}
