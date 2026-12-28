using System;
using System.Collections.Generic;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    public class RoundManager : MonoBehaviour
    {
        /// <summary>Kritik yiyince geçen sersemlik; bu sırada düşman yeni saldırı başlatmaz.</summary>
        public const float PlayerStunDuration = 1f;
        /// <summary>Kalkana çarpan her savuruşun oyuncu gardına maliyeti: boşa sallamak bedava olmasın.</summary>
        private const float BlockedSwingStrain = 6f;
        private const int GuardBreakPoints = 250;
        /// <summary>Düşman vurmaya hazırlanırken araya sokulan darbe sıyırır: savunmak yerine sallamak kazandırmasın.</summary>
        private const float TradeDamageScale = 0.5f;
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
        private long _suppressedAttackId = -1;
        private float _clearDelay;

        [SerializeField] private PlayerCombatStats playerStats = new PlayerCombatStats();

        public RoundModel Model { get; private set; }
        /// <summary>
        /// Oyuncunun canı, gardı, hasarı ve zırhı. Dükkan/ekipman sistemi koşu başlamadan (Restart'tan önce) verir.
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
        /// <summary>Oyuncunun o anki canı ve gardı.</summary>
        public PlayerVitals Player => Model.Player;
        public float PlayerStunRemaining { get; private set; }
        public bool IsPlayerStunned => PlayerStunRemaining > 0f;
        public RoundPlan Plan => Model.Plan;
        public string EnemyTitle => Plan.EnemyName ?? (_telegraph != null ? _telegraph.CurrentEnemyTitle : string.Empty);

        public event Action<CombatResult, int, bool> ResultApplied;
        /// <summary>Dövüş kapandı; kazanıldı ya da oyuncu öldü. Ayrıntı için FightEnded.</summary>
        public event Action RoundFinished;
        /// <summary>Oyuncunun canı değişti: yeni can, fark (- kayıp, + kazanç).</summary>
        public event Action<int, int> HealthChanged;
        /// <summary>Düşmanın vuruşu sonuçlandı: yedi, blokladı, gardı kırıldı ya da savuşturdu.</summary>
        public event Action<StrikeReport> PlayerStruck;
        /// <summary>Dövüş bitti: kazandı mı, öldü mü, kaç canı kaldı. Raunt geçilince de ölünce de tam bir kez gelir.</summary>
        public event Action<FightResult> FightEnded;
        /// <summary>Süre doldu ama can kaldı: raunt uzatmaya girdi.</summary>
        public event Action OvertimeStarted;
        public event Action WeakSwingRejected;
        public event Action<bool, bool> SpecialHitTriggered;
        public event Action<bool, int, bool> ParryResolved;

        private void Awake()
        {
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();
            defense.autoStartRound = false;
            _detector = FindAnyObjectByType<AttackDetector>();

            CombatInputGate.Ensure(gameObject);
            if (GetComponent<RunStatusHud>() == null) gameObject.AddComponent<RunStatusHud>();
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
            _telegraph = EnemyCombatTelegraph.Ensure(gameObject);
            PlayerMovement.Ensure(gameObject);
            PhoneHandSync.Ensure(gameObject);
            EnemySteps.Ensure(gameObject);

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
        }

        private void OnDisable()
        {
            ClearPlayerStun();
            if (defense != null) defense.CombatResolved -= OnCombatResolved;
            if (_detector != null) _detector.AttackEmitted -= OnAttackEmitted;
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
            if (PlayerStunRemaining > 0f)
            {
                if (Model.State != RoundState.Running)
                {
                    ClearPlayerStun();
                }
                else
                {
                    PlayerStunRemaining = Mathf.Max(0f, PlayerStunRemaining - Time.deltaTime);
                    if (PlayerStunRemaining <= 0f)
                        ClearPlayerStun();
                }
            }

            if (Model.State == RoundState.Running)
            {
                Model.Player.Tick(Time.deltaTime);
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
            ClearPlayerStun();
            defense.Coordinator.EndRound();
            _recentHitSectors.Clear();
            _suppressedAttackId = -1;
            if (_swingJudge != null) _swingJudge.ResetHistory();
            Model.ResetToMenu();
        }

        public bool ApplyParrySuccess(int bonusDamage = 20, int bonusPoints = 300, long attackId = -1)
        {
            if (attackId > 0) _suppressedAttackId = attackId;
            var scoreBefore = Model.Score;
            var healthBefore = Model.Player.Health;
            var defeated = Model.ApplyParrySuccess(bonusDamage, bonusPoints);
            var gained = Model.Score - scoreBefore;
            ParryResolved?.Invoke(true, gained, defeated);
            Debug.Log($"[RoundManager] Savuşturma başarılı! +{gained} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman savuşturmayla düştü");
                OnEnemyDefeated(healthBefore);
            }
            return defeated;
        }

        /// <summary>
        /// Düşmanın vuruşu ulaştı; response oyuncunun o andaki savunması. Savuşturmanın düşmana etkisi için
        /// ayrıca ApplyParrySuccess çağrılır.
        /// </summary>
        public StrikeReport TakeStrike(EnemyStrike strike, StrikeResponse response)
        {
            var healthBefore = Model.Player.Health;
            if (!Model.TryTakeStrike(strike, response, out var report)) return report;
            if (report.Landed) _recentHitSectors.Clear();
            if (report.Result == StrikeResult.Critical && !report.Died) PlayerStunRemaining = PlayerStunDuration;

            PlayerStruck?.Invoke(report);
            NotifyHealth(healthBefore);
            if (report.Landed) ParryResolved?.Invoke(false, 0, false);
            Debug.Log($"[RoundManager] Düşman vurdu: {report.Result}, hasar={report.Damage}, can={Model.Player.Health}/{Model.Player.MaxHealth}, gard={Model.Player.Guard:0}");
            if (report.Died) EndRun();
            return report;
        }

        /// <summary>Gard savuşturmayla kırıldı; efekt ve HUD isabetle kırılmadaki gibi tepki versin.</summary>
        public void AnnounceGuardBreak() => SpecialHitTriggered?.Invoke(false, true);

        private void ClearPlayerStun()
        {
            PlayerStunRemaining = 0f;
        }

        /// <summary>Hikâye dövüşünü başlatır. PlayerStats önceden verilmiş olmalı; bitince FightEnded gelir.</summary>
        public void StartFight(RoundPlan plan, IEnumerable<PerkId> perks)
        {
            defense.Coordinator.EndRound();
            Model.StartRun(plan, perks);
            BeginFight();
        }

        private void BeginFight()
        {
            ClearPlayerStun();
            _clearDelay = clearDelaySeconds;
            if (_telegraph != null) _telegraph.BossRound = Plan.IsBoss;
            _recentHitSectors.Clear();
            _suppressedAttackId = -1;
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
            var dead = Model.TimeUp();
            NotifyHealth(healthBefore);
            if (dead)
            {
                EndRun();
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
            ClearPlayerStun();
            defense.Coordinator.EndRound();
        }

        private void OnEnemyDefeated(int healthBefore)
        {
            NotifyHealth(healthBefore);
            defense.Coordinator.OnKnockedOut();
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
            if (result.AttackId > 0 && result.AttackId == _suppressedAttackId)
            {
                _suppressedAttackId = -1;
                return;
            }

            var effectiveResult = result;
            if (_telegraph != null && _telegraph.IsStaggered && result.Outcome == CombatOutcome.Blocked)
                effectiveResult = new CombatResult(result.AttackId, CombatOutcome.Hit);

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
                if (verdict != SwingVerdict.WeakOrCircular && _telegraph != null &&
                    _telegraph.AbsorbBlock(SectorOf(effectiveResult.AttackId), isPower ? 1f : SpeedOf(effectiveResult.AttackId)))
                {
                    isGuardBreak = true;
                    effectiveResult = new CombatResult(effectiveResult.AttackId, CombatOutcome.Hit);
                }
                else
                {
                    isPower = false;
                    Model.Player.Strain(BlockedSwingStrain);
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
            var healthBefore = Model.Player.Health;
            var trading = _telegraph != null && _telegraph.IsCounterActive;
            var defeated = Model.Resolve(effectiveResult.Outcome, bonusDamage, bonusPoints, trading ? TradeDamageScale : 1f);
            if (isPower || isGuardBreak)
                SpecialHitTriggered?.Invoke(isPower, isGuardBreak);
            ResultApplied?.Invoke(effectiveResult, Model.Score - scoreBefore, defeated);
            Debug.Log($"[RoundManager] {effectiveResult.Outcome} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth} süre={Model.TimeRemaining:0}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman düştü");
                OnEnemyDefeated(healthBefore);
            }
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
