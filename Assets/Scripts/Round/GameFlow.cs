using System;
using Gyroslash.Phone;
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
        /// <summary>Kasabadan eğitime girildi.</summary>
        Training,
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
        /// <summary>Dövüş ve eğitim dışında kılıç girdisini kapatan neden.</summary>
        public const string Blocker = "flow";

        private RoundManager _round;
        private PhoneReceiver _receiver;
        private FightReport _report;
        private bool _queueShown;

        public FlowState State { get; private set; }
        /// <summary>Kasabanın üstünde sahne ya da yetenek seçimi açık; kasaba girdi almamalı.</summary>
        public bool TownBusy { get; private set; }
        public FightDefinition CurrentFight { get; private set; }
        /// <summary>Süren dövüşün o ana kadarki dökümü.</summary>
        public FightReport Report
        {
            get
            {
                var report = _report;
                report.Defeats = _round.Model.Defeats;
                report.Cuts = _round.Model.Cuts;
                report.FinisherCuts = _round.Model.FinisherCuts;
                report.PerfectFinishes = _round.Model.PerfectFinishes;
                report.BestCombo = _round.Model.BestCombo;
                return report;
            }
        }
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
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            CombatInputGate.Ensure(gameObject);
            CombatInputGate.Suspend(Blocker);
            _round.FightEnded += OnFightEnded;
            _round.HealthChanged += OnHealthChanged;
            _round.SpecialHitTriggered += OnSpecialHit;
        }

        /// <summary>Dövüşün ortasında kapatmak yaraları silmesin.</summary>
        private void OnApplicationQuit() => KeepWounds();

        private void OnDestroy()
        {
            if (_round == null) return;
            _round.FightEnded -= OnFightEnded;
            _round.HealthChanged -= OnHealthChanged;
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
            KeepWounds();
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
            if (StorySession.Current.IsFinished && StorySession.Current.PendingScene == null)
            {
                SetState(FlowState.Epilogue);
                return;
            }
            ArenaCameraDirector.Ensure(gameObject).EnterOrbitImmediate();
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

        /// <summary>Alınacak yetenek kalmadı.</summary>
        public void SkipPerk()
        {
            StorySession.Current.SkipPerk();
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
            if (TownOpened == null)
            {
                Debug.LogWarning("[GameFlow] Kasaba ekranı yok: ahırda uyuyup sıradaki dövüşe geçiliyor.");
                if (story.Health < story.MaxHealth) StorySession.Sleep(Bed.Stable);
                EnterFight(story.StoryFight);
                return;
            }
            TownReady?.Invoke();
        }

        // ---- Dövüş

        /// <summary>StoryGame.StoryFight ya da StoryGame.SparringFight ile çağrılır. Kasabayı kapatıp arenaya iner.</summary>
        public bool EnterFight(FightDefinition fight)
        {
            if (fight == null || State != FlowState.Town || TownBusy) return false;
            if (AskForSword(() => EnterFight(fight))) return true;
            CurrentFight = fight;
            // Kasaba daha ekrandayken: kamera arenaya dönünce karşıda yeni düşman olsun.
            _round.StageEnemy(fight.Enemies[0], fight.IsBoss);
            LeaveTownFor(FlowState.Fight, BeginFight);
            return true;
        }

        /// <summary>Eğitimi açar; bitince ya da atlanınca kasabaya döner. Şartı EnterFight ile aynı.</summary>
        public bool EnterTraining()
        {
            if (State != FlowState.Town || TownBusy) return false;
            if (AskForSword(() => EnterTraining())) return true;
            LeaveTownFor(FlowState.Training, () =>
            {
                CombatInputGate.Release(Blocker);
                TutorialScreen.Ensure(gameObject).Open(_ => OpenTown());
            });
            return true;
        }

        /// <summary>Elinde kılıç yoksa önce telefon ya da fare seçtirir. Ekran açıldıysa true.</summary>
        private bool AskForSword(Action next)
        {
            if ((_receiver != null && _receiver.HasRealPhone) || CombatInputGate.IsFakePhoneActiveOrRestorable) return false;
            TownBusy = true;
            PhoneSetupScreen.Ensure(gameObject).Open(result =>
            {
                TownBusy = false;
                if (result == PhoneSetupResult.UseMouse) CombatInputGate.SetFakePhone(true);
                if (result != PhoneSetupResult.Cancelled) next();
            });
            return true;
        }

        private void LeaveTownFor(FlowState state, Action arrived)
        {
            SetState(state);
            TownClosed?.Invoke();
            RoundAudio.PlayCameraSwoop();
            var director = ArenaCameraDirector.Ensure(gameObject);
            director.EnterOrbitImmediate();
            director.BeginDescent(() =>
            {
                if (State == state) arrived();
            });
        }

        private void BeginFight()
        {
            var story = StorySession.Current;
            _report = default;
            GamePreferences.ApplyTo(_round.settings);
            _round.PlayerStats = StoryPlan.StatsOf(story.Fighter);
            _round.StartFight(StoryPlan.For(story, CurrentFight, _round.settings), story.Data.perks);
            CombatInputGate.Release(Blocker);
        }

        private void KeepWounds()
        {
            if (State != FlowState.Fight || _round.Model.State != RoundState.Running) return;
            // Son şansın ortasında kaçmak ölümü silmesin.
            if (_round.Model.InLastStand) StorySession.LoadCheckpoint();
            else StorySession.Current.Flee(_round.Player.Health);
        }

        /// <summary>Dövüşten kaçar: ödül yok, yaralar kalır, dövüş yerinde bekler.</summary>
        public void Flee()
        {
            if (State != FlowState.Fight) return;
            KeepWounds();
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

            var report = Report;
            report.Won = true;
            report.HealthLeft = result.Health;
            LastOutcome = StorySession.Current.CompleteFight(CurrentFight, report);
            SetState(FlowState.Result);
            FightWon?.Invoke(LastOutcome);
        }

        private void SetState(FlowState state)
        {
            State = state;
            if (state != FlowState.Fight && state != FlowState.Training) CombatInputGate.Suspend(Blocker);
            Debug.Log($"[GameFlow] {state}");
            StateChanged?.Invoke(state);
        }
    }
}
