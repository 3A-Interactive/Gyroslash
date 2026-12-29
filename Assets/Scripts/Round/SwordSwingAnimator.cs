using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Round
{
    /// <summary>
    /// "Savurma" kılıç modu (Switch Sports tarzı). Saldırı yokken kılıç yine telefonu birebir takip eder.
    /// AttackDetector saldırı algılayınca kılıcı bu script devralır: saldırının yönünde hazır bir savurma oynatır,
    /// sonra kılıcı yumuşakça telefona geri verir. "Birebir" modda hiçbir şeye karışmaz.
    ///
    /// Yön her zaman AttackEvent.SwingAngle'dan gelir; burada ayrıca yön hesabı yoktur.
    /// İlk olay tek karenin yönünü taşıdığı için gürültülü olabilir, bu yüzden bıçak kesmeye başlayana kadar
    /// (GatherSeconds) sonraki olaylarla yön düzeltilir.
    ///
    /// Geri çekme: detector hızlı yön değişimini beklemeden yeni saldırı sayar. Vuruştan hemen sonra kılıcı geri
    /// çekmek ters bir savurma oynatmasın diye, öncekinin hemen ardından gelen saldırı ancak öncekine yakın hıza
    /// (ReturnSpeedShare) çıkarsa animasyona dönüşür.
    ///
    /// Temas: bu modda fizik teması kapalıdır, vuruşu animasyonun düşmana vardığı an (ImpactSeconds) bildirir.
    /// Animasyon düşmana birebir moddan geç varır; düşman haksız avantaj almasın diye saldırı olayları
    /// savunmaya DefenseDelayMs geç iletilir. İkisinin farkı (~70 ms) reaksiyon sürelerinin arasında durur:
    /// tahmin edilmiş yön bloklanır, edilmemiş yön geçer.
    ///
    /// Sıra: AttackDetector (100) ve SwingJudge (105) ham telefon verisini okuduktan sonra çalışır.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class SwordSwingAnimator : MonoBehaviour
    {
        public const float GatherSeconds = 0.055f;
        public const float ImpactSeconds = 0.13f;
        public const int DefenseDelayMs = 60;
        // Bitiş olayı vuruştan önce giderse düşman kalkanı erken indirir; en kısa saldırıda (80 ms) bile sonraya kalsın.
        public const int DefenseCloseDelayMs = 120;

        private const float FollowSeconds = 0.12f;
        private const float BounceSeconds = 0.14f;
        private const float RecoverSeconds = 0.22f;
        private const float HalfArcDegrees = 72f;
        private const float StartProgress = -0.75f;
        private const float EndProgress = 0.85f;
        private const float BounceProgress = -0.55f;
        private const float SideReach = 0.12f;
        private const float LungeReach = 0.18f;

        /// <summary>Bir saldırı öncekinin bitişinden bu kadar kısa süre sonra başladıysa geri çekme olabilir.</summary>
        private const float ReturnWindowSeconds = 0.15f;
        private const float ReturnSpeedShare = 0.75f;
        private const float QuickFlickSpeed = 7f;      // rad/s
        private const float MaxCatchUpSeconds = 0.04f;

        private const Key ToggleKey = Key.M;
        private const Key AlternateToggleKey = Key.F4;

        private enum Step { None, Strike, Follow, Bounce, Recover }

        private SwordController _sword;
        private AttackDetector _detector;
        private SwordContact _contact;
        private EnemyDefenseLink _defense;
        private SwordTarget _target;
        private EnemyApproach _approach;

        private bool _modeOn;
        private Step _step;
        private float _time;
        private long _attackId = -1;
        private float _angle;
        private float _angleGoal;
        private float _rollSign = 1f;
        private Quaternion _from;
        private Vector3 _fromHand;
        private bool _blocked;

        // Süren ya da son saldırının ham bilgileri; geri çekmeyi ayırt etmek için.
        private float _peakSpeed;
        private float _previousPeak;
        private float _endedAt = -10f;
        private AttackEvent _pendingReturn;
        private float _pendingSince;

        // Son yazdığımız poz; el, kılıcın kaymasız duruş yerine göredir.
        private Vector3 _lastHand;

        /// <summary>Bıçak şu an kesiyor mu? (iz efekti için)</summary>
        public bool IsCutting => _step == Step.Follow || (_step == Step.Strike && _time >= GatherSeconds);

        public bool IsModeActive => _modeOn;

        public static SwordSwingAnimator Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<SwordSwingAnimator>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<SwordSwingAnimator>() : null;
        }

        private void Start()
        {
            _detector = FindAnyObjectByType<AttackDetector>();
            _contact = FindAnyObjectByType<SwordContact>();
            _defense = FindAnyObjectByType<EnemyDefenseLink>();
            _target = FindAnyObjectByType<SwordTarget>();
            _approach = FindAnyObjectByType<EnemyApproach>();
            _sword = _detector != null ? _detector.sword : null;
            if (_sword == null || _contact == null || _defense == null || _target == null)
            {
                Debug.LogWarning("[SwordSwingAnimator] Kılıç, temas, savunma ya da düşman bulunamadı; savurma modu kapalı.");
                enabled = false;
                return;
            }
            _detector.AttackEmitted += OnAttack;
            _defense.CombatResolved += OnResult;
        }

        private void OnDestroy()
        {
            if (_detector != null) _detector.AttackEmitted -= OnAttack;
            if (_defense != null) _defense.CombatResolved -= OnResult;
        }

        private void OnDisable()
        {
            if (_modeOn) SetMode(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard[ToggleKey].wasPressedThisFrame || keyboard[AlternateToggleKey].wasPressedThisFrame))
                GamePreferences.ToggleSwordMode();

            GamePreferences.EnsureLoaded();
            var wanted = GamePreferences.SwordMode == SwordMode.Swing;
            if (wanted != _modeOn) SetMode(wanted);
            if (!_modeOn) return;

            if (_detector.IsAttacking) _peakSpeed = Mathf.Max(_peakSpeed, _detector.CurrentTipSpeed);
            if (_pendingReturn != null && _detector.CurrentTipSpeed >= _previousPeak * ReturnSpeedShare)
                BeginSwing(_detector.LastEvent, Mathf.Min(Time.unscaledTime - _pendingSince, MaxCatchUpSeconds));

            if (_step == Step.None) return;

            _time += Time.deltaTime;
            Animate();
        }

        private void SetMode(bool on)
        {
            _modeOn = on;
            _contact.physicsContacts = !on;
            _defense.attackDelayMs = on ? DefenseDelayMs : 0;
            _defense.closeDelayMs = on ? DefenseCloseDelayMs : 0;
            _pendingReturn = null;
            if (!on && _step != Step.None) Finish();
        }

        private void OnAttack(AttackEvent e)
        {
            if (!_modeOn) return;

            if (e.Phase == AttackPhase.Started)
            {
                _previousPeak = _peakSpeed;
                _peakSpeed = _detector.CurrentTipSpeed;
                if (Time.unscaledTime - _endedAt < ReturnWindowSeconds)
                {
                    _pendingReturn = e;
                    _pendingSince = Time.unscaledTime;
                }
                else
                {
                    BeginSwing(e, 0f);
                }
                return;
            }

            if (e.Phase == AttackPhase.Ended || e.Phase == AttackPhase.Cancelled)
            {
                _pendingReturn = null;
                // Çok kısa (iptal) saldırı savurma sayılmaz; ardından gelen gerçek vuruş bekletilmesin.
                _endedAt = e.Phase == AttackPhase.Ended ? Time.unscaledTime : -10f;
            }

            if (e.AttackId != _attackId || _step != Step.Strike) return;
            if (e.Phase == AttackPhase.Cancelled && !IsQuickFlick())
                BeginStep(Step.Recover);          // el titremesi ya da kesilen girdi: vurmadan geri dön
            else if (_time < GatherSeconds)
                _angleGoal = e.SwingAngle;
        }

        /// <summary>Süresi kısa diye iptal edilen ama gerçekten hızlı bir fiske mi? Birebir modda bunlar vurabiliyor, burada da vursun.</summary>
        private bool IsQuickFlick() =>
            _peakSpeed >= QuickFlickSpeed && _detector.enabled && _sword.HasLiveData;

        private void BeginSwing(AttackEvent e, float catchUp)
        {
            _pendingReturn = null;
            _attackId = e.AttackId;
            _angle = _angleGoal = e.SwingAngle;
            _blocked = false;
            BeginStep(Step.Strike);
            _time = catchUp - Time.deltaTime;     // bu karenin Update'i birazdan ekleyecek
            _rollSign = 1f;
            // Kılıç iki ağızlı: bileği en az döndüren tarafı seç.
            if (Quaternion.Angle(_from, SwingRotation(StartProgress)) > 90f) _rollSign = -1f;
        }

        private void OnResult(CombatResult r)
        {
            if (r.AttackId == _attackId) _blocked = r.Outcome == CombatOutcome.Blocked;
        }

        private void Animate()
        {
            switch (_step)
            {
                case Step.Strike:
                {
                    _angle = Mathf.LerpAngle(_angle, _angleGoal, 1f - Mathf.Exp(-60f * Time.deltaTime));
                    if (_time >= ImpactSeconds)
                    {
                        // Tam vuruş pozunda dur: vuruş duraklaması bıçağı düşmanın üstünde dondursun.
                        ApplySwing(0f, 1f);
                        // Düşman daha yürüyorsa savuruş boşluğu keser.
                        if (_approach == null || _approach.InPlace)
                            _contact.ReportContact(_attackId, _target);
                        BeginStep(_blocked ? Step.Bounce : Step.Follow);
                        return;
                    }
                    var cut = Mathf.Clamp01((_time - GatherSeconds) / (ImpactSeconds - GatherSeconds));
                    var progress = StartProgress * (1f - Mathf.Pow(cut, 1.6f));
                    ApplySwing(progress, Smooth(Mathf.Clamp01(_time / GatherSeconds)));
                    return;
                }
                case Step.Follow:
                {
                    var u = Mathf.Clamp01(_time / FollowSeconds);
                    ApplySwing(EndProgress * (1f - (1f - u) * (1f - u)), 1f);
                    if (u >= 1f) BeginStep(Step.Recover);
                    return;
                }
                case Step.Bounce:
                {
                    // Kalkandan sekme: kılıç geldiği yöne geri teper.
                    var u = Mathf.Clamp01(_time / BounceSeconds);
                    ApplySwing(BounceProgress * (1f - (1f - u) * (1f - u) * (1f - u)), 1f);
                    if (u >= 1f) BeginStep(Step.Recover);
                    return;
                }
                case Step.Recover:
                {
                    var u = Smooth(Mathf.Clamp01(_time / RecoverSeconds));
                    Write(Quaternion.Slerp(_from, _sword.SwordRotation, u), Vector3.Lerp(_fromHand, _sword.PositionOffset, u));
                    if (u >= 1f) Finish();
                    return;
                }
            }
        }

        private void BeginStep(Step step)
        {
            // Birebir takip bu karede pivot'u çoktan yazdı; süren bir animasyon varsa son pozumuzdan devam et.
            _from = _step == Step.None ? _sword.SwordRotation : _lastRotation;
            _fromHand = _step == Step.None ? _sword.PositionOffset : _lastHand;
            _step = step;
            _time = 0f;
        }

        private void Finish()
        {
            _step = Step.None;
            Write(_sword.SwordRotation, _sword.PositionOffset);
        }

        private Quaternion _lastRotation = Quaternion.identity;

        private void ApplySwing(float progress, float blend)
        {
            var view = _sword.reference != null ? _sword.reference : _sword.transform.parent;
            var radians = _angle * Mathf.Deg2Rad;
            var side = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * (SideReach * progress);
            var lunge = Vector3.forward * (LungeReach * (1f - Mathf.Abs(progress)));
            var offset = view != null ? view.rotation * (side + lunge) : side + lunge;
            Write(
                Quaternion.Slerp(_from, SwingRotation(progress), blend),
                Vector3.Lerp(_fromHand, offset, blend));
        }

        /// <summary>progress: -1 savurmanın başı, 0 düşmanın üstü, +1 sonu. Bıçağın ağzı hep gidiş yönüne bakar.</summary>
        private Quaternion SwingRotation(float progress)
        {
            var view = _sword.reference != null ? _sword.reference : _sword.transform.parent;
            var right = view != null ? view.right : Vector3.right;
            var up = view != null ? view.up : Vector3.up;

            var aim = (_target.transform.position + Vector3.up * 1.15f - _sword.RestPosition()).normalized;
            var radians = _angle * Mathf.Deg2Rad;
            var travel = Vector3.ProjectOnPlane(right * Mathf.Cos(radians) + up * Mathf.Sin(radians), aim).normalized;

            var a = progress * HalfArcDegrees * Mathf.Deg2Rad;
            var blade = aim * Mathf.Cos(a) + travel * Mathf.Sin(a);
            var tangent = travel * Mathf.Cos(a) - aim * Mathf.Sin(a);
            return Quaternion.LookRotation(blade, Vector3.Cross(blade, tangent) * _rollSign);
        }

        private void Write(Quaternion rotation, Vector3 hand)
        {
            _sword.transform.SetPositionAndRotation(_sword.RestPosition() + hand, rotation);
            _lastHand = hand;
            _lastRotation = rotation;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
