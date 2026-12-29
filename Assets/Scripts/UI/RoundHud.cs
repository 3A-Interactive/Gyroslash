using EnemyDefense.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüşte düşmanın canı ve gardı, kesilecek yönün oku ile yazısı ve (varsa) süre. Oyuncunun çubuğu PlayerVitalsHud'da,
    /// öteki bütün yazılar FightMessageHud'da; buraya yeni yazı ekleme.
    /// </summary>
    public class RoundHud : MonoBehaviour
    {
        private static readonly Color GuardColor = new Color(0.55f, 0.74f, 0.92f);
        private const float GuardInset = 0.006f;
        // Ok uzaktan ve göz ucuyla görülsün.
        private const float GuideScale = 1.45f;
        // Dik duran ok mesaj satırına değmesin.
        private const float GuideY = -115f;
        // Okun yazısı mesaj satırının yerinde: ok varken o satır susar.
        private const float GuideLabelY = 232f;
        /// <summary>Sürenin bu kadarından sonra ok kızarır.</summary>
        private const float HurryFrom = 0.65f;
        private const float GuideSuccessSeconds = 0.2f;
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
        private RectTransform _guideRoot;
        private Image _flash;
        private Image _guideGlow;
        private Image _guideCore;
        private Image _guideTip;
        private Image _healthFront;
        private Image _healthTrail;
        private Image _guardFill;
        private Text _healthText;
        private Text _nameText;
        private Text _timerText;
        private GameObject _timerRoot;
        private CanvasGroup _guideGroup;
        private Text _guideLabel;
        private EnemyCombatTelegraph _telegraph;
        private QteRunner _qte;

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
            _qte = FindAnyObjectByType<QteRunner>();
            HudStyle.EnsureEventSystem();
            Build();
            round.ResultApplied += OnResult;
            round.PromptCut += OnPromptCut;
            round.PlayerStruck += OnPlayerStruck;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (round != null)
            {
                round.ResultApplied -= OnResult;
                round.PromptCut -= OnPromptCut;
                round.PlayerStruck -= OnPlayerStruck;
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
            AnimateGuide(model, dt);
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
            BuildGuide();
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

        private void BuildGuide()
        {
            _guideRoot = HudStyle.MakeRect(_content, "Guide");
            HudStyle.Place(_guideRoot, Center, Center, new Vector2(0f, GuideY), new Vector2(400f, 72f));
            _guideGroup = _guideRoot.gameObject.AddComponent<CanvasGroup>();
            _guideGroup.alpha = 0f;

            _guideGlow = HudStyle.MakeImage(_guideRoot, "Glow", HudStyle.SlashLine, HudStyle.Gold);
            HudStyle.Place(_guideGlow.rectTransform, Center, Center, Vector2.zero, new Vector2(400f, 48f));

            _guideCore = HudStyle.MakeImage(_guideRoot, "Core", HudStyle.SlashLine, HudStyle.Cream);
            _guideCore.type = Image.Type.Filled;
            _guideCore.fillMethod = Image.FillMethod.Horizontal;
            _guideCore.fillOrigin = (int)Image.OriginHorizontal.Left;
            HudStyle.Place(_guideCore.rectTransform, Center, Center, Vector2.zero, new Vector2(368f, 14f));

            _guideTip = HudStyle.MakeImage(_guideRoot, "Tip", HudStyle.SlashArrow, HudStyle.Gold);
            HudStyle.Place(_guideTip.rectTransform, Center, Center, new Vector2(182f, 0f), new Vector2(52f, 52f));

            _guideLabel = HudStyle.MakeText(_content, "GuideLabel", 78, HudStyle.Cream, TextAnchor.MiddleCenter);
            HudStyle.Place(_guideLabel.rectTransform, Center, Center, new Vector2(0f, GuideLabelY), new Vector2(1000f, 100f));
            HudStyle.AddOutline(_guideLabel, TagOutline, 3f);
            _guideLabel.enabled = false;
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
            if (_guideGroup != null) _guideGroup.alpha = 0f;
            if (_guideLabel != null) _guideLabel.enabled = false;
        }

        private void OnResult(CombatResult result, int points)
        {
            if (result.Outcome == CombatOutcome.Hit) _trailHold = 0.35f;
        }

        private void OnPromptCut(QteKind kind, float angle, int points)
        {
            _guideSuccessTimer = GuideSuccessSeconds;
            _trailHold = 0.35f;
        }

        /// <summary>Ekran yalnızca oyuncu darbe yiyince parlar ve titrer; ağır darbede daha çok.</summary>
        private void OnPlayerStruck(StrikeReport report)
        {
            var weight = Mathf.InverseLerp(5f, 40f, report.Damage);
            Flash(HudStyle.Ruby, Mathf.Lerp(0.35f, 0.8f, weight));
            _shake = Mathf.Max(_shake, Mathf.Lerp(0.4f, 1.3f, weight));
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
                ? model.EnemyDowned || model.TargetReached ? string.Empty : "Sıradaki geliyor"
                : $"{model.EnemyHealth} / {model.EnemyMaxHealth}";
        }

        private void AnimateGuide(RoundModel model, float dt)
        {
            if (_guideGroup == null) return;

            var active = model.State == RoundState.Running && _qte != null && _qte.IsOpen;
            _guideLabel.enabled = active;
            if (active)
            {
                _guideSuccessTimer = 0f;
                _lastGuideAngle = _qte.Angle;
                _guideRoot.localRotation = Quaternion.Euler(0f, 0f, _lastGuideAngle);
                // Ağır vuruşun oku kalındır.
                var heavy = _qte.Kind == QteKind.Attack && _telegraph != null && _telegraph.IsHeavy;
                _guideRoot.localScale = new Vector3(1f, heavy ? 1.7f : 1f, 1f) * GuideScale;
                _guideRoot.anchoredPosition = new Vector2(0f, GuideY);
                // Kısa süreli okta belirme beklenmez.
                _guideGroup.alpha = 1f;

                var tint = _qte.Kind == QteKind.LastStand || _qte.Progress > HurryFrom ? HudStyle.Ruby : HudStyle.Gold;
                _guideGlow.color = tint;
                _guideTip.color = tint;
                _guideCore.color = HudStyle.Cream;
                // Beyaz çizgi uca varınca süre biter.
                _guideCore.fillAmount = _qte.Progress;
                _guideTip.rectTransform.localScale = Vector3.one * (1f + 0.14f * Mathf.Sin(Time.unscaledTime * 16f));

                var text = _qte.Count > 1 ? $"{_qte.Label}  {_qte.Number}/{_qte.Count}" : _qte.Label;
                if (_guideLabel.text != text) _guideLabel.text = text;
                return;
            }

            if (_guideSuccessTimer > 0f)
            {
                _guideSuccessTimer = Mathf.Max(0f, _guideSuccessTimer - dt);
                var t = 1f - (_guideSuccessTimer / GuideSuccessSeconds);
                _guideRoot.localRotation = Quaternion.Euler(0f, 0f, _lastGuideAngle);
                _guideRoot.anchoredPosition = new Vector2(0f, GuideY);
                _guideRoot.localScale = new Vector3(1.15f + 0.25f * t, Mathf.Lerp(1.9f, 0f, t), 1f) * GuideScale;
                _guideGroup.alpha = 1f - t;
                _guideGlow.color = HudStyle.Cream;
                _guideCore.color = HudStyle.Cream;
                _guideCore.fillAmount = 1f;
                return;
            }

            _guideRoot.localScale = Vector3.one * GuideScale;
            _guideRoot.anchoredPosition = new Vector2(0f, GuideY);
            _guideGroup.alpha = Mathf.MoveTowards(_guideGroup.alpha, 0f, 14f * dt);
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
            // Son şansta kenarlar kırmızı nabız gibi atar.
            var dying = round.Model.State == RoundState.Running && round.Model.InLastStand;
            var pulse = dying ? 0.5f + 0.18f * Mathf.Sin(Time.unscaledTime * 9f) : 0f;
            _flash.color = pulse > _flashAlpha ? HudStyle.WithAlpha(HudStyle.Ruby, pulse) : HudStyle.WithAlpha(_flashColor, _flashAlpha);

            _shake = Mathf.MoveTowards(_shake, 0f, 2.2f * dt);
            _content.anchoredPosition = Random.insideUnitCircle * (_shake * 14f);
        }

    }
}
