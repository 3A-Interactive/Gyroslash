namespace Gyroslash.UiLogic
{
    /// <summary>
    /// "Üstünde tut, seçilsin": aynı hedefte yeterince durunca bir kez tetiklenir.
    /// Aynı hedefi tekrar seçmek için önce ondan çıkmak gerekir, yoksa "Emin misin?" onayları kendiliğinden geçerdi.
    /// </summary>
    public sealed class DwellTimer
    {
        private readonly float _holdSeconds;
        private int _target;
        private float _held;
        private bool _fired;

        public DwellTimer(float holdSeconds) => _holdSeconds = holdSeconds;

        /// <summary>Halkanın doluluğu, 0-1. Seçimden sonra 0.</summary>
        public float Progress => _target == 0 || _fired ? 0f : UnityEngine.Mathf.Clamp01(_held / _holdSeconds);

        /// <param name="target">Hedefin kimliği; 0 = boşluk.</param>
        /// <returns>Bu adımda seçildiyse true.</returns>
        public bool Step(int target, float dt)
        {
            if (target != _target)
            {
                _target = target;
                _held = 0f;
                _fired = false;
                return false;
            }
            if (_target == 0 || _fired) return false;
            _held += dt;
            if (_held < _holdSeconds) return false;
            _fired = true;
            return true;
        }

        public void Reset()
        {
            _target = 0;
            _held = 0f;
            _fired = false;
        }
    }
}
