using System;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;

namespace Gyroslash.Round
{
    [DefaultExecutionOrder(320)]
    public class EnemyCombatTelegraph : MonoBehaviour
    {
        private enum CounterPhase
        {
            Idle,
            Telegraph,
            Strike,
            Stagger
        }

        private const float TelegraphDuration = 1.15f;
        private const float StrikeDuration = 0.28f;
        private const float StaggerDuration = 0.65f;
        private const float CounterCooldown = 7f;
        private const float InitialCooldown = 5f;
        private const float PeriodicTriggerSeconds = 15f;

        public RoundManager round;
        public EnemyDefenseLink defense;
        public EnemyVisual enemyVisual;

        private AttackDetector _detector;
        private PauseMenu _pauseMenu;
        private Transform _lUpper;
        private Transform _rUpper;
        private Transform _rLower;
        private Transform _rHand;
        private Transform _spine;
        private GameObject _beacon;
        private Material _beaconMat;

        private CounterPhase _phase = CounterPhase.Idle;
        private int _counterDirIndex;
        private int _blocksSinceCounter;
        private int _lastStartCount = -1;
        private float _cooldown = InitialCooldown;
        private float _timeSinceCounter;
        private float _phaseTimer;
        private float _telegraphBlend;

        public bool IsCounterActive => _phase == CounterPhase.Telegraph;

        public float CounterProgress => _phase == CounterPhase.Telegraph
            ? Mathf.Clamp01(_phaseTimer / TelegraphDuration)
            : 0f;

        public string CounterDirectionLabel { get; private set; } = string.Empty;

        public event Action<string> CounterStarted;

        public static EnemyCombatTelegraph Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<EnemyCombatTelegraph>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<EnemyCombatTelegraph>() : null;
        }

        private void Start()
        {
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();
            if (enemyVisual == null) enemyVisual = FindAnyObjectByType<EnemyVisual>();
            _detector = FindAnyObjectByType<AttackDetector>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();

            if (enemyVisual != null && enemyVisual.animator != null && enemyVisual.animator.isHuman)
            {
                var anim = enemyVisual.animator;
                _lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                _spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            }

            CreateBeacon();

            if (round != null) round.ResultApplied += OnResultApplied;
            if (_detector != null) _detector.AttackEmitted += OnAttackEmitted;
        }

        private void OnDestroy()
        {
            if (round != null) round.ResultApplied -= OnResultApplied;
            if (_detector != null) _detector.AttackEmitted -= OnAttackEmitted;
            if (_beacon != null) Destroy(_beacon);
            if (_beaconMat != null) Destroy(_beaconMat);
        }

        private void Update()
        {
            if (round == null || round.Model == null)
            {
                ResetState();
                return;
            }

            if (round.Model.StartCount != _lastStartCount)
            {
                _lastStartCount = round.Model.StartCount;
                ResetRoundState();
            }

            if (round.Model.State != RoundState.Running || round.Model.EnemyHealth <= 0)
            {
                ResetState();
                return;
            }

            if (_pauseMenu != null && _pauseMenu.IsPaused)
                return;

            var dt = Time.deltaTime;
            switch (_phase)
            {
                case CounterPhase.Idle:
                    _cooldown = Mathf.Max(0f, _cooldown - dt);
                    _timeSinceCounter += dt;
                    if (_cooldown <= 0f &&
                        IsObserving() &&
                        (_blocksSinceCounter >= 2 || _timeSinceCounter >= PeriodicTriggerSeconds))
                    {
                        BeginCounter();
                    }
                    break;

                case CounterPhase.Telegraph:
                    _phaseTimer += dt;
                    if (_phaseTimer >= TelegraphDuration)
                    {
                        _phase = CounterPhase.Strike;
                        _phaseTimer = 0f;
                        _cooldown = CounterCooldown;
                        round.ApplyParryFailure(3f);
                    }
                    break;

                case CounterPhase.Strike:
                    _phaseTimer += dt;
                    if (_phaseTimer >= StrikeDuration)
                        _phase = CounterPhase.Idle;
                    break;

                case CounterPhase.Stagger:
                    _phaseTimer += dt;
                    if (_phaseTimer >= StaggerDuration)
                        _phase = CounterPhase.Idle;
                    break;
            }
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var activeRound = round != null && round.Model != null &&
                              round.Model.State == RoundState.Running &&
                              round.Model.EnemyHealth > 0;

            UpdateGuardPreview(activeRound, dt);
            UpdateCounterPose(activeRound);
        }

        private void OnResultApplied(CombatResult result, int points, bool defeated)
        {
            if (defeated)
            {
                ResetState();
                return;
            }

            if (result.Outcome == CombatOutcome.Blocked && _phase == CounterPhase.Idle)
                _blocksSinceCounter++;
        }

        private void OnAttackEmitted(AttackEvent e)
        {
            if (_phase != CounterPhase.Telegraph) return;
            if (_pauseMenu != null && _pauseMenu.IsPaused) return;
            if (e.Phase != AttackPhase.Started || e.Speed < 0.35f || _phaseTimer < 0.08f) return;
            if (round == null || round.Model == null || round.Model.State != RoundState.Running || round.Model.EnemyHealth <= 0)
                return;

            _phase = CounterPhase.Stagger;
            _phaseTimer = 0f;
            _cooldown = CounterCooldown;
            if (_beacon != null) _beacon.SetActive(false);
            round.ApplyParrySuccess(20, 300, e.AttackId);
        }

        private bool IsObserving()
        {
            return defense != null &&
                   defense.Fsm != null &&
                   defense.Fsm.CurrentState == DefenseState.Observing;
        }

        private void BeginCounter()
        {
            _counterDirIndex = (_counterDirIndex + 1) % 3;
            switch (_counterDirIndex)
            {
                case 0:
                    CounterDirectionLabel = "Soldan!";
                    break;
                case 1:
                    CounterDirectionLabel = "Sağdan!";
                    break;
                default:
                    CounterDirectionLabel = "Üstten!";
                    break;
            }

            _phase = CounterPhase.Telegraph;
            _phaseTimer = 0f;
            _blocksSinceCounter = 0;
            _timeSinceCounter = 0f;
            CounterStarted?.Invoke(CounterDirectionLabel);
        }

        private void ResetRoundState()
        {
            _phase = CounterPhase.Idle;
            _phaseTimer = 0f;
            _blocksSinceCounter = 0;
            _timeSinceCounter = 0f;
            _cooldown = InitialCooldown;
            _telegraphBlend = 0f;
            if (_beacon != null) _beacon.SetActive(false);
        }

        private void ResetState()
        {
            _phase = CounterPhase.Idle;
            _phaseTimer = 0f;
            _blocksSinceCounter = 0;
            _timeSinceCounter = 0f;
            _telegraphBlend = 0f;
            if (_beacon != null) _beacon.SetActive(false);
        }

        private void UpdateGuardPreview(bool activeRound, float dt)
        {
            if (enemyVisual == null || enemyVisual.shield == null)
            {
                _telegraphBlend = 0f;
                return;
            }

            var anticipated = activeRound &&
                              _phase == CounterPhase.Idle &&
                              IsObserving() &&
                              defense.AdaptiveStrategy != null
                ? defense.AdaptiveStrategy.AnticipatedAction
                : null;

            var showPreview = anticipated.HasValue && anticipated.Value != DefenseAction.Dodge;
            _telegraphBlend = Mathf.MoveTowards(_telegraphBlend, showPreview ? 1f : 0f, (showPreview ? 6f : 8f) * dt);
            if (_telegraphBlend <= 0.001f || !anticipated.HasValue)
                return;

            var t = Smooth(_telegraphBlend);
            Vector3 offset;
            Vector3 tiltEuler;
            switch (anticipated.Value)
            {
                case DefenseAction.GuardLeft:
                    offset = new Vector3(-0.12f, 0.14f, 0.04f);
                    tiltEuler = new Vector3(0f, 14f, 0f);
                    break;
                case DefenseAction.GuardRight:
                    offset = new Vector3(0.14f, 0.14f, 0.05f);
                    tiltEuler = new Vector3(0f, -14f, 0f);
                    break;
                default:
                    offset = new Vector3(0f, 0.26f, 0.04f);
                    tiltEuler = new Vector3(-18f, 0f, 0f);
                    break;
            }

            var rootRot = enemyVisual.transform.rotation;
            enemyVisual.shield.position += rootRot * (offset * t);
            enemyVisual.shield.rotation = enemyVisual.shield.rotation * Quaternion.Euler(tiltEuler * t);
        }

        private void UpdateCounterPose(bool activeRound)
        {
            if (!activeRound || _phase == CounterPhase.Idle || _rUpper == null || _rLower == null || _rHand == null || _lUpper == null)
            {
                if (_beacon != null && _beacon.activeSelf) _beacon.SetActive(false);
                return;
            }

            var restRightHand = new Vector3(0.3f, -0.5f, 0.2f);
            var windupHand = GetWindupHandPosition();

            switch (_phase)
            {
                case CounterPhase.Telegraph:
                {
                    var progress = Mathf.Clamp01(_phaseTimer / TelegraphDuration);
                    var blend = Smooth(Mathf.Clamp01(progress / 0.35f));
                    PoseRightArm(Vector3.Lerp(restRightHand, windupHand, blend));
                    UpdateBeacon(progress);
                    break;
                }

                case CounterPhase.Strike:
                {
                    var progress = Mathf.Clamp01(_phaseTimer / StrikeDuration);
                    var slashEnd = new Vector3(0.04f, 0.06f, 0.68f);
                    var pose = progress < 0.45f
                        ? Vector3.Lerp(windupHand, slashEnd, Smooth(progress / 0.45f))
                        : Vector3.Lerp(slashEnd, restRightHand, Smooth((progress - 0.45f) / 0.55f));
                    PoseRightArm(pose);
                    if (_beacon != null && _beacon.activeSelf) _beacon.SetActive(false);
                    break;
                }

                case CounterPhase.Stagger:
                {
                    var progress = Mathf.Clamp01(_phaseTimer / StaggerDuration);
                    var recoil = 1f - Smooth(progress);
                    if (_spine != null && enemyVisual != null)
                        _spine.rotation = Quaternion.AngleAxis(-24f * recoil, enemyVisual.transform.right) * _spine.rotation;
                    var openHand = Vector3.Lerp(restRightHand, new Vector3(0.54f, -0.22f, -0.05f), recoil);
                    PoseRightArm(openHand);
                    if (_beacon != null && _beacon.activeSelf) _beacon.SetActive(false);
                    break;
                }
            }
        }

        private Vector3 GetWindupHandPosition()
        {
            switch (_counterDirIndex)
            {
                case 0:
                    return new Vector3(-0.42f, 0.36f, 0.14f);
                case 1:
                    return new Vector3(0.56f, 0.30f, -0.04f);
                default:
                    return new Vector3(0.20f, 0.62f, -0.06f);
            }
        }

        private void PoseRightArm(Vector3 handLocal)
        {
            if (enemyVisual == null) return;
            var rootRot = enemyVisual.transform.rotation;
            var chest = (_lUpper.position + _rUpper.position) * 0.5f;
            var handWorld = chest + rootRot * handLocal;

            var upperLen = Vector3.Distance(_rUpper.position, _rLower.position);
            var lowerLen = Vector3.Distance(_rLower.position, _rHand.position);
            var shoulder = _rUpper.position;
            var toHand = handWorld - shoulder;
            var dist = Mathf.Clamp(toHand.magnitude, 0.05f, upperLen + lowerLen - 0.001f);
            var dir = toHand.normalized;

            var a = (upperLen * upperLen - lowerLen * lowerLen + dist * dist) / (2f * dist);
            var h = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - a * a));
            var bendHint = rootRot * new Vector3(0.7f, -1f, -0.3f);
            var bend = Vector3.ProjectOnPlane(bendHint, dir).normalized;
            var elbow = shoulder + dir * a + bend * h;

            _rUpper.rotation = Quaternion.FromToRotation(_rLower.position - _rUpper.position, elbow - _rUpper.position) * _rUpper.rotation;
            _rLower.rotation = Quaternion.FromToRotation(_rHand.position - _rLower.position, shoulder + dir * dist - _rLower.position) * _rLower.rotation;
        }

        private void CreateBeacon()
        {
            _beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _beacon.name = "ParryBeacon";
            _beacon.transform.SetParent(transform, false);
            var col = _beacon.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                Destroy(col);
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Standard");
            if (shader != null)
            {
                _beaconMat = new Material(shader);
                if (_beaconMat.HasProperty("_BaseColor")) _beaconMat.SetColor("_BaseColor", new Color(1f, 0.72f, 0.16f));
                if (_beaconMat.HasProperty("_Color")) _beaconMat.SetColor("_Color", new Color(1f, 0.72f, 0.16f));
                if (_beaconMat.HasProperty("_EmissionColor"))
                {
                    _beaconMat.EnableKeyword("_EMISSION");
                    _beaconMat.SetColor("_EmissionColor", new Color(2.6f, 1.55f, 0.25f));
                }
                var renderer = _beacon.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = _beaconMat;
            }

            _beacon.SetActive(false);
        }

        private void UpdateBeacon(float progress)
        {
            if (_beacon == null || _rHand == null || enemyVisual == null) return;
            if (!_beacon.activeSelf) _beacon.SetActive(true);

            _beacon.transform.position = _rHand.position + enemyVisual.transform.rotation * new Vector3(0f, 0.22f, 0.10f);
            var pulse = 0.14f + 0.08f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 18f));
            _beacon.transform.localScale = Vector3.one * pulse;

            if (_beaconMat != null)
            {
                var urgent = progress >= 0.68f;
                var emission = urgent ? new Color(3.0f, 0.45f, 0.20f) : new Color(2.6f, 1.55f, 0.25f);
                if (_beaconMat.HasProperty("_EmissionColor"))
                    _beaconMat.SetColor("_EmissionColor", emission);
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
