using System;
using System.Diagnostics;
using EnemyDefense.Domain;
using Gyroslash.Phone;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Kılıç hareketinden saldırı çıkarır ve AttackEvent üretir (plans YIGIT.md madde 6, K7).
    ///
    /// Fikir:
    ///   1. Her kare kılıcın yönü (d) ve açısal hızı (ω) alınır. İkisi de dünya koordinatında.
    ///   2. Bıçak ucunun hızı = ω × d (vektör çarpımı). Dönen bir cismin üzerindeki noktanın hızı budur.
    ///   3. Bu hız kameranın ekran düzlemine izdüşürülür: x = sağ, y = yukarı.
    ///      swingAngle = atan2(y, x)  → kılıç ekranda hangi yöne gidiyor (0° = sağa, saat yönü tersine artar).
    ///      incomingAngle = swingAngle + 180° → saldırı düşmana hangi taraftan geliyor.
    ///      (Sağa savuruyorsan kılıç soldan gelir.)
    ///   4. Uç hızı startSpeed'i geçince Started, sürerken Active, endSpeed altına düşünce Ended.
    ///      Çok kısa sürenler Cancelled. Bitişten sonra kısa bir cooldown.
    ///
    /// speed = tepe hız / fullSpeed (0-1).
    /// confidence = hareketin ne kadarı ekran düzleminde ve tutarlı yönde (0-1). İleri-geri dürtme
    /// ya da zikzak düşük çıkar. Atakan'ın coordinator'ı düşük güvenli saldırıya savunma kararı vermez.
    ///
    /// Sıra: SwordController'dan SONRA çalışmalı ki aynı karenin verisini okusun.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class AttackDetector : MonoBehaviour
    {
        [Tooltip("Kılıç. Boşsa sahnede aranır.")]
        public SwordController sword;

        [Tooltip("Açıların ölçüldüğü bakış (ekran düzlemi). Boşsa kılıcın reference'ı, o da yoksa Main Camera.")]
        public Transform viewReference;

        [Tooltip("Eşikler. Boşsa varsayılanlar.")]
        public AttackDetectorConfig config;

        [Tooltip("Her olayı Console'a yaz (eşik ayarlarken işe yarar).")]
        public bool logEvents = true;

        /// <summary>Her AttackEvent'te tetiklenir (Started / Active / Ended / Cancelled).</summary>
        public event Action<AttackEvent> AttackEmitted;

        public bool IsAttacking => _attacking;
        public long CurrentAttackId => _attacking ? _attackId : -1;
        public AttackEvent LastEvent { get; private set; }

        /// <summary>Bu karedeki ham uç hızı (rad/s). Debug için.</summary>
        public float CurrentTipSpeed { get; private set; }

        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        /// <summary>Detector'ın saati, ms. SwordContact aynı saati kullanır.</summary>
        public static long NowMs => Clock.ElapsedMilliseconds;

        /// <summary>Sürmekte olan saldırının başladığı an (NowMs cinsinden). Saldırı yoksa -1.</summary>
        public long CurrentAttackStartedAtMs => _attacking ? _startedAtMs : -1;

        private AttackDetectorConfig _cfg;
        private long _nextAttackId = 1;

        private bool _attacking;
        private long _attackId;
        private long _startedAtMs;
        private long _lastActiveAtMs;
        private long _cooldownUntilMs;
        private float _peakSpeed;
        private Vector2 _sumPlanar;      // ekran düzlemindeki uç hızlarının toplamı (ortalama yön için)
        private float _sumMagnitude;     // 3B uç hızı büyüklüklerinin toplamı (güven için)

        // Saldırı bittikten sonra kısa süre temas kabul etmek için.
        private long _lastEndedAttackId = -1;
        private long _lastEndedAtMs;

        private void Awake()
        {
            _cfg = config != null ? config : ScriptableObject.CreateInstance<AttackDetectorConfig>();
            if (sword == null)
                sword = FindAnyObjectByType<SwordController>();
        }

        private void OnDisable()
        {
            if (_attacking)
                Finish(AttackPhase.Cancelled);
        }

        private Transform View
        {
            get
            {
                if (viewReference != null) return viewReference;
                if (sword != null && sword.reference != null) return sword.reference;
                return Camera.main != null ? Camera.main.transform : null;
            }
        }

        private void Update()
        {
            if (sword == null)
                return;

            var live = sword.HasLiveData;
            var view = View;

            // ω × d : bıçak ucunun hızı (bıçak 1 birim sayılır).
            var tip = live ? Vector3.Cross(sword.AngularVelocity, sword.BladeDirection) : Vector3.zero;
            var planar = view != null
                ? new Vector2(Vector3.Dot(tip, view.right), Vector3.Dot(tip, view.up))
                : new Vector2(tip.x, tip.y);
            var speed = tip.magnitude;
            CurrentTipSpeed = speed;

            var now = NowMs;

            if (!_attacking)
            {
                if (live && speed >= _cfg.startSpeed && now >= _cooldownUntilMs)
                {
                    _attacking = true;
                    _attackId = _nextAttackId++;
                    _startedAtMs = now;
                    _lastActiveAtMs = now;
                    _peakSpeed = speed;
                    _sumPlanar = planar;
                    _sumMagnitude = speed;
                    Emit(AttackPhase.Started);
                }
                return;
            }

            // Telefon koptu: yarım kalan saldırıyı iptal et.
            if (!live)
            {
                Finish(AttackPhase.Cancelled);
                return;
            }

            _sumPlanar += planar;
            _sumMagnitude += speed;
            _peakSpeed = Mathf.Max(_peakSpeed, speed);

            var duration = now - _startedAtMs;
            if (speed < _cfg.endSpeed)
            {
                Finish(duration < _cfg.minDurationMs ? AttackPhase.Cancelled : AttackPhase.Ended);
            }
            else if (duration >= _cfg.maxDurationMs)
            {
                Finish(AttackPhase.Ended);
            }
            else if (now - _lastActiveAtMs >= _cfg.activeIntervalMs)
            {
                _lastActiveAtMs = now;
                Emit(AttackPhase.Active);
            }
        }

        private void Finish(AttackPhase phase)
        {
            Emit(phase);
            _attacking = false;
            _cooldownUntilMs = NowMs + _cfg.cooldownMs;
            if (phase == AttackPhase.Ended)
            {
                _lastEndedAttackId = _attackId;
                _lastEndedAtMs = NowMs;
            }
        }

        /// <summary>
        /// Temas olursa hangi saldırıya sayılacak? Sürmekte olan saldırı, ya da az önce (contactGraceMs)
        /// biten saldırı. Saldırı yoksa false: kılıç düşmana öylece dayanıyorsa temas sayılmaz.
        /// </summary>
        public bool TryGetAttackForContact(out long attackId)
        {
            if (_attacking)
            {
                attackId = _attackId;
                return true;
            }
            if (_lastEndedAttackId >= 0 && NowMs - _lastEndedAtMs <= _cfg.contactGraceMs)
            {
                attackId = _lastEndedAttackId;
                return true;
            }
            attackId = -1;
            return false;
        }

        private void Emit(AttackPhase phase)
        {
            // Ortalama yön: tek karenin gürültüsü yerine saldırı boyunca toplanan yön.
            var swing = Mathf.Atan2(_sumPlanar.y, _sumPlanar.x) * Mathf.Rad2Deg;
            swing = NormalizeAngle(swing);
            var incoming = NormalizeAngle(swing + 180f);

            var speed01 = _cfg.fullSpeed > 0f ? Mathf.Clamp01(_peakSpeed / _cfg.fullSpeed) : 1f;
            var confidence = _sumMagnitude > 1e-5f ? Mathf.Clamp01(_sumPlanar.magnitude / _sumMagnitude) : 0f;

            var e = new AttackEvent(
                _attackId,
                phase,
                swing,
                incoming,
                speed01,
                confidence,
                sword.LastSourceTimestampMs,
                sword.LastReceivedTimestampMs,
                sword.LastSequence);

            LastEvent = e;
            if (logEvents)
                Debug.Log($"[AttackDetector] {e}");

            try
            {
                AttackEmitted?.Invoke(e);
            }
            catch (Exception ex)
            {
                // Dinleyenin hatası bizim durum makinemizi bozmasın.
                Debug.LogException(ex);
            }
        }

        /// <summary>Açıyı [0, 360) aralığına çeker. AttackEvent 360'ı kabul etmez.</summary>
        public static float NormalizeAngle(float degrees)
        {
            var a = Mathf.Repeat(degrees, 360f);
            return a >= 360f || float.IsNaN(a) ? 0f : a;
        }
    }
}
