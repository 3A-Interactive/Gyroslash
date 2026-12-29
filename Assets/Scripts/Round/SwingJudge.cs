using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    public enum SwingVerdict
    {
        Valid,
        Power,
        WeakOrCircular
    }

    [DefaultExecutionOrder(105)]
    public sealed class SwingJudge : MonoBehaviour
    {
        /// <summary>Bu uç hızı (rad/s) ve üstü "Güçlü Kesik" adayıdır.</summary>
        public const float PowerSpeed = 8.8f;

        // Kısa bir bilek hareketi yetsin; titreme ve çevirme yine zayıf sayılsın.
        private const float MinPeakSpeed = 3.6f;
        private const float MinArcDegrees = 11f;
        /// <summary>İki isabet arası en az bu kadar, saniye: açık düşman titretilen kılıçla erimesin.</summary>
        private const float MinHitGap = 0.32f;
        /// <summary>El bu kadar yol aldıysa bıçak dönmese de gerçek bir kesiktir, metre.</summary>
        private const float ArmCutMeters = 0.12f;

        private sealed class SwingSample
        {
            public Vector3 startHand;
            public Vector3 startDir;
            public Vector3 lastDir;
            public float pathArcDeg;
            public float peakSpeed;
            public Vector2 sumPlanar;
            public float sumSpeed;
            public float startedAt;
        }

        private readonly Dictionary<long, SwingSample> _samples = new Dictionary<long, SwingSample>();
        private readonly Queue<long> _order = new Queue<long>();

        private SwordController _sword;
        private AttackDetector _detector;
        private Vector2 _prevPlanar;
        private bool _hasPrevPlanar;
        private float _swirlAccumDeg;
        private float _idleTime;
        private float _lastValidHitAt = -10f;

        public static SwingJudge Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<SwingJudge>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<SwingJudge>() : null;
        }

        private void Start()
        {
            _sword = FindAnyObjectByType<SwordController>();
            _detector = FindAnyObjectByType<AttackDetector>();
            if (_detector != null) _detector.AttackEmitted += OnAttack;
        }

        private void OnDestroy()
        {
            if (_detector != null) _detector.AttackEmitted -= OnAttack;
        }

        private void Update()
        {
            if (_sword == null) _sword = FindAnyObjectByType<SwordController>();
            if (_sword == null || !_sword.HasLiveData)
            {
                _hasPrevPlanar = false;
                _swirlAccumDeg = 0f;
                return;
            }

            var view = ViewTransform();
            var tip = _detector != null ? _detector.CurrentTipVelocity : Vector3.Cross(_sword.AngularVelocity, _sword.BladeDirection);
            var planar = view != null
                ? new Vector2(Vector3.Dot(tip, view.right), Vector3.Dot(tip, view.up))
                : new Vector2(tip.x, tip.y);
            var speed = tip.magnitude;

            if (speed >= 2.2f)
            {
                _idleTime = 0f;
                if (_hasPrevPlanar && planar.sqrMagnitude > 0.04f && _prevPlanar.sqrMagnitude > 0.04f)
                {
                    var deltaAngle = Vector2.SignedAngle(_prevPlanar, planar);
                    if (Mathf.Abs(deltaAngle) > 115f)
                        _swirlAccumDeg *= 0.25f;
                    else
                        _swirlAccumDeg = Mathf.Clamp(_swirlAccumDeg + deltaAngle, -360f, 360f);
                }
                _prevPlanar = planar;
                _hasPrevPlanar = true;
                _swirlAccumDeg = Mathf.MoveTowards(_swirlAccumDeg, 0f, 95f * Time.unscaledDeltaTime);
            }
            else
            {
                _hasPrevPlanar = false;
                _idleTime += Time.unscaledDeltaTime;
                if (_idleTime >= 0.055f)
                    _swirlAccumDeg = 0f;
            }

            if (_detector != null && _detector.IsAttacking && _samples.TryGetValue(_detector.CurrentAttackId, out var sample))
            {
                var curDir = _sword.BladeDirection;
                sample.pathArcDeg += Vector3.Angle(sample.lastDir, curDir);
                sample.lastDir = curDir;
                sample.peakSpeed = Mathf.Max(sample.peakSpeed, speed);
                sample.sumPlanar += planar;
                sample.sumSpeed += speed;
            }
        }

        public void ResetHistory()
        {
            _samples.Clear();
            _order.Clear();
            _swirlAccumDeg = 0f;
            _hasPrevPlanar = false;
            _lastValidHitAt = -10f;
        }

        public SwingVerdict EvaluateHit(long attackId)
        {
            var now = Time.unscaledTime;
            if (now - _lastValidHitAt < MinHitGap)
                return SwingVerdict.WeakOrCircular;

            if (!_samples.TryGetValue(attackId, out var sample))
            {
                _lastValidHitAt = now;
                return SwingVerdict.Valid;
            }

            var curDir = _sword != null ? _sword.BladeDirection : sample.lastDir;
            var netArc = Mathf.Max(Vector3.Angle(sample.startDir, curDir), Vector3.Angle(sample.startDir, sample.lastDir));
            var totalArc = Mathf.Max(netArc, sample.pathArcDeg);
            var straightness = totalArc > 1f ? netArc / totalArc : 1f;
            var linearity = sample.sumSpeed > 0.01f ? sample.sumPlanar.magnitude / sample.sumSpeed : 1f;
            var elapsed = now - sample.startedAt;

            if (Mathf.Abs(_swirlAccumDeg) > 130f)
                return SwingVerdict.WeakOrCircular;
            if (sample.peakSpeed < MinPeakSpeed)
                return SwingVerdict.WeakOrCircular;
            var armCut = _sword != null && Vector3.Distance(_sword.PositionOffset, sample.startHand) >= ArmCutMeters;
            if (!armCut && elapsed >= 0.045f && netArc < MinArcDegrees)
                return SwingVerdict.WeakOrCircular;
            if ((!armCut && straightness < 0.58f) || linearity < 0.48f)
                return SwingVerdict.WeakOrCircular;

            _lastValidHitAt = now;

            if (sample.peakSpeed >= PowerSpeed && straightness >= 0.80f && (netArc >= 34f || (elapsed < 0.045f && sample.peakSpeed >= 10.2f)))
                return SwingVerdict.Power;

            return SwingVerdict.Valid;
        }

        private void OnAttack(AttackEvent e)
        {
            if (e.Phase != AttackPhase.Started) return;

            if (_sword == null) _sword = FindAnyObjectByType<SwordController>();
            var dir = _sword != null ? _sword.BladeDirection : Vector3.forward;
            var speed = _detector != null ? _detector.CurrentTipSpeed : 0f;

            _samples[e.AttackId] = new SwingSample
            {
                startHand = _sword != null ? _sword.PositionOffset : Vector3.zero,
                startDir = dir,
                lastDir = dir,
                pathArcDeg = 0f,
                peakSpeed = speed,
                sumPlanar = Vector2.zero,
                sumSpeed = speed,
                startedAt = Time.unscaledTime
            };
            _order.Enqueue(e.AttackId);
            while (_order.Count > 32)
                _samples.Remove(_order.Dequeue());
        }

        private Transform ViewTransform()
        {
            if (_detector != null && _detector.viewReference != null) return _detector.viewReference;
            if (_sword != null && _sword.reference != null) return _sword.reference;
            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}
