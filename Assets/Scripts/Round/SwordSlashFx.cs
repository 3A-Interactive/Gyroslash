using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    public sealed class SwordSlashFx : MonoBehaviour
    {
        public RoundManager round;

        private SwordController _sword;
        private AttackDetector _detector;
        private Transform _swordModel;
        private Vector3 _modelRestPos;
        private Vector3 _recoilOffset;
        private TrailRenderer _trail;
        private Material _trailMaterial;

        public static SwordSlashFx Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<SwordSlashFx>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<SwordSlashFx>() : null;
        }

        private void Start()
        {
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _sword = FindAnyObjectByType<SwordController>();
            _detector = FindAnyObjectByType<AttackDetector>();

            if (_sword != null)
            {
                _swordModel = _sword.transform.Find("SwordModel");
                if (_swordModel != null) _modelRestPos = _swordModel.localPosition;
                CreateSlashTrail();
            }

            if (round != null) round.ResultApplied += OnResult;
        }

        private void OnDestroy()
        {
            if (round != null) round.ResultApplied -= OnResult;
            if (_trailMaterial != null) Destroy(_trailMaterial);
        }

        private void Update()
        {
            if (_trail != null && _detector != null)
                _trail.emitting = _detector.IsAttacking && _detector.CurrentTipSpeed >= 5.0f;

            if (_swordModel != null && _recoilOffset.sqrMagnitude > 0.000001f)
            {
                _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, 1f - Mathf.Exp(-18f * Time.deltaTime));
                if (_recoilOffset.sqrMagnitude < 0.000004f) _recoilOffset = Vector3.zero;
                _swordModel.localPosition = _modelRestPos + _recoilOffset;
            }
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            if (result.Outcome == CombatOutcome.Blocked && _swordModel != null)
                _recoilOffset = new Vector3(0f, -0.025f, -0.09f);
        }

        private void CreateSlashTrail()
        {
            var existing = _sword.transform.Find("SlashTip");
            var tipGo = existing != null ? existing.gameObject : new GameObject("SlashTip");
            tipGo.transform.SetParent(_sword.transform, false);
            tipGo.transform.localPosition = new Vector3(0f, 0f, 0.92f);

            _trail = tipGo.GetComponent<TrailRenderer>() ?? tipGo.AddComponent<TrailRenderer>();
            _trail.time = 0.16f;
            _trail.minVertexDistance = 0.04f;
            _trail.startWidth = 0.11f;
            _trail.endWidth = 0.0f;
            _trail.emitting = false;

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                _trailMaterial = new Material(shader);
                _trail.sharedMaterial = _trailMaterial;
            }

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.82f), 0f),
                    new GradientColorKey(new Color(0.95f, 0.72f, 0.28f), 0.5f),
                    new GradientColorKey(new Color(0.85f, 0.35f, 0.12f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.45f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            _trail.colorGradient = grad;
        }
    }
}
