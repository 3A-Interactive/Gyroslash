using System;
using Gyroslash.Story;
using UnityEngine;

namespace Gyroslash.Round
{
    public enum FlowState
    {
        Menu,
        /// <summary>Kasaba açık. Üstünde hikâye sahnesi olabilir, bkz. GameFlow.TownBusy.</summary>
        Town,
        /// <summary>Kamera arenaya iniyor ya da dövüş sürüyor.</summary>
        Fight,
        /// <summary>Dövüş kazanıldı, sonuç ekranı açık.</summary>
        Result,
        GameOver,
        /// <summary>Hikâye bitti, kapanış ekranı açık.</summary>
        Epilogue
    }

    /// <summary>
    /// Menü, kasaba ve dövüş arasındaki geçişler. Kurallar StoryGame'de, kayıt StorySession'da.
    /// Kasaba ekranı TownOpened/TownClosed dinler; dövüşe EnterFight, menüye ReturnToMenu ile çıkar.
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        private RoundManager _round;
        private ArenaCameraDirector _camera;
        private FightReport _report;
        private bool _queueShown;

        public FlowState State { get; private set; }
        /// <summary>Kasabanın üstünde sahne ya da yetenek seçimi açık; kasaba girdi almamalı.</summary>
        public bool TownBusy { get; private set; }
        public FightDefinition CurrentFight { get; private set; }
        /// <summary>Son biten dövüşün hikâyeye etkisi.</summary>
        public FightOutcome LastOutcome { get; private set; }

        public event Action<FlowState> StateChanged;
        /// <summary>Kasaba görünsün. Sahne varsa üstüne açılır (TownBusy).</summary>
        public event Action TownOpened;
        /// <summary>Kasaba gizlensin; arena ya da menü geliyor.</summary>
        public event Action TownClosed;
        /// <summary>Sahneler ve seçimler bitti, kasaba girdi alabilir.</summary>
        public event Action TownReady;
        /// <summary>Hikâye sahnesi oynasın; bitince FinishScene çağrılır.</summary>
        public event Action<StoryScene> SceneRequested;
        /// <summary>Patron sonrası yetenek seçilsin; seçilince FinishPerk çağrılır.</summary>
        public event Action PerkRequested;
        public event Action<FightOutcome> FightWon;
        /// <summary>Oyuncu öldü. RetryFromCheckpoint son uykuya döndürür.</summary>
        public event Action PlayerDied;

        public static GameFlow Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<GameFlow>();
            return existing != null ? existing : host.AddComponent<GameFlow>();
        }

        private void Awake()
        {
            _round = FindAnyObjectByType<RoundManager>();
            _round.FightEnded += OnFightEnded;
            _round.HealthChanged += OnHealthChanged;
            _round.PlayerStruck += OnPlayerStruck;
            _round.SpecialHitTriggered += OnSpecialHit;
        }

        private void OnDestroy()
        {
            if (_round == null) return;
            _round.FightEnded -= OnFightEnded;
            _round.HealthChanged -= OnHealthChanged;
            _round.PlayerStruck -= OnPlayerStruck;
            _round.SpecialHitTriggered -= OnSpecialHit;
        }

        // ---- Menüden

        public void StartNewStory()
        {
            StorySession.StartNew();
            OpenTown();
        }

        public void ContinueStory() => OpenTown();

        /// <summary>Biten hikâyeden sonra aynı ekipmanla daha zor tur.</summary>
        public void StartNextCycle()
        {
            StorySession.StartNextCycle();
            OpenTown();
        }

        public void ReturnToMenu()
        {
            var wasTown = State == FlowState.Town;
            _round.ReturnToMenu();
            CurrentFight = null;
            TownBusy = false;
            SetState(FlowState.Menu);
            if (wasTown) TownClosed?.Invoke();
        }

        // ---- Kasaba

        /// <summary>Kasabayı açar; bekleyen sahneleri ve yetenek seçimini sırayla gösterir.</summary>
        public void OpenTown()
        {
            if (State == FlowState.Town) return;
            _round.ReturnToMenu();
            CurrentFight = null;
            _queueShown = false;
            SetState(FlowState.Town);
            TownOpened?.Invoke();
            StepQueue();
        }

        public void FinishScene(StoryScene scene, string choiceId = null)
        {
            StorySession.Current.CompleteScene(scene, choiceId);
            StepQueue();
        }

        public void FinishPerk(PerkId id)
        {
            StorySession.Current.TakePerk(id);
            StepQueue();
        }

        private void StepQueue()
        {
            var story = StorySession.Current;
            var scene = story.PendingScene;
            TownBusy = true;
            if (scene != null && SceneRequested != null)
            {
                _queueShown = true;
                SceneRequested(scene);
                return;
            }
            if (story.Data.pendingPerks > 0 && PerkRequested != null)
            {
                _queueShown = true;
                PerkRequested();
                return;
            }

            // Bölüm başı: ölünce buradan da dönülebilsin, seçimler tekrar sorulmasın.
            if (_queueShown) StorySession.SaveCheckpoint();
            TownBusy = false;
            if (story.IsFinished)
            {
                SetState(FlowState.Epilogue);
                TownClosed?.Invoke();
                return;
            }
            TownReady?.Invoke();
        }

        // ---- Dövüş

        /// <summary>StoryGame.StoryFight ya da StoryGame.SparringFight ile çağrılır. Kasabayı kapatıp arenaya iner.</summary>
        public bool EnterFight(FightDefinition fight)
        {
            if (fight == null || State != FlowState.Town || TownBusy) return false;
            CurrentFight = fight;
            SetState(FlowState.Fight);
            TownClosed?.Invoke();
            RoundAudio.PlayCameraSwoop();
            _camera = ArenaCameraDirector.Ensure(gameObject);
            _camera.EnterOrbitImmediate();
            _camera.BeginDescent(BeginFight);
            return true;
        }

        private void BeginFight()
        {
            if (State != FlowState.Fight) return;
            var story = StorySession.Current;
            _report = default;
            _round.PlayerStats = StoryPlan.StatsOf(story.Fighter);
            _round.StartFight(StoryPlan.For(story, CurrentFight, _round.settings), story.Data.perks);
        }

        /// <summary>Dövüşten kaçar: ödül yok, yaralar kalır, dövüş yerinde bekler.</summary>
        public void Flee()
        {
            if (State != FlowState.Fight) return;
            if (_round.Model.State == RoundState.Running) StorySession.Current.Flee(_round.Player.Health);
            OpenTown();
        }

        /// <summary>Ölünce: son uykuya döner ve kasabayı açar.</summary>
        public void RetryFromCheckpoint()
        {
            if (State != FlowState.GameOver) return;
            OpenTown();
        }

        private void OnHealthChanged(int health, int delta)
        {
            if (delta < 0) _report.DamageTaken -= delta;
        }

        private void OnPlayerStruck(StrikeReport strike)
        {
            if (strike.Result == StrikeResult.PerfectParried) _report.PerfectParries++;
        }

        private void OnSpecialHit(bool power, bool guardBreak)
        {
            if (power) _report.PowerHits++;
            if (guardBreak) _report.GuardBreaks++;
        }

        private void OnFightEnded(FightResult result)
        {
            if (State != FlowState.Fight) return;
            if (!result.Won)
            {
                // Ölüm hemen kaydedilir; oyunu kapatmak dövüşü geri almaz.
                StorySession.LoadCheckpoint();
                SetState(FlowState.GameOver);
                PlayerDied?.Invoke();
                return;
            }

            _report.Won = true;
            _report.HealthLeft = result.Health;
            _report.Defeats = result.Defeats;
            _report.Parries = _round.Model.Parries;
            _report.BestCombo = _round.Model.BestCombo;
            LastOutcome = StorySession.Current.CompleteFight(CurrentFight, _report);
            SetState(FlowState.Result);
            FightWon?.Invoke(LastOutcome);
        }

        private void SetState(FlowState state)
        {
            State = state;
            Debug.Log($"[GameFlow] {state}");
            StateChanged?.Invoke(state);
        }
    }
}
