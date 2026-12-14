using System.Collections.Generic;
using System.Globalization;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    public class RoundHud : MonoBehaviour
    {
        private const float FloaterReachX = 390f;
        private const float FloaterReachY = 175f;
        private const float SafeMarginSide = 300f;
        private const float SafeMarginBottom = 180f;
        private const float SafeMarginTop = 260f;
        private const float HoleXMin = 0.153f;
        private const float HoleXMax = 0.850f;
        private const float HoleYMin = 0.307f;
        private const float HoleYMax = 0.705f;

        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Color TagOutline = new Color(0.16f, 0.06f, 0.05f, 0.9f);

        public RoundManager round;
        public string enemyName = "Savaşçı";

        private sealed class Floater
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Image ribbon;
            public Text text;
            public Vector2 start;
            public Vector2 direction;
            public float age;
            public float life;
        }

        private readonly List<Floater> _floaters = new List<Floater>();
        private readonly Stack<Floater> _floaterPool = new Stack<Floater>();
        private readonly Dictionary<long, float> _incomingAngles = new Dictionary<long, float>();
        private AttackDetector _detector;

        private RectTransform _canvasRect;
        private RectTransform _content;
        private RectTransform _floaterLayer;
        private RectTransform _comboRoot;
        private RectTransform _bannerRect;
        private RectTransform _parryCalloutRect;
        private RectTransform _parryGuideRoot;
        private RectTransform _endPanel;
        private Image _flash;
        private Image _parryEdge;
        private Image _parryGuideGlow;
        private Image _parryGuideCore;
        private Image _parryGuideTip;
        private Image[] _parryGuideChevrons;
        private Image _healthFront;
        private Image _healthTrail;
        private Image _comboImage;
        private Image _endRibbon;
        private Text _healthText;
        private Text _nameText;
        private Text _roundBadgeText;
        private Text _timerText;
        private Text _scoreText;
        private Text _comboText;
        private Text _bannerText;
        private Text _endTitle;
        private Text _endScore;
        private Text _endDetail;
        private Text _endRecord;
        private Text _endHint;
        private Text _lockText;
        private Text _parryCalloutTitle;
        private Text _parryCalloutSub;
        private Text _parryCompactText;
        private Text _stunText;
        private Image _parryCompactBar;
        private Image _stunBar;
        private CanvasGroup _comboGroup;
        private CanvasGroup _bannerGroup;
        private CanvasGroup _parryCalloutGroup;
        private CanvasGroup _parryGuideGroup;
        private CanvasGroup _parryCompactGroup;
        private CanvasGroup _stunGroup;
        private CanvasGroup _endGroup;
        private CanvasGroup _lockGroup;
        private EnemyCombatTelegraph _telegraph;
        private MainMenu _mainMenu;
        private Transform _enemy;

        private RoundState _state = RoundState.NotStarted;
        private Color _flashColor;
        private float _flashAlpha;
        private float _shake;
        private float _healthShown = 1f;
        private float _trailShown = 1f;
        private float _trailHold;
        private float _scoreShown;
        private float _scorePunch;
        private float _comboPunch;
        private float _comboAlpha;
        private float _bannerAge = 999f;
        private float _bannerLife;
        private float _parryCalloutAge = 999f;
        private float _parryCalloutLife = 1.35f;
        private float _guideSuccessTimer;
        private float _lastGuideAngle;
        private int _lastCombo;
        private int _comboShown;
        private int _startCount;
        private float _lastWeakWarningAt = -10f;

        private void Start()
        {
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _mainMenu = FindAnyObjectByType<MainMenu>();
            var target = FindAnyObjectByType<SwordTarget>();
            if (target != null) _enemy = target.transform;
            _detector = FindAnyObjectByType<AttackDetector>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            HudStyle.EnsureEventSystem();
            Build();
            round.ResultApplied += OnResult;
            round.WeakSwingRejected += OnWeakSwing;
            round.SpecialHitTriggered += OnSpecialHit;
            round.ParryResolved += OnParryResolved;
            if (_detector != null) _detector.AttackEmitted += OnAttack;
        }

        private void OnDestroy()
        {
            if (round != null)
            {
                round.ResultApplied -= OnResult;
                round.WeakSwingRejected -= OnWeakSwing;
                round.SpecialHitTriggered -= OnSpecialHit;
                round.ParryResolved -= OnParryResolved;
            }
            if (_detector != null) _detector.AttackEmitted -= OnAttack;
        }

        private void OnAttack(AttackEvent attack)
        {
            if (_incomingAngles.Count > 64) _incomingAngles.Clear();
            _incomingAngles[attack.AttackId] = attack.IncomingAngle;
        }

        private void Update()
        {
            var model = round.Model;
            var dt = Time.unscaledDeltaTime;
            _content.gameObject.SetActive(model.State != RoundState.NotStarted);
            if (model.StartCount != _startCount)
            {
                _startCount = model.StartCount;
                BeginDisplay(model);
            }
            if (model.State != _state)
            {
                _state = model.State;
                if (_state == RoundState.Finished) ShowEndSummary(model);
                else if (_state == RoundState.NotStarted) ClearEffects();
            }

            AnimateHealth(model, dt);
            AnimateParryPrompt(model, dt);
            AnimateParryGuide(model, dt);
            AnimatePlayerStun(model, dt);
            AnimateLockWarning(model, dt);
            AnimateScore(model, dt);
            AnimateCombo(model, dt);
            AnimateTimer(model);
            AnimateFloaters(dt);
            AnimateBanner(dt);
            AnimateParryCallout(dt);
            AnimateEndPanel(model, dt);
            AnimateFlashAndShake(dt);
        }

        private static Text Label(Transform parent, string name, int size, Color color, float xMin, float yMin, float xMax, float yMax)
        {
            var text = HudStyle.MakeText(parent, name, size, color, TextAnchor.MiddleCenter);
            HudStyle.Area(text.rectTransform, xMin, yMin, xMax, yMax);
            return text;
        }

        private static Image MakeFilled(Transform parent, string name, string spriteName)
        {
            var image = HudStyle.MakeSprite(parent, name, spriteName);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Area(image.rectTransform, HoleXMin, HoleYMin, HoleXMax, HoleYMax);
            return image;
        }

        private void Build()
        {
            var canvasObject = new GameObject("RoundHud Canvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            _canvasRect = (RectTransform)canvasObject.transform;

            _parryEdge = HudStyle.MakeImage(_canvasRect, "ParryEdge", HudStyle.Radial, Color.clear);
            HudStyle.Stretch(_parryEdge.rectTransform);

            _flash = HudStyle.MakeImage(_canvasRect, "Flash", HudStyle.Radial, Color.clear);
            HudStyle.Stretch(_flash.rectTransform);

            _content = HudStyle.MakeRect(_canvasRect, "Content");
            HudStyle.Stretch(_content);
            BuildHealth();
            BuildLockWarning();
            BuildParryGuide();
            BuildStunBanner();
            BuildTimer();
            BuildScore();
            BuildCombo();

            _floaterLayer = HudStyle.MakeRect(_canvasRect, "Floaters");
            HudStyle.Stretch(_floaterLayer);

            BuildBanner();
            BuildParryCallout();
            BuildEndPanel();
        }

        private void BuildHealth()
        {
            var root = HudStyle.MakeRect(_content, "Health");
            HudStyle.Place(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), Vector2.zero);
            HudStyle.FitWidth(root, HudStyle.Load("health_frame"), 620f);

            var track = HudStyle.MakeSprite(root, "Track", "bar_track");
            HudStyle.Area(track.rectTransform, HoleXMin, HoleYMin, HoleXMax, HoleYMax);
            _healthTrail = MakeFilled(root, "Trail", "bar_trail");
            _healthFront = MakeFilled(root, "Front", "bar_front");
            var frame = HudStyle.MakeSprite(root, "Frame", "health_frame");
            HudStyle.Stretch(frame.rectTransform);

            _healthText = Label(root, "HealthText", 28, HudStyle.Cream, HoleXMin, HoleYMin, HoleXMax, HoleYMax);
            HudStyle.AddOutline(_healthText, TagOutline, 2f);

            var banner = HudStyle.MakeSprite(_content, "NameBanner", "name_banner");
            HudStyle.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), Vector2.zero);
            HudStyle.FitWidth(banner.rectTransform, banner.sprite, 380f);
            _nameText = Label(banner.rectTransform, "Name", 34, HudStyle.Ink, 0.22f, 0.30f, 0.78f, 0.72f);
            _nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _nameText.resizeTextForBestFit = true;
            _nameText.resizeTextMinSize = 18;
            _nameText.resizeTextMaxSize = 34;
            _nameText.text = enemyName;
        }

        private void BuildLockWarning()
        {
            var ribbon = HudStyle.MakeSprite(_content, "LockWarning", "ribbon_gold");
            HudStyle.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), Vector2.zero);
            HudStyle.FitWidth(ribbon.rectTransform, ribbon.sprite, 460f);
            _lockGroup = ribbon.gameObject.AddComponent<CanvasGroup>();
            _lockGroup.alpha = 0f;

            _lockText = Label(ribbon.rectTransform, "Text", 21, HudStyle.Ink, 0.14f, 0.22f, 0.86f, 0.84f);
            _lockText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lockText.resizeTextForBestFit = true;
            _lockText.resizeTextMinSize = 14;
            _lockText.resizeTextMaxSize = 21;
        }

        private void BuildParryGuide()
        {
            _parryGuideRoot = HudStyle.MakeRect(_content, "ParryGuide");
            HudStyle.Place(_parryGuideRoot, Center, Center, new Vector2(0f, -55f), new Vector2(400f, 72f));
            _parryGuideGroup = _parryGuideRoot.gameObject.AddComponent<CanvasGroup>();
            _parryGuideGroup.alpha = 0f;

            _parryGuideGlow = HudStyle.MakeImage(_parryGuideRoot, "Glow", HudStyle.SlashLine, HudStyle.Gold);
            HudStyle.Place(_parryGuideGlow.rectTransform, Center, Center, Vector2.zero, new Vector2(400f, 48f));

            _parryGuideCore = HudStyle.MakeImage(_parryGuideRoot, "Core", HudStyle.SlashLine, HudStyle.Cream);
            _parryGuideCore.type = Image.Type.Filled;
            _parryGuideCore.fillMethod = Image.FillMethod.Horizontal;
            _parryGuideCore.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Place(_parryGuideCore.rectTransform, Center, Center, Vector2.zero, new Vector2(368f, 14f));

            _parryGuideChevrons = new Image[3];
            for (var i = 0; i < _parryGuideChevrons.Length; i++)
            {
                var chevron = HudStyle.MakeImage(_parryGuideRoot, $"Chevron_{i}", HudStyle.SlashArrow, HudStyle.Cream);
                HudStyle.Place(chevron.rectTransform, Center, Center, Vector2.zero, new Vector2(34f, 34f));
                _parryGuideChevrons[i] = chevron;
            }

            _parryGuideTip = HudStyle.MakeImage(_parryGuideRoot, "Tip", HudStyle.SlashArrow, HudStyle.Gold);
            HudStyle.Place(_parryGuideTip.rectTransform, Center, Center, new Vector2(182f, 0f), new Vector2(52f, 52f));

            var compact = HudStyle.MakeRect(_content, "ParryCompact");
            HudStyle.Place(compact, Center, Center, new Vector2(0f, -188f), new Vector2(340f, 60f));
            _parryCompactGroup = compact.gameObject.AddComponent<CanvasGroup>();
            _parryCompactGroup.alpha = 0f;

            _parryCompactText = Label(compact, "Label", 28, HudStyle.Gold, 0f, 0.42f, 1f, 1f);
            HudStyle.AddOutline(_parryCompactText, TagOutline, 2.5f);

            var track = HudStyle.MakeImage(compact, "BarTrack", HudStyle.SliderTrack, Color.white);
            track.type = Image.Type.Sliced;
            HudStyle.Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(280f, 14f));

            _parryCompactBar = HudStyle.MakeImage(track.rectTransform, "BarFill", HudStyle.SliderFill, HudStyle.Gold);
            _parryCompactBar.type = Image.Type.Filled;
            _parryCompactBar.fillMethod = Image.FillMethod.Horizontal;
            _parryCompactBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Area(_parryCompactBar.rectTransform, 0.02f, 0.16f, 0.98f, 0.84f);
        }

        private void BuildStunBanner()
        {
            var container = HudStyle.MakeRect(_content, "StunBanner");
            HudStyle.Place(container, Center, Center, new Vector2(0f, -185f), new Vector2(460f, 112f));
            _stunGroup = container.gameObject.AddComponent<CanvasGroup>();
            _stunGroup.alpha = 0f;

            var bg = HudStyle.MakeImage(container, "Bg", HudStyle.SlicedPanel, Color.white);
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.45f;
            HudStyle.Stretch(bg.rectTransform);

            _stunText = Label(container, "Text", 26, HudStyle.Warning, 0.08f, 0.56f, 0.92f, 0.88f);

            var track = HudStyle.MakeImage(container, "Track", HudStyle.SliderTrack, Color.white);
            track.type = Image.Type.Sliced;
            HudStyle.Place(track.rectTransform, Center, Center, new Vector2(0f, -4f), new Vector2(340f, 18f));

            _stunBar = HudStyle.MakeImage(track.rectTransform, "Fill", HudStyle.SliderFill, HudStyle.Ruby);
            _stunBar.type = Image.Type.Filled;
            _stunBar.fillMethod = Image.FillMethod.Horizontal;
            _stunBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Area(_stunBar.rectTransform, 0.02f, 0.16f, 0.98f, 0.84f);

            var sub = Label(container, "Sub", 18, HudStyle.Ink, 0.08f, 0.10f, 0.92f, 0.34f);
            sub.text = "Kılıç kilitli · Kombo sıfırlandı";
        }

        private void BuildTimer()
        {
            var root = HudStyle.MakeRect(_content, "Timer");
            HudStyle.Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), Vector2.zero);
            HudStyle.FitWidth(root, HudStyle.Load("timer_medallion"), 150f);

            var pennant = HudStyle.MakeSprite(root, "Pennant", "pennant_timer");
            HudStyle.Place(pennant.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 30f), Vector2.zero);
            HudStyle.FitWidth(pennant.rectTransform, pennant.sprite, 74f);
            var medallion = HudStyle.MakeSprite(root, "Medallion", "timer_medallion");
            HudStyle.Stretch(medallion.rectTransform);

            _timerText = Label(root, "TimerText", 50, HudStyle.Ink, 0.18f, 0.15f, 0.82f, 0.64f);

            var roundRibbon = HudStyle.MakeSprite(_content, "RoundBadge", "ribbon_gold");
            HudStyle.Place(roundRibbon.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(115f, -312f), Vector2.zero);
            HudStyle.FitWidth(roundRibbon.rectTransform, roundRibbon.sprite, 195f);
            _roundBadgeText = Label(roundRibbon.rectTransform, "RoundText", 22, HudStyle.Ink, 0.14f, 0.20f, 0.86f, 0.84f);
            _roundBadgeText.text = "Raunt 1";
        }

        private void BuildScore()
        {
            var root = HudStyle.MakeRect(_content, "Score");
            HudStyle.Place(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -30f), Vector2.zero);
            HudStyle.FitWidth(root, HudStyle.Load("score_panel"), 340f);

            var pennant = HudStyle.MakeSprite(root, "Pennant", "pennant_score");
            HudStyle.Place(pennant.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 30f), Vector2.zero);
            HudStyle.FitWidth(pennant.rectTransform, pennant.sprite, 74f);
            var panel = HudStyle.MakeSprite(root, "Panel", "score_panel");
            HudStyle.Stretch(panel.rectTransform);

            var label = Label(root, "ScoreLabel", 38, HudStyle.Ink, 0.10f, 0.60f, 0.90f, 0.90f);
            label.text = "Puan";
            _scoreText = Label(root, "ScoreText", 78, HudStyle.Ink, 0.08f, 0.12f, 0.92f, 0.66f);
        }

        private void BuildCombo()
        {
            _comboRoot = HudStyle.MakeRect(_content, "Combo");
            HudStyle.Place(_comboRoot, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 175f), Vector2.zero);
            HudStyle.FitWidth(_comboRoot, HudStyle.Load("combo_bronze"), 200f);
            _comboGroup = _comboRoot.gameObject.AddComponent<CanvasGroup>();
            _comboGroup.alpha = 0f;

            _comboImage = HudStyle.MakeSprite(_comboRoot, "Medallion", "combo_bronze");
            HudStyle.Stretch(_comboImage.rectTransform);

            var label = Label(_comboRoot, "ComboLabel", 28, HudStyle.Ink, 0.20f, 0.64f, 0.80f, 0.80f);
            label.text = "Kombo";
            _comboText = Label(_comboRoot, "ComboText", 58, HudStyle.Ink, 0.20f, 0.44f, 0.80f, 0.66f);
        }

        private void BuildBanner()
        {
            _bannerRect = HudStyle.MakeRect(_canvasRect, "Banner");
            HudStyle.Place(_bannerRect, Center, Center, new Vector2(0f, 150f), Vector2.zero);
            HudStyle.FitWidth(_bannerRect, HudStyle.Load("scroll_seal"), 460f);
            _bannerGroup = _bannerRect.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;

            var scroll = HudStyle.MakeSprite(_bannerRect, "Scroll", "scroll_seal");
            HudStyle.Stretch(scroll.rectTransform);
            _bannerText = Label(_bannerRect, "BannerText", 64, HudStyle.Ink, 0.36f, 0.22f, 0.90f, 0.78f);
        }

        private void BuildParryCallout()
        {
            _parryCalloutRect = HudStyle.MakeRect(_canvasRect, "ParryCallout");
            HudStyle.Place(_parryCalloutRect, Center, Center, new Vector2(0f, 55f), new Vector2(680f, 170f));
            _parryCalloutGroup = _parryCalloutRect.gameObject.AddComponent<CanvasGroup>();
            _parryCalloutGroup.alpha = 0f;

            _parryCalloutTitle = Label(_parryCalloutRect, "Title", 76, HudStyle.Gold, 0f, 0.36f, 1f, 1f);
            HudStyle.AddOutline(_parryCalloutTitle, TagOutline, 3.5f);

            _parryCalloutSub = Label(_parryCalloutRect, "Sub", 34, HudStyle.Cream, 0f, 0f, 1f, 0.38f);
            HudStyle.AddOutline(_parryCalloutSub, TagOutline, 2.5f);
        }

        private void BuildEndPanel()
        {
            var group = HudStyle.MakeRect(_canvasRect, "EndScreen");
            HudStyle.Stretch(group);
            _endGroup = group.gameObject.AddComponent<CanvasGroup>();
            _endGroup.alpha = 0f;
            _endGroup.blocksRaycasts = false;
            _endGroup.interactable = false;

            var dim = HudStyle.MakeImage(group, "Dim", null, new Color(0.08f, 0.05f, 0.03f, 0.55f));
            dim.raycastTarget = true;
            HudStyle.Stretch(dim.rectTransform);

            var panel = HudStyle.MakeSprite(group, "Panel", "end_panel");
            _endPanel = panel.rectTransform;
            HudStyle.Place(_endPanel, Center, Center, new Vector2(0f, 55f), Vector2.zero);
            HudStyle.FitWidth(_endPanel, panel.sprite, 920f);

            _endTitle = Label(_endPanel, "Title", 50, HudStyle.Ink, 0.24f, 0.70f, 0.90f, 0.87f);
            _endTitle.text = "Raunt bitti";
            _endScore = Label(_endPanel, "Score", 90, HudStyle.Ink, 0.24f, 0.43f, 0.90f, 0.70f);
            _endDetail = Label(_endPanel, "Detail", 24, HudStyle.Ink, 0.24f, 0.23f, 0.90f, 0.43f);
            _endDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
            _endDetail.resizeTextForBestFit = true;
            _endDetail.resizeTextMinSize = 16;
            _endDetail.resizeTextMaxSize = 24;
            _endRecord = Label(_endPanel, "Record", 25, HudStyle.Ink, 0.24f, 0.11f, 0.90f, 0.23f);

            _endRibbon = HudStyle.MakeSprite(_endPanel, "Ribbon", "ribbon_gold");
            HudStyle.Place(_endRibbon.rectTransform, new Vector2(0.57f, 0.02f), Center, Vector2.zero, Vector2.zero);
            HudStyle.FitWidth(_endRibbon.rectTransform, _endRibbon.sprite, 420f);
            var ribbonText = Label(_endRibbon.rectTransform, "RibbonText", 44, HudStyle.Ink, 0.12f, 0.20f, 0.88f, 0.85f);
            ribbonText.text = "Yeni rekor!";

            AddEndButton(group, "NextRound", -165f, -220f, "Sonraki Raunt", NextRoundClicked);
            AddEndButton(group, "MainMenu", 165f, -220f, "Ana Menü", MainMenuClicked);

            _endHint = HudStyle.MakeText(group, "Hint", 26, HudStyle.Cream, TextAnchor.MiddleCenter);
            HudStyle.Place(_endHint.rectTransform, Center, Center, new Vector2(0f, -300f), new Vector2(900f, 44f));
            HudStyle.AddOutline(_endHint, TagOutline, 2f);
            _endHint.text = $"{round.restartKey} ile sonraki raunt · Esc ile ana menü";
        }

        private static void AddEndButton(Transform parent, string name, float x, float y, string label, System.Action clicked)
        {
            var button = MenuButton.Create(parent, name, 280f, label, 30, clicked);
            HudStyle.Place(button.GetComponent<RectTransform>(), Center, Center, new Vector2(x, y), button.GetComponent<RectTransform>().sizeDelta);
        }

        private void NextRoundClicked()
        {
            CombatInputGate.Release("round_end");
            round.NextRound();
        }

        private void MainMenuClicked()
        {
            CombatInputGate.Suspend("main_menu");
            CombatInputGate.Release("round_end");
            round.ReturnToMenu();
            if (_mainMenu != null) _mainMenu.Open();
        }

        private void BeginDisplay(RoundModel model)
        {
            CombatInputGate.Release("round_end");
            _scoreShown = 0f;
            _healthShown = 1f;
            _trailShown = 1f;
            _lastCombo = 0;
            _comboShown = 0;
            _comboAlpha = 0f;
            _nameText.text = EnemyCombatTelegraph.TitleForRound(Mathf.Max(1, model.RoundNumber));
            _roundBadgeText.text = $"Raunt {Mathf.Max(1, model.RoundNumber)}";
            ShowBanner(model.RoundNumber > 1 ? $"Raunt {model.RoundNumber}!" : "Başla!", 1.1f);
        }

        private void ShowEndSummary(RoundModel model)
        {
            CombatInputGate.Suspend("round_end");
            var newRecord = GamePreferences.RecordRoundResult(model.Score, model.RoundNumber, model.Defeats);
            var attempts = model.Hits + model.Blocks + model.Misses;
            var ratio = attempts > 0 ? (float)(model.Hits + model.Parries) / attempts : 0f;
            var rank = ComputeRank(model.Score, model.Defeats, ratio);
            _endTitle.text = $"Raunt {Mathf.Max(1, model.RoundNumber)} · {rank}";
            var parrySuffix = model.Parries > 0 ? $" · Savuşturma {model.Parries}" : string.Empty;
            var accuracyText = attempts > 0 ? $" · Doğruluk %{(ratio * 100f):0}" : string.Empty;
            _endDetail.text = $"{model.Defeats} düşman düştü · en yüksek kombo x{model.BestCombo}{accuracyText}\nİsabet {model.Hits} · Engel {model.Blocks} · Iska {model.Misses}{parrySuffix}";
            _endRibbon.gameObject.SetActive(newRecord);
            _endRecord.text = newRecord ? string.Empty : $"Rekor: {GamePreferences.BestScore.ToString("N0", Culture)}";
            _endHint.text = $"{round.restartKey} ile sonraki raunt · Esc ile ana menü";
        }

        private static string ComputeRank(int score, int defeats, float ratio)
        {
            if (score >= 12000 || (defeats >= 4 && ratio >= 0.72f)) return "S · Efsane";
            if (score >= 7000 || (defeats >= 2 && ratio >= 0.60f)) return "A · Usta";
            if (score >= 3000 || defeats >= 1) return "B · Gladyatör";
            return "C · Çırak";
        }

        private void ClearEffects()
        {
            CombatInputGate.Release("round_end");
            for (var i = _floaters.Count - 1; i >= 0; i--)
            {
                var floater = _floaters[i];
                floater.rect.gameObject.SetActive(false);
                _floaterPool.Push(floater);
            }
            _floaters.Clear();
            _bannerAge = _bannerLife;
            _parryCalloutAge = _parryCalloutLife;
            _guideSuccessTimer = 0f;
            _flashAlpha = 0f;
            if (_parryEdge != null) _parryEdge.color = Color.clear;
            _shake = 0f;
            _endGroup.alpha = 0f;
            _lockGroup.alpha = 0f;
            if (_parryCompactGroup != null) _parryCompactGroup.alpha = 0f;
            if (_parryGuideGroup != null) _parryGuideGroup.alpha = 0f;
            if (_stunGroup != null) _stunGroup.alpha = 0f;
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            var direction = TakeIncomingDirection(result.AttackId);
            switch (result.Outcome)
            {
                case CombatOutcome.Hit:
                    Flash(HudStyle.Ruby, 0.42f);
                    _shake = Mathf.Max(_shake, 0.45f);
                    _trailHold = 0.35f;
                    _scorePunch = 1f;
                    SpawnTag("tag_hit", "İsabet +" + points.ToString("N0", Culture), 320f, 0.33f, 34, direction);
                    break;
                case CombatOutcome.Blocked:
                    Flash(HudStyle.Sapphire, 0.3f);
                    SpawnTag("tag_block", "Engellendi", 300f, 0.33f, 34, direction);
                    break;
                case CombatOutcome.Missed:
                    Flash(HudStyle.Amber, 0.28f);
                    SpawnTag("tag_miss", "Iskaladın", 250f, 0.40f, 32, direction);
                    break;
            }

            if (defeated)
            {
                Flash(HudStyle.Gold, 0.6f);
                _shake = 1f;
                ShowBanner("Düştü!", 1.4f);
            }
        }

        private void OnWeakSwing()
        {
            if (Time.unscaledTime - _lastWeakWarningAt < 0.75f) return;
            _lastWeakWarningAt = Time.unscaledTime;
            SpawnTag("tag_miss", "Geniş savur!", 270f, 0.38f, 30, Vector2.up);
        }

        private void OnSpecialHit(bool isPower, bool isGuardBreak)
        {
            if (isGuardBreak)
            {
                Flash(HudStyle.Gold, 0.45f);
                ShowBanner("Gard Kırıldı! +250", 1.15f);
            }
            else if (isPower)
            {
                SpawnTag("tag_hit", "Güçlü Kesik!", 300f, 0.33f, 30, Vector2.up);
            }
        }

        private void OnParryResolved(bool success, int points, bool defeated)
        {
            if (success)
            {
                _guideSuccessTimer = 0.28f;
                Flash(HudStyle.Gold, 0.78f);
                _shake = Mathf.Max(_shake, 0.95f);
                _trailHold = 0.35f;
                _scorePunch = 1f;
                ShowParryCallout(true, points, defeated);
            }
            else
            {
                Flash(HudStyle.Ruby, 0.72f);
                _shake = Mathf.Max(_shake, 1.0f);
            }
        }

        private void ShowParryCallout(bool success, int points, bool defeated)
        {
            if (!success || _parryCalloutTitle == null || _parryCalloutSub == null) return;
            _parryCalloutAge = 0f;
            _parryCalloutLife = 1.35f;
            _parryCalloutTitle.fontSize = 76;
            _parryCalloutTitle.color = HudStyle.Gold;
            _parryCalloutTitle.text = "SAVUŞTURDUN!";
            var total = points > 0 ? points : 300;
            _parryCalloutSub.text = defeated ? $"+{total} · DÜŞTÜ!" : $"+{total} · SERSEMLEDİ!";
        }

        private void Flash(Color color, float alpha)
        {
            _flashColor = color;
            _flashAlpha = Mathf.Max(_flashAlpha, alpha);
        }

        private void ShowBanner(string message, float life)
        {
            _bannerText.text = message;
            _bannerAge = 0f;
            _bannerLife = life;
        }

        private Vector2 TakeIncomingDirection(long attackId)
        {
            if (!_incomingAngles.TryGetValue(attackId, out var angle)) return Vector2.up;
            _incomingAngles.Remove(attackId);
            var radians = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private void SpawnTag(string spriteName, string message, float width, float textXMin, int size, Vector2 direction)
        {
            var offset = new Vector2(direction.x * FloaterReachX, direction.y * FloaterReachY);
            var start = ClampToSafeArea(EnemyAnchor() + offset) + Random.insideUnitCircle * 25f;

            Floater floater;
            if (_floaterPool.Count > 0)
            {
                floater = _floaterPool.Pop();
                floater.rect.gameObject.SetActive(true);
            }
            else
            {
                var root = HudStyle.MakeRect(_floaterLayer, "Tag");
                var ribbon = HudStyle.MakeSprite(root, "Ribbon", spriteName);
                HudStyle.Stretch(ribbon.rectTransform);
                var text = Label(root, "Label", size, HudStyle.Cream, textXMin, 0.18f, 0.93f, 0.82f);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                HudStyle.AddOutline(text, TagOutline, 2f);
                floater = new Floater
                {
                    rect = root,
                    group = root.gameObject.AddComponent<CanvasGroup>(),
                    ribbon = ribbon,
                    text = text
                };
            }

            HudStyle.Place(floater.rect, Center, Center, start, Vector2.zero);
            floater.ribbon.sprite = HudStyle.Load(spriteName);
            HudStyle.FitWidth(floater.rect, floater.ribbon.sprite, width);
            HudStyle.Area(floater.text.rectTransform, textXMin, 0.18f, 0.93f, 0.82f);
            floater.text.text = message;
            floater.text.resizeTextMaxSize = size;
            floater.group.alpha = 1f;
            floater.rect.localScale = Vector3.one;
            floater.start = start;
            floater.direction = direction;
            floater.age = 0f;
            floater.life = 1.1f;

            _floaters.Add(floater);
        }

        private Vector2 ClampToSafeArea(Vector2 point)
        {
            var rect = _canvasRect.rect;
            return new Vector2(
                Mathf.Clamp(point.x, rect.xMin + SafeMarginSide, rect.xMax - SafeMarginSide),
                Mathf.Clamp(point.y, rect.yMin + SafeMarginBottom, rect.yMax - SafeMarginTop));
        }

        private Vector2 EnemyAnchor()
        {
            var camera = Camera.main;
            if (camera == null || _enemy == null) return Vector2.zero;
            var screen = camera.WorldToScreenPoint(_enemy.position + Vector3.up * 1.5f);
            if (screen.z <= 0f) return Vector2.zero;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);
            return local;
        }

        private static string ComboSprite(int combo)
        {
            if (combo >= 10) return "combo_gold";
            if (combo >= 5) return "combo_silver";
            return "combo_bronze";
        }

        private void AnimateHealth(RoundModel model, float dt)
        {
            var target = model.EnemyMaxHealth > 0 ? (float)model.EnemyHealth / model.EnemyMaxHealth : 0f;
            if (_telegraph != null && _nameText != null)
            {
                var title = _telegraph.CurrentEnemyTitle;
                if (_nameText.text != title) _nameText.text = title;
            }
            _healthShown = Mathf.Lerp(_healthShown, target, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(_healthShown - target) < 0.002f) _healthShown = target;

            if (_trailHold > 0f) _trailHold -= dt;
            else _trailShown = Mathf.MoveTowards(_trailShown, _healthShown, 0.7f * dt);
            _trailShown = Mathf.Max(_trailShown, _healthShown);

            _healthFront.fillAmount = Mathf.Clamp01(_healthShown);
            _healthTrail.fillAmount = Mathf.Clamp01(_trailShown);

            var low = target > 0f && target <= 0.3f;
            var pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            _healthFront.color = Color.Lerp(Color.white, new Color(1f, 0.6f, 0.6f), pulse);
            _healthText.text = model.State == RoundState.Running && model.EnemyHealth <= 0
                ? "Yeniden doğuyor..."
                : $"{model.EnemyHealth} / {model.EnemyMaxHealth}";
        }

        private void AnimateParryPrompt(RoundModel model, float dt)
        {
            if (_parryCompactGroup == null) return;
            var active = model.State == RoundState.Running && _telegraph != null && _telegraph.IsCounterActive;
            var stunned = model.State == RoundState.Running && round != null && round.IsPlayerStunned;
            _parryCompactGroup.alpha = Mathf.MoveTowards(_parryCompactGroup.alpha, active ? 1f : 0f, 12f * dt);

            if (_parryEdge != null)
            {
                if (active)
                {
                    var edgeAlpha = 0.18f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f));
                    _parryEdge.color = HudStyle.WithAlpha(HudStyle.Amber, edgeAlpha);
                }
                else if (stunned)
                {
                    var edgeAlpha = 0.24f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f));
                    _parryEdge.color = HudStyle.WithAlpha(HudStyle.Ruby, edgeAlpha);
                }
                else
                {
                    _parryEdge.color = Color.clear;
                }
            }

            if (!active) return;

            var urgent = _telegraph.CounterProgress > 0.68f;
            _parryCompactText.text = _telegraph.CounterDirectionLabel.ToUpper(Culture);
            _parryCompactText.color = urgent ? HudStyle.Ruby : HudStyle.Gold;
            _parryCompactBar.fillAmount = 1f - _telegraph.CounterProgress;
            _parryCompactBar.color = urgent ? HudStyle.Ruby : HudStyle.Gold;
            _parryCompactGroup.transform.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.unscaledTime * 11f));
        }

        private void AnimateParryGuide(RoundModel model, float dt)
        {
            if (_parryGuideGroup == null) return;

            var active = model.State == RoundState.Running && _telegraph != null && _telegraph.IsCounterActive;
            if (active)
            {
                _guideSuccessTimer = 0f;
                _lastGuideAngle = _telegraph.TargetSwingAngle;
                _parryGuideRoot.localRotation = Quaternion.Euler(0f, 0f, _lastGuideAngle);
                _parryGuideRoot.localScale = Vector3.one;
                _parryGuideRoot.anchoredPosition = new Vector2(0f, -55f);
                _parryGuideGroup.alpha = Mathf.MoveTowards(_parryGuideGroup.alpha, 1f, 14f * dt);

                var tint = _telegraph.CounterProgress > 0.68f ? HudStyle.Ruby : HudStyle.Gold;
                _parryGuideGlow.color = tint;
                _parryGuideCore.color = HudStyle.Cream;
                _parryGuideCore.fillAmount = 1f;
                _parryGuideTip.color = tint;
                var tipPulse = 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 16f);
                _parryGuideTip.rectTransform.localScale = Vector3.one * tipPulse;

                for (var i = 0; i < _parryGuideChevrons.Length; i++)
                {
                    var p = Mathf.Repeat(Time.unscaledTime * 1.45f + i / (float)_parryGuideChevrons.Length, 1f);
                    var x = Mathf.Lerp(-145f, 145f, p);
                    var alpha = Mathf.Sin(p * Mathf.PI);
                    var ch = _parryGuideChevrons[i];
                    ch.rectTransform.anchoredPosition = new Vector2(x, 0f);
                    ch.color = HudStyle.WithAlpha(HudStyle.Cream, alpha);
                }
                return;
            }

            if (_guideSuccessTimer > 0f)
            {
                _guideSuccessTimer = Mathf.Max(0f, _guideSuccessTimer - dt);
                var t = 1f - (_guideSuccessTimer / 0.28f);
                _parryGuideRoot.localRotation = Quaternion.Euler(0f, 0f, _lastGuideAngle);
                _parryGuideRoot.anchoredPosition = new Vector2(0f, -55f);
                _parryGuideRoot.localScale = new Vector3(1.15f + 0.25f * t, Mathf.Lerp(1.9f, 0f, t), 1f);
                _parryGuideGroup.alpha = 1f - t;
                _parryGuideGlow.color = HudStyle.Cream;
                _parryGuideCore.color = HudStyle.Cream;
                _parryGuideCore.fillAmount = 1f;
                return;
            }

            _parryGuideRoot.localScale = Vector3.one;
            _parryGuideRoot.anchoredPosition = new Vector2(0f, -55f);
            _parryGuideGroup.alpha = Mathf.MoveTowards(_parryGuideGroup.alpha, 0f, 14f * dt);
        }

        private void AnimatePlayerStun(RoundModel model, float dt)
        {
            if (_stunGroup == null) return;
            var stunned = model.State == RoundState.Running && round != null && round.IsPlayerStunned;
            _stunGroup.alpha = Mathf.MoveTowards(_stunGroup.alpha, stunned ? 1f : 0f, 10f * dt);
            if (!stunned) return;

            var remaining = round.PlayerStunRemaining;
            _stunText.text = $"SERSEMLEDİN · {remaining.ToString("0.0", Culture)} sn";
            _stunBar.fillAmount = Mathf.Clamp01(remaining / RoundManager.PlayerStunDuration);
        }

        private void AnimateLockWarning(RoundModel model, float dt)
        {
            if (_telegraph != null && _telegraph.IsCounterActive)
            {
                _lockGroup.alpha = 0f;
                return;
            }
            var strategy = model.State == RoundState.Running && round != null && round.defense != null
                ? round.defense.AdaptiveStrategy
                : null;
            var locked = strategy != null ? strategy.LockedSector : null;
            _lockGroup.alpha = Mathf.MoveTowards(_lockGroup.alpha, locked.HasValue ? 1f : 0f, 6f * dt);
            if (!locked.HasValue) return;

            _lockText.text = $"Düşman alıştı — yön değiştir! ({SectorName(locked.Value)} kilitli)";
            var pulse = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 7f);
            _lockGroup.transform.localScale = Vector3.one * pulse;
        }

        private static string SectorName(AttackDirectionSector sector)
        {
            switch (sector)
            {
                case AttackDirectionSector.East: return "Sağ";
                case AttackDirectionSector.NorthEast: return "Sağ Üst";
                case AttackDirectionSector.North: return "Üst";
                case AttackDirectionSector.NorthWest: return "Sol Üst";
                case AttackDirectionSector.West: return "Sol";
                case AttackDirectionSector.SouthWest: return "Sol Alt";
                case AttackDirectionSector.South: return "Alt";
                case AttackDirectionSector.SouthEast: return "Sağ Alt";
                default: return string.Empty;
            }
        }

        private void AnimateScore(RoundModel model, float dt)
        {
            _scoreShown = Mathf.Lerp(_scoreShown, model.Score, 1f - Mathf.Exp(-9f * dt));
            if (Mathf.Abs(_scoreShown - model.Score) < 0.5f) _scoreShown = model.Score;
            var shown = Mathf.RoundToInt(_scoreShown).ToString("N0", Culture);
            _scoreText.text = shown;
            _endScore.text = shown;

            _scorePunch = Mathf.MoveTowards(_scorePunch, 0f, 3.5f * dt);
            _scoreText.rectTransform.localScale = Vector3.one * (1f + 0.22f * _scorePunch);
        }

        private void AnimateCombo(RoundModel model, float dt)
        {
            var combo = model.Combo;
            if (combo > _lastCombo && combo >= 2) _comboPunch = 1f;
            _lastCombo = combo;
            if (combo >= 2) _comboShown = combo;

            var visible = combo >= 2;
            _comboAlpha = Mathf.MoveTowards(_comboAlpha, visible ? 1f : 0f, (visible ? 8f : 3f) * dt);
            _comboPunch = Mathf.MoveTowards(_comboPunch, 0f, 3f * dt);

            _comboGroup.alpha = _comboAlpha;
            _comboImage.sprite = HudStyle.Load(ComboSprite(_comboShown));
            _comboText.text = "x" + _comboShown;
            _comboRoot.localScale = Vector3.one * (1f + 0.35f * _comboPunch);
        }

        private void AnimateTimer(RoundModel model)
        {
            var seconds = Mathf.CeilToInt(model.TimeRemaining);
            _timerText.text = $"{seconds / 60}:{seconds % 60:00}";

            var urgent = model.State == RoundState.Running && model.TimeRemaining <= 10f;
            var fraction = model.TimeRemaining - Mathf.Floor(model.TimeRemaining);
            _timerText.color = urgent ? HudStyle.Warning : HudStyle.Ink;
            _timerText.rectTransform.localScale = Vector3.one * (urgent ? 1f + 0.18f * Mathf.Pow(fraction, 6f) : 1f);
        }

        private void AnimateFloaters(float dt)
        {
            for (var i = _floaters.Count - 1; i >= 0; i--)
            {
                var floater = _floaters[i];
                floater.age += dt;
                var t = floater.age / floater.life;
                if (t >= 1f)
                {
                    floater.rect.gameObject.SetActive(false);
                    _floaterPool.Push(floater);
                    _floaters.RemoveAt(i);
                    continue;
                }

                var rise = 1f - Mathf.Pow(1f - t, 3f);
                floater.rect.anchoredPosition = floater.start + floater.direction * (110f * rise) + Vector2.up * (30f * rise);
                var pop = t < 0.12f
                    ? Mathf.Lerp(0.5f, 1.15f, t / 0.12f)
                    : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.12f) / 0.2f));
                floater.rect.localScale = Vector3.one * pop;
                floater.group.alpha = t > 0.6f ? 1f - (t - 0.6f) / 0.4f : 1f;
            }
        }

        private void AnimateBanner(float dt)
        {
            _bannerAge += dt;
            if (_bannerAge >= _bannerLife)
            {
                _bannerGroup.alpha = 0f;
                return;
            }

            _bannerGroup.alpha = Mathf.Clamp01((_bannerLife - _bannerAge) / 0.4f);
            _bannerRect.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(_bannerAge / 0.28f));
        }

        private void AnimateParryCallout(float dt)
        {
            if (_parryCalloutGroup == null) return;
            _parryCalloutAge += dt;
            if (_parryCalloutAge >= _parryCalloutLife)
            {
                _parryCalloutGroup.alpha = 0f;
                return;
            }

            var fadeOut = Mathf.Clamp01((_parryCalloutLife - _parryCalloutAge) / 0.35f);
            _parryCalloutGroup.alpha = fadeOut;
            var punchT = Mathf.Clamp01(_parryCalloutAge / 0.14f);
            var scale = Mathf.Lerp(1.45f, 1f, punchT * (2f - punchT));
            _parryCalloutRect.localScale = Vector3.one * scale;
        }

        private void AnimateEndPanel(RoundModel model, float dt)
        {
            var finished = model.State == RoundState.Finished;
            _endGroup.alpha = Mathf.MoveTowards(_endGroup.alpha, finished ? 1f : 0f, 3f * dt);
            _endGroup.blocksRaycasts = finished;
            _endGroup.interactable = finished;
            _endPanel.localScale = Vector3.one * (0.92f + 0.08f * _endGroup.alpha);
        }

        private void AnimateFlashAndShake(float dt)
        {
            _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, 1.6f * dt);
            _flash.color = HudStyle.WithAlpha(_flashColor, _flashAlpha);

            _shake = Mathf.MoveTowards(_shake, 0f, 2.2f * dt);
            _content.anchoredPosition = Random.insideUnitCircle * (_shake * 14f);
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.70158f;
            var shifted = t - 1f;
            return 1f + (overshoot + 1f) * shifted * shifted * shifted + overshoot * shifted * shifted;
        }
    }
}
