using System;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.Tests.TestDoubles;
using NUnit.Framework;

namespace EnemyDefense.Tests.Decision
{
    /// <summary>Adaptif strateji (docs/DECISIONS.md K8): alışkanlığı öğrenir ama yenilmez olmaz.</summary>
    public class AdaptiveDefenseStrategyTests
    {
        private const float Above = 90f;
        private const float Right = 0f;
        private const float Below = 270f;
        private const float Left = 180f;
        private const int Normal = 200;
        private const int Prepared = 60;

        private AdaptiveDefenseStrategy _strategy;
        private long _nextId;

        [SetUp]
        public void Create()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            _strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, AdaptationConfig.Default);
            _nextId = 1;
        }

        private DefenseCommand Attack(float incomingAngle)
        {
            var attack = new AttackEvent(
                _nextId++, AttackPhase.Started, (incomingAngle + 180f) % 360f, incomingAngle, 0.7f, 0.9f, 0, 0, 0);
            return _strategy.Decide(attack);
        }

        [Test]
        public void GivenTooFewSamples_ReactionIsNormalAndThereIsNoPrediction()
        {
            Assert.That(Attack(Above).ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(Attack(Above).ReactionDelayMs, Is.EqualTo(Normal));

            Assert.That(_strategy.LastPrediction, Is.Null);
            Assert.That(_strategy.LastWasPrepared, Is.False);
        }

        [Test]
        public void GivenPlayerRepeatsSameDirection_ReactionBecomesFaster()
        {
            for (var i = 0; i < 3; i++) Attack(Above);

            var command = Attack(Above);

            Assert.That(command.ReactionDelayMs, Is.EqualTo(Prepared));
            Assert.That(_strategy.LastWasPrepared, Is.True);
            Assert.That(_strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.North));
        }

        [Test]
        public void GivenPlayerChangesDirection_ReactionIsNormalAgain()
        {
            for (var i = 0; i < 5; i++) Attack(Above);

            var command = Attack(Right);

            Assert.That(command.ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(_strategy.LastWasPrepared, Is.False);
            Assert.That(_strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.North));
        }

        [Test]
        public void GivenPrediction_ActionStillComesFromCurrentAttack()
        {
            for (var i = 0; i < 5; i++) Attack(Above);

            var command = Attack(Right);

            Assert.That(command.IncomingSector, Is.EqualTo(AttackDirectionSector.East));
            Assert.That(command.Action, Is.EqualTo(DefenseMapping.MvpDefault.ActionFor(AttackDirectionSector.East)));
        }

        [Test]
        public void GivenLongRunOfSameDirection_PreparedRatioNeverExceedsCap()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f,
                lockdownWindowCount: 0, lockdownStreak: 0);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);

            var prepared = 0;
            const int total = 40;
            for (var i = 0; i < total; i++)
            {
                var attack = new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0);
                if (strategy.Decide(attack).ReactionDelayMs == Prepared) prepared++;
            }

            Assert.That(prepared / (float)total, Is.LessThanOrEqualTo(config.MaxPreparedRatio + 0.0001f));
            Assert.That(prepared, Is.GreaterThan(0));
        }

        [Test]
        public void GivenOldHabit_NewHabitTakesOverWithinWindow()
        {
            for (var i = 0; i < 6; i++) Attack(Above);
            for (var i = 0; i < 12; i++) Attack(Right);

            Attack(Right);

            Assert.That(_strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.East));
        }

        [Test]
        public void GivenAlternatingPattern_SequencePredictsNext()
        {
            // Yukarı, sağ, yukarı, sağ ... Son saldırı sağ ise sıradaki yukarı olmalı.
            for (var i = 0; i < 3; i++) { Attack(Above); Attack(Right); }

            Attack(Above);

            Assert.That(_strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.North));
        }

        [Test]
        public void GivenResetRound_MemoryIsCleared()
        {
            for (var i = 0; i < 5; i++) Attack(Above);

            _strategy.ResetRound();

            Assert.That(_strategy.SamplesSeen, Is.EqualTo(0));
            Assert.That(Attack(Above).ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(_strategy.LastPrediction, Is.Null);
        }

        [Test]
        public void GivenSameInputs_FirstThreeDecisionsMatchDirectStrategy()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var direct = new DirectDefenseStrategy(DefenseMapping.MvpDefault, decision);
            for (var i = 0; i < 3; i++)
            {
                var attack = new AttackEvent(100 + i, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0);
                var a = _strategy.Decide(attack);
                var d = direct.Decide(attack);
                Assert.That(a.Action, Is.EqualTo(d.Action));
                Assert.That(a.ReactionDelayMs, Is.EqualTo(d.ReactionDelayMs));
            }
        }

        private AdaptiveDefenseStrategy CreateWithClock(FakeClock clock)
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var adaptation = new AdaptationConfig(8, 3, 0.4f, Prepared, 0.8f, 0.6f, 0.4f,
                rampDurationMs: 1000, rampStartFraction: 0.5f,
                lockdownWindowCount: 0, lockdownStreak: 0);
            return new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, adaptation, clock);
        }

        private int CountPrepared(AdaptiveDefenseStrategy strategy, int attacks)
        {
            var prepared = 0;
            for (var i = 0; i < attacks; i++)
            {
                var attack = new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0);
                strategy.Decide(attack);
                if (strategy.LastWasPrepared) prepared++;
            }
            return prepared;
        }

        [Test]
        public void GivenClock_CapRampsFromHalfToFullAndNeverExceedsMax()
        {
            var clock = new FakeClock();
            var strategy = CreateWithClock(clock);

            Assert.That(strategy.CurrentMaxPreparedRatio(), Is.EqualTo(0.4f).Within(1e-4f));
            clock.NowMs = 500;
            Assert.That(strategy.CurrentMaxPreparedRatio(), Is.EqualTo(0.6f).Within(1e-4f));
            clock.NowMs = 1000;
            Assert.That(strategy.CurrentMaxPreparedRatio(), Is.EqualTo(0.8f).Within(1e-4f));
            clock.NowMs = 999999;
            Assert.That(strategy.CurrentMaxPreparedRatio(), Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        public void GivenEarlyRound_PreparedRatioIsLowerThanLateRound()
        {
            var earlyClock = new FakeClock();
            var early = CreateWithClock(earlyClock);
            var lateClock = new FakeClock();
            var late = CreateWithClock(lateClock);
            lateClock.NowMs = 5000;

            var earlyPrepared = CountPrepared(early, 30);
            var latePrepared = CountPrepared(late, 30);

            Assert.That(earlyPrepared, Is.LessThan(latePrepared));
            Assert.That(earlyPrepared / 30f, Is.LessThanOrEqualTo(0.4f + 1e-4f));
            Assert.That(latePrepared / 30f, Is.LessThanOrEqualTo(0.8f + 1e-4f));
        }

        [Test]
        public void GivenResetRound_RampRestartsFromRoundStart()
        {
            var clock = new FakeClock();
            var strategy = CreateWithClock(clock);
            clock.NowMs = 5000;

            strategy.ResetRound();

            Assert.That(strategy.CurrentMaxPreparedRatio(), Is.EqualTo(0.4f).Within(1e-4f));
        }

        [Test]
        public void GivenNoClock_CapIsFullFromTheStart()
        {
            Assert.That(_strategy.CurrentMaxPreparedRatio(), Is.EqualTo(AdaptationConfig.Default.MaxPreparedRatio));
        }

        [Test]
        public void Observe_WritesMemoryWithoutDecidingOrCountingPrepared()
        {
            for (var i = 0; i < 3; i++)
                _strategy.Observe(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));

            Assert.That(_strategy.SamplesSeen, Is.EqualTo(3));
            Assert.That(_strategy.LastWasPrepared, Is.False);
            // Gözlenenler tahmine girer; ama hazırlıklı sayaç 0 olduğundan ilk karar oran kuralına takılır.
            Assert.That(Attack(Above).ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(_strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(_strategy.SamplesSeen, Is.EqualTo(4));
        }

        [Test]
        public void Decide_RecordsAttackExactlyOnce()
        {
            Attack(Above);
            Assert.That(_strategy.SamplesSeen, Is.EqualTo(1));
        }

        [Test]
        public void GivenExponentialDecay_RecentDirectionOvertakesOlderHabitFaster()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var equalConfig = new AdaptationConfig(8, 3, 0.4f, Prepared, 0.8f, 1.0f, 0f,
                decayFactor: 1.0f, hitWeight: 0f);
            var decayedConfig = new AdaptationConfig(8, 3, 0.4f, Prepared, 0.8f, 1.0f, 0f,
                decayFactor: 0.5f, hitWeight: 0f);
            var equalStrategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, equalConfig);
            var decayedStrategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, decayedConfig);

            var angles = new[] { Above, Above, Above, Right, Right };
            foreach (var angle in angles)
            {
                var attack = new AttackEvent(_nextId++, AttackPhase.Started, (angle + 180f) % 360f, angle, 0.7f, 0.9f, 0, 0, 0);
                equalStrategy.Decide(attack);
                decayedStrategy.Decide(attack);
            }

            Assert.That(equalStrategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(decayedStrategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.East));
        }

        [Test]
        public void GivenHitHistory_HitSectorWinsTieAndBlockedDoesNotOverride()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(8, 3, 0.4f, Prepared, 1.0f, 0.6f, 0f,
                decayFactor: 1.0f, hitWeight: 0.35f);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);

            foreach (var angle in new[] { Above, Right, Above, Right })
            {
                var attack = new AttackEvent(_nextId++, AttackPhase.Started, (angle + 180f) % 360f, angle, 0.7f, 0.9f, 0, 0, 0);
                strategy.Decide(attack);
            }

            strategy.ObserveOutcome(AttackDirectionSector.North, CombatOutcome.Hit);
            strategy.ObserveOutcome(AttackDirectionSector.East, CombatOutcome.Blocked);

            Assert.That(strategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.North));
            var next = new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0);
            strategy.Decide(next);
            Assert.That(strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.North));
        }

        [Test]
        public void GivenMaxConsecutivePrepared_FourthConsecutiveIsNormalAndResetsCounter()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(8, 3, 0.4f, Prepared, 1.0f, 0.6f, 0.4f,
                maxConsecutivePrepared: 3, lockdownWindowCount: 0, lockdownStreak: 0);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);

            for (var i = 0; i < 3; i++)
                strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));

            for (var expected = 1; expected <= 3; expected++)
            {
                var cmd = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));
                Assert.That(cmd.ReactionDelayMs, Is.EqualTo(Prepared));
                Assert.That(strategy.ConsecutivePrepared, Is.EqualTo(expected));
            }

            var forcedNormal = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));
            Assert.That(forcedNormal.ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(strategy.LastWasPrepared, Is.False);
            Assert.That(strategy.ConsecutivePrepared, Is.EqualTo(0));

            var resumed = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));
            Assert.That(resumed.ReactionDelayMs, Is.EqualTo(Prepared));
            Assert.That(strategy.ConsecutivePrepared, Is.EqualTo(1));
        }

        [Test]
        public void GivenSteadyTempoThenPause_RhythmBreakCancelsPreparation()
        {
            var clock = new FakeClock();
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(8, 3, 0.4f, Prepared, 1.0f, 0.6f, 0.4f,
                maxConsecutivePrepared: 0, rhythmBreakMultiplier: 1.8f,
                lockdownWindowCount: 0, lockdownStreak: 0);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config, clock);

            long[] times = { 0, 500, 1000, 1500 };
            DefenseCommand lastSteady = null;
            foreach (var t in times)
            {
                clock.NowMs = t;
                lastSteady = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, t, t, 0));
            }

            Assert.That(lastSteady.ReactionDelayMs, Is.EqualTo(Prepared));
            Assert.That(strategy.LastRhythmBroken, Is.False);

            // 1500 ms bekleme > 500 * 1.8 (900 ms) → ritim bozulur, hazırlık iptal.
            clock.NowMs = 3000;
            var feint = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 3000, 3000, 0));
            Assert.That(feint.ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(strategy.LastWasPrepared, Is.False);
            Assert.That(strategy.LastRhythmBroken, Is.True);

            strategy.ResetRound();
            Assert.That(strategy.LastRhythmBroken, Is.False);
        }

        [Test]
        public void GivenEnoughSamples_AnticipatedSectorAndActionUpdateAndClearOnReset()
        {
            Assert.That(_strategy.AnticipatedSector, Is.Null);
            Assert.That(_strategy.AnticipatedAction, Is.Null);

            Attack(Above);
            Attack(Above);
            Assert.That(_strategy.AnticipatedSector, Is.Null);
            Assert.That(_strategy.AnticipatedAction, Is.Null);

            Attack(Above);
            Assert.That(_strategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(_strategy.AnticipatedAction, Is.EqualTo(DefenseMapping.MvpDefault.ActionFor(AttackDirectionSector.North)));

            _strategy.ResetRound();
            Assert.That(_strategy.AnticipatedSector, Is.Null);
            Assert.That(_strategy.AnticipatedAction, Is.Null);
            Assert.That(_strategy.ConsecutivePrepared, Is.EqualTo(0));
        }

        [Test]
        public void GivenInvalidNewAdaptationParameters_ConfigThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, decayFactor: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, decayFactor: 1.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, hitWeight: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, maxConsecutivePrepared: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, rhythmBreakMultiplier: -0.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, lockdownWindowCount: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, lockdownStreak: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AdaptationConfig(8, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f, dodgeSpeedThreshold: 1.1f));
        }

        [Test]
        public void GivenFourConsecutiveSameDirection_SectorLocksAndSubsequentAttacksAreAlwaysPrepared()
        {
            var clock = new FakeClock();
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.5f, 0.6f, 0.4f,
                maxConsecutivePrepared: 2, rhythmBreakMultiplier: 1.8f,
                lockdownWindowCount: 5, lockdownStreak: 4);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config, clock);

            for (var i = 0; i < 4; i++)
            {
                clock.NowMs = i * 500;
                strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 90f, Below, 0.7f, 0.9f, clock.NowMs, clock.NowMs, 0));
            }

            Assert.That(strategy.LockedSector, Is.EqualTo(AttackDirectionSector.South));
            Assert.That(strategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.South));
            Assert.That(strategy.AnticipatedAction, Is.EqualTo(DefenseAction.Dodge));

            // Kilitliyken sonraki 16 saldırı (ritim bozacak bekleme dahil) %100 hazırlıklı olmalı.
            for (var i = 0; i < 16; i++)
            {
                clock.NowMs += i == 5 ? 3000 : 500;
                var cmd = strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 90f, Below, 0.7f, 0.9f, clock.NowMs, clock.NowMs, 0));
                Assert.That(cmd.ReactionDelayMs, Is.EqualTo(Prepared));
                Assert.That(cmd.Action, Is.EqualTo(DefenseAction.Dodge));
                Assert.That(strategy.LastWasPrepared, Is.True);
                Assert.That(strategy.LastRhythmBroken, Is.False);
                Assert.That(strategy.LastPrediction, Is.EqualTo(AttackDirectionSector.South));
                Assert.That(strategy.LastPredictionShare, Is.EqualTo(1f));
            }
        }

        [Test]
        public void GivenFiveInLastTenWithoutStreak_SectorLocksByWindowCount()
        {
            // Hiç 4 arka arkaya olmadan son 10'da 5 kez Above (North).
            float[] sequence = { Above, Right, Above, Left, Above, Below, Above, Right, Above };
            foreach (var angle in sequence)
                Attack(angle);

            Assert.That(_strategy.LockedSector, Is.EqualTo(AttackDirectionSector.North));
            Assert.That(_strategy.AnticipatedSector, Is.EqualTo(AttackDirectionSector.North));
        }

        [Test]
        public void GivenLockedSector_AttackFromDifferentSectorIsNormalAndHittable()
        {
            for (var i = 0; i < 4; i++) Attack(Above);
            Assert.That(_strategy.LockedSector, Is.EqualTo(AttackDirectionSector.North));

            var cmd = Attack(Right);

            Assert.That(cmd.ReactionDelayMs, Is.EqualTo(Normal));
            Assert.That(_strategy.LastWasPrepared, Is.False);
        }

        [Test]
        public void GivenLockedSector_VaryingDirectionsDropCountBelowThresholdAndUnlock()
        {
            // 5 Above ile kilit açılır.
            for (var i = 0; i < 5; i++) Attack(Above);
            Assert.That(_strategy.LockedSector, Is.EqualTo(AttackDirectionSector.North));

            // 6 farklı yön saldırısı: pencere boyutu 10 olduğu için en eski 1 Above düşer → Above 4'e iner;
            // diğer sektörlerin hiçbiri 4 seriye ya da 5 sayıya ulaşmaz → kilit çözülür.
            float[] varied = { Right, Left, Below, Right, Left, Below };
            foreach (var angle in varied)
                Attack(angle);

            Assert.That(_strategy.LockedSector, Is.Null);
        }

        [Test]
        public void GivenLockdownDisabled_SectorNeverLocks()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f,
                lockdownWindowCount: 0, lockdownStreak: 0);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);

            for (var i = 0; i < 10; i++)
                strategy.Decide(new AttackEvent(_nextId++, AttackPhase.Started, 270f, Above, 0.7f, 0.9f, 0, 0, 0));

            Assert.That(strategy.LockedSector, Is.Null);
        }

        [Test]
        public void GivenLockedSector_ResetRoundClearsLock()
        {
            for (var i = 0; i < 4; i++) Attack(Above);
            Assert.That(_strategy.LockedSector, Is.EqualTo(AttackDirectionSector.North));

            _strategy.ResetRound();

            Assert.That(_strategy.LockedSector, Is.Null);
        }

        [TestCase(Above)]
        [TestCase(Right)]
        public void GivenFastAttackAtOrAboveThreshold_ActionIsDodgeRegardlessOfSector(float angle)
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f,
                dodgeSpeedThreshold: 0.85f);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);
            var fast = new AttackEvent(_nextId++, AttackPhase.Started, (angle + 180f) % 360f, angle, 0.9f, 0.9f, 0, 0, 0);

            var cmd = strategy.Decide(fast);

            Assert.That(cmd.Action, Is.EqualTo(DefenseAction.Dodge));
        }

        [Test]
        public void GivenAttackBelowDodgeSpeedThreshold_UsesNormalMapping()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f,
                dodgeSpeedThreshold: 0.85f);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);
            var normal = new AttackEvent(_nextId++, AttackPhase.Started, 180f, Right, 0.8f, 0.9f, 0, 0, 0);

            var cmd = strategy.Decide(normal);

            Assert.That(cmd.Action, Is.EqualTo(DefenseAction.GuardLeft));
        }

        [Test]
        public void GivenDodgeSpeedThresholdDisabled_MaxSpeedStillUsesMapping()
        {
            var decision = new DecisionConfig(0.5f, Normal, 300);
            var config = new AdaptationConfig(10, 3, 0.4f, Prepared, 0.75f, 0.6f, 0.4f,
                dodgeSpeedThreshold: 0f);
            var strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, decision, config);

            var maxSpeed = new AttackEvent(_nextId++, AttackPhase.Started, 180f, Right, 1.0f, 0.9f, 0, 0, 0);
            var cmd = strategy.Decide(maxSpeed);

            Assert.That(cmd.Action, Is.EqualTo(DefenseAction.GuardLeft));
        }
    }
}
