using System;
using EnemyDefense.Combatants;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Gyroslash.Round
{
    /// <summary>Düşmanın dövüşte şu an yaptığı iş. Görüntüsü bunu okur, bkz. EnemyPose.</summary>
    public enum EnemyAct
    {
        /// <summary>Gardını almış bekliyor.</summary>
        Ready,
        /// <summary>Silahını kaldırdı; vuruş SecondsToImpact sonra iner.</summary>
        Windup,
        /// <summary>Vuruş indi, silahını topluyor.</summary>
        Strike,
        /// <summary>Oku tutturan savuruş ya da kırılan gard onu sersemletti; vurulmaya açık.</summary>
        Stagger,
        /// <summary>Canı bitti, bitiriş okları sürüyor.</summary>
        Finisher,
        /// <summary>Yerde.</summary>
        Fallen
    }

    /// <summary>
    /// Düşmanın saldırıları: ne zaman, hangi yönden, kaç vuruş. Her vuruş ekranda bir oktur (QteRunner): oyuncu gösterilen
    /// yöne savurursa düşman sersemler, süre dolarsa vuruş iner. Tarzlar EnemyProfile'da; burada görüntü yok.
    /// </summary>
    [DefaultExecutionOrder(320)]
    public class EnemyCombatTelegraph : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            Windup,
            ComboPause,
            Recover,
            Stagger
        }

        /// <summary>Ok kapanırken yola çıkmış savuruşa tanınan pay (telefon gecikmesi).</summary>
        public const float ImpactGrace = 0.07f;
        private const float RecoverSeconds = 0.4f;
        private const float StaggerSeconds = 0.9f;
        /// <summary>Zincirin bütün okları tutunca düşman daha uzun açıkta kalır.</summary>
        private const float FullComboStaggerSeconds = 1.5f;
        /// <summary>Fırsat kollayan düşman bu kadar bekledikten sonra oyuncu sallasa da saldırır.</summary>
        private const float ForceAttackAfter = 0.5f;
        /// <summary>Ok, oyuncunun sürmekte olan savuruşunun üstüne çıkmasın.</summary>
        private const float SwingClearSeconds = 0.25f;
        private const float RiposteDelay = 0.25f;
        private const float FirstAttackDelay = 0.5f;
        private const float AfterReviveDelay = 1.5f;
        private const int CutDamage = 20;
        private const int BrokenComboDamage = 10;
        private const int LinkDamage = 8;
        private const int CutPoints = 300;
        private const int LinkPoints = 150;
        private const int GuardBreakPoints = 250;

        public RoundManager round;
        public EnemyDefenseLink defense;

        private readonly SwingPressure _pressure = new SwingPressure();
        private AttackDetector _detector;
        private QteRunner _qte;
        private PauseMenu _pauseMenu;
        private EnemyApproach _approach;
        private CounterPlanner _planner;
        private CounterMove _move;
        private Phase _phase;
        private float _timer;
        private float _lead;
        private float _prompt;
        private float _pause;
        private float _stagger;
        private int _blow;
        private int _direction;
        private bool _promptShown;
        private bool _comboBroken;
        private bool _punishing;
        private bool _staged;
        private float _cooldown;
        private float _readyFor;
        private bool _riposteReady;
        private float _lastSwingAt = -10f;
        private int _lastStartCount = -1;
        private bool _wasFallen;
        private int _bossPhase;

        // ---- Görüntü ve göstergeler için

        public EnemyAct Act { get; private set; }
        /// <summary>Bu iş ne zamandır sürüyor, saniye.</summary>
        public float ActSeconds { get; private set; }
        /// <summary>Windup, Strike ve Stagger'ın toplam süresi; ötekilerde 0.</summary>
        public float ActDuration { get; private set; }
        /// <summary>Kalkan silahın inmesine kalan süre; Windup dışında sonsuz.</summary>
        public float SecondsToImpact => _phase == Phase.Windup ? Mathf.Max(0f, _lead + _prompt - _timer) : float.PositiveInfinity;
        /// <summary>Vuruşun geldiği taraf, ekranda derece: 0 sağ, 90 üst, 180 sol. Kesilecek yön de budur.</summary>
        public float StrikeSide => QteDirections.AngleOf(_direction);
        public bool IsHeavy => _move.Heavy || _punishing;
        /// <summary>Düşman vurmaya hazırlanıyor; ok daha çıkmamış olabilir.</summary>
        public bool IsAttacking => _phase == Phase.Windup;
        public float AttackProgress => IsAttacking ? Mathf.Clamp01(_timer / (_lead + _prompt)) : 0f;
        public bool IsStaggered => _phase == Phase.Stagger;

        /// <summary>Görünüm ve tarz, 1-5; bkz. EnemyKind. Patron tarz değiştirse de görünümü değişmez.</summary>
        public int Kind { get; private set; } = 1;
        /// <summary>Dövüş başlamadan önce verilir.</summary>
        public bool BossRound { get; set; }
        /// <summary>Patronun adı; patron değilse null.</summary>
        public string BossName => BossRound && round != null && round.Model != null ? round.Plan.EnemyName : null;
        /// <summary>Şu anki dövüş tarzı.</summary>
        public EnemyProfile Profile { get; private set; } = EnemyProfile.Warrior;
        /// <summary>Oyuncu durmadan sallıyor: savuruşları garda çarpar.</summary>
        public bool IsFlurry => _pressure.IsFlurry && !IsStaggered && !IsGuardBroken;
        /// <summary>Gard dayanıklılığı. Gösterge için Guard.Fraction (0-1) ve Guard.IsBroken yeter.</summary>
        public GuardStamina Guard { get; } = new GuardStamina(EnemyProfile.Warrior.GuardMax, EnemyProfile.Warrior.GuardBreakSeconds);
        public bool IsGuardBroken => Guard.IsBroken;

        /// <summary>Oyuncu gelen vuruşu bu yöne keserek karşıladı.</summary>
        public event Action<float> CutTaken;
        /// <summary>Gard kırıldı; düşman bu kadar saniye açıkta.</summary>
        public event Action<float> GuardBroken;
        /// <summary>Yeni düşman geldi; Kind ve BossRound günceldir.</summary>
        public event Action<EnemyProfile> EnemyChanged;
        /// <summary>Patron yaralandı ve tarz değiştirdi.</summary>
        public event Action BossPhaseChanged;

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
            _detector = FindAnyObjectByType<AttackDetector>();
            _qte = FindAnyObjectByType<QteRunner>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            _approach = FindAnyObjectByType<EnemyApproach>();
            _planner = new CounterPlanner(QteDirections.Count, Roll, QteDirections.Follows);

            BringEnemy();
            if (round != null) round.ResultApplied += OnResultApplied;
            if (_detector != null) _detector.AttackEmitted += OnAttackEmitted;
            if (_qte == null) return;
            _qte.Cut += OnPromptCut;
            _qte.WrongWay += OnWrongWay;
        }

        private void OnDestroy()
        {
            if (defense != null) defense.DefensePaused = false;
            if (round != null) round.ResultApplied -= OnResultApplied;
            if (_detector != null) _detector.AttackEmitted -= OnAttackEmitted;
            if (_qte == null) return;
            _qte.Cut -= OnPromptCut;
            _qte.WrongWay -= OnWrongWay;
        }

        private void Update()
        {
            if (round == null || round.Model == null) return;
            var model = round.Model;
            var dt = Time.deltaTime;
            ActSeconds += dt;

            if (model.StartCount != _lastStartCount)
            {
                _lastStartCount = model.StartCount;
                _wasFallen = false;
                _planner.Reset();
                StandDown(FirstAttackDelay);
                if (model.State == RoundState.Running && !_staged) BringEnemy();
                if (model.State == RoundState.Running) ReadyEnemy();
                _staged = false;
            }

            if (model.State != RoundState.Running)
            {
                StandDown(FirstAttackDelay);
                _wasFallen = false;
                SetAct(model.Outcome == RoundOutcome.Cleared ? EnemyAct.Fallen : EnemyAct.Ready);
                PauseDefense(false);
                return;
            }

            if (model.EnemyHealth <= 0)
            {
                StandDown(FirstAttackDelay);
                _wasFallen = !model.EnemyDowned;
                SetAct(model.EnemyDowned ? EnemyAct.Finisher : EnemyAct.Fallen);
                PauseDefense(true);
                return;
            }

            if (_wasFallen)
            {
                _wasFallen = false;
                BringEnemy();
            }

            if (model.InLastStand)
            {
                StandDown(AfterReviveDelay);
                SetAct(EnemyAct.Ready);
                PauseDefense(true);
                return;
            }

            if (_pauseMenu != null && _pauseMenu.IsPaused) return;

            Guard.Tick(dt);
            StepPhase(dt);

            if (IsStaggered) _pressure.Reset();
            _pressure.Step(Time.time);
            // Ok çıkmadan önceki hazırlıkta savunması açık kalır: oyuncu boşluğa sallayıp bedava vuramasın.
            PauseDefense(IsStaggered || _promptShown);
            if (defense != null) defense.Alert = _pressure.IsAlert;
        }

        private void StepPhase(float dt)
        {
            _timer += dt;
            switch (_phase)
            {
                case Phase.Idle:
                    CheckBossPhase();
                    if (_approach != null && !_approach.InPlace) break;
                    if (_pressure.IsFlurry) _cooldown = Mathf.Min(_cooldown, RiposteDelay);
                    _cooldown = Mathf.Max(0f, _cooldown - dt);
                    if (_cooldown > 0f)
                    {
                        _readyFor = 0f;
                        break;
                    }
                    _readyFor += dt;
                    if (MayAttack()) BeginAttack();
                    break;

                case Phase.Windup:
                    if (!_promptShown)
                    {
                        if (_timer < _lead) break;
                        _promptShown = true;
                        _qte.OpenAttack(_direction, _blow + 1, _move.Combo);
                    }
                    _qte.SetAttackProgress((_timer - _lead) / _prompt);
                    if (_timer >= _lead + _prompt + ImpactGrace) Land();
                    break;

                case Phase.ComboPause:
                    if (_timer < _pause) break;
                    _blow++;
                    _direction = _planner.NextInCombo();
                    BeginBlow(0f);
                    break;

                case Phase.Recover:
                    if (_timer >= RecoverSeconds) Rest();
                    break;

                case Phase.Stagger:
                    if (_timer >= _stagger) Rest();
                    break;
            }
        }

        private bool MayAttack()
        {
            if (_readyFor >= ForceAttackAfter) return !IsDodging();
            return Time.time - _lastSwingAt >= SwingClearSeconds && (_riposteReady || IsObserving());
        }

        private void BeginAttack()
        {
            _move = _planner.Plan(Profile);
            _direction = _move.Direction;
            _blow = 0;
            _comboBroken = false;
            _punishing = _pressure.IsFlurry;
            _readyFor = 0f;
            _riposteReady = false;
            BeginBlow(Profile.LeadFor(Pace, Roll()));
        }

        private void BeginBlow(float lead)
        {
            _lead = lead;
            _prompt = QtePlan.Fit(Profile.PromptFor(_blow > 0, Pace) * round.Model.Stats.promptTime, _qte.UsesMouse);
            _promptShown = false;
            Enter(Phase.Windup, EnemyAct.Windup, _lead + _prompt);
        }

        private bool IsLastBlow => _blow + 1 >= _move.Combo;

        /// <summary>Oyuncu oku tutturdu.</summary>
        private void OnPromptCut(QteKind kind, float angle, long attackId)
        {
            if (kind != QteKind.Attack || _phase != Phase.Windup) return;
            _planner.Record(_direction, true);
            _pressure.Reset();
            _promptShown = false;
            CutTaken?.Invoke(angle);

            if (!IsLastBlow)
            {
                _pause = Profile.ComboPauseSeconds;
                Enter(Phase.ComboPause, EnemyAct.Stagger, _pause);
                round.ApplyCut(LinkDamage, LinkPoints, false, angle);
                return;
            }

            var fullCombo = _move.Combo > 1 && !_comboBroken;
            var broke = Guard.Drain(fullCombo ? GuardStamina.ComboCost : GuardStamina.CutCost);
            _cooldown = NextInterval();
            _stagger = fullCombo ? FullComboStaggerSeconds : StaggerSeconds;
            Enter(Phase.Stagger, EnemyAct.Stagger, _stagger);
            round.ApplyCut(_comboBroken ? BrokenComboDamage : CutDamage,
                (_comboBroken ? LinkPoints : CutPoints) + (broke ? GuardBreakPoints : 0), !_comboBroken, angle);
            if (!broke || round.Model.EnemyHealth <= 0) return;
            OpenGuard();
            round.AnnounceGuardBreak();
        }

        /// <summary>Oyuncu ok açıkken başka yöne savurdu: vuruş beklemeden iner.</summary>
        private void OnWrongWay(QteKind kind)
        {
            if (kind == QteKind.Attack && _phase == Phase.Windup) Land();
        }

        /// <summary>Okun süresi doldu ya da oyuncu yanlış yöne savurdu: vuruş indi.</summary>
        private void Land()
        {
            _promptShown = false;
            _qte.CloseAttack();
            _planner.Record(_direction, false);
            _comboBroken = true;
            _pause = Profile.ComboPauseSeconds;
            _cooldown = NextInterval();
            if (IsLastBlow) Enter(Phase.Recover, EnemyAct.Strike, RecoverSeconds);
            else Enter(Phase.ComboPause, EnemyAct.Strike, _pause);
            round.TakeStrike(new EnemyStrike(IsHeavy ? Profile.HeavyDamage : Profile.LightDamage, IsHeavy, StrikeSide));
        }

        private void Rest() => Enter(Phase.Idle, EnemyAct.Ready, 0f);

        private void Enter(Phase phase, EnemyAct act, float duration)
        {
            _phase = phase;
            _timer = 0f;
            Act = act;
            ActSeconds = 0f;
            ActDuration = duration;
        }

        private void SetAct(EnemyAct act)
        {
            if (Act == act) return;
            Act = act;
            ActSeconds = 0f;
            ActDuration = 0f;
        }

        /// <summary>Saldırıyı bırakır, ok açıksa kapatır.</summary>
        private void StandDown(float cooldown)
        {
            if (_promptShown && _qte != null) _qte.CloseAttack();
            _promptShown = false;
            _phase = Phase.Idle;
            _timer = 0f;
            _readyFor = 0f;
            _riposteReady = false;
            _cooldown = cooldown;
        }

        private void PauseDefense(bool paused)
        {
            if (defense != null) defense.DefensePaused = paused;
        }

        // ---- Oyuncunun savuruşları

        private void OnAttackEmitted(AttackEvent e)
        {
            if (e.Phase == AttackPhase.Cancelled) return;
            _lastSwingAt = Time.time;
            if (e.Phase == AttackPhase.Started) _pressure.OnSwingStarted(Time.time);
            else _pressure.OnSwing(Time.time);
        }

        private void OnResultApplied(CombatResult result, int points)
        {
            if (result.Outcome == CombatOutcome.Hit)
            {
                if (!IsStaggered) _pressure.OnHit();
                return;
            }
            // Savuruşu boşa çıktı ya da garda çarptı: düşman hemen cezalandırabilir.
            if (_phase != Phase.Idle || Roll() >= Profile.RiposteChance) return;
            _riposteReady = true;
            _cooldown = Mathf.Min(_cooldown, RiposteDelay);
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
            if (_promptShown) _qte.CloseAttack();
            _promptShown = false;
            _riposteReady = false;
            _stagger = Guard.BreakRemaining;
            _cooldown = Mathf.Max(_cooldown, 1f);
            Enter(Phase.Stagger, EnemyAct.Stagger, _stagger);
            // Aynı karede gelen ikinci temas da açık garda insin.
            PauseDefense(true);
            GuardBroken?.Invoke(Guard.BreakRemaining);
        }

        // ---- Düşman

        private float Pace => GamePreferences.EnemyAttackPace(round.Model.Plan.Pressure);

        /// <summary>Sıradaki saldırıya kadar bekleme; ezberlenmesin diye biraz oynar.</summary>
        private float NextInterval() => Profile.AttackInterval * Pace * Random.Range(0.7f, 1.3f);

        private bool IsObserving() =>
            defense != null && defense.Fsm != null && defense.Fsm.CurrentState == DefenseState.Observing;

        private bool IsDodging() =>
            defense != null && defense.Fsm != null && defense.Fsm.CurrentState == DefenseState.Dodging;

        /// <summary>Yeni düşman: görünüm, dövüş tarzı ve gard birlikte değişir.</summary>
        private void BringEnemy()
        {
            var model = round != null ? round.Model : null;
            var kind = model != null ? model.Plan.EnemyAt(model.Defeats) : null;
            Show(kind.HasValue ? (int)kind.Value : 1);
            ReadyEnemy();
        }

        /// <summary>Dövüşün ilk düşmanını, dövüş başlamadan ve arena daha görünmezken yerine koyar; oyuncu değişimi görmez.</summary>
        public void Stage(int kind, bool boss)
        {
            BossRound = boss;
            Show(kind);
            _staged = true;
        }

        private void Show(int kind)
        {
            Kind = kind;
            Profile = BossRound ? EnemyProfile.BossOf(Kind) : EnemyProfile.For(Kind);
            Guard.Configure(Profile.GuardMax, Profile.GuardBreakSeconds);
            Rest();
            EnemyChanged?.Invoke(Profile);
        }

        /// <summary>Düşmanın savunması ve sayaçları sıfırdan başlar.</summary>
        private void ReadyEnemy()
        {
            _bossPhase = 0;
            _pressure.Reset();
            _cooldown = FirstAttackDelay;
            if (defense != null) defense.ApplyProfile(Profile, Wave);
        }

        /// <summary>Kaçıncı düşman, 0'dan başlar; sonrakiler biraz daha hızlı tepki verir.</summary>
        private int Wave => round != null && round.Model != null ? Mathf.Max(0, round.Model.RoundNumber - 1) + round.Model.Defeats : 0;

        /// <summary>Tarz değiştiren patron, canı eşit dilimlerle azaldıkça sıradaki tarza geçer.</summary>
        private void CheckBossPhase()
        {
            var phases = round.Plan.Phases;
            if (!BossRound || phases == null || _bossPhase >= phases.Count) return;
            var left = (float)round.Model.EnemyHealth / round.Model.EnemyMaxHealth;
            if (left > 1f - (_bossPhase + 1f) / (phases.Count + 1f)) return;
            Profile = EnemyProfile.BossOf((int)phases[_bossPhase]);
            _bossPhase++;
            if (defense != null) defense.ApplyProfile(Profile, Wave);
            BossPhaseChanged?.Invoke();
        }

        private static float Roll() => Random.Range(0f, 0.9999f);
    }
}
