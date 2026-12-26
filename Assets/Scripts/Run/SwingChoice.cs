using UnityEngine;

namespace Gyroslash.Round
{
    public enum SwingDirection
    {
        None,
        Left,
        Up,
        Right
    }

    /// <summary>
    /// Raunt arasında klavyeye dönmeden, telefonla savurarak seçim. Savurma seçeneği işaretler; kılıç bir süre
    /// sakin kalınca seçim onaylanır. Yeni savurma işareti değiştirir. Son vuruşun devamı sayılmasın diye
    /// başta kılıcın durulması beklenir.
    /// </summary>
    public sealed class SwingChoice
    {
        private const float SwingSpeed = 6.5f;
        private const float CalmSpeed = 2.5f;
        private const float CalmBeforeSwing = 0.2f;
        private const float Dominance = 1.3f;

        private readonly float _armDelay;
        private readonly float _confirmSeconds;
        private float _age;
        private float _calm;

        public SwingChoice(float armDelay = 1f, float confirmSeconds = 1.2f)
        {
            _armDelay = armDelay;
            _confirmSeconds = confirmSeconds;
        }

        public SwingDirection Highlighted { get; private set; }
        /// <summary>Onaya ne kadar kaldı, 0-1.</summary>
        public float ConfirmProgress => Highlighted == SwingDirection.None ? 0f : Mathf.Clamp01(_calm / _confirmSeconds);

        /// <summary>planar: kılıç ucunun ekrandaki hızı (x sağ, y yukarı), rad/s. Seçim onaylandıysa true.</summary>
        public bool Step(Vector2 planar, float dt)
        {
            _age += dt;
            var speed = planar.magnitude;

            if (speed >= SwingSpeed)
            {
                if (_age >= _armDelay && _calm >= CalmBeforeSwing)
                {
                    var direction = Classify(planar);
                    if (direction != SwingDirection.None) Highlighted = direction;
                }
                _calm = 0f;
                return false;
            }

            if (speed <= CalmSpeed) _calm += dt;
            return Highlighted != SwingDirection.None && _calm >= _confirmSeconds;
        }

        private static SwingDirection Classify(Vector2 planar)
        {
            var x = Mathf.Abs(planar.x);
            if (x >= Mathf.Abs(planar.y) * Dominance)
                return planar.x < 0f ? SwingDirection.Left : SwingDirection.Right;
            return planar.y >= x * Dominance ? SwingDirection.Up : SwingDirection.None;
        }
    }
}
