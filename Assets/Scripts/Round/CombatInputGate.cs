using System.Collections.Generic;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Round
{
    [DefaultExecutionOrder(-500)]
    public sealed class CombatInputGate : MonoBehaviour
    {
        private static CombatInputGate _instance;

        private readonly HashSet<string> _blockers = new HashSet<string>();
        private readonly HashSet<string> _swordBlockers = new HashSet<string>();
        private AttackDetector _detector;
        private FakePhone _fakePhone;
        private SwordController _swordController;
        private bool _restoreFakePhone;
        private int _restoreFrames;

        public static bool IsFakePhoneActiveOrRestorable
        {
            get
            {
                if (_instance == null) return false;
                if (_instance._restoreFakePhone) return true;
                return _instance._fakePhone != null && _instance._fakePhone.enabled;
            }
        }

        /// <summary>Dövüş bir menü ya da ekran yüzünden mi kapalı? (Sersemlik menü değildir.)</summary>
        public static bool IsMenuOpen
        {
            get
            {
                if (_instance == null) return false;
                foreach (var reason in _instance._blockers)
                    if (reason != "player_stun") return true;
                return false;
            }
        }

        public static CombatInputGate Ensure(GameObject host)
        {
            if (_instance != null) return _instance;
            var existing = FindAnyObjectByType<CombatInputGate>();
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }
            if (host == null) return null;
            _instance = host.AddComponent<CombatInputGate>();
            return _instance;
        }

        private void Awake()
        {
            _instance = this;
            CacheTargets();
        }

        private void Start()
        {
            CacheTargets();
            if (_blockers.Count > 0) ApplyBlocked();
        }

        private void Update()
        {
            if (_restoreFrames <= 0 || _blockers.Count > 0) return;

            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame))
            {
                _restoreFrames = Mathf.Max(_restoreFrames, 2);
                return;
            }

            _restoreFrames--;
            if (_restoreFrames == 0) Restore();
        }

        private void OnDisable()
        {
            if (_blockers.Count == 0 && _swordBlockers.Count == 0 && _restoreFrames == 0) return;
            _blockers.Clear();
            _swordBlockers.Clear();
            _restoreFrames = 0;
            Restore();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public static void Suspend(string reason, bool freezeSword = false)
        {
            if (string.IsNullOrEmpty(reason)) return;
            if (_instance == null)
            {
                var round = FindAnyObjectByType<RoundManager>();
                if (round != null) Ensure(round.gameObject);
            }
            if (_instance == null) return;
            _instance._restoreFrames = 0;
            _instance._blockers.Add(reason);
            if (freezeSword) _instance._swordBlockers.Add(reason);
            _instance.ApplyBlocked();
        }

        public static void Release(string reason)
        {
            if (_instance == null || string.IsNullOrEmpty(reason)) return;
            _instance._blockers.Remove(reason);
            _instance._swordBlockers.Remove(reason);
            _instance.CacheTargets();
            if (_instance._swordBlockers.Count == 0 && _instance._swordController != null)
                _instance._swordController.enabled = true;
            if (_instance._blockers.Count == 0)
                _instance._restoreFrames = 2;
        }

        public static void ToggleFakePhone()
        {
            if (_instance == null)
            {
                var round = FindAnyObjectByType<RoundManager>();
                if (round != null) Ensure(round.gameObject);
            }
            if (_instance == null) return;
            _instance.CacheTargets();
            if (_instance._fakePhone == null) return;

            var currentlyActive = IsFakePhoneActiveOrRestorable;
            if (_instance._blockers.Count > 0)
            {
                _instance._restoreFakePhone = !currentlyActive;
                _instance._fakePhone.enabled = false;
            }
            else
            {
                _instance._fakePhone.enabled = !currentlyActive;
                _instance._restoreFakePhone = false;
                if (_instance._fakePhone.enabled)
                {
                    var receiver = FindAnyObjectByType<PhoneReceiver>();
                    if (receiver != null) receiver.ResetSequence();
                }
            }
        }

        public static void SetFakePhone(bool enabled)
        {
            if (IsFakePhoneActiveOrRestorable == enabled) return;
            ToggleFakePhone();
        }

        /// <summary>Kalibrasyon: telefon bağlı değilse aramaya başlar, bağlıysa kılıcı ortalar.</summary>
        public static void RecenterSword()
        {
            var receiver = FindAnyObjectByType<PhoneReceiver>();
            if (receiver != null) receiver.BeginPairing();

            var sword = _instance != null && _instance._swordController != null
                ? _instance._swordController
                : FindAnyObjectByType<SwordController>();
            if (sword != null) sword.Recenter();
        }

        private void CacheTargets()
        {
            if (_detector == null) _detector = FindAnyObjectByType<AttackDetector>();
            if (_fakePhone == null) _fakePhone = FindAnyObjectByType<FakePhone>();
            if (_swordController == null) _swordController = FindAnyObjectByType<SwordController>();
        }

        private void ApplyBlocked()
        {
            CacheTargets();
            if (_detector != null) _detector.enabled = false;
            if (_fakePhone != null && _fakePhone.enabled)
            {
                _restoreFakePhone = true;
                _fakePhone.enabled = false;
            }
            if (_swordBlockers.Count > 0 && _swordController != null)
                _swordController.enabled = false;
        }

        private void Restore()
        {
            CacheTargets();
            if (_detector != null) _detector.enabled = true;
            if (_restoreFakePhone && _fakePhone != null)
            {
                var receiver = FindAnyObjectByType<PhoneReceiver>();
                // Menüdeyken gerçek telefon bağlandıysa fareyi geri açma, iki kaynak karışmasın.
                if (receiver == null || !receiver.HasRealPhone)
                {
                    if (receiver != null) receiver.ResetSequence();
                    _fakePhone.enabled = true;
                }
            }
            if (_swordBlockers.Count == 0 && _swordController != null)
                _swordController.enabled = true;
            _restoreFakePhone = false;
        }
    }
}
