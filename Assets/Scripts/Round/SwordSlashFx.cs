using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    public sealed class SwordSlashFx : MonoBehaviour
    {
        public RoundManager round;

        private readonly List<Material> _createdMaterials = new List<Material>();
        private SwordController _sword;
        private AttackDetector _detector;
        private Transform _swordModel;
        private Vector3 _modelRestPos;
        private Quaternion _modelRestRot = Quaternion.identity;
        private Vector3 _recoilOffset;
        private Vector3 _recoilEuler;
        private Vector3 _stunOffset;
        private TrailRenderer _trail;
        private Material _trailMaterial;
        private SwordSwingAnimator _swing;
        private Gradient _normalGradient;
        private Gradient _powerGradient;
        private float _peakSpeed;
        private bool _powerTrail;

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
            _swing = FindAnyObjectByType<SwordSwingAnimator>();

            if (_sword != null)
            {
                _swordModel = _sword.transform.Find("SwordModel");
                if (_swordModel != null)
                {
                    _modelRestPos = _swordModel.localPosition;
                    _modelRestRot = _swordModel.localRotation;
                    ApplyMetallicFinish(_swordModel);
                }
                CreateSlashTrail();
            }

            if (round != null)
            {
                round.ResultApplied += OnResult;
                round.ParryResolved += OnParryResolved;
            }
        }

        private void OnDestroy()
        {
            if (round != null)
            {
                round.ResultApplied -= OnResult;
                round.ParryResolved -= OnParryResolved;
            }
            if (_trailMaterial != null) Destroy(_trailMaterial);
            for (var i = 0; i < _createdMaterials.Count; i++)
                if (_createdMaterials[i] != null) Destroy(_createdMaterials[i]);
        }

        private void Update()
        {
            var stunned = round != null && round.IsPlayerStunned;
            if (_trail != null && _detector != null)
                UpdateTrail(stunned);

            if (_swordModel == null) return;

            var dt = Time.deltaTime;
            var targetStun = stunned
                ? new Vector3(Mathf.Sin(Time.time * 34f) * 0.025f, -0.14f, -0.10f)
                : Vector3.zero;
            _stunOffset = Vector3.Lerp(_stunOffset, targetStun, 1f - Mathf.Exp(-(stunned ? 18f : 12f) * dt));
            if (!stunned && _stunOffset.sqrMagnitude < 0.000004f) _stunOffset = Vector3.zero;

            if (_recoilOffset.sqrMagnitude > 0.000001f)
            {
                _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, 1f - Mathf.Exp(-18f * dt));
                if (_recoilOffset.sqrMagnitude < 0.000004f) _recoilOffset = Vector3.zero;
            }

            if (_recoilEuler.sqrMagnitude > 0.001f)
            {
                _recoilEuler = Vector3.Lerp(_recoilEuler, Vector3.zero, 1f - Mathf.Exp(-16f * dt));
                if (_recoilEuler.sqrMagnitude < 0.004f) _recoilEuler = Vector3.zero;
            }

            // Canlı takipte kılıç kendi kendine oynamasın, elden kopuk duruyor.
            var idleBob = stunned || (_sword != null && _sword.HasLiveData)
                ? Vector3.zero
                : new Vector3(0f, Mathf.Sin(Time.time * 1.8f) * 0.006f, 0f);
            _swordModel.localPosition = _modelRestPos + idleBob + _recoilOffset + _stunOffset;

            var stunRoll = stunned ? Quaternion.Euler(14f, 0f, -18f) : Quaternion.identity;
            _swordModel.localRotation = _modelRestRot * stunRoll * Quaternion.Euler(_recoilEuler);
        }

        /// <summary>İz savurmanın hızını gösterir: "Güçlü Kesik" hızına çıkınca kalınlaşır ve beyazlaşır.</summary>
        private void UpdateTrail(bool stunned)
        {
            var swingMode = _swing != null && _swing.IsModeActive;
            var cutting = swingMode
                ? _swing.IsCutting
                : _detector.IsAttacking && _detector.CurrentTipSpeed >= 5.0f;

            if (_detector.IsAttacking) _peakSpeed = Mathf.Max(_peakSpeed, _detector.CurrentTipSpeed);
            else if (!cutting) _peakSpeed = 0f;

            _trail.emitting = !stunned && cutting;
            var power = _peakSpeed >= SwingJudge.PowerSpeed;
            // İz sönene kadar rengi değiştirme, yoksa havadaki iz bir anda renk atlar.
            if (power == _powerTrail || (!cutting && _trail.positionCount > 0)) return;
            _powerTrail = power;
            _trail.colorGradient = power ? _powerGradient : _normalGradient;
            _trail.widthMultiplier = power ? 1.7f : 1f;
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            // Savurma modunda sekmeyi animasyonun kendisi oynatır.
            if (_swing != null && _swing.IsModeActive) return;
            if (result.Outcome == CombatOutcome.Blocked && _swordModel != null)
            {
                _recoilOffset = new Vector3(0f, -0.025f, -0.09f);
                _recoilEuler = new Vector3(-14f, 8f, -18f);
            }
        }

        private void OnParryResolved(bool success, int points, bool defeated)
        {
            if (success && _swordModel != null)
            {
                _recoilOffset = new Vector3(0f, 0.045f, -0.15f);
                _recoilEuler = new Vector3(-22f, -12f, 24f);
            }
        }

        private void ApplyMetallicFinish(Transform swordRoot)
        {
            var renderers = swordRoot.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var mat = renderers[i].material;
                if (mat == null) continue;
                _createdMaterials.Add(mat);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.72f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.62f);
            }
        }

        private void CreateSlashTrail()
        {
            var existing = _sword.transform.Find("SlashTip");
            var tipGo = existing != null ? existing.gameObject : new GameObject("SlashTip");
            tipGo.transform.SetParent(_sword.transform, false);
            tipGo.transform.localPosition = new Vector3(0f, 0f, 0.92f);

            _trail = tipGo.GetComponent<TrailRenderer>();
            if (_trail == null) _trail = tipGo.AddComponent<TrailRenderer>();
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
            _normalGradient = grad;
            _trail.colorGradient = grad;

            _powerGradient = new Gradient();
            _powerGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.86f, 0.45f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.32f, 0.10f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.7f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
        }
    }
}
