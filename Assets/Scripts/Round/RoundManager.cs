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

        private readonly Dictionary<long, AttackDirectionSector> _attackSectors = new Dictionary<long, AttackDirectionSector>();
        private readonly Queue<long> _sectorOrder = new Queue<long>();
        private readonly List<AttackDirectionSector> _recentHitSectors = new List<AttackDirectionSector>();

        private AttackDetector _detector;
        private SwingJudge _swingJudge;
        private EnemyCombatTelegraph _telegraph;
        private long _suppressedAttackId = -1;
        private bool _stunActive;

        public RoundModel Model { get; private set; }
        public float PlayerStunRemaining { get; private set; }
        public bool IsPlayerStunned => PlayerStunRemaining > 0f;

        public event Action<CombatResult, int, bool> ResultApplied;
        public event Action RoundFinished;
        public event Action WeakSwingRejected;
        public event Action<bool, bool> SpecialHitTriggered;
        public event Action<bool, int, bool> ParryResolved;

        private void Awake()
        {
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();
            defense.autoStartRound = false;
            _detector = FindAnyObjectByType<AttackDetector>();

            CombatInputGate.Ensure(gameObject);
            ArenaCameraDirector.Ensure(gameObject);
            if (FindAnyObjectByType<RoundAudio>() == null) gameObject.AddComponent<RoundAudio>();
            if (FindAnyObjectByType<ArenaEnvironment>() == null) gameObject.AddComponent<ArenaEnvironment>();
            _swingJudge = SwingJudge.Ensure(gameObject);
            SwordSwingAnimator.Ensure(gameObject);
            SwordModeNotice.Ensure(gameObject);
            SwordSlashFx.Ensure(gameObject);
            CombatImpactFx.Ensure(gameObject);
            _telegraph = EnemyCombatTelegraph.Ensure(gameObject);

            GamePreferences.ApplyTo(settings);
            GamePreferences.ApplyDifficultyToDefense(defense);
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
                Begin(1);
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
                Model.Tick(Time.deltaTime);
                if (Model.State == RoundState.Finished)
                    Finish();
            }
            else if (Model.State == RoundState.Finished && RestartPressed())
            {
                CombatInputGate.Release("round_end");
                NextRound();
            }
        }

        public void StartNewGame()
        {
            defense.Coordinator.EndRound();
            GamePreferences.ApplyTo(settings);
            var sword = FindAnyObjectByType<SwordController>();
            if (sword != null) sword.ResetCalibration();
            Begin(1);
        }

        public void Restart()
        {
            defense.Coordinator.EndRound();
            GamePreferences.ApplyTo(settings);
            Begin(1);
        }

        public void NextRound()
        {
            defense.Coordinator.EndRound();
            Begin(Model.RoundNumber + 1);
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
            var defeated = Model.ApplyParrySuccess(bonusDamage, bonusPoints);
            var gained = Model.Score - scoreBefore;
            ParryResolved?.Invoke(true, gained, defeated);
            Debug.Log($"[RoundManager] Savuşturma başarılı! +{gained} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman savuşturmayla düştü");
                defense.Coordinator.OnKnockedOut();
            }
            return defeated;
        }

        public void ApplyParryFailure(float stunSeconds = PlayerStunDuration)
        {
            Model.ApplyParryFailure(0f);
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
            Debug.Log($"[RoundManager] Karşı saldırı isabet etti: {PlayerStunRemaining:0.0} sn sersemlik");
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

        private void Begin(int roundNumber)
        {
            ClearPlayerStun();
            _recentHitSectors.Clear();
            _suppressedAttackId = -1;
            if (_swingJudge != null) _swingJudge.ResetHistory();
            GamePreferences.ApplyDifficultyToDefense(defense);
            GamePreferences.ApplyMouseSensitivity();
            GamePreferences.ApplySwordHand();
            Model.Start(roundNumber);
            defense.Coordinator.StartRound();
            Debug.Log($"[RoundManager] Raunt {Model.RoundNumber} başladı: {settings.durationSeconds:0} sn, düşman canı={Model.EnemyMaxHealth}");
        }

        private void Finish()
        {
            ClearPlayerStun();
            defense.Coordinator.EndRound();
            RoundFinished?.Invoke();
            Debug.Log($"[RoundManager] Raunt bitti: skor={Model.Score} düşürülen={Model.Defeats}. Yeniden başlatmak için {restartKey}.");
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
                    bonusDamage += 5;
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
            var defeated = Model.Resolve(effectiveResult.Outcome, bonusDamage, bonusPoints);
            if (isPower || isGuardBreak)
                SpecialHitTriggered?.Invoke(isPower, isGuardBreak);
            ResultApplied?.Invoke(effectiveResult, Model.Score - scoreBefore, defeated);
            Debug.Log($"[RoundManager] {effectiveResult.Outcome} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth} süre={Model.TimeRemaining:0}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman düştü");
                defense.Coordinator.OnKnockedOut();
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
