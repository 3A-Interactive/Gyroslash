using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Oyuncunun can ve gard çubukları, ekranın altında ortada: göz düşmandayken de görünsün.
    /// Gard kırılınca çubuk yanıp söner, yenen her vuruşun sonucu üstünde yazar.
    /// </summary>
    public sealed class PlayerVitalsHud : MonoBehaviour
    {
        private const float Width = 640f;
        private const float CalloutSeconds = 1.1f;
        private const float LowHealth = 0.3f;

        private static readonly Color GuardColor = new Color(0.27f, 0.48f, 0.72f);
        private static readonly Color BlockTextColor = new Color(0.62f, 0.82f, 1f);
        private static readonly Color HealthColor = new Color(0.80f, 0.20f, 0.17f);
        private static readonly Color Back = new Color(0.08f, 0.05f, 0.03f, 0.78f);
        private static readonly Color Outline = new Color(0.16f, 0.06f, 0.05f, 0.9f);
        private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");

        private RoundManager _round;
        private PauseMenu _pauseMenu;
        private CanvasScaler _scaler;
        private GameObject _root;
        private RectTransform _group;
        private Image _health;
        private Image _trail;
        private Image _guard;
        private Text _healthText;
        private Text _guardText;
        private Text _callout;
        private float _shownHealth = 1f;
        private float _trailHealth = 1f;
        private float _trailHold;
        private float _calloutLeft;
        private float _punch;
        private int _shownStart = -1;

        private void Start()
        {
            _round = GetComponent<RoundManager>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            Build();
            _round.PlayerStruck += OnStruck;
        }

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (_round != null) _round.PlayerStruck -= OnStruck;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void OnStruck(StrikeReport report)
        {
            if (report.Damage > 0) _trailHold = 0.35f;
            switch (report.Result)
            {
                // Kritiğin yazısını RoundHud'ın sersemlik tabelası gösteriyor.
                case StrikeResult.Hit:
                case StrikeResult.Critical:
                    Callout($"-{report.Damage}", HudStyle.Ruby, report.Result == StrikeResult.Critical ? 1f : 0.7f);
                    break;
                case StrikeResult.GuardBroken:
                    Callout("GARDIN KIRILDI!", HudStyle.Gold, 1f);
                    break;
                case StrikeResult.Blocked:
                    Callout(report.Damage > 0 ? $"Blok -{report.Damage}" : "Blok!", BlockTextColor, 0.35f);
                    break;
                case StrikeResult.Evaded:
                    Callout("Kaçtın!", HudStyle.Gold, 0.35f);
                    break;
                // Savuşturmayı RoundHud ortada büyükçe yazıyor.
            }
        }

        private void Callout(string message, Color color, float punch)
        {
            _callout.text = message;
            _callout.color = color;
            _calloutLeft = CalloutSeconds;
            _punch = punch;
        }

        private void Update()
        {
            var model = _round.Model;
            var visible = model.State == RoundState.Running && (_pauseMenu == null || !_pauseMenu.CoversScreen);
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible) return;

            var dt = Time.unscaledDeltaTime;
            var player = model.Player;
            if (_shownStart != model.StartCount)
            {
                _shownStart = model.StartCount;
                _shownHealth = _trailHealth = player.HealthFraction;
                _calloutLeft = 0f;
            }

            _shownHealth = Mathf.Lerp(_shownHealth, player.HealthFraction, 1f - Mathf.Exp(-16f * dt));
            _trailHold = Mathf.Max(0f, _trailHold - dt);
            if (_trailHold <= 0f) _trailHealth = Mathf.MoveTowards(_trailHealth, _shownHealth, 0.7f * dt);
            _trailHealth = Mathf.Max(_trailHealth, _shownHealth);
            SetFill(_health, _shownHealth);
            SetFill(_trail, _trailHealth);
            _healthText.text = $"{player.Health} / {player.MaxHealth}";
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            _health.color = player.HealthFraction <= LowHealth ? Color.Lerp(HealthColor, new Color(1f, 0.45f, 0.35f), pulse) : HealthColor;

            var broken = player.IsGuardBroken;
            SetFill(_guard, broken ? player.BreakRemaining / PlayerVitals.BreakSeconds : player.GuardFraction);
            _guard.color = broken
                ? Color.Lerp(HudStyle.Ruby, HudStyle.Gold, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f))
                : Color.Lerp(HudStyle.Amber, GuardColor, Mathf.Clamp01(player.GuardFraction * 2.5f));
            _guardText.text = broken ? $"GARD KIRIK · {player.BreakRemaining.ToString("0.0", Culture)}" : "GARD";

            _punch = Mathf.MoveTowards(_punch, 0f, 3f * dt);
            _group.localScale = Vector3.one * (1f + 0.12f * _punch);
            _calloutLeft = Mathf.Max(0f, _calloutLeft - dt);
            _callout.color = HudStyle.WithAlpha(_callout.color, Mathf.Clamp01(_calloutLeft * 3f));
            _callout.rectTransform.localScale = Vector3.one * (1f + 0.35f * _punch);
        }

        private static void SetFill(Image image, float fraction) =>
            image.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);

        private void Build()
        {
            _root = new GameObject("PlayerVitals Canvas", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            _scaler = _root.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            ApplyScale();
            UiPreferences.Changed += ApplyScale;

            _group = HudStyle.MakeRect(_root.transform, "Bars");
            HudStyle.Place(_group, Bottom, Middle, new Vector2(0f, 62f), new Vector2(Width, 72f));

            var health = Bar("Health", 13f, 42f);
            _trail = Fill(health, "Trail", new Color(1f, 0.85f, 0.55f, 0.9f));
            _health = Fill(health, "Fill", HealthColor);
            _healthText = BarText(health, 30);

            var guard = Bar("Guard", -23f, 24f);
            _guard = Fill(guard, "Fill", GuardColor);
            _guardText = BarText(guard, 19);

            _callout = HudStyle.MakeText(_root.transform, "Callout", 54, HudStyle.Ruby, TextAnchor.MiddleCenter);
            HudStyle.Place(_callout.rectTransform, Bottom, Middle, new Vector2(0f, 142f), new Vector2(1000f, 76f));
            HudStyle.AddOutline(_callout, Outline, 3f);
            _root.SetActive(false);
        }

        private RectTransform Bar(string name, float y, float height)
        {
            var back = HudStyle.MakeImage(_group, name, null, Back);
            HudStyle.Place(back.rectTransform, Middle, Middle, new Vector2(0f, y), new Vector2(Width, height));
            var inner = HudStyle.MakeRect(back.rectTransform, "Inner");
            HudStyle.Stretch(inner);
            inner.offsetMin = new Vector2(3f, 3f);
            inner.offsetMax = new Vector2(-3f, -3f);
            return inner;
        }

        private static Image Fill(RectTransform bar, string name, Color color)
        {
            var fill = HudStyle.MakeImage(bar, name, null, color);
            HudStyle.Stretch(fill.rectTransform);
            return fill;
        }

        private static Text BarText(RectTransform bar, int size)
        {
            var text = HudStyle.MakeText(bar, "Label", size, HudStyle.Cream, TextAnchor.MiddleCenter);
            HudStyle.Stretch(text.rectTransform);
            HudStyle.AddOutline(text, Outline, 1.5f);
            return text;
        }
    }
}
