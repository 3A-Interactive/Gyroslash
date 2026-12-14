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
        private AttackDetector _detector;
        private FakePhone _fakePhone;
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
            if (_blockers.Count == 0 && _restoreFrames == 0) return;
            _blockers.Clear();
            _restoreFrames = 0;
            Restore();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public static void Suspend(string reason)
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
            _instance.ApplyBlocked();
        }

        public static void Release(string reason)
        {
            if (_instance == null || string.IsNullOrEmpty(reason)) return;
            _instance._blockers.Remove(reason);
            if (_instance._blockers.Count == 0)
                _instance._restoreFrames = 2;
        }

        private void CacheTargets()
        {
            if (_detector == null) _detector = FindAnyObjectByType<AttackDetector>();
            if (_fakePhone == null) _fakePhone = FindAnyObjectByType<FakePhone>();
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
        }

        private void Restore()
        {
            CacheTargets();
            if (_detector != null) _detector.enabled = true;
            if (_restoreFakePhone && _fakePhone != null) _fakePhone.enabled = true;
            _restoreFakePhone = false;
        }
    }
}
