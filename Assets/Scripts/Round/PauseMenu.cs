using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public class PauseMenu : MonoBehaviour
    {
        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        public RoundManager round;
        public Key pauseKey = Key.Escape;

        private GameObject _root;
        private GameObject _mainContent;
        private GameObject _howToContent;
        private CanvasGroup _group;
        private RectTransform _panelRect;
        private Text _statusText;
        private MenuButton _quitButton;
        private MenuButton _swordModeButton;
        private MainMenu _mainMenu;
        private float _quitConfirmUntil;

        public bool IsPaused { get; private set; }

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _mainMenu = FindAnyObjectByType<MainMenu>();
            HudStyle.EnsureEventSystem();
            Build();
            _root.SetActive(false);
        }

        private void Update()
        {
            if (_group != null && _root != null && _root.activeSelf)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, IsPaused ? 1f : 0f, 8f * Time.unscaledDeltaTime);
                if (_panelRect != null)
                    _panelRect.localScale = Vector3.one * (0.94f + 0.06f * _group.alpha);

                if (_quitConfirmUntil > 0f && Time.unscaledTime >= _quitConfirmUntil)
                    ResetQuitConfirm();
            }

            if (Keyboard.current == null || !Keyboard.current[pauseKey].wasPressedThisFrame) return;

            if (IsPaused)
            {
                if (_howToContent != null && _howToContent.activeSelf)
                    SetHowToVisible(false);
                else
                    Resume();
            }
            else if (round != null && round.Model != null && round.Model.State == RoundState.Running)
            {
                Pause();
            }
        }

        private void OnEnable() => GamePreferences.Changed += RefreshSwordMode;

        private void RefreshSwordMode()
        {
            if (_swordModeButton != null) _swordModeButton.SetLabel($"Kılıç: {GamePreferences.SwordModeLabel()}");
        }

        private void OnDisable()
        {
            GamePreferences.Changed -= RefreshSwordMode;
            if (IsPaused) Resume();
        }

        private void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            CombatInputGate.Suspend("pause");
            ResetQuitConfirm();
            SetHowToVisible(false);
            RefreshStatus();
            _root.SetActive(true);
            if (_group != null) _group.alpha = 0.05f;
        }

        private void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            ResetQuitConfirm();
            CombatInputGate.Release("pause");
            if (_root != null) _root.SetActive(false);
        }

        private void Restart()
        {
            Resume();
            round.Restart();
        }

        private void ReturnToMenu()
        {
            CombatInputGate.Suspend("main_menu");
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            ResetQuitConfirm();
            if (_root != null) _root.SetActive(false);
            CombatInputGate.Release("pause");
            round.ReturnToMenu();
            if (_mainMenu != null) _mainMenu.Open();
        }

        private void QuitClicked()
        {
            if (_quitConfirmUntil > Time.unscaledTime)
            {
                Quit();
                return;
            }
            _quitConfirmUntil = Time.unscaledTime + 3f;
            if (_quitButton != null) _quitButton.SetLabel("Emin misin?");
        }

        private void ResetQuitConfirm()
        {
            _quitConfirmUntil = 0f;
            if (_quitButton != null) _quitButton.SetLabel("Çıkış");
        }

        private void SetHowToVisible(bool visible)
        {
            if (_mainContent != null) _mainContent.SetActive(!visible);
            if (_howToContent != null) _howToContent.SetActive(visible);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshStatus()
        {
            if (_statusText == null || round == null || round.Model == null) return;
            var m = round.Model;
            _statusText.text = $"Raunt {Mathf.Max(1, m.RoundNumber)}  ·  Puan: {m.Score.ToString("N0", Culture)}  ·  Düşen: {m.Defeats}";
        }

        private void Build()
        {
            _root = new GameObject("PauseMenu Canvas", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();
            _group = _root.AddComponent<CanvasGroup>();
            var canvasRect = (RectTransform)_root.transform;

            var dim = HudStyle.MakeImage(canvasRect, "Dim", null, new Color(0.06f, 0.04f, 0.02f, 0.64f));
            dim.raycastTarget = true;
            HudStyle.Stretch(dim.rectTransform);

            var panel = HudStyle.MakeImage(canvasRect, "Panel", HudStyle.SlicedPanel, Color.white);
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 0.45f;
            _panelRect = panel.rectTransform;
            HudStyle.Place(_panelRect, Center, Center, new Vector2(0f, -10f), new Vector2(740f, 740f));

            var title = HudStyle.MakeSprite(_panelRect, "Title", "name_banner");
            HudStyle.Place(title.rectTransform, new Vector2(0.5f, 1f), Center, Vector2.zero, Vector2.zero);
            HudStyle.FitWidth(title.rectTransform, title.sprite, 430f);
            var titleText = HudStyle.MakeText(title.rectTransform, "TitleText", 36, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Area(titleText.rectTransform, 0.22f, 0.30f, 0.78f, 0.72f);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 20;
            titleText.resizeTextMaxSize = 36;
            titleText.text = "Duraklatıldı";

            var mainRect = HudStyle.MakeRect(_panelRect, "MainContent");
            HudStyle.Stretch(mainRect);
            _mainContent = mainRect.gameObject;

            _statusText = HudStyle.MakeText(mainRect, "Status", 23, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Place(_statusText.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -84f), new Vector2(560f, 34f));

            var topDivider = HudStyle.MakeImage(mainRect, "TopDivider", HudStyle.Divider, new Color(0.55f, 0.38f, 0.18f, 0.65f));
            HudStyle.Place(topDivider.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -112f), new Vector2(520f, 5f));

            AddButton(mainRect, "Devam", 0f, -165f, 280f, "Devam Et", Resume);
            AddButton(mainRect, "Yeniden", 0f, -250f, 280f, "Yeniden Başla", Restart);
            AddButton(mainRect, "NasilOynanir", 0f, -335f, 280f, "Nasıl Oynanır", () => SetHowToVisible(true));
            AddButton(mainRect, "AnaMenu", -150f, -420f, 280f, "Ana Menü", ReturnToMenu);
            _swordModeButton = AddButton(mainRect, "KilicModu", 150f, -420f, 280f, "", GamePreferences.ToggleSwordMode);
            RefreshSwordMode();
            AddButton(mainRect, "Ortala", -130f, -505f, 240f, "Kılıcı Ortala", CombatInputGate.RecenterSword);
            _quitButton = AddButton(mainRect, "Cikis", 130f, -505f, 240f, "Çıkış", QuitClicked);

            var bottomDivider = HudStyle.MakeImage(mainRect, "BottomDivider", HudStyle.Divider, new Color(0.55f, 0.38f, 0.18f, 0.65f));
            HudStyle.Place(bottomDivider.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -575f), new Vector2(520f, 5f));

            VolumeControl.Create(mainRect, "Volume", new Vector2(0f, -640f), 560f);

            var howToRect = HudStyle.MakeRect(_panelRect, "HowToContent");
            HudStyle.Stretch(howToRect);
            _howToContent = howToRect.gameObject;

            var howToText = HudStyle.MakeText(howToRect, "HowToText", 22, HudStyle.Ink, TextAnchor.UpperLeft);
            howToText.horizontalOverflow = HorizontalWrapMode.Wrap;
            howToText.lineSpacing = 1.30f;
            HudStyle.Area(howToText.rectTransform, 0.11f, 0.22f, 0.89f, 0.84f);
            howToText.text =
                "• Gerçek telefon: burada Kılıcı Ortala'ya, telefonda Kalibrasyon'a bas; geniş açıyla kes.\n"
                + "• Fare kontrolü: sağ tık basılı tutarak döndür, sol tıkla savur (F2 aç/kapa, R ortalar).\n"
                + "• Kılıç modu: M tuşu Birebir ve Savurma arasında geçirir.\n"
                + "• Güçlü Kesik & Gard Kırma: hızlı geniş vuruş +50; 3 farklı yönden vuruş Gard Kırar (+250).\n"
                + "• Savuşturma: beliren ok yönünde kesersen +300 puan ve düşman sersemler.\n"
                + "• Sersemlik: kesemezsen 2,2 sn kılıç kilitlenir ve kombo sıfırlanır.";

            AddButton(howToRect, "BackFromHowTo", 0f, -640f, 240f, "Geri", () => SetHowToVisible(false));
            _howToContent.SetActive(false);
        }

        private static MenuButton AddButton(RectTransform parent, string name, float x, float y, float width, string label, System.Action clicked)
        {
            var button = MenuButton.Create(parent, name, width, label, 24, clicked);
            HudStyle.Place(button.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), Center, new Vector2(x, y), button.GetComponent<RectTransform>().sizeDelta);
            return button;
        }
    }
}
