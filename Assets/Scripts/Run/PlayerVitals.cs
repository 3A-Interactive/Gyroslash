using System;

namespace Gyroslash.Round
{
    /// <summary>
    /// Oyuncunun dövüşe getirdiği değerler. Dükkan ve ekipman bunları değiştirir (RoundManager.PlayerStats),
    /// dövüş yeni koşu başlarken okur.
    /// </summary>
    [Serializable]
    public sealed class PlayerCombatStats
    {
        public int maxHealth = 100;
        /// <summary>Gard dayanıklılığı: ne kadar darbeyi karşılayabildiği.</summary>
        public float maxGuard = 100f;
        /// <summary>Kılıcın bir isabette verdiği hasar.</summary>
        public int damage = 20;
        /// <summary>Savuşturmanın verdiği hasara eklenir.</summary>
        public int parryBonusDamage;
        /// <summary>Alınan hasarın zırhta kalan payı, 0 ile 0,8 arası.</summary>
        public float armor;
        /// <summary>Dövüşe bu canla başlar; 0 ya da altı tam can demek. Handa uyumadan dövüşe çıkmak için.</summary>
        public int startHealth;
    }

    /// <summary>Oyuncunun gelen vuruşa verdiği karşılık.</summary>
    public enum StrikeResponse { None, Block, Parry, PerfectParry, Evade }

    public enum StrikeResult { Hit, Critical, Blocked, GuardBroken, Parried, PerfectParried, Evaded }

    /// <summary>Düşmanın tek vuruşu.</summary>
    public readonly struct EnemyStrike
    {
        public EnemyStrike(int damage, float guardCost, bool heavy = false, float side = 0f)
        {
            Damage = damage;
            GuardCost = guardCost;
            Heavy = heavy;
            Side = side;
        }

        public int Damage { get; }
        /// <summary>Bloklanırsa garddan götürdüğü.</summary>
        public float GuardCost { get; }
        public bool Heavy { get; }
        /// <summary>Vuruşun geldiği taraf, ekran düzleminde derece: 0 sağ, 90 üst, 180 sol.</summary>
        public float Side { get; }
    }

    /// <summary>Vuruşun sonucu. Efekt, ses ve gösterge bunu dinler.</summary>
    public readonly struct StrikeReport
    {
        public StrikeReport(StrikeResult result, EnemyStrike strike, int damage, bool died)
        {
            Result = result;
            Strike = strike;
            Damage = damage;
            Died = died;
        }

        public StrikeResult Result { get; }
        public EnemyStrike Strike { get; }
        /// <summary>Candan giden.</summary>
        public int Damage { get; }
        public bool Died { get; }
        public bool Parried => Result == StrikeResult.Parried || Result == StrikeResult.PerfectParried;
        /// <summary>Savunulamadı: temiz ya da kritik yedi.</summary>
        public bool Landed => Result == StrikeResult.Hit || Result == StrikeResult.Critical;
    }

    /// <summary>Biten dövüşün özeti; oyun döngüsü para, görev ve hana dönüş için kullanır.</summary>
    public readonly struct FightResult
    {
        public FightResult(bool won, RoundModel model)
        {
            Won = won;
            WasBoss = model.Plan.IsBoss;
            RoundNumber = model.RoundNumber;
            Defeats = model.Defeats;
            Health = model.Player.Health;
            MaxHealth = model.Player.MaxHealth;
            Score = model.Score;
        }

        /// <summary>false: oyuncu öldü.</summary>
        public bool Won { get; }
        public bool WasBoss { get; }
        public int RoundNumber { get; }
        /// <summary>Bu rauntta düşürülen düşman.</summary>
        public int Defeats { get; }
        public int Health { get; }
        public int MaxHealth { get; }
        /// <summary>Koşunun toplam skoru.</summary>
        public int Score { get; }
    }

    /// <summary>Oyuncunun canı ve gardı.</summary>
    public sealed class PlayerVitals
    {
        public const float CriticalMultiplier = 2f;
        public const float MaxArmor = 0.8f;
        /// <summary>Kırılan gard bu kadar açık kalır; düşman bu arada bir kez daha vurmaya yetişir.</summary>
        public const float BreakSeconds = 3f;
        public const float RegenPerSecond = 14f;
        public const float RegenDelaySeconds = 1.2f;
        private const float RecoveredGuardShare = 0.5f;
        private const float HeavyChipShare = 0.15f;
        private const float BreakChipShare = 0.35f;
        private const float ParryGuardGain = 12f;
        private const float PerfectParryGuardGain = 30f;
        /// <summary>Boşa sallamak gardı yorar ama tek başına kırmaz.</summary>
        private const float StrainFloorShare = 0.1f;

        private float _armor;
        private float _regenDelay;

        public PlayerVitals(PlayerCombatStats stats) => Configure(stats);

        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public float Guard { get; private set; }
        public float MaxGuard { get; private set; }
        public float BreakRemaining { get; private set; }

        public float HealthFraction => (float)Health / MaxHealth;
        public float GuardFraction => Guard / MaxGuard;
        public bool IsGuardBroken => BreakRemaining > 0f;
        public bool IsDead => Health <= 0;

        public void Configure(PlayerCombatStats stats)
        {
            if (stats == null) throw new ArgumentNullException(nameof(stats));
            MaxHealth = Math.Max(1, stats.maxHealth);
            MaxGuard = Math.Max(1f, stats.maxGuard);
            _armor = Math.Max(0f, Math.Min(MaxArmor, stats.armor));
            Health = stats.startHealth > 0 ? Math.Min(MaxHealth, stats.startHealth) : MaxHealth;
            RefillGuard();
        }

        public void RefillGuard()
        {
            Guard = MaxGuard;
            BreakRemaining = 0f;
            _regenDelay = 0f;
        }

        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f)) return;
            if (IsGuardBroken)
            {
                BreakRemaining = Math.Max(0f, BreakRemaining - deltaSeconds);
                if (!IsGuardBroken) RecoverGuard();
                return;
            }
            var wait = Math.Min(_regenDelay, deltaSeconds);
            _regenDelay -= wait;
            Guard = Math.Min(MaxGuard, Guard + RegenPerSecond * (deltaSeconds - wait));
        }

        /// <summary>
        /// Gelen vuruşu işler. Kırık gardla blok da sıradan savuşturma da tutmaz, vuruş kritik iner;
        /// o durumdan tek çıkış kusursuz savuşturmadır.
        /// </summary>
        public StrikeReport Take(EnemyStrike strike, StrikeResponse response)
        {
            if (response == StrikeResponse.Evade)
                return new StrikeReport(StrikeResult.Evaded, strike, 0, false);

            if (response == StrikeResponse.PerfectParry || (response == StrikeResponse.Parry && !IsGuardBroken))
            {
                var perfect = response == StrikeResponse.PerfectParry;
                if (IsGuardBroken) RecoverGuard();
                Guard = Math.Min(MaxGuard, Guard + (perfect ? PerfectParryGuardGain : ParryGuardGain));
                return new StrikeReport(perfect ? StrikeResult.PerfectParried : StrikeResult.Parried, strike, 0, false);
            }

            if (IsGuardBroken)
            {
                RecoverGuard();
                return Hurt(StrikeResult.Critical, strike, CriticalMultiplier);
            }

            if (response != StrikeResponse.Block)
            {
                _regenDelay = RegenDelaySeconds;
                return Hurt(StrikeResult.Hit, strike, 1f);
            }

            Guard = Math.Max(0f, Guard - Math.Max(0f, strike.GuardCost));
            _regenDelay = RegenDelaySeconds;
            if (Guard <= 0f)
            {
                BreakRemaining = BreakSeconds;
                return Hurt(StrikeResult.GuardBroken, strike, BreakChipShare);
            }
            return Hurt(StrikeResult.Blocked, strike, strike.Heavy ? HeavyChipShare : 0f);
        }

        /// <summary>Boşa giden savuruşun bedeli. Gardı kırmaz.</summary>
        public void Strain(float amount)
        {
            if (IsGuardBroken || !(amount > 0f)) return;
            _regenDelay = RegenDelaySeconds;
            Guard = Math.Max(Math.Min(Guard, MaxGuard * StrainFloorShare), Guard - amount);
        }

        /// <summary>Zırhın kesmediği hasar. Candan gideni döndürür.</summary>
        public int Lose(int amount)
        {
            var before = Health;
            Health = Math.Max(0, Health - Math.Max(0, amount));
            return before - Health;
        }

        /// <summary>Kazanılan canı döndürür.</summary>
        public int Heal(int amount)
        {
            var before = Health;
            Health = Math.Min(MaxHealth, Health + Math.Max(0, amount));
            return Health - before;
        }

        public void RaiseMaxHealth(int amount) => MaxHealth += Math.Max(0, amount);

        public int ShareOfMax(float share) => Math.Max(1, (int)Math.Round(MaxHealth * share));

        private StrikeReport Hurt(StrikeResult result, EnemyStrike strike, float scale)
        {
            var raw = strike.Damage * scale * (1f - _armor);
            var lost = raw > 0f ? Lose(Math.Max(1, (int)Math.Round(raw))) : 0;
            return new StrikeReport(result, strike, lost, IsDead);
        }

        private void RecoverGuard()
        {
            BreakRemaining = 0f;
            Guard = MaxGuard * RecoveredGuardShare;
            _regenDelay = 0f;
        }
    }
}
