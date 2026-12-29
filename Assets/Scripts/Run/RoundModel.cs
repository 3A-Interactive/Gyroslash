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
        /// <summary>Son şansı tutturan bu kadar canla kalkar.</summary>
        public const float ReviveShare = 0.4f;
        /// <summary>Hiç kaçırmadan bitirmek bu kadar can verir.</summary>
        public const float PerfectFinishHealShare = 0.1f;
        private const int PointsPerFinisherCut = 100;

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
        /// <summary>Ekipmandan gelen değerler. Can koşu başlarken okunur, hasar her vuruşta.</summary>
        public PlayerCombatStats Stats { get; set; }
        /// <summary>Oyuncunun canı.</summary>
        public PlayerVitals Player { get; }

        // Bu rauntun sayaçları.
        public int Defeats { get; private set; }
        public int Hits { get; private set; }
        public int Blocks { get; private set; }
        public int Misses { get; private set; }
        /// <summary>Düşman saldırırken tutturulan ok.</summary>
        public int Cuts { get; private set; }
        /// <summary>Bitirişlerde tutturulan ok.</summary>
        public int FinisherCuts { get; private set; }
        /// <summary>Hiç ok kaçırmadan bitirilen düşman.</summary>
        public int PerfectFinishes { get; private set; }
        /// <summary>Bu dövüşte son şansla kaç kez ayağa kalktı.</summary>
        public int Revives { get; private set; }
        /// <summary>Canı bitti, son şansın okları bekleniyor. Süre ve vuruşlar durur.</summary>
        public bool InLastStand { get; private set; }
        /// <summary>Düşmanın canı bitti ama daha düşmedi: bitiriş okları sürüyor.</summary>
        public bool EnemyDowned { get; private set; }
        /// <summary>Bu rauntta yenen vuruş ve dolan süre sayısı.</summary>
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
            RoundNumber = plan.RoundNumber;
            State = RoundState.Running;
            Outcome = RoundOutcome.None;
            StartCount++;
            ClearRoundCounters();
            BringEnemy();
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
            Cuts = 0;
            FinisherCuts = 0;
            PerfectFinishes = 0;
            Revives = 0;
            InLastStand = false;
            EnemyDowned = false;
            HitsTaken = 0;
            _blockForgiven = false;
        }

        /// <summary>Temasın sonucunu işler. Düşmanın canı bittiyse true; sırada bitiriş ve FinishEnemy var.</summary>
        public bool Resolve(CombatOutcome outcome, int bonusDamage = 0, int bonusPoints = 0)
        {
            if (State != RoundState.Running || EnemyHealth <= 0 || InLastStand)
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
            return Damage(Math.Max(1, Stats.damage + Perks.Modifiers.BonusDamage + Math.Max(0, bonusDamage)));
        }

        /// <summary>Düşmanın saldırısı okla karşılandı. Düşmanın canı bittiyse true.</summary>
        /// <param name="full">Tek vuruş ya da zincirin sonu: ekipman ve yetenek hasarı eklenir.</param>
        public bool ApplyCut(int damage, int points, bool full)
        {
            if (State != RoundState.Running || EnemyHealth <= 0 || InLastStand)
                return false;

            Cuts++;
            RaiseCombo();
            Score += Math.Max(0, points);
            return Damage(Math.Max(0, damage) + (full ? Stats.cutBonusDamage + Perks.Modifiers.CutBonusDamage : 0));
        }

        /// <summary>Bitirişte tutan ok; kazandırdığı puanı döndürür.</summary>
        public int ApplyFinisherCut()
        {
            if (!EnemyDowned) return 0;
            FinisherCuts++;
            RaiseCombo();
            var points = PointsPerFinisherCut * Math.Min(Combo, MaxComboMultiplier);
            Score += points;
            return points;
        }

        /// <summary>Bitiriş bitti, düşman düştü.</summary>
        public void FinishEnemy(bool perfect)
        {
            if (!EnemyDowned) return;
            EnemyDowned = false;
            Defeats++;
            Score += _settings.defeatBonus * (Plan.IsBoss ? 3 : 1);
            if (perfect)
            {
                PerfectFinishes++;
                Player.Heal(Player.ShareOfMax(PerfectFinishHealShare));
            }

            var every = Perks.Modifiers.HealEveryKills;
            if (every > 0 && ++_killsSinceHeal >= every)
            {
                _killsSinceHeal = 0;
                Player.Heal(Player.ShareOfMax(PerkCatalog.BloodDebtHealShare));
            }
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

            EnemyDowned = true;
            return true;
        }

        /// <summary>
        /// Düşmanın vuruşunu işler. Can biterse son şans başlar ve raporda Downed gelir.
        /// Vuruş artık işlemiyorsa (düşman düşmüş, raunt bitmiş) false.
        /// </summary>
        public bool TryTakeStrike(EnemyStrike strike, out StrikeReport report)
        {
            report = default;
            if (State != RoundState.Running || TargetReached || InLastStand || EnemyDowned)
                return false;

            var scaled = new EnemyStrike((int)Math.Round(strike.Damage * _settings.enemyDamageScale * Plan.EnemyDamageScale),
                strike.Heavy, strike.Side);
            report = Player.Take(scaled);
            CountHitTaken();
            if (report.Downed)
                report = new StrikeReport(scaled, report.Damage, !TrySurvive());
            return true;
        }

        /// <summary>Süre doldu: can gider ve uzatma başlar. Oyuncunun canı bittiyse true, son şans başlar.</summary>
        public bool TimeUp()
        {
            if (State != RoundState.Running || TargetReached || InLastStand)
                return false;

            CountHitTaken();
            Player.Lose(Player.ShareOfMax(_settings.timeUpHealthShare));
            TimeRemaining += _settings.overtimeSeconds;
            return Player.IsDead && !TrySurvive();
        }

        private void CountHitTaken()
        {
            HitsTaken++;
            Combo = 0;
        }

        /// <summary>Can bitti. Son Nefes varsa bir kez kurtarır, yoksa son şansı başlatır.</summary>
        private bool TrySurvive()
        {
            if (Perks.TryConsume(PerkId.LastBreath))
            {
                Player.Heal(Player.ShareOfMax(PerkCatalog.LastBreathShare));
                return true;
            }
            InLastStand = true;
            return false;
        }

        /// <summary>Son şans bitti: hepsi tuttuysa oyuncu kalkar, yoksa dövüş Defeated olarak kapanır.</summary>
        public void ResolveLastStand(bool survived)
        {
            if (!InLastStand) return;
            InLastStand = false;
            if (survived)
            {
                Revives++;
                Player.Heal(Player.ShareOfMax(ReviveShare));
                return;
            }
            State = RoundState.Finished;
            Outcome = RoundOutcome.Defeated;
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
                BringEnemy();
        }

        private void BringEnemy()
        {
            EnemyMaxHealth = Math.Max(1, Plan.HealthOf(Defeats));
            EnemyHealth = EnemyMaxHealth;
        }

        /// <summary>Süreyi ilerletir. Süre bu karede bittiyse true (çağıran can düşürür).</summary>
        public bool Tick(float deltaSeconds)
        {
            if (State != RoundState.Running || EnemyHealth <= 0 || InLastStand || !Plan.HasTimeLimit)
                return false;

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaSeconds);
            return TimeRemaining <= 0f;
        }
    }
}
