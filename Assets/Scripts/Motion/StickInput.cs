using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Telefondaki joystick'in ham değerini yürüyüş isteğine çevirir. Oyuncu aynı elle kılıç savurduğu için
    /// başparmak savuruşta kayar: savuruş boyunca (ve hemen ardından) joystick savuruş başlamadan önceki halinde
    /// tutulur, yürürken kesen oyuncu yolundan sapmaz, dururken kesen oyuncu kendiliğinden yürümez.
    /// </summary>
    public sealed class StickInput
    {
        public const float DeadZone = 0.18f;
        /// <summary>Savuruş bitince başparmağın yerine oturmasına tanınan süre.</summary>
        public const float SettleSeconds = 0.10f;

        private Vector2 _steady;
        private float _settle;

        public void Reset()
        {
            _steady = Vector2.zero;
            _settle = 0f;
        }

        /// <param name="raw">x sağ, y ileri; en fazla 1 uzunlukta.</param>
        public Vector2 Step(Vector2 raw, bool swinging, float dt)
        {
            if (swinging) _settle = SettleSeconds;
            else if (_settle > 0f) _settle -= dt;
            else _steady = Shape(raw);
            return _steady;
        }

        /// <summary>Ortadaki ölü bölgeyi atar, kalanı 0-1'e yayar.</summary>
        public static Vector2 Shape(Vector2 raw)
        {
            var size = raw.magnitude;
            if (float.IsNaN(size) || size <= DeadZone) return Vector2.zero;
            return raw / size * Mathf.Clamp01((size - DeadZone) / (1f - DeadZone));
        }
    }
}
