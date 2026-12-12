using System;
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
    ///   - Enter yanında Stay de dinlenir: kılıç düşmanın içindeyken saldırı başlarsa da yakalansın.
    /// </summary>
    public class SwordContact : MonoBehaviour
    {
        [Tooltip("Boşsa sahnede aranır.")]
        public AttackDetector detector;

        public bool logContacts = true;

        /// <summary>Kılıç bir hedefe değdi: (attackId, hedef).</summary>
        public event Action<long, SwordTarget> Contacted;

        public long LastContactAttackId { get; private set; } = -1;

        private void Awake()
        {
            if (detector == null)
                detector = FindAnyObjectByType<AttackDetector>();
        }

        private void OnTriggerEnter(Collider other) => TryContact(other);
        private void OnTriggerStay(Collider other) => TryContact(other);

        private void TryContact(Collider other)
        {
            if (detector == null)
                return;

            var target = other.GetComponentInParent<SwordTarget>();
            if (target == null)
                return;

            if (!detector.TryGetAttackForContact(out var attackId))
                return;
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
