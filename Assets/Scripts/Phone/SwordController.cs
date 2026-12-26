using Gyroslash.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Phone
{
    /// <summary>
    /// Telefonun yönelimini kılıca 1:1 uygular, ivmesinden kısa hamleleri konuma çevirir. Bu scripti kılıcın PİVOT objesine koy
    /// (el gibi düşün: kameranın child'ı, ekranın sağ altında). Kılıç modeli pivot'un child'ı olur
    /// ve bıçağı pivot'un +Z yönüne uzanır.
    ///
    /// Zincir:  final = yawFix * telefonUnity * mountOffset
    ///   telefonUnity : Android quaternion'unun Unity'ye çevrilmiş hali
    ///   yawFix       : kalibrasyonda bulunan "ileri neresi" düzeltmesi (sadece Y ekseninde)
    ///   mountOffset  : telefonun eksenleri ile kılıç modelinin eksenleri arasındaki sabit fark
    ///
    /// telefonUnity son örneğin kendisi değil, SwordMotionSmoother'ın onu şu ana taşımış halidir.
    /// Sıra: PhoneReceiver'dan (0) sonra, yoksa örnekler bir kare geç görünür; AttackDetector'dan (100) önce.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class SwordController : MonoBehaviour
    {
        [Header("Bağlantılar")]
        public PhoneReceiver receiver;

        [Tooltip("Kılıç kimin yönüne göre dönsün? Boşsa dünya. Genelde kamera (oyuncu düşmana bakar).")]
        public Transform reference;

        [Header("Ayarlar")]
        [Tooltip("Telefon eksenleri ile kılıç modeli arasındaki sabit açı farkı. Kılıç yanlış eksende duruyorsa buradan çevir.")]
        public Vector3 mountOffsetEuler = Vector3.zero;

        [Tooltip("0 = yumuşatma yok (en düşük gecikme). Titreme olursa 0.2-0.5 dene; her yumuşatma gecikme ekler.")]
        [Range(0f, 0.95f)]
        public float smoothing = 0f;

        [Tooltip("Paketler arasında kılıcı jiroskop hızıyla yürüt. Kapalıysa son örnek olduğu gibi gösterilir (Wi-Fi takılınca sıçrar).")]
        public bool predictBetweenSamples = true;

        [Tooltip("PC'de yeniden ortalama tuşu.")]
        public Key recenterKey = Key.R;

        [Tooltip("İlk örnek gelince otomatik kalibre et.")]
        public bool autoRecenterOnFirstSample = true;

        [Header("Konum (kısa hamle takibi)")]
        [Tooltip("Telefonun ivmesinden kılıcın konumunu da oynat. Kapalıysa kılıç sadece döner.")]
        public bool trackPosition = true;
        public HandPositionSettings positionSettings = new HandPositionSettings();

        /// <summary>Solak: kılıç ekranın solunda durur. Dönüş ve saldırı yönü değişmez, sadece duruş yeri aynalanır.</summary>
        [System.NonSerialized] public bool leftHanded;

        /// <summary>Kılıcın dünyadaki yönelimi (pivot'un rotation'ı).</summary>
        public Quaternion SwordRotation { get; private set; } = Quaternion.identity;

        /// <summary>Bıçağın baktığı yön, dünya koordinatlarında. AttackDetector kullanacak.</summary>
        public Vector3 BladeDirection => SwordRotation * Vector3.forward;

        /// <summary>Kılıcın açısal hızı, dünya koordinatlarında, rad/s. AttackDetector kullanacak.</summary>
        public Vector3 AngularVelocity { get; private set; }

        /// <summary>Elin dönüşten bağımsız hızı (kolu yana itmek gibi), dünya koordinatlarında, m/s.</summary>
        public Vector3 HandSlideVelocity { get; private set; }

        /// <summary>Kılıcın merkezine göre kayması, dünya koordinatlarında, metre.</summary>
        public Vector3 PositionOffset { get; private set; }

        /// <summary>Kılıcı en son süren örneğin bilgileri (AttackEvent'in zaman/sıra alanları için).</summary>
        public long LastSourceTimestampMs { get; private set; }
        public long LastReceivedTimestampMs { get; private set; }
        public long LastSequence { get; private set; }

        /// <summary>Kılıç şu an canlı veriyle mi dönüyor? (telefon bağlı ve en az bir örnek gelmiş)</summary>
        public bool HasLiveData => receiver != null && receiver.HasSample && receiver.IsConnected;

        private Quaternion _yawFix = Quaternion.identity;
        private bool _calibrated;
        private Quaternion _lastPhoneUnity = Quaternion.identity;
        private readonly HandPositionEstimator _position = new HandPositionEstimator();
        private readonly SwordMotionSmoother _motion = new SwordMotionSmoother();
        private Vector3 _restLocalPosition;
        private long _lastPositionSampleMs = -1;

        private void Awake()
        {
            _restLocalPosition = transform.localPosition;
        }

        private void OnEnable()
        {
            ResetPosition();
            if (receiver != null)
                receiver.RecenterRequested += Recenter;
        }

        private void OnDisable()
        {
            if (receiver != null)
                receiver.RecenterRequested -= Recenter;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current[recenterKey].wasPressedThisFrame)
                Recenter();

            if (receiver == null || !receiver.HasSample)
            {
                transform.position = RestPosition();
                return;
            }

            var s = receiver.LatestSample;
            var phoneUnity = PhoneOrientation.ToUnity(s.Qx, s.Qy, s.Qz, s.Qw);
            _lastPhoneUnity = phoneUnity;

            if (!_calibrated && autoRecenterOnFirstSample)
                Recenter();

            // Açısal hız GyroToUnityLocal'den ham gelir: saldırı algılama tahmine değil ölçüme bakar.
            var phoneWorld = _yawFix * phoneUnity;              // telefonun düzeltilmiş yönelimi
            ReadSamples(s, phoneUnity);
            var shown = predictBetweenSamples ? _motion.Rotation : phoneUnity;
            var target = _yawFix * shown * Quaternion.Euler(mountOffsetEuler);

            // Açısal hız: telefon-yerel → dünya. (mountOffset açısal hızı değiştirmez, aynı cisim.)
            var omegaLocal = PhoneOrientation.GyroToUnityLocal(s.Gx, s.Gy, s.Gz);
            var omegaWorld = phoneWorld * omegaLocal;

            if (reference != null)
            {
                target = reference.rotation * target;
                omegaWorld = reference.rotation * omegaWorld;
            }

            SwordRotation = smoothing <= 0f
                ? target
                : Quaternion.Slerp(SwordRotation, target, 1f - smoothing);
            AngularVelocity = omegaWorld;
            LastSourceTimestampMs = s.PhoneTimeMs;
            LastReceivedTimestampMs = (long)s.ReceivedAtMs;
            LastSequence = s.Seq;

            transform.rotation = SwordRotation;
            UpdatePosition();
        }

        /// <summary>Bu karede gelen örnekleri konum tahminine ve ara doldurucuya ver.</summary>
        private void ReadSamples(PhoneSample latest, Quaternion phoneUnity)
        {
            var now = Time.unscaledTimeAsDouble;
            var track = trackPosition && receiver.IsConnected;
            if (!track) ResetPosition();

            foreach (var s in receiver.NewSamples)
            {
                _motion.ObserveClock(now, s.PhoneTimeMs);
                if (!track || !s.HasAcceleration)
                    continue;
                var dt = _lastPositionSampleMs < 0 ? 0f : (s.PhoneTimeMs - _lastPositionSampleMs) / 1000f;
                _lastPositionSampleMs = s.PhoneTimeMs;

                _position.Step(dt,
                    PhoneOrientation.AccelerationToUnityLocal(s.Ax, s.Ay, s.Az),
                    _yawFix * PhoneOrientation.ToUnity(s.Qx, s.Qy, s.Qz, s.Qw),
                    PhoneOrientation.GyroToUnityLocal(s.Gx, s.Gy, s.Gz),
                    positionSettings);
            }

            if (receiver.NewSamples.Count > 0 || !_motion.HasSample)
                _motion.SetSample(now, latest.PhoneTimeMs, phoneUnity,
                    PhoneOrientation.GyroToUnityLocal(latest.Gx, latest.Gy, latest.Gz),
                    _position.Offset, _position.Velocity * positionSettings.gain);
            else
                _motion.Advance(now);
        }

        private void UpdatePosition()
        {
            var view = reference != null ? reference.rotation : Quaternion.identity;
            var arm = trackPosition
                ? HandPositionEstimator.ArmOffset(Quaternion.Inverse(view) * BladeDirection, positionSettings.forearmLength)
                : Vector3.zero;
            PositionOffset = view * (arm + (predictBetweenSamples ? _motion.Hand : _position.Offset));
            HandSlideVelocity = view * _position.Velocity;
            transform.position = RestPosition() + PositionOffset;
        }

        /// <summary>Elin kaymasız duruş yeri, dünya koordinatlarında.</summary>
        public Vector3 RestPosition()
        {
            var local = _restLocalPosition;
            if (leftHanded) local.x = -local.x;
            return transform.parent != null ? transform.parent.TransformPoint(local) : local;
        }

        private void ResetPosition()
        {
            _position.Reset();
            _motion.ResetHand();
            _lastPositionSampleMs = -1;
        }

        /// <summary>
        /// Yeniden ortala: telefonun şu an baktığı yatay yönü "ileri" kabul et.
        ///
        /// GAME_ROTATION_VECTOR yerçekimini bilir, yani eğim (pitch) ve yatış (roll) zaten doğru.
        /// Bilmediği tek şey yaw, yani "ileri neresi". O yüzden SADECE yaw'ı sıfırlarız.
        /// Tüm quaternion'u sıfırlasaydık, oyuncu telefonu eğik tutarken kalibre edince kılıç hep eğik kalırdı.
        /// </summary>
        public void ResetCalibration()
        {
            _calibrated = false;
        }

        public void Recenter()
        {
            if (receiver == null || !receiver.HasSample)
                return;

            var bladeForward = _lastPhoneUnity * Vector3.forward;   // telefonun üst kenarı
            var flat = new Vector3(bladeForward.x, 0f, bladeForward.z);

            // Telefon dümdüz yukarı/aşağı bakıyorsa üst kenarın yatay izdüşümü yok olur;
            // o durumda ekranın baktığı yönü kullan.
            if (flat.sqrMagnitude < 0.04f)
            {
                var screenNormal = _lastPhoneUnity * Vector3.up;
                flat = new Vector3(screenNormal.x, 0f, screenNormal.z);
            }
            if (flat.sqrMagnitude < 1e-6f)
                return;

            var yawDegrees = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            _yawFix = Quaternion.Euler(0f, -yawDegrees, 0f);
            _calibrated = true;
            ResetPosition();
        }
    }
}
