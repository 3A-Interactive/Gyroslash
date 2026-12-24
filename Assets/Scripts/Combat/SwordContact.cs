using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Kılıç düşmana değince "temas" olayı üretir, saldırının attackId'siyle (plans YIGIT.md madde 7).
    ///
    /// Kurulum: bu script kılıç pivot'unda, yanında kinematik bir Rigidbody olur. Bıçağın collider'ı
    /// (child'da olabilir) isTrigger açık. Unity'de trigger olayı için iki taraftan birinde Rigidbody şart;
    /// kılıç fizikle değil bizim kodla döndüğü için isKinematic.
    ///
    /// Kurallar:
    ///   - Sadece SwordTarget taşıyan objeye değerse sayılır.
    ///   - Sadece saldırı sürerken (ya da az önce bittiyse) sayılır. Kılıcı düşmana dayayıp beklemek temas değil.
    ///   - Bir saldırı en fazla BİR temas üretir (çift hasar olmasın).
    ///   - Kılıç saldırı BAŞLAMADAN önce zaten düşmanın içindeyse (oyuncu kılıcı düşmana dayamış) o temas sayılmaz;
    ///     kılıç düşmandan çıkıp saldırı sırasında tekrar GİRMELİ. Yoksa her saldırı daha başladığı an temas sayılır,
    ///     düşman tepki veremeden HIT yer.
    /// </summary>
    public class SwordContact : MonoBehaviour
    {
        [Tooltip("Boşsa sahnede aranır.")]
        public AttackDetector detector;

        public bool logContacts = true;

        /// <summary>Kapalıyken bıçağın collider'ı temas üretmez; teması animasyon ReportContact ile bildirir (savurma modu).</summary>
        [System.NonSerialized] public bool physicsContacts = true;

        /// <summary>Kılıç bir hedefe değdi: (attackId, hedef).</summary>
        public event Action<long, SwordTarget> Contacted;

        public long LastContactAttackId { get; private set; } = -1;

        // Fizik adımı Update'ten önce koşar: giriş, saldırının algılandığı kareden birkaç ms önce görünebilir.
        private const long EnterToleranceMs = 30;

        // Her collider'a kılıcın en son ne zaman GİRDİĞİ (AttackDetector.NowMs).
        private readonly Dictionary<Collider, long> _enteredAtMs = new Dictionary<Collider, long>();

        private void Awake()
        {
            SceneRef.Require(this, detector, nameof(detector));
        }

        private void OnTriggerEnter(Collider other)
        {
            _enteredAtMs[other] = AttackDetector.NowMs;
            TryContact(other);
        }

        // Stay: fizik adımı kare ile aynı anda olmayabilir; giriş saldırıdan sonraysa birkaç ms geç de yakala.
        private void OnTriggerStay(Collider other) => TryContact(other);

        private void OnTriggerExit(Collider other) => _enteredAtMs.Remove(other);

        private void TryContact(Collider other)
        {
            if (detector == null || !physicsContacts)
                return;

            // Saldırı sürüyorsa: kılıç bu collider'a saldırı başladıktan SONRA girmiş olmalı.
            var startedAt = detector.CurrentAttackStartedAtMs;
            if (startedAt >= 0 && (!_enteredAtMs.TryGetValue(other, out var enteredAt) || enteredAt < startedAt - EnterToleranceMs))
                return;

            var target = other.GetComponentInParent<SwordTarget>();
            if (target == null)
                return;

            if (detector.TryGetAttackForContact(out var attackId))
                ReportContact(attackId, target);
        }

        /// <summary>Bu saldırı hedefe değdi. Saldırı başına sadece ilk çağrı sayılır.</summary>
        public void ReportContact(long attackId, SwordTarget target)
        {
            if (attackId == LastContactAttackId)
                return;

            LastContactAttackId = attackId;
            if (logContacts)
                Debug.Log($"[SwordContact] Temas: saldırı {attackId} → {target.name}");

            try
            {
                Contacted?.Invoke(attackId, target);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
