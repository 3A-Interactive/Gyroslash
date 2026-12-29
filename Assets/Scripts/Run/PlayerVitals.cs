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
        /// <summary>Okların ekranda kalma süresinin çarpanı; kolluk ve yahni uzatır.</summary>
        public float promptTime = 1f;
        /// <summary>Kılıcın bir isabette verdiği hasar.</summary>
        public int damage = 20;
        /// <summary>Oku tutturup karşılanan saldırının verdiği hasara eklenir.</summary>
        public int cutBonusDamage;
        /// <summary>Alınan hasarın zırhta kalan payı, 0 ile 0,8 arası.</summary>
        public float armor;
        /// <summary>Dövüşe bu canla başlar; 0 ya da altı tam can demek. Handa uyumadan dövüşe çıkmak için.</summary>
        public int startHealth;
    }

    /// <summary>Düşmanın tek vuruşu.</summary>
    public readonly struct EnemyStrike
    {
        public EnemyStrike(int damage, bool heavy = false, float side = 0f)
        {
            Damage = damage;
            Heavy = heavy;
            Side = side;
        }

        public int Damage { get; }
        public bool Heavy { get; }
        /// <summary>Vuruşun geldiği taraf, ekran düzleminde derece: 0 sağ, 90 üst, 180 sol.</summary>
        public float Side { get; }
    }

    /// <summary>Oyuncunun yediği vuruş. Efekt, ses ve gösterge bunu dinler.</summary>
    public readonly struct StrikeReport
    {
        public StrikeReport(EnemyStrike strike, int damage, bool downed)
        {
            Strike = strike;
            Damage = damage;
            Downed = downed;
        }

        public EnemyStrike Strike { get; }
        /// <summary>Candan giden.</summary>
        public int Damage { get; }
        /// <summary>Oyuncunun canı bitti; son şans başlıyor.</summary>
        public bool Downed { get; }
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

    /// <summary>Oyuncunun canı.</summary>
    public sealed class PlayerVitals
    {
        public const float MaxArmor = 0.8f;

        private float _armor;

        public PlayerVitals(PlayerCombatStats stats) => Configure(stats);

        public int Health { get; private set; }
        public int MaxHealth { get; private set; }

        public float HealthFraction => (float)Health / MaxHealth;
        public bool IsDead => Health <= 0;

        public void Configure(PlayerCombatStats stats)
        {
            if (stats == null) throw new ArgumentNullException(nameof(stats));
            MaxHealth = Math.Max(1, stats.maxHealth);
            _armor = Math.Max(0f, Math.Min(MaxArmor, stats.armor));
            Health = stats.startHealth > 0 ? Math.Min(MaxHealth, stats.startHealth) : MaxHealth;
        }

        public StrikeReport Take(EnemyStrike strike)
        {
            var raw = strike.Damage * (1f - _armor);
            var lost = raw > 0f ? Lose(Math.Max(1, (int)Math.Round(raw))) : 0;
            return new StrikeReport(strike, lost, IsDead);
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

        public int ShareOfMax(float share) => Math.Max(1, (int)Math.Round(MaxHealth * share));
    }
}
