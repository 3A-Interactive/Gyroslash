using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Oyun zamanının kısa süreli yavaşlaması: önce vuruş duraklaması (neredeyse donar), ardından istenirse ağır çekim.
    /// Sadece "şu an zaman ölçeği kaç olmalı" sorusunu cevaplar; Time.timeScale'e dokunmaz. Süreler gerçek saniye.
    /// </summary>
    public sealed class TimeDip
    {
        public const float StopScale = 0.04f;

        private float _stopUntil = float.NegativeInfinity;
        private float _slowUntil = float.NegativeInfinity;
        private float _easeSeconds = 0.01f;
        private float _slowScale = 1f;

        /// <summary>Vuruş duraklaması. Süren bir duraklamayı kısaltmaz.</summary>
        public void Stop(float now, float seconds)
        {
            var until = now + Mathf.Max(0f, seconds);
            if (until <= _stopUntil) return;
            // Ağır çekim duraklamanın bitişinden sayılır.
            if (_slowUntil > now) _slowUntil += until - Mathf.Max(now, _stopUntil);
            _stopUntil = until;
        }

        /// <summary>Duraklama bitince hold saniye boyunca scale hızında kal, sonra ease saniyede normale dön.</summary>
        public void Slow(float now, float hold, float ease, float scale)
        {
            _slowScale = Mathf.Clamp(scale, StopScale, 1f);
            _easeSeconds = Mathf.Max(0.01f, ease);
            _slowUntil = Mathf.Max(now, _stopUntil) + Mathf.Max(0f, hold) + _easeSeconds;
        }

        public void Clear()
        {
            _stopUntil = float.NegativeInfinity;
            _slowUntil = float.NegativeInfinity;
        }

        public bool IsActive(float now) => now < _stopUntil || now < _slowUntil;

        public float Evaluate(float now)
        {
            if (now < _stopUntil) return StopScale;
            if (now >= _slowUntil) return 1f;
            var t = Mathf.Clamp01(1f - (_slowUntil - now) / _easeSeconds);
            return Mathf.Lerp(_slowScale, 1f, t * t * (3f - 2f * t));
        }
    }
}
