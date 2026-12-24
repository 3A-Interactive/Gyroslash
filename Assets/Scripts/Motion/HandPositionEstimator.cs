using System;
using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>Kısa hamle takibinin ayarları. Inspector'da SwordController altında görünür.</summary>
    [Serializable]
    public class HandPositionSettings
    {
        [Tooltip("Gerçek el hareketi × bu = kılıcın hareketi. 1 = birebir.")]
        [Range(0f, 3f)] public float gain = 1f;

        [Tooltip("Kılıç merkezden en fazla bu kadar uzaklaşır, metre.")]
        [Range(0.05f, 1f)] public float maxRange = 0.25f;

        [Tooltip("Hareket sürerken hızın sönme süresi, saniye. Büyük = daha birebir ama daha çok kayar.")]
        [Range(0.1f, 5f)] public float velocityDecaySeconds = 1f;

        [Tooltip("Hareket sürerken merkeze dönme süresi, saniye.")]
        [Range(0.1f, 5f)] public float movingReturnSeconds = 1.5f;

        [Tooltip("El durunca merkeze dönme süresi, saniye.")]
        [Range(0.05f, 5f)] public float stillReturnSeconds = 0.6f;

        [Tooltip("İvme bunun altındaysa (ve dönmüyorsa) el duruyor sayılır, m/s².")]
        public float stillAcceleration = 0.4f;

        [Tooltip("Dönüş bunun altındaysa (ve ivme azsa) el duruyor sayılır, rad/s.")]
        public float stillAngularSpeed = 0.35f;

        [Tooltip("Durma sayılması için bu kadar saniye sakin kalmalı.")]
        public float stillSeconds = 0.08f;

        [Tooltip("Telefon bundan hızlı dönerken ivmeye güven azalmaya başlar, rad/s.")]
        public float rotationFadeStart = 1.2f;

        [Tooltip("Telefon bundan hızlı dönerken konum hiç oynamaz, sadece merkeze döner, rad/s.")]
        public float rotationFadeEnd = 3.5f;

        [Tooltip("Dönüş bittikten sonra konumun yeniden açılma süresi, saniye.")]
        [Range(0.02f, 1f)] public float rotationReleaseSeconds = 0.15f;

        [Tooltip("Telefon hızlı dönerken merkeze dönme süresi, saniye.")]
        [Range(0.02f, 1f)] public float rotatingReturnSeconds = 0.15f;
    }

    /// <summary>
    /// İvmenin çift integralinden elin merkeze göre KISA SÜRELİ kaymasını tahmin eder.
    /// Testleri Assets/Tests/Editor/HandPositionEstimatorTests.cs içinde.
    ///
    /// Bu gerçek konum takibi değildir. Sensördeki sabit 0.2 m/s² hata, çift integralde 5 saniyede
    /// 2.5 metre eder. O yüzden: el durunca hız sıfırlanır ve sensör hatası öğrenilir, hız ve konum
    /// zamanla söner (kılıç merkeze döner), menzil sınırlıdır. Hamleler hissedilir ama eli yana
    /// uzatıp orada tutarsan kılıç yavaşça ortaya gelir.
    ///
    /// Savurma: telefon bilek, dirsek ya da omuz etrafında döndüğü için her savurma da ivme üretir. Kılıç zaten
    /// dönüyor; bu ivme de konuma eklenirse kabza ayrıca 35-45 cm kayar ve el durduktan sonra kendi kendine geri
    /// süzülür. O yüzden telefon hızlı dönerken ivme sayılmaz.
    /// </summary>
    public sealed class HandPositionEstimator
    {
        private const float MaxStepSeconds = 0.05f;
        private const float BiasLearnSeconds = 0.5f;
        private const float RotatingVelocityDecaySeconds = 0.04f;

        /// <summary>Merkeze göre konum, metre (gain uygulanmış, menzille sınırlı).</summary>
        public Vector3 Offset { get; private set; }
        public Vector3 Velocity { get; private set; }

        private Vector3 _deviceBias;
        private Vector3 _previousAcceleration;
        private bool _hasPrevious;
        private float _calmSeconds;
        private float _recentAngularSpeed;

        /// <param name="dt">Önceki örnekten bu yana geçen süre, telefonun saatiyle.</param>
        /// <param name="deviceAcceleration">Yerçekimsiz ivme, telefon-yerel Unity eksenlerinde, m/s².</param>
        /// <param name="deviceToWorld">Telefonun düzeltilmiş yönelimi.</param>
        public void Step(float dt, Vector3 deviceAcceleration, Quaternion deviceToWorld, float angularSpeed, HandPositionSettings s)
        {
            if (dt <= 0f)
                return;
            if (dt > MaxStepSeconds)
            {
                // Arada paket kaybı var: o sırada ne olduğunu bilmiyoruz, eski hızla devam etme.
                Velocity = Vector3.zero;
                _hasPrevious = false;
                dt = MaxStepSeconds;
            }

            var calm = deviceAcceleration.magnitude < s.stillAcceleration && angularSpeed < s.stillAngularSpeed;
            _calmSeconds = calm ? _calmSeconds + dt : 0f;
            var still = _calmSeconds >= s.stillSeconds;

            // Sensör hatası telefona yapışıktır (telefonla döner), bu yüzden telefon ekseninde öğrenilir.
            if (still)
                _deviceBias = Vector3.Lerp(_deviceBias, deviceAcceleration, 1f - Mathf.Exp(-dt / BiasLearnSeconds));

            // Dönüş bitince de bir süre güvenme: yavaşlama ivmesi tek başına sayılırsa kılıç geriye fırlar.
            _recentAngularSpeed = Mathf.Max(angularSpeed, _recentAngularSpeed * Mathf.Exp(-dt / s.rotationReleaseSeconds));
            var rotating = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.rotationFadeStart, s.rotationFadeEnd, _recentAngularSpeed));

            var acceleration = deviceToWorld * (deviceAcceleration - _deviceBias) * (1f - rotating);
            if (still)
            {
                Velocity = Vector3.zero;
            }
            else
            {
                var average = _hasPrevious ? 0.5f * (_previousAcceleration + acceleration) : acceleration;
                var before = Velocity;
                Velocity = (Velocity + average * dt) * Mathf.Exp(-dt / s.velocityDecaySeconds - rotating * dt / RotatingVelocityDecaySeconds);
                Offset += 0.5f * (before + Velocity) * dt * s.gain;
            }
            _previousAcceleration = acceleration;
            _hasPrevious = true;

            var returnRate = Mathf.Lerp(1f / (still ? s.stillReturnSeconds : s.movingReturnSeconds), 1f / s.rotatingReturnSeconds, rotating);
            Offset *= Mathf.Exp(-dt * returnRate);

            if (Offset.magnitude > s.maxRange)
            {
                var outward = Offset.normalized;
                Offset = outward * s.maxRange;
                // Sınıra dayandı: dışarı doğru hızı at ki geri dönerken beklemesin.
                Velocity -= outward * Mathf.Max(0f, Vector3.Dot(Velocity, outward));
            }
        }

        /// <summary>Merkeze al. Öğrenilen sensör hatası korunur.</summary>
        public void Reset()
        {
            Offset = Vector3.zero;
            Velocity = Vector3.zero;
            _hasPrevious = false;
            _calmSeconds = 0f;
            _recentAngularSpeed = 0f;
        }
    }
}
