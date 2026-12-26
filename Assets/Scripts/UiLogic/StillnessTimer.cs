using UnityEngine;

namespace Gyroslash.UiLogic
{
    /// <summary>
    /// Telefon yeterince süre kıpırdamadan durdu mu? Küçük bir titreme ilerlemeyi sıfırlamaz, yalnızca geri sarar.
    /// </summary>
    public sealed class StillnessTimer
    {
        private readonly float _holdSeconds;
        private readonly float _maxSpeed;
        private float _held;

        /// <param name="maxSpeed">Bunun altındaki açısal hız "duruyor" sayılır, rad/s.</param>
        public StillnessTimer(float holdSeconds, float maxSpeed)
        {
            _holdSeconds = holdSeconds;
            _maxSpeed = maxSpeed;
        }

        public float Progress => Mathf.Clamp01(_held / _holdSeconds);

        /// <returns>Yeterince durduysa true.</returns>
        public bool Step(float angularSpeed, bool aimed, float dt)
        {
            if (aimed && angularSpeed <= _maxSpeed) _held += dt;
            else _held = Mathf.Max(0f, _held - 3f * dt);
            return _held >= _holdSeconds;
        }

        public void Reset() => _held = 0f;
    }
}
