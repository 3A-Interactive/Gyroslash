using System;
using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>Kısa hamle takibinin ayarları. Inspector'da SwordController altında görünür.</summary>
    [Serializable]
    public class HandPositionSettings
    {
        [Tooltip("Gerçek el hareketi × bu = kılıcın hareketi. 1 = birebir.")]
        [Range(0f, 3f)] public float gain = 1.2f;

        [Tooltip("Dirsekten telefona uzaklık, metre. Kılıç döndükçe el bu yarıçapla yay çizer. 0 = kabza yerinde döner.")]
        [Range(0f, 0.7f)] public float forearmLength = 0.35f;

        [Tooltip("İvmeden gelen kayma en fazla bu kadar olur, metre.")]
        [Range(0.05f, 1f)] public float maxRange = 0.4f;

        [Tooltip("Hareket sürerken hızın sönme süresi, saniye. Büyük = daha birebir ama daha çok kayar.")]
        [Range(0.1f, 5f)] public float velocityDecaySeconds = 1f;

        [Tooltip("Hareket sürerken merkeze dönme süresi, saniye.")]
        [Range(0.1f, 5f)] public float movingReturnSeconds = 1.5f;

        [Tooltip("El durunca merkeze dönme süresi, saniye.")]
        [Range(0.05f, 5f)] public float stillReturnSeconds = 2.5f;

        [Tooltip("İvme bunun altındaysa (ve dönmüyorsa) el duruyor sayılır, m/s².")]
        public float stillAcceleration = 0.4f;

        [Tooltip("Dönüş bunun altındaysa (ve ivme azsa) el duruyor sayılır, rad/s.")]
        public float stillAngularSpeed = 0.35f;

        [Tooltip("Durma sayılması için bu kadar saniye sakin kalmalı.")]
        public float stillSeconds = 0.08f;

        [Tooltip("Telefon bundan hızlı dönerken ivmeye güven azalmaya başlar, rad/s.")]
        public float rotationFadeStart = 3f;

        [Tooltip("Telefon bundan hızlı dönerken ivme hiç sayılmaz, kayma merkeze döner, rad/s.")]
        public float rotationFadeEnd = 7f;

        [Tooltip("Dönüş bittikten sonra konumun yeniden açılma süresi, saniye.")]
        [Range(0.02f, 1f)] public float rotationReleaseSeconds = 0.15f;

        [Tooltip("Telefon hızlı dönerken merkeze dönme süresi, saniye.")]
        [Range(0.02f, 1f)] public float rotatingReturnSeconds = 0.3f;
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
    /// Konum iki parçadan oluşur:
    ///   1. ArmOffset: ön kol dirsek etrafında dönüyor sayılır, elin yeri doğrudan yönelimden çıkar. İntegral
    ///      yoktur, bu yüzden kaymaz ve kabza ile bıçak hep birlikte gider.
    ///   2. Offset: ivmeden gelen, kol modelinin açıklamadığı ek hareket (kolu yana itmek gibi). Modelin zaten
    ///      saydığı dönme ivmesi çıkarılır; çok hızlı dönüşte kalan hata büyüdüğü için ivme hiç sayılmaz. Yoksa
    ///      kabza savurmadan ayrı kayıp el durduktan sonra geri süzülüyordu.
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
        private Vector3 _previousAngularVelocity;
        private bool _hasPrevious;
        private float _calmSeconds;
        private float _recentAngularSpeed;

        /// <summary>Elin, kılıç ileri bakarkenki yerine göre kayması. Bakış (kamera) ekseninde, metre.</summary>
        /// <param name="blade">Bıçağın yönü, bakış ekseninde.</param>
        public static Vector3 ArmOffset(Vector3 blade, float forearmLength)
        {
            var offset = (blade - Vector3.forward) * forearmLength;
            // Kılıç dik ya da arkadayken el kameranın içine girmesin, aşağı bakarken ekrandan tümüyle çıkmasın.
            return new Vector3(offset.x, offset.y * 0.7f, offset.z * 0.4f);
        }

        /// <param name="dt">Önceki örnekten bu yana geçen süre, telefonun saatiyle.</param>
        /// <param name="deviceAcceleration">Yerçekimsiz ivme, telefon-yerel Unity eksenlerinde, m/s².</param>
        /// <param name="deviceToWorld">Telefonun düzeltilmiş yönelimi.</param>
        /// <param name="deviceAngularVelocity">Açısal hız, telefon-yerel Unity eksenlerinde, rad/s.</param>
        public void Step(float dt, Vector3 deviceAcceleration, Quaternion deviceToWorld, Vector3 deviceAngularVelocity, HandPositionSettings s)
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

            var angularSpeed = deviceAngularVelocity.magnitude;
            var calm = deviceAcceleration.magnitude < s.stillAcceleration && angularSpeed < s.stillAngularSpeed;
            _calmSeconds = calm ? _calmSeconds + dt : 0f;
            var still = _calmSeconds >= s.stillSeconds;

            // Sensör hatası telefona yapışıktır (telefonla döner), bu yüzden telefon ekseninde öğrenilir.
            if (still)
                _deviceBias = Vector3.Lerp(_deviceBias, deviceAcceleration, 1f - Mathf.Exp(-dt / BiasLearnSeconds));

            // Dönüş bitince de bir süre güvenme: yavaşlama ivmesi tek başına sayılırsa kılıç geriye fırlar.
            _recentAngularSpeed = Mathf.Max(angularSpeed, _recentAngularSpeed * Mathf.Exp(-dt / s.rotationReleaseSeconds));
            var rotating = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.rotationFadeStart, s.rotationFadeEnd, _recentAngularSpeed));

            // Kol modelinin zaten saydığı ivme: α × r + ω × (ω × r). Telefonun üst kenarı dirsekten dışarı bakar.
            var arm = Vector3.forward * s.forearmLength;
            var angularAcceleration = _hasPrevious ? (deviceAngularVelocity - _previousAngularVelocity) / dt : Vector3.zero;
            var modelled = Vector3.Cross(angularAcceleration, arm) +
                           Vector3.Cross(deviceAngularVelocity, Vector3.Cross(deviceAngularVelocity, arm));
            _previousAngularVelocity = deviceAngularVelocity;

            var acceleration = deviceToWorld * (deviceAcceleration - _deviceBias - modelled) * (1f - rotating);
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
