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
        private const bool AutoStart = false;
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
        private AdaptiveDefenseStrategy _strategy;
        private long _nextAttackId = 1;
        private int _hits, _blocks, _misses;
        private string _lastResult = "-";
        private Color _lastResultColor = Color.white;
        private string _lastDecision = "-";
        private float _lastAngle = -1f;
        private AttackDirectionSector? _lastSector;
        private GUIStyle _label, _big, _small;

        // --- Ayar paneli (P): kaydırıcı değerleri. Değişince strateji yeniden kurulur. ---
        private bool _panelOpen;
        private int _windowSize = 10;
        private int _minSamples = 3;
        private float _minShare = 0.4f;
        private int _preparedDelayMs = 60;
        private float _maxRatio = 0.75f;
        private int _reactionDelayMs = 200;
        private int _contactDelayMs = 190; // kılıcın düşmana ulaşma süresi (Started'dan temasa)
        private int _rampMs = 60000;       // 0 = rampa yok (üst sınır baştan tam)
        private float _rampStart = 0.5f;   // rampa başında üst sınırın kesri
        private float _decayFactor = 0.85f;       // üssel sönümleme (0, 1]
        private float _hitWeight = 0.35f;         // Hit yenen yönlere ek ağırlık [0, 1]
        private int _maxConsecutivePrepared = 3;  // üst üste en fazla hazırlıklı blok (0 = sınırsız)
        private float _rhythmBreakMultiplier = 1.8f; // ritim bozma eşiği (0 = kapalı)
        private int _lockdownWindowCount = 5;     // son pencerede bu kadar aynı yön → kilit (0 = kapalı)
        private int _lockdownStreak = 4;          // arka arkaya bu kadar aynı yön → kilit (0 = kapalı)
        private float _dodgeSpeedThreshold = 0.85f; // bu hız ve üstünde sektörden bağımsız Dodge (0 = kapalı)
        private float _attackSpeed = 0.7f;        // sandbox'ta gönderilen saldırı hızı [0, 1]
        private Vector2 _panelScroll;
        private const float PanelWidth = 340f;
        private const float PanelMaxHeight = 620f;

        // --- Otomatik deney (T) ---
        private const int ExperimentIntervalMs = 700; // iki saldırı arası
        private const int SameSectorCount = 12;       // önce hep aynı yönden
        private const int ChangedSectorCount = 8;     // sonra yön değişir
        private const float SameAngle = 0f;           // sağ sektör
        private const float ChangedAngle = 135f;      // sol-üst sektör

        private sealed class Trial
        {
            public bool AfterChange;
            public bool Prepared;
            public CombatOutcome? Outcome;
        }

        private readonly List<Trial> _trials = new List<Trial>();
        private readonly Dictionary<long, Trial> _trialById = new Dictionary<long, Trial>();
        private bool _experimentRunning;
        private int _experimentLaunched;
        private long _nextLaunchMs;
        private long _experimentEndMs;
        private string[] _report;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            // Oyun reposunda kapalıdır (kendi sahnelerini bozmasın); orada bileşeni boş bir GameObject'e ekleyin.
            if (!AutoStart || FindAnyObjectByType<MouseSandbox>() != null) return;
            new GameObject("MouseSandbox").AddComponent<MouseSandbox>();
        }

        private void Start() => Build();

        /// <summary>Düşmanı güncel ayarlarla baştan kurar (raunt ve sayaçlar sıfırlanır).</summary>
        private void Build()
        {
            _pending.Clear();
            _experimentRunning = false;
            _hits = _blocks = _misses = 0;
            _lastResult = "-";
            _lastDecision = "-";
            _lastSector = null;
            _log.Clear();

            _fsm = new EnemyDefenseFsm(new DefenseTimingConfig(80, 400, 200, 2000), _clock);
            var config = new DecisionConfig(minConfidence: 0.5f, reactionDelayMs: _reactionDelayMs, activeDurationMs: 300);
            var adaptation = new AdaptationConfig(_windowSize, _minSamples, _minShare, _preparedDelayMs, _maxRatio,
                frequencyWeight: 0.6f, sequenceWeight: 0.4f, rampDurationMs: _rampMs, rampStartFraction: _rampStart,
                decayFactor: _decayFactor, hitWeight: _hitWeight,
                maxConsecutivePrepared: _maxConsecutivePrepared, rhythmBreakMultiplier: _rhythmBreakMultiplier,
                lockdownWindowCount: _lockdownWindowCount, lockdownStreak: _lockdownStreak,
                dodgeSpeedThreshold: _dodgeSpeedThreshold);
            _strategy = new AdaptiveDefenseStrategy(DefenseMapping.MvpDefault, config, adaptation, _clock);
            _coordinator = new DefenseCoordinator(_fsm, _strategy, config);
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

            if (ClickPressed() && !MouseOverPanel()) Attack();
            if (RPressed()) RestartRound();
            if (KPressed()) _coordinator.OnKnockedOut();
            if (PPressed()) _panelOpen = !_panelOpen;
            if (TPressed()) StartExperiment();
            UpdateExperiment(now);
        }

        // Fare açık panelin üzerindeyse tıklama saldırı sayılmaz.
        private bool MouseOverPanel()
        {
            if (!_panelOpen) return false;
            var m = MousePos();
            return PanelArea().Contains(new Vector2(m.x, Screen.height - m.y));
        }

        private static Rect PanelArea()
        {
            var h = Mathf.Min(PanelMaxHeight, Mathf.Max(200f, Screen.height - 20f));
            return new Rect(Screen.width - PanelWidth - 10f, 10f, PanelWidth, h);
        }

        // Yeni Input System (Gyroslash oyun reposu) ve eski Input Manager (bu repo) birlikte desteklenir.
#if ENABLE_INPUT_SYSTEM
        private static bool ClickPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        private static bool RPressed() => Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
        private static bool KPressed() => Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame;
        private static bool PPressed() => Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
        private static bool TPressed() => Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;
        private static Vector2 MousePos() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        private static bool ClickPressed() => Input.GetMouseButtonDown(0);
        private static bool RPressed() => Input.GetKeyDown(KeyCode.R);
        private static bool KPressed() => Input.GetKeyDown(KeyCode.K);
        private static bool PPressed() => Input.GetKeyDown(KeyCode.P);
        private static bool TPressed() => Input.GetKeyDown(KeyCode.T);
        private static Vector2 MousePos() => Input.mousePosition;
#endif

        private Vector2 Center => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        private void Attack()
        {
            var m = MousePos() - Center; // y yukarı
            if (m.magnitude < 20f) return; // tam ortaya tıklamak yön vermez

            var angle = Mathf.Atan2(m.y, m.x) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            Launch(angle, null);
        }

        /// <summary>Verilen açıdan bir saldırı başlatır. Deneyde trial doludur; sonucu oraya yazılır.</summary>
        private void Launch(float angle, Trial trial)
        {
            var swing = (angle + 180f) % 360f;
            var id = _nextAttackId++;
            _lastAngle = angle;
            _lastSector = SectorClassifier.Classify(angle);

            var started = Send(id, AttackPhase.Started, swing, angle);
            if (trial != null)
            {
                // Hazırlıklı mı? Yalnızca savunma gerçekten başladıysa anlamlı.
                trial.Prepared = started == AttackEventResult.DefenseStarted && _strategy.LastWasPrepared;
                _trialById[id] = trial;
            }
            Later(_contactDelayMs, () =>
            {
                var result = _coordinator.OnContact(id);
                if (result == null) return;
                ShowResult(result.Outcome);
                if (_trialById.TryGetValue(id, out var t)) t.Outcome = result.Outcome;
            });
            Later(_contactDelayMs + EndedAfterContactMs, () => Send(id, AttackPhase.Ended, swing, angle));
        }

        private AttackEventResult Send(long id, AttackPhase phase, float swing, float incoming)
        {
            var now = _clock.NowMs;
            var res = _coordinator.OnAttackEvent(new AttackEvent(id, phase, swing, incoming, _attackSpeed, 0.9f, now, now, 0));
            if (phase == AttackPhase.Started)
                _log.Add($"attack #{id} Started {incoming:0}° → {res}");
            if (_log.Count > 12) _log.RemoveAt(0);
            return res;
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
            _experimentRunning = false;
            _hits = _blocks = _misses = 0;
            _lastResult = "-";
            _lastDecision = "-";
            _lastSector = null;
            _log.Add("--- yeni raunt ---");
        }

        // ---------------- Otomatik deney ----------------

        /// <summary>Yeni raunt açar; 12 saldırı aynı sektörden, sonra 8 saldırı başka sektörden gelir.</summary>
        private void StartExperiment()
        {
            RestartRound();
            _trials.Clear();
            _trialById.Clear();
            _report = null;
            _experimentLaunched = 0;
            _nextLaunchMs = _clock.NowMs;
            _experimentRunning = true;
            _log.Add("--- deney başladı ---");
        }

        private void UpdateExperiment(long now)
        {
            if (!_experimentRunning) return;
            var total = SameSectorCount + ChangedSectorCount;

            if (_experimentLaunched < total)
            {
                if (now < _nextLaunchMs) return;
                var afterChange = _experimentLaunched >= SameSectorCount;
                var trial = new Trial { AfterChange = afterChange };
                _trials.Add(trial);
                Launch(afterChange ? ChangedAngle : SameAngle, trial);
                _experimentLaunched++;
                _nextLaunchMs = now + ExperimentIntervalMs;
                // Son saldırının sonucu gelince rapor hazırlanır.
                _experimentEndMs = now + _contactDelayMs + EndedAfterContactMs + 300;
                return;
            }

            if (now >= _experimentEndMs)
            {
                _experimentRunning = false;
                _report = BuildReport();
            }
        }

        private string[] BuildReport()
        {
            int hit = 0, blocked = 0, missed = 0, prepared = 0;
            var firstHitAfterChange = 0; // 0 = hiç yok
            var afterIndex = 0;
            foreach (var t in _trials)
            {
                if (t.AfterChange) afterIndex++;
                if (t.Prepared) prepared++;
                switch (t.Outcome)
                {
                    case CombatOutcome.Hit:
                        hit++;
                        if (t.AfterChange && firstHitAfterChange == 0) firstHitAfterChange = afterIndex;
                        break;
                    case CombatOutcome.Blocked: blocked++; break;
                    case CombatOutcome.Missed: missed++; break;
                }
            }

            var n = _trials.Count;
            return new[]
            {
                $"DENEY SONUCU  ({SameSectorCount} aynı yön + {ChangedSectorCount} farklı yön)",
                $"Hit {hit}   Blocked {blocked}   Missed {missed}   (toplam {n})",
                $"Hazırlıklı savunma: {prepared}/{n}  (%{(n > 0 ? 100f * prepared / n : 0f):0})",
                "Yön değişiminden sonra ilk Hit: " +
                    (firstHitAfterChange > 0 ? $"{firstHitAfterChange}. saldırıda" : "yok (hiç vurulmadı)"),
            };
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

        private void DrawReport()
        {
            var r = new Rect(20, 280, 620, 20 + _report.Length * 26);
            Box(r, new Color(0f, 0f, 0f, 0.75f));
            for (var i = 0; i < _report.Length; i++)
                GUI.Label(new Rect(r.x + 10, r.y + 8 + i * 26, r.width - 20, 26), _report[i], _label);
        }

        // Sağ üst ayar paneli. Herhangi bir değer değişirse düşman yeni ayarlarla yeniden kurulur.
        private void DrawPanel()
        {
            var area = PanelArea();
            Box(area, new Color(0f, 0f, 0f, 0.8f));
            GUILayout.BeginArea(new Rect(area.x + 8, area.y + 6, area.width - 16, area.height - 12));
            GUILayout.Label("AYARLAR (değişince raunt sıfırlanır)", _small);
            _panelScroll = GUILayout.BeginScrollView(_panelScroll);

            var w = Mathf.RoundToInt(SliderRow("windowSize", _windowSize, 3, 20));
            var ms = Mathf.RoundToInt(SliderRow("minSamples", _minSamples, 1, 10));
            var share = SliderRow("minPredictionShare", _minShare, 0f, 1f);
            var pd = Mathf.RoundToInt(SliderRow("preparedReactionDelayMs", _preparedDelayMs, 0, 400));
            var ratio = SliderRow("maxPreparedRatio", _maxRatio, 0f, 1f);
            var rd = Mathf.RoundToInt(SliderRow("reactionDelayMs (normal)", _reactionDelayMs, 0, 800));
            var cd = Mathf.RoundToInt(SliderRow("contactDelayMs (temas)", _contactDelayMs, 100, 700));
            var ramp = Mathf.RoundToInt(SliderRow("rampDurationMs (0=kapalı)", _rampMs, 0, 120000) / 1000f) * 1000;
            var rampStart = SliderRow("rampStartFraction", _rampStart, 0f, 1f);
            var decay = SliderRow("decayFactor (1=eşit)", _decayFactor, 0.1f, 1f);
            var hitW = SliderRow("hitWeight (hasar hafızası)", _hitWeight, 0f, 1f);
            var maxConsec = Mathf.RoundToInt(SliderRow("maxConsecutivePrepared (0=∞)", _maxConsecutivePrepared, 0, 10));
            var rhythm = SliderRow("rhythmBreakMultiplier (0=kapalı)", _rhythmBreakMultiplier, 0f, 4f);
            var lockWin = Mathf.RoundToInt(SliderRow("lockdownWindowCount (0=kapalı)", _lockdownWindowCount, 0, 15));
            var lockStreak = Mathf.RoundToInt(SliderRow("lockdownStreak (0=kapalı)", _lockdownStreak, 0, 10));
            var dodgeSpeed = SliderRow("dodgeSpeedThreshold (0=kapalı)", _dodgeSpeedThreshold, 0f, 1f);
            var attackSpeed = SliderRow("attackSpeed (test hızı)", _attackSpeed, 0f, 1f);

            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (ramp == _rampMs && Mathf.Approximately(rampStart, _rampStart) && w == _windowSize && ms == _minSamples && Mathf.Approximately(share, _minShare) &&
                pd == _preparedDelayMs && Mathf.Approximately(ratio, _maxRatio) && rd == _reactionDelayMs && cd == _contactDelayMs &&
                Mathf.Approximately(decay, _decayFactor) && Mathf.Approximately(hitW, _hitWeight) &&
                maxConsec == _maxConsecutivePrepared && Mathf.Approximately(rhythm, _rhythmBreakMultiplier) &&
                lockWin == _lockdownWindowCount && lockStreak == _lockdownStreak &&
                Mathf.Approximately(dodgeSpeed, _dodgeSpeedThreshold) && Mathf.Approximately(attackSpeed, _attackSpeed))
                return;

            _windowSize = w; _minSamples = ms; _minShare = share;
            _rampMs = ramp; _rampStart = rampStart;
            _preparedDelayMs = pd; _maxRatio = ratio; _reactionDelayMs = rd; _contactDelayMs = cd;
            _decayFactor = decay; _hitWeight = hitW;
            _maxConsecutivePrepared = maxConsec; _rhythmBreakMultiplier = rhythm;
            _lockdownWindowCount = lockWin; _lockdownStreak = lockStreak;
            _dodgeSpeedThreshold = dodgeSpeed; _attackSpeed = attackSpeed;
            Build();
            _report = null;
        }

        private float SliderRow(string name, float value, float min, float max)
        {
            GUILayout.Label($"{name}: {value:0.##}", _small);
            return GUILayout.HorizontalSlider(value, min, max);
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

            // Sekiz sektör: son saldırı sarı, ön-duruş camgöbeği çerçeve, kilitli sektör kırmızı çerçeve.
            const float ring = 170f;
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f;
                var rad = a * Mathf.Deg2Rad;
                var px = cx + Mathf.Cos(rad) * ring;
                var py = cy - Mathf.Sin(rad) * ring;
                var sector = SectorClassifier.Classify(a);
                var lit = _lastSector.HasValue && _lastSector.Value == sector;
                var locked = _strategy.LockedSector.HasValue && _strategy.LockedSector.Value == sector;
                var anticipated = _strategy.AnticipatedSector.HasValue && _strategy.AnticipatedSector.Value == sector;
                if (locked)
                    Box(new Rect(px - 28, py - 28, 56, 56), new Color(1f, 0.25f, 0.25f, 0.95f));
                else if (anticipated)
                    Box(new Rect(px - 26, py - 26, 52, 52), new Color(0.2f, 0.85f, 1f, 0.9f));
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
            var guess = _strategy.LastPrediction.HasValue
                ? $"{_strategy.LastPrediction.Value} (%{_strategy.LastPredictionShare * 100f:0})"
                : "yok (az veri)";
            GUI.Label(new Rect(20, 185, 800, 30),
                $"Tahmin: {guess}   hazırlıklı: {(_strategy.LastWasPrepared ? "EVET (hızlı tepki)" : "hayır")}   hafıza: {_strategy.SamplesSeen}", _label);

            var anticipatedText = _strategy.AnticipatedSector.HasValue
                ? $"{_strategy.AnticipatedSector.Value} ({_strategy.AnticipatedAction})"
                : "yok";
            var lockText = _strategy.LockedSector.HasValue ? $"KİLİTLİ ({_strategy.LockedSector.Value})" : "yok";
            var maxConsecText = _maxConsecutivePrepared > 0 ? _maxConsecutivePrepared.ToString() : "∞";
            GUI.Label(new Rect(20, 215, 950, 30),
                $"Ön-duruş: {anticipatedText}   kilit: {lockText}   ardışık: {_strategy.ConsecutivePrepared}/{maxConsecText}   ritim bozma: {(_strategy.LastRhythmBroken ? "EVET" : "hayır")}", _label);

            GUI.Label(new Rect(20, 245, Screen.width - 40, 30),
                "P: ayar paneli   T: otomatik deney" + (_experimentRunning ? $"   (deney sürüyor {_experimentLaunched}/{SameSectorCount + ChangedSectorCount})" : ""),
                _label);

            if (_report != null) DrawReport();
            if (_panelOpen) DrawPanel();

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
