using EnemyDefense.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüşte düşmanın canı ve gardı, gelen vuruşun yönü ve (varsa) süre. Oyuncunun çubukları PlayerVitalsHud'da,
    /// bütün yazılar FightMessageHud'da; buraya yeni yazı ekleme.
    /// </summary>
    public class RoundHud : MonoBehaviour
    {
        private static readonly Color GuardColor = new Color(0.55f, 0.74f, 0.92f);
        private const float GuardInset = 0.006f;
        // Ok uzaktan ve göz ucuyla görülsün.
        private const float GuideScale = 1.45f;
        // Dik duran ok mesaj satırına değmesin.
        private const float GuideY = -115f;
        private const float HoleXMin = 0.153f;
        private const float HoleXMax = 0.850f;
        private const float HoleYMin = 0.307f;
        private const float HoleYMax = 0.705f;

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Color TagOutline = new Color(0.16f, 0.06f, 0.05f, 0.9f);

        public RoundManager round;
        public string enemyName = "Savaşçı";

        private RectTransform _canvasRect;
        private CanvasScaler _scaler;
        private RectTransform _content;
        private CanvasGroup _contentGroup;
        private PauseMenu _pauseMenu;
        private RectTransform _parryGuideRoot;
        private Image _flash;
        private Image _parryGuideGlow;
        private Image _parryGuideCore;
        private Image _parryGuideTip;
        private Image _healthFront;
        private Image _healthTrail;
        private Image _guardFill;
        private Text _healthText;
        private Text _nameText;
        private Text _timerText;
        private GameObject _timerRoot;
        private CanvasGroup _parryGuideGroup;
        private EnemyCombatTelegraph _telegraph;

        private RoundState _state = RoundState.NotStarted;
        private Color _flashColor;
        private float _flashAlpha;
        private float _shake;
        private float _healthShown = 1f;
        private float _trailShown = 1f;
        private float _trailHold;
        private float _guideSuccessTimer;
        private float _lastGuideAngle;
        private int _startCount;

        private void Start()
        {
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            HudStyle.EnsureEventSystem();
            Build();
            round.ResultApplied += OnResult;
            round.ParryResolved += OnParryResolved;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (round != null)
            {
                round.ResultApplied -= OnResult;
                round.ParryResolved -= OnParryResolved;
            }
        }

        private void Update()
        {
            var model = round.Model;
            var dt = Time.unscaledDeltaTime;
            _content.gameObject.SetActive(model.State != RoundState.NotStarted);
            // Üstünde yazılı bir ekran varken göstergeler çekilsin, yazılar üst üste binmesin.
            var covered = model.State == RoundState.Finished || (_pauseMenu != null && _pauseMenu.CoversScreen);
            _contentGroup.alpha = Mathf.MoveTowards(_contentGroup.alpha, covered ? 0f : 1f, 5f * dt);
            if (model.StartCount != _startCount)
            {
                _startCount = model.StartCount;
                BeginDisplay(model);
            }
            if (model.State != _state)
            {
                _state = model.State;
                if (_state == RoundState.Finished) CombatInputGate.Suspend("round_end");
                else if (_state == RoundState.NotStarted) ClearEffects();
            }

            AnimateHealth(model, dt);
            AnimateParryGuide(model, dt);
            AnimateTimer(model);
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasObject.AddComponent<GraphicRaycaster>();
            _scaler = scaler;
            ApplyScale();
            UiPreferences.Changed += ApplyScale;
            _canvasRect = (RectTransform)canvasObject.transform;

            _flash = HudStyle.MakeImage(_canvasRect, "Flash", HudStyle.Radial, Color.clear);
            HudStyle.Stretch(_flash.rectTransform);

            _content = HudStyle.MakeRect(_canvasRect, "Content");
            HudStyle.Stretch(_content);
            _contentGroup = _content.gameObject.AddComponent<CanvasGroup>();
            BuildHealth();
            BuildParryGuide();
            BuildTimer();
        }

        private void BuildHealth()
        {
            var root = HudStyle.MakeRect(_content, "Health");
            HudStyle.Place(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), Vector2.zero);
            HudStyle.FitWidth(root, HudStyle.Load("health_frame"), 740f);

            var track = HudStyle.MakeSprite(root, "Track", "bar_track");
            HudStyle.Area(track.rectTransform, HoleXMin, HoleYMin, HoleXMax, HoleYMax);
            _healthTrail = MakeFilled(root, "Trail", "bar_trail");
            _healthFront = MakeFilled(root, "Front", "bar_front");
            var frame = HudStyle.MakeSprite(root, "Frame", "health_frame");
            HudStyle.Stretch(frame.rectTransform);

            _healthText = Label(root, "HealthText", 38, HudStyle.Cream, HoleXMin, HoleYMin, HoleXMax, HoleYMax);
            HudStyle.AddOutline(_healthText, TagOutline, 2f);

            var guardTrack = HudStyle.MakeImage(_content, "GuardTrack", null, new Color(0.08f, 0.05f, 0.03f, 0.75f));
            HudStyle.Place(guardTrack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(530f, 22f));
            _guardFill = HudStyle.MakeImage(guardTrack.rectTransform, "Fill", null, GuardColor);
            HudStyle.Area(_guardFill.rectTransform, GuardInset, 0.16f, 1f - GuardInset, 0.84f);
            var guardText = Label(guardTrack.rectTransform, "Label", 19, HudStyle.Cream, 0f, 0f, 1f, 1f);
            guardText.text = "GARD";
            HudStyle.AddOutline(guardText, TagOutline, 1.5f);

            var banner = HudStyle.MakeSprite(_content, "NameBanner", "name_banner");
            HudStyle.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), Vector2.zero);
            HudStyle.FitWidth(banner.rectTransform, banner.sprite, 450f);
            _nameText = Label(banner.rectTransform, "Name", 42, HudStyle.Ink, 0.22f, 0.30f, 0.78f, 0.72f);
            ShowName(enemyName);
        }

        /// <summary>Uzun adlar alt satıra taşmasın, tek satırda küçülsün.</summary>
        private void ShowName(string value)
        {
            _nameText.fontSize = value.Length > 10 ? 33 : 42;
            _nameText.text = value;
        }

        private void BuildParryGuide()
        {
            _parryGuideRoot = HudStyle.MakeRect(_content, "ParryGuide");
            HudStyle.Place(_parryGuideRoot, Center, Center, new Vector2(0f, GuideY), new Vector2(400f, 72f));
            _parryGuideGroup = _parryGuideRoot.gameObject.AddComponent<CanvasGroup>();
            _parryGuideGroup.alpha = 0f;

            _parryGuideGlow = HudStyle.MakeImage(_parryGuideRoot, "Glow", HudStyle.SlashLine, HudStyle.Gold);
            HudStyle.Place(_parryGuideGlow.rectTransform, Center, Center, Vector2.zero, new Vector2(400f, 48f));

            _parryGuideCore = HudStyle.MakeImage(_parryGuideRoot, "Core", HudStyle.SlashLine, HudStyle.Cream);
            _parryGuideCore.type = Image.Type.Filled;
            _parryGuideCore.fillMethod = Image.FillMethod.Horizontal;
            _parryGuideCore.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Place(_parryGuideCore.rectTransform, Center, Center, Vector2.zero, new Vector2(368f, 14f));

            _parryGuideTip = HudStyle.MakeImage(_parryGuideRoot, "Tip", HudStyle.SlashArrow, HudStyle.Gold);
            HudStyle.Place(_parryGuideTip.rectTransform, Center, Center, new Vector2(182f, 0f), new Vector2(52f, 52f));
        }

        private void BuildTimer()
        {
            var root = HudStyle.MakeRect(_content, "Timer");
            _timerRoot = root.gameObject;
            HudStyle.Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), Vector2.zero);
            HudStyle.FitWidth(root, HudStyle.Load("timer_medallion"), 190f);

            var pennant = HudStyle.MakeSprite(root, "Pennant", "pennant_timer");
            HudStyle.Place(pennant.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 30f), Vector2.zero);
            HudStyle.FitWidth(pennant.rectTransform, pennant.sprite, 74f);
            var medallion = HudStyle.MakeSprite(root, "Medallion", "timer_medallion");
            HudStyle.Stretch(medallion.rectTransform);

            _timerText = Label(root, "TimerText", 64, HudStyle.Ink, 0.18f, 0.15f, 0.82f, 0.64f);
        }

        private void BeginDisplay(RoundModel model)
        {
            CombatInputGate.Release("round_end");
            _healthShown = 1f;
            _trailShown = 1f;
            ShowName(round.EnemyTitle);
            _timerRoot.SetActive(model.Plan.HasTimeLimit);
        }

        private void ClearEffects()
        {
            CombatInputGate.Release("round_end");
            _guideSuccessTimer = 0f;
            _flashAlpha = 0f;
            _shake = 0f;
            if (_parryGuideGroup != null) _parryGuideGroup.alpha = 0f;
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            if (result.Outcome == CombatOutcome.Hit) _trailHold = 0.35f;
        }

        private void OnParryResolved(bool success, int points, bool defeated)
        {
            if (success)
            {
                _guideSuccessTimer = 0.28f;
                _trailHold = 0.35f;
            }
            else
            {
                // Ekran yalnızca oyuncu darbe yiyince parlar ve titrer.
                Flash(HudStyle.Ruby, 0.5f);
                _shake = Mathf.Max(_shake, 0.7f);
            }
        }

        private void Flash(Color color, float alpha)
        {
            _flashColor = color;
            _flashAlpha = Mathf.Max(_flashAlpha, alpha);
        }

        private void AnimateHealth(RoundModel model, float dt)
        {
            var target = model.EnemyMaxHealth > 0 ? (float)model.EnemyHealth / model.EnemyMaxHealth : 0f;
            if (_telegraph != null && _nameText != null)
            {
                var title = round.EnemyTitle;
                if (_nameText.text != title) ShowName(title);
            }
            _healthShown = Mathf.Lerp(_healthShown, target, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(_healthShown - target) < 0.002f) _healthShown = target;

            if (_trailHold > 0f) _trailHold -= dt;
            else _trailShown = Mathf.MoveTowards(_trailShown, _healthShown, 0.7f * dt);
            _trailShown = Mathf.Max(_trailShown, _healthShown);

            if (_telegraph != null)
            {
                // Gard kırıkken çubuk yanıp söner: düşman açıkta, vurma zamanı.
                var broken = _telegraph.IsGuardBroken;
                var fraction = broken ? 1f : _telegraph.Guard.Fraction;
                _guardFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(GuardInset, 1f - GuardInset, fraction), 0.84f);
                _guardFill.color = broken
                    ? Color.Lerp(HudStyle.Ruby, HudStyle.Gold, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f))
                    : GuardColor;
            }

            _healthFront.fillAmount = Mathf.Clamp01(_healthShown);
            _healthTrail.fillAmount = Mathf.Clamp01(_trailShown);

            var low = target > 0f && target <= 0.3f;
            var pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            _healthFront.color = Color.Lerp(Color.white, new Color(1f, 0.6f, 0.6f), pulse);
            _healthText.text = model.State == RoundState.Running && model.EnemyHealth <= 0
                ? "Yeniden doğuyor..."
                : $"{model.EnemyHealth} / {model.EnemyMaxHealth}";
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
                // Ağır vuruşun oku kalındır.
                _parryGuideRoot.localScale = new Vector3(1f, _telegraph.IsHeavyAttack ? 1.7f : 1f, 1f) * GuideScale;
                _parryGuideRoot.anchoredPosition = new Vector2(0f, GuideY);
                _parryGuideGroup.alpha = Mathf.MoveTowards(_parryGuideGroup.alpha, 1f, 14f * dt);

                // Mavi: kılıç doğru yerde, blok hazır. Kırmızı: şimdi savurursan kusursuz.
                var tint = _telegraph.IsPlayerCovering ? GuardColor
                    : _telegraph.CounterProgress > EnemyCombatTelegraph.PerfectParryProgress ? HudStyle.Ruby : HudStyle.Gold;
                _parryGuideGlow.color = tint;
                _parryGuideCore.color = HudStyle.Cream;
                // Beyaz çizgi uca varınca vuruş iner.
                _parryGuideCore.fillAmount = _telegraph.CounterProgress;
                _parryGuideTip.color = tint;
                var tipPulse = 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 16f);
                _parryGuideTip.rectTransform.localScale = Vector3.one * tipPulse;

                return;
            }

            if (_guideSuccessTimer > 0f)
            {
                _guideSuccessTimer = Mathf.Max(0f, _guideSuccessTimer - dt);
                var t = 1f - (_guideSuccessTimer / 0.28f);
                _parryGuideRoot.localRotation = Quaternion.Euler(0f, 0f, _lastGuideAngle);
                _parryGuideRoot.anchoredPosition = new Vector2(0f, GuideY);
                _parryGuideRoot.localScale = new Vector3(1.15f + 0.25f * t, Mathf.Lerp(1.9f, 0f, t), 1f) * GuideScale;
                _parryGuideGroup.alpha = 1f - t;
                _parryGuideGlow.color = HudStyle.Cream;
                _parryGuideCore.color = HudStyle.Cream;
                _parryGuideCore.fillAmount = 1f;
                return;
            }

            _parryGuideRoot.localScale = Vector3.one * GuideScale;
            _parryGuideRoot.anchoredPosition = new Vector2(0f, GuideY);
            _parryGuideGroup.alpha = Mathf.MoveTowards(_parryGuideGroup.alpha, 0f, 14f * dt);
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

        private void AnimateFlashAndShake(float dt)
        {
            _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, 1.6f * dt);
            _flash.color = HudStyle.WithAlpha(_flashColor, _flashAlpha);

            _shake = Mathf.MoveTowards(_shake, 0f, 2.2f * dt);
            _content.anchoredPosition = Random.insideUnitCircle * (_shake * 14f);
        }

    }
}
