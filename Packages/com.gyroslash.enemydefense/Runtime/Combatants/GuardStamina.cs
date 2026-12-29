using System;
using EnemyDefense.Domain;

namespace EnemyDefense.Combatants
{
    /// <summary>
    /// Düşmanın gard dayanıklılığı. Her blok gardı yıpratır; gard bitince düşman bir süre açıkta kalır,
    /// sonra gardı tam dolar. Aynı yöne tekrar vurmak yarı yıpratır, yön değiştirmek ödüllenir.
    /// Böylece bloklamak bedava değildir ve düşman hiçbir zaman her şeyi bloklayamaz.
    /// </summary>
    public sealed class GuardStamina
    {
        public const float MinBlockCost = 18f;
        public const float MaxBlockCost = 40f;
        public const float RepeatedSectorFactor = 0.5f;
        public const float VarietyCost = 45f;
        /// <summary>Oku tutturulan saldırı düşmanın gardını da yıpratır.</summary>
        public const float CutCost = 20f;
        /// <summary>Hiç kaçırmadan bitirilen zincirin son oku.</summary>
        public const float ComboCost = 50f;
        public const float RegenPerSecond = 9f;
        public const float RegenDelaySeconds = 2f;

        private AttackDirectionSector? _lastBlocked;
        private float _regenDelay;
        private float _breakSeconds;

        public GuardStamina(float max, float breakSeconds)
        {
            Configure(max, breakSeconds);
        }

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Fraction => Current / Max;
        public float BreakRemaining { get; private set; }
        public bool IsBroken => BreakRemaining > 0f;

        /// <summary>Yeni düşman: gard dolu başlar.</summary>
        public void Configure(float max, float breakSeconds)
        {
            if (!(max > 0f)) throw new ArgumentOutOfRangeException(nameof(max), max, "Pozitif olmalı.");
            if (!(breakSeconds > 0f)) throw new ArgumentOutOfRangeException(nameof(breakSeconds), breakSeconds, "Pozitif olmalı.");
            Max = max;
            _breakSeconds = breakSeconds;
            Refill();
        }

        public void Refill()
        {
            Current = Max;
            BreakRemaining = 0f;
            _regenDelay = 0f;
            _lastBlocked = null;
        }

        /// <summary>Bloklanan darbe. Bu darbe gardı kırdıysa true.</summary>
        public bool Block(AttackDirectionSector? sector, float speed01)
        {
            var speed = Math.Max(0f, Math.Min(1f, speed01));
            var cost = MinBlockCost + (MaxBlockCost - MinBlockCost) * speed;
            if (sector.HasValue && _lastBlocked == sector) cost *= RepeatedSectorFactor;
            _lastBlocked = sector;
            return Drain(cost);
        }

        /// <summary>Gardı doğrudan yıpratır (tutan ok, yön çeşitliliği). Kırdıysa true; zaten kırıksa etkisiz.</summary>
        public bool Drain(float amount)
        {
            if (IsBroken || !(amount > 0f)) return false;
            Current = Math.Max(0f, Current - amount);
            _regenDelay = RegenDelaySeconds;
            if (Current > 0f) return false;
            BreakRemaining = _breakSeconds;
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f)) return;
            if (IsBroken)
            {
                BreakRemaining = Math.Max(0f, BreakRemaining - deltaSeconds);
                if (!IsBroken) Refill();
                return;
            }

            var wait = Math.Min(_regenDelay, deltaSeconds);
            _regenDelay -= wait;
            Current = Math.Min(Max, Current + RegenPerSecond * (deltaSeconds - wait));
        }
    }
}
