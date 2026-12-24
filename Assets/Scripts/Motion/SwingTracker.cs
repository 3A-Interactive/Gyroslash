using System;
using UnityEngine;

namespace Gyroslash.Motion
{
    public enum SwingPhase { Started, Active, Ended, Cancelled }

    /// <summary>SwingTracker'ın eşikleri; değerler AttackDetectorConfig'ten gelir.</summary>
    public struct SwingSettings
    {
        public float startSpeed;
        public float endSpeed;
        public int minDurationMs;
        public int cooldownMs;
        public int activeIntervalMs;
        public int maxDurationMs;
    }

    /// <summary>
    /// Kılıcın dönüşünden savuruşları ve yönlerini çıkarır. Sahneye bağlı değildir, testleri
    /// Assets/Tests/Editor/SwingTrackerTests.cs içinde.
    ///
    /// Uç hızı = ω × d, ekran düzlemine izdüşürülür. Dikkat edilen iki durum:
    ///   - Bıçak oyuncunun ARKASINI gösterirken ucun ekrandaki hareketi savuruşun tersinedir (sağ omzun
    ///     arkasından sola savururken uç önce sağa gider). Bu yüzden yön sadece bıçak öne bakarken ölçülür.
    ///   - Oyuncu kılıcı hızla geri çekip vurursa bunlar iki ayrı savuruştur. Hareket yön değiştirince eski
    ///     savuruş kapanır, yenisi cooldown beklemeden başlar; yoksa vuruş geri çekmenin yönüyle anılır.
    /// </summary>
    public sealed class SwingTracker
    {
        /// <summary>Hız bileşenlerinin en az bu kadarı ekran düzleminde değilse savuruş başlamaz (ileri dürtme gibi).</summary>
        private const float MinPlanarShare = 0.5f;

        /// <summary>İki yön arasının kosinüsü bunun altındaysa hareket geri dönmüş sayılır (120°).</summary>
        private const float ReversalCosine = -0.5f;

        public event Action<SwingPhase> Emitted;

        public SwingSettings Settings;

        public bool IsSwinging { get; private set; }

        /// <summary>Sürmekte olan ya da en son savuruşun numarası; 1'den başlar.</summary>
        public long SwingId { get; private set; }
        public long StartedAtMs { get; private set; }
        public float PeakSpeed { get; private set; }

        /// <summary>Savuruş boyunca ortalama yön: 0° = sağa, saat yönü tersine artar.</summary>
        public float SwingAngle => NormalizeAngle(Mathf.Atan2(_sumPlanar.y, _sumPlanar.x) * Mathf.Rad2Deg);

        /// <summary>Hareketin ne kadarı ekran düzleminde ve tutarlı yönde (0-1).</summary>
        public float Confidence => _sumSpeed > 1e-5f ? Mathf.Clamp01(_sumPlanar.magnitude / _sumSpeed) : 0f;

        private Vector2 _sumPlanar;
        private float _sumSpeed;
        private long _lastActiveAtMs;
        private long _cooldownUntilMs;

        /// <param name="tip">Bıçak ucunun hızı (ω × d), dünya koordinatlarında.</param>
        /// <param name="blade">Bıçağın baktığı yön.</param>
        /// <param name="view">Bakışın dönüşü: ekranın sağı, yukarısı ve ilerisi.</param>
        public void Step(long nowMs, Vector3 tip, Vector3 blade, Quaternion view)
        {
            var local = Quaternion.Inverse(view) * tip;
            var planar = new Vector2(local.x, local.y);
            var speed = tip.magnitude;
            var inFront = Vector3.Dot(blade, view * Vector3.forward) > 0f;

            // Yönü güvenilir ve yeni bir savuruş başlatacak kadar hızlı mı?
            var strong = inFront && planar.magnitude >= Mathf.Max(Settings.startSpeed, speed * MinPlanarShare);
            var reversed = strong && _sumPlanar != Vector2.zero &&
                           Vector2.Dot(planar.normalized, _sumPlanar.normalized) < ReversalCosine;

            if (!IsSwinging)
            {
                if (strong && (nowMs >= _cooldownUntilMs || reversed))
                    Begin(nowMs, planar, speed);
                return;
            }

            if (reversed)
            {
                Finish(nowMs);
                Begin(nowMs, planar, speed);
                return;
            }

            if (inFront)
            {
                _sumPlanar += planar;
                _sumSpeed += speed;
            }
            PeakSpeed = Mathf.Max(PeakSpeed, speed);

            if (speed < Settings.endSpeed || nowMs - StartedAtMs >= Settings.maxDurationMs)
            {
                Finish(nowMs);
            }
            else if (nowMs - _lastActiveAtMs >= Settings.activeIntervalMs)
            {
                _lastActiveAtMs = nowMs;
                Emitted?.Invoke(SwingPhase.Active);
            }
        }

        /// <summary>Yarım kalan savuruşu iptal eder (telefon koptu, girdi kapandı).</summary>
        public void Cancel(long nowMs)
        {
            if (IsSwinging)
                Finish(nowMs, SwingPhase.Cancelled);
        }

        private void Begin(long nowMs, Vector2 planar, float speed)
        {
            IsSwinging = true;
            SwingId++;
            StartedAtMs = nowMs;
            _lastActiveAtMs = nowMs;
            PeakSpeed = speed;
            _sumPlanar = planar;
            _sumSpeed = speed;
            Emitted?.Invoke(SwingPhase.Started);
        }

        private void Finish(long nowMs) =>
            Finish(nowMs, nowMs - StartedAtMs < Settings.minDurationMs ? SwingPhase.Cancelled : SwingPhase.Ended);

        private void Finish(long nowMs, SwingPhase phase)
        {
            Emitted?.Invoke(phase);
            IsSwinging = false;
            _cooldownUntilMs = nowMs + Settings.cooldownMs;
        }

        /// <summary>Açıyı [0, 360) aralığına çeker. AttackEvent 360'ı kabul etmez.</summary>
        public static float NormalizeAngle(float degrees)
        {
            var a = Mathf.Repeat(degrees, 360f);
            return a >= 360f || float.IsNaN(a) ? 0f : a;
        }
    }
}
