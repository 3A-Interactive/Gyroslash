using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Düşmanın görseli: Atakan'ın FSM'inin durumunu ekranda gösterir. Karar VERMEZ, sadece okur.
    ///
    /// Warrior modelinde animasyon yok. O yüzden kolları kodla poz veriyoruz ("prosedürel poz"):
    /// her karede kemikleri dinlenme pozuna döndürür, sonra omuz → dirsek → el hedef noktalara bakacak şekilde çeviririz.
    ///   - Observing / Recovering : kalkan aşağıda, gövdenin önünde
    ///   - Reacting / Guarding    : kalkan kalkar; GuardLeft / GuardRight / GuardUp'a göre sola, sağa ya da yukarı
    ///   - Dodging                : geri ve yana kayar
    ///   - Hit sonucu             : gövde kısa bir an geriye ve darbenin gittiği yöne sarsılır, hızlı darbede daha çok
    ///   - Blocked sonucu         : kalkan darbenin gittiği yöne itilir
    /// Mixamo vb. gerçek animasyon gelince bu script Animator'a devredilir; FSM tarafı değişmez.
    ///
    /// Yönler düşmanın KENDİ gövdesine göre (Atakan'ın DefenseMapping'i öyle): düşmanın solu, oyuncunun ekranında sağdır.
    /// Model yerelinde: +Z ileri (oyuncuya), -X düşmanın solu.
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class EnemyVisual : MonoBehaviour
    {
        public EnemyDefenseLink defense;
        public Animator animator;

        [Tooltip("Kalkan objesi. Her karede sol elin önüne, yüzü oyuncuya dönük konur.")]
        public Transform shield;

        [Tooltip("Kalkanın ele göre ofseti (düşman yerelinde, metre).")]
        public Vector3 shieldOffset = new Vector3(0f, -0.02f, 0.21f);

        [Header("Hız")]
        public float raiseSpeed = 30f;
        public float lowerSpeed = 8f;

        private Transform _lUpper, _lLower, _lHand, _rUpper, _rLower, _rHand, _spine;
        private Quaternion[] _rest;
        private Transform[] _bones;

        private float _guard;          // 0 = aşağıda, 1 = kalkık
        private Vector3 _guardHand;    // kalkanın gideceği nokta (yerel)
        private float _dodge;
        private Vector3 _dodgeDir;
        private float _flinchUntil;
        private float _blockUntil;
        private Vector3 _impactPush;   // darbenin gittiği yön, dünya (oyuncunun sağı = düşmanın solu)
        private float _impactPower;
        private Vector3 _rootStart;

        private void Start()
        {
            if (!Gyroslash.Combat.SceneRef.Require(this, defense, nameof(defense))) return;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning("[EnemyVisual] Humanoid Animator bulunamadı, poz verilmeyecek.");
                enabled = false;
                return;
            }

            _lUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _lLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _rUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            _spine = animator.GetBoneTransform(HumanBodyBones.Spine);

            // Kemikleri biz süreceğiz; controller'sız Animator yine de pozu ezebilir.
            animator.enabled = false;

            _bones = new[] { _lUpper, _lLower, _lHand, _rUpper, _rLower, _rHand, _spine };
            _rest = new Quaternion[_bones.Length];
            for (var i = 0; i < _bones.Length; i++)
                _rest[i] = _bones[i].localRotation;

            _rootStart = animator.transform.localPosition;
            _guardHand = new Vector3(-0.15f, 0.05f, 0.35f);

            if (defense != null)
                defense.CombatResolved += OnResult;
        }

        private void OnDestroy()
        {
            if (defense != null) defense.CombatResolved -= OnResult;
        }

        private void OnResult(CombatResult r)
        {
            var attack = defense.detector != null ? defense.detector.LastEvent : null;
            var radians = attack != null ? attack.SwingAngle * Mathf.Deg2Rad : 0f;
            _impactPower = attack != null ? attack.Speed : 0f;
            _impactPush = attack != null
                ? -transform.right * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians)
                : Vector3.zero;

            if (r.Outcome == CombatOutcome.Hit)
                _flinchUntil = Time.time + 0.25f;
            else if (r.Outcome == CombatOutcome.Blocked)
                _blockUntil = Time.time + 0.2f;
        }

        private void LateUpdate()
        {
            var fsm = defense != null ? defense.Fsm : null;
            var state = fsm != null ? fsm.CurrentState : DefenseState.Observing;
            var action = fsm != null && fsm.ActiveCommand != null ? fsm.ActiveCommand.Action : DefenseAction.GuardUp;
            var dt = Time.deltaTime;

            // --- Hedefler ---
            var guarding = action != DefenseAction.Dodge &&
                           (state == DefenseState.Reacting || state == DefenseState.Guarding);
            _guard = Mathf.MoveTowards(_guard, guarding ? 1f : 0f, (guarding ? raiseSpeed : lowerSpeed) * dt);
            if (guarding)
                _guardHand = GuardPoint(action);

            var dodging = state == DefenseState.Dodging;
            if (dodging && _dodge < 0.01f)
                _dodgeDir = new Vector3(Random.value < 0.5f ? -0.35f : 0.35f, 0f, -0.35f);
            _dodge = Mathf.MoveTowards(_dodge, dodging ? 1f : 0f, (dodging ? 12f : 9f) * dt); // hızlı dön: kaçınma bitince vurulabilir, gövde de orada olsun

            // --- Uygula ---
            for (var i = 0; i < _bones.Length; i++)
                _bones[i].localRotation = _rest[i];

            animator.transform.localPosition = _rootStart + _dodgeDir * Smooth(_dodge);

            if (Time.time < _flinchUntil)
            {
                var k = (_flinchUntil - Time.time) / 0.25f;
                var lean = Vector3.ProjectOnPlane(_impactPush, Vector3.up) * 1.2f - transform.forward;
                var degrees = Mathf.Lerp(14f, 28f, _impactPower);
                _spine.rotation = Quaternion.AngleAxis(degrees * k, Vector3.Cross(Vector3.up, lean)) * _spine.rotation;
            }

            var g = Smooth(_guard);
            // Sol kol (kalkan): aşağıdan gövde önüne / kalkık pozisyona.
            var lowShield = new Vector3(-0.22f, -0.45f, 0.28f);
            var lHand = Vector3.Lerp(lowShield, _guardHand, g);
            PoseArm(_lUpper, _lLower, _lHand, lHand, -1f);

            // Sağ kol: baltayı aşağıda, hafif önde tutar.
            PoseArm(_rUpper, _rLower, _rHand, new Vector3(0.3f, -0.5f, 0.2f), 1f);

            if (shield != null)
            {
                // Patron büyütülüyor; mesafe de büyümezse parmakları kalkanı deler.
                shield.position = _lHand.position + transform.rotation * shieldOffset * animator.transform.localScale.z;
                var tiltEuler = Vector3.zero;
                if (g > 0.01f && guarding)
                {
                    switch (action)
                    {
                        case DefenseAction.GuardLeft:
                            tiltEuler = new Vector3(0f, 18f * g, 0f);
                            break;
                        case DefenseAction.GuardRight:
                            tiltEuler = new Vector3(0f, -18f * g, 0f);
                            break;
                        case DefenseAction.GuardUp:
                            tiltEuler = new Vector3(-26f * g, 0f, 0f);
                            break;
                    }
                }
                shield.rotation = transform.rotation * Quaternion.Euler(tiltEuler);

                if (Time.time < _blockUntil)
                {
                    var k = (_blockUntil - Time.time) / 0.2f;
                    shield.position += (_impactPush * 0.10f - transform.forward * 0.08f) * (k * Mathf.Lerp(0.6f, 1f, _impactPower));
                }
            }
        }

        /// <summary>Kalkanın gideceği yer, göğse göre (düşman yerelinde).</summary>
        private static Vector3 GuardPoint(DefenseAction action)
        {
            switch (action)
            {
                case DefenseAction.GuardLeft: return new Vector3(-0.35f, 0.0f, 0.35f);  // düşmanın solu = ekranda sağ
                case DefenseAction.GuardRight: return new Vector3(0.2f, 0.0f, 0.38f);   // kalkanı gövdenin önünden sağa taşır
                default: return new Vector3(-0.08f, 0.35f, 0.35f);                    // GuardUp: başın önü
            }
        }

        /// <summary>
        /// İki kemikli basit kol pozu: üst kolu dirsek noktasına, ön kolu el noktasına çevirir.
        /// handLocal omuz hizasındaki göğüs noktasına göre, düşman yerelinde. side: -1 sol, +1 sağ.
        /// </summary>
        private void PoseArm(Transform upper, Transform lower, Transform hand, Vector3 handLocal, float side)
        {
            var chest = (_lUpper.position + _rUpper.position) * 0.5f;
            var handWorld = chest + transform.rotation * handLocal;

            var upperLen = Vector3.Distance(upper.position, lower.position);
            var lowerLen = Vector3.Distance(lower.position, hand.position);
            var shoulder = upper.position;
            var toHand = handWorld - shoulder;
            var dist = Mathf.Clamp(toHand.magnitude, 0.05f, upperLen + lowerLen - 0.001f);
            var dir = toHand.normalized;

            // Dirseği dışarı ve aşağı doğru kır (kosinüs teoremi).
            var a = (upperLen * upperLen - lowerLen * lowerLen + dist * dist) / (2f * dist);
            var h = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - a * a));
            var bendHint = transform.rotation * new Vector3(side * 0.7f, -1f, -0.3f);
            var bend = Vector3.ProjectOnPlane(bendHint, dir).normalized;
            var elbow = shoulder + dir * a + bend * h;

            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + dir * dist - lower.position) * lower.rotation;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
