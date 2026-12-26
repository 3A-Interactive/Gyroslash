using System;
using EnemyDefense.Domain;

namespace Gyroslash.Round
{
    public enum RoundState
    {
        NotStarted,
        Running,
        Finished
    }

    /// <summary>Raunt nasıl bitti? Cleared: koşu sürer, ödül seçilir. Defeated: koşu biter.</summary>
    public enum RoundOutcome
    {
        None,
        Cleared,
        Defeated
    }

    public enum LifeLossReason
    {
        EnemyStrike,
        TimeUp
    }

    [Serializable]
    public sealed class RoundSettings
    {
        public float durationSeconds = 60f;
        public int enemyMaxHealth = 100;
        public int damagePerHit = 20;
        public int pointsPerHit = 100;
        public int maxComboMultiplier = 5;
        public int defeatBonus = 500;
        public int enemyHealthStepPerRound = 10;
        public int enemyMaxHealthCap = 200;

        [UnityEngine.Header("Koşu")]
        public int startLives = 4;
        public int maxLives = 6;
        public float overtimeSeconds = 20f;
        public int pointsPerSecondLeft = 20;
        public int flawlessBonus = 500;
    }

    /// <summary>Bir koşunun kuralları: can, skor, kombo, raunt hedefi, süre.</summary>
    public sealed class RoundModel
    {
        private readonly RoundSettings _settings;
        private bool _blockForgiven;
        private int _killsSinceHeal;

        public RoundModel(RoundSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Perks = new RunPerks();
            ResetToMenu();
        }

        public RoundState State { get; private set; }
        public RoundOutcome Outcome { get; private set; }
        public RoundPlan Plan { get; private set; }
        public RunPerks Perks { get; private set; }
        public int RoundNumber { get; private set; }
        /// <summary>Her raunt başlangıcında artar.</summary>
        public int StartCount { get; private set; }

        /// <summary>Koşunun toplam skoru.</summary>
        public int Score { get; private set; }
        public int Combo { get; private set; }
        /// <summary>Koşunun en yüksek kombosu.</summary>
        public int BestCombo { get; private set; }
        public int Lives { get; private set; }
        public int MaxLives { get; private set; }

        // Bu rauntun sayaçları.
        public int Defeats { get; private set; }
        public int Hits { get; private set; }
        public int Blocks { get; private set; }
        public int Misses { get; private set; }
        public int Parries { get; private set; }
        public int LivesLostThisRound { get; private set; }

        /// <summary>Koşunun başından beri biriken sayaçlar.</summary>
        public RunTotals Totals { get; private set; }

        public int EnemyHealth { get; private set; }
        public int EnemyMaxHealth { get; private set; }
        public float TimeRemaining { get; private set; }

        public int TargetDefeats => Plan.TargetDefeats;
        public bool TargetReached => State == RoundState.Running && Defeats >= Plan.TargetDefeats;
        public int MaxComboMultiplier => _settings.maxComboMultiplier + Perks.Modifiers.ExtraComboMultiplier;

        public void StartRun(RoundPlan plan)
        {
            Perks = new RunPerks();
            Totals = new RunTotals();
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            _killsSinceHeal = 0;
            MaxLives = Math.Max(1, _settings.maxLives);
            Lives = Math.Min(MaxLives, Math.Max(1, _settings.startLives));
            BeginRound(plan);
        }

        public void StartNextRound(RoundPlan plan)
        {
            BeginRound(plan);
        }

        private void BeginRound(RoundPlan plan)
        {
            Plan = plan;
            RoundNumber = plan.RoundNumber;
            State = RoundState.Running;
            Outcome = RoundOutcome.None;
            StartCount++;
            ClearRoundCounters();
            EnemyMaxHealth = Math.Max(1, plan.EnemyHealth);
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = plan.DurationSeconds + Perks.Modifiers.ExtraSeconds;
        }

        public void ResetToMenu()
        {
            State = RoundState.NotStarted;
            Outcome = RoundOutcome.None;
            Plan = default;
            Totals = new RunTotals();
            RoundNumber = 0;
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            MaxLives = Math.Max(1, _settings.maxLives);
            Lives = Math.Min(MaxLives, Math.Max(1, _settings.startLives));
            ClearRoundCounters();
            EnemyMaxHealth = _settings.enemyMaxHealth;
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = _settings.durationSeconds;
        }

        private void ClearRoundCounters()
        {
            Defeats = 0;
            Hits = 0;
            Blocks = 0;
            Misses = 0;
            Parries = 0;
            LivesLostThisRound = 0;
            _blockForgiven = false;
        }

        /// <summary>Temasın sonucunu işler. Düşman düştüyse true.</summary>
        public bool Resolve(CombatOutcome outcome, int bonusDamage = 0, int bonusPoints = 0)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            if (outcome != CombatOutcome.Hit)
            {
                if (outcome == CombatOutcome.Blocked) { Blocks++; Totals.Blocks++; }
                else if (outcome == CombatOutcome.Missed) { Misses++; Totals.Misses++; }

                // Düşman öğrendikçe blok kaçınılmaz: komboyu öldürmesin, yarıya indirsin.
                if (Perks.Modifiers.ForgiveFirstBlock && !_blockForgiven && Combo > 0)
                    _blockForgiven = true;
                else
                    Combo /= 2;
                return false;
            }

            Hits++;
            Totals.Hits++;
            RaiseCombo();
            Score += _settings.pointsPerHit * Math.Min(Combo, MaxComboMultiplier) + Math.Max(0, bonusPoints);
            return Damage(_settings.damagePerHit + Perks.Modifiers.BonusDamage + Math.Max(0, bonusDamage));
        }

        public bool ApplyParrySuccess(int bonusDamage = 20, int bonusPoints = 300)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            Parries++;
            Totals.Parries++;
            RaiseCombo();
            Score += Math.Max(0, bonusPoints);
            return Damage(Math.Max(0, bonusDamage) + Perks.Modifiers.ParryBonusDamage);
        }

        private void RaiseCombo()
        {
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
        }

        private bool Damage(int amount)
        {
            EnemyHealth = Math.Max(0, EnemyHealth - amount);
            if (EnemyHealth > 0)
                return false;

            Defeats++;
            Totals.Defeats++;
            Score += _settings.defeatBonus * (Plan.IsBoss ? 3 : 1);
            TimeRemaining += Perks.Modifiers.SecondsPerKill;

            var every = Perks.Modifiers.HealEveryKills;
            if (every > 0 && ++_killsSinceHeal >= every)
            {
                _killsSinceHeal = 0;
                Heal(1);
            }
            return true;
        }

        /// <summary>Oyuncu bir can kaybeder. Canı bittiyse koşu biter ve true döner.</summary>
        public bool LoseLife(LifeLossReason reason)
        {
            if (State != RoundState.Running || TargetReached)
                return false;

            LivesLostThisRound++;
            Totals.LivesLost++;
            Combo = 0;
            Lives = Math.Max(0, Lives - 1);
            if (Lives == 0 && Perks.TryConsume(PerkId.LastBreath))
                Lives = 1;

            if (Lives == 0)
            {
                State = RoundState.Finished;
                Outcome = RoundOutcome.Defeated;
                return true;
            }

            if (reason == LifeLossReason.TimeUp)
                TimeRemaining += _settings.overtimeSeconds;
            return false;
        }

        public int Heal(int amount)
        {
            var before = Lives;
            Lives = Math.Min(MaxLives, Lives + Math.Max(0, amount));
            return Lives - before;
        }

        /// <summary>Hedef tutunca rauntu kapatır, bonusları yazar.</summary>
        public RoundClearInfo Clear()
        {
            if (!TargetReached)
                return default;

            var timeBonus = (int)Math.Ceiling(TimeRemaining) * _settings.pointsPerSecondLeft;
            var flawless = LivesLostThisRound == 0;
            var flawlessBonus = flawless ? _settings.flawlessBonus : 0;
            Score += timeBonus + flawlessBonus;
            Totals.RoundsCleared++;
            if (Plan.IsBoss) Totals.BossKills++;
            if (flawless) Totals.FlawlessRounds++;
            var healed = Heal(1);
            State = RoundState.Finished;
            Outcome = RoundOutcome.Cleared;
            return new RoundClearInfo(RoundNumber, Plan.IsBoss, timeBonus, flawlessBonus, healed);
        }

        /// <summary>Ödül seçimi. Anlık etkiler (can, puan) hemen işler.</summary>
        public void TakePerk(PerkId id)
        {
            Perks.Add(id);
            switch (id)
            {
                case PerkId.Vitality:
                    MaxLives++;
                    Heal(2);
                    break;
                case PerkId.GloryPurse:
                    Score += PerkCatalog.GloryPursePoints;
                    break;
            }
        }

        public void Respawn()
        {
            if (State == RoundState.Running && !TargetReached)
                EnemyHealth = EnemyMaxHealth;
        }

        /// <summary>Süreyi ilerletir. Süre bu karede bittiyse true (çağıran can düşürür).</summary>
        public bool Tick(float deltaSeconds)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaSeconds);
            return TimeRemaining <= 0f;
        }
    }

    /// <summary>Koşu boyunca biriken sayaçlar.</summary>
    public sealed class RunTotals
    {
        public int Defeats;
        public int Hits;
        public int Blocks;
        public int Misses;
        public int Parries;
        public int LivesLost;
        public int RoundsCleared;
        public int BossKills;
        public int FlawlessRounds;
    }

    public readonly struct RoundClearInfo
    {
        public RoundClearInfo(int roundNumber, bool wasBoss, int timeBonus, int flawlessBonus, int livesHealed)
        {
            RoundNumber = roundNumber;
            WasBoss = wasBoss;
            TimeBonus = timeBonus;
            FlawlessBonus = flawlessBonus;
            LivesHealed = livesHealed;
        }

        public int RoundNumber { get; }
        public bool WasBoss { get; }
        public int TimeBonus { get; }
        public int FlawlessBonus { get; }
        public int LivesHealed { get; }
    }
}
