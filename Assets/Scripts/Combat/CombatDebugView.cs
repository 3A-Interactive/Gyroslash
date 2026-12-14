using System.Collections.Generic;
using EnemyDefense.Domain;
using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// SADECE DEBUG. Test ederken ne olduğunu gözle görmek için:
    ///   - Kılıç ucu izi: ince beyaz iz hep var, kalın SARI iz sadece saldırı sayılan kısımda çıkar.
    ///     İz 1.5 sn ekranda kalır, yani savuruş bitince bile yolunu görürsün.
    ///   - Kılıç saldırı sürerken sarıya döner.
    ///   - Temas olunca düşman sonucun rengiyle parlar: HIT kırmızı, BLOCKED mavi, MISSED gri.
    ///   - Ekranın ortasında büyük yazı: HIT / BLOCKED / MISSED, ya da "DEĞMEDİ" (saldırı bitti ama kılıç düşmana hiç değmedi).
    ///   - Sol altta son olayların listesi, kaybolmaz.
    /// Oyunun kendisi buna bağlı değil; kapatınca hiçbir şey bozulmaz. F3 ile aç/kapa.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CombatDebugView : MonoBehaviour
    {
        public AttackDetector detector;
        public SwordContact contact;
        public EnemyDefenseLink defense;

        [Tooltip("İzin ekranda kalma süresi, saniye.")]
        public float trailSeconds = 1.5f;

        [Tooltip("Kılıç ucunun pivot'a uzaklığı (bıçak boyu).")]
        public float bladeLength = 1.0f;

        public bool visible = true;

        private const int MaxLog = 10;
        private readonly List<string> _log = new List<string>();

        private TrailRenderer _thinTrail, _attackTrail;
        private Renderer[] _bladeRenderers;
        private Color[] _bladeColors;
        private Renderer[] _enemyRenderers;
        private Color[] _enemyColors;

        private string _bigText;
        private Color _bigColor;
        private float _bigUntil;
        private float _flashUntil;
        private Color _flashColor;
        private bool _colorsInitialized;
        private bool _hasActiveTint;

        // Saldırı bitti ama temas olmadıysa, temas için tanınan kısa süreden sonra "DEĞMEDİ" deriz.
        private long _pendingMissId = -1;
        private float _pendingMissAt;

        private GUIStyle _bigStyle, _logStyle;

        /// <summary>
        /// Sahneye eklemeyi unutursan da çalışsın: Play'de sahnede AttackDetector varsa ve CombatDebugView yoksa kendini ekler.
        /// (Menüden sahne kurmaya gerek kalmasın diye.)
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAdd()
        {
            if (FindAnyObjectByType<CombatDebugView>() != null) return;
            var detector = FindAnyObjectByType<AttackDetector>();
            if (detector != null) detector.gameObject.AddComponent<CombatDebugView>();
        }

        private void Start()
        {
            if (detector == null) detector = FindAnyObjectByType<AttackDetector>();
            if (contact == null) contact = FindAnyObjectByType<SwordContact>();
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();

            if (detector != null) detector.AttackEmitted += OnAttack;
            if (contact != null) contact.Contacted += OnContact;
            if (defense != null) defense.CombatResolved += OnResult;

            var pivot = detector != null && detector.sword != null ? detector.sword.transform : null;
            if (pivot != null)
            {
                var tip = new GameObject("DebugBladeTip").transform;
                tip.SetParent(pivot, false);
                tip.localPosition = new Vector3(0f, 0f, bladeLength);
                _thinTrail = AddTrail(tip, 0.01f, new Color(1f, 1f, 1f, 0.6f));
                _attackTrail = AddTrail(tip, 0.04f, new Color(1f, 0.85f, 0.1f, 1f));
                _attackTrail.emitting = false;
            }
        }

        private void EnsureColorSnapshots()
        {
            if (_colorsInitialized) return;
            _colorsInitialized = true;

            var pivot = detector != null && detector.sword != null ? detector.sword.transform : null;
            if (pivot != null)
            {
                _bladeRenderers = pivot.GetComponentsInChildren<Renderer>();
                _bladeColors = SaveColors(_bladeRenderers);
            }

            var target = FindAnyObjectByType<SwordTarget>();
            if (target != null)
            {
                _enemyRenderers = target.GetComponentsInChildren<Renderer>();
                _enemyColors = SaveColors(_enemyRenderers);
            }
        }

        private void OnDestroy()
        {
            if (detector != null) detector.AttackEmitted -= OnAttack;
            if (contact != null) contact.Contacted -= OnContact;
            if (defense != null) defense.CombatResolved -= OnResult;
        }

        private TrailRenderer AddTrail(Transform tip, float width, Color color)
        {
            var go = new GameObject("Trail");
            go.transform.SetParent(tip, false);
            var t = go.AddComponent<TrailRenderer>();
            t.time = trailSeconds;
            t.startWidth = width;
            t.endWidth = width * 0.3f;
            t.minVertexDistance = 0.01f;
            t.startColor = color;
            t.endColor = new Color(color.r, color.g, color.b, 0f);
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) t.material = new Material(shader);
            return t;
        }

        private static Color[] SaveColors(Renderer[] rs)
        {
            var c = new Color[rs.Length];
            for (var i = 0; i < rs.Length; i++)
                c[i] = rs[i].material.color;   // .material: sahneyi değil bu objenin kopyasını boyarız
            return c;
        }

        private static void SetColors(Renderer[] rs, Color[] original, Color? tint, float amount)
        {
            if (rs == null) return;
            for (var i = 0; i < rs.Length; i++)
                rs[i].material.color = tint.HasValue ? Color.Lerp(original[i], tint.Value, amount) : original[i];
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame)
                visible = !visible;

            var attacking = detector != null && detector.IsAttacking;
            if (_attackTrail != null) _attackTrail.emitting = attacking && visible;
            if (_thinTrail != null) _thinTrail.emitting = visible;

            if (visible)
            {
                EnsureColorSnapshots();
                _hasActiveTint = true;
                SetColors(_bladeRenderers, _bladeColors, attacking ? new Color(1f, 0.85f, 0.1f) : (Color?)null, 0.8f);
                var flash = Mathf.Clamp01((_flashUntil - Time.unscaledTime) / 0.6f);
                SetColors(_enemyRenderers, _enemyColors, flash > 0f ? _flashColor : (Color?)null, flash);
            }
            else if (_hasActiveTint)
            {
                _hasActiveTint = false;
                SetColors(_bladeRenderers, _bladeColors, null, 0f);
                SetColors(_enemyRenderers, _enemyColors, null, 0f);
            }

            if (_pendingMissId >= 0 && Time.unscaledTime >= _pendingMissAt)
            {
                if (contact == null || contact.LastContactAttackId != _pendingMissId)
                {
                    AddLog($"#{_pendingMissId} DEĞMEDİ (kılıç düşmana dokunmadı)");
                    ShowBig("DEĞMEDİ", new Color(0.8f, 0.8f, 0.8f));
                }
                _pendingMissId = -1;
            }
        }

        private void OnAttack(AttackEvent e)
        {
            switch (e.Phase)
            {
                case AttackPhase.Started:
                    AddLog($"#{e.AttackId} BAŞLADI   {Side(e.IncomingAngle)} ({e.IncomingAngle:0}°)  güven {e.Confidence:0.00}");
                    break;
                case AttackPhase.Ended:
                    AddLog($"#{e.AttackId} bitti     hız {e.Speed:0.00}");
                    _pendingMissId = e.AttackId;
                    _pendingMissAt = Time.unscaledTime + 0.3f;
                    break;
                case AttackPhase.Cancelled:
                    AddLog($"#{e.AttackId} iptal (çok kısa / bağlantı koptu)");
                    break;
            }
        }

        private void OnContact(long attackId, SwordTarget target)
        {
            AddLog($"#{attackId} TEMAS → {target.name}");
        }

        private void OnResult(CombatResult r)
        {
            Color c;
            switch (r.Outcome)
            {
                case CombatOutcome.Hit: c = new Color(1f, 0.25f, 0.2f); break;
                case CombatOutcome.Blocked: c = new Color(0.3f, 0.6f, 1f); break;
                default: c = new Color(0.6f, 0.6f, 0.6f); break;
            }
            AddLog($"#{r.AttackId} SONUÇ: {r.Outcome.ToString().ToUpperInvariant()}");
            ShowBig(r.Outcome.ToString().ToUpperInvariant(), c);
            _flashColor = c;
            _flashUntil = Time.unscaledTime + 0.6f;
        }

        /// <summary>Saldırı düşmana hangi taraftan geliyor, insan diliyle (0° = sağ, saat yönü tersine).</summary>
        private static string Side(float incoming)
        {
            string[] names = { "sağdan", "sağ üstten", "üstten", "sol üstten", "soldan", "sol alttan", "alttan", "sağ alttan" };
            var i = Mathf.RoundToInt(incoming / 45f) % 8;
            return names[i];
        }

        private void ShowBig(string text, Color color)
        {
            _bigText = text;
            _bigColor = color;
            _bigUntil = Time.unscaledTime + 1.5f;
        }

        private void AddLog(string line)
        {
            _log.Add($"{Time.unscaledTime,6:0.00}  {line}");
            if (_log.Count > MaxLog) _log.RemoveAt(0);
        }

        private void OnGUI()
        {
            if (!visible) return;

            if (_bigStyle == null)
            {
                _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _logStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
            }

            if (_bigText != null && Time.unscaledTime < _bigUntil)
            {
                var a = Mathf.Clamp01((_bigUntil - Time.unscaledTime) / 0.5f);
                _bigStyle.normal.textColor = new Color(_bigColor.r, _bigColor.g, _bigColor.b, a);
                GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 90), _bigText, _bigStyle);
            }

            var h = 18 * MaxLog + 40;
            var text = "OLAYLAR (F3: debug görsellerini gizle)\n" + string.Join("\n", _log);
            GUI.Box(new Rect(10, Screen.height - h - 10, 520, h), text, _logStyle);
        }
    }
}
