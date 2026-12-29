using System;

namespace EnemyDefense.Combatants
{
    /// <summary>Planlanmış saldırı. Yönler, çağıranın yön tablosundaki sıra numaralarıdır.</summary>
    public readonly struct CounterMove
    {
        public CounterMove(int direction, int combo = 1, bool heavy = false)
        {
            Heavy = heavy;
            Direction = direction;
            Combo = combo;
        }

        public int Direction { get; }
        /// <summary>Art arda kaç vuruş gelecek; ilki dahil.</summary>
        public int Combo { get; }
        /// <summary>Yavaş ama ağır vuruş.</summary>
        public bool Heavy { get; }
    }

    /// <summary>
    /// Karşı saldırının yönünü ve biçimini seçer. Oyuncunun kaçırdığı yönleri öğrenip daha sık dener,
    /// ama aynı yönü üst üste seçmez ve öğrenmenin ağırlığı sınırlıdır: tahmin edilebilir hale gelmez.
    /// </summary>
    public sealed class CounterPlanner
    {
        public const float MaxWeight = 3f;
        private const float Learn = 0.8f;
        private const float Forget = 0.6f;

        private readonly float[] _weights;
        private readonly Func<float> _random01;
        private readonly Func<int, int, bool> _follows;
        private int _last = -1;

        /// <param name="random01">[0, 1) aralığında sayı üretir; testte sabitlenir.</param>
        /// <param name="follows">Zincirde (önceki, sonraki) yön art arda gelebilir mi? Boşsa farklı her yön gelir.</param>
        public CounterPlanner(int directionCount, Func<float> random01, Func<int, int, bool> follows = null)
        {
            _follows = follows;
            if (directionCount < 3) throw new ArgumentOutOfRangeException(nameof(directionCount), directionCount, "En az 3 yön gerekir.");
            _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
            _weights = new float[directionCount];
            Reset();
        }

        public void Reset()
        {
            for (var i = 0; i < _weights.Length; i++) _weights[i] = 1f;
            _last = -1;
        }

        public float WeightOf(int direction) => _weights[direction];

        public CounterMove Plan(EnemyProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            _last = Pick(false);
            var combo = profile.MinCombo + (int)(_random01() * (profile.MaxCombo - profile.MinCombo + 1));
            var heavy = profile.HeavyChance >= 1f || combo == 1 && _random01() < profile.HeavyChance;
            return new CounterMove(_last, combo, heavy);
        }

        /// <summary>Zincirin sıradaki vuruşunun yönü.</summary>
        public int NextInCombo() => _last = Pick(true);

        /// <param name="handled">Oyuncu vuruşu karşıladı mı?</param>
        public void Record(int direction, bool handled)
        {
            var w = _weights[direction];
            _weights[direction] = handled ? Math.Max(1f, w * Forget) : Math.Min(MaxWeight, w + Learn);
        }

        private bool Allowed(int direction, bool inCombo) =>
            direction != _last && (!inCombo || _last < 0 || _follows == null || _follows(_last, direction));

        private int Pick(bool inCombo)
        {
            var total = 0f;
            for (var i = 0; i < _weights.Length; i++)
                if (Allowed(i, inCombo)) total += _weights[i];

            var roll = _random01() * total;
            var pick = -1;
            for (var i = 0; i < _weights.Length; i++)
            {
                if (!Allowed(i, inCombo)) continue;
                pick = i;
                roll -= _weights[i];
                if (roll < 0f) break;
            }
            return pick;
        }
    }
}
