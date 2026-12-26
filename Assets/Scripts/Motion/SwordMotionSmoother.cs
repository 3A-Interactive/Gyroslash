using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Telefon örnekleri arasında kılıcı akıtır. Testleri Assets/Tests/Editor/SwordMotionSmootherTests.cs içinde.
    ///
    /// Örnekler saniyede ~100 gelir ama eşit aralıkla değil: Wi-Fi bazen 50 ms durup hepsini birden verir. Son örneği
    /// olduğu gibi çizince kılıç o sırada donar, sonra sıçrar. Burada örneğin yaşı kadar jiroskop hızıyla ileri
    /// gidilir; yeni örnek tahmini yanlış çıkarırsa fark birkaç karede eritilir.
    ///
    /// Bu bir yumuşatma filtresi değildir: eski örneklerin ortalamasını almaz, o yüzden kılıcı elin gerisinde bırakmaz.
    /// Süreler gerçek saniye; ağır çekim ve vuruş duraklaması karışmaz.
    /// </summary>
    public sealed class SwordMotionSmoother
    {
        /// <summary>Tahmin en fazla bu kadar ileri gider; daha uzun sessizlikte kılıç durur.</summary>
        private const float MaxLeadSeconds = 0.08f;

        /// <summary>El sonsuza dek aynı hızla dönmez: tahmin edilen hız bu sürede söner.</summary>
        private const float LeadDecaySeconds = 0.08f;

        /// <summary>Tahmin hatasının erime süresi.</summary>
        private const float CorrectionSeconds = 0.01f;

        /// <summary>Telefonla PC saatinin farkı en hızlı gelen paketten bulunur; saatler kayarsa diye yavaşça gevşer (saniyede saniye).</summary>
        private const double ClockCreep = 0.001;
        private const double ClockResetSeconds = 1.0;

        public bool HasSample { get; private set; }

        /// <summary>Telefonun şu anki tahmini yönelimi (kalibrasyonsuz).</summary>
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        /// <summary>Elin şu anki tahmini kayması.</summary>
        public Vector3 Hand { get; private set; }

        private double _clockOffset;
        private double _clockAt;
        private long _phoneMs;
        private Quaternion _rotation = Quaternion.identity;
        private Vector3 _angularVelocity;
        private Vector3 _hand;
        private Vector3 _handVelocity;
        private Quaternion _rotationError = Quaternion.identity;
        private Vector3 _handError;
        private double _shownAt;

        /// <summary>
        /// Gelen HER örnek için, sırayla çağrılır. Saat farkı en az bekleyen paketten bulunduğu için hiçbiri atlanmaz.
        /// </summary>
        /// <param name="now">PC saati, saniye.</param>
        /// <param name="phoneMs">Ölçümün telefondaki zamanı.</param>
        public void ObserveClock(double now, long phoneMs)
        {
            var offset = now - phoneMs / 1000.0;
            var expected = _clockOffset + (now - _clockAt) * ClockCreep;
            // Başka telefon ya da yeniden başlayan uygulama: eski fark anlamsız.
            var changed = !HasSample || phoneMs < _phoneMs || System.Math.Abs(offset - expected) > ClockResetSeconds;
            _clockOffset = changed ? offset : System.Math.Min(expected, offset);
            _clockAt = now;
        }

        /// <summary>Karenin en yeni örneği. Önce ObserveClock çağrılmış olmalı.</summary>
        /// <param name="angularVelocity">Telefon-yerel açısal hız, rad/s.</param>
        public void SetSample(double now, long phoneMs, Quaternion rotation, Vector3 angularVelocity, Vector3 hand, Vector3 handVelocity)
        {
            var first = !HasSample;
            if (!first) Advance(now);   // bu örnek gelmeseydi ne gösterecektik?

            _phoneMs = phoneMs;
            _rotation = rotation;
            _angularVelocity = angularVelocity;
            _hand = hand;
            _handVelocity = handVelocity;
            HasSample = true;

            Predict(now, out var predicted, out var predictedHand);
            _rotationError = first ? Quaternion.identity : Rotation * Quaternion.Inverse(predicted);
            _handError = first ? Vector3.zero : Hand - predictedHand;
            Rotation = _rotationError * predicted;
            Hand = predictedHand + _handError;
            _shownAt = now;
        }

        /// <summary>Her karede bir kez: Rotation ve Hand'i şu ana getirir.</summary>
        public void Advance(double now)
        {
            if (!HasSample) return;
            var keep = Mathf.Exp(-(float)System.Math.Max(0.0, now - _shownAt) / CorrectionSeconds);
            _rotationError = Quaternion.Slerp(Quaternion.identity, _rotationError, keep);
            _handError *= keep;
            _shownAt = now;

            Predict(now, out var rotation, out var hand);
            Rotation = _rotationError * rotation;
            Hand = hand + _handError;
        }

        /// <summary>Kabzayı hemen merkeze al (yeniden ortalama, kopma).</summary>
        public void ResetHand()
        {
            _hand = _handVelocity = _handError = Hand = Vector3.zero;
        }

        private void Predict(double now, out Quaternion rotation, out Vector3 hand)
        {
            var age = Mathf.Clamp((float)(now - _phoneMs / 1000.0 - _clockOffset), 0f, MaxLeadSeconds);
            var lead = LeadDecaySeconds * (1f - Mathf.Exp(-age / LeadDecaySeconds));
            rotation = _rotation * Quaternion.AngleAxis(_angularVelocity.magnitude * lead * Mathf.Rad2Deg, _angularVelocity.normalized);
            hand = _hand + _handVelocity * lead;
        }
    }
}
