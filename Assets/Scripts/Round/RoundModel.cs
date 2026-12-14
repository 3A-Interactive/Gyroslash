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

    [Serializable]
    public sealed class RoundSettings
    {
        public float durationSeconds = 60f;
        public int enemyMaxHealth = 100;
        public int damagePerHit = 20;
        public int pointsPerHit = 100;
        public int maxComboMultiplier = 5;
        public int defeatBonus = 500;
        public int enemyHealthStepPerRound = 20;
        public int enemyMaxHealthCap = 200;
    }

    public sealed class RoundModel
    {
        private readonly RoundSettings _settings;

        public RoundModel(RoundSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            EnemyMaxHealth = _settings.enemyMaxHealth;
            EnemyHealth = EnemyMaxHealth;
        }

        public RoundState State { get; private set; }
        public int RoundNumber { get; private set; }
        public int StartCount { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Defeats { get; private set; }
        public int Hits { get; private set; }
        public int Blocks { get; private set; }
        public int Misses { get; private set; }
        public int Parries { get; private set; }
        public int EnemyHealth { get; private set; }
        public float TimeRemaining { get; private set; }
        public int EnemyMaxHealth { get; private set; }

        public void Start()
        {
            Start(1);
        }

        public void StartNextRound()
        {
            Start(Math.Max(1, RoundNumber + 1));
        }

        public void Start(int roundNumber)
        {
            RoundNumber = Math.Max(1, roundNumber);
            var scaled = _settings.enemyMaxHealth + (RoundNumber - 1) * Math.Max(0, _settings.enemyHealthStepPerRound);
            EnemyMaxHealth = _settings.enemyMaxHealthCap >= _settings.enemyMaxHealth
                ? Math.Min(_settings.enemyMaxHealthCap, scaled)
                : scaled;
            State = RoundState.Running;
            StartCount++;
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            Defeats = 0;
            Hits = 0;
            Blocks = 0;
            Misses = 0;
            Parries = 0;
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = _settings.durationSeconds;
        }

        public void ResetToMenu()
        {
            State = RoundState.NotStarted;
            RoundNumber = 0;
            Score = 0;
            Combo = 0;
            BestCombo = 0;
            Defeats = 0;
            Hits = 0;
            Blocks = 0;
            Misses = 0;
            Parries = 0;
            EnemyMaxHealth = _settings.enemyMaxHealth;
            EnemyHealth = EnemyMaxHealth;
            TimeRemaining = _settings.durationSeconds;
        }

        public bool Resolve(CombatOutcome outcome, int bonusDamage = 0, int bonusPoints = 0)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            if (outcome != CombatOutcome.Hit)
            {
                if (outcome == CombatOutcome.Blocked) Blocks++;
                else if (outcome == CombatOutcome.Missed) Misses++;
                Combo = 0;
                return false;
            }

            Hits++;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            Score += _settings.pointsPerHit * Math.Min(Combo, _settings.maxComboMultiplier) + Math.Max(0, bonusPoints);
            EnemyHealth = Math.Max(0, EnemyHealth - (_settings.damagePerHit + Math.Max(0, bonusDamage)));
            if (EnemyHealth > 0)
                return false;

            Defeats++;
            Score += _settings.defeatBonus;
            return true;
        }

        public bool ApplyParrySuccess(int bonusDamage = 20, int bonusPoints = 300)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return false;

            Parries++;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            Score += Math.Max(0, bonusPoints);
            EnemyHealth = Math.Max(0, EnemyHealth - Math.Max(0, bonusDamage));
            if (EnemyHealth > 0)
                return false;

            Defeats++;
            Score += _settings.defeatBonus;
            return true;
        }

        public bool ApplyParryFailure(float timePenaltySeconds = 0f)
        {
            if (State != RoundState.Running)
                return false;

            Combo = 0;
            if (timePenaltySeconds <= 0f)
                return false;

            TimeRemaining = Math.Max(0f, TimeRemaining - timePenaltySeconds);
            if (TimeRemaining <= 0f)
            {
                State = RoundState.Finished;
                return true;
            }
            return false;
        }

        public void Respawn()
        {
            if (State == RoundState.Running)
                EnemyHealth = EnemyMaxHealth;
        }

        public void Tick(float deltaSeconds)
        {
            if (State != RoundState.Running || EnemyHealth <= 0)
                return;

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaSeconds);
            if (TimeRemaining <= 0f)
                State = RoundState.Finished;
        }
    }
}
