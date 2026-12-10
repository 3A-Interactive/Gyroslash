using System.Collections.Generic;
using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Timing;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EnemyDefense.Sandbox
{
    /// <summary>
    /// Telefonsuz elle deneme ortamı. Sahneye hiçbir şey eklemeden Play'e basın; kendi kendine kurulur.
    /// Düşman ekranın ortasındadır. Fareyle düşmanın hangi yanına tıklarsanız saldırı o taraftan gelir:
    /// Started → (bekleme) → temas → Ended. Sonuç Hit / Blocked / Missed ekranda görünür.
    /// </summary>
    public sealed class MouseSandbox : MonoBehaviour
    {
        // Ayarlanabilir: kılıcın düşmana ulaşma süresi (Started'dan temasa).
        private const bool AutoStart = false;
        private const int ContactDelayMs = 500;
        private const int EndedAfterContactMs = 100;

        private sealed class UnityClock : IClock
        {
            public long NowMs => (long)(Time.timeAsDouble * 1000.0);
        }

        private struct Pending
        {
            public long DueMs;
            public System.Action Run;
        }

        private readonly List<Pending> _pending = new List<Pending>();
        private readonly List<string> _log = new List<string>();
        private readonly UnityClock _clock = new UnityClock();

        private EnemyDefenseFsm _fsm;
        private DefenseCoordinator _coordinator;
        private long _nextAttackId = 1;
        private int _hits, _blocks, _misses;
        private string _lastResult = "-";
        private Color _lastResultColor = Color.white;
        private string _lastDecision = "-";
        private float _lastAngle = -1f;
        private AttackDirectionSector? _lastSector;
        private GUIStyle _label, _big, _small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            // Oyun reposunda kapalıdır (kendi sahnelerini bozmasın); orada bileşeni boş bir GameObject'e ekleyin.
            if (!AutoStart || FindFirstObjectByType<MouseSandbox>() != null) return;
            new GameObject("MouseSandbox").AddComponent<MouseSandbox>();
        }

        private void Start()
        {
            _fsm = new EnemyDefenseFsm(new DefenseTimingConfig(80, 400, 200, 2000), _clock);
            var config = new DecisionConfig(minConfidence: 0.5f, reactionDelayMs: 250, activeDurationMs: 300);
            _coordinator = new DefenseCoordinator(
                _fsm, new DirectDefenseStrategy(DefenseMapping.MvpDefault, config), config);
            _fsm.Transitioned += t =>
            {
                _log.Add(t.ToString());
                if (_log.Count > 12) _log.RemoveAt(0);
                if (t.To == DefenseState.Reacting && _fsm.ActiveCommand != null)
                    _lastDecision = _fsm.ActiveCommand.ToString();
            };
            _coordinator.StartRound();
        }

        private void Update()
        {
            _coordinator.Tick();

            var now = _clock.NowMs;
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].DueMs > now) continue;
                var run = _pending[i].Run;
                _pending.RemoveAt(i);
                run();
            }

            if (ClickPressed()) Attack();
            if (RPressed()) RestartRound();
            if (KPressed()) _coordinator.OnKnockedOut();
        }

        // Yeni Input System (Gyroslash oyun reposu) ve eski Input Manager (bu repo) birlikte desteklenir.
#if ENABLE_INPUT_SYSTEM
        private static bool ClickPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        private static bool RPressed() => Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
        private static bool KPressed() => Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame;
        private static Vector2 MousePos() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        private static bool ClickPressed() => Input.GetMouseButtonDown(0);
        private static bool RPressed() => Input.GetKeyDown(KeyCode.R);
        private static bool KPressed() => Input.GetKeyDown(KeyCode.K);
        private static Vector2 MousePos() => Input.mousePosition;
#endif

        private Vector2 Center => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        private void Attack()
        {
            var m = MousePos() - Center; // y yukarı
            if (m.magnitude < 20f) return; // tam ortaya tıklamak yön vermez

            var angle = Mathf.Atan2(m.y, m.x) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            var swing = (angle + 180f) % 360f;
            var id = _nextAttackId++;
            _lastAngle = angle;
            _lastSector = SectorClassifier.Classify(angle);

            Send(id, AttackPhase.Started, swing, angle);
            Later(ContactDelayMs, () =>
            {
                var result = _coordinator.OnContact(id);
                if (result != null) ShowResult(result.Outcome);
            });
            Later(ContactDelayMs + EndedAfterContactMs, () => Send(id, AttackPhase.Ended, swing, angle));
        }

        private void Send(long id, AttackPhase phase, float swing, float incoming)
        {
            var now = _clock.NowMs;
            var res = _coordinator.OnAttackEvent(new AttackEvent(id, phase, swing, incoming, 0.8f, 0.9f, now, now, 0));
            if (phase == AttackPhase.Started)
                _log.Add($"attack #{id} Started {incoming:0}° → {res}");
            if (_log.Count > 12) _log.RemoveAt(0);
        }

        private void Later(int ms, System.Action run)
        {
            _pending.Add(new Pending { DueMs = _clock.NowMs + ms, Run = run });
        }

        private void ShowResult(CombatOutcome outcome)
        {
            _lastResult = outcome.ToString().ToUpperInvariant();
            switch (outcome)
            {
                case CombatOutcome.Hit: _hits++; _lastResultColor = new Color(1f, 0.35f, 0.35f); break;
                case CombatOutcome.Blocked: _blocks++; _lastResultColor = new Color(0.4f, 0.7f, 1f); break;
                default: _misses++; _lastResultColor = new Color(1f, 0.85f, 0.3f); break;
            }
        }

        private void RestartRound()
        {
            _pending.Clear();
            _coordinator.EndRound();
            _coordinator.StartRound();
            _hits = _blocks = _misses = 0;
            _lastResult = "-";
            _lastDecision = "-";
            _lastSector = null;
            _log.Add("--- yeni raunt ---");
        }

        private static Color StateColor(DefenseState s)
        {
            switch (s)
            {
                case DefenseState.Observing: return new Color(0.35f, 0.75f, 0.4f);
                case DefenseState.Reacting: return new Color(0.95f, 0.85f, 0.3f);
                case DefenseState.Guarding: return new Color(0.3f, 0.55f, 1f);
                case DefenseState.Dodging: return new Color(0.7f, 0.4f, 0.95f);
                case DefenseState.Recovering: return new Color(0.95f, 0.55f, 0.25f);
                case DefenseState.KnockedOut: return new Color(0.25f, 0.25f, 0.25f);
                default: return new Color(0.5f, 0.5f, 0.5f);
            }
        }

        private void Box(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private void OnGUI()
        {
            if (_fsm == null) return;
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { fontSize = 16 };
                _big = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            }

            var cx = Screen.width * 0.5f;
            var cy = Screen.height * 0.5f;

            // Sekiz sektör: merkez açısından küçük kutular. Son saldırının sektörü parlar.
            const float ring = 170f;
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f;
                var rad = a * Mathf.Deg2Rad;
                var px = cx + Mathf.Cos(rad) * ring;
                var py = cy - Mathf.Sin(rad) * ring;
                var sector = SectorClassifier.Classify(a);
                var lit = _lastSector.HasValue && _lastSector.Value == sector;
                Box(new Rect(px - 22, py - 22, 44, 44), lit ? new Color(1f, 0.9f, 0.2f) : new Color(0.2f, 0.2f, 0.2f, 0.8f));
                GUI.Label(new Rect(px - 22, py - 10, 44, 20), a.ToString("0") + "°", _small);
            }

            // Düşman
            var state = _fsm.CurrentState;
            Box(new Rect(cx - 60, cy - 80, 120, 160), StateColor(state));
            GUI.Label(new Rect(cx - 110, cy - 20, 220, 40), state.ToString(), _big);
            var cmd = _fsm.ActiveCommand;
            if (cmd != null)
                GUI.Label(new Rect(cx - 110, cy + 20, 220, 30), cmd.Action.ToString(), _big);
            if (_fsm.IsBlockWindowOpen)
                Box(new Rect(cx - 70, cy - 90, 140, 8), Color.white);

            // Sol panel: sonuç ve sayaçlar
            GUI.Label(new Rect(20, 15, 600, 30), "TIKLA: düşmanın hangi yanından saldıracağını seç   |   R: yeni raunt   K: KO", _label);
            var prev = GUI.contentColor;
            GUI.contentColor = _lastResultColor;
            GUI.Label(new Rect(20, 50, 400, 40), "Son sonuç: " + _lastResult, _big);
            GUI.contentColor = prev;
            GUI.Label(new Rect(20, 95, 500, 30), $"Hit {_hits}   Blocked {_blocks}   Missed {_misses}", _label);
            GUI.Label(new Rect(20, 125, Screen.width - 40, 30), "Son karar: " + _lastDecision, _label);
            if (_lastAngle >= 0f)
                GUI.Label(new Rect(20, 155, 600, 30), $"Son açı: {_lastAngle:0}° → sektör {_lastSector}", _label);

            // Alt: geçiş günlüğü
            var y = Screen.height - 20 - _log.Count * 18;
            foreach (var line in _log)
            {
                GUI.Label(new Rect(20, y, Screen.width - 40, 20), line, _small);
                y += 18;
            }
        }
    }
}
