using Gyroslash.Phone;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Raunt sırasında telefonun Wi-Fi'ı kötüleşirse söyler. Yoksa oyuncu takılan kılıcı oyunun hatası sanır.
    /// Tamamen kopmayı PauseMenu halleder.
    /// </summary>
    public sealed class LinkQualityNotice : MonoBehaviour
    {
        // Telefon saniyede 60-100 örnek yollar.
        private const int WeakPacketsPerSecond = 30;
        private const float WeakLossPercent = 20f;
        private const float WeakForSeconds = 2f;

        private PhoneReceiver _receiver;
        private RoundManager _round;
        private CanvasGroup _group;
        private CanvasScaler _scaler;
        private float _weakFor;

        public static LinkQualityNotice Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<LinkQualityNotice>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<LinkQualityNotice>() : null;
        }

        private void Start()
        {
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _round = FindAnyObjectByType<RoundManager>();
            var canvas = UiKit.MakeCanvas(transform, "LinkQuality Canvas", 12, out _group);
            _scaler = canvas.GetComponent<CanvasScaler>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            var panel = UiKit.Panel(canvas, "Panel", new Vector2(0f, 0f), new Vector2(250f, 70f), new Vector2(420f, 76f)).rectTransform;
            UiKit.Label(panel, "Text", "Wi-Fi zayıf, kılıç takılabilir", 28, UiKit.Warn, UiKit.Center, Vector2.zero, new Vector2(390f, 60f));
            ApplyScale();
            UiPreferences.Changed += ApplyScale;
        }

        private void OnDestroy() => UiPreferences.Changed -= ApplyScale;

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        private void Update()
        {
            var running = _round != null && _round.Model != null && _round.Model.State == RoundState.Running && Time.timeScale > 0f;
            var weak = running && _receiver != null && _receiver.HasRealPhone
                && (_receiver.PacketsPerSecond < WeakPacketsPerSecond || _receiver.LossPercent > WeakLossPercent);
            _weakFor = weak ? _weakFor + Time.unscaledDeltaTime : 0f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _weakFor >= WeakForSeconds ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        }
    }
}
