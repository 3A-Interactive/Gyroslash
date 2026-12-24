using System.Globalization;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public class MainMenu : MonoBehaviour
    {
        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        public RoundManager round;
        public Key menuKey = Key.Escape;

        private GameObject _root;
        private CanvasGroup _canvasGroup;
        private GameObject _leftColumn;
        private SettingsPanel _settingsPanel;
        private GameObject _howToPanel;
        private Text _recordText;
        private Text _connectionText;
        private Image _connectionDot;
        private PhoneReceiver _receiver;
        private ArenaCameraDirector _cameraDirector;
        private float _nextStatusPoll;
        private bool _started;
        private bool _transitioning;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            CombatInputGate.Ensure(gameObject);
            CombatInputGate.Suspend("main_menu");
            ArenaCameraDirector.Ensure(gameObject);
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
            GamePreferences.Changed += RefreshDynamicLabels;
            Open();
            _started = true;
        }

        private void OnDestroy()
        {
            GamePreferences.Changed -= RefreshDynamicLabels;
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

            if (IsOpen && Keyboard.current != null && Keyboard.current[menuKey].wasPressedThisFrame)
            {
                if (_settingsPanel != null && _settingsPanel.IsOpen)
                    _settingsPanel.Close(true);
                else if (_howToPanel != null && _howToPanel.activeSelf)
                    SetHowToVisible(false);
                return;
            }

            if (!IsOpen && !_transitioning && round != null && round.Model != null && round.Model.State == RoundState.Finished
                && Keyboard.current != null && Keyboard.current[menuKey].wasPressedThisFrame)
            {
                round.ReturnToMenu();
                Open();
            }
        }

        public void Open()
        {
            _transitioning = false;
            CombatInputGate.Suspend("main_menu");
            IsOpen = true;
            if (_root != null) _root.SetActive(true);
            if (_canvasGroup != null && _canvasGroup.alpha < 0.01f) _canvasGroup.alpha = 0.01f;
            if (_leftColumn != null) _leftColumn.SetActive(true);
            if (_settingsPanel != null) _settingsPanel.Close(false);
            SetHowToVisible(false);
            RefreshDynamicLabels();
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
            if (_transitioning) return;
            IsOpen = false;
            _transitioning = true;
            if (_settingsPanel != null) _settingsPanel.Close(false);
            SetHowToVisible(false);
            RoundAudio.PlayCameraSwoop();
            if (_cameraDirector != null)
                _cameraDirector.BeginDescent(FinishPlayStart);
            else
                FinishPlayStart();
        }

        private void FinishPlayStart()
        {
            _transitioning = false;
            round.StartNewGame();
            CombatInputGate.Release("main_menu");
        }

        private void Calibrate()
        {
            CombatInputGate.RecenterSword();
            RefreshConnection();
        }

        private void OpenSettings()
        {
            SetHowToVisible(false);
            if (_leftColumn != null) _leftColumn.SetActive(false);
            if (_settingsPanel != null) _settingsPanel.Open();
        }

        private void OnSettingsClosed()
        {
            if (IsOpen && _leftColumn != null) _leftColumn.SetActive(true);
            RefreshDynamicLabels();
            RefreshConnection();
        }

        private void SetHowToVisible(bool visible)
        {
            if (_howToPanel != null) _howToPanel.SetActive(visible);
        }

        private void RefreshDynamicLabels()
        {
            GamePreferences.EnsureLoaded();
            if (_recordText != null)
            {
                _recordText.text = GamePreferences.BestScore > 0
                    ? $"En Yüksek Skor: {GamePreferences.BestScore.ToString("N0", Culture)}\nEn İyi Raunt: {Mathf.Max(1, GamePreferences.BestRound)}  ·  Zafer: {GamePreferences.TotalDefeats}"
                    : "İlk düellona hazırsın\nSkorun burada kaydedilir";
            }
        }

        private void RefreshConnection()
        {
            if (_connectionText == null || _connectionDot == null) return;
            if (_receiver == null) _receiver = FindAnyObjectByType<PhoneReceiver>();

            var hasRealPhone = _receiver != null && _receiver.IsConnected && _receiver.HasSample && !_receiver.LastSampleFromLocalhost;
            var hasFakePhone = CombatInputGate.IsFakePhoneActiveOrRestorable;

            if (hasRealPhone)
            {
                _connectionText.text = $"Telefon bağlı ({_receiver.DeviceName})";
                _connectionDot.color = new Color32(56, 146, 72, 255);
            }
            else if (_receiver != null && _receiver.IsPairing)
            {
                _connectionText.text = "Telefon aranıyor… Telefonda da Kalibrasyon'a bas";
                _connectionDot.color = new Color32(196, 134, 34, 255);
            }
            else if (hasFakePhone)
            {
                _connectionText.text = "Fare modu hazır (F2)";
                _connectionDot.color = new Color32(196, 134, 34, 255);
            }
            else
            {
                _connectionText.text = "Telefon için Kalibrasyon'a bas (F2: fare)";
                _connectionDot.color = new Color32(174, 62, 46, 255);
            }
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Build()
        {
            _root = new GameObject("MainMenu Canvas", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();
            _canvasGroup = _root.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;
            var canvasRect = (RectTransform)_root.transform;

            var vignette = HudStyle.MakeImage(canvasRect, "LeftVignette", HudStyle.LeftVignette, new Color(1f, 1f, 1f, 0.84f));
            vignette.raycastTarget = true;
            HudStyle.Stretch(vignette.rectTransform);

            var leftCol = HudStyle.MakeRect(canvasRect, "LeftColumn");
            HudStyle.Stretch(leftCol);
            _leftColumn = leftCol.gameObject;

            BuildLeftColumn(leftCol);
            BuildHowToPanel(canvasRect);
            _settingsPanel = SettingsPanel.Create(canvasRect, OnSettingsClosed);
        }

        private void BuildLeftColumn(RectTransform canvasRect)
        {
            var logoSprite = Resources.Load<Sprite>("Hud/logo_gyroslash");
            if (logoSprite != null)
            {
                var logo = HudStyle.MakeImage(canvasRect, "Logo", logoSprite, Color.white);
                HudStyle.Place(logo.rectTransform, new Vector2(0f, 1f), Center, new Vector2(290f, -155f), Vector2.zero);
                HudStyle.FitWidth(logo.rectTransform, logoSprite, 330f);
            }
            else
            {
                var fallback = HudStyle.MakeSprite(canvasRect, "LogoBanner", "name_banner");
                HudStyle.Place(fallback.rectTransform, new Vector2(0f, 1f), Center, new Vector2(290f, -155f), Vector2.zero);
                HudStyle.FitWidth(fallback.rectTransform, fallback.sprite, 440f);
                var title = HudStyle.MakeText(fallback.rectTransform, "Title", 48, HudStyle.Ink, TextAnchor.MiddleCenter);
                HudStyle.Area(title.rectTransform, 0.22f, 0.28f, 0.78f, 0.74f);
                title.text = "GYROSLASH";
            }

            AddLeftButton(canvasRect, "PlayButton", -372f, 310f, "Düelloya Başla", 30, Play);
            AddLeftButton(canvasRect, "CalibrateButton", -482f, 275f, "Kalibrasyon", 26, Calibrate);
            AddLeftButton(canvasRect, "HowToButton", -586f, 275f, "Nasıl Oynanır", 26, () => SetHowToVisible(!_howToPanel.activeSelf));
            AddLeftButton(canvasRect, "SettingsButton", -690f, 275f, "Ayarlar", 26, OpenSettings);
            AddLeftButton(canvasRect, "QuitButton", -794f, 275f, "Çıkış", 26, Quit);

            var sealPanel = HudStyle.MakeImage(canvasRect, "StatusScroll", HudStyle.SlicedPanel, Color.white);
            sealPanel.type = Image.Type.Sliced;
            sealPanel.pixelsPerUnitMultiplier = 0.45f;
            HudStyle.Place(sealPanel.rectTransform, new Vector2(0f, 0f), Center, new Vector2(290f, 114f), new Vector2(450f, 146f));

            _recordText = HudStyle.MakeText(sealPanel.rectTransform, "RecordText", 20, HudStyle.Ink, TextAnchor.MiddleLeft);
            _recordText.lineSpacing = 1.22f;
            HudStyle.Area(_recordText.rectTransform, 0.08f, 0.46f, 0.92f, 0.88f);

            var divider = HudStyle.MakeImage(sealPanel.rectTransform, "ScrollDivider", HudStyle.Divider, new Color(0.55f, 0.38f, 0.18f, 0.65f));
            HudStyle.Area(divider.rectTransform, 0.08f, 0.40f, 0.92f, 0.43f);

            var dotWrap = HudStyle.MakeRect(sealPanel.rectTransform, "DotWrap");
            HudStyle.Area(dotWrap, 0.08f, 0.14f, 0.14f, 0.36f);
            _connectionDot = HudStyle.MakeImage(dotWrap, "Dot", HudStyle.Knob, Color.white);
            HudStyle.Place(_connectionDot.rectTransform, Center, Center, Vector2.zero, new Vector2(18f, 18f));

            _connectionText = HudStyle.MakeText(sealPanel.rectTransform, "ConnectionText", 18, HudStyle.Ink, TextAnchor.MiddleLeft);
            _connectionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            HudStyle.Area(_connectionText.rectTransform, 0.15f, 0.11f, 0.92f, 0.38f);
        }

        private void BuildHowToPanel(RectTransform canvasRect)
        {
            var panel = BuildDrawerFrame(canvasRect, "HowToPanel", "Nasıl Oynanır", 860f, 650f);
            _howToPanel = panel.gameObject;

            var body = HudStyle.MakeText(panel, "HowToBody", 23, HudStyle.Ink, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.28f;
            HudStyle.Area(body.rectTransform, 0.10f, 0.22f, 0.90f, 0.82f);
            body.text =
                "• Gerçek telefon: aynı Wi-Fi'da hem burada hem telefonda Kalibrasyon'a bas; kılıcı geniş açıyla savur.\n"
                + "• Fare ile oynanış: sağ tık basılı tutarak yön ver, sol tıkla savur (Ayarlar veya F2 açar).\n"
                + "• Güçlü Kesik & Gard Kırma: geniş ve sert vuruş +50 puan; 3 farklı yönden vuruş Gard Kırar (+250).\n"
                + "• Karşı Saldırı & Savuşturma: beliren ok yönünde kesersen +300 puan ve düşman sersemler.\n"
                + "• Sersemlik: süre dolana kadar kesemezsen darbe yersin; 2,2 sn kılıç kilitlenir ve kombo sıfırlanır.\n"
                + "• Kontroller: R / Ortala kılıcı hizalar; Esc duraklatır; raunt sonunda Enter sonraki rauntu açar.";

            var closeButton = MenuButton.Create(panel, "CloseHowTo", 220f, "Anladım", 26, () => SetHowToVisible(false));
            HudStyle.Place(closeButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), Center, new Vector2(0f, -565f), closeButton.GetComponent<RectTransform>().sizeDelta);

            _howToPanel.SetActive(false);
        }

        private static RectTransform BuildDrawerFrame(RectTransform canvasRect, string name, string heading, float width, float height)
        {
            var panel = HudStyle.MakeImage(canvasRect, name, HudStyle.SlicedPanel, Color.white);
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 0.45f;
            panel.raycastTarget = true;
            HudStyle.Place(panel.rectTransform, Center, Center, new Vector2(245f, -10f), new Vector2(width, height));

            var title = HudStyle.MakeSprite(panel.rectTransform, "Title", "name_banner");
            HudStyle.Place(title.rectTransform, new Vector2(0.5f, 1f), Center, Vector2.zero, Vector2.zero);
            HudStyle.FitWidth(title.rectTransform, title.sprite, 430f);
            var titleText = HudStyle.MakeText(title.rectTransform, "TitleText", 34, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Area(titleText.rectTransform, 0.22f, 0.30f, 0.78f, 0.72f);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 20;
            titleText.resizeTextMaxSize = 34;
            titleText.text = heading;

            return panel.rectTransform;
        }

        private static void AddLeftButton(RectTransform parent, string name, float y, float width, string label, int size, System.Action clicked)
        {
            var button = MenuButton.Create(parent, name, width, label, size, clicked);
            var rect = button.GetComponent<RectTransform>();
            HudStyle.Place(rect, new Vector2(0f, 1f), Center, new Vector2(290f, y), rect.sizeDelta);
        }
    }
}
