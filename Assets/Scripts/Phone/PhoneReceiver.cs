using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Gyroslash.Phone
{
    /// <summary>
    /// UDP 9000'i dinleyip telefondan gelen paketleri alır (plans/02-PROTOKOL.md).
    ///
    /// Nasıl çalışır:
    /// - Socket.Receive beklerken bloklar. Update'te yapsaydık oyun donardı, o yüzden ayrı thread'de çalışır.
    /// - Arka plan thread'i Unity API'sine (transform, Time vs.) DOKUNAMAZ. Sadece paketi parse edip
    ///   "son örnek" değişkenine kilitle (lock) yazar. Ana thread Update'te oradan okur.
    /// - Kılıcın dönüşü için sadece EN SON örnek önemli.
    /// - Konum için ivmenin integrali alınır, orada atlanan her örnek hata olur; bu yüzden son kareden
    ///   beri gelenlerin hepsi NewSamples'ta durur.
    /// - "recenter" gibi komutlar kaybolmasın diye ayrı bir kuyruğa girer.
    /// </summary>
    public class PhoneReceiver : MonoBehaviour
    {
        [Tooltip("PC'nin dinlediği UDP portu. Protokolde 9000.")]
        public int port = 9000;

        [Tooltip("Bu kadar ms paket gelmezse telefon koptu sayılır.")]
        public int timeoutMs = 3000;

        [Tooltip("Kalibrasyona basınca kaç saniye telefon aransın?")]
        public int pairingSeconds = 60;

        /// <summary>Telefon "yeniden ortala" butonuna basınca tetiklenir (ana thread'de).</summary>
        public event Action RecenterRequested;

        public bool IsConnected { get; private set; }
        public bool HasSample { get; private set; }
        public PhoneSample LatestSample { get; private set; }

        /// <summary>Son Update'ten beri gelen örnekler, eskiden yeniye. Sonraki Update'te değişir.</summary>
        public IReadOnlyList<PhoneSample> NewSamples => _newSamples;

        /// <summary>Son saniyede gelen örnek sayısı (Hz).</summary>
        public int PacketsPerSecond { get; private set; }

        /// <summary>seq boşluklarına göre kayıp yüzdesi (son saniye).</summary>
        public float LossPercent { get; private set; }

        /// <summary>Son örneğin yaşı, ms.</summary>
        public double LastPacketAgeMs => _hasAnyPacket ? NowMs - _lastPacketAtMs : double.PositiveInfinity;

        public string DeviceName { get; private set; } = "-";

        /// <summary>
        /// Son sensör örneği bu bilgisayarın kendisinden mi geldi (FakePhone)? Telefon Unity'den önce bağlanırsa
        /// hello'yu kaçırırız ama örnekleri gelir; FakePhone bunu görüp kendini kapatır, iki kaynak karışmaz.
        /// </summary>
        public bool LastSampleFromLocalhost { get; private set; } = true;

        /// <summary>Gerçek bir telefondan şu an veri akıyor mu? (FakePhone sayılmaz)</summary>
        public bool HasRealPhone => IsConnected && HasSample && !LastSampleFromLocalhost;

        /// <summary>Kalibrasyona basıldı, telefonun hello'su bekleniyor.</summary>
        public bool IsPairing
        {
            get { lock (_lock) return _running && NowMs < _pairingUntilMs; }
        }

        /// <summary>Telefonu aramak için kalan süre, sn. Arama yoksa 0.</summary>
        public float PairingSecondsLeft
        {
            get { lock (_lock) return _running ? Mathf.Max(0f, (float)(_pairingUntilMs - NowMs) / 1000f) : 0f; }
        }

        private List<PhoneSample> _newSamples = new List<PhoneSample>(MaxPendingSamples);

        // ---- thread'ler arası paylaşılan veriler (hepsi _lock ile korunur) ----
        private readonly object _lock = new object();
        private const int MaxPendingSamples = 64;
        private List<PhoneSample> _sharedSamples = new List<PhoneSample>(MaxPendingSamples);
        private int _sharedCountThisSecond;
        private long _sharedLostThisSecond;
        private long _lastSeq = -1;
        private string _sharedDeviceName;
        private bool _sharedFromLocalhost = true;
        private double _pairingUntilMs;      // bu ana kadar yeni bir telefonun hello'su kabul edilir
        private IPAddress _pairedAddress;    // son eşleşen telefon
        private IPEndPoint _phone;           // son örneği yollayan telefon; ona cevap buradan gider

        private readonly ConcurrentQueue<string> _commands = new ConcurrentQueue<string>();

        private UdpClient _client;
        private Thread _thread;
        private volatile bool _running;

        // Stopwatch thread güvenlidir; Time.time ise sadece ana thread'de okunabilir.
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static double NowMs => Clock.Elapsed.TotalMilliseconds;

        private volatile bool _hasAnyPacket;
        private double _lastPacketAtMs;
        private double _statsWindowStartMs;

        private void OnEnable()
        {
            // Editör odak kaybedince oyun durmasın, yoksa paket alımı da durur.
            Application.runInBackground = true;
            StartListening();
        }

        private void OnDisable()
        {
            // Socket'i kapatmazsak Play'den çıkıp girince "port zaten kullanımda" hatası alırız.
            StopListening();
        }

        private void StartListening()
        {
            try
            {
                _client = new UdpClient(port);
                DisableWindowsConnReset(_client);
            }
            catch (SocketException e)
            {
                Debug.LogError($"[PhoneReceiver] {port} portu açılamadı: {e.Message}. Başka bir program (ya da ikinci bir PhoneReceiver) kullanıyor olabilir.");
                enabled = false;
                return;
            }

            _running = true;
            _statsWindowStartMs = NowMs;
            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "PhoneReceiver" };
            _thread.Start();
            Debug.Log($"[PhoneReceiver] UDP {port} dinleniyor.");
        }

        private void StopListening()
        {
            _running = false;
            _client?.Close();   // Bloklanmış Receive'i bir exception ile uyandırır.
            _client = null;
            if (_thread != null && _thread.IsAlive)
                _thread.Join(500);
            _thread = null;
            IsConnected = false;
        }

        /// <summary>
        /// Windows'ta UDP ile bir adrese cevap yollayıp karşı taraf kapanınca, sonraki Receive
        /// "bağlantı karşı tarafça kapatıldı" (10054) hatası fırlatır ve alım ölür. Bu ayar onu kapatır.
        /// </summary>
        private static void DisableWindowsConnReset(UdpClient client)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor &&
                Application.platform != RuntimePlatform.WindowsPlayer)
                return;

            const int SIO_UDP_CONNRESET = -1744830452;
            try { client.Client.IOControl(SIO_UDP_CONNRESET, new byte[] { 0 }, null); }
            catch (Exception) { /* desteklenmiyorsa sorun değil */ }
        }

        /// <summary>
        /// Kalibrasyon butonu: telefon ağa broadcast ile hello yollar, biz de bu süre içinde gelen ilk hello'ya
        /// ack döneriz. Telefon PC'nin adresini ack'in geldiği yerden öğrenir, kimse IP yazmaz.
        /// Telefon zaten bağlıysa bir şey yapmaz.
        /// </summary>
        public void BeginPairing()
        {
            if (HasRealPhone) return;
            lock (_lock) _pairingUntilMs = NowMs + pairingSeconds * 1000.0;
        }

        /// <summary>
        /// Hello'ya cevap verelim mi? Kalibrasyona basılmadıysa ağdaki yabancı telefonlara cevap vermeyiz.
        /// Eşleşmiş telefonun hello'suna her zaman cevap veririz: ack yolda kaybolabilir ya da telefon kopup dönebilir.
        /// </summary>
        private bool AcceptHello(PhonePacket packet, IPEndPoint sender)
        {
            lock (_lock)
            {
                if (!IPAddress.IsLoopback(sender.Address))
                {
                    if (NowMs >= _pairingUntilMs && !sender.Address.Equals(_pairedAddress))
                        return false;
                    _pairedAddress = sender.Address;
                    _pairingUntilMs = 0;
                }
                _sharedDeviceName = string.IsNullOrEmpty(packet.device) ? sender.Address.ToString() : packet.device;
                _lastSeq = -1; // Yeni bağlantı: telefonun seq sayacı sıfırdan başlar.
                return true;
            }
        }

        // ================= ARKA PLAN THREAD'İ =================
        private void ReceiveLoop()
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                byte[] data;
                try
                {
                    data = _client.Receive(ref remote);
                }
                catch (SocketException)
                {
                    if (!_running) return;   // Close() çağrıldı, normal çıkış.
                    continue;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                HandlePacket(data, remote);
            }
        }

        private void HandlePacket(byte[] data, IPEndPoint sender)
        {
            PhonePacket packet;
            try
            {
                packet = JsonUtility.FromJson<PhonePacket>(Encoding.UTF8.GetString(data));
            }
            catch (Exception)
            {
                return; // Bozuk paket: sessizce at.
            }
            if (packet == null || packet.type == null)
                return;

            // Kabul edilmeyen hello "bağlı" göstermesin diye bu kontrol zaman damgasından önce.
            if (packet.type == PhonePacket.TypeHello && !AcceptHello(packet, sender))
                return;

            _lastPacketAtMs = NowMs;
            _hasAnyPacket = true;

            switch (packet.type)
            {
                case PhonePacket.TypeSample:
                    HandleSample(packet, sender);
                    break;

                case PhonePacket.TypeHello:
                    SendAck(sender);
                    break;

                case PhonePacket.TypeRecenter:
                    _commands.Enqueue(PhonePacket.TypeRecenter);
                    break;
            }
        }

        private void HandleSample(PhonePacket p, IPEndPoint sender)
        {
            if (p.q == null || p.q.Length < 4)
                return;

            var sample = new PhoneSample
            {
                Seq = p.seq,
                PhoneTimeMs = p.t,
                ReceivedAtMs = NowMs,
                Qx = p.q[0], Qy = p.q[1], Qz = p.q[2], Qw = p.q[3],
            };
            if (p.g != null && p.g.Length >= 3)
            {
                sample.Gx = p.g[0]; sample.Gy = p.g[1]; sample.Gz = p.g[2];
            }
            if (p.a != null && p.a.Length >= 3)
            {
                sample.HasAcceleration = true;
                sample.Ax = p.a[0]; sample.Ay = p.a[1]; sample.Az = p.a[2];
            }
            if (p.j != null && p.j.Length >= 2)
                sample.Stick = Vector2.ClampMagnitude(new Vector2(p.j[0], p.j[1]), 1f);

            lock (_lock)
            {
                // UDP sırayı garanti etmez: eski bir paket geç gelirse onu at.
                if (_lastSeq >= 0 && p.seq <= _lastSeq && _lastSeq - p.seq < 1000)
                    return;
                if (_lastSeq >= 0 && p.seq > _lastSeq + 1)
                    _sharedLostThisSecond += p.seq - _lastSeq - 1;
                _lastSeq = p.seq;

                // Oyun uzun süre takıldıysa en eskiyi at; bellek büyümesin.
                if (_sharedSamples.Count >= MaxPendingSamples)
                    _sharedSamples.RemoveAt(0);
                _sharedSamples.Add(sample);
                _sharedFromLocalhost = IPAddress.IsLoopback(sender.Address);
                _phone = sender;
                _sharedCountThisSecond++;
            }
        }

        private void SendAck(IPEndPoint to) => Send("{\"type\":\"ack\"}", to);

        /// <summary>
        /// Bağlı gerçek telefona mesaj yollar (titreşim gibi). Cevap ya da tekrar yok: kaybolursa kaybolur.
        /// Telefon mesajı kabul etsin diye hello'yu dinleyen soketten, yani 9000'den çıkar.
        /// </summary>
        public void SendToPhone(string json)
        {
            if (!HasRealPhone) return;
            IPEndPoint to;
            lock (_lock) to = _phone;
            if (to != null) Send(json, to);
        }

        private void Send(string json, IPEndPoint to)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                _client?.Send(bytes, bytes.Length, to);
            }
            catch (Exception) { /* telefon gitmiş olabilir */ }
        }

        // ================= ANA THREAD =================
        private void Update()
        {
            lock (_lock)
            {
                _newSamples.Clear();
                (_newSamples, _sharedSamples) = (_sharedSamples, _newSamples);
                if (_newSamples.Count > 0)
                {
                    LatestSample = _newSamples[_newSamples.Count - 1];
                    LastSampleFromLocalhost = _sharedFromLocalhost;
                    HasSample = true;
                }
                if (_sharedDeviceName != null)
                {
                    DeviceName = _sharedDeviceName;
                    _sharedDeviceName = null;
                }

                // Saniyede bir istatistikleri güncelle.
                var now = NowMs;
                if (now - _statsWindowStartMs >= 1000)
                {
                    PacketsPerSecond = _sharedCountThisSecond;
                    var expected = _sharedCountThisSecond + _sharedLostThisSecond;
                    LossPercent = expected > 0 ? 100f * _sharedLostThisSecond / expected : 0f;
                    _sharedCountThisSecond = 0;
                    _sharedLostThisSecond = 0;
                    _statsWindowStartMs = now;
                }
            }

            IsConnected = LastPacketAgeMs < timeoutMs;

            while (_commands.TryDequeue(out var cmd))
            {
                if (cmd == PhonePacket.TypeRecenter)
                    RecenterRequested?.Invoke();
            }
        }

        /// <summary>Yeni bir telefon bağlanınca (ya da telefon uygulaması yeniden başlayınca) seq sıfırdan başlar.</summary>
        public void ResetSequence()
        {
            lock (_lock) _lastSeq = -1;
        }
    }
}
