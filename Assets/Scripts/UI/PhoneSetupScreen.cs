using System;
using Gyroslash.Phone;
using Gyroslash.UiLogic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public enum PhoneSetupResult
    {
        Ready,
        UseMouse,
        Cancelled
    }

    /// <summary>
    /// Telefonu bağlama ve hizalama ekranı. Oyuncu telefon elinde, ekrandan uzakta durur; o yüzden yazılar büyüktür ve
    /// bağlandıktan sonra PC'ye dokunmak gerekmez: kılıcı ekrana doğrultup sabit tutmak yeter.
    ///   Ara → (telefon bağlandı) → Doğrult ve sabit tut → Hazır
    /// </summary>
    public sealed class PhoneSetupScreen : MonoBehaviour
    {
        private enum Page
        {
            Closed,
            Search,
            NotFound,
            Aim,
            Ready
        }

        private const float ReadySeconds = 1.1f;
        // Telefonda düğmeye yeni basıldı, kılıç pozuna geçmeye vakit tanı.
        private const float AimDelaySeconds = 0.9f;
        private const string Blocker = "phone_setup";

        private readonly StillnessTimer _still = new StillnessTimer(1.4f, 0.55f);

        private PhoneReceiver _receiver;
        private SwordController _sword;
        private RectTransform _canvas;
        private CanvasGroup _group;
        private Text _title;
        private Text _body;
        private Text _hint;
        private Text _centerText;
        private Image _phone;
        private Image _phoneScreen;
        private Image _aimFill;
        private readonly Image[] _waves = new Image[3];
        private readonly Text[] _steps = new Text[3];
        private readonly Image[] _stepDots = new Image[3];
        private GameObject _buttons;
        private MenuButton _retryButton;
        private MenuButton _mouseButton;
        private MenuButton _handButton;
        private Action<PhoneSetupResult> _done;
        private Page _page = Page.Closed;
        private float _pageSince;

        public bool IsOpen => _page != Page.Closed;

        /// <summary>Kapandığı kare. Kapatan Esc'i aynı karede alttaki menü de işlemesin diye.</summary>
        public int ClosedFrame { get; private set; } = -1;

        public static PhoneSetupScreen Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<PhoneSetupScreen>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<PhoneSetupScreen>() : null;
        }

        /// <summary>Telefon zaten bağlıysa doğrudan hizalamadan başlar.</summary>
        public void Open(Action<PhoneSetupResult> done)
        {
            if (_canvas == null) Build();
            _done = done;
            CombatInputGate.Suspend(Blocker);
            _canvas.gameObject.SetActive(true);
            _group.alpha = 0f;
            RefreshHand();
            if (_receiver != null && _receiver.HasRealPhone) Show(Page.Aim);
            else StartSearch();
        }

        private void StartSearch()
        {
            if (_receiver != null) _receiver.BeginPairing();
            Show(_receiver == null || !_receiver.enabled ? Page.NotFound : Page.Search);
        }

        private void Close(PhoneSetupResult result)
        {
            _page = Page.Closed;
            ClosedFrame = Time.frameCount;
            SwordPointer.SetHidden(Blocker, false);
            _canvas.gameObject.SetActive(false);
            var done = _done;
            _done = null;
            // Önce yeni ekran kendi engelini koysun, arada dövüş bir an bile açılmasın.
            done?.Invoke(result);
            CombatInputGate.Release(Blocker);
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            _page = Page.Closed;
            SwordPointer.SetHidden(Blocker, false);
            CombatInputGate.Release(Blocker);
        }

        private void Update()
        {
            if (!IsOpen) return;
            var dt = Time.unscaledDeltaTime;
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 6f * dt);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close(PhoneSetupResult.Cancelled);
                return;
            }

            var hasPhone = _receiver != null && _receiver.HasRealPhone;
            switch (_page)
            {
                case Page.Search:
                    if (hasPhone) Show(Page.Aim);
                    else if (!_receiver.IsPairing) Show(Page.NotFound);
                    else UpdateSearch();
                    break;
                case Page.NotFound:
                    // Telefon geç gelirse kullanıcıyı bekletme.
                    if (hasPhone) Show(Page.Aim);
                    break;
                case Page.Aim:
                    if (!hasPhone) StartSearch();
                    else UpdateAim(dt);
                    break;
                case Page.Ready:
                    if (Time.unscaledTime - _pageSince >= ReadySeconds) Close(PhoneSetupResult.Ready);
                    break;
            }
        }

        private void UpdateSearch()
        {
            var t = Time.unscaledTime;
            for (var i = 0; i < _waves.Length; i++)
            {
                var p = Mathf.Repeat(t * 0.45f + i / (float)_waves.Length, 1f);
                _waves[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.35f, p);
                _waves[i].color = HudStyle.WithAlpha(HudStyle.Gold, 0.55f * (1f - p));
            }
            _hint.text = $"Aranıyor… {Mathf.CeilToInt(_receiver.PairingSecondsLeft)} sn";
        }

        private void UpdateAim(float dt)
        {
            if (Time.unscaledTime - _pageSince < AimDelaySeconds) return;
            if (_sword == null || !_sword.HasLiveData) return;

            // Tam yukarı ya da aşağı bakan telefonda "ileri" belirsizdir.
            var aimed = Mathf.Abs(PointerMapping.PitchDegrees(_sword.BladeDirection)) < 62f;
            var ready = _still.Step(_sword.AngularVelocity.magnitude, aimed, dt);
            _aimFill.fillAmount = _still.Progress;
            _aimFill.color = Color.Lerp(HudStyle.Gold, UiKit.Good, _still.Progress);
            _hint.text = !aimed ? "Telefonun üst ucunu ekrana çevir"
                : _still.Progress > 0.05f ? "Güzel, öyle kal…"
                : "Kıpırdatmadan tut";
            if (!ready) return;

            _sword.Recenter();
            SwordPointer.CaptureNeutral();
            RoundAudio.PlayClick();
            Show(Page.Ready);
        }

        private void Show(Page page)
        {
            _page = page;
            _pageSince = Time.unscaledTime;
            SwordPointer.SetHidden(Blocker, page == Page.Aim || page == Page.Ready);

            var searching = page == Page.Search || page == Page.NotFound;
            for (var i = 0; i < _waves.Length; i++) _waves[i].enabled = page == Page.Search;
            _phone.enabled = searching;
            _phoneScreen.enabled = searching;
            _aimFill.transform.parent.gameObject.SetActive(!searching);
            _buttons.SetActive(searching);
            _centerText.text = page == Page.Ready ? "✓" : string.Empty;
            SetStep(searching ? 0 : page == Page.Aim ? 1 : 2);

            switch (page)
            {
                case Page.Search:
                    _title.text = "Telefonunu Bağla";
                    _body.text = "Telefonda Gyroslash'ı aç ve <b>Kalibrasyon</b>'a bas.\nTelefon ve bilgisayar aynı Wi-Fi'da olsun.";
                    _retryButton.gameObject.SetActive(false);
                    break;
                case Page.NotFound:
                    var portBusy = _receiver == null || !_receiver.enabled;
                    _title.text = portBusy ? "Bağlantı Açılamadı" : "Telefon Bulunamadı";
                    _body.text = portBusy
                        ? "Başka bir Gyroslash açık kalmış olabilir.\nOnu kapatıp oyunu yeniden başlat."
                        : "Wi-Fi'lar aynı mı? Telefonda Kalibrasyon'a bastın mı?\nWindows güvenlik duvarı sorarsa izin ver.";
                    _hint.text = string.Empty;
                    _retryButton.gameObject.SetActive(!portBusy);
                    break;
                case Page.Aim:
                    _still.Reset();
                    _aimFill.fillAmount = 0f;
                    _title.text = "Kılıcını Ekrana Doğrult";
                    _body.text = "Telefonu kılıç gibi tut, ucu ekranın ortasına baksın.";
                    _hint.text = "Kıpırdatmadan tut";
                    break;
                case Page.Ready:
                    _title.text = "Hazırsın!";
                    _body.text = "Dövüşte kılıç kayarsa telefondaki <b>Yeniden Ortala</b>'ya bas.";
                    _hint.text = string.Empty;
                    _aimFill.fillAmount = 1f;
                    _aimFill.color = UiKit.Good;
                    break;
            }
        }

        private void SetStep(int active)
        {
            for (var i = 0; i < _steps.Length; i++)
            {
                _steps[i].color = i == active ? HudStyle.WitcherBrightGold : i < active ? UiKit.Good : HudStyle.WitcherMuted;
                _stepDots[i].color = _steps[i].color;
            }
        }

        private void ToggleHand()
        {
            GamePreferences.ToggleSwordHand();
            RefreshHand();
        }

        private void RefreshHand() => _handButton.SetLabel(GamePreferences.LeftHanded ? "Kılıç Eli: Sol" : "Kılıç Eli: Sağ");

        private void Build()
        {
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _sword = FindAnyObjectByType<SwordController>();
            HudStyle.EnsureEventSystem();
            _canvas = UiKit.MakeCanvas(transform, "PhoneSetup Canvas", 40, out _group);
            UiKit.Dim(_canvas, 0.99f);

            var names = new[] { "1  Bağlan", "2  Doğrult", "3  Hazır" };
            for (var i = 0; i < names.Length; i++)
            {
                var x = (i - 1) * 330f;
                _stepDots[i] = HudStyle.MakeImage(_canvas, $"StepLine_{i}", null, Color.white);
                HudStyle.Place(_stepDots[i].rectTransform, UiKit.TopCenter, UiKit.Center, new Vector2(x, -96f), new Vector2(300f, 6f));
                _steps[i] = UiKit.Label(_canvas, $"Step_{i}", names[i], 32, Color.white, UiKit.TopCenter, new Vector2(x, -64f), new Vector2(300f, 46f));
            }

            _title = UiKit.Label(_canvas, "Title", string.Empty, 86, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -190f), new Vector2(1500f, 110f));
            _body = UiKit.Label(_canvas, "Body", string.Empty, 44, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -318f), new Vector2(1500f, 130f));

            var stage = HudStyle.MakeRect(_canvas, "Stage");
            HudStyle.Place(stage, UiKit.Center, UiKit.Center, new Vector2(0f, -60f), new Vector2(360f, 360f));
            for (var i = 0; i < _waves.Length; i++)
            {
                _waves[i] = HudStyle.MakeImage(stage, $"Wave_{i}", UiKit.Ring, Color.clear);
                HudStyle.Stretch(_waves[i].rectTransform);
            }
            _phone = HudStyle.MakeImage(stage, "Phone", HudStyle.WitcherPanel, HudStyle.WitcherBone);
            _phone.type = Image.Type.Sliced;
            HudStyle.Place(_phone.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(104f, 196f));
            _phoneScreen = HudStyle.MakeImage(stage, "PhoneScreen", null, HudStyle.WitcherBronze);
            HudStyle.Place(_phoneScreen.rectTransform, UiKit.Center, UiKit.Center, new Vector2(0f, 6f), new Vector2(80f, 150f));

            var aim = HudStyle.MakeRect(stage, "Aim");
            HudStyle.Stretch(aim);
            var track = HudStyle.MakeImage(aim, "Track", UiKit.Ring, HudStyle.WithAlpha(HudStyle.WitcherBone, 0.22f));
            HudStyle.Stretch(track.rectTransform);
            _aimFill = UiKit.RadialFill(aim, "Fill", HudStyle.Gold, 360f);
            var dot = HudStyle.MakeImage(aim, "Dot", UiKit.Disc, HudStyle.WitcherBone);
            HudStyle.Place(dot.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(26f, 26f));
            _centerText = UiKit.Label(aim, "Check", string.Empty, 150, UiKit.Good, UiKit.Center, Vector2.zero, new Vector2(240f, 240f));

            var bottom = new Vector2(0.5f, 0f);
            _hint = UiKit.Label(_canvas, "Hint", string.Empty, 46, HudStyle.Gold, bottom, new Vector2(0f, 232f), new Vector2(1300f, 64f));

            var buttons = HudStyle.MakeRect(_canvas, "Buttons");
            HudStyle.Place(buttons, bottom, UiKit.Center, new Vector2(0f, 110f), new Vector2(1400f, 80f));
            _buttons = buttons.gameObject;
            // Gizlenen düğmenin yeri boş kalmasın, kalanlar ortalansın.
            var row = _buttons.AddComponent<HorizontalLayoutGroup>();
            row.spacing = MenuButton.Gap;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            _handButton = UiKit.Button(buttons, "Hand", UiKit.Center, Vector2.zero, 270f, string.Empty, 32, ToggleHand);
            _retryButton = UiKit.Button(buttons, "Retry", UiKit.Center, Vector2.zero, 270f, "Tekrar Ara", 32, StartSearch);
            _mouseButton = UiKit.Button(buttons, "Mouse", UiKit.Center, Vector2.zero, 270f, "Fareyle Oyna", 32, () => Close(PhoneSetupResult.UseMouse));
            UiKit.Button(buttons, "Back", UiKit.Center, Vector2.zero, 270f, "Geri", 32, () => Close(PhoneSetupResult.Cancelled));
            _canvas.gameObject.SetActive(false);
        }
    }
}
