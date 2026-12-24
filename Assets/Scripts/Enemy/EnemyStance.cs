using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Düşmanın sadece duruşu: parmakları baltanın ve kalkanın sapına kapatır, bacakları dövüş duruşuna açar.
    /// Bir kez uygulanır. Kolları ve gövdeyi her karede EnemyVisual sürer, burada dokunulan kemiklere o karışmaz.
    /// </summary>
    [DefaultExecutionOrder(290)] // EnemyVisual (300) kök konumunu kaydetmeden önce
    public class EnemyStance : MonoBehaviour
    {
        private static readonly string[] Fingers = { "Index", "Middle", "Ring", "Pinky" };

        private void Start()
        {
            var visual = GetComponent<EnemyVisual>();
            var animator = visual != null && visual.animator != null ? visual.animator : GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            animator.enabled = false;

            CurlHand(animator.GetBoneTransform(HumanBodyBones.LeftHand));
            CurlHand(animator.GetBoneTransform(HumanBodyBones.RightHand));
            SetLegs(animator);
        }

        private static void CurlHand(Transform hand)
        {
            if (hand == null) return;
            foreach (var bone in hand.GetComponentsInChildren<Transform>(true))
            {
                foreach (var finger in Fingers)
                    if (bone.name.StartsWith(finger, System.StringComparison.OrdinalIgnoreCase))
                        bone.localRotation *= Quaternion.Euler(62f, 0f, 0f); // +X: parmak ucundan avuca doğru
                if (bone.name.StartsWith("Thumb", System.StringComparison.OrdinalIgnoreCase))
                    bone.localRotation *= Quaternion.Euler(22f, 0f, 0f);
            }
        }

        private void SetLegs(Animator animator)
        {
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || lFoot == null || rFoot == null) return;

            var ground = Mathf.Min(lFoot.position.y, rFoot.position.y);
            // Kalkan tarafı (sol) önde, dizler hafif kırık.
            PoseLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, lFoot, 24f, 16f, -7f);
            PoseLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, rFoot, -6f, 20f, 9f);
            hips.position += Vector3.up * (ground - Mathf.Min(lFoot.position.y, rFoot.position.y));
        }

        /// <summary>swing: uyluk öne (+), knee: dizden geriye kırılma, spread: yana açılma. Derece, düşman yerelinde.</summary>
        private void PoseLeg(Animator animator, HumanBodyBones upper, HumanBodyBones lower, Transform foot, float swing, float knee, float spread)
        {
            var thigh = animator.GetBoneTransform(upper);
            var shin = animator.GetBoneTransform(lower);
            if (thigh == null || shin == null) return;
            var footRot = foot.rotation;
            thigh.rotation = Quaternion.AngleAxis(-swing, transform.right) * Quaternion.AngleAxis(spread, transform.forward) * thigh.rotation;
            shin.rotation = Quaternion.AngleAxis(knee, transform.right) * shin.rotation;
            foot.rotation = Quaternion.AngleAxis(-spread * 1.5f, Vector3.up) * footRot; // taban yere paralel, ucu hafif dışa
        }
    }
}
