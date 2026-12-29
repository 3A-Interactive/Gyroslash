namespace Gyroslash.Round
{
    /// <summary>
    /// Düşman art arda gelen savuruşlara uyanır. İki kademesi var:
    ///   Alert  → açık vermediği halde vurulmuş; bir sonraki için kalkanını hazır tutar.
    ///   Flurry → oyuncu durmadan sallıyor; savuruşların hepsi garda çarpar, gardı yıpratmaz ve düşman hemen ağır vurur.
    /// Oyuncu durup beklerse ya da düşman açık verirse ikisi de biter. Hasar, savunup açığı kollayınca gelir.
    /// </summary>
    public sealed class SwingPressure
    {
        public const int HitsToAlert = 1;
        public const float CalmSeconds = 1.3f;
        /// <summary>Bu kadar savuruş arka arkaya gelirse rastgele sallıyor sayılır.</summary>
        public const int SwingsToFlurry = 3;
        /// <summary>İki savuruşun başlangıcı arasında bundan az süre varsa arka arkayadır.</summary>
        public const float FlurryGapSeconds = 0.6f;

        private int _hits;
        private int _streak;
        private float _lastStart = float.NegativeInfinity;
        private float _lastSwing = float.NegativeInfinity;

        public bool IsAlert => _hits >= HitsToAlert || IsFlurry;
        public bool IsFlurry => _streak >= SwingsToFlurry;

        public void OnSwingStarted(float now)
        {
            // Sallamaya başlayan, arayı biraz açarak kurtulamaz: tam durması gerekir (Step).
            if (now - _lastStart < FlurryGapSeconds) _streak++;
            else if (!IsFlurry) _streak = 1;
            _lastStart = now;
            _lastSwing = now;
        }

        /// <summary>Savuruş sürüyor.</summary>
        public void OnSwing(float now) => _lastSwing = now;

        /// <summary>Düşman açık değilken inen isabet.</summary>
        public void OnHit() => _hits++;

        /// <summary>Düşman açık verdi ya da yeni düşman geldi.</summary>
        public void Reset()
        {
            _hits = 0;
            _streak = 0;
        }

        public void Step(float now)
        {
            if (now - _lastSwing >= CalmSeconds) Reset();
        }
    }
}
