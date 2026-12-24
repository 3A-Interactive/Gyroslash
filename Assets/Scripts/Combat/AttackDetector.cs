using System;
using System.Diagnostics;
using EnemyDefense.Domain;
using Gyroslash.Motion;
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
    /// Yön ve savuruş takibi SwingTracker'da; burası onu sahneye ve AttackEvent'e bağlar.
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

        public bool IsAttacking => _tracker.IsSwinging;
        public long CurrentAttackId => IsAttacking ? _tracker.SwingId : -1;
        public AttackEvent LastEvent { get; private set; }

        /// <summary>Bu karedeki ham uç hızı (rad/s). Debug için.</summary>
        public float CurrentTipSpeed { get; private set; }

        /// <summary>Bu karedeki uç hızı, dünya koordinatlarında (rad/s sayılır).</summary>
        public Vector3 CurrentTipVelocity { get; private set; }

        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        /// <summary>Detector'ın saati, ms. SwordContact aynı saati kullanır.</summary>
        public static long NowMs => Clock.ElapsedMilliseconds;

        /// <summary>Sürmekte olan saldırının başladığı an (NowMs cinsinden). Saldırı yoksa -1.</summary>
        public long CurrentAttackStartedAtMs => IsAttacking ? _tracker.StartedAtMs : -1;

        private AttackDetectorConfig _cfg;
        private readonly SwingTracker _tracker = new SwingTracker();

        // Saldırı bittikten sonra kısa süre temas kabul etmek için.
        private long _lastEndedAttackId = -1;
        private long _lastEndedAtMs;

        private void Awake()
        {
            _cfg = config != null ? config : ScriptableObject.CreateInstance<AttackDetectorConfig>();
            _tracker.Emitted += Emit;
            SceneRef.Require(this, sword, nameof(sword));
        }

        private void OnDisable()
        {
            _tracker.Cancel(NowMs);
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

            // Telefon koptu: yarım kalan saldırıyı iptal et.
            if (!sword.HasLiveData)
            {
                CurrentTipSpeed = 0f;
                CurrentTipVelocity = Vector3.zero;
                _tracker.Cancel(NowMs);
                return;
            }

            // Eşikler her kare okunur ki Play sırasında config'ten ayarlanabilsin.
            _tracker.Settings = new SwingSettings
            {
                startSpeed = _cfg.startSpeed,
                endSpeed = _cfg.endSpeed,
                minDurationMs = _cfg.minDurationMs,
                cooldownMs = _cfg.cooldownMs,
                activeIntervalMs = _cfg.activeIntervalMs,
                maxDurationMs = _cfg.maxDurationMs,
            };

            // ω × d : bıçak ucunun hızı (bıçak 1 birim sayılır).
            var tip = Vector3.Cross(sword.AngularVelocity, sword.BladeDirection);
            // Kol bilek dönmeden savruluyorsa elin hızı daha büyüktür. Toplanmaz: ivmeden gelen hız gürültülü,
            // bilek savurmasını yavaşlatmasın.
            var slide = sword.HandSlideVelocity * _cfg.handSpeedWeight;
            if (slide.sqrMagnitude > tip.sqrMagnitude) tip = slide;
            CurrentTipVelocity = tip;
            CurrentTipSpeed = tip.magnitude;
            var view = View;
            _tracker.Step(NowMs, tip, sword.BladeDirection, view != null ? view.rotation : Quaternion.identity);
        }

        /// <summary>
        /// Temas olursa hangi saldırıya sayılacak? Sürmekte olan saldırı, ya da az önce (contactGraceMs)
        /// biten saldırı. Saldırı yoksa false: kılıç düşmana öylece dayanıyorsa temas sayılmaz.
        /// </summary>
        public bool TryGetAttackForContact(out long attackId)
        {
            if (IsAttacking)
            {
                attackId = _tracker.SwingId;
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

        private void Emit(SwingPhase swingPhase)
        {
            var phase = ToAttackPhase(swingPhase);
            var swing = _tracker.SwingAngle;
            var incoming = SwingTracker.NormalizeAngle(swing + 180f);
            var speed01 = _cfg.fullSpeed > 0f ? Mathf.Clamp01(_tracker.PeakSpeed / _cfg.fullSpeed) : 1f;

            var e = new AttackEvent(
                _tracker.SwingId,
                phase,
                swing,
                incoming,
                speed01,
                _tracker.Confidence,
                sword.LastSourceTimestampMs,
                sword.LastReceivedTimestampMs,
                sword.LastSequence);

            LastEvent = e;
            if (phase == AttackPhase.Ended)
            {
                _lastEndedAttackId = _tracker.SwingId;
                _lastEndedAtMs = NowMs;
            }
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

        private static AttackPhase ToAttackPhase(SwingPhase phase)
        {
            switch (phase)
            {
                case SwingPhase.Started: return AttackPhase.Started;
                case SwingPhase.Active: return AttackPhase.Active;
                case SwingPhase.Ended: return AttackPhase.Ended;
                default: return AttackPhase.Cancelled;
            }
        }
    }
}
