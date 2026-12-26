using System;
using System.Collections.Generic;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Round
{
    public class RoundManager : MonoBehaviour
    {
        public const float PlayerStunDuration = 2.2f;
        private const int GuardBreakPoints = 250;
        /// <summary>Gardı kırık düşmana inen her darbenin ek hasarı.</summary>
        private const int OpenGuardDamage = 10;

        public EnemyDefenseLink defense;
        public RoundSettings settings = new RoundSettings();
        public Key restartKey = Key.Enter;
        [Tooltip("Son düşman düştükten sonra raunt kapanmadan beklenen süre; düşüş görünsün.")]
        public float clearDelaySeconds = 1.2f;

        private readonly Dictionary<long, AttackDirectionSector> _attackSectors = new Dictionary<long, AttackDirectionSector>();
        private readonly Queue<long> _sectorOrder = new Queue<long>();
        private readonly List<AttackDirectionSector> _recentHitSectors = new List<AttackDirectionSector>();

        private AttackDetector _detector;
        private SwingJudge _swingJudge;
        private EnemyCombatTelegraph _telegraph;
        private long _suppressedAttackId = -1;
        private bool _stunActive;
        private float _clearDelay;
        private bool _runRecorded = true;
        private IReadOnlyList<PerkDefinition> _offer = Array.Empty<PerkDefinition>();

        public RoundModel Model { get; private set; }
        public float PlayerStunRemaining { get; private set; }
        public bool IsPlayerStunned => PlayerStunRemaining > 0f;
        public RoundPlan Plan => Model.Plan;
        /// <summary>Kalıcı ilerleme: rütbe, şan, görev, rekor.</summary>
        public Career Career => GamePreferences.Career;
        /// <summary>Son biten koşu; hiç koşu bitmediyse null.</summary>
        public RunSummary LastRun { get; private set; }
        public RoundClearInfo LastClear { get; private set; }
        /// <summary>Seçim bekleyen ödüller; seçim yoksa boş.</summary>
        public IReadOnlyList<PerkDefinition> Offer => _offer;
        public string EnemyTitle => Plan.IsBoss
            ? RunDirector.BossName(Model.RoundNumber)
            : _telegraph != null ? _telegraph.CurrentEnemyTitle : string.Empty;

        public event Action<CombatResult, int, bool> ResultApplied;
        /// <summary>Raunt kapandı; hedef tuttu ya da koşu bitti. Ayrıntı için RoundCleared / RunEnded.</summary>
        public event Action RoundFinished;
        /// <summary>Can değişti: yeni can, fark (-1 kayıp, + kazanç).</summary>
        public event Action<int, int> LivesChanged;
        /// <summary>Süre doldu ama can kaldı: raunt uzatmaya girdi.</summary>
        public event Action OvertimeStarted;
        public event Action<RoundClearInfo> RoundCleared;
        public event Action<IReadOnlyList<PerkDefinition>> RewardsOffered;
        public event Action<PerkDefinition> PerkChosen;
        /// <summary>Koşu bitti ve kaydedildi (yenilgi).</summary>
        public event Action<RunSummary> RunEnded;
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
            _telegraph = EnemyCombatTelegraph.Ensure(gameObject);

            GamePreferences.ApplyTo(settings);
            GamePreferences.ApplyDifficultyToDefense(defense, 0f);
            GamePreferences.ApplyMouseSensitivity();
            GamePreferences.ApplySwordHand();
            Model = new RoundModel(settings);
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
            if (FindAnyObjectByType<MainMenu>() == null)
                BeginRun();
        }

        private void OnApplicationQuit() => RecordRun();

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
            else if (Model.State == RoundState.Finished && Model.Outcome == RoundOutcome.Defeated && RestartPressed())
            {
                CombatInputGate.Release("round_end");
                Restart();
            }
        }

        public void StartNewGame()
        {
            var sword = FindAnyObjectByType<SwordController>();
            if (sword != null) sword.ResetCalibration();
            Restart();
        }

        /// <summary>Yeni koşu başlatır. Yarım kalan koşunun kazancı kaydedilir.</summary>
        public void Restart()
        {
            RecordRun();
            defense.Coordinator.EndRound();
            GamePreferences.ApplyTo(settings);
            BeginRun();
        }

        /// <summary>Sonraki raunda geçer; koşu bittiyse yenisini başlatır. Ödül seçimi bekliyorsa bir şey yapmaz.</summary>
        public void NextRound()
        {
            if (_offer.Count > 0) return;
            if (Model.Outcome != RoundOutcome.Cleared)
            {
                Restart();
                return;
            }
            Model.StartNextRound(RunDirector.PlanFor(Model.RoundNumber + 1, settings));
            BeginFight();
        }

        /// <summary>Sunulan ödüllerden birini alır ve sonraki rauntu başlatır.</summary>
        public void ChoosePerk(int index)
        {
            if (index < 0 || index >= _offer.Count) return;
            var perk = _offer[index];
            _offer = Array.Empty<PerkDefinition>();
            var livesBefore = Model.Lives;
            Model.TakePerk(perk.Id);
            NotifyLives(livesBefore);
            PerkChosen?.Invoke(perk);
            Debug.Log($"[RoundManager] Yükseltme alındı: {perk.Name}");
            NextRound();
        }

        public void ReturnToMenu()
        {
            RecordRun();
            ClearPlayerStun();
            _offer = Array.Empty<PerkDefinition>();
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
            var livesBefore = Model.Lives;
            var defeated = Model.ApplyParrySuccess(bonusDamage, bonusPoints);
            var gained = Model.Score - scoreBefore;
            ParryResolved?.Invoke(true, gained, defeated);
            Debug.Log($"[RoundManager] Savuşturma başarılı! +{gained} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman savuşturmayla düştü");
                OnEnemyDefeated(livesBefore);
            }
            return defeated;
        }

        /// <summary>Düşman oyuncuya vurdu: bir can gider, oyuncu sersemler.</summary>
        public void ApplyParryFailure(float stunSeconds = PlayerStunDuration)
        {
            var livesBefore = Model.Lives;
            var dead = Model.LoseLife(LifeLossReason.EnemyStrike);
            NotifyLives(livesBefore);
            _recentHitSectors.Clear();
            if (Model.State == RoundState.Running)
            {
                PlayerStunRemaining = Mathf.Max(0f, stunSeconds);
                if (PlayerStunRemaining > 0f)
                {
                    _stunActive = true;
                    CombatInputGate.Suspend("player_stun", true);
                }
            }
            ParryResolved?.Invoke(false, 0, false);
            Debug.Log($"[RoundManager] Karşı saldırı isabet etti: can={Model.Lives}, {PlayerStunRemaining:0.0} sn sersemlik");
            if (dead) EndRun();
        }

        /// <summary>Gard savuşturmayla kırıldı; efekt ve HUD isabetle kırılmadaki gibi tepki versin.</summary>
        public void AnnounceGuardBreak() => SpecialHitTriggered?.Invoke(false, true);

        private void ClearPlayerStun()
        {
            PlayerStunRemaining = 0f;
            if (!_stunActive) return;
            _stunActive = false;
            CombatInputGate.Release("player_stun");
        }

        private bool RestartPressed()
        {
            return Keyboard.current != null && Keyboard.current[restartKey].wasPressedThisFrame;
        }

        private void BeginRun()
        {
            _runRecorded = false;
            Model.StartRun(RunDirector.PlanFor(1, settings));
            BeginFight();
        }

        private void BeginFight()
        {
            ClearPlayerStun();
            _offer = Array.Empty<PerkDefinition>();
            _clearDelay = clearDelaySeconds;
            if (_telegraph != null) _telegraph.BossRound = Plan.IsBoss;
            _recentHitSectors.Clear();
            _suppressedAttackId = -1;
            if (_swingJudge != null) _swingJudge.ResetHistory();
            GamePreferences.ApplyDifficultyToDefense(defense, Plan.Pressure);
            GamePreferences.ApplyMouseSensitivity();
            GamePreferences.ApplySwordHand();
            defense.Coordinator.StartRound();
            Debug.Log($"[RoundManager] Raunt {Model.RoundNumber} başladı: hedef={Plan.TargetDefeats}{(Plan.IsBoss ? " (boss)" : string.Empty)}, {Model.TimeRemaining:0} sn, düşman canı={Model.EnemyMaxHealth}, can={Model.Lives}");
        }

        private void OnTimeUp()
        {
            var livesBefore = Model.Lives;
            var dead = Model.LoseLife(LifeLossReason.TimeUp);
            NotifyLives(livesBefore);
            if (dead)
            {
                EndRun();
                return;
            }
            OvertimeStarted?.Invoke();
            Debug.Log($"[RoundManager] Süre doldu, uzatma: can={Model.Lives}");
        }

        private void ClearRound()
        {
            var livesBefore = Model.Lives;
            LastClear = Model.Clear();
            StopFight();
            NotifyLives(livesBefore);
            _offer = PerkCatalog.Offer(Model.Perks, Career.Rank, 3, n => UnityEngine.Random.Range(0, n));
            RoundFinished?.Invoke();
            RoundCleared?.Invoke(LastClear);
            RewardsOffered?.Invoke(_offer);
            Debug.Log($"[RoundManager] Raunt {Model.RoundNumber} geçildi: skor={Model.Score}, süre bonusu={LastClear.TimeBonus}");
        }

        private void EndRun()
        {
            StopFight();
            RecordRun();
            RoundFinished?.Invoke();
            RunEnded?.Invoke(LastRun);
            Debug.Log($"[RoundManager] Koşu bitti: skor={Model.Score}, raunt={Model.RoundNumber}, düşürülen={Model.Totals.Defeats}. Yeni koşu için {restartKey}.");
        }

        private void StopFight()
        {
            ClearPlayerStun();
            defense.Coordinator.EndRound();
        }

        /// <summary>Koşunun kazancını bir kez kaydeder.</summary>
        private void RecordRun()
        {
            if (_runRecorded) return;
            _runRecorded = true;
            if (Model.Score == 0 && Model.Outcome != RoundOutcome.Defeated) return;
            LastRun = GamePreferences.RecordRun(Model);
        }

        private void OnEnemyDefeated(int livesBefore)
        {
            NotifyLives(livesBefore);
            defense.Coordinator.OnKnockedOut();
        }

        private void NotifyLives(int before)
        {
            if (Model.Lives != before) LivesChanged?.Invoke(Model.Lives, Model.Lives - before);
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
            var livesBefore = Model.Lives;
            var defeated = Model.Resolve(effectiveResult.Outcome, bonusDamage, bonusPoints);
            if (isPower || isGuardBreak)
                SpecialHitTriggered?.Invoke(isPower, isGuardBreak);
            ResultApplied?.Invoke(effectiveResult, Model.Score - scoreBefore, defeated);
            Debug.Log($"[RoundManager] {effectiveResult.Outcome} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth} süre={Model.TimeRemaining:0}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman düştü");
                OnEnemyDefeated(livesBefore);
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
