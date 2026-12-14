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
        private CanvasGroup _group;
        private RectTransform _panelRect;
        private Text _statusText;
        private MainMenu _mainMenu;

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
            }

            if (Keyboard.current == null || !Keyboard.current[pauseKey].wasPressedThisFrame) return;

            if (IsPaused) Resume();
            else if (round != null && round.Model != null && round.Model.State == RoundState.Running) Pause();
        }

        private void OnDisable()
        {
            if (IsPaused) Resume();
        }

        private void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            CombatInputGate.Suspend("pause");
            RefreshStatus();
            _root.SetActive(true);
            if (_group != null) _group.alpha = 0.05f;
        }

        private void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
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
            if (_root != null) _root.SetActive(false);
            CombatInputGate.Release("pause");
            round.ReturnToMenu();
            if (_mainMenu != null) _mainMenu.Open();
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
            HudStyle.Place(_panelRect, Center, Center, new Vector2(0f, -10f), new Vector2(740f, 680f));

            var title = HudStyle.MakeSprite(_panelRect, "Title", "name_banner");
            HudStyle.Place(title.rectTransform, new Vector2(0.5f, 1f), Center, Vector2.zero, Vector2.zero);
            HudStyle.FitWidth(title.rectTransform, title.sprite, 430f);
            var titleText = HudStyle.MakeText(title.rectTransform, "TitleText", 36, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Area(titleText.rectTransform, 0.22f, 0.30f, 0.78f, 0.72f);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 20;
            titleText.resizeTextMaxSize = 36;
            titleText.text = "Duraklatıldı";

            _statusText = HudStyle.MakeText(_panelRect, "Status", 23, HudStyle.Ink, TextAnchor.MiddleCenter);
            HudStyle.Place(_statusText.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -84f), new Vector2(560f, 34f));

            var topDivider = HudStyle.MakeImage(_panelRect, "TopDivider", HudStyle.Divider, new Color(0.55f, 0.38f, 0.18f, 0.65f));
            HudStyle.Place(topDivider.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -112f), new Vector2(520f, 5f));

            AddButton(_panelRect, "Devam", -180f, "Devam Et", Resume);
            AddButton(_panelRect, "Yeniden", -278f, "Yeniden Başla", Restart);
            AddButton(_panelRect, "AnaMenu", -376f, "Ana Menü", ReturnToMenu);
            AddButton(_panelRect, "Cikis", -474f, "Çıkış", Quit);

            var bottomDivider = HudStyle.MakeImage(_panelRect, "BottomDivider", HudStyle.Divider, new Color(0.55f, 0.38f, 0.18f, 0.65f));
            HudStyle.Place(bottomDivider.rectTransform, new Vector2(0.5f, 1f), Center, new Vector2(0f, -544f), new Vector2(520f, 5f));

            VolumeControl.Create(_panelRect, "Volume", new Vector2(0f, -598f), 560f);
        }

        private static void AddButton(RectTransform parent, string name, float y, string label, System.Action clicked)
        {
            var button = MenuButton.Create(parent, name, 240f, label, 26, clicked);
            HudStyle.Place(button.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), Center, new Vector2(0f, y), button.GetComponent<RectTransform>().sizeDelta);
        }
    }
}
