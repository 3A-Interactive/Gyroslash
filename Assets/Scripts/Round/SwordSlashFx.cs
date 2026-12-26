using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Motion;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Kılıcın görünüşü: savururken bıçağın taradığı alan parlak bir şerit bırakır, kombo uzayınca kılıç alev alır,
    /// sersemleyince elden düşecek gibi sarkar. Kılıcın nereye baktığına karışmaz.
    /// </summary>
    [DefaultExecutionOrder(120)] // SwordSwingAnimator (110) pozu yazdıktan sonra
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
        // Bıçak kılıç objesinin +Z'si boyunca uzanır.
        private const float BladeStart = 0.30f;
        private const float BladeTip = 0.94f;
        private const float TrailStart = 0.52f;     // şerit bıçağın dış yarısından çıkar, düşmanı örtmesin
        private const float TrailSeconds = 0.17f;

        private readonly BladeTrail _trail = new BladeTrail(TrailSeconds);
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<float> _fresh = new List<float>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<Color> _colors = new List<Color>();
        private Mesh _trailMesh;
        private MeshRenderer _trailRenderer;
        private Material _trailMaterial;
        private SwordSwingAnimator _swing;
        private float _peakSpeed;
        private float _powerGlow;

        private ParticleSystem _flame;
        private Light _flameLight;
        private float _flameLevel;
        private bool _burning;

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
                CreateBladeFlame();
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
            if (_trailMesh != null) Destroy(_trailMesh);
            for (var i = 0; i < _createdMaterials.Count; i++)
                if (_createdMaterials[i] != null) Destroy(_createdMaterials[i]);
        }

        private void Update()
        {
            var stunned = round != null && round.IsPlayerStunned;
            UpdateFlame(stunned);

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

        private void LateUpdate()
        {
            if (_trailMesh != null && _detector != null)
                UpdateTrail(round != null && round.IsPlayerStunned);
        }

        /// <summary>İz savurmanın hızını gösterir: "Güçlü Kesik" hızında beyazlaşır, kılıç yanıyorsa ateş rengine döner.</summary>
        private void UpdateTrail(bool stunned)
        {
            var swingMode = _swing != null && _swing.IsModeActive;
            var cutting = swingMode
                ? _swing.IsCutting
                : _detector.IsAttacking && _detector.CurrentTipSpeed >= 3.6f;

            if (_detector.IsAttacking) _peakSpeed = Mathf.Max(_peakSpeed, _detector.CurrentTipSpeed);
            else if (!cutting) _peakSpeed = 0f;
            _powerGlow = Mathf.MoveTowards(_powerGlow, _peakSpeed >= SwingJudge.PowerSpeed ? 1f : 0f, 9f * Time.deltaTime);

            // Oyun zamanı: vuruş duraklamasında iz havada asılı kalsın.
            var now = Time.time;
            if (Time.deltaTime > 0f)
            {
                var sword = _sword.transform;
                _trail.Step(now, cutting && !stunned,
                    sword.TransformPoint(0f, 0f, TrailStart), sword.TransformPoint(0f, 0f, BladeTip));
            }
            _trailRenderer.enabled = _trail.SampleCount > 1;
            if (!_trailRenderer.enabled) return;

            _trail.Build(now, _vertices, _fresh, _triangles);
            var edge = Color.Lerp(new Color(1f, 0.95f, 0.80f), new Color(1.5f, 1.4f, 1.2f), _powerGlow);
            var old = Color.Lerp(new Color(0.90f, 0.55f, 0.22f), new Color(1f, 0.50f, 0.16f), _powerGlow);
            edge = Color.Lerp(edge, new Color(1.9f, 1.05f, 0.35f), _flameLevel);
            old = Color.Lerp(old, new Color(1.3f, 0.22f, 0.05f), _flameLevel);
            var strength = Mathf.Lerp(0.45f, 0.75f, Mathf.Max(_powerGlow, _flameLevel));
            _colors.Clear();
            for (var i = 0; i < _vertices.Count; i++)
            {
                var f = _fresh[i];
                var color = Color.Lerp(old, edge, f * f);
                // Dip tarafı saydam, uç tarafı parlak.
                color.a = strength * f * (i % 2 == 0 ? 0.05f : 1f);
                _colors.Add(color);
            }
            _trailMesh.Clear();
            _trailMesh.SetVertices(_vertices);
            _trailMesh.SetColors(_colors);
            _trailMesh.SetTriangles(_triangles, 0);
        }

        /// <summary>4. komboda tutuşur, kombo uzadıkça büyür, kombo bozulunca söner.</summary>
        private void UpdateFlame(bool stunned)
        {
            if (_flame == null) return;
            var model = round != null ? round.Model : null;
            var running = model != null && model.State == RoundState.Running;
            var target = running && !stunned ? FightHeat.Flame(model.Combo) : 0f;
            if (target > 0f != _burning)
            {
                _burning = target > 0f;
                if (running) RoundAudio.PlayBladeFlame(_burning);
                if (_burning) _flame.Emit(30);
            }
            _flameLevel = Mathf.MoveTowards(_flameLevel, target, (target > _flameLevel ? 2.5f : 4f) * Time.deltaTime);

            var emission = _flame.emission;
            emission.rateOverTime = 150f * _flameLevel;
            var flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 23f) * Mathf.Cos(Time.time * 14.3f);
            _flameLight.intensity = 1.7f * _flameLevel * flicker;
            _flameLight.enabled = _flameLevel > 0.01f;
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
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return;
            var go = new GameObject("BladeTrail");   // köşeler dünya koordinatında, kılıcın altına konmaz
            _trailMesh = new Mesh { name = "BladeTrail" };
            _trailMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _trailMesh;
            _trailRenderer = go.AddComponent<MeshRenderer>();
            _trailRenderer.sharedMaterial = _trailMaterial = new Material(shader);
            _trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trailRenderer.receiveShadows = false;
            _trailRenderer.enabled = false;
        }

        private void CreateBladeFlame()
        {
            var material = Resources.Load<Material>("Arena/Flame");
            if (material == null) return;
            var go = new GameObject("BladeFlame");
            go.transform.SetParent(_sword.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, (BladeStart + BladeTip) * 0.5f);
            _flame = go.AddComponent<ParticleSystem>();
            _flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _flame.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            main.startColor = new Color(1.8f, 0.72f, 0.20f, 0.7f);
            main.gravityModifier = -0.22f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = _flame.emission;
            emission.rateOverTime = 0f;

            var shape = _flame.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.02f, 0.02f, BladeTip - BladeStart);

            var color = _flame.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.36f, 0.08f), 0.6f), new GradientColorKey(new Color(0.4f, 0.08f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var size = _flame.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var renderer = _flame.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _flame.Play();

            _flameLight = go.AddComponent<Light>();
            _flameLight.type = LightType.Point;
            _flameLight.color = new Color(1f, 0.52f, 0.18f);
            _flameLight.range = 3.5f;
            _flameLight.shadows = LightShadows.None;
            _flameLight.enabled = false;
        }
    }
}
