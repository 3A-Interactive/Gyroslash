using UnityEngine;

namespace Gyroslash.UiLogic
{
    public enum ForgeStrike
    {
        None,
        Miss,
        Good,
        Perfect
    }

    /// <summary>
    /// Örste çekiç ritmi: halka daralır, hedef halkayla üst üste gelince vurulur. Her vuruşta halka biraz hızlanır.
    /// Kaçırmanın cezası yok, iyi vuruşlar ödenen paranın bir kısmını geri getirir.
    /// </summary>
    public sealed class ForgeRhythm
    {
        public const int Strikes = 5;
        public const int PerfectPercent = 4;
        public const int GoodPercent = 2;
        private const float PauseSeconds = 0.45f;
        // Telefonun gecikmesi yüzünden vuruş hep biraz geç gelir, pencere geçe doğru daha geniş.
        private const float PerfectEarly = 0.09f;
        private const float PerfectLate = 0.12f;
        private const float GoodEarly = 0.20f;
        private const float GoodLate = 0.26f;

        private float _time = -0.9f;

        public int Done { get; private set; }
        public int RefundPercent { get; private set; }
        public ForgeStrike Last { get; private set; }
        public bool Finished => Done >= Strikes;
        /// <summary>Halkanın hedefe varma süresi.</summary>
        public float Approach => 1.25f - 0.12f * Done;
        /// <summary>0: halka en geniş, 1: tam hedefte, üstü: geçti. Eksi: bekleme.</summary>
        public float Progress => _time / Approach;

        /// <returns>Halka vurulmadan geçtiyse Miss, yoksa None.</returns>
        public ForgeStrike Tick(float dt)
        {
            if (Finished) return ForgeStrike.None;
            _time += dt;
            return _time > Approach + GoodLate ? Finish(ForgeStrike.Miss) : ForgeStrike.None;
        }

        /// <summary>Çekiç indi. Halka henüz uzaktayken gelen hareket (kolu kaldırma) sayılmaz.</summary>
        public ForgeStrike Strike()
        {
            var offset = _time - Approach;
            if (Finished || offset < -Approach * 0.5f) return ForgeStrike.None;
            if (offset >= -PerfectEarly && offset <= PerfectLate) return Finish(ForgeStrike.Perfect);
            return Finish(offset >= -GoodEarly && offset <= GoodLate ? ForgeStrike.Good : ForgeStrike.Miss);
        }

        private ForgeStrike Finish(ForgeStrike result)
        {
            Done++;
            Last = result;
            RefundPercent += result == ForgeStrike.Perfect ? PerfectPercent : result == ForgeStrike.Good ? GoodPercent : 0;
            _time = -PauseSeconds;
            return result;
        }
    }
}
