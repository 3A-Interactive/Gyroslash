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
    /// Sunumda telefon bağlanmazsa yedek giriş olarak da kullanılır (plans K10).
    ///
    /// Kontroller (sağ tık basılıyken):
    ///   Fare sağa-sola  → yaw      Fare yukarı-aşağı → pitch      Tekerlek → roll
    ///   C               → telefondaki "yeniden ortala" butonu gibi recenter yollar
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

        [Tooltip("Gerçek telefon bağlanınca FakePhone kendini kapatsın.")]
        public bool autoDisableOnRealPhone = true;

        [Tooltip("Boşsa sahnede otomatik bulunur.")]
        public PhoneReceiver receiver;

        public const string DeviceName = "FakePhone";

        private UdpClient _client;
        private long _seq;
        private float _yaw, _pitch, _roll;
        private float _sendAccumulator;
        private Quaternion _previousUnity = Quaternion.identity;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private string _nameAtEnable;

        private void OnEnable()
        {
            if (receiver == null)
                receiver = FindAnyObjectByType<PhoneReceiver>();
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

            if (autoDisableOnRealPhone && receiver != null && receiver.IsConnected &&
                receiver.DeviceName != DeviceName && receiver.DeviceName != "-" &&
                receiver.DeviceName != _nameAtEnable)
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

            // Kare hızından bağımsız, sabit hızda yolla.
            _sendAccumulator += Time.unscaledDeltaTime;
            var interval = 1f / sendRateHz;
            var sentThisFrame = 0;
            while (_sendAccumulator >= interval && sentThisFrame < 10)
            {
                _sendAccumulator -= interval;
                sentThisFrame++;
                SendSample(interval);
            }
        }

        private void SendSample(float dt)
        {
            // Sanal telefonun Unity'deki yönelimi: düz duruyor, üst kenarı ileri (+Z).
            var unity = Quaternion.Euler(_pitch, _yaw, _roll);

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
