using System.Collections.Generic;
using Gyroslash.Combat;
using Gyroslash.Phone;
using Gyroslash.Story;
using Gyroslash.Town;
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
        private StoryCard _storyCard;
        private GameFlow _flow;
        private Text _connectionText;
        private Image _connectionDot;
        private readonly List<MenuButton> _buttons = new List<MenuButton>();
        private MenuButton _playButton;
        private MenuButton _newStoryButton;
        private MenuButton _quitButton;
        private MenuButton _confirming;
        private PhoneReceiver _receiver;
        private ArenaCameraDirector _cameraDirector;
        private PhoneSetupScreen _phoneSetup;
        private TutorialScreen _tutorial;
        private float _nextStatusPoll;
        private float _confirmUntil;
        private bool _started;
        private bool _transitioning;
        private GameObject _tutorialQuestion;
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
            _flow = GameFlow.Ensure(gameObject);
            _flow.StateChanged += OnFlow;
            FightResultScreen.Ensure(gameObject);
            TownScreen.Ensure(gameObject);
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

        private void OnDestroy()
        {
            if (_flow != null) _flow.StateChanged -= OnFlow;
        }

        private void OnFlow(FlowState state)
        {
            if (state == FlowState.Menu && !IsOpen) Open();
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

            if (IsOpen) UpdateOpen();
        }

        private void UpdateOpen()
        {
            if (_confirming != null && Time.unscaledTime >= _confirmUntil) ResetConfirm();
            if (_phoneSetup.IsOpen || _phoneSetup.ClosedFrame == Time.frameCount) return;

            // Telefon kendiliğinden bağlandıysa düğme aratmadan hizalamaya geç.
            if (!HasPhone) _phoneAligned = false;
            else if (!_phoneAligned)
            {
                OpenPhoneSetup(null);
                return;
            }

            var inSettings = _settingsPanel != null && _settingsPanel.IsOpen;
            if (_tutorialQuestion.activeSelf)
            {
                if (Pressed(menuKey)) CloseQuestion();
                else if (Pressed(Key.Enter)) StartNewStory(true);
                return;
            }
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
            if (_tutorialQuestion != null) _tutorialQuestion.SetActive(false);
            if (_settingsPanel != null) _settingsPanel.Close(false);
            ResetConfirm();
            RefreshButtons();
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

        private void Play()
        {
            if (StorySession.HasSave) EnterStory(_flow.ContinueStory);
            else AskForTutorial();
        }

        private void NewStoryClicked()
        {
            if (Confirmed(_newStoryButton)) AskForTutorial();
        }

        /// <summary>Yeni oyunda her seferinde sorulur.</summary>
        private void AskForTutorial()
        {
            if (_transitioning || _phoneSetup.IsOpen) return;
            _leftColumn.SetActive(false);
            _tutorialQuestion.SetActive(true);
        }

        private void CloseQuestion()
        {
            _tutorialQuestion.SetActive(false);
            _leftColumn.SetActive(true);
        }

        private void StartNewStory(bool withTutorial)
        {
            CloseQuestion();
            if (withTutorial) StartTutorial(() => EnterStory(_flow.StartNewStory));
            else EnterStory(_flow.StartNewStory);
        }

        private void EnterStory(System.Action start)
        {
            if (_transitioning || _phoneSetup.IsOpen) return;
            // Elinde kılıç olmayan oyuncuyu içeri sokma: önce telefon ya da fare.
            if (!HasPhone && !CombatInputGate.IsFakePhoneActiveOrRestorable)
            {
                OpenPhoneSetup(() => EnterStory(start));
                return;
            }
            Close();
            start();
            CombatInputGate.Release(Blocker);
        }

        private void Close()
        {
            IsOpen = false;
            if (_settingsPanel != null) _settingsPanel.Close(false);
        }

        /// <summary>Eğitim arenada geçer; bitince ya da atlanınca menüye dönülür.</summary>
        /// <param name="next">Eğitimden sonra yapılacak iş; menüde kalınacaksa null.</param>
        private void StartTutorial(System.Action next)
        {
            if (_transitioning || _phoneSetup.IsOpen) return;
            if (!HasPhone && !CombatInputGate.IsFakePhoneActiveOrRestorable)
            {
                OpenPhoneSetup(() => StartTutorial(next));
                return;
            }
            Close();
            _transitioning = true;
            RoundAudio.PlayCameraSwoop();
            _cameraDirector.BeginDescent(() =>
            {
                CombatInputGate.Release(Blocker);
                CombatInputGate.Release(GameFlow.Blocker);
                _tutorial.Open(result =>
                {
                    CombatInputGate.Suspend(GameFlow.Blocker);
                    Open();
                    if (result == TutorialResult.PhoneLost)
                    {
                        OpenPhoneSetup(() => StartTutorial(next));
                        return;
                    }
                    next?.Invoke();
                });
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
            RefreshButtons();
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

        /// <summary>İlk basış "Emin misin?" yazar, ikincisi onaylar.</summary>
        private bool Confirmed(MenuButton button)
        {
            if (_confirming == button)
            {
                ResetConfirm();
                return true;
            }
            ResetConfirm();
            _confirming = button;
            _confirmUntil = Time.unscaledTime + 4f;
            button.SetLabel("Emin misin?");
            return false;
        }

        private void QuitClicked()
        {
            if (!Confirmed(_quitButton)) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ResetConfirm()
        {
            _confirming = null;
            if (_quitButton != null) _quitButton.SetLabel("Çıkış");
            if (_newStoryButton != null) _newStoryButton.SetLabel("Yeni Hikâye");
        }

        /// <summary>Kayıt varsa "Yeni Hikâye" de görünür; düğmeler boşluk bırakmadan dizilir.</summary>
        private void RefreshButtons()
        {
            var hasSave = StorySession.HasSave;
            _playButton.SetLabel(hasSave ? "Devam Et" : "Hikâyeye Başla");
            _newStoryButton.gameObject.SetActive(hasSave);
            var y = -385f;
            foreach (var button in _buttons)
            {
                if (!button.gameObject.activeSelf) continue;
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = new Vector2(ColumnX, y);
                y -= button == _playButton ? 91f : 83f;
            }
            _storyCard.Refresh();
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
            _storyCard = StoryCard.Create(leftCol);
            _settingsPanel = SettingsPanel.Create(canvasRect, OnSettingsClosed);
            BuildTutorialQuestion(canvasRect);
        }

        private void BuildTutorialQuestion(RectTransform canvas)
        {
            var root = HudStyle.MakeRect(canvas, "TutorialQuestion");
            HudStyle.Stretch(root);
            _tutorialQuestion = root.gameObject;
            UiKit.Dim(root, 0.55f);
            var panel = UiKit.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(900f, 420f)).rectTransform;
            UiKit.Label(panel, "Title", "Eğitim ister misin?", 68, HudStyle.WitcherBrightGold, UiKit.Center, new Vector2(0f, 110f), new Vector2(820f, 90f));
            UiKit.Label(panel, "Body", "Savurmayı, okları ve ölümden dönmeyi iki dakikada öğrenirsin.", 32, HudStyle.WitcherBone, UiKit.Center, new Vector2(0f, 25f), new Vector2(800f, 90f));
            UiKit.Button(panel, "Yes", UiKit.Center, new Vector2(-205f, -105f), 330f, "Evet, öğret", 36, () => StartNewStory(true));
            UiKit.Button(panel, "No", UiKit.Center, new Vector2(205f, -105f), 330f, "Hayır, başla", 36, () => StartNewStory(false));
            _tutorialQuestion.SetActive(false);
        }

        private void BuildLeftColumn(RectTransform column)
        {
            var topLeft = new Vector2(0f, 1f);
            var logo = HudStyle.MakeSprite(column, "Logo", "logo_gyroslash");
            HudStyle.Place(logo.rectTransform, topLeft, UiKit.Center, new Vector2(ColumnX, -165f), Vector2.zero);
            HudStyle.FitWidth(logo.rectTransform, logo.sprite, 380f);

            _playButton = AddButton(column, "PlayButton", 330f, "Hikâyeye Başla", 38, Play);
            _newStoryButton = AddButton(column, "NewStoryButton", 270f, "Yeni Hikâye", 32, NewStoryClicked);
            AddButton(column, "CalibrateButton", 270f, "Kalibrasyon", 32, () => OpenPhoneSetup(null));
            AddButton(column, "TutorialButton", 270f, "Eğitim", 32, () => StartTutorial(null));
            AddButton(column, "SettingsButton", 270f, "Ayarlar", 32, OpenSettings);
            _quitButton = AddButton(column, "QuitButton", 270f, "Çıkış", 32, QuitClicked);

            var status = HudStyle.MakeRect(column, "Status");
            HudStyle.Place(status, Vector2.zero, UiKit.Center, new Vector2(ColumnX, 88f), new Vector2(560f, 90f));
            _connectionDot = HudStyle.MakeImage(status, "Dot", UiKit.Disc, Color.white);
            HudStyle.Place(_connectionDot.rectTransform, new Vector2(0f, 0.5f), UiKit.Center, new Vector2(22f, 18f), new Vector2(26f, 26f));
            _connectionText = UiKit.Label(status, "ConnectionText", string.Empty, 28, HudStyle.WitcherBone, new Vector2(0f, 0.5f), new Vector2(308f, 0f), new Vector2(510f, 86f), TextAnchor.MiddleLeft);
        }

        private MenuButton AddButton(RectTransform parent, string name, float width, string label, int size, System.Action clicked)
        {
            var button = UiKit.Button(parent, name, new Vector2(0f, 1f), new Vector2(ColumnX, 0f), width, label, size, clicked);
            _buttons.Add(button);
            return button;
        }
    }
}
