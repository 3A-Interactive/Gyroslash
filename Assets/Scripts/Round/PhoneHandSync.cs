using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Kılıç eli ayarını telefona bildirir; telefon joystick'i o elin başparmağının altına koyar.
    /// UDP kaybolabildiği için ara ara tekrarlar.
    /// </summary>
    public sealed class PhoneHandSync : MonoBehaviour
    {
        private const float RepeatSeconds = 2f;

        private PhoneReceiver _receiver;
        private float _nextAt;

        public static PhoneHandSync Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<PhoneHandSync>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<PhoneHandSync>() : null;
        }

        private void Start() => _receiver = FindAnyObjectByType<PhoneReceiver>();
        private void OnEnable() => GamePreferences.Changed += SendSoon;
        private void OnDisable() => GamePreferences.Changed -= SendSoon;
        private void SendSoon() => _nextAt = 0f;

        private void Update()
        {
            if (_receiver == null || !_receiver.HasRealPhone)
            {
                _nextAt = 0f;
                return;
            }
            if (Time.unscaledTime < _nextAt) return;
            _nextAt = Time.unscaledTime + RepeatSeconds;
            GamePreferences.EnsureLoaded();
            _receiver.SendToPhone(GamePreferences.LeftHanded
                ? "{\"type\":\"hand\",\"left\":true}"
                : "{\"type\":\"hand\",\"left\":false}");
        }
    }
}
