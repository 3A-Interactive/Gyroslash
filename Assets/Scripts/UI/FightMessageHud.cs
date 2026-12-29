using EnemyDefense.Domain;
using Gyroslash.Phone;
using Gyroslash.UiLogic;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüşteki bütün yazılar tek satırda, düşmanın çubuklarının altında: vuruşun sonucu, haberler ve öğretilen
    /// hareket. Aynı anda biri görünür (MessageQueue); boşken sıradaki dersin ipucu durur (FightLessons).
    /// Ekranda ok varken satır susar: okunacak tek yazı okun kendi yazısı olsun (RoundHud).
    /// </summary>
    public sealed class FightMessageHud : MonoBehaviour
    {
        private const int MessageSize = 60;
        private const int HintSize = 44;
        private const float WeakSwingEvery = 0.75f;

        private static readonly Color BlockColor = new Color(0.62f, 0.82f, 1f);
        private static readonly Color BadColor = new Color(1f, 0.42f, 0.34f);

        private readonly MessageQueue _queue = new MessageQueue();
        private FightLessons _lessons;
        private RoundManager _round;
        private EnemyCombatTelegraph _telegraph;
        private QteRunner _qte;
        private PhoneReceiver _receiver;
        private PauseMenu _pauseMenu;
        private CanvasScaler _scaler;
        private GameObject _root;
        private CanvasGroup _group;
        private Text _text;
        private FightMessage _shownMessage;
        private int _startCount;
        private int _powerFrame = -1;
        private int _guardBreakFrame = -1;
        private int _flurryFrame = -1;
        private float _nextWeakAt;
        private bool _lockTold;

        public static FightMessageHud Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<FightMessageHud>();
            return existing != null ? existing : host.AddComponent<FightMessageHud>();
        }

        private bool Fighting => _round != null && _round.Model.State == RoundState.Running;

        /// <summary>Dövüş sürüyorsa haberi sıraya koyar; ekranı menü kaplıyorsa ya da dövüş yoksa false.</summary>
        public bool TryNotice(string text)
        {
            if (!Fighting || (_pauseMenu != null && _pauseMenu.CoversScreen)) return false;
            _queue.Post(text, MessageTone.Neutral, MessageKind.Notice);
            return true;
        }

        private void Start()
        {
            _round = GetComponent<RoundManager>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            _qte = FindAnyObjectByType<QteRunner>();
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            _lessons = new FightLessons(UiPreferences.Lessons);
            Build();
            _round.SpecialHitTriggered += OnSpecialHit;
            _round.ResultApplied += OnResult;
            _round.WeakSwingRejected += OnWeakSwing;
            _round.FlurryBlocked += OnFlurry;
            _round.PromptCut += OnPromptCut;
            _round.EnemyDowned += OnEnemyDowned;
            _round.EnemyFell += OnEnemyFell;
            _round.LastStandStarted += OnLastStand;
            _round.LastStandEnded += OnLastStandEnded;
            _round.PlayerStruck += OnStruck;
            _round.OvertimeStarted += OnOvertime;
            if (_telegraph != null) _telegraph.BossPhaseChanged += OnBossPhase;
        }

        private void OnDestroy()
        {
            UiPreferences.Changed -= ApplyScale;
            if (_telegraph != null) _telegraph.BossPhaseChanged -= OnBossPhase;
            if (_round == null) return;
            _round.SpecialHitTriggered -= OnSpecialHit;
            _round.ResultApplied -= OnResult;
            _round.WeakSwingRejected -= OnWeakSwing;
            _round.FlurryBlocked -= OnFlurry;
            _round.PromptCut -= OnPromptCut;
            _round.EnemyDowned -= OnEnemyDowned;
            _round.EnemyFell -= OnEnemyFell;
            _round.LastStandStarted -= OnLastStand;
            _round.LastStandEnded -= OnLastStandEnded;
            _round.PlayerStruck -= OnStruck;
            _round.OvertimeStarted -= OnOvertime;
        }

        private void ApplyScale() => UiPreferences.ApplyHudScale(_scaler);

        // ---- Olaylar

        // ResultApplied'dan hemen önce gelir.
        private void OnSpecialHit(bool power, bool guardBreak)
        {
            if (power) _powerFrame = Time.frameCount;
            if (!guardBreak) return;
            _guardBreakFrame = Time.frameCount;
            _queue.Post("Gardı kırıldı, şimdi vur!", MessageTone.Good, MessageKind.Urgent);
        }

        private void OnResult(CombatResult result, int points)
        {
            switch (result.Outcome)
            {
                case CombatOutcome.Hit:
                    Learn(FightLesson.Strike);
                    if (_guardBreakFrame != Time.frameCount)
                    {
                        var combo = _round.Model.Combo;
                        var word = _powerFrame == Time.frameCount ? "Güçlü kesik!" : "İsabet!";
                        _queue.Post(combo > 1 ? $"{word}  x{combo}" : word, MessageTone.Good, MessageKind.Result);
                    }
                    break;
                case CombatOutcome.Blocked:
                    if (_flurryFrame != Time.frameCount) _queue.Post("Gardına çarptı", MessageTone.Guard, MessageKind.Result);
                    break;
                case CombatOutcome.Missed:
                    _queue.Post("Iskaladın", MessageTone.Neutral, MessageKind.Result);
                    break;
            }
        }

        // ResultApplied'dan önce gelir; "Gardına çarptı" bunun üstüne yazmasın.
        private void OnFlurry()
        {
            _flurryFrame = Time.frameCount;
            _queue.Post("Boşuna sallama, açığını bekle!", MessageTone.Bad, MessageKind.Result);
        }

        private void OnWeakSwing()
        {
            if (Time.unscaledTime < _nextWeakAt) return;
            _nextWeakAt = Time.unscaledTime + WeakSwingEvery;
            _queue.Post("Daha geniş savur", MessageTone.Neutral, MessageKind.Result);
        }

        private void OnPromptCut(QteKind kind, float angle, int points)
        {
            if (kind != QteKind.Attack) return;
            Learn(FightLesson.Cut);
            if (_telegraph != null && _telegraph.IsStaggered) _queue.Post("Sersemledi, vur!", MessageTone.Good, MessageKind.Result);
        }

        private void OnStruck(StrikeReport report)
        {
            if (!report.Downed) _queue.Post(report.Damage >= 20 ? "Fena yedin!" : "Vuruldun!", MessageTone.Bad, MessageKind.Result);
        }

        private void OnEnemyDowned() => _queue.Post("Bitir onu!", MessageTone.Good, MessageKind.Urgent);

        private void OnEnemyFell()
        {
            var left = _round.Model.TargetDefeats - _round.Model.Defeats;
            _queue.Post(left > 0 ? $"Düştü! {left} kişi kaldı" : "Düştü!", MessageTone.Good, MessageKind.Urgent);
        }

        private void OnLastStand() => _queue.Post("Ölüyorsun! Hepsini tuttur, ayağa kalk", MessageTone.Bad, MessageKind.Urgent);

        private void OnLastStandEnded(bool survived)
        {
            if (survived) _queue.Post("Ayağa kalktın!", MessageTone.Good, MessageKind.Urgent);
        }

        private void OnBossPhase() => _queue.Post($"{_round.EnemyTitle} tarz değiştirdi!", MessageTone.Bad, MessageKind.Urgent);

        private void OnOvertime() => _queue.Post("Süre doldu, canın azaldı!", MessageTone.Bad, MessageKind.Notice);

        private void Learn(FightLesson lesson)
        {
            if (_lessons.Knows(lesson)) return;
            _lessons.Did(lesson);
            UiPreferences.SaveLessons(_lessons.Learned);
        }

        // ---- Kare

        private void Update()
        {
            var model = _round.Model;
            if (model.StartCount != _startCount)
            {
                _startCount = model.StartCount;
                _queue.Clear();
                _lockTold = false;
                _lessons.BeginFight();
                if (!string.IsNullOrEmpty(model.Plan.Title)) _queue.Post(model.Plan.Title, MessageTone.Neutral, MessageKind.Notice);
            }

            var visible = Fighting && (_pauseMenu == null || !_pauseMenu.CoversScreen);
            if (_root.activeSelf != visible) _root.SetActive(visible);
            var paused = _pauseMenu != null && _pauseMenu.IsPaused;
            if (Fighting && !paused) StepFight(model);
            else if (!Fighting) _lessons.EndFight();
            if (visible) Draw();
        }

        private void StepFight(RoundModel model)
        {
            var dt = Time.unscaledDeltaTime;
            _queue.Tick(dt);
            if (model.TargetReached) _lessons.EndFight();
            var known = _lessons.Learned;
            // Dövüşün adı ekrandayken ders süresi işlemesin.
            if (_queue.Current == null || _queue.Current.Kind == MessageKind.Result) _lessons.Tick(dt);
            if (_lessons.Learned != known) UiPreferences.SaveLessons(_lessons.Learned);

            var strategy = _round.defense != null ? _round.defense.AdaptiveStrategy : null;
            if (_lockTold || strategy == null || !strategy.LockedSector.HasValue || _lessons.Current != null) return;
            _lockTold = true;
            _queue.Post("Bu yöne alıştı, başka yönden vur", MessageTone.Neutral, MessageKind.Notice);
        }

        private void Draw()
        {
            if (_qte != null && (_qte.IsOpen || (_qte.IsSequenceRunning && _qte.Number > 0)))
            {
                _group.alpha = 0f;
                return;
            }
            var message = _queue.Current;
            if (message != null)
            {
                if (message != _shownMessage)
                {
                    _text.text = message.Text;
                    _text.color = ColorOf(message.Tone);
                    _text.resizeTextMaxSize = MessageSize;
                }
                _shownMessage = message;
                _group.alpha = Mathf.Clamp01((message.Life - _queue.Age) / 0.25f);
                return;
            }

            _shownMessage = null;
            var hint = _lessons.Current.HasValue ? HintFor(_lessons.Current.Value) : string.Empty;
            if (hint.Length > 0)
            {
                if (_text.text != hint) _group.alpha = 0f;
                _text.text = hint;
                _text.color = HudStyle.Cream;
                _text.resizeTextMaxSize = HintSize;
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, hint.Length > 0 ? 1f : 0f, 5f * Time.unscaledDeltaTime);
        }

        private string HintFor(FightLesson lesson)
        {
            var phone = _receiver != null && _receiver.HasRealPhone;
            switch (lesson)
            {
                case FightLesson.Strike: return phone ? "Şimdi telefonu geniş savur, düşmana vur" : "Şimdi sol tıkla, düşmana vur";
                default: return "Saldırınca ok çıkar: süre bitmeden o yöne savur";
            }
        }

        private static Color ColorOf(MessageTone tone)
        {
            switch (tone)
            {
                case MessageTone.Good: return HudStyle.Gold;
                case MessageTone.Bad: return BadColor;
                case MessageTone.Guard: return BlockColor;
                default: return HudStyle.Cream;
            }
        }

        private void Build()
        {
            var canvas = UiKit.MakeCanvas(transform, "FightMessage Canvas", 13, out _group);
            _root = canvas.gameObject;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
            _scaler = canvas.GetComponent<CanvasScaler>();
            ApplyScale();
            UiPreferences.Changed += ApplyScale;

            var back = HudStyle.MakeImage(canvas, "Back", null, new Color(0.08f, 0.05f, 0.03f, 0.62f));
            HudStyle.Place(back.rectTransform, UiKit.TopCenter, UiKit.Center, new Vector2(0f, -308f), new Vector2(1000f, 84f));
            _text = UiKit.Label(back.rectTransform, "Text", string.Empty, MessageSize, HudStyle.Cream, UiKit.Center, Vector2.zero, new Vector2(960f, 80f));
            HudStyle.AddOutline(_text, UiKit.TextOutline, 2.5f);
            _root.SetActive(false);
        }
    }
}
