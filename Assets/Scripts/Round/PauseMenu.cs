using Gyroslash.Phone;
using Gyroslash.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Duraklatma. İki yoldan açılır: Esc ya da telefonun bağlantısının kopması.
    /// Devam edince dövüş hemen değil, 3-2-1'den sonra başlar; oyuncu kılıcını toparlasın.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private const string Blocker = "pause";
        private const float LostAfterMs = 1500f;
        private const float CountdownSeconds = 3f;

        public RoundManager round;
        public Key pauseKey = Key.Escape;

        private GameObject _root;
        private GameObject _panel;
        private GameObject _howTo;
        private CanvasGroup _group;
        private Image _dim;
        private Text _statusText;
        private Text _countdownText;
        private MenuButton _swordModeButton;
        private SettingsPanel _settings;
        private GameFlow _flow;
        private PhoneReceiver _receiver;
        private PhoneSetupScreen _phoneSetup;
        private bool _playingWithPhone;
        private float _resumeAt = -1f;
        private int _shownCount;
        private int _settingsClosedFrame = -1;

        /// <summary>Oyun duruyor mu? Geri sayım bitene kadar true kalır.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>Menü ekranı kaplıyor; geri sayım sayılmaz, orada göstergeler görünmeli.</summary>
        public bool CoversScreen => IsPaused && _resumeAt < 0f;

        private bool IsCountingDown => _resumeAt >= 0f;

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _flow = GameFlow.Ensure(gameObject);
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _phoneSetup = PhoneSetupScreen.Ensure(gameObject);
            HudStyle.EnsureEventSystem();
            Build();
            _root.SetActive(false);
        }

        private void Update()
        {
            if (IsPaused)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 8f * Time.unscaledDeltaTime);
                if (IsCountingDown) UpdateCountdown();
            }
            else
            {
                WatchPhone();
            }

            if (Keyboard.current != null && Keyboard.current[pauseKey].wasPressedThisFrame) OnPauseKey();
        }

        private void OnPauseKey()
        {
            // Aynı Esc hem alt ekranı kapatıp hem oyunu devam ettirmesin.
            if (_phoneSetup.IsOpen || _phoneSetup.ClosedFrame == Time.frameCount || _settingsClosedFrame == Time.frameCount) return;
            if (!IsPaused)
            {
                if (IsRunning) Pause();
            }
            else if (IsCountingDown) ShowPanel();
            else if (_settings.IsOpen) _settings.Close(true);
            else if (_howTo.activeSelf) ShowPanel();
            else Resume();
        }

        private bool IsRunning => round != null && round.Model != null && round.Model.State == RoundState.Running;

        /// <summary>Raunt sırasında telefon giderse oyunu durdurup yeniden bağlama ekranını açar.</summary>
        private void WatchPhone()
        {
            if (!IsRunning || _receiver == null || _receiver.LastSampleFromLocalhost)
            {
                _playingWithPhone = false;
                return;
            }
            if (_receiver.HasRealPhone) _playingWithPhone = true;
            if (!_playingWithPhone || _receiver.LastPacketAgeMs < LostAfterMs) return;

            _playingWithPhone = false;
            Pause();
            OpenPhoneSetup();
        }

        private void OnEnable() => GamePreferences.Changed += RefreshSwordMode;

        private void OnDisable()
        {
            GamePreferences.Changed -= RefreshSwordMode;
            if (IsPaused) Unpause();
        }

        private void RefreshSwordMode()
        {
            if (_swordModeButton != null) _swordModeButton.SetLabel($"Kılıç: {GamePreferences.SwordModeLabel()}");
        }

        private void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            CombatInputGate.Suspend(Blocker);
            var m = round.Model;
            var enemies = m.TargetDefeats > 1 ? $"  ·  Düşen {Mathf.Min(m.Defeats, m.TargetDefeats)}/{m.TargetDefeats}" : string.Empty;
            _statusText.text = $"{m.Plan.Title}{enemies}  ·  Can {m.Player.Health}/{m.Player.MaxHealth}{QuestLine()}";
            _root.SetActive(true);
            _group.alpha = 0.05f;
            ShowPanel();
        }

        private void ShowPanel()
        {
            _resumeAt = -1f;
            SwordPointer.SetHidden(Blocker, false);
            _countdownText.gameObject.SetActive(false);
            _howTo.SetActive(false);
            _panel.SetActive(true);
            _dim.color = HudStyle.WithAlpha(_dim.color, 0.90f);
        }

        private void Resume()
        {
            _panel.SetActive(false);
            _howTo.SetActive(false);
            _countdownText.gameObject.SetActive(true);
            _dim.color = HudStyle.WithAlpha(_dim.color, 0.25f);
            SwordPointer.SetHidden(Blocker, true);
            _shownCount = 0;
            _resumeAt = Time.unscaledTime + CountdownSeconds;
        }

        private void UpdateCountdown()
        {
            var left = _resumeAt - Time.unscaledTime;
            if (left <= 0f)
            {
                Unpause();
                return;
            }
            var count = Mathf.CeilToInt(left);
            if (count != _shownCount)
            {
                _shownCount = count;
                _countdownText.text = count.ToString();
                RoundAudio.PlayHover();
            }
            var fraction = left - Mathf.Floor(left);
            _countdownText.rectTransform.localScale = Vector3.one * (1f + 0.35f * fraction * fraction);
        }

        private void Unpause()
        {
            IsPaused = false;
            _resumeAt = -1f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SwordPointer.SetHidden(Blocker, false);
            if (_settings != null) _settings.Close(false);
            if (_root != null) _root.SetActive(false);
            CombatInputGate.Release(Blocker);
        }

        /// <summary>Dövüşten kaçar: ödül yok, yaralar kalır.</summary>
        private void Flee()
        {
            Unpause();
            _flow.Flee();
        }

        private void ReturnToMenu()
        {
            Unpause();
            _flow.ReturnToMenu();
        }

        private void OpenSettings()
        {
            _panel.SetActive(false);
            _settings.Open();
        }

        private void OnSettingsClosed()
        {
            _settingsClosedFrame = Time.frameCount;
            if (IsPaused) ShowPanel();
        }

        private void OpenPhoneSetup()
        {
            _panel.SetActive(false);
            _phoneSetup.Open(result =>
            {
                if (result == PhoneSetupResult.UseMouse) CombatInputGate.SetFakePhone(true);
                if (result == PhoneSetupResult.Cancelled) ShowPanel();
                else Resume();
            });
        }

        private void ShowHowTo()
        {
            _panel.SetActive(false);
            _howTo.SetActive(true);
        }

        /// <summary>Alınmış görevlerin bu dövüşteki hali; dövüş ekranında yazmaz, burada bakılır.</summary>
        private string QuestLine()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var state in StorySession.Current.Data.quests)
            {
                var quest = StoryContent.Quest(state.id);
                if (quest == null) continue;
                var progress = StoryGame.ProgressWith(quest, state.progress, _flow.Report);
                parts.Add(progress >= quest.Target ? $"{quest.Title}: tamam" : $"{quest.Title}: {progress}/{quest.Target}");
            }
            return parts.Count > 0 ? $"\n<size=30>{string.Join("  ·  ", parts)}</size>" : string.Empty;
        }

        private void Build()
        {
            var canvas = UiKit.MakeCanvas(transform, "PauseMenu Canvas", 20, out _group);
            _root = canvas.gameObject;
            _dim = UiKit.Dim(canvas, 0.94f);

            var panel = HudStyle.MakeRect(canvas, "Panel");
            HudStyle.Stretch(panel);
            panel.anchoredPosition = new Vector2(0f, -110f);
            _panel = panel.gameObject;
            UiKit.Label(panel, "Title", "Duraklatıldı", 84, HudStyle.WitcherBrightGold, UiKit.Center, new Vector2(0f, 370f), new Vector2(900f, 110f));
            _statusText = UiKit.Label(panel, "Status", string.Empty, 40, HudStyle.WitcherBone, UiKit.Center, new Vector2(0f, 274f), new Vector2(1500f, 100f));

            UiKit.Button(panel, "Devam", UiKit.Center, new Vector2(0f, 170f), 330f, "Devam Et", 38, Resume);
            AddPair(panel, 79f, "Kalibrasyon", OpenPhoneSetup, "Ayarlar", OpenSettings);
            _swordModeButton = AddPair(panel, -4f, "Nasıl Oynanır", ShowHowTo, string.Empty, GamePreferences.ToggleSwordMode);
            AddPair(panel, -87f, "Kasabaya Kaç", Flee, "Ana Menü", ReturnToMenu);
            RefreshSwordMode();

            _howTo = HowToCards.Create(canvas, ShowPanel).gameObject;
            _howTo.SetActive(false);

            _countdownText = UiKit.Label(canvas, "Countdown", string.Empty, 300, HudStyle.Gold, UiKit.Center, Vector2.zero, new Vector2(600f, 420f));
            HudStyle.AddOutline(_countdownText, UiKit.TextOutline, 6f);

            _settings = SettingsPanel.Create(canvas, OnSettingsClosed);
        }

        /// <returns>Sağdaki düğme.</returns>
        private static MenuButton AddPair(RectTransform parent, float y, string left, System.Action onLeft, string right, System.Action onRight)
        {
            UiKit.Button(parent, left, UiKit.Center, new Vector2(-148f, y), 280f, left, 32, onLeft);
            return UiKit.Button(parent, "Right", UiKit.Center, new Vector2(148f, y), 280f, right, 32, onRight);
        }
    }
}
