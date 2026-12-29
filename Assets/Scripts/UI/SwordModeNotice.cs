using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Kılıç modu değişince ekranın üstünde kısa süre hangi modda olduğunu yazar ve Console'a log atar.</summary>
    public sealed class SwordModeNotice : MonoBehaviour
    {
        private const float ShowSeconds = 2.6f;
        private const float FadeSeconds = 0.35f;

        private CanvasGroup _group;
        private Text _title;
        private Text _body;
        private SwordMode _shown;
        private float _hideAt;

        public static SwordModeNotice Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<SwordModeNotice>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<SwordModeNotice>() : null;
        }

        private void Start()
        {
            GamePreferences.EnsureLoaded();
            _shown = GamePreferences.SwordMode;
            Build();
            GamePreferences.Changed += OnChanged;
            Debug.Log($"[KılıçModu] {GamePreferences.SwordModeLabel()} (değiştirmek için M ya da F4)");
        }

        private void OnDestroy() => GamePreferences.Changed -= OnChanged;

        private void OnChanged()
        {
            if (GamePreferences.SwordMode == _shown) return;
            _shown = GamePreferences.SwordMode;
            _title.text = $"KILIÇ MODU: {(_shown == SwordMode.Swing ? "SAVURMA" : "BİREBİR")}";
            _body.text = _shown == SwordMode.Swing
                ? "Sen savurunca kılıç o yönde hazır savurma yapar"
                : "Kılıç elini hep aynen takip eder";
            // Dövüşün ortasında tek mesaj satırını kullan, ayrı panel açma.
            var told = FightMessageHud.Ensure(gameObject).TryNotice($"Kılıç: {GamePreferences.SwordModeLabel()}");
            if (!told) _hideAt = Time.unscaledTime + ShowSeconds;
            Debug.Log($"[KılıçModu] {GamePreferences.SwordModeLabel()} moduna geçildi");
        }

        private void Update()
        {
            // Duraklatma menüsünde de görünsün diye oyun saatine bağlı değil.
            _group.alpha = Mathf.Clamp01((_hideAt - Time.unscaledTime) / FadeSeconds);
        }

        private void Build()
        {
            var root = new GameObject("SwordModeNotice Canvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _group = root.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var top = new Vector2(0.5f, 1f);
            var panel = HudStyle.MakeImage(root.transform, "Panel", HudStyle.WitcherPanel, Color.white);
            panel.type = Image.Type.Sliced;
            HudStyle.Place(panel.rectTransform, top, top, new Vector2(0f, -190f), new Vector2(900f, 150f));
            _title = HudStyle.MakeText(panel.rectTransform, "Title", 46, HudStyle.WitcherBrightGold, TextAnchor.MiddleCenter);
            HudStyle.Place(_title.rectTransform, top, top, new Vector2(0f, -18f), new Vector2(860f, 58f));
            _body = HudStyle.MakeText(panel.rectTransform, "Body", 32, HudStyle.WitcherBone, TextAnchor.MiddleCenter);
            HudStyle.Place(_body.rectTransform, top, top, new Vector2(0f, -86f), new Vector2(860f, 44f));
        }
    }
}
