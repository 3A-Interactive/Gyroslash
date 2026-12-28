using Gyroslash.Enemy;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Düşman yürürken ya da oyuncuya dönerken adım atsın, yerde kaymasın. Yalnızca bacaklar: kolları ve gövdeyi
    /// EnemyVisual ile EnemyCombatTelegraph sürer. Duruş pozunu (EnemyStance) temel alır, durunca ona döner.
    /// </summary>
    [DefaultExecutionOrder(330)]
    public sealed class EnemySteps : MonoBehaviour
    {
        private const float StrideMeters = 0.75f;       // iki adım
        private const float FullSpeed = 1.4f;
        private const float ThighDegrees = 20f;
        private const float KneeDegrees = 34f;
        private const float TurnSpeedShare = 0.004f;    // derece/sn → m/s karşılığı

        private struct Leg
        {
            public Transform thigh, shin, foot;
            public Quaternion thighRest, shinRest, footRest;
        }

        private Transform _root;
        private Leg _left, _right;
        private bool _ready;
        private Vector3 _lastPosition;
        private float _lastYaw;
        private float _phase;
        private float _blend;

        public static EnemySteps Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<EnemySteps>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<EnemySteps>() : null;
        }

        private void LateUpdate()
        {
            if (!_ready && !Prepare()) return;
            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            var moved = Quaternion.Inverse(_root.rotation) * (_root.position - _lastPosition);
            var turned = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, _root.eulerAngles.y));
            _lastPosition = _root.position;
            _lastYaw = _root.eulerAngles.y;

            // Raunt başında yerine ışınlanınca adım sayma.
            var distance = moved.magnitude > 0.5f ? 0f : new Vector2(moved.x, moved.z).magnitude;
            var travel = distance + Mathf.Min(turned, 20f) * TurnSpeedShare;
            _blend = Mathf.MoveTowards(_blend, Mathf.Clamp01(travel / dt / FullSpeed), 6f * dt);
            if (_blend <= 0.001f)
            {
                Restore(_left);
                Restore(_right);
                return;
            }

            _phase = Mathf.Repeat(_phase + travel / StrideMeters, 1f);
            Pose(_left, _phase, moved.z < -0.0001f ? -1f : 1f);
            Pose(_right, Mathf.Repeat(_phase + 0.5f, 1f), moved.z < -0.0001f ? -1f : 1f);
        }

        private void Pose(Leg leg, float phase, float direction)
        {
            Restore(leg);
            var footRotation = leg.foot.rotation;
            var radians = phase * Mathf.PI * 2f;
            var swing = Mathf.Sin(radians) * ThighDegrees * direction * _blend;
            // Ayak öne giderken havada: diz o yarıda kırılır.
            var knee = Mathf.Max(0f, Mathf.Cos(radians)) * KneeDegrees * _blend;
            leg.thigh.rotation = Quaternion.AngleAxis(-swing - knee * 0.4f, _root.right) * leg.thigh.rotation;
            leg.shin.rotation = Quaternion.AngleAxis(knee, _root.right) * leg.shin.rotation;
            leg.foot.rotation = footRotation;
        }

        private static void Restore(Leg leg)
        {
            leg.thigh.localRotation = leg.thighRest;
            leg.shin.localRotation = leg.shinRest;
            leg.foot.localRotation = leg.footRest;
        }

        private bool Prepare()
        {
            var visual = FindAnyObjectByType<EnemyVisual>();
            if (visual == null || visual.animator == null || !visual.animator.isHuman)
            {
                enabled = false;
                return false;
            }
            _root = visual.transform;
            _left = Bones(visual.animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            _right = Bones(visual.animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            if (_left.foot == null || _right.foot == null || _left.shin == null || _right.shin == null)
            {
                enabled = false;
                return false;
            }
            _lastPosition = _root.position;
            _lastYaw = _root.eulerAngles.y;
            return _ready = true;
        }

        private static Leg Bones(Animator animator, HumanBodyBones thigh, HumanBodyBones shin, HumanBodyBones foot)
        {
            var leg = new Leg
            {
                thigh = animator.GetBoneTransform(thigh),
                shin = animator.GetBoneTransform(shin),
                foot = animator.GetBoneTransform(foot)
            };
            if (leg.thigh != null) leg.thighRest = leg.thigh.localRotation;
            if (leg.shin != null) leg.shinRest = leg.shin.localRotation;
            if (leg.foot != null) leg.footRest = leg.foot.localRotation;
            return leg;
        }
    }
}
