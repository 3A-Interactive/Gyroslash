namespace Gyroslash.Round
{
    /// <summary>
    /// Düşman art arda gelen savuruşlara uyanır: açık vermediği halde vurulursa bir sonraki için kalkanını hazır tutar.
    /// Oyuncu durup beklerse ya da düşman açık verirse (bloklanan ya da boşa giden vuruş, sersemleme) gevşer. Durmadan sallamak böylece
    /// kazandırmaz; hasar, savunup açığı kollayınca gelir.
    /// </summary>
    public sealed class SwingPressure
    {
        public const int HitsToAlert = 1;
        public const float CalmSeconds = 1.3f;

        private int _hits;
        private float _lastSwing = float.NegativeInfinity;

        public bool IsAlert => _hits >= HitsToAlert;

        public void OnSwing(float now) => _lastSwing = now;

        /// <summary>Düşman açık değilken inen isabet.</summary>
        public void OnHit() => _hits++;

        /// <summary>Düşman açık verdi ya da yeni düşman geldi.</summary>
        public void Reset() => _hits = 0;

        public void Step(float now)
        {
            if (now - _lastSwing >= CalmSeconds) _hits = 0;
        }
    }
}
