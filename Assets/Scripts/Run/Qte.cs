using System;

namespace Gyroslash.Round
{
    /// <summary>
    /// Ekrana çıkan "şu yöne kes" komutlarının yönleri. Açılar savuruşla aynı: 0 sağa, 90 yukarı, 180 sola.
    /// </summary>
    public static class QteDirections
    {
        // Art arda gelen iki yön arasında kol geri dönebilsin; SwingTracker da ancak bu kadar dönüşü yeni savuruş sayar.
        private const float MinTurnDeg = 120f;

        private static readonly float[] Angles = { 0f, 180f, 45f, 135f, 225f, 315f, 270f };
        private static readonly string[] Labels =
        {
            "Sağa Kes!", "Sola Kes!", "Sağ Üste Kes!", "Sol Üste Kes!", "Sol Alta Kes!", "Sağ Alta Kes!", "Aşağı Kes!"
        };

        public static int Count => Angles.Length;
        public static float AngleOf(int direction) => Angles[direction];
        public static string LabelOf(int direction) => Labels[direction];

        /// <summary>last yönünden sonra next rahatça savrulabilir mi?</summary>
        public static bool Follows(int last, int next) => last < 0 || Distance(Angles[last], Angles[next]) >= MinTurnDeg;

        /// <param name="random01">[0, 1) aralığında sayı üretir.</param>
        public static int Next(int last, Func<float> random01)
        {
            var options = 0;
            for (var i = 0; i < Count; i++)
                if (Follows(last, i)) options++;
            var pick = (int)(random01() * options);
            for (var i = 0; i < Count; i++)
                if (Follows(last, i) && pick-- == 0) return i;
            return 0;
        }

        public static float Distance(float a, float b)
        {
            var d = Math.Abs(a - b) % 360f;
            return d > 180f ? 360f - d : d;
        }
    }

    public enum QteVerdict
    {
        /// <summary>Daha belli değil ya da bu savuruş oku ilgilendirmiyor.</summary>
        None,
        Cut,
        /// <summary>Ok açıkken başka yöne savurdu: ok yanar.</summary>
        Wrong
    }

    /// <summary>
    /// Savuruş, o an ekranda duran oku tutturdu mu? Yalnızca ekrandaki yön sayılır ve tek hak vardır: başka yöne tam bir
    /// savuruş oku yakar, yoksa rastgele sallayan er geç tutturur. Kol geri çekilip hız alabilsin diye okun aşağı yukarı
    /// tersine tek bir savuruş affedilir. Ok çıkmadan başlamış ve bir oku zaten tutturmuş savuruş sayılmaz.
    /// </summary>
    public sealed class QteJudge
    {
        public const float MaxErrorDeg = 36f;
        public const float MinSpeed = 0.42f;
        /// <summary>Kimse oku bundan çabuk görüp savuramaz: daha erken başlayan savuruş önceki hareketin devamıdır, oku yakmaz.</summary>
        public const float ReactionSeconds = 0.25f;
        /// <summary>Okla arasındaki açı bundan büyükse kol geriliyor demektir.</summary>
        public const float WindUpDeg = 135f;
        private const float MinConfidence = 0.70f;
        // Savuruşun ilk karesinin yönü gürültülüdür.
        private const float MinFirstConfidence = 0.78f;

        private long _swingId = long.MinValue;
        private long _spentId = long.MinValue;
        private float _startedAt;
        private float _openedAt;
        private float _lastAngle;
        private float _lastSpeed;
        private bool _pending;     // sonucu daha belli olmayan savuruş
        private bool _windUpUsed;

        public bool IsOpen { get; private set; }
        public float Angle { get; private set; }

        public void Open(float angle, float now)
        {
            Angle = angle;
            _openedAt = now;
            _pending = false;
            _windUpUsed = false;
            IsOpen = true;
        }

        public void Close() => IsOpen = false;

        /// <summary>
        /// Savuruşun her olayında çağrılır, ok kapalıyken de: ne zaman başladığı bilinsin. Cut ve Wrong oku kapatır.
        /// </summary>
        /// <param name="speed">Savuruşun o ana kadarki en yüksek hızı, 0-1.</param>
        /// <param name="ended">Savuruş bitti mi? Yön ancak o zaman kesin yanlıştır.</param>
        public QteVerdict OnSwing(long swingId, float swingAngle, float speed, float confidence, float now, bool ended = false)
        {
            var first = swingId != _swingId;
            if (first)
            {
                // Bitişi duyulmadan yenisi başladı.
                if (IsOpen && _pending && IsWrong()) return Burn();
                _swingId = swingId;
                _startedAt = now;
            }
            _pending = false;
            if (!IsOpen || swingId == _spentId || _startedAt < _openedAt) return QteVerdict.None;

            if (speed >= MinSpeed && confidence >= (first ? MinFirstConfidence : MinConfidence) &&
                QteDirections.Distance(swingAngle, Angle) <= MaxErrorDeg)
            {
                _spentId = swingId;
                IsOpen = false;
                return QteVerdict.Cut;
            }

            _lastAngle = swingAngle;
            _lastSpeed = speed;
            _pending = !ended;
            return ended && IsWrong() ? Burn() : QteVerdict.None;
        }

        /// <summary>Savuruş yarım kaldı (el titremesi, kopan telefon): sayılmaz.</summary>
        public void OnCancelled(long swingId)
        {
            if (swingId == _swingId) _pending = false;
        }

        private bool IsWrong()
        {
            if (_lastSpeed < MinSpeed || _startedAt < _openedAt + ReactionSeconds) return false;
            if (_windUpUsed || QteDirections.Distance(_lastAngle, Angle) < WindUpDeg) return true;
            _windUpUsed = true;
            return false;
        }

        private QteVerdict Burn()
        {
            _pending = false;
            IsOpen = false;
            return QteVerdict.Wrong;
        }
    }

    public enum QteStep
    {
        None,
        Opened,
        Missed,
        Ended
    }

    /// <summary>Ardı ardına gelen oklar: bitiriş ve son şans.</summary>
    public sealed class QteSequence
    {
        private readonly Func<float> _random01;
        private readonly float _firstWindow;
        private readonly float _lastWindow;
        private readonly float _gap;
        private readonly bool _stopOnMiss;
        private float _wait;
        private float _age;
        private bool _ended;

        /// <param name="lead">İlk oktan önceki bekleme, saniye.</param>
        /// <param name="firstWindow">İlk okun süresi; son oka doğru lastWindow'a iner.</param>
        /// <param name="stopOnMiss">Tek ok kaçınca biter.</param>
        public QteSequence(int count, float lead, float firstWindow, float lastWindow, float gap, bool stopOnMiss, Func<float> random01)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "En az bir ok gerekir.");
            _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
            Count = count;
            _wait = lead;
            _firstWindow = firstWindow;
            _lastWindow = lastWindow;
            _gap = gap;
            _stopOnMiss = stopOnMiss;
        }

        public int Count { get; }
        /// <summary>Kaçıncı ok, 0'dan başlar.</summary>
        public int Index { get; private set; }
        public int Hits { get; private set; }
        public int Direction { get; private set; } = -1;
        public bool IsOpen { get; private set; }
        public bool AllHit => Hits == Count;
        public float Window => Count == 1 ? _firstWindow : _firstWindow + (_lastWindow - _firstWindow) * Math.Min(Index, Count - 1) / (Count - 1);
        public float Progress => IsOpen ? Math.Min(1f, _age / Window) : 0f;

        public QteStep Step(float dt)
        {
            if (_ended) return QteStep.None;
            if (IsOpen)
            {
                _age += dt;
                if (_age < Window) return QteStep.None;
                Miss();
                return QteStep.Missed;
            }

            _wait -= dt;
            if (_wait > 0f) return QteStep.None;
            if (Index >= Count)
            {
                _ended = true;
                return QteStep.Ended;
            }
            Direction = QteDirections.Next(Direction, _random01);
            _age = 0f;
            IsOpen = true;
            return QteStep.Opened;
        }

        public void Cut()
        {
            if (!IsOpen) return;
            Hits++;
            CloseCurrent();
        }

        /// <summary>Açık ok kaçtı: süresi doldu ya da yanlış yöne savruldu.</summary>
        public void Miss()
        {
            if (!IsOpen) return;
            CloseCurrent();
            if (_stopOnMiss) Index = Count;
        }

        private void CloseCurrent()
        {
            IsOpen = false;
            Index++;
            _wait = _gap;
        }
    }

    /// <summary>Bitiriş ve son şansın zorluğu. Süreler saniye.</summary>
    public static class QtePlan
    {
        /// <summary>Fareyle bir savuruş bir saniye sürüyor; ok bundan kısa kalırsa tutturulamaz.</summary>
        public const float MinMouseWindow = 1.15f;
        public const int FinisherCuts = 5;
        public const int BossFinisherCuts = 9;
        public const int LastStandCuts = 8;
        /// <summary>Bitiriş ve son şansta ok hiçbir zorlukta bundan kısa kalmaz.</summary>
        public const float MinWindow = 0.56f;
        private const float Gap = 0.18f;

        /// <summary>Düşmanın canı bitince. Ok kaçırmanın cezası yok.</summary>
        /// <param name="timeScale">Ok süresinin çarpanı: zorluk ve kolluk.</param>
        public static QteSequence Finisher(bool boss, float timeScale, bool mouse, Func<float> random01) =>
            Make(boss ? BossFinisherCuts : FinisherCuts, 0.7f, 1.05f, boss ? 0.75f : 0.85f, timeScale, mouse, false, random01);

        /// <summary>Oyuncunun canı bitince: hepsi tutmalı. Aynı dövüşte her seferinde uzar ve hızlanır.</summary>
        /// <param name="earlier">Bu dövüşte daha önce kaç kez ayağa kalktı.</param>
        public static QteSequence LastStand(int earlier, float timeScale, bool mouse, Func<float> random01)
        {
            var harder = 0.05f * Math.Max(0, earlier);
            return Make(LastStandCuts + 2 * Math.Max(0, earlier), 1.3f,
                0.80f - harder, 0.64f - harder, timeScale, mouse, true, random01);
        }

        public static float Fit(float window, bool mouse) => mouse ? Math.Max(MinMouseWindow, window) : window;

        private static float Window(float seconds, float timeScale, bool mouse) => Fit(Math.Max(MinWindow, seconds * timeScale), mouse);

        private static QteSequence Make(int count, float lead, float first, float last, float timeScale, bool mouse, bool stopOnMiss, Func<float> random01) =>
            new QteSequence(count, lead, Window(first, timeScale, mouse), Window(last, timeScale, mouse), Gap, stopOnMiss, random01);
    }
}
