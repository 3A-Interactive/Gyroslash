using System;
using System.Collections.Generic;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Round
{
    public class RoundManager : MonoBehaviour
    {
        public EnemyDefenseLink defense;
        public RoundSettings settings = new RoundSettings();
        public Key restartKey = Key.Enter;

        private readonly Dictionary<long, AttackDirectionSector> _attackSectors = new Dictionary<long, AttackDirectionSector>();
        private readonly Queue<long> _sectorOrder = new Queue<long>();
        private readonly List<AttackDirectionSector> _recentHitSectors = new List<AttackDirectionSector>();

        private AttackDetector _detector;
        private SwingJudge _swingJudge;
        private long _suppressedAttackId = -1;

        public RoundModel Model { get; private set; }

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
            SwordSlashFx.Ensure(gameObject);
            EnemyCombatTelegraph.Ensure(gameObject);

            GamePreferences.ApplyTo(settings);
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
            if (Model.State == RoundState.Running)
            {
                Model.Tick(Time.deltaTime);
                if (Model.State == RoundState.Finished)
                    Finish();
            }
            else if (Model.State == RoundState.Finished && RestartPressed())
            {
                NextRound();
            }
        }

        public void StartNewGame()
        {
            defense.Coordinator.EndRound();
            GamePreferences.ApplyTo(settings);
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

        public void ApplyParryFailure(float timePenaltySeconds = 3f)
        {
            var finished = Model.ApplyParryFailure(timePenaltySeconds);
            _recentHitSectors.Clear();
            ParryResolved?.Invoke(false, 0, false);
            Debug.Log($"[RoundManager] Karşı saldırı isabet etti: -{timePenaltySeconds:0} sn, kalan={Model.TimeRemaining:0}");
            if (finished) Finish();
        }

        private bool RestartPressed()
        {
            return Keyboard.current != null && Keyboard.current[restartKey].wasPressedThisFrame;
        }

        private void Begin(int roundNumber)
        {
            _recentHitSectors.Clear();
            _suppressedAttackId = -1;
            if (_swingJudge != null) _swingJudge.ResetHistory();
            Model.Start(roundNumber);
            defense.Coordinator.StartRound();
            Debug.Log($"[RoundManager] Raunt {Model.RoundNumber} başladı: {settings.durationSeconds:0} sn, düşman canı={Model.EnemyMaxHealth}");
        }

        private void Finish()
        {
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

            var isPower = false;
            var isGuardBreak = false;
            var bonusDamage = 0;
            var bonusPoints = 0;

            if (result.Outcome == CombatOutcome.Hit)
            {
                if (_swingJudge != null)
                {
                    var verdict = _swingJudge.EvaluateHit(result.AttackId);
                    if (verdict == SwingVerdict.WeakOrCircular)
                    {
                        WeakSwingRejected?.Invoke();
                        return;
                    }
                    isPower = verdict == SwingVerdict.Power;
                }

                isGuardBreak = RecordHitSectorAndCheckGuardBreak(result.AttackId);
                if (isPower)
                {
                    bonusDamage += 5;
                    bonusPoints += 50;
                }
                if (isGuardBreak)
                    bonusPoints += 250;
            }
            else
            {
                _recentHitSectors.Clear();
            }

            var scoreBefore = Model.Score;
            var defeated = Model.Resolve(result.Outcome, bonusDamage, bonusPoints);
            if (isPower || isGuardBreak)
                SpecialHitTriggered?.Invoke(isPower, isGuardBreak);
            ResultApplied?.Invoke(result, Model.Score - scoreBefore, defeated);
            Debug.Log($"[RoundManager] {result.Outcome} skor={Model.Score} kombo={Model.Combo} can={Model.EnemyHealth}/{Model.EnemyMaxHealth} süre={Model.TimeRemaining:0}");
            if (defeated)
            {
                Debug.Log("[RoundManager] Düşman düştü");
                defense.Coordinator.OnKnockedOut();
            }
        }

        private bool RecordHitSectorAndCheckGuardBreak(long attackId)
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
