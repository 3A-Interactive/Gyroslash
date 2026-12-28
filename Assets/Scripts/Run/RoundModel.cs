using System;
using System.Collections.Generic;
using EnemyDefense.Domain;

namespace Gyroslash.Round
{
    public enum RoundState
    {
        NotStarted,
        Running,
        Finished
    }

    /// <summary>Dövüş nasıl bitti? Cleared: kazanıldı. Defeated: oyuncu öldü.</summary>
    public enum RoundOutcome
    {
        None,
        Cleared,
        Defeated
    }

    [Serializable]
    public sealed class RoundSettings
    {
        public int enemyMaxHealth = 100;
        public int pointsPerHit = 100;
        public int maxComboMultiplier = 5;
        public int defeatBonus = 500;

        [UnityEngine.Header("Dövüş")]
        [UnityEngine.Tooltip("Düşmanın vuruş hasarının zorluk çarpanı.")]
        public float enemyDamageScale = 1f;
        [UnityEngine.Tooltip("Süre dolunca giden can, en fazla canın oranı.")]
        public float timeUpHealthShare = 0.25f;
        public float overtimeSeconds = 20f;
    }

    /// <summary>Bir dövüşün kuralları: can, skor, kombo, hedef, süre.</summary>
    public sealed class RoundModel
    {
        private readonly RoundSettings _settings;
        private bool _blockForgiven;
        private int _killsSinceHeal;

        public RoundModel(RoundSettings settings, PlayerCombatStats stats = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Stats = stats ?? new PlayerCombatStats();
            Player = new PlayerVitals(Stats);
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

        /// <summary>Bu dövüşün skoru.</summary>
        public int Score { get; private set; }
        public int Combo { get; private set; }
        /// <summary>Bu dövüşün en yüksek kombosu.</summary>
        public int BestCombo { get; private set; }
        /// <summary>Ekipmandan gelen değerler. Can ve gard koşu başlarken okunur, hasar her vuruşta.</summary>
        public PlayerCombatStats Stats { get; set; }
        /// <summary>Oyuncunun canı ve gardı.</summary>
        public PlayerVitals Player { get; }

        // Bu rauntun sayaçları.
        public int Defeats { get; private set; }
        public int Hits { get; private set; }
        public int Blocks { get; private set; }
        public int Misses { get; private set; }
        public int Parries { get; private set; }
        /// <summary>Bu rauntta savunulamayan vuruş ve dolan süre sayısı.</summary>
        public int HitsTaken { get; private set; }

        public int EnemyHealth { get; private set; }
        public int EnemyMaxHealth { get; private set; }
        public float TimeRemaining { get; private set; }

        public int TargetDefeats => Plan.TargetDefeats;
        public bool TargetReached => State == RoundState.Running && Defeats >= Plan.TargetDefeats;
        public int MaxComboMultiplier => _settings.maxComboMultiplier + Perks.Modifiers.ExtraComboMultiplier;

        /// <param name="perks">Oyuncunun kalıcı yetenekleri; can artışı PlayerCombatStats'ta sayılmış olmalı.</param>
        public void StartRun(RoundPlan plan, IEnumerable<PerkId> perks = null)
        {
            Perks = new RunPerks();
            if (perks != null)
                foreach (var perk in perks) Perks.Add(perk);
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            _killsSinceHeal = 0;
            Player.Configure(Stats);
            BeginRound(plan);
        }

        private void BeginRound(RoundPlan plan)
        {
            Plan = plan;
            Player.RefillGuard();
            RoundNumber = plan.RoundNumber;
            State = RoundState.Running;
            Outcome = RoundOutcome.None;
            StartCount++;
            ClearRoundCounters();
            EnemyMaxHealth = Math.Max(1, plan.EnemyHealth);
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = Math.Max(0f, plan.DurationSeconds);
        }

        public void ResetToMenu()
        {
            State = RoundState.NotStarted;
            Outcome = RoundOutcome.None;
            Plan = default;
            RoundNumber = 0;
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            Player.Configure(Stats);
            ClearRoundCounters();
            EnemyMaxHealth = _settings.enemyMaxHealth;
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = 0f;
        }

        private void ClearRoundCounters()
        {
            Defeats = 0;
            Hits = 0;
            Blocks = 0;
            Misses = 0;
            Parries = 0;
            HitsTaken = 0;
            _blockForgiven = false;
        }

        /// <summary>Temasın sonucunu işler. Düşman düştüyse true. damageScale: sıyıran darbe için 1'den küçük.</summary>
        public bool Resolve(CombatOutcome outcome, int bonusDamage = 0, int bonusPoints = 0, float damageScale = 1f)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            if (outcome != CombatOutcome.Hit)
            {
                if (outcome == CombatOutcome.Blocked) Blocks++;
                else if (outcome == CombatOutcome.Missed) Misses++;

                // Düşman öğrendikçe blok kaçınılmaz: komboyu öldürmesin, yarıya indirsin.
                if (Perks.Modifiers.ForgiveFirstBlock && !_blockForgiven && Combo > 0)
                    _blockForgiven = true;
                else
                    Combo /= 2;
                return false;
            }

            Hits++;
            RaiseCombo();
            Score += _settings.pointsPerHit * Math.Min(Combo, MaxComboMultiplier) + Math.Max(0, bonusPoints);
            var damage = Stats.damage + Perks.Modifiers.BonusDamage + Math.Max(0, bonusDamage);
            return Damage(Math.Max(1, (int)Math.Round(damage * damageScale)));
        }

        public bool ApplyParrySuccess(int bonusDamage = 20, int bonusPoints = 300)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            Parries++;
            RaiseCombo();
            Score += Math.Max(0, bonusPoints);
            return Damage(Math.Max(0, bonusDamage) + Stats.parryBonusDamage + Perks.Modifiers.ParryBonusDamage);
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
            Score += _settings.defeatBonus * (Plan.IsBoss ? 3 : 1);

            var every = Perks.Modifiers.HealEveryKills;
            if (every > 0 && ++_killsSinceHeal >= every)
            {
                _killsSinceHeal = 0;
                Player.Heal(Player.ShareOfMax(PerkCatalog.BloodDebtHealShare));
            }
            return true;
        }

        /// <summary>
        /// Düşmanın vuruşunu işler. Can biterse raunt Defeated olarak kapanır ve raporda Died gelir.
        /// Vuruş artık işlemiyorsa (hedef tutmuş, raunt bitmiş) false.
        /// </summary>
        public bool TryTakeStrike(EnemyStrike strike, StrikeResponse response, out StrikeReport report)
        {
            report = default;
            if (State != RoundState.Running || TargetReached)
                return false;

            var scaled = new EnemyStrike((int)Math.Round(strike.Damage * _settings.enemyDamageScale * Plan.EnemyDamageScale),
                strike.GuardCost, strike.Heavy, strike.Side);
            report = Player.Take(scaled, response);
            if (report.Landed) CountHitTaken();
            if (report.Died)
                report = new StrikeReport(report.Result, scaled, report.Damage, !TrySurvive());
            return true;
        }

        /// <summary>Süre doldu: can gider, kaldıysa uzatma başlar. Oyuncu öldüyse true.</summary>
        public bool TimeUp()
        {
            if (State != RoundState.Running || TargetReached)
                return false;

            CountHitTaken();
            Player.Lose(Player.ShareOfMax(_settings.timeUpHealthShare));
            if (Player.IsDead && !TrySurvive())
                return true;
            TimeRemaining += _settings.overtimeSeconds;
            return false;
        }

        private void CountHitTaken()
        {
            HitsTaken++;
            Combo = 0;
        }

        /// <summary>Can bitti. Son Nefes varsa bir kez kurtarır, yoksa koşuyu kapatır.</summary>
        private bool TrySurvive()
        {
            if (Perks.TryConsume(PerkId.LastBreath))
            {
                Player.Heal(Player.ShareOfMax(PerkCatalog.LastBreathShare));
                return true;
            }
            State = RoundState.Finished;
            Outcome = RoundOutcome.Defeated;
            return false;
        }

        /// <summary>Hedef tutunca dövüşü kazanılmış olarak kapatır.</summary>
        public void Clear()
        {
            if (!TargetReached) return;
            State = RoundState.Finished;
            Outcome = RoundOutcome.Cleared;
        }

        public void Respawn()
        {
            if (State == RoundState.Running && !TargetReached)
                EnemyHealth = EnemyMaxHealth;
        }

        /// <summary>Süreyi ilerletir. Süre bu karede bittiyse true (çağıran can düşürür).</summary>
        public bool Tick(float deltaSeconds)
        {
            if (State != RoundState.Running || EnemyHealth <= 0 || !Plan.HasTimeLimit)
                return false;

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaSeconds);
            return TimeRemaining <= 0f;
        }
    }
}
