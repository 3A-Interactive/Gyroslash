using System.Collections.Generic;
using Gyroslash.Phone;
using Gyroslash.UiLogic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Menüleri telefonla kullanma: oyuncu PC'den uzakta, elinde kılıç var. Dövüş kapalıyken kılıcın ucu ekranda
    /// bir imleç olur; imleci bir düğmenin üstünde tutunca halka dolar ve düğmeye basılır.
    /// Tıklanabilen her UI öğesiyle çalışır, ekranların bunu bilmesi gerekmez. Fare oynatılınca imleç çekilir.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class SwordPointer : MonoBehaviour
    {
        private const float HoldSeconds = 1.1f;
        private const float MouseWinsSeconds = 3f;
        // Menü açıldığında oyuncu hâlâ savuruyor olabilir; hemen düğmeye basılmasın.
        private const float ArmSeconds = 0.8f;
        private const float StickyPixels = 36f;
        private const float EdgePixels = 18f;

        private readonly DwellTimer _dwell = new DwellTimer(HoldSeconds);
        private readonly HashSet<string> _hidden = new HashSet<string>();
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();

        private PhoneReceiver _receiver;
        private SwordController _sword;
        private RoundManager _round;
        private CanvasGroup _group;
        private RectTransform _canvas;
        private RectTransform _cursor;
        private Image _ring;
        private PointerEventData _event;
        private GameObject _target;
        private Vector2 _viewport = UiKit.Center;
        private float _neutralPitch;
        private float _mouseUntil;
        private float _activeSince = -1f;

        public static SwordPointer Instance { get; private set; }

        /// <summary>İmleç şu an ekranda mı?</summary>
        /// <summary>Ayar açık ve gerçek telefon bağlı: menüde kılıçla seçilebilir.</summary>
        public static bool IsUsable => UiPreferences.SwordPointer && Instance != null && Instance._receiver != null && Instance._receiver.HasRealPhone;

        public bool IsActive => _activeSince >= 0f;

        public static SwordPointer Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            return host != null ? host.AddComponent<SwordPointer>() : null;
        }

        /// <summary>Bir ekran imleci istemiyorsa (geri sayım, kalibrasyon) gizler.</summary>
        public static void SetHidden(string reason, bool hidden)
        {
            if (Instance == null) return;
            if (hidden) Instance._hidden.Add(reason);
            else Instance._hidden.Remove(reason);
        }

        /// <summary>Telefonun şu anki eğimini ekranın ortası say. Kalibrasyondan sonra çağrılır.</summary>
        public static void CaptureNeutral()
        {
            if (Instance == null || Instance._sword == null || !Instance._sword.HasLiveData) return;
            Instance._neutralPitch = PointerMapping.PitchDegrees(Instance.ViewDirection());
        }

        private void Awake()
        {
            Instance = this;
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _sword = FindAnyObjectByType<SwordController>();
            _round = FindAnyObjectByType<RoundManager>();
            Build();
        }

        private void OnEnable()
        {
            if (_receiver != null) _receiver.RecenterRequested += CaptureNeutral;
        }

        private void OnDisable()
        {
            if (_receiver != null) _receiver.RecenterRequested -= CaptureNeutral;
            Deactivate();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.isPressed))
                _mouseUntil = Time.unscaledTime + MouseWinsSeconds;

            // Yükseltme ekranında seçim savurarak yapılır, iki yöntem birbirine karışmasın.
            var choosingPerk = _round != null && _round.Offer.Count > 0;
            var available = !choosingPerk && UiPreferences.SwordPointer && _hidden.Count == 0 && CombatInputGate.IsMenuOpen
                && Time.unscaledTime >= _mouseUntil && _sword != null && _sword.HasLiveData
                && _receiver != null && _receiver.HasRealPhone && EventSystem.current != null;
            if (!available)
            {
                Deactivate();
                return;
            }

            if (_activeSince < 0f)
            {
                _activeSince = Time.unscaledTime;
                _viewport = UiKit.Center;
            }

            var dt = Time.unscaledDeltaTime;
            var wanted = PointerMapping.ToViewport(ViewDirection(), _neutralPitch);
            _viewport = Vector2.Lerp(_viewport, wanted, 1f - Mathf.Exp(-16f * dt));
            var screen = new Vector2(_viewport.x * Screen.width, _viewport.y * Screen.height);

            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, 5f * dt);
            _cursor.anchorMin = _cursor.anchorMax = _viewport;

            if (Time.unscaledTime - _activeSince < ArmSeconds) return;
            SetTarget(FindTarget(screen), screen);
            if (_dwell.Step(_target != null ? _target.GetHashCode() : 0, dt))
                ExecuteEvents.Execute(_target, _event, ExecuteEvents.pointerClickHandler);
            _ring.fillAmount = _dwell.Progress;
            _cursor.localScale = Vector3.one * (_target != null ? 1.15f : 1f);
        }

        private Vector3 ViewDirection()
        {
            var direction = _sword.BladeDirection;
            return _sword.reference != null ? Quaternion.Inverse(_sword.reference.rotation) * direction : direction;
        }

        private GameObject FindTarget(Vector2 screen)
        {
            if (_event == null) _event = new PointerEventData(EventSystem.current);
            _event.position = screen;
            _hits.Clear();
            EventSystem.current.RaycastAll(_event, _hits);
            var hit = _hits.Count > 0 ? _hits[0].gameObject : null;
            var handler = hit != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) : null;
            // İki düğmenin sınırında titreyen el hedefi sürekli değiştirmesin.
            if (handler != null && handler != _target && _target != null && _target.activeInHierarchy
                && handler.transform.parent == _target.transform.parent && IsNear(_target, screen, EdgePixels))
                return _target;
            if (handler != null) return handler;
            // El titreyince düğmenin kenarından taşma seçimi bozmasın.
            return _target != null && _target.activeInHierarchy && IsNear(_target, screen, StickyPixels) ? _target : null;
        }

        private static bool IsNear(GameObject target, Vector2 screen, float margin)
        {
            var rect = target.transform as RectTransform;
            if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, null, out var local))
                return false;
            var area = rect.rect;
            return local.x > area.xMin - margin && local.x < area.xMax + margin
                && local.y > area.yMin - margin && local.y < area.yMax + margin;
        }

        private void SetTarget(GameObject target, Vector2 screen)
        {
            if (target == _target) return;
            if (_target != null) ExecuteEvents.Execute(_target, _event, ExecuteEvents.pointerExitHandler);
            _target = target;
            if (_target != null) ExecuteEvents.Execute(_target, _event, ExecuteEvents.pointerEnterHandler);
        }

        private void Deactivate()
        {
            if (_activeSince < 0f) return;
            _activeSince = -1f;
            if (_target != null) ExecuteEvents.Execute(_target, _event, ExecuteEvents.pointerExitHandler);
            _target = null;
            _dwell.Reset();
            _ring.fillAmount = 0f;
            _group.alpha = 0f;
        }

        private void Build()
        {
            _canvas = UiKit.MakeCanvas(transform, "SwordPointer Canvas", 100, out _group);
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _cursor = HudStyle.MakeRect(_canvas, "Cursor");
            HudStyle.Place(_cursor, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(96f, 96f));
            var shadow = HudStyle.MakeImage(_cursor, "Shadow", UiKit.Disc, new Color(0.05f, 0.03f, 0.02f, 0.45f));
            HudStyle.Stretch(shadow.rectTransform);
            var track = HudStyle.MakeImage(_cursor, "Track", UiKit.Ring, HudStyle.WithAlpha(HudStyle.Cream, 0.45f));
            HudStyle.Stretch(track.rectTransform);
            _ring = UiKit.RadialFill(_cursor, "Fill", HudStyle.Gold, 96f);
            var dot = HudStyle.MakeImage(_cursor, "Dot", UiKit.Disc, HudStyle.Cream);
            HudStyle.Place(dot.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(20f, 20f));
        }
    }
}
