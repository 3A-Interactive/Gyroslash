using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Motion;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüşte hareket: telefondaki joystick (telefonsuz denemede WASD) oyuncuyu yürütür, düşman takip eder.
    /// Hesap FightSpace'te; burası girdiyi toplar, kamerayı ve düşmanı yerine koyar.
    ///
    /// Bakış hep düşmana kilitlidir. Kılıç kameraya göre durduğu için kalibrasyon bozulmaz: telefonda "ileri"
    /// oyuncu nereye yürürse yürüsün düşmanın yönüdür.
    ///
    /// Dövüş kodunun soruları:
    ///   StrikeLands(side, heavy) → düşmanın vuruşu şu an oyuncuya ulaşıyor mu? Ulaşmıyorsa vuruş boşa gider.
    ///   EnemyInRange             → düşman saldırıya başlayacak kadar yakın mı?
    ///   PlayerInSwingRange       → savurma modunun hazır savuruşu düşmana değer mi?
    ///   HoldEnemy(saniye)        → düşmanı olduğu yere ve yöne bağlar (özel hamleler için).
    ///
    /// Sıra: PhoneReceiver (0) ve CombatImpactFx'in kamerayı geri koymasından (0) sonra, SwordController'dan (50) önce.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class PlayerMovement : MonoBehaviour
    {
        /// <summary>Hazırlığın bu kadarından sonra düşman yerini ve yönünü değiştiremez: kaçma penceresi.</summary>
        public const float CommitProgress = 0.60f;
        private const float RecoverHoldSeconds = 0.35f;
        private const float StartSlack = 0.15f;
        /// <summary>Bu kadar süredir paket yoksa joystick bırakılmış sayılır; Wi-Fi kopunca oyuncu yürümeye devam etmesin.</summary>
        private const double StaleStickMs = 250;

        public static PlayerMovement Instance { get; private set; }

        public FightSpaceSettings settings = new FightSpaceSettings();

        private readonly StickInput _stick = new StickInput();
        private FightSpace _space;
        private RoundManager _round;
        private EnemyCombatTelegraph _telegraph;
        private EnemyDefenseLink _defense;
        private AttackDetector _detector;
        private PhoneReceiver _receiver;
        private Transform _camera;
        private Transform _enemy;
        private Vector3 _playerStart;
        private Vector3 _enemyStart;
        private Quaternion _cameraStart;
        private Quaternion _enemyStartRotation;
        private Vector3 _startFacing;
        private int _startCount;
        private float _holdUntil;
        private bool _wasAttacking;

        public float Distance => _space != null ? _space.Distance : 0f;
        /// <summary>Oyuncunun hızı, bakışına göre: x sağa, y düşmana doğru (m/s).</summary>
        public Vector2 PlayerVelocity => _space != null ? _space.PlayerVelocity : Vector2.zero;
        /// <summary>Düşman oyuncuya doğru yürüyor (m/s).</summary>
        public float EnemySpeed => _space != null ? _space.EnemySpeed : 0f;
        public bool EnemyInRange => _space == null || Distance <= StrikeReach.Light + StartSlack;
        public bool PlayerInSwingRange => _space == null || Distance <= StrikeReach.PlayerSwing;

        public static PlayerMovement Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            var existing = FindAnyObjectByType<PlayerMovement>();
            if (existing != null) return Instance = existing;
            return host != null ? host.AddComponent<PlayerMovement>() : null;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            _round = FindAnyObjectByType<RoundManager>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            _defense = FindAnyObjectByType<EnemyDefenseLink>();
            _detector = FindAnyObjectByType<AttackDetector>();
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            var target = FindAnyObjectByType<SwordTarget>();
            _camera = Camera.main != null ? Camera.main.transform : null;
            _enemy = target != null ? target.transform : null;
            if (_round == null || _camera == null || _enemy == null)
            {
                Debug.LogWarning("[PlayerMovement] Raunt, kamera ya da düşman bulunamadı; hareket kapalı.");
                enabled = false;
                return;
            }

            _playerStart = _camera.position;
            _cameraStart = _camera.rotation;
            _enemyStart = _enemy.position;
            _enemyStartRotation = _enemy.rotation;
            // Kılıcın menzili sahnedeki uzaklığa göre ayarlandı; düşman hep tam o uzaklıkta dursun.
            settings.standDistance = Vector3.Distance(Flat(_playerStart), Flat(_enemyStart));
            _space = new FightSpace(settings)
            {
                // ArenaEnvironment arenayı kameranın 1.4 m önüne kurar.
                Center = _playerStart + Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized * 1.4f
            };
            _space.Place(_playerStart, _enemyStart);
            _startFacing = _space.PlayerFacing;
        }

        private void Update()
        {
            var model = _round.Model;
            if (model == null) return;

            var newRun = model.StartCount != _startCount && model.RoundNumber <= 1;
            _startCount = model.StartCount;
            if (newRun || model.State == RoundState.NotStarted) ResetPositions();

            if (model.State == RoundState.Running)
                _space.Step(ReadStick(), EnemyHolds(), Time.deltaTime);
            else
                _stick.Reset();
            Apply();
        }

        /// <summary>Düşmanın vuruşu şu an oyuncuya ulaşıyor mu?</summary>
        /// <param name="side">Vuruşun geldiği taraf, ekranda: 0 sağ, 90 üst, 180 sol.</param>
        public bool StrikeLands(float side, bool heavy) =>
            _space == null || _space.EnemyReaches(StrikeReach.Of(heavy), StrikeReach.HalfArc(side));

        /// <summary>Düşman bu kadar saniye yerinden ve yönünden oynamasın.</summary>
        public void HoldEnemy(float seconds) => _holdUntil = Mathf.Max(_holdUntil, Time.time + seconds);

        private Vector2 ReadStick()
        {
            if (_round.IsPlayerStunned || CombatInputGate.IsMenuOpen)
            {
                _stick.Reset();
                return Vector2.zero;
            }

            var raw = _receiver != null && _receiver.HasSample && _receiver.LastPacketAgeMs < StaleStickMs
                ? _receiver.LatestSample.Stick
                : Vector2.zero;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.dKey.isPressed) raw.x += 1f;
                if (keyboard.aKey.isPressed) raw.x -= 1f;
                if (keyboard.wKey.isPressed) raw.y += 1f;
                if (keyboard.sKey.isPressed) raw.y -= 1f;
            }
            return _stick.Step(Vector2.ClampMagnitude(raw, 1f), _detector != null && _detector.IsAttacking, Time.deltaTime);
        }

        private bool EnemyHolds()
        {
            var attacking = _telegraph != null && _telegraph.IsCounterActive;
            if (_wasAttacking && !attacking) HoldEnemy(RecoverHoldSeconds);
            _wasAttacking = attacking;

            if (Time.time < _holdUntil || _round.Model.EnemyHealth <= 0) return true;
            if (_telegraph != null && (_telegraph.IsStaggered || attacking && _telegraph.CounterProgress >= CommitProgress)) return true;
            return _defense != null && _defense.Fsm != null && _defense.Fsm.CurrentState == DefenseState.KnockedOut;
        }

        private void ResetPositions()
        {
            _space.Place(_playerStart, _enemyStart);
            _stick.Reset();
            _holdUntil = 0f;
            _wasAttacking = false;
        }

        private void Apply()
        {
            _camera.SetPositionAndRotation(_space.Player, TurnFrom(_startFacing, _space.PlayerFacing) * _cameraStart);
            _enemy.SetPositionAndRotation(_space.Enemy, TurnFrom(-_startFacing, _space.EnemyFacing) * _enemyStartRotation);
        }

        private static Quaternion TurnFrom(Vector3 from, Vector3 to) =>
            Quaternion.AngleAxis(Vector3.SignedAngle(from, to, Vector3.up), Vector3.up);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
