using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Kılıcı vuruşun geldiği tarafa tutarak yapılan blok. Yönler ekran düzleminde: x sağ, y yukarı;
    /// side derece olarak 0 sağ, 90 üst, 180 sol.
    /// </summary>
    public sealed class BlockJudge
    {
        /// <summary>Kılıç o tarafta en az bu kadar durmalı; içinden geçen savuruş blok sayılmaz.</summary>
        public const float HoldSeconds = 0.10f;
        private const float MaxErrorDeg = 50f;
        private const float SideReach = 0.35f;
        // Telefon rahat tutulunca zaten biraz yukarı bakar; üst blok bilerek kaldırmayı istesin.
        private const float TopReach = 0.60f;
        private const float HandWeight = 1.5f;

        private float _held;

        public bool IsBlocking => _held >= HoldSeconds;

        public void Reset() => _held = 0f;

        public void Step(float side, Vector2 blade, Vector2 handOffset, float dt) =>
            _held = Covers(side, blade, handOffset) ? _held + dt : 0f;

        /// <param name="blade">Kılıcın baktığı birim yönün ekran düzlemindeki kısmı; düşmana dümdüz bakarken sıfır.</param>
        /// <param name="handOffset">Elin duruş yerinden kayması, metre.</param>
        public static bool Covers(float side, Vector2 blade, Vector2 handOffset)
        {
            var reach = blade + handOffset * HandWeight;
            var needed = Mathf.Lerp(SideReach, TopReach, Mathf.Clamp01(Mathf.Sin(side * Mathf.Deg2Rad)));
            if (reach.magnitude < needed) return false;
            var angle = Mathf.Atan2(reach.y, reach.x) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(angle, side)) <= MaxErrorDeg;
        }
    }

    /// <summary>
    /// Gelen vuruşun tarafına savurarak yapılan savuşturma. Erken ya da ters savuruş hakkı yakar ve kısa süre
    /// kilitler: durmadan sallayan kimse şansa savuşturamaz.
    /// </summary>
    public sealed class ParryJudge
    {
        /// <summary>Hazırlığın bu kadarı geçmeden başlayan savuruş erkendir.</summary>
        public const float WindowStart = 0.35f;
        /// <summary>Bundan sonra başlayan savuruş kusursuzdur.</summary>
        public const float PerfectStart = 0.68f;
        public const float LockoutSeconds = 0.30f;
        private const float MaxErrorDeg = 45f;

        private long _judgedId = long.MinValue;
        private long _spentId = long.MinValue;
        private float _startProgress;
        private float _lockedUntil = float.NegativeInfinity;

        /// <summary>
        /// Bir savuruşun olayını değerlendirir; aynı savuruş için birçok kez çağrılır.
        /// clear: yön ve hız güvenilir. ended: savuruş bitti.
        /// </summary>
        public StrikeResponse Judge(long swingId, float swingAngle, bool clear, bool ended, float side, float progress, float now)
        {
            if (swingId == _spentId) return StrikeResponse.None;
            if (swingId != _judgedId)
            {
                _judgedId = swingId;
                _startProgress = progress;
                if (progress < WindowStart || now < _lockedUntil)
                {
                    Spend(swingId, now);
                    return StrikeResponse.None;
                }
            }

            if (clear && Mathf.Abs(Mathf.DeltaAngle(swingAngle, side)) <= MaxErrorDeg)
            {
                _spentId = swingId;
                return _startProgress >= PerfectStart ? StrikeResponse.PerfectParry : StrikeResponse.Parry;
            }
            if (ended) Spend(swingId, now);
            return StrikeResponse.None;
        }

        private void Spend(long swingId, float now)
        {
            _spentId = swingId;
            _lockedUntil = now + LockoutSeconds;
        }
    }
}
