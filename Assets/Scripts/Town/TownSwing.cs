using Gyroslash.Motion;
using Gyroslash.Phone;
using Gyroslash.Round;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Town
{
    /// <summary>Kasaba oyunlarının girdisi: telefonu savurmak, yoksa fare ya da boşluk tuşu.</summary>
    public sealed class TownSwing
    {
        private const float StrikeSpeed = 6f;
        private const float RearmSpeed = 2.5f;
        private const float FullPushSpeed = 5f;

        private readonly SwordController _sword = Object.FindAnyObjectByType<SwordController>();
        private readonly PhoneReceiver _receiver = Object.FindAnyObjectByType<PhoneReceiver>();
        private bool _armed = true;
        private float _push;

        public bool HasPhone => _receiver != null && _receiver.HasRealPhone && _sword != null && _sword.HasLiveData;

        /// <summary>Kılıcın ucunun ekrandaki hızı, rad/s.</summary>
        private Vector2 Tip()
        {
            var view = _sword.reference != null ? _sword.reference : Camera.main != null ? Camera.main.transform : null;
            if (view == null) return Vector2.zero;
            var tip = Vector3.Cross(_sword.AngularVelocity, _sword.BladeDirection);
            return new Vector2(Vector3.Dot(tip, view.right), Vector3.Dot(tip, view.up));
        }

        private static bool Held =>
            (Mouse.current != null && Mouse.current.leftButton.isPressed) || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);

        private static bool Pressed =>
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);

        /// <summary>Bu karede çekiç indi mi? Aşağı doğru sert bir savurma.</summary>
        public bool Struck()
        {
            if (Pressed) return true;
            if (!HasPhone) return false;
            var tip = Tip();
            if (tip.magnitude < RearmSpeed) _armed = true;
            if (!_armed || tip.y > -StrikeSpeed || Mathf.Abs(tip.x) > -tip.y) return false;
            _armed = false;
            return true;
        }

        /// <summary>İtiş gücü, 0-1. Telefon sallandıkça dolar, durunca çabuk söner.</summary>
        public float Push(float dt)
        {
            var wanted = Held ? 1f : HasPhone ? Mathf.Clamp01(Tip().magnitude / FullPushSpeed) : 0f;
            // Sallarken yön değiştirme anlarında hız sıfırlanır; o anlar dinlenme sayılmasın.
            _push = wanted > _push ? Mathf.MoveTowards(_push, wanted, 9f * dt) : Mathf.MoveTowards(_push, wanted, 3.2f * dt);
            return _push;
        }

        public void Vibrate(HapticKind kind)
        {
            if (HasPhone && GamePreferences.PhoneVibrationEnabled) _receiver.SendToPhone(HapticPattern.For(kind).ToJson());
        }
    }
}
