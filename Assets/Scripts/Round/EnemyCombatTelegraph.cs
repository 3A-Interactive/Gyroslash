using System;
using System.Collections.Generic;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;
using UnityEngine.Rendering;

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

        private const float StrikeDuration = 0.28f;
        private const float StaggerDuration = 0.90f;
        private const float InitialCooldown = 2.8f;
        private const float MinParryDelay = 0.16f;
        private const float MaxAngleErrorDeg = 34f;
        private const float MinParrySpeed = 0.42f;
        private const float MinParryConfidence = 0.70f;

        private static readonly float[] CutAngles = { 0f, 180f, 35f, 145f, 215f, 325f, 270f };
        private static readonly string[] CutLabels =
        {
            "Sağa Kes!",
            "Sola Kes!",
            "Sağ Üste Kes!",
            "Sol Üste Kes!",
            "Sol Alta Kes!",
            "Sağ Alta Kes!",
            "Aşağı Kes!"
        };

        public RoundManager round;
        public EnemyDefenseLink defense;
        public EnemyVisual enemyVisual;

        private readonly List<Material> _createdMaterials = new List<Material>();
        private readonly List<Material> _shieldMaterials = new List<Material>();
        private AttackDetector _detector;
        private PauseMenu _pauseMenu;
        private Transform _lUpper;
        private Transform _lHand;
        private Transform _rUpper;
        private Transform _rLower;
        private Transform _rHand;
        private Transform _spine;
        private Quaternion _animRestRot = Quaternion.identity;
        private Vector3 _shieldBaseScale = Vector3.one * 0.9f;
        private bool _hasAnimRestRot;
        private bool _wasKnockedOut;

        private ParticleSystem _glintFx;
        private ParticleSystem.MainModule _glintMain;
        private ParticleSystem.EmissionModule _glintEmission;
        private Texture2D _glintTex;

        private CounterPhase _phase = CounterPhase.Idle;
        private int _counterDirIndex = -1;
        private int _blocksSinceCounter;
        private int _lastStartCount = -1;
        private int _armorTier = 1;
        private float _cooldown = InitialCooldown;
        private float _timeSinceCounter;
        private float _phaseTimer;
        private float _activeTelegraphDuration = 1.60f;
        private float _telegraphBlend;
        private float _koBlend;

        public bool IsCounterActive => _phase == CounterPhase.Telegraph;
        public bool IsStaggered => _phase == CounterPhase.Stagger;

        public float CounterProgress => _phase == CounterPhase.Telegraph && _activeTelegraphDuration > 0f
            ? Mathf.Clamp01(_phaseTimer / _activeTelegraphDuration)
            : 0f;

        public float TargetSwingAngle { get; private set; }
        public string CounterDirectionLabel { get; private set; } = string.Empty;

        public string CurrentEnemyTitle => TitleForRound(_armorTier);

        public static string TitleForRound(int roundNumber)
        {
            return roundNumber >= 3 ? "Arena Şampiyonu" : roundNumber == 2 ? "Zırhlı Gladyatör" : "Savaşçı";
        }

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
                _animRestRot = anim.transform.localRotation;
                _hasAnimRestRot = true;
                _lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                _rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                _spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                ApplyEnemyMaterialFinish(anim.transform);
            }

            if (enemyVisual != null && enemyVisual.shield != null)
            {
                _shieldBaseScale = enemyVisual.shield.localScale;
                var shieldRenderers = enemyVisual.shield.GetComponentsInChildren<Renderer>(true);
                for (var i = 0; i < shieldRenderers.Length; i++)
                {
                    var mat = shieldRenderers[i].material;
                    if (mat == null) continue;
                    _createdMaterials.Add(mat);
                    _shieldMaterials.Add(mat);
                }
            }

            ApplyArmorTier(1, 0);

            CreateGlintParticles();

            if (round != null) round.ResultApplied += OnResultApplied;
            if (_detector != null) _detector.AttackEmitted += OnAttackEmitted;
        }

        private void OnDestroy()
        {
            if (defense != null) defense.DefensePaused = false;
            if (round != null) round.ResultApplied -= OnResultApplied;
            if (_detector != null) _detector.AttackEmitted -= OnAttackEmitted;
            if (_glintFx != null) Destroy(_glintFx.gameObject);
            if (_glintTex != null) Destroy(_glintTex);
            for (var i = 0; i < _createdMaterials.Count; i++)
                if (_createdMaterials[i] != null) Destroy(_createdMaterials[i]);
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
                var rNum = Mathf.Max(1, round.Model.RoundNumber);
                ApplyArmorTier(ComputeWaveTier(rNum, round.Model.Defeats), rNum + round.Model.Defeats);
            }

            if (round.Model.State != RoundState.Running)
            {
                _wasKnockedOut = false;
                ResetState();
                return;
            }

            if (round.Model.EnemyHealth <= 0)
            {
                _wasKnockedOut = true;
                ResetState();
                return;
            }

            if (_wasKnockedOut)
            {
                _wasKnockedOut = false;
                var rNum = Mathf.Max(1, round.Model.RoundNumber);
                ApplyArmorTier(ComputeWaveTier(rNum, round.Model.Defeats), rNum + round.Model.Defeats);
            }

            if (_pauseMenu != null && _pauseMenu.IsPaused)
                return;

            var dt = Time.deltaTime;
            var roundNum = Mathf.Max(1, round.Model.RoundNumber);

            switch (_phase)
            {
                case CounterPhase.Idle:
                    if (round.IsPlayerStunned)
                        break;
                    _cooldown = Mathf.Max(0f, _cooldown - dt);
                    _timeSinceCounter += dt;
                    if (_cooldown <= 0f &&
                        IsObserving() &&
                        (_blocksSinceCounter >= 2 || _timeSinceCounter >= GamePreferences.ParryPeriodicSeconds(roundNum)))
                    {
                        BeginCounter(roundNum);
                    }
                    break;

                case CounterPhase.Telegraph:
                    _phaseTimer += dt;
                    if (_phaseTimer >= _activeTelegraphDuration)
                    {
                        _phase = CounterPhase.Strike;
                        _phaseTimer = 0f;
                        _cooldown = GamePreferences.ParryCooldownSeconds(roundNum);
                        StopGlint();
                        round.ApplyParryFailure();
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

            if (defense != null)
                defense.DefensePaused = _phase == CounterPhase.Telegraph || _phase == CounterPhase.Stagger;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var running = round != null && round.Model != null && round.Model.State == RoundState.Running;
            var alive = running && round.Model.EnemyHealth > 0;
            var knockedOut = running &&
                             (round.Model.EnemyHealth <= 0 ||
                              (defense != null && defense.Fsm != null && defense.Fsm.CurrentState == DefenseState.KnockedOut));

            if (!running)
                _koBlend = 0f;
            else
                _koBlend = Mathf.MoveTowards(_koBlend, knockedOut ? 1f : 0f, (knockedOut ? 2.8f : 3.2f) * dt);

            UpdateGuardPreview(alive && !knockedOut, dt);
            UpdateCounterPose(alive && !knockedOut);
            UpdateIdleBreathing(alive && !knockedOut);
            UpdateKnockedOutPose();
        }

        private void OnResultApplied(CombatResult result, int points, bool defeated)
        {
            if (defeated)
            {
                _phase = CounterPhase.Idle;
                _phaseTimer = 0f;
                _blocksSinceCounter = 0;
                _cooldown = 2.4f;
                _timeSinceCounter = Mathf.Min(_timeSinceCounter, 3.0f);
                _telegraphBlend = 0f;
                StopGlint();
                return;
            }

            if (result.Outcome == CombatOutcome.Blocked && _phase == CounterPhase.Idle)
                _blocksSinceCounter++;
        }

        private void OnAttackEmitted(AttackEvent e)
        {
            if (_phase != CounterPhase.Telegraph) return;
            if (_pauseMenu != null && _pauseMenu.IsPaused) return;
            if (round == null || round.Model == null || round.Model.State != RoundState.Running || round.Model.EnemyHealth <= 0)
                return;
            if (_phaseTimer < MinParryDelay || e.Phase == AttackPhase.Cancelled) return;

            var angleDiff = Mathf.Abs(Mathf.DeltaAngle(e.SwingAngle, TargetSwingAngle));
            var requiredConfidence = e.Phase == AttackPhase.Started ? 0.78f : MinParryConfidence;

            if (e.Speed >= MinParrySpeed && e.Confidence >= requiredConfidence && angleDiff <= MaxAngleErrorDeg)
            {
                _phase = CounterPhase.Stagger;
                _phaseTimer = 0f;
                _cooldown = GamePreferences.ParryCooldownSeconds(Mathf.Max(1, round.Model.RoundNumber));
                TriggerParryGlintBurst();
                round.ApplyParrySuccess(20, 300, e.AttackId);
            }
        }

        private bool IsObserving()
        {
            return defense != null &&
                   defense.Fsm != null &&
                   defense.Fsm.CurrentState == DefenseState.Observing;
        }

        private void BeginCounter(int roundNumber)
        {
            var next = UnityEngine.Random.Range(0, CutAngles.Length);
            if (next == _counterDirIndex)
                next = (next + 1 + UnityEngine.Random.Range(0, CutAngles.Length - 1)) % CutAngles.Length;
            _counterDirIndex = next;

            TargetSwingAngle = CutAngles[_counterDirIndex];
            CounterDirectionLabel = CutLabels[_counterDirIndex];
            _activeTelegraphDuration = GamePreferences.ParryWindowSeconds(roundNumber);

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
            _koBlend = 0f;
            _wasKnockedOut = false;
            if (defense != null) defense.DefensePaused = false;
            StopGlint();
        }

        private void ResetState()
        {
            _phase = CounterPhase.Idle;
            _phaseTimer = 0f;
            _blocksSinceCounter = 0;
            _timeSinceCounter = 0f;
            _telegraphBlend = 0f;
            if (defense != null) defense.DefensePaused = false;
            StopGlint();
        }

        private static int ComputeWaveTier(int roundNumber, int defeats)
        {
            var wave = Mathf.Max(0, roundNumber - 1) + Mathf.Max(0, defeats);
            return (wave % 3) + 1;
        }

        private void ApplyArmorTier(int tier, int shieldIndex)
        {
            _armorTier = Mathf.Clamp(tier, 1, 3);
            var activated = 0;
            if (enemyVisual != null && enemyVisual.animator != null)
            {
                var parts = enemyVisual.animator.GetComponentsInChildren<Transform>(true);
                for (var i = 0; i < parts.Length; i++)
                {
                    var part = parts[i];
                    var n = part.name;
                    if (n.StartsWith("A1_"))
                    {
                        var on = _armorTier == 1;
                        part.gameObject.SetActive(on);
                        if (on) activated++;
                    }
                    else if (n.StartsWith("A2_"))
                    {
                        var on = _armorTier == 2;
                        part.gameObject.SetActive(on);
                        if (on) activated++;
                    }
                    else if (n.StartsWith("A3_"))
                    {
                        var on = _armorTier == 3;
                        part.gameObject.SetActive(on);
                        if (on) activated++;
                    }
                    else if (n == "Full_Helmets")
                    {
                        part.gameObject.SetActive(_armorTier == 2);
                    }
                    else if (n == "Hoods")
                    {
                        part.gameObject.SetActive(_armorTier == 3);
                    }
                    else if (n == "Hair")
                    {
                        part.gameObject.SetActive(_armorTier == 1);
                    }
                    else if (n == "Beard")
                    {
                        part.gameObject.SetActive(_armorTier != 2);
                    }
                    else if (n == "Head_Equipments" || n == "Body_Equipments" || n == "Leg_Equipments" || n == "Hand_Equipments")
                    {
                        part.gameObject.SetActive(true);
                    }
                }
            }

            ApplyShieldAppearance(shieldIndex);
            Debug.Log($"[EnemyCombatTelegraph] Görünüm değişti: seviye={_armorTier} ({CurrentEnemyTitle}), aktif zırh parçası={activated}");
        }

        private void ApplyShieldAppearance(int shieldIndex)
        {
            if (enemyVisual == null || enemyVisual.shield == null) return;

            var variants = new List<GameObject>();
            for (var i = 0; i < 4; i++)
            {
                var v = enemyVisual.shield.Find($"ShieldVariant_{i}");
                if (v != null) variants.Add(v.gameObject);
            }

            if (variants.Count > 0)
            {
                var activeIndex = Mathf.Abs(shieldIndex) % variants.Count;
                for (var i = 0; i < variants.Count; i++)
                    variants[i].SetActive(i == activeIndex);
            }

            var scaleMult = _armorTier == 1 ? 1.0f : _armorTier == 2 ? 1.08f : 1.15f;
            enemyVisual.shield.localScale = _shieldBaseScale * scaleMult;

            var tint = _armorTier == 1
                ? Color.white
                : _armorTier == 2
                    ? new Color(0.60f, 0.65f, 0.74f)
                    : new Color(0.92f, 0.45f, 0.34f);
            var metallic = _armorTier == 1 ? 0.1f : _armorTier == 2 ? 0.55f : 0.65f;
            for (var i = 0; i < _shieldMaterials.Count; i++)
            {
                var mat = _shieldMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            }
        }

        private void ApplyEnemyMaterialFinish(Transform root)
        {
            var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var smr = renderers[i];
                var mat = smr.material;
                if (mat == null) continue;
                _createdMaterials.Add(mat);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.36f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.44f);
            }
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
                StopGlint();
                return;
            }

            var restRightHand = new Vector3(0.3f, -0.5f, 0.2f);
            var windupHand = GetWindupHandPosition();

            switch (_phase)
            {
                case CounterPhase.Telegraph:
                {
                    var progress = CounterProgress;
                    var blend = Smooth(Mathf.Clamp01(progress / 0.35f));
                    PoseRightArm(Vector3.Lerp(restRightHand, windupHand, blend));
                    UpdateGlint(progress);
                    break;
                }

                case CounterPhase.Strike:
                {
                    StopGlint();
                    var progress = Mathf.Clamp01(_phaseTimer / StrikeDuration);
                    var slashEnd = new Vector3(0.04f, 0.06f, 0.68f);
                    var pose = progress < 0.45f
                        ? Vector3.Lerp(windupHand, slashEnd, Smooth(progress / 0.45f))
                        : Vector3.Lerp(slashEnd, restRightHand, Smooth((progress - 0.45f) / 0.55f));
                    PoseRightArm(pose);
                    break;
                }

                case CounterPhase.Stagger:
                {
                    StopGlint();
                    var progress = Mathf.Clamp01(_phaseTimer / StaggerDuration);
                    var recoil = 1f - Smooth(progress);
                    if (enemyVisual != null && enemyVisual.animator != null)
                        enemyVisual.animator.transform.localPosition += new Vector3(0f, 0f, -0.34f * recoil);
                    if (_spine != null && enemyVisual != null)
                        _spine.rotation = Quaternion.AngleAxis(-32f * recoil, enemyVisual.transform.right) * _spine.rotation;
                    if (_lUpper != null && enemyVisual != null)
                        _lUpper.rotation = Quaternion.AngleAxis(35f * recoil, enemyVisual.transform.forward) * _lUpper.rotation;
                    if (_lHand != null && enemyVisual != null && enemyVisual.shield != null)
                        enemyVisual.shield.position = _lHand.position + enemyVisual.transform.rotation * enemyVisual.shieldOffset;
                    var openHand = Vector3.Lerp(restRightHand, new Vector3(0.62f, -0.10f, -0.18f), recoil);
                    PoseRightArm(openHand);
                    break;
                }
            }
        }

        private void UpdateIdleBreathing(bool alive)
        {
            if (!alive || _phase != CounterPhase.Idle || _spine == null || enemyVisual == null) return;
            var breathe = Mathf.Sin(Time.time * 2.2f) * 2.2f;
            _spine.rotation = Quaternion.AngleAxis(breathe, enemyVisual.transform.right) * _spine.rotation;
        }

        private void UpdateKnockedOutPose()
        {
            if (enemyVisual == null || enemyVisual.animator == null || !_hasAnimRestRot) return;
            var animTransform = enemyVisual.animator.transform;
            if (_koBlend <= 0.001f)
            {
                animTransform.localRotation = _animRestRot;
                return;
            }

            var k = Smooth(_koBlend);
            animTransform.localPosition += new Vector3(0f, -0.68f * k, -0.35f * k);
            animTransform.localRotation = _animRestRot * Quaternion.Euler(68f * k, 0f, 12f * k);

            if (_lHand != null && enemyVisual.shield != null)
                enemyVisual.shield.position = _lHand.position + enemyVisual.transform.rotation * enemyVisual.shieldOffset;
        }

        private Vector3 GetWindupHandPosition()
        {
            switch (_counterDirIndex)
            {
                case 0:
                    return new Vector3(-0.48f, 0.10f, 0.16f);
                case 1:
                    return new Vector3(0.58f, 0.10f, 0.04f);
                case 2:
                    return new Vector3(-0.40f, -0.22f, 0.18f);
                case 3:
                    return new Vector3(0.54f, -0.24f, 0.06f);
                case 4:
                    return new Vector3(0.56f, 0.48f, -0.04f);
                case 5:
                    return new Vector3(-0.36f, 0.50f, 0.12f);
                default:
                    return new Vector3(0.16f, 0.70f, -0.06f);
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

        private void CreateGlintParticles()
        {
            var go = new GameObject("AxeGlintParticles");
            go.transform.SetParent(transform, false);
            _glintFx = go.AddComponent<ParticleSystem>();
            _glintFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            _glintMain = _glintFx.main;
            _glintMain.loop = true;
            _glintMain.playOnAwake = false;
            _glintMain.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            _glintMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            _glintMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            _glintMain.startColor = new Color(2.4f, 1.85f, 0.55f, 1f);
            _glintMain.simulationSpace = ParticleSystemSimulationSpace.World;
            _glintMain.maxParticles = 96;

            _glintEmission = _glintFx.emission;
            _glintEmission.enabled = false;
            _glintEmission.rateOverTime = 36f;

            var shape = _glintFx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.09f;

            var sizeLife = _glintFx.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            _glintTex = CreateSparkTexture(32);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _glintTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _glintTex);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                _createdMaterials.Add(mat);
                var psr = _glintFx.GetComponent<ParticleSystemRenderer>();
                psr.sharedMaterial = mat;
            }
        }

        private void UpdateGlint(float progress)
        {
            if (_glintFx == null || _rHand == null || enemyVisual == null) return;
            _glintFx.transform.position = _rHand.position + enemyVisual.transform.rotation * new Vector3(0f, 0.32f, 0.14f);
            var urgent = progress >= 0.68f;
            _glintMain.startColor = urgent
                ? new Color(2.8f, 0.72f, 0.28f, 1f)
                : new Color(2.4f, 1.85f, 0.55f, 1f);
            if (!_glintEmission.enabled)
            {
                _glintEmission.enabled = true;
                _glintFx.Play();
            }
        }

        private void StopGlint()
        {
            if (_glintFx == null) return;
            if (_glintEmission.enabled)
                _glintEmission.enabled = false;
        }

        private void TriggerParryGlintBurst()
        {
            if (_glintFx == null || enemyVisual == null) return;
            StopGlint();
            if (_lUpper != null && _rUpper != null)
            {
                var chest = (_lUpper.position + _rUpper.position) * 0.5f;
                _glintFx.transform.position = chest + enemyVisual.transform.rotation * new Vector3(0f, 0.14f, 0.34f);
            }
            _glintMain.startColor = new Color(3.2f, 2.7f, 1.25f, 1f);
            _glintFx.Emit(38);
        }

        private static Texture2D CreateSparkTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    var a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
