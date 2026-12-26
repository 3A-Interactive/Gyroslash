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

        [Tooltip("İvmeden gelen kayma en fazla bu kadar olur, metre. 0.3 iken yana kaymış kılıç da en uzaktaki düşmana (0.89 m) yetişir.")]
        [Range(0.05f, 1f)] public float maxRange = 0.3f;

        [Tooltip("Geriye kayma en fazla bu kadar olur, metre. Düşman kılıcın tam menzilinde durur, büyürse vuruş yetişmez.")]
        [Range(0f, 0.4f)] public float backRange = 0.04f;

        [Tooltip("Hareket sürerken hızın sönme süresi, saniye. Büyük = daha birebir ama sensör hatasına daha açık.")]
        [Range(0.1f, 5f)] public float velocityDecaySeconds = 4f;

        [Tooltip("El bu kadar metre gidince kayma merkeze doğru 1/e'sine iner. Dururken hiç dönmez.")]
        [Range(0.1f, 5f)] public float returnMeters = 0.6f;

        [Tooltip("Telefon bu kadar radyan dönünce kayma merkeze doğru 1/e'sine iner. Dönüş hareketi gizler.")]
        [Range(0.2f, 10f)] public float returnRadians = 2.1f;

        [Tooltip("Dönüş bunun altındaysa merkeze dönülmez, rad/s. El titremesi kılıcı süzdürmesin.")]
        public float stillAngularSpeed = 0.3f;

        [Tooltip("Kılıç ancak ivme bunu geçince yerinden oynar, m/s². Küçülürse yavaş hareketler de sayılır ama titreme kaydırır.")]
        [Range(0.3f, 3f)] public float moveAcceleration = 0.9f;

        [Tooltip("Durma sayılması için bu kadar saniye sakin kalmalı.")]
        public float stillSeconds = 0.08f;

        [Tooltip("Telefon bundan hızlı dönerken ivmeye güven azalmaya başlar, rad/s.")]
        public float rotationFadeStart = 3f;

        [Tooltip("Telefon bundan hızlı dönerken ivme hiç sayılmaz, kayma merkeze döner, rad/s.")]
        public float rotationFadeEnd = 7f;

        [Tooltip("Dönüş bittikten sonra konumun yeniden açılma süresi, saniye.")]
        [Range(0.02f, 1f)] public float rotationReleaseSeconds = 0.15f;
    }

    /// <summary>
    /// İvmenin çift integralinden elin merkeze göre KISA SÜRELİ kaymasını tahmin eder.
    /// Testleri Assets/Tests/Editor/HandPositionEstimatorTests.cs içinde.
    ///
    /// Kılıç hep bir önceki yerinden devam eder: el hareket ederken konuma küçük farklar eklenir, el durunca hız
    /// sıfırlanır ve kılıç OLDUĞU YERDE kalır. Dururken konumu değiştiren hiçbir şey yoktur.
    ///
    /// Bu gerçek konum takibi değildir. Sensördeki sabit 0.2 m/s² hata, çift integralde 5 saniyede 2.5 metre eder.
    /// O yüzden integral sadece gerçek bir hamle sürerken alınır (moveAcceleration'ı geçince başlar, ivme sakinleşince
    /// biter), hata da el dururken ölçülür. "Sakin" demek ivmenin sıfır olması değil DEĞİŞMEMESİDİR: sapması olan
    /// sensör dururken de sıfır göstermez. Havada tutulan el 8-12 Hz titrer; başlama ve durma kararı bunu süzen
    /// ivmeyle verilir, süzgecin gecikmesi son örnekler geriye dönük sayılarak kapatılır.
    ///
    /// Her hamlenin birkaç cm hatası kalır. Üst üste binip kılıcı kenara taşımasınlar diye kayma, el hareket ettikçe
    /// (gidilen yol ve dönülen açı kadar) merkeze çekilir; hareketin içinde olduğu için süzülme gibi görünmez.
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
        private const float BiasLearnSeconds = 0.15f;

        private const float TremorFilterSeconds = 0.045f;    // iki kez uygulanır
        private const float BaselineSeconds = 0.12f;
        private const float CalmVariation = 0.4f;            // m/s²: ivme son ortalamasından bu kadar bile sapmıyor
        private const float CalmAcceleration = 0.8f;         // m/s²: bilinen sapmadan uzaklık; hamlenin tepesi durma sanılmasın
        private const float SteadySeconds = 0.5f;            // ivme bu kadar süre sabitse el değil sensördür, büyüklüğüne bakma
        private const float CalmVelocityDecaySeconds = 0.05f;
        private const float FastStillSeconds = 0.15f;        // hız tahmini m/s başına ek bekleme
        private const float CatchUpSeconds = 0.04f;
        private const float MaxReturnRate = 5f;              // 1/saniye
        private const int HistoryLength = 12;
        private const float RotatingVelocityDecaySeconds = 0.04f;

        /// <summary>Merkeze göre konum, metre (gain uygulanmış, menzille sınırlı).</summary>
        public Vector3 Offset { get; private set; }
        public Vector3 Velocity { get; private set; }

        /// <summary>Şu an bir hamle mi sürüyor? Değilse Offset ivmeden etkilenmez.</summary>
        public bool IsMoving { get; private set; }

        private Vector3 _deviceBias;
        private Vector3 _filterOnce;
        private Vector3 _filtered;
        private Vector3 _baseline;
        private bool _hasFilter;
        private Vector3 _previousAcceleration;
        private bool _hasPreviousAcceleration;
        private Vector3 _previousAngularVelocity;
        private bool _hasPrevious;
        private float _calmSeconds;
        private float _steadySeconds;
        private float _quietSeconds;
        private float _swing;
        private float _recentAngularSpeed;
        private Vector3 _catchUp;      // hamlenin fark edilmeden önceki kısmı; birkaç karede eklenir

        // Son örnekler: telefon ekseninde ivme (sapmalı), yönelim, güven ve süre.
        private readonly Vector3[] _historyAcceleration = new Vector3[HistoryLength];
        private readonly float[] _historyTrust = new float[HistoryLength];
        private readonly Quaternion[] _historyRotation = new Quaternion[HistoryLength];
        private readonly float[] _historyDt = new float[HistoryLength];
        private int _historyCount;
        private int _historyNext;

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
                StopMoving();
                _hasPrevious = false;
                _historyCount = 0;
                dt = MaxStepSeconds;
            }

            var angularSpeed = deviceAngularVelocity.magnitude;

            // Dönüş bitince de bir süre güvenme: yavaşlama ivmesi tek başına sayılırsa kılıç geriye fırlar.
            _recentAngularSpeed = Mathf.Max(angularSpeed, _recentAngularSpeed * Mathf.Exp(-dt / s.rotationReleaseSeconds));
            var rotating = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.rotationFadeStart, s.rotationFadeEnd, _recentAngularSpeed));

            // Hızlı savurmanın yavaşlaması da ivme verir ve elin durmasından sonraya sarkar; tek başına sayılırsa kabza geri
            // süzülür. Bir hamlede güven sadece azalır, el durunca (StopMoving) tazelenir.
            _swing = Mathf.Max(_swing, rotating);
            var trust = 1f - _swing;

            // Kol modelinin zaten saydığı ivme: α × r + ω × (ω × r). Telefonun üst kenarı dirsekten dışarı bakar.
            var arm = Vector3.forward * s.forearmLength;
            var angularAcceleration = _hasPrevious ? (deviceAngularVelocity - _previousAngularVelocity) / dt : Vector3.zero;
            var modelled = Vector3.Cross(angularAcceleration, arm) +
                           Vector3.Cross(deviceAngularVelocity, Vector3.Cross(deviceAngularVelocity, arm));
            _previousAngularVelocity = deviceAngularVelocity;

            _hasPrevious = true;
            var residual = deviceAcceleration - modelled;
            Remember(residual, deviceToWorld, trust, dt);

            // Başlama/durma kararı titremesi süzülmüş ivmeyle verilir.
            if (!_hasFilter)
            {
                _filterOnce = _filtered = _baseline = residual;
                _hasFilter = true;
            }
            var filter = 1f - Mathf.Exp(-dt / TremorFilterSeconds);
            _filterOnce += (residual - _filterOnce) * filter;
            _filtered += (_filterOnce - _filtered) * filter;
            _baseline += (_filtered - _baseline) * (1f - Mathf.Exp(-dt / BaselineSeconds));

            var fromBias = (_filtered - _deviceBias).magnitude;
            var steady = (_filtered - _baseline).magnitude < CalmVariation;
            var calm = steady && fromBias < CalmAcceleration;
            _steadySeconds = steady ? _steadySeconds + dt : 0f;
            // Titremeyen el süzgecin sönmesini beklemeden durdu sayılsın.
            _quietSeconds = (residual - _deviceBias).magnitude < CalmVariation ? _quietSeconds + dt : 0f;
            _calmSeconds = calm ? _calmSeconds + dt : 0f;
            // Hızlı giden elin ivmesi de bir an sıfırdan geçer; hız yüksekken durdu demek için daha uzun bekle.
            var needed = s.stillSeconds + FastStillSeconds * Mathf.Min(Velocity.magnitude, 0.6f);
            var still = _calmSeconds >= needed || _quietSeconds >= needed || _steadySeconds >= SteadySeconds;

            var step = Vector3.zero;
            if (still)
            {
                StopMoving();
                // Sensör hatası telefona yapışıktır (telefonla döner), bu yüzden telefon ekseninde öğrenilir.
                if (_calmSeconds > 0f || _steadySeconds >= SteadySeconds)
                    _deviceBias = Vector3.Lerp(_deviceBias, _baseline, 1f - Mathf.Exp(-dt / BiasLearnSeconds));
            }
            else if (IsMoving)
            {
                var acceleration = deviceToWorld * (residual - _deviceBias) * trust;
                var average = _hasPreviousAcceleration ? 0.5f * (_previousAcceleration + acceleration) : acceleration;
                var before = Velocity;
                Velocity = (Velocity + average * dt) * Mathf.Exp(-dt / s.velocityDecaySeconds - _swing * dt / RotatingVelocityDecaySeconds);
                if (calm) Velocity *= Mathf.Exp(-dt / CalmVelocityDecaySeconds);
                _previousAcceleration = acceleration;
                _hasPreviousAcceleration = true;
                step = 0.5f * (before + Velocity) * dt * s.gain;
            }
            else if (fromBias > s.moveAcceleration)
            {
                StartMoving(s.gain, trust);
            }

            var share = 1f - Mathf.Exp(-dt / CatchUpSeconds);
            step += _catchUp * share;
            _catchUp *= (1f - share) * Mathf.Exp(-_swing * dt / RotatingVelocityDecaySeconds);
            Offset += step;

            // Merkeze dönüş süreye değil harekete bağlı: el durunca kılıç da durur.
            var turnRate = Mathf.Min(Mathf.Max(0f, angularSpeed - s.stillAngularSpeed) / s.returnRadians, MaxReturnRate);
            Offset *= Mathf.Exp(-step.magnitude / s.returnMeters - turnRate * dt);

            // Hıza dokunma: sınırda hız sıfırlanırsa hamlenin yavaşlaması kılıcı geriye iter.
            Offset = Vector3.ClampMagnitude(Offset, s.maxRange);
            // Kılıç artık bırakıldığı yerde kaldığı için geride de kalabilir, o zaman ucu düşmana yetişmez.
            if (Offset.z < -s.backRange) Offset = new Vector3(Offset.x, Offset.y, -s.backRange);
        }

        /// <summary>Merkeze al. Öğrenilen sensör hatası korunur.</summary>
        public void Reset()
        {
            Offset = Vector3.zero;
            StopMoving();
            _hasPrevious = false;
            _hasFilter = false;
            _historyCount = 0;
            _calmSeconds = 0f;
            _steadySeconds = 0f;
            _quietSeconds = 0f;
            _recentAngularSpeed = 0f;
        }

        private void StopMoving()
        {
            IsMoving = false;
            _swing = 0f;
            Velocity = Vector3.zero;
            _catchUp = Vector3.zero;
        }

        /// <summary>Hamle süzgeç yüzünden biraz geç fark edilir; o arada olanı son örneklerden geri say.</summary>
        private void StartMoving(float gain, float trust)
        {
            IsMoving = true;
            _hasPreviousAcceleration = false;
            _calmSeconds = 0f;
            Velocity = Vector3.zero;
            _catchUp = Vector3.zero;
            for (var i = _historyCount; i > 0; i--)
            {
                var k = (_historyNext - i + HistoryLength) % HistoryLength;
                Velocity += _historyRotation[k] * (_historyAcceleration[k] - _deviceBias) * (_historyTrust[k] * _historyDt[k]);
                _catchUp += Velocity * (_historyDt[k] * gain);
            }
            Velocity *= trust;
            _catchUp *= trust;
        }

        private void Remember(Vector3 acceleration, Quaternion rotation, float trust, float dt)
        {
            _historyAcceleration[_historyNext] = acceleration;
            _historyRotation[_historyNext] = rotation;
            _historyTrust[_historyNext] = trust;
            _historyDt[_historyNext] = dt;
            _historyNext = (_historyNext + 1) % HistoryLength;
            _historyCount = Mathf.Min(_historyCount + 1, HistoryLength);
        }
    }
}
