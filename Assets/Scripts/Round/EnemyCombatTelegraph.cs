using System;
using System.Collections.Generic;
using EnemyDefense.Combatants;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Motion;
using Gyroslash.Phone;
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
            Stagger,
            ChainPause
        }

        private const float StrikeDuration = 0.28f;
        /// <summary>Silah hazırlığın sonunda ulaşmış olsun diye savurma bu kadar önce başlar.</summary>
        private const float StrikeLead = StrikeDuration * 0.45f;
        /// <summary>Vuruş indikten sonra geç kalan savuşturma ve bloğa tanınan pay (telefon gecikmesi).</summary>
        private const float ImpactGrace = 0.07f;
        /// <summary>Karşılanan vuruştan sonra düşmanın açık kaldığı süre: bloklayan oyuncunun karşılık fırsatı.</summary>
        private const float RecoverSeconds = 0.35f;
        /// <summary>Boşa vuran düşman daha uzun açıkta kalır: kaçmanın ödülü.</summary>
        private const float WhiffRecoverSeconds = 0.8f;
        /// <summary>Fırsat kollayan düşman bu kadar bekledikten sonra oyuncu sallasa da saldırır.</summary>
        private const float ForceAttackAfter = 0.5f;
        /// <summary>Oyuncunun gardı kırılınca düşman kritik için bu kadar sonra atılır.</summary>
        private const float PunishDelay = 0.3f;
        /// <summary>Savururken yakalanan oyuncu bu kadar fazla hasar alır.</summary>
        private const float CounterHitScale = 1.25f;
        private const float CounterHitSeconds = 0.35f;
        private const float LungeDistance = 0.12f;
        private const float StaggerDuration = 0.90f;
        private const float PerfectStaggerDuration = 1.50f;
        private const float ChainPauseDuration = 0.30f;
        /// <summary>Zincirin ikinci vuruşu bu kadar kısa sürer.</summary>
        private const float ChainWindowScale = 0.85f;
        /// <summary>Aldatmada sahte yön, sürenin bu kadarında gösterilir; sonra süre baştan işler.</summary>
        private const float FeintPortion = 0.40f;
        /// <summary>Vuruşa bu kadar kala savuşturmak "kusursuz"dur. Parıltının ve HUD'un kızardığı an ile aynı.</summary>
        public const float PerfectParryProgress = ParryJudge.PerfectStart;
        private const float RiposteDelay = 0.25f;
        private const int GuardBreakPoints = 250;
        private const float InitialCooldown = 2.0f;
        private const float MinParrySpeed = 0.42f;
        private const float MinParryConfidence = 0.70f;

        // Vuruşun geldiği taraf, ekranda: 0 sağ, 90 üst, 180 sol. Savuşturmak için de bu tarafa savrulur.
        private static readonly float[] AttackSides = { 0f, 180f, 90f, 45f, 135f };
        private static readonly string[] SideLabels =
        {
            "Sağdan!",
            "Soldan!",
            "Üstten!",
            "Sağ üstten!",
            "Sol üstten!"
        };

        public RoundManager round;
        public EnemyDefenseLink defense;
        public EnemyVisual enemyVisual;

        private readonly List<Material> _createdMaterials = new List<Material>();
        private readonly List<Material> _shieldMaterials = new List<Material>();
        private AttackDetector _detector;
        private SwordController _sword;
        private readonly BlockJudge _block = new BlockJudge();
        private readonly ParryJudge _parry = new ParryJudge();
        private readonly SwingPressure _pressure = new SwingPressure();
        private float _lastSwingAt = -10f;
        private float _readyFor;
        private float _recover = RecoverSeconds;
        private bool _strikeLanded;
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
        private CounterPlanner _planner;
        private CounterMove _move;
        private bool _showingFeint;
        private bool _chainFollowUp;
        private bool _chainAfterLanding;
        private bool _riposteReady;
        private float _staggerDuration = StaggerDuration;
        private Color _shieldTint = Color.white;
        private float _shownGuard = -1f;
        private const float BossScale = 1.12f;
        private const float ChampionStepIn = 0.05f;
        private const float BossStepIn = 0.08f;
        private Vector3 _bodyBaseScale = Vector3.one;
        private int _lastStartCount = -1;
        private int _armorTier = 1;
        private float _cooldown = InitialCooldown;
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
        /// <summary>Gelen vuruş ağır mı? Bloklamak gardı çok yorar, savuşturmak daha iyidir.</summary>
        public bool IsHeavyAttack => _phase == CounterPhase.Telegraph && _move.Heavy;
        /// <summary>Oyuncunun kılıcı şu an gelen vuruşu karşılayacak yerde mi?</summary>
        public bool IsPlayerCovering => _phase == CounterPhase.Telegraph && !_showingFeint && _block.IsBlocking;

        public string CurrentEnemyTitle => Profile.Title;

        public static string TitleForRound(int roundNumber)
        {
            return roundNumber >= 3 ? "Arena Şampiyonu" : roundNumber == 2 ? "Zırhlı Gladyatör" : "Savaşçı";
        }

        /// <summary>Şu anki düşmanın tipi.</summary>
        public EnemyProfile Profile { get; private set; } = EnemyProfile.Warrior;
        /// <summary>Patron rauntu mu? Raunt başlamadan önce verilir; o rauntun düşmanı patron gibi görünür ve dövüşür.</summary>
        public bool BossRound { get; set; }
        /// <summary>Oyuncu yeni bir hareketi deniyor: düşman saldırı başlatmasın.</summary>
        public bool HoldAttacks { get; set; }
        /// <summary>Gard dayanıklılığı. Gösterge için Guard.Fraction (0-1) ve Guard.IsBroken yeter.</summary>
        public GuardStamina Guard { get; } = new GuardStamina(EnemyProfile.Warrior.GuardMax, EnemyProfile.Warrior.GuardBreakSeconds);
        public bool IsGuardBroken => Guard.IsBroken;

        public event Action<string> CounterStarted;
        /// <summary>Düşman aldattı: yön değişti, yeni yönün yazısı.</summary>
        public event Action<string> CounterRedirected;
        /// <summary>Son anda yapılan savuşturma. RoundManager.ParryResolved'dan hemen önce gelir.</summary>
        public event Action PerfectParried;
        /// <summary>Gard kırıldı; düşman bu kadar saniye açıkta.</summary>
        public event Action<float> GuardBroken;
        /// <summary>Yeni tipte düşman geldi.</summary>
        public event Action<EnemyProfile> EnemyChanged;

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
            _planner = new CounterPlanner(AttackSides.Length, () => UnityEngine.Random.Range(0f, 0.9999f));
            _detector = FindAnyObjectByType<AttackDetector>();
            _sword = FindAnyObjectByType<SwordController>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();

            if (enemyVisual != null && enemyVisual.animator != null && enemyVisual.animator.isHuman)
            {
                var anim = enemyVisual.animator;
                _animRestRot = anim.transform.localRotation;
                _bodyBaseScale = anim.transform.localScale;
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

            ApplyWave(0);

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
                if (round.Model.RoundNumber <= 1) _planner.Reset();
                ApplyWave(CurrentWave());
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
                ApplyWave(CurrentWave());
            }

            if (_pauseMenu != null && _pauseMenu.IsPaused)
                return;

            var dt = Time.deltaTime;
            Guard.Tick(dt);

            switch (_phase)
            {
                case CounterPhase.Idle:
                    if (round.IsPlayerStunned || HoldAttacks)
                        break;
                    _cooldown = Mathf.Max(0f, _cooldown - dt);
                    if (_cooldown > 0f || !CanStartAttack)
                    {
                        _readyFor = 0f;
                        break;
                    }
                    _readyFor += dt;
                    if (_riposteReady || IsObserving() || (_readyFor >= ForceAttackAfter && !IsDodging()))
                        BeginCounter();
                    break;

                case CounterPhase.Telegraph:
                    _phaseTimer += dt;
                    if (_showingFeint)
                    {
                        if (_phaseTimer >= _activeTelegraphDuration * FeintPortion)
                        {
                            _showingFeint = false;
                            _phaseTimer = 0f;
                            ShowDirection(_move.Direction);
                            CounterRedirected?.Invoke(CounterDirectionLabel);
                        }
                    }
                    else
                    {
                        TrackBlock(dt);
                        if (_phaseTimer >= _activeTelegraphDuration + ImpactGrace) Land();
                    }
                    break;

                case CounterPhase.Strike:
                    _phaseTimer += dt;
                    if (_phaseTimer >= StrikeLead + ImpactGrace + _recover)
                        _phase = CounterPhase.Idle;
                    break;

                case CounterPhase.Stagger:
                    _phaseTimer += dt;
                    if (_phaseTimer >= _staggerDuration)
                        _phase = CounterPhase.Idle;
                    break;

                case CounterPhase.ChainPause:
                    _phaseTimer += dt;
                    if (_phaseTimer >= ChainPauseDuration)
                    {
                        _chainFollowUp = true;
                        BeginMove(_planner.PlanFollowUp(), ChainWindowScale);
                    }
                    break;
            }

            var open = _phase == CounterPhase.Stagger || (_phase == CounterPhase.Strike && !_strikeLanded);
            if (open) _pressure.Reset();
            _pressure.Step(Time.time);
            if (defense != null)
            {
                defense.DefensePaused = open || _phase == CounterPhase.Telegraph || _phase == CounterPhase.ChainPause;
                defense.Alert = _pressure.IsAlert;
            }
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

            // Büyük zırhlı düşman ayaktayken de birebir kılıcın ucunun dışında kalıyordu; bir adım önde dursun.
            if (enemyVisual != null && enemyVisual.animator != null)
                enemyVisual.animator.transform.localPosition += Vector3.forward * (BossRound ? BossStepIn : _armorTier == 3 ? ChampionStepIn : 0f);

            UpdateGuardPreview(alive && !knockedOut, dt);
            UpdateCounterPose(alive && !knockedOut);
            UpdateIdleBreathing(alive && !knockedOut);
            UpdateKnockedOutPose();
            UpdateShieldWear();
        }

        private void OnResultApplied(CombatResult result, int points, bool defeated)
        {
            if (defeated)
            {
                _phase = CounterPhase.Idle;
                _phaseTimer = 0f;
                _cooldown = InitialCooldown;
                _telegraphBlend = 0f;
                StopGlint();
                return;
            }

            if (result.Outcome == CombatOutcome.Hit && !IsStaggered && (_phase != CounterPhase.Strike || _strikeLanded)) _pressure.OnHit();

            // Savuruşu boşa çıktı ya da kalkana çarptı: düşman hemen cezalandırabilir.
            if (result.Outcome != CombatOutcome.Hit && _phase == CounterPhase.Idle &&
                UnityEngine.Random.value < Profile.RiposteChance)
            {
                _riposteReady = true;
                _cooldown = Mathf.Min(_cooldown, RiposteDelay);
            }
        }

        private void OnAttackEmitted(AttackEvent e)
        {
            if (e.Phase != AttackPhase.Cancelled)
            {
                _lastSwingAt = Time.time;
                _pressure.OnSwing(Time.time);
            }
            if (_phase != CounterPhase.Telegraph) return;
            if (_pauseMenu != null && _pauseMenu.IsPaused) return;
            if (round == null || round.Model == null || round.Model.State != RoundState.Running || round.Model.EnemyHealth <= 0)
                return;
            // Aldatmaya erken atlayan ceza yemez, ama savuşturmuş da sayılmaz.
            if (_showingFeint || e.Phase == AttackPhase.Cancelled) return;

            var requiredConfidence = e.Phase == AttackPhase.Started ? 0.78f : MinParryConfidence;
            var clear = e.Speed >= MinParrySpeed && e.Confidence >= requiredConfidence;
            var response = _parry.Judge(e.AttackId, e.SwingAngle, clear, e.Phase == AttackPhase.Ended,
                TargetSwingAngle, CounterProgress, Time.time);
            if (response == StrikeResponse.None) return;
            // Gardı kırık oyuncuyu yalnızca kusursuz savuşturma kurtarır.
            if (round.Player.IsGuardBroken && response != StrikeResponse.PerfectParry) return;
            ResolveParry(e.AttackId, response == StrikeResponse.PerfectParry);
        }

        /// <summary>Oyuncunun kılıcı gelen vuruşun tarafında mı tutuluyor?</summary>
        private void TrackBlock(float dt)
        {
            if (_sword == null || !_sword.HasLiveData)
            {
                _block.Reset();
                return;
            }
            var toView = _sword.reference != null ? Quaternion.Inverse(_sword.reference.rotation) : Quaternion.identity;
            _block.Step(TargetSwingAngle, toView * _sword.BladeDirection, toView * _sword.PositionOffset, dt);
        }

        private EnemyStrike StrikeOf(CounterMove move, float damageScale = 1f) => new EnemyStrike(
            Mathf.RoundToInt((move.Heavy ? Profile.HeavyDamage : Profile.LightDamage) * damageScale),
            move.Heavy ? Profile.HeavyGuardCost : Profile.LightGuardCost, move.Heavy, TargetSwingAngle);

        /// <summary>Vuruş savuşturulmadan indi: blok varsa gard, yoksa can gider.</summary>
        private void Land()
        {
            var evaded = PlayerMovement.Instance != null && !PlayerMovement.Instance.StrikeLands(TargetSwingAngle, _move.Heavy);
            var blocking = !evaded && _block.IsBlocking;
            var caughtSwinging = !blocking && Time.time - _lastSwingAt < CounterHitSeconds;
            var strike = StrikeOf(_move, caughtSwinging ? CounterHitScale : 1f);
            var chained = _move.Chained && !evaded;
            // Açık, savunana verilir: vuruşu yiyen oyuncunun karşısında düşman kalkanını indirmez.
            _strikeLanded = !evaded && !blocking;
            _recover = evaded ? WhiffRecoverSeconds : RecoverSeconds;
            _phase = chained ? CounterPhase.ChainPause : CounterPhase.Strike;
            _phaseTimer = chained ? 0f : StrikeLead + ImpactGrace;
            _chainAfterLanding = chained;
            _chainFollowUp = false;
            _cooldown = NextInterval();
            StopGlint();
            _planner.Record(_move.Direction, blocking || evaded);

            var report = round.TakeStrike(strike,
                evaded ? StrikeResponse.Evade : blocking ? StrikeResponse.Block : StrikeResponse.None);
            if (report.Result == StrikeResult.GuardBroken) _cooldown = PunishDelay;
        }

        private void ResolveParry(long attackId, bool perfect)
        {
            _planner.Record(_move.Direction, true);
            TriggerParryGlintBurst();
            _phaseTimer = 0f;
            _cooldown = NextInterval();

            var broke = Guard.Drain(perfect ? GuardStamina.PerfectParryCost : GuardStamina.ParryCost);
            var chained = _move.Chained && !broke;
            _phase = chained ? CounterPhase.ChainPause : CounterPhase.Stagger;
            // Zincirin sonunu getiren de kusursuz kadar uzun açık kazanır.
            _chainAfterLanding = false;
            _staggerDuration = perfect || _chainFollowUp ? PerfectStaggerDuration : StaggerDuration;
            _chainFollowUp = false;

            var damage = (chained ? 10 : 20) + (perfect ? 10 : 0);
            var points = (chained ? 150 : 300) + (perfect ? 200 : 0) + (broke ? GuardBreakPoints : 0);
            if (perfect) PerfectParried?.Invoke();
            round.TakeStrike(StrikeOf(_move), perfect ? StrikeResponse.PerfectParry : StrikeResponse.Parry);
            round.ApplyParrySuccess(damage, points, attackId);
            if (broke && round.Model.EnemyHealth > 0)
            {
                OpenGuard();
                round.AnnounceGuardBreak();
            }
        }

        /// <summary>Bloklanan darbe gardı yıpratır. Gardı kırdıysa true: darbe geçer.</summary>
        public bool AbsorbBlock(AttackDirectionSector? sector, float speed01)
        {
            if (!Guard.Block(sector, speed01)) return false;
            OpenGuard();
            return true;
        }

        /// <summary>Üç ayrı yönden art arda isabet gardı ayrıca yıpratır. Kırdıysa true.</summary>
        public bool PressureGuard()
        {
            if (!Guard.Drain(GuardStamina.VarietyCost)) return false;
            OpenGuard();
            return true;
        }

        private void OpenGuard()
        {
            _phase = CounterPhase.Stagger;
            _phaseTimer = 0f;
            _staggerDuration = Guard.BreakRemaining;
            _showingFeint = false;
            _chainFollowUp = false;
            _riposteReady = false;
            _cooldown = Mathf.Max(_cooldown, 1f);
            // Aynı karede gelen ikinci temas da açık garda insin.
            if (defense != null) defense.DefensePaused = true;
            GuardBroken?.Invoke(Guard.BreakRemaining);
        }

        private float Pace => GamePreferences.EnemyAttackPace(round.Model.Plan.Pressure);

        /// <summary>Sıradaki saldırıya kadar bekleme; ezberlenmesin diye biraz oynar.</summary>
        private float NextInterval() => Profile.AttackInterval * Pace * UnityEngine.Random.Range(0.75f, 1.25f);

        private bool IsObserving()
        {
            return defense != null &&
                   defense.Fsm != null &&
                   defense.Fsm.CurrentState == DefenseState.Observing;
        }

        /// <summary>Uzaktan sallamasın. Yürüme yoksa mesafe zaten sabittir.</summary>
        private static bool CanStartAttack => PlayerMovement.Instance == null || PlayerMovement.Instance.EnemyInRange;

        private bool IsDodging() =>
            defense != null && defense.Fsm != null && defense.Fsm.CurrentState == DefenseState.Dodging;

        private void BeginCounter()
        {
            _chainFollowUp = false;
            BeginMove(_planner.Plan(Profile), 1f);
        }

        private void ShowDirection(int index)
        {
            _counterDirIndex = index;
            TargetSwingAngle = AttackSides[index];
            CounterDirectionLabel = SideLabels[index];
            _block.Reset();
        }

        private void BeginMove(CounterMove move, float windupScale)
        {
            _move = move;
            _showingFeint = move.IsFeint;
            ShowDirection(move.IsFeint ? move.FeintDirection : move.Direction);
            _activeTelegraphDuration = Profile.WindupFor(move.Heavy, Pace * windupScale);
            _readyFor = 0f;
            _riposteReady = false;

            _phase = CounterPhase.Telegraph;
            _phaseTimer = 0f;
            CounterStarted?.Invoke(CounterDirectionLabel);
        }

        private void ResetRoundState()
        {
            _phase = CounterPhase.Idle;
            _phaseTimer = 0f;
            _cooldown = InitialCooldown;
            _riposteReady = false;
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
            _riposteReady = false;
            _showingFeint = false;
            _chainFollowUp = false;
            Guard.Refill();
            _telegraphBlend = 0f;
            if (defense != null) defense.DefensePaused = false;
            StopGlint();
        }

        /// <summary>Kaçıncı düşman, 0'dan başlar.</summary>
        private int CurrentWave() => Mathf.Max(0, round.Model.RoundNumber - 1) + Mathf.Max(0, round.Model.Defeats);

        /// <summary>Yeni düşman: görünüm, dövüş tipi ve gard birlikte değişir.</summary>
        private void ApplyWave(int wave)
        {
            var kind = round.Model.Plan.EnemyAt(round.Model.Defeats);
            var tier = BossRound ? 3 : kind.HasValue ? (int)kind.Value : wave % 3 + 1;
            Profile = BossRound ? EnemyProfile.Boss : EnemyProfile.ForTier(tier);
            Guard.Configure(Profile.GuardMax, Profile.GuardBreakSeconds);
            _pressure.Reset();
            if (defense != null) defense.ApplyProfile(Profile, wave);
            ApplyArmorTier(tier, wave);
            if (enemyVisual != null && enemyVisual.animator != null)
                enemyVisual.animator.transform.localScale = _bodyBaseScale * (BossRound ? BossScale : 1f);
            EnemyChanged?.Invoke(Profile);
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
                    : BossRound
                        ? new Color(0.95f, 0.76f, 0.28f)
                        : new Color(0.92f, 0.45f, 0.34f);
            var metallic = _armorTier == 1 ? 0.1f : _armorTier == 2 ? 0.55f : 0.65f;
            for (var i = 0; i < _shieldMaterials.Count; i++)
            {
                var mat = _shieldMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            }
            _shieldTint = tint;
            _shownGuard = -1f;
        }

        /// <summary>Gard yarının altına inince kalkan kızarmaya başlar: göstergeye bakmadan da anlaşılsın.</summary>
        private void UpdateShieldWear()
        {
            var guard = Guard.IsBroken ? 0f : Guard.Fraction;
            if (Mathf.Abs(guard - _shownGuard) < 0.01f) return;
            _shownGuard = guard;
            var color = Color.Lerp(_shieldTint, new Color(1f, 0.22f, 0.10f), Mathf.Clamp01(1f - guard * 2f) * 0.85f);
            for (var i = 0; i < _shieldMaterials.Count; i++)
            {
                var mat = _shieldMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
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
            if (!activeRound || _phase == CounterPhase.Idle || (_phase == CounterPhase.ChainPause && !_chainAfterLanding) || _rUpper == null || _rLower == null || _rHand == null || _lUpper == null)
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
                    var untilStrike = _activeTelegraphDuration - StrikeLead;
                    if (!_showingFeint && _phaseTimer >= untilStrike)
                    {
                        PoseStrike(_phaseTimer - untilStrike, windupHand, restRightHand);
                        break;
                    }
                    var blend = Smooth(Mathf.Clamp01(CounterProgress / 0.35f));
                    PoseRightArm(Vector3.Lerp(restRightHand, windupHand, blend));
                    TwistTorso(blend);
                    UpdateGlint(CounterProgress);
                    break;
                }

                case CounterPhase.Strike:
                    PoseStrike(_phaseTimer, windupHand, restRightHand);
                    break;

                case CounterPhase.ChainPause:
                    PoseStrike(StrikeLead + ImpactGrace + _phaseTimer, windupHand, restRightHand);
                    break;

                case CounterPhase.Stagger:
                {
                    StopGlint();
                    var stagger = StaggerPose.Evaluate(_phaseTimer, _staggerDuration);
                    var recoil = stagger.Open;
                    if (enemyVisual != null && enemyVisual.animator != null)
                        enemyVisual.animator.transform.localPosition += new Vector3(0f, 0f, stagger.Forward);
                    if (_spine != null && enemyVisual != null)
                        _spine.rotation = Quaternion.AngleAxis(stagger.Sway, enemyVisual.transform.forward) *
                                          Quaternion.AngleAxis(stagger.Lean, enemyVisual.transform.right) * _spine.rotation;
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

        /// <summary>Silah vuruş yönünden oyuncuya iner; gövde de bir adım üstüne gelir.</summary>
        private void PoseStrike(float time, Vector3 windupHand, Vector3 restHand)
        {
            StopGlint();
            var progress = Mathf.Clamp01(time / StrikeDuration);
            var slashEnd = new Vector3(0.04f, 0.06f, 0.68f);
            var pose = progress < 0.45f
                ? Vector3.Lerp(windupHand, slashEnd, Smooth(progress / 0.45f))
                : Vector3.Lerp(slashEnd, restHand, Smooth((progress - 0.45f) / 0.55f));
            var lunge = progress < 0.45f ? Smooth(progress / 0.45f) : 1f - Smooth((progress - 0.45f) / 0.55f);
            enemyVisual.animator.transform.localPosition += Vector3.forward * (LungeDistance * lunge);
            PoseRightArm(pose);
        }

        /// <summary>Gövde vuruşun geldiği tarafa döner: yazıyı okumadan da anlaşılsın.</summary>
        private void TwistTorso(float blend)
        {
            if (_spine == null) return;
            var side = -Mathf.Cos(TargetSwingAngle * Mathf.Deg2Rad);
            var lean = _move.Heavy ? -14f : -8f;
            _spine.rotation = Quaternion.AngleAxis(18f * side * blend, enemyVisual.transform.up) *
                              Quaternion.AngleAxis(lean * blend, enemyVisual.transform.right) * _spine.rotation;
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
                case 3:
                    return new Vector3(-0.36f, 0.50f, 0.12f);
                case 4:
                    return new Vector3(0.56f, 0.48f, -0.04f);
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
            var urgent = !_showingFeint && progress >= PerfectParryProgress;
            _glintMain.startSize = new ParticleSystem.MinMaxCurve(_move.Heavy ? 0.12f : 0.06f, _move.Heavy ? 0.24f : 0.14f);
            _glintMain.startColor = urgent || _move.Heavy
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
