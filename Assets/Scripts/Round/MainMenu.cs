using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public class MainMenu : MonoBehaviour
    {
        private const string Blocker = "main_menu";
        private const float ColumnX = 330f;

        public RoundManager round;
        public Key menuKey = Key.Escape;

        private GameObject _root;
        private CanvasGroup _canvasGroup;
        private GameObject _leftColumn;
        private SettingsPanel _settingsPanel;
        private CareerCard _careerCard;
        private Text _connectionText;
        private Image _connectionDot;
        private MenuButton _quitButton;
        private PhoneReceiver _receiver;
        private ArenaCameraDirector _cameraDirector;
        private PhoneSetupScreen _phoneSetup;
        private TutorialScreen _tutorial;
        private float _nextStatusPoll;
        private float _quitConfirmUntil;
        private bool _started;
        private bool _transitioning;
        private bool _phoneAligned;

        public bool IsOpen { get; private set; }

        private bool HasPhone => _receiver != null && _receiver.HasRealPhone;

        private void Awake()
        {
            CombatInputGate.Ensure(gameObject);
            CombatInputGate.Suspend(Blocker);
            ArenaCameraDirector.Ensure(gameObject);
            SwordPointer.Ensure(gameObject);
            LinkQualityNotice.Ensure(gameObject);
            _phoneSetup = PhoneSetupScreen.Ensure(gameObject);
            _tutorial = TutorialScreen.Ensure(gameObject);
        }

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            GamePreferences.EnsureLoaded();
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _cameraDirector = ArenaCameraDirector.Ensure(gameObject);
            HideDebugOverlays();
            HudStyle.EnsureEventSystem();
            Build();
            Open();
            _started = true;
        }

        private void Update()
        {
            if (IsOpen && Time.unscaledTime >= _nextStatusPoll)
            {
                _nextStatusPoll = Time.unscaledTime + 0.25f;
                RefreshConnection();
            }

            if (_canvasGroup != null)
            {
                var target = IsOpen ? 1f : 0f;
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, target, 6f * Time.unscaledDeltaTime);
                _canvasGroup.blocksRaycasts = IsOpen;
                _canvasGroup.interactable = IsOpen;
                if (!IsOpen && _canvasGroup.alpha <= 0.001f && _root != null && _root.activeSelf)
                    _root.SetActive(false);
            }

            if (IsOpen)
            {
                UpdateOpen();
                return;
            }

            if (!_transitioning && round != null && round.Model != null && round.Model.State == RoundState.Finished
                && round.Model.Outcome == RoundOutcome.Defeated && Pressed(menuKey))
            {
                round.ReturnToMenu();
                Open();
            }
        }

        private void UpdateOpen()
        {
            if (_quitConfirmUntil > 0f && Time.unscaledTime >= _quitConfirmUntil) ResetQuitConfirm();
            if (_phoneSetup.IsOpen || _phoneSetup.ClosedFrame == Time.frameCount) return;

            // Telefon kendiliğinden bağlandıysa düğme aratmadan hizalamaya geç.
            if (!HasPhone) _phoneAligned = false;
            else if (!_phoneAligned)
            {
                OpenPhoneSetup(null);
                return;
            }

            var inSettings = _settingsPanel != null && _settingsPanel.IsOpen;
            if (inSettings && Pressed(menuKey)) _settingsPanel.Close(true);
            else if (!inSettings && Pressed(Key.Enter)) Play();
        }

        private static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        public void Open()
        {
            _transitioning = false;
            CombatInputGate.Suspend(Blocker);
            IsOpen = true;
            if (_root != null) _root.SetActive(true);
            if (_canvasGroup != null && _canvasGroup.alpha < 0.01f) _canvasGroup.alpha = 0.01f;
            if (_leftColumn != null) _leftColumn.SetActive(true);
            if (_settingsPanel != null) _settingsPanel.Close(false);
            ResetQuitConfirm();
            _careerCard.Refresh();
            RefreshConnection();
            if (_cameraDirector == null) _cameraDirector = ArenaCameraDirector.Ensure(gameObject);
            if (_cameraDirector != null)
            {
                if (_started) _cameraDirector.ReturnToOrbit();
                else _cameraDirector.EnterOrbitImmediate();
            }
        }

        private static void HideDebugOverlays()
        {
            var phoneDebug = FindAnyObjectByType<PhoneDebugHud>();
            if (phoneDebug != null) phoneDebug.visible = false;
            var combatDebug = FindAnyObjectByType<CombatDebugView>();
            if (combatDebug != null) combatDebug.visible = false;
        }

        private void Play() => EnterArena(!UiPreferences.TutorialSeen);

        private void PlayTutorial() => EnterArena(true);

        private void EnterArena(bool withTutorial)
        {
            if (_transitioning || _phoneSetup.IsOpen) return;
            // Elinde kılıç olmayan oyuncuyu arenaya sokma: önce telefon ya da fare.
            if (!HasPhone && !CombatInputGate.IsFakePhoneActiveOrRestorable)
            {
                OpenPhoneSetup(() => EnterArena(withTutorial));
                return;
            }

            IsOpen = false;
            _transitioning = true;
            if (_settingsPanel != null) _settingsPanel.Close(false);
            RoundAudio.PlayCameraSwoop();
            System.Action arrived = withTutorial ? StartTutorial : StartGame;
            if (_cameraDirector != null) _cameraDirector.BeginDescent(arrived);
            else arrived();
        }

        private void StartGame()
        {
            _transitioning = false;
            round.StartNewGame();
            CombatInputGate.Release(Blocker);
        }

        private void StartTutorial()
        {
            CombatInputGate.Release(Blocker);
            _tutorial.Open(result =>
            {
                if (result == TutorialResult.PhoneLost)
                {
                    Open();
                    OpenPhoneSetup(() => EnterArena(true));
                    return;
                }
                UiPreferences.MarkTutorialSeen();
                StartGame();
            });
        }

        /// <param name="next">Oyuncu hazır olunca yapılacak iş; sadece hizalama içinse null.</param>
        private void OpenPhoneSetup(System.Action next)
        {
            _phoneSetup.Open(result =>
            {
                // Hizalamayı geçtiyse de tekrar tekrar açma.
                _phoneAligned = HasPhone;
                if (result == PhoneSetupResult.UseMouse) CombatInputGate.SetFakePhone(true);
                RefreshConnection();
                if (result != PhoneSetupResult.Cancelled) next?.Invoke();
            });
        }

        private void OpenSettings()
        {
            if (_leftColumn != null) _leftColumn.SetActive(false);
            if (_settingsPanel != null) _settingsPanel.Open();
        }

        private void OnSettingsClosed()
        {
            if (IsOpen && _leftColumn != null) _leftColumn.SetActive(true);
            _careerCard.Refresh();
            RefreshConnection();
        }

        private void RefreshConnection()
        {
            if (_connectionText == null || _connectionDot == null) return;
            if (HasPhone)
            {
                // Telefon oyundan önce yayına başladıysa adını bilmeyiz.
                var phone = _receiver.DeviceName == "-" ? "Telefon" : _receiver.DeviceName;
                var hint = UiPreferences.SwordPointer ? "Seçmek için kılıcını düğmede tut" : "Seçmek için fareyi kullan";
                _connectionText.text = $"{phone} bağlı\n{hint}";
                _connectionDot.color = UiKit.Good;
            }
            else if (CombatInputGate.IsFakePhoneActiveOrRestorable)
            {
                _connectionText.text = "Fareyle oynuyorsun\nTelefon için Kalibrasyon'a bas";
                _connectionDot.color = UiKit.Warn;
            }
            else
            {
                _connectionText.text = "Telefon bağlı değil\nBağlamak için Kalibrasyon'a bas";
                _connectionDot.color = UiKit.Bad;
            }
        }

        private void QuitClicked()
        {
            if (_quitConfirmUntil <= Time.unscaledTime)
            {
                _quitConfirmUntil = Time.unscaledTime + 4f;
                _quitButton.SetLabel("Emin misin?");
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ResetQuitConfirm()
        {
            _quitConfirmUntil = 0f;
            if (_quitButton != null) _quitButton.SetLabel("Çıkış");
        }

        private void Build()
        {
            var canvasRect = UiKit.MakeCanvas(transform, "MainMenu Canvas", 30, out _canvasGroup);
            _root = canvasRect.gameObject;

            var vignette = HudStyle.MakeImage(canvasRect, "LeftVignette", HudStyle.LeftVignette, new Color(1f, 1f, 1f, 0.84f));
            vignette.raycastTarget = true;
            HudStyle.Stretch(vignette.rectTransform);

            var leftCol = HudStyle.MakeRect(canvasRect, "LeftColumn");
            HudStyle.Stretch(leftCol);
            _leftColumn = leftCol.gameObject;

            BuildLeftColumn(leftCol);
            _careerCard = CareerCard.Create(leftCol);
            _settingsPanel = SettingsPanel.Create(canvasRect, OnSettingsClosed);
        }

        private void BuildLeftColumn(RectTransform column)
        {
            var topLeft = new Vector2(0f, 1f);
            var logo = HudStyle.MakeSprite(column, "Logo", "logo_gyroslash");
            HudStyle.Place(logo.rectTransform, topLeft, UiKit.Center, new Vector2(ColumnX, -165f), Vector2.zero);
            HudStyle.FitWidth(logo.rectTransform, logo.sprite, 380f);

            AddButton(column, "PlayButton", -405f, 440f, "Düelloya Başla", 44, Play);
            AddButton(column, "CalibrateButton", -533f, 350f, "Kalibrasyon", 34, () => OpenPhoneSetup(null));
            AddButton(column, "TutorialButton", -640f, 350f, "Eğitim", 34, PlayTutorial);
            AddButton(column, "SettingsButton", -747f, 350f, "Ayarlar", 34, OpenSettings);
            _quitButton = AddButton(column, "QuitButton", -854f, 350f, "Çıkış", 34, QuitClicked);

            var status = HudStyle.MakeRect(column, "Status");
            HudStyle.Place(status, Vector2.zero, UiKit.Center, new Vector2(ColumnX, 88f), new Vector2(560f, 90f));
            _connectionDot = HudStyle.MakeImage(status, "Dot", UiKit.Disc, Color.white);
            HudStyle.Place(_connectionDot.rectTransform, new Vector2(0f, 0.5f), UiKit.Center, new Vector2(22f, 18f), new Vector2(26f, 26f));
            _connectionText = UiKit.Label(status, "ConnectionText", string.Empty, 28, HudStyle.WitcherBone, new Vector2(0f, 0.5f), new Vector2(308f, 0f), new Vector2(510f, 86f), TextAnchor.MiddleLeft);
        }

        private static MenuButton AddButton(RectTransform parent, string name, float y, float width, string label, int size, System.Action clicked)
        {
            return UiKit.Button(parent, name, new Vector2(0f, 1f), new Vector2(ColumnX, y), width, label, size, clicked);
        }
    }
}
