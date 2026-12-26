using System;
using System.Collections.Generic;
using System.Globalization;
using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        private static readonly Vector2 TopRight = new Vector2(1f, 1f);

        private static readonly string[] CategoryTitles =
        {
            "OYNANIŞ",
            "KONTROLLER",
            "SES",
            "GÖRÜNTÜ"
        };

        private static readonly string[] CategoryOverviews =
        {
            "Raunt süresi, zorluk ve kılıcın nasıl hareket edeceği.",
            "Telefon, fare ve kılıcı hangi elde tuttuğun.",
            "Oyunun, müziğin ve seyircinin ses seviyesi.",
            "Ekran, akıcılık ve göstergelerin boyutu."
        };

        // Ekranı doldursun: telefonla uzaktan da okunup seçilebiliyor.
        private const float FrameScale = 1.15f;

        private CanvasGroup _canvasGroup;
        private RectTransform _frameRect;
        private Action _onClosed;
        private bool _isOpen;
        private int _activeCategory;

        private readonly List<WitcherTabItem> _tabs = new List<WitcherTabItem>();
        private readonly GameObject[] _pages = new GameObject[4];
        private Text _categorySubtitle;
        private Text _descTitle;
        private Text _descBody;

        private Text _durationValue;
        private readonly List<Image> _durationPips = new List<Image>();
        private Text _difficultyValue;
        private readonly List<Image> _difficultyPips = new List<Image>();
        private WitcherButtonItem _resetRecordsButton;
        private float _resetRecordsConfirmUntil;
        private float _resetRecordsDoneUntil;

        private Text _fakePhoneValue;
        private Image _fakePhoneDot;
        private Slider _sensitivitySlider;
        private Text _sensitivityValue;
        private Slider _musicVolumeSlider;
        private Text _musicVolumeValue;
        private Text _swordPointerValue;
        private Image _swordPointerDot;
        private Text _hudSizeValue;
        private readonly List<Image> _hudSizePips = new List<Image>();

        private Slider _masterVolumeSlider;
        private Text _masterVolumeValue;
        private Text _muteValue;
        private Image _muteDot;
        private Slider _ambienceVolumeSlider;
        private Text _ambienceVolumeValue;
        private Text _uiSoundsValue;
        private Image _uiSoundsDot;

        private Text _fullscreenValue;
        private Image _fullscreenDot;
        private Text _vsyncValue;
        private Image _vsyncDot;
        private Text _fpsValue;
        private Text _swordModeValue;
        private Image _swordModeDot;
        private Text _vibrationValue;
        private Image _vibrationDot;
        private Text _swordHandValue;
        private Image _swordHandDot;
        private Text _impactShakeValue;
        private Image _impactShakeDot;
        private readonly List<Image> _fpsPips = new List<Image>();

        private Image _railConnDot;
        private Text _railConnText;
        private Text _railRecordText;

        private WitcherButtonItem _defaultsButton;
        private float _defaultsConfirmUntil;
        private float _defaultsDoneUntil;
        private float _nextStatusPoll;
        private PhoneReceiver _receiver;

        public bool IsOpen => _isOpen;

        public static SettingsPanel Create(Transform parent, Action onClosed)
        {
            var root = HudStyle.MakeRect(parent, "WitcherSettingsPanel");
            HudStyle.Stretch(root);
            var panel = root.gameObject.AddComponent<SettingsPanel>();
            panel._onClosed = onClosed;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void OnEnable()
        {
            GamePreferences.Changed += SyncAll;
            AudioPreferences.Changed += SyncAll;
            UiPreferences.Changed += SyncAll;
        }

        private void OnDisable()
        {
            GamePreferences.Changed -= SyncAll;
            AudioPreferences.Changed -= SyncAll;
            UiPreferences.Changed -= SyncAll;
        }

        private void Update()
        {
            if (_canvasGroup != null)
            {
                var target = _isOpen ? 1f : 0f;
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, target, 9f * Time.unscaledDeltaTime);
                _canvasGroup.blocksRaycasts = _isOpen;
                _canvasGroup.interactable = _isOpen;
                if (_frameRect != null)
                    _frameRect.localScale = Vector3.one * (FrameScale * (0.975f + 0.025f * _canvasGroup.alpha));
                if (!_isOpen && _canvasGroup.alpha <= 0.001f && gameObject.activeSelf)
                    gameObject.SetActive(false);
            }

            if (!_isOpen) return;

            var now = Time.unscaledTime;
            if (now >= _nextStatusPoll)
            {
                _nextStatusPoll = now + 0.25f;
                RefreshConnection();
            }

            UpdateTimedButtonStates(now);
        }

        public void Open()
        {
            AudioPreferences.EnsureLoaded();
            GamePreferences.EnsureLoaded();
            _isOpen = true;
            _resetRecordsConfirmUntil = 0f;
            _resetRecordsDoneUntil = 0f;
            _defaultsConfirmUntil = 0f;
            _defaultsDoneUntil = 0f;
            gameObject.SetActive(true);
            if (_canvasGroup != null && _canvasGroup.alpha < 0.01f) _canvasGroup.alpha = 0.01f;
            SelectCategory(_activeCategory, false);
            SyncAll();
            RefreshConnection();
            UpdateTimedButtonStates(Time.unscaledTime);
        }

        public void Close(bool notify = true)
        {
            if (!_isOpen && !gameObject.activeSelf) return;
            _isOpen = false;
            _resetRecordsConfirmUntil = 0f;
            _defaultsConfirmUntil = 0f;
            if (notify) _onClosed?.Invoke();
        }

        private void Build(RectTransform root)
        {
            _canvasGroup = root.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            var backdrop = HudStyle.MakeImage(root, "Backdrop", null, new Color(8f / 255f, 7f / 255f, 6f / 255f, 0.74f));
            backdrop.raycastTarget = true;
            HudStyle.Stretch(backdrop.rectTransform);

            var frame = HudStyle.MakeImage(root, "Frame", HudStyle.WitcherPanel, Color.white);
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            _frameRect = frame.rectTransform;
            HudStyle.Place(_frameRect, Center, Center, Vector2.zero, new Vector2(1380f, 840f));

            BuildHeader(_frameRect);
            BuildLeftRail(_frameRect);
            BuildVerticalDivider(_frameRect);
            BuildPages(_frameRect);
            BuildDescriptionBox(_frameRect);
            BuildFooter(_frameRect);
        }

        private void BuildHeader(RectTransform frame)
        {
            var title = HudStyle.MakeText(frame, "HeaderTitle", 34, HudStyle.WitcherBrightGold, TextAnchor.MiddleCenter);
            HudStyle.Place(title.rectTransform, TopCenter, Center, new Vector2(0f, -38f), new Vector2(400f, 44f));
            title.text = "A Y A R L A R";

            var leftDiamond = HudStyle.MakeImage(frame, "LeftDiamond", HudStyle.WitcherDiamond, HudStyle.WitcherGold);
            HudStyle.Place(leftDiamond.rectTransform, TopCenter, Center, new Vector2(-142f, -38f), new Vector2(10f, 10f));

            var rightDiamond = HudStyle.MakeImage(frame, "RightDiamond", HudStyle.WitcherDiamond, HudStyle.WitcherGold);
            HudStyle.Place(rightDiamond.rectTransform, TopCenter, Center, new Vector2(142f, -38f), new Vector2(10f, 10f));

            var leftLine = HudStyle.MakeImage(frame, "LeftLine", HudStyle.Divider, HudStyle.WitcherGold);
            HudStyle.Place(leftLine.rectTransform, TopCenter, Center, new Vector2(-286f, -38f), new Vector2(250f, 3f));

            var rightLine = HudStyle.MakeImage(frame, "RightLine", HudStyle.Divider, HudStyle.WitcherGold);
            HudStyle.Place(rightLine.rectTransform, TopCenter, Center, new Vector2(286f, -38f), new Vector2(250f, 3f));

            _categorySubtitle = HudStyle.MakeText(frame, "CategorySubtitle", 18, new Color32(181, 148, 84, 255), TextAnchor.MiddleCenter);
            HudStyle.Place(_categorySubtitle.rectTransform, TopCenter, Center, new Vector2(0f, -76f), new Vector2(360f, 26f));

            var topRule = HudStyle.MakeImage(frame, "TopRule", HudStyle.Divider, HudStyle.WithAlpha(HudStyle.WitcherGold, 0.85f));
            HudStyle.Place(topRule.rectTransform, TopCenter, Center, new Vector2(0f, -102f), new Vector2(1310f, 4f));
        }

        private void BuildLeftRail(RectTransform frame)
        {
            for (var i = 0; i < CategoryTitles.Length; i++)
            {
                var index = i;
                var tab = CreateTabItem(frame, $"Tab_{i}", -132f - i * 76f, CategoryTitles[i], () =>
                {
                    RoundAudio.PlayClick();
                    SelectCategory(index, true);
                });
                _tabs.Add(tab);
            }

            var statusCard = HudStyle.MakeImage(frame, "ArenaStatusCard", null, new Color(6f / 255f, 5f / 255f, 4f / 255f, 0.45f));
            HudStyle.Place(statusCard.rectTransform, TopLeft, TopLeft, new Vector2(24f, -606f), new Vector2(306f, 148f));

            var divider = HudStyle.MakeImage(statusCard.rectTransform, "Divider", HudStyle.Divider, HudStyle.WithAlpha(HudStyle.WitcherGold, 0.7f));
            HudStyle.Place(divider.rectTransform, TopCenter, TopCenter, Vector2.zero, new Vector2(300f, 3f));

            var header = HudStyle.MakeText(statusCard.rectTransform, "Label", 14, HudStyle.WitcherGold, TextAnchor.MiddleLeft);
            HudStyle.Place(header.rectTransform, TopLeft, TopLeft, new Vector2(14f, -14f), new Vector2(276f, 22f));
            header.text = "ARENA DURUMU";

            _railConnDot = HudStyle.MakeImage(statusCard.rectTransform, "ConnDot", HudStyle.Knob, Color.white);
            HudStyle.Place(_railConnDot.rectTransform, TopLeft, Center, new Vector2(22f, -54f), new Vector2(14f, 14f));

            _railConnText = HudStyle.MakeText(statusCard.rectTransform, "ConnText", 17, HudStyle.WitcherBone, TextAnchor.UpperLeft);
            _railConnText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _railConnText.lineSpacing = 1.15f;
            HudStyle.Place(_railConnText.rectTransform, TopLeft, TopLeft, new Vector2(38f, -43f), new Vector2(256f, 46f));

            _railRecordText = HudStyle.MakeText(statusCard.rectTransform, "RecordText", 16, HudStyle.WitcherMuted, TextAnchor.UpperLeft);
            _railRecordText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _railRecordText.lineSpacing = 1.18f;
            HudStyle.Place(_railRecordText.rectTransform, TopLeft, TopLeft, new Vector2(14f, -94f), new Vector2(278f, 46f));
        }

        private static void BuildVerticalDivider(RectTransform frame)
        {
            var div = HudStyle.MakeImage(frame, "VerticalDivider", HudStyle.WitcherVerticalDivider, Color.white);
            HudStyle.Place(div.rectTransform, TopLeft, TopLeft, new Vector2(344f, -120f), new Vector2(4f, 636f));
        }

        private void BuildPages(RectTransform frame)
        {
            var container = HudStyle.MakeRect(frame, "PagesContainer");
            HudStyle.Place(container, TopLeft, TopLeft, new Vector2(368f, -132f), new Vector2(988f, 456f));

            for (var i = 0; i < _pages.Length; i++)
            {
                var page = HudStyle.MakeRect(container, $"Page_{i}");
                HudStyle.Stretch(page);
                _pages[i] = page.gameObject;
            }

            BuildGameplayPage((RectTransform)_pages[0].transform);
            BuildControlsPage((RectTransform)_pages[1].transform);
            BuildAudioPage((RectTransform)_pages[2].transform);
            BuildDisplayPage((RectTransform)_pages[3].transform);
        }

        private void BuildGameplayPage(RectTransform page)
        {
            var row0 = CreateRow(page, 0, "Raunt Süresi",
                "Hedefi tutturmak için kaç saniyen var? Yeni koşuda geçerli olur.");
            BuildStepperControl(row0, out _durationValue, _durationPips, 3,
                () => GamePreferences.StepDuration(-1),
                () => GamePreferences.StepDuration(1));

            var row1 = CreateRow(page, 1, "Zorluk Seviyesi", DifficultyDescription);
            BuildStepperControl(row1, out _difficultyValue, _difficultyPips, 3,
                () =>
                {
                    GamePreferences.StepDifficulty(-1);
                    ShowDescription("Zorluk Seviyesi", DifficultyDescription());
                },
                () =>
                {
                    GamePreferences.StepDifficulty(1);
                    ShowDescription("Zorluk Seviyesi", DifficultyDescription());
                });

            var row2 = CreateRow(page, 2, "Kariyer Kaydı",
                "Şan, rütbe, görev ve rekorların hepsini siler. Geri alınamaz.");
            _resetRecordsButton = BuildRowButton(row2, "Sıfırla", 220f, OnResetRecordsClicked);

            var row3 = CreateRow(page, 3, "Kılıç Modu", SwordModeDescription);
            BuildToggleStepperControl(row3, out _swordModeValue, out _swordModeDot,
                () =>
                {
                    GamePreferences.ToggleSwordMode();
                    ShowDescription("Kılıç Modu", SwordModeDescription());
                });
        }

        private void BuildControlsPage(RectTransform page)
        {
            var row0 = CreateRow(page, 0, "Fareyle Oyna",
                "Telefonsuz oynamak için. Sol tıkla savur, sağ tıkı basılı tutup kılıcı çevir (kısayol: F2).");
            BuildToggleStepperControl(row0, out _fakePhoneValue, out _fakePhoneDot, ToggleFakePhoneFromSettings);

            var row1 = CreateRow(page, 1, "Fare Hassasiyeti",
                "Fareyle oynarken kılıcın ne kadar hızlı döneceği.");
            BuildSliderControl(row1, 0.10f, 0.60f, out _sensitivitySlider, out _sensitivityValue,
                val => GamePreferences.SetMouseSensitivity(val));

            var row2 = CreateRow(page, 2, "Telefon",
                "Telefonu bağlar ve kılıcı ekrana hizalar. Dövüşte kayarsa telefondaki Yeniden Ortala da olur.");
            BuildRowButton(row2, "Kalibrasyon", 230f, OnCalibrateClicked);

            var row3 = CreateRow(page, 3, "Telefonla Seçim",
                "Menülerde kılıcı bir düğmeye doğrultup tutunca seçilir. Kapalıysa menüler sadece fareyle çalışır.");
            BuildToggleStepperControl(row3, out _swordPointerValue, out _swordPointerDot, UiPreferences.ToggleSwordPointer);

            var row4 = CreateRow(page, 4, "Kılıç Eli",
                "Solaksan Sol yap: kılıç ekranın soluna geçer. Saldırı yönleri değişmez, nereye savurursan oraya vurur.");
            BuildToggleStepperControl(row4, out _swordHandValue, out _swordHandDot, GamePreferences.ToggleSwordHand);

            var row5 = CreateRow(page, 5, "Telefon Titreşimi",
                "Vuruşta ve savuşturmada telefon elinde titrer. Kapatırsan pil daha az gider.");
            BuildToggleStepperControl(row5, out _vibrationValue, out _vibrationDot, GamePreferences.TogglePhoneVibration);
        }

        private void BuildAudioPage(RectTransform page)
        {
            var row0 = CreateRow(page, 0, "Genel Ses",
                "Bütün seslerin seviyesi.");
            BuildSliderControl(row0, 0f, 1f, out _masterVolumeSlider, out _masterVolumeValue,
                val => AudioPreferences.SetVolume(val));

            var row1 = CreateRow(page, 1, "Tüm Sesler",
                "Hepsini tek seferde kapatır ya da açar.");
            BuildToggleStepperControl(row1, out _muteValue, out _muteDot, AudioPreferences.ToggleMute);

            var row2 = CreateRow(page, 2, "Arena Ortam Sesi",
                "Tribündeki seyircinin uğultusu.");
            BuildSliderControl(row2, 0f, 1f, out _ambienceVolumeSlider, out _ambienceVolumeValue,
                val => AudioPreferences.SetAmbienceVolume(val));

            var rowMusic = CreateRow(page, 3, "Müzik",
                "Menü ve dövüş müziği.");
            BuildSliderControl(rowMusic, 0f, 1f, out _musicVolumeSlider, out _musicVolumeValue,
                val => AudioPreferences.SetMusicVolume(val));

            var row3 = CreateRow(page, 4, "Arayüz Sesleri",
                "Düğme ve menü sesleri.");
            BuildToggleStepperControl(row3, out _uiSoundsValue, out _uiSoundsDot, AudioPreferences.ToggleUiSounds);
        }

        private void BuildDisplayPage(RectTransform page)
        {
            var row0 = CreateRow(page, 0, "Ekran Modu",
                "Tam ekran ya da pencere.");
            BuildToggleStepperControl(row0, out _fullscreenValue, out _fullscreenDot,
                () => GamePreferences.SetFullscreen(!GamePreferences.Fullscreen));

            var row1 = CreateRow(page, 1, "Dikey Eşitleme (VSync)",
                "Görüntü yırtılmasını önler. Kılıç geç geliyorsa kapatmayı dene.");
            BuildToggleStepperControl(row1, out _vsyncValue, out _vsyncDot,
                () => GamePreferences.SetVSync(!GamePreferences.VSyncEnabled));

            var row2 = CreateRow(page, 2, "Kare Hızı Sınırı",
                "Sadece dikey eşitleme kapalıyken işler. Bilgisayar ısınıyorsa düşür.");
            BuildStepperControl(row2, out _fpsValue, _fpsPips, 4,
                () => GamePreferences.StepTargetFrameRate(-1),
                () => GamePreferences.StepTargetFrameRate(1));

            var row3 = CreateRow(page, 3, "Vuruş Efektleri",
                "Vuruşta kamera sarsıntısı, yakınlaşma ve ağır çekim. Başın dönüyorsa kapat.");
            BuildToggleStepperControl(row3, out _impactShakeValue, out _impactShakeDot, GamePreferences.ToggleImpactShake);

            var row4 = CreateRow(page, 4, "Gösterge Boyutu",
                "Can, süre, puan ve okların büyüklüğü. Ekrandan uzakta duruyorsan büyüt.");
            BuildStepperControl(row4, out _hudSizeValue, _hudSizePips, UiPreferences.HudSizeCount,
                () => UiPreferences.StepHudSize(-1),
                () => UiPreferences.StepHudSize(1));
        }

        private void BuildDescriptionBox(RectTransform frame)
        {
            var box = HudStyle.MakeImage(frame, "DescriptionBox", null, new Color(6f / 255f, 5f / 255f, 4f / 255f, 0.50f));
            HudStyle.Place(box.rectTransform, TopLeft, TopLeft, new Vector2(368f, -598f), new Vector2(964f, 156f));

            var divider = HudStyle.MakeImage(box.rectTransform, "TopDivider", HudStyle.Divider, HudStyle.WithAlpha(HudStyle.WitcherGold, 0.85f));
            HudStyle.Place(divider.rectTransform, TopCenter, Center, new Vector2(0f, -2f), new Vector2(964f, 4f));

            var diamond = HudStyle.MakeImage(box.rectTransform, "Diamond", HudStyle.WitcherDiamond, HudStyle.WitcherGold);
            HudStyle.Place(diamond.rectTransform, TopCenter, Center, new Vector2(0f, -2f), new Vector2(10f, 10f));

            _descTitle = HudStyle.MakeText(box.rectTransform, "DescTitle", 21, HudStyle.WitcherGold, TextAnchor.MiddleLeft);
            HudStyle.Place(_descTitle.rectTransform, TopLeft, TopLeft, new Vector2(20f, -18f), new Vector2(920f, 30f));

            _descBody = HudStyle.MakeText(box.rectTransform, "DescBody", 19, new Color32(198, 188, 168, 255), TextAnchor.UpperLeft);
            _descBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _descBody.lineSpacing = 1.28f;
            HudStyle.Place(_descBody.rectTransform, TopLeft, TopLeft, new Vector2(20f, -52f), new Vector2(924f, 92f));
        }

        private void BuildFooter(RectTransform frame)
        {
            var topRule = HudStyle.MakeImage(frame, "FooterRule", HudStyle.Divider, HudStyle.WithAlpha(HudStyle.WitcherGold, 0.85f));
            HudStyle.Place(topRule.rectTransform, TopCenter, Center, new Vector2(0f, -768f), new Vector2(1310f, 3f));

            var escWrap = HudStyle.MakeRect(frame, "EscCloseHint");
            HudStyle.Place(escWrap, TopLeft, Center, new Vector2(124f, -804f), new Vector2(196f, 40f));
            var escHit = escWrap.gameObject.AddComponent<Image>();
            escHit.color = Color.clear;
            escHit.raycastTarget = true;

            var badge = HudStyle.MakeImage(escWrap, "KeyBadge", HudStyle.WitcherKeyBadge, Color.white);
            badge.type = Image.Type.Sliced;
            HudStyle.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(58f, 30f));
            var badgeText = HudStyle.MakeText(badge.rectTransform, "Esc", 15, HudStyle.WitcherBrightGold, TextAnchor.MiddleCenter);
            HudStyle.Stretch(badgeText.rectTransform);
            badgeText.text = "ESC";

            var backText = HudStyle.MakeText(escWrap, "BackText", 20, HudStyle.WitcherBone, TextAnchor.MiddleLeft);
            HudStyle.Place(backText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(120f, 34f));
            backText.text = "Geri Dön";

            var escButton = escWrap.gameObject.AddComponent<WitcherButtonItem>();
            escButton.Init(null, backText, () =>
            {
                RoundAudio.PlayClick();
                Close(true);
            }, false);

            _defaultsButton = CreateWitcherButton(frame, "DefaultsButton", new Vector2(1078f, -804f), new Vector2(214f, 42f), "Varsayılanlar", OnDefaultsClicked);
            CreateWitcherButton(frame, "CloseButton", new Vector2(1272f, -804f), new Vector2(150f, 42f), "Kapat", () =>
            {
                RoundAudio.PlayClick();
                Close(true);
            });
        }

        private WitcherTabItem CreateTabItem(RectTransform parent, string name, float y, string title, Action clicked)
        {
            var rect = HudStyle.MakeRect(parent, name);
            HudStyle.Place(rect, TopLeft, TopLeft, new Vector2(24f, y), new Vector2(310f, 66f));

            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var bg = HudStyle.MakeImage(rect, "Background", HudStyle.WitcherTabActive, Color.white);
            bg.type = Image.Type.Sliced;
            HudStyle.Stretch(bg.rectTransform);

            var diamond = HudStyle.MakeImage(rect, "Diamond", HudStyle.WitcherDiamond, HudStyle.WitcherGold);
            HudStyle.Place(diamond.rectTransform, new Vector2(0f, 0.5f), Center, new Vector2(24f, 0f), new Vector2(11f, 11f));

            var label = HudStyle.MakeText(rect, "Label", 22, HudStyle.WitcherMuted, TextAnchor.MiddleLeft);
            HudStyle.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(228f, 44f));
            label.text = title;

            var chevron = HudStyle.MakeImage(rect, "Chevron", HudStyle.WitcherChevron, HudStyle.WitcherGold);
            HudStyle.Place(chevron.rectTransform, new Vector2(1f, 0.5f), Center, new Vector2(-20f, 0f), new Vector2(12f, 12f));

            var tab = rect.gameObject.AddComponent<WitcherTabItem>();
            tab.Init(bg, diamond, label, chevron, clicked);
            return tab;
        }

        private RectTransform CreateRow(RectTransform page, int index, string labelText, string description)
        {
            return CreateRow(page, index, labelText, () => description);
        }

        private RectTransform CreateRow(RectTransform page, int index, string labelText, Func<string> descriptionProvider)
        {
            var row = HudStyle.MakeRect(page, $"Row_{index}");
            HudStyle.Place(row, TopLeft, TopLeft, new Vector2(0f, -index * 76f), new Vector2(964f, 66f));

            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var hoverBg = HudStyle.MakeImage(row, "HoverBg", HudStyle.WitcherRowHover, new Color(1f, 1f, 1f, 0f));
            hoverBg.type = Image.Type.Sliced;
            HudStyle.Stretch(hoverBg.rectTransform);

            var hairline = HudStyle.MakeImage(row, "Hairline", null, new Color(217f / 255f, 170f / 255f, 82f / 255f, 0.14f));
            HudStyle.Place(hairline.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(944f, 1f));

            var label = HudStyle.MakeText(row, "Label", 24, HudStyle.WitcherMuted, TextAnchor.MiddleLeft);
            HudStyle.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(430f, 44f));
            label.text = labelText;

            var hover = row.gameObject.AddComponent<WitcherRowHover>();
            hover.Init(hoverBg, label, labelText, descriptionProvider, ShowDescription);
            return row;
        }

        private static string SwordModeDescription()
        {
            return GamePreferences.SwordMode == SwordMode.Swing
                ? "Savurma: Saldırın algılanınca kılıç o yönde hazır bir savurma yapar, sonra telefonu takibe döner (kısayol: M ya da F4)."
                : "Birebir: Kılıç telefonun hareketini her an aynen takip eder, vuruş kılıç değince sayılır (kısayol: M ya da F4).";
        }

        private static string DifficultyDescription()
        {
            switch (GamePreferences.Difficulty)
            {
                case DifficultyPreset.Apprentice:
                    return "Çırak: Düşman geç tepki verir, savuşturmak için bol vaktin olur. Yeni koşuda geçerli olur.";
                case DifficultyPreset.Champion:
                    return "Şampiyon: Düşman dayanıklı ve hızlı, savuşturma süresi kısa. Yeni koşuda geçerli olur.";
                default:
                    return "Savaşçı: Dengeli. Yeni koşuda geçerli olur.";
            }
        }

        private void BuildStepperControl(RectTransform row, out Text valueText, List<Image> pips, int pipCount, Action onPrev, Action onNext)
        {
            var ctrl = HudStyle.MakeRect(row, "Stepper");
            HudStyle.Place(ctrl, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(440f, 54f));

            var leftBtn = CreateArrowButton(ctrl, "Prev", -404f, -1f, onPrev);
            var rightBtn = CreateArrowButton(ctrl, "Next", -18f, 1f, onNext);
            leftBtn.name = "Prev";
            rightBtn.name = "Next";

            var valY = pipCount > 0 ? 6f : 0f;
            valueText = HudStyle.MakeText(ctrl, "Value", 23, HudStyle.WitcherBone, TextAnchor.MiddleCenter);
            HudStyle.Place(valueText.rectTransform, new Vector2(1f, 0.5f), Center, new Vector2(-211f, valY), new Vector2(300f, 36f));

            if (pipCount > 0 && pips != null)
            {
                var startX = -211f - (pipCount - 1) * 9f;
                for (var i = 0; i < pipCount; i++)
                {
                    var pip = HudStyle.MakeImage(ctrl, $"Pip_{i}", HudStyle.WitcherDiamond, HudStyle.WitcherBronze);
                    HudStyle.Place(pip.rectTransform, new Vector2(1f, 0.5f), Center, new Vector2(startX + i * 18f, -18f), new Vector2(9f, 9f));
                    pips.Add(pip);
                }
            }
        }

        private void BuildToggleStepperControl(RectTransform row, out Text valueText, out Image statusDot, Action onToggle)
        {
            var ctrl = HudStyle.MakeRect(row, "ToggleStepper");
            HudStyle.Place(ctrl, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(440f, 54f));

            CreateArrowButton(ctrl, "Prev", -404f, -1f, onToggle);
            CreateArrowButton(ctrl, "Next", -18f, 1f, onToggle);

            statusDot = HudStyle.MakeImage(ctrl, "Dot", HudStyle.Knob, Color.white);
            HudStyle.Place(statusDot.rectTransform, new Vector2(1f, 0.5f), Center, new Vector2(-318f, 0f), new Vector2(12f, 12f));

            valueText = HudStyle.MakeText(ctrl, "Value", 23, HudStyle.WitcherBone, TextAnchor.MiddleCenter);
            HudStyle.Place(valueText.rectTransform, new Vector2(1f, 0.5f), Center, new Vector2(-204f, 0f), new Vector2(240f, 38f));
        }

        private static RectTransform CreateArrowButton(RectTransform parent, string name, float rightOffsetX, float scaleX, Action onClicked)
        {
            var btnRect = HudStyle.MakeRect(parent, name);
            HudStyle.Place(btnRect, new Vector2(1f, 0.5f), Center, new Vector2(rightOffsetX, 0f), new Vector2(64f, 60f));

            var hit = btnRect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            var icon = HudStyle.MakeImage(btnRect, "Chevron", HudStyle.WitcherChevron, HudStyle.WitcherMuted);
            HudStyle.Place(icon.rectTransform, Center, Center, Vector2.zero, new Vector2(20f, 20f));
            icon.rectTransform.localScale = new Vector3(scaleX, 1f, 1f);

            var arrow = btnRect.gameObject.AddComponent<WitcherArrowItem>();
            arrow.Init(icon, () =>
            {
                RoundAudio.PlayClick();
                onClicked?.Invoke();
            });
            return btnRect;
        }

        private void BuildSliderControl(RectTransform row, float min, float max, out Slider slider, out Text readout, Action<float> onChanged)
        {
            var ctrl = HudStyle.MakeRect(row, "SliderControl");
            HudStyle.Place(ctrl, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(440f, 54f));

            var sliderRect = HudStyle.MakeRect(ctrl, "Slider");
            HudStyle.Place(sliderRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(326f, 14f));

            var background = HudStyle.MakeImage(sliderRect, "Background", HudStyle.WitcherSliderTrack, Color.white);
            background.type = Image.Type.Sliced;
            background.raycastTarget = true;
            HudStyle.Stretch(background.rectTransform);

            var fillArea = HudStyle.MakeRect(sliderRect, "FillArea");
            HudStyle.Area(fillArea, 0.01f, 0.14f, 0.99f, 0.86f);
            var fill = HudStyle.MakeImage(fillArea, "Fill", HudStyle.WitcherSliderFill, Color.white);
            fill.type = Image.Type.Sliced;
            HudStyle.Stretch(fill.rectTransform);

            var handleArea = HudStyle.MakeRect(sliderRect, "HandleArea");
            HudStyle.Area(handleArea, 0.02f, 0f, 0.98f, 1f);
            var handle = HudStyle.MakeImage(handleArea, "Handle", HudStyle.WitcherDiamond, HudStyle.WitcherBrightGold);
            handle.preserveAspect = true;
            handle.raycastTarget = true;
            HudStyle.Place(handle.rectTransform, new Vector2(0f, 0.5f), Center, Vector2.zero, new Vector2(22f, 22f));

            slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            readout = HudStyle.MakeText(ctrl, "Readout", 22, HudStyle.WitcherBrightGold, TextAnchor.MiddleRight);
            HudStyle.Place(readout.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(92f, 36f));
        }

        private static WitcherButtonItem BuildRowButton(RectTransform row, string label, float width, Action onClicked)
        {
            return CreateWitcherButton(row, "ActionButton", new Vector2(946f - width * 0.5f, -33f), new Vector2(width, 42f), label, onClicked);
        }

        private static WitcherButtonItem CreateWitcherButton(RectTransform parent, string name, Vector2 pos, Vector2 size, string labelText, Action onClicked)
        {
            var rect = HudStyle.MakeRect(parent, name);
            HudStyle.Place(rect, TopLeft, Center, pos, size);

            var bg = HudStyle.MakeImage(rect, "Background", HudStyle.WitcherButton, Color.white);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;
            HudStyle.Stretch(bg.rectTransform);

            var text = HudStyle.MakeText(rect, "Label", 20, HudStyle.WitcherBone, TextAnchor.MiddleCenter);
            HudStyle.Area(text.rectTransform, 0.06f, 0.08f, 0.94f, 0.92f);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 20;
            text.text = labelText;

            var btn = rect.gameObject.AddComponent<WitcherButtonItem>();
            btn.Init(bg, text, () =>
            {
                RoundAudio.PlayClick();
                onClicked?.Invoke();
            }, true);
            return btn;
        }

        private void SelectCategory(int index, bool resetTimed)
        {
            _activeCategory = Mathf.Clamp(index, 0, _pages.Length - 1);
            if (_categorySubtitle != null) _categorySubtitle.text = CategoryTitles[_activeCategory];

            for (var i = 0; i < _pages.Length; i++)
                if (_pages[i] != null) _pages[i].SetActive(i == _activeCategory);

            for (var i = 0; i < _tabs.Count; i++)
                _tabs[i].SetSelected(i == _activeCategory);

            if (resetTimed)
            {
                _resetRecordsConfirmUntil = 0f;
                _defaultsConfirmUntil = 0f;
            }

            ShowDescription(CategoryTitles[_activeCategory], CategoryOverviews[_activeCategory]);
        }

        private void ShowDescription(string title, string body)
        {
            if (_descTitle != null) _descTitle.text = title;
            if (_descBody != null) _descBody.text = body;
        }

        private void ToggleFakePhoneFromSettings()
        {
            CombatInputGate.ToggleFakePhone();
            SyncAll();
            RefreshConnection();
        }

        private void OnResetRecordsClicked()
        {
            var now = Time.unscaledTime;
            if (_resetRecordsConfirmUntil > now)
            {
                _resetRecordsConfirmUntil = 0f;
                _resetRecordsDoneUntil = now + 1.6f;
                GamePreferences.ResetRecords();
                UpdateTimedButtonStates(now);
                return;
            }
            _resetRecordsConfirmUntil = now + 3f;
            UpdateTimedButtonStates(now);
        }

        private void OnCalibrateClicked()
        {
            PhoneSetupScreen.Ensure(gameObject).Open(result =>
            {
                if (result == PhoneSetupResult.UseMouse) CombatInputGate.SetFakePhone(true);
                SyncAll();
                RefreshConnection();
            });
        }

        private void OnDefaultsClicked()
        {
            var now = Time.unscaledTime;
            if (_defaultsConfirmUntil > now)
            {
                _defaultsConfirmUntil = 0f;
                _defaultsDoneUntil = now + 1.6f;
                GamePreferences.ResetAllDefaults();
                UiPreferences.ResetDefaults();
                UpdateTimedButtonStates(now);
                return;
            }
            _defaultsConfirmUntil = now + 3f;
            UpdateTimedButtonStates(now);
        }

        private void UpdateTimedButtonStates(float now)
        {
            if (_resetRecordsButton != null)
            {
                if (_resetRecordsConfirmUntil > now)
                    _resetRecordsButton.SetText("Emin misin?");
                else if (_resetRecordsDoneUntil > now)
                    _resetRecordsButton.SetText("Sıfırlandı");
                else
                    _resetRecordsButton.SetText("Sıfırla");
            }

            if (_defaultsButton != null)
            {
                if (_defaultsConfirmUntil > now)
                    _defaultsButton.SetText("Sıfırla?");
                else if (_defaultsDoneUntil > now)
                    _defaultsButton.SetText("Sıfırlandı ✓");
                else
                    _defaultsButton.SetText("Varsayılanlar");
            }
        }

        private void SyncAll()
        {
            GamePreferences.EnsureLoaded();
            AudioPreferences.EnsureLoaded();

            if (_durationValue != null)
            {
                _durationValue.text = $"{GamePreferences.RoundDurationSeconds} sn";
                var activeDur = GamePreferences.RoundDurationSeconds == 45 ? 0 : GamePreferences.RoundDurationSeconds == 60 ? 1 : 2;
                SyncPips(_durationPips, activeDur);
            }

            if (_difficultyValue != null)
            {
                _difficultyValue.text = GamePreferences.DifficultyShortLabel(GamePreferences.Difficulty);
                SyncPips(_difficultyPips, (int)GamePreferences.Difficulty);
            }

            var fakeActive = CombatInputGate.IsFakePhoneActiveOrRestorable;
            if (_fakePhoneValue != null) _fakePhoneValue.text = fakeActive ? "Açık" : "Kapalı";
            if (_fakePhoneDot != null) _fakePhoneDot.color = fakeActive ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);

            var swingMode = GamePreferences.SwordMode == SwordMode.Swing;
            if (_swordModeValue != null) _swordModeValue.text = GamePreferences.SwordModeLabel();
            if (_swordModeDot != null) _swordModeDot.color = swingMode ? new Color32(196, 146, 52, 255) : new Color32(82, 186, 102, 255);
            if (_vibrationValue != null) _vibrationValue.text = GamePreferences.PhoneVibrationEnabled ? "Açık" : "Kapalı";
            if (_vibrationDot != null) _vibrationDot.color = GamePreferences.PhoneVibrationEnabled ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);
            if (_swordHandValue != null) _swordHandValue.text = GamePreferences.LeftHanded ? "Sol" : "Sağ";
            if (_swordHandDot != null) _swordHandDot.color = GamePreferences.LeftHanded ? new Color32(196, 146, 52, 255) : new Color32(82, 186, 102, 255);
            if (_impactShakeValue != null) _impactShakeValue.text = GamePreferences.ImpactShakeEnabled ? "Açık" : "Kapalı";
            if (_impactShakeDot != null) _impactShakeDot.color = GamePreferences.ImpactShakeEnabled ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);

            if (_swordPointerValue != null) _swordPointerValue.text = UiPreferences.SwordPointer ? "Açık" : "Kapalı";
            if (_swordPointerDot != null) _swordPointerDot.color = UiPreferences.SwordPointer ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);
            if (_hudSizeValue != null)
            {
                _hudSizeValue.text = UiPreferences.HudSizeLabel;
                SyncPips(_hudSizePips, UiPreferences.HudSize);
            }

            if (_sensitivitySlider != null) _sensitivitySlider.SetValueWithoutNotify(GamePreferences.MouseSensitivity);
            if (_sensitivityValue != null) _sensitivityValue.text = GamePreferences.MouseSensitivity.ToString("0.00", Culture);

            if (_masterVolumeSlider != null) _masterVolumeSlider.SetValueWithoutNotify(AudioPreferences.EffectiveVolume);
            if (_masterVolumeValue != null) _masterVolumeValue.text = $"%{Mathf.RoundToInt(AudioPreferences.EffectiveVolume * 100f)}";

            var unmuted = !AudioPreferences.Muted;
            if (_muteValue != null) _muteValue.text = unmuted ? "Açık" : "Sessiz";
            if (_muteDot != null) _muteDot.color = unmuted ? new Color32(82, 186, 102, 255) : new Color32(174, 62, 46, 255);

            if (_musicVolumeSlider != null) _musicVolumeSlider.SetValueWithoutNotify(AudioPreferences.MusicVolume);
            if (_musicVolumeValue != null) _musicVolumeValue.text = $"%{Mathf.RoundToInt(AudioPreferences.MusicVolume * 100f)}";
            if (_ambienceVolumeSlider != null) _ambienceVolumeSlider.SetValueWithoutNotify(AudioPreferences.AmbienceVolume);
            if (_ambienceVolumeValue != null) _ambienceVolumeValue.text = $"%{Mathf.RoundToInt(AudioPreferences.AmbienceVolume * 100f)}";

            if (_uiSoundsValue != null) _uiSoundsValue.text = AudioPreferences.UiSoundsEnabled ? "Açık" : "Kapalı";
            if (_uiSoundsDot != null) _uiSoundsDot.color = AudioPreferences.UiSoundsEnabled ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);

            if (_fullscreenValue != null) _fullscreenValue.text = GamePreferences.Fullscreen ? "Tam Ekran" : "Pencere";
            if (_fullscreenDot != null) _fullscreenDot.color = GamePreferences.Fullscreen ? new Color32(82, 186, 102, 255) : new Color32(196, 146, 52, 255);

            if (_vsyncValue != null) _vsyncValue.text = GamePreferences.VSyncEnabled ? "Açık" : "Kapalı";
            if (_vsyncDot != null) _vsyncDot.color = GamePreferences.VSyncEnabled ? new Color32(82, 186, 102, 255) : new Color32(142, 62, 54, 255);

            if (_fpsValue != null)
            {
                _fpsValue.text = GamePreferences.TargetFrameRateLabel();
                var fpsIndex = GamePreferences.TargetFrameRate == 60 ? 1 : GamePreferences.TargetFrameRate == 120 ? 2 : GamePreferences.TargetFrameRate == 144 ? 3 : 0;
                SyncPips(_fpsPips, fpsIndex);
            }

            if (_railRecordText != null)
            {
                _railRecordText.text = GamePreferences.BestScore > 0
                    ? $"Rekor: {GamePreferences.BestScore.ToString("N0", Culture)}\nEn İyi Raunt: {Mathf.Max(1, GamePreferences.BestRound)}  ·  Zafer: {GamePreferences.TotalDefeats}"
                    : "Henüz kayıtlı skor yok\nİlk düellonda kaydedilir";
            }
        }

        private static void SyncPips(List<Image> pips, int activeIndex)
        {
            for (var i = 0; i < pips.Count; i++)
            {
                if (pips[i] == null) continue;
                var active = i == activeIndex;
                pips[i].color = active ? HudStyle.WitcherBrightGold : HudStyle.WithAlpha(HudStyle.WitcherBronze, 0.48f);
                pips[i].rectTransform.localScale = active ? Vector3.one * 1.15f : Vector3.one * 0.85f;
            }
        }

        private void RefreshConnection()
        {
            if (_receiver == null) _receiver = FindAnyObjectByType<PhoneReceiver>();

            var hasRealPhone = _receiver != null && _receiver.IsConnected && _receiver.HasSample && !_receiver.LastSampleFromLocalhost;
            var hasFakePhone = CombatInputGate.IsFakePhoneActiveOrRestorable;

            string text;
            Color32 dotColor;
            if (hasRealPhone)
            {
                text = _receiver.DeviceName == "-" ? "Telefon bağlı" : $"Telefon bağlı ({_receiver.DeviceName})";
                dotColor = new Color32(82, 186, 102, 255);
            }
            else if (_receiver != null && _receiver.IsPairing)
            {
                text = "Telefon aranıyor…";
                dotColor = new Color32(217, 162, 52, 255);
            }
            else if (hasFakePhone)
            {
                text = "Fareyle oynuyorsun";
                dotColor = new Color32(217, 162, 52, 255);
            }
            else
            {
                text = "Telefon bağlı değil";
                dotColor = new Color32(186, 72, 56, 255);
            }

            if (_railConnText != null) _railConnText.text = text;
            if (_railConnDot != null) _railConnDot.color = dotColor;
        }

        private sealed class WitcherTabItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            private Image _bg;
            private Image _diamond;
            private Text _label;
            private Image _chevron;
            private Action _clicked;
            private bool _selected;
            private bool _hovered;

            public void Init(Image bg, Image diamond, Text label, Image chevron, Action clicked)
            {
                _bg = bg;
                _diamond = diamond;
                _label = label;
                _chevron = chevron;
                _clicked = clicked;
                Refresh();
            }

            public void SetSelected(bool selected)
            {
                _selected = selected;
                Refresh();
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (!_selected) RoundAudio.PlayHover();
                Refresh();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                Refresh();
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                _clicked?.Invoke();
            }

            private void Refresh()
            {
                if (_bg != null) _bg.color = _selected ? Color.white : _hovered ? new Color(1f, 1f, 1f, 0.34f) : new Color(1f, 1f, 1f, 0f);
                if (_diamond != null) _diamond.color = _selected ? HudStyle.WitcherBrightGold : _hovered ? HudStyle.WitcherGold : HudStyle.WithAlpha(HudStyle.WitcherBronze, 0.55f);
                if (_label != null) _label.color = _selected ? HudStyle.WitcherBone : _hovered ? new Color32(230, 217, 190, 255) : HudStyle.WitcherMuted;
                if (_chevron != null) _chevron.enabled = _selected;
            }
        }

        private sealed class WitcherRowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Image _bg;
            private Text _label;
            private string _title;
            private Func<string> _descriptionProvider;
            private Action<string, string> _onHover;

            public void Init(Image bg, Text label, string title, Func<string> descriptionProvider, Action<string, string> onHover)
            {
                _bg = bg;
                _label = label;
                _title = title;
                _descriptionProvider = descriptionProvider;
                _onHover = onHover;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_bg != null) _bg.color = Color.white;
                if (_label != null) _label.color = HudStyle.WitcherBone;
                RoundAudio.PlayHover();
                if (_onHover != null && !string.IsNullOrEmpty(_title) && _descriptionProvider != null)
                    _onHover(_title, _descriptionProvider());
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (_bg != null) _bg.color = new Color(1f, 1f, 1f, 0f);
                if (_label != null) _label.color = HudStyle.WitcherMuted;
            }
        }

        private sealed class WitcherArrowItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            private Image _icon;
            private Action _clicked;
            private bool _hovered;

            public void Init(Image icon, Action clicked)
            {
                _icon = icon;
                _clicked = clicked;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (_icon != null) _icon.color = HudStyle.WitcherBrightGold;
                transform.localScale = Vector3.one * 1.15f;
                RoundAudio.PlayHover();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                if (_icon != null) _icon.color = HudStyle.WitcherMuted;
                transform.localScale = Vector3.one;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (_hovered && _icon != null) _icon.color = HudStyle.WitcherBrightGold;
                _clicked?.Invoke();
            }
        }

        private sealed class WitcherButtonItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
        {
            private Image _bg;
            private Text _label;
            private Action _clicked;
            private bool _hasBg;
            private bool _hovered;

            public void Init(Image bg, Text label, Action clicked, bool hasBg)
            {
                _bg = bg;
                _label = label;
                _clicked = clicked;
                _hasBg = hasBg;
            }

            public void SetText(string value)
            {
                if (_label != null) _label.text = value;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (_hasBg && _bg != null) _bg.color = new Color(1.22f, 1.15f, 1.02f, 1f);
                if (_label != null) _label.color = HudStyle.WitcherBrightGold;
                RoundAudio.PlayHover();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                if (_hasBg && _bg != null) _bg.color = Color.white;
                if (_label != null) _label.color = HudStyle.WitcherBone;
                transform.localScale = Vector3.one;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                transform.localScale = Vector3.one * 0.97f;
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                transform.localScale = Vector3.one;
                if (_hasBg && _bg != null)
                    _bg.color = _hovered ? new Color(1.22f, 1.15f, 1.02f, 1f) : Color.white;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                _clicked?.Invoke();
            }
        }
    }
}
