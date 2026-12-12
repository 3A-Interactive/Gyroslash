using System;
using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Timing;
using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Benim çıktılarımı Atakan'ın paketine bağlayan kablo. Hesap yapmaz, sadece iletir:
    ///   AttackDetector.AttackEmitted → coordinator.OnAttackEvent
    ///   SwordContact.Contacted       → coordinator.OnContact → CombatResolved (Hit / Blocked / Missed)
    ///   her kare                     → coordinator.Tick
    ///
    /// Savunma kararı ve sonuç hesabı tamamen Atakan'ın paketinde. Raunt (StartRound/EndRound) ve
    /// hasar Latif'in: Latif'in RoundManager'ı gelene kadar autoStartRound ile raunt Play'de açılır.
    /// Latif sonuçları CombatResolved'dan dinler, düşman görseli için Fsm'i okur.
    /// </summary>
    public class EnemyDefenseLink : MonoBehaviour
    {
        public AttackDetector detector;
        public SwordContact contact;

        [Tooltip("Latif'in raunt yöneticisi gelene kadar: Play'e basınca raunt kendiliğinden başlasın.")]
        public bool autoStartRound = true;

        [Header("Atakan'ın paketinin ayarları (örnek değerler, demoda ayarlanır)")]
        [Tooltip("Kalkanı kaldırma süresi. Düşman saldırı başladıktan reactionDelayMs + bu kadar ms sonra bloklamaya başlar.")]
        public int guardRaiseDurationMs = 40;
        public int dodgeDurationMs = 400;
        public int recoveryDurationMs = 200;
        public int respawnDurationMs = 2000;
        [Range(0f, 1f)] public float minConfidence = 0.5f;
        [Tooltip("Düşmanın tepki süresi. Blok, saldırı başladıktan reactionDelayMs + guardRaiseDurationMs sonra açılır. " +
                 "Savuruş düşmana ~20-150 ms'de varıyor; toplam bundan büyükse düşman HİÇ bloklayamaz (eski 250+80'in derdi). " +
                 "20+40 = 60 ms: kısa/hızlı savuruş geçer (HIT), uzaktan gelen bloklanır (BLOCKED).")]
        public int reactionDelayMs = 20;
        public int activeDurationMs = 300;

        /// <summary>Temasın sonucu. Latif hasar/skoru buradan alır.</summary>
        public event Action<CombatResult> CombatResolved;

        public DefenseCoordinator Coordinator { get; private set; }
        public EnemyDefenseFsm Fsm { get; private set; }
        public CombatResult LastResult { get; private set; }
        public AttackEventResult LastAttackEventResult { get; private set; }

        private sealed class UnityClock : IClock
        {
            public long NowMs => (long)(Time.timeAsDouble * 1000.0);
        }

        private void Awake()
        {
            if (detector == null) detector = FindAnyObjectByType<AttackDetector>();
            if (contact == null) contact = FindAnyObjectByType<SwordContact>();

            Fsm = new EnemyDefenseFsm(
                new DefenseTimingConfig(guardRaiseDurationMs, dodgeDurationMs, recoveryDurationMs, respawnDurationMs),
                new UnityClock());
            var decision = new DecisionConfig(minConfidence, reactionDelayMs, activeDurationMs);
            Coordinator = new DefenseCoordinator(
                Fsm, new DirectDefenseStrategy(DefenseMapping.MvpDefault, decision), decision);
        }

        private void OnEnable()
        {
            if (detector != null) detector.AttackEmitted += OnAttack;
            if (contact != null) contact.Contacted += OnContact;
        }

        private void OnDisable()
        {
            if (detector != null) detector.AttackEmitted -= OnAttack;
            if (contact != null) contact.Contacted -= OnContact;
        }

        private void Start()
        {
            if (autoStartRound)
                Coordinator.StartRound();
        }

        private void Update()
        {
            Coordinator.Tick();
        }

        private void OnAttack(AttackEvent e)
        {
            LastAttackEventResult = Coordinator.OnAttackEvent(e);
        }

        private void OnContact(long attackId, SwordTarget target)
        {
            var result = Coordinator.OnContact(attackId);
            if (result == null)
                return; // raunt dışı, KO ya da aynı saldırının ikinci teması

            LastResult = result;
            Debug.Log($"[EnemyDefenseLink] {result}");
            CombatResolved?.Invoke(result);
        }
    }
}
