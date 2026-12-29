using System;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gyroslash.Phone
{
    /// <summary>
    /// Telefonsuz test aracı: fareyle bir "sanal telefon" çevirir ve gerçek telefonun
    /// yollayacağı paketlerin AYNISINI UDP ile 127.0.0.1:9000'e yollar.
    /// Böylece ağ, JSON, eksen dönüşümü ve kalibrasyonun hepsi telefon olmadan test edilir.
    /// Sunumda telefon bağlanmazsa yedek giriş olarak da kullanılır (docs/DECISIONS.md K10).
    ///
    /// Kontroller (sağ tık basılıyken):
    ///   Fare sağa-sola  → yaw      Fare yukarı-aşağı → pitch      Tekerlek → roll
    ///   C               → telefondaki "yeniden ortala" butonu gibi recenter yollar
    ///   Sol tık         → saldırı: kılıç ekran ortasından fareye doğru hızla savrulur (K10).
    ///                     Ayrı bir "sahte saldırı" yolu yok; savuruş gerçek telefon gibi paketle gider,
    ///                     AttackDetector onu gerçek hareketten algılar. Yani tüm zincir test edilmiş olur.
    ///
    /// Gerçek telefon bağlanınca (FakePhone dışında bir cihazdan "hello" gelince) kendini OTOMATİK kapatır,
    /// iki kaynak birbirine karışmasın diye. Tekrar açmak için oyunda F2 (PhoneDebugHud).
    /// </summary>
    public class FakePhone : MonoBehaviour
    {
        public string targetHost = "127.0.0.1";
        public int targetPort = 9000;

        [Tooltip("Saniyede kaç paket. Gerçek telefon 60-100 yollayacak.")]
        [Range(10, 200)]
        public int sendRateHz = 100;

        [Tooltip("Fare hassasiyeti, derece / piksel.")]
        public float mouseSensitivity = 0.3f;

        public Key recenterKey = Key.C;

        [Header("Sol tık savuruşu")]
        [Tooltip("Savuruşun toplam açısı, derece.")]
        public float swingArcDegrees = 100f;
        [Tooltip("Geri çekme (yavaş, saldırı sayılmaz), saniye.")]
        public float windupSeconds = 0.35f;
        [Tooltip("Vuruş (hızlı, saldırı), saniye.")]
        public float strikeSeconds = 0.15f;
        [Tooltip("Ortaya geri dönüş (yavaş), saniye.")]
        public float recoverSeconds = 0.5f;

        [Tooltip("Gerçek telefon bağlanınca FakePhone kendini kapatsın.")]
        public bool autoDisableOnRealPhone = true;

        [Tooltip("Boşsa sahnede otomatik bulunur.")]
        public PhoneReceiver receiver;

        public const string DeviceName = "FakePhone";

        private UdpClient _client;
        private long _seq;
        private float _yaw, _pitch, _roll;
        private float _sentYaw, _sentPitch, _sentRoll;   // en son paketle yollanan açılar
        private float _sendAccumulator;
        private Quaternion _previousUnity = Quaternion.identity;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private string _nameAtEnable;

        // Sol tık savuruşu: _swingDir yönünde, zamanla değişen bir ofset (derece).
        private bool _swinging;
        private float _swingTime;
        private Vector2 _swingDir;
        private Vector2? _nextSwingDir;   // savuruş sürerken basılan tık; bitince oynar
        private Vector2 _swingOffset;

        private void OnEnable()
        {
            if (!Gyroslash.Combat.SceneRef.Require(this, receiver, nameof(receiver))) return;
            _nameAtEnable = receiver != null ? receiver.DeviceName : null;
            _client = new UdpClient();
            _seq = 0;
            Send("{\"type\":\"hello\",\"device\":\"" + DeviceName + "\"}");
        }

        private void OnDisable()
        {
            _client?.Close();
            _client = null;
        }

        private void Update()
        {
            // Bizim hello'muz alıcıya ulaşınca isim "FakePhone" olur; ondan sonra gelen
            // başka bir isim gerçek telefondur. (Açıldığımız anda duran eski isme bakmayız.)
            if (receiver != null && receiver.DeviceName == DeviceName)
                _nameAtEnable = DeviceName;

            var realHello = receiver != null && receiver.IsConnected &&
                receiver.DeviceName != DeviceName && receiver.DeviceName != "-" &&
                receiver.DeviceName != _nameAtEnable;
            // Telefon Unity'den önce bağlandıysa hello'su gelmez; örneği başka bir makineden gelirse yine gerçek telefondur.
            var realSamples = receiver != null && receiver.IsConnected && receiver.HasSample && !receiver.LastSampleFromLocalhost;
            if (autoDisableOnRealPhone && (realHello || realSamples))
            {
                UnityEngine.Debug.Log($"[FakePhone] Gerçek telefon bağlandı ({receiver.DeviceName}), FakePhone kapatıldı. Geri açmak için F2.");
                enabled = false;
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, -89f, 89f);
                _roll += mouse.scroll.ReadValue().y * 0.05f;
            }

            if (Keyboard.current != null && Keyboard.current[recenterKey].wasPressedThisFrame)
                Send("{\"type\":\"recenter\"}");

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var fromCenter = mouse.position.ReadValue() - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                // Tam ortaya tıklanırsa sağa savur.
                _nextSwingDir = fromCenter.sqrMagnitude > 400f ? fromCenter.normalized : Vector2.right;
            }
            if (_nextSwingDir.HasValue && !_swinging)
            {
                _swingDir = _nextSwingDir.Value;
                _nextSwingDir = null;
                _swingTime = 0f;
                _swinging = true;
            }

            // Kare hızından bağımsız, sabit hızda yolla.
            // Fare açıları kare başına bir kez değişir; bunu bu karenin paketlerine EŞİT dağıtırız.
            // Dağıtmasak 60 FPS'te 100 Hz yollarken paketlerin biri tüm hareketi, öbürü sıfırı taşır,
            // açısal hız titrer ve AttackDetector saldırıyı yarıda "bitti" sanar.
            var interval = 1f / sendRateHz;
            _sendAccumulator += Time.unscaledDeltaTime;
            var count = Mathf.Min(Mathf.FloorToInt(_sendAccumulator / interval), 10);
            var fromYaw = _sentYaw;
            var fromPitch = _sentPitch;
            var fromRoll = _sentRoll;
            for (var i = 0; i < count; i++)
            {
                _sendAccumulator -= interval;
                var f = (i + 1f) / count;
                _sentYaw = Mathf.Lerp(fromYaw, _yaw, f);
                _sentPitch = Mathf.Lerp(fromPitch, _pitch, f);
                _sentRoll = Mathf.Lerp(fromRoll, _roll, f);
                UpdateSwing(interval);   // savuruş paket zamanıyla ilerler, kare hızından etkilenmez
                SendSample(interval);
            }
            // Uzun bir takılmadan sonra birikmiş paketleri topluca yollama.
            _sendAccumulator = Mathf.Min(_sendAccumulator, interval);
        }

        /// <summary>
        /// Savuruş üç parça: yavaşça geri çek (-yarım yay), hızla öbür tarafa vur (+yay), yavaşça ortaya dön.
        /// Hızlar: geri çekme ve dönüş AttackDetector eşiğinin altında, vuruş üstünde kalacak şekilde ayarlı.
        /// </summary>
        private void UpdateSwing(float dt)
        {
            if (!_swinging)
            {
                _swingOffset = Vector2.zero;
                return;
            }

            _swingTime += dt;
            var back = -0.5f * swingArcDegrees;
            var front = 0.5f * swingArcDegrees;
            float amount;
            var t = _swingTime;
            if (t < windupSeconds)
                amount = Mathf.Lerp(0f, back, t / windupSeconds);
            else if ((t -= windupSeconds) < strikeSeconds)
                amount = Mathf.Lerp(back, front, t / strikeSeconds);
            else if ((t -= strikeSeconds) < recoverSeconds)
                amount = Mathf.Lerp(front, 0f, t / recoverSeconds);
            else
            {
                amount = 0f;
                _swinging = false;
            }
            _swingOffset = _swingDir * amount;
        }

        private void SendSample(float dt)
        {
            // Sanal telefonun Unity'deki yönelimi: düz duruyor, üst kenarı ileri (+Z).
            // Ekranda sağa savuruş = yaw artar, yukarı savuruş = pitch azalır (Unity'de +pitch aşağı eğer).
            var unity = Quaternion.Euler(_sentPitch - _swingOffset.y, _sentYaw + _swingOffset.x, _sentRoll);

            // Açısal hız: önceki ve şimdiki yönelimin farkından, telefon-yerel eksende.
            var deltaRot = Quaternion.Inverse(_previousUnity) * unity;
            deltaRot.ToAngleAxis(out var angleDeg, out var axis);
            if (angleDeg > 180f) angleDeg -= 360f;
            var omegaLocal = float.IsNaN(axis.x) || dt <= 0f
                ? Vector3.zero
                : axis * (angleDeg * Mathf.Deg2Rad / dt);
            _previousUnity = unity;

            // Gerçek telefon gibi Android koordinatlarına çevirip yolla.
            var q = PhoneOrientation.ToAndroid(unity);
            var g = PhoneOrientation.GyroToAndroid(omegaLocal);

            var packet = new PhonePacket
            {
                type = PhonePacket.TypeSample,
                seq = _seq++,
                t = _clock.ElapsedMilliseconds,
                q = new[] { q.x, q.y, q.z, q.w },
                g = new[] { g.x, g.y, g.z },
            };
            Send(JsonUtility.ToJson(packet));
        }

        private void Send(string json)
        {
            if (_client == null) return;
            try
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                _client.Send(bytes, bytes.Length, targetHost, targetPort);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[FakePhone] Gönderilemedi: {e.Message}");
            }
        }
    }
}
