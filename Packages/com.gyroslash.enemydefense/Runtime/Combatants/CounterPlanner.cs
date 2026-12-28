using System;

namespace EnemyDefense.Combatants
{
    /// <summary>Planlanmış tek karşı saldırı. Yönler, çağıranın yön tablosundaki sıra numaralarıdır.</summary>
    public readonly struct CounterMove
    {
        public CounterMove(int direction, int feintDirection, bool chained, bool heavy = false)
        {
            Heavy = heavy;
            Direction = direction;
            FeintDirection = feintDirection;
            Chained = chained;
        }

        /// <summary>Gerçek vuruşun yönü.</summary>
        public int Direction { get; }
        /// <summary>Önce gösterilen sahte yön; aldatma yoksa -1.</summary>
        public int FeintDirection { get; }
        public bool IsFeint => FeintDirection >= 0;
        /// <summary>Sonucu ne olursa olsun ardından ikinci vuruş gelir.</summary>
        public bool Chained { get; }
        /// <summary>Yavaş ama ağır vuruş.</summary>
        public bool Heavy { get; }
    }

    /// <summary>
    /// Karşı saldırının yönünü ve biçimini seçer. Oyuncunun savuşturamadığı yönleri öğrenip daha sık dener,
    /// ama aynı yönü üst üste seçmez ve öğrenmenin ağırlığı sınırlıdır: tahmin edilebilir hale gelmez.
    /// </summary>
    public sealed class CounterPlanner
    {
        public const float MaxWeight = 3f;
        private const float Learn = 0.8f;
        private const float Forget = 0.6f;

        private readonly float[] _weights;
        private readonly Func<float> _random01;
        private int _last = -1;

        /// <param name="random01">[0, 1) aralığında sayı üretir; testte sabitlenir.</param>
        public CounterPlanner(int directionCount, Func<float> random01)
        {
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
            var direction = Pick(_last, -1);
            var feint = _random01() < profile.FeintChance ? Pick(_last, direction) : -1;
            // Aynı vuruşta hem aldatma hem zincir okunmaz oluyor; biri yeter.
            var chained = feint < 0 && _random01() < profile.ChainChance;
            var heavy = !chained && _random01() < profile.HeavyChance;
            _last = direction;
            return new CounterMove(direction, feint, chained, heavy);
        }

        /// <summary>Zincirin son halkası: düz, tek vuruş.</summary>
        public CounterMove PlanFollowUp()
        {
            _last = Pick(_last, -1);
            return new CounterMove(_last, -1, false);
        }

        public void Record(int direction, bool parried)
        {
            var w = _weights[direction];
            _weights[direction] = parried ? Math.Max(1f, w * Forget) : Math.Min(MaxWeight, w + Learn);
        }

        private int Pick(int excludeA, int excludeB)
        {
            var total = 0f;
            for (var i = 0; i < _weights.Length; i++)
                if (i != excludeA && i != excludeB) total += _weights[i];

            var roll = _random01() * total;
            var pick = -1;
            for (var i = 0; i < _weights.Length; i++)
            {
                if (i == excludeA || i == excludeB) continue;
                pick = i;
                roll -= _weights[i];
                if (roll < 0f) break;
            }
            return pick;
        }
    }
}
