using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Motion;
using Gyroslash.Round;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Düşmanın saldırı, sersemleme ve düşme pozları. Karar vermez: EnemyCombatTelegraph.Act'i okur, EnemyVisual'ın
    /// pozunun üstüne yazar.
    /// </summary>
    [DefaultExecutionOrder(320)]
    public sealed class EnemyPose : MonoBehaviour
    {
        private const float StrikeDuration = 0.28f;
        /// <summary>Silah hazırlığın sonunda ulaşmış olsun diye savurma bu kadar önce başlar.</summary>
        private const float StrikeLead = StrikeDuration * 0.45f;
        private const float RaiseSeconds = 0.35f;
        private const float LungeDistance = 0.12f;
        private const float LastStandDaze = 0.6f;
        private static readonly Vector3 RestHand = new Vector3(0.3f, -0.5f, 0.2f);

        public EnemyVisual enemyVisual;

        private EnemyCombatTelegraph _telegraph;
        private EnemyDefenseLink _defense;
        private Transform _lUpper, _lHand, _rUpper, _rLower, _rHand, _spine;
        private Quaternion _restRotation;
        private bool _ready;
        private float _previewBlend;
        private float _fall;

        private ParticleSystem _glintFx;
        private ParticleSystem.MainModule _glintMain;
        private ParticleSystem.EmissionModule _glintEmission;
        private Texture2D _glintTex;
        private Material _glintMaterial;

        public static EnemyPose Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<EnemyPose>();
            return existing != null ? existing : host.AddComponent<EnemyPose>();
        }

        private void Start()
        {
            if (enemyVisual == null) enemyVisual = FindAnyObjectByType<EnemyVisual>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            _defense = FindAnyObjectByType<EnemyDefenseLink>();
            if (_telegraph == null || enemyVisual == null || enemyVisual.animator == null || !enemyVisual.animator.isHuman)
            {
                enabled = false;
                return;
            }

            var anim = enemyVisual.animator;
            _restRotation = anim.transform.localRotation;
            _lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            _spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            CreateGlintParticles();
            _telegraph.CutTaken += OnCutTaken;
            _ready = true;
        }

        private void OnDestroy()
        {
            if (_ready && _telegraph != null) _telegraph.CutTaken -= OnCutTaken;
            if (_glintFx != null) Destroy(_glintFx.gameObject);
            if (_glintTex != null) Destroy(_glintTex);
            if (_glintMaterial != null) Destroy(_glintMaterial);
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            var act = _telegraph.Act;
            var fallen = act == EnemyAct.Fallen;
            _fall = Mathf.MoveTowards(_fall, fallen ? 1f : 0f, (fallen ? 2.8f : 3.2f) * Time.deltaTime);

            UpdateGuardPreview(!fallen, Time.deltaTime);
            if (act != EnemyAct.Windup) StopGlint();
            switch (act)
            {
                case EnemyAct.Ready:
                    Breathe();
                    break;
                case EnemyAct.Windup:
                    PoseWindup();
                    break;
                case EnemyAct.Strike:
                    PoseStrike(StrikeLead + EnemyCombatTelegraph.ImpactGrace + _telegraph.ActSeconds);
                    break;
                case EnemyAct.Stagger:
                    PoseStagger(_telegraph.ActSeconds, _telegraph.ActDuration);
                    break;
                case EnemyAct.Finisher:
                    // Bitiriş sürdükçe ayakta sallanır.
                    PoseStagger(LastStandDaze + Mathf.PingPong(_telegraph.ActSeconds * 0.5f, 0.4f), 2f);
                    break;
            }
            PoseFall();
        }

        private void PoseWindup()
        {
            var toImpact = _telegraph.SecondsToImpact;
            if (toImpact <= StrikeLead)
            {
                PoseStrike(StrikeLead - toImpact);
                return;
            }
            var blend = Smooth(Mathf.Clamp01(_telegraph.ActSeconds / Mathf.Min(RaiseSeconds, _telegraph.ActDuration * 0.4f)));
            PoseRightArm(Vector3.Lerp(RestHand, WindupHand(), blend));
            TwistTorso(blend);
            UpdateGlint(_telegraph.AttackProgress);
        }

        /// <summary>Silah vuruş yönünden oyuncuya iner; gövde de bir adım üstüne gelir.</summary>
        private void PoseStrike(float time)
        {
            StopGlint();
            var progress = Mathf.Clamp01(time / StrikeDuration);
            var slashEnd = new Vector3(0.04f, 0.06f, 0.68f);
            var pose = progress < 0.45f
                ? Vector3.Lerp(WindupHand(), slashEnd, Smooth(progress / 0.45f))
                : Vector3.Lerp(slashEnd, RestHand, Smooth((progress - 0.45f) / 0.55f));
            var lunge = progress < 0.45f ? Smooth(progress / 0.45f) : 1f - Smooth((progress - 0.45f) / 0.55f);
            enemyVisual.animator.transform.localPosition += Vector3.forward * (LungeDistance * lunge);
            PoseRightArm(pose);
        }

        private void PoseStagger(float time, float duration)
        {
            var stagger = StaggerPose.Evaluate(time, duration);
            var root = enemyVisual.transform;
            enemyVisual.animator.transform.localPosition += new Vector3(0f, 0f, stagger.Forward);
            _spine.rotation = Quaternion.AngleAxis(stagger.Sway, root.forward) * Quaternion.AngleAxis(stagger.Lean, root.right) * _spine.rotation;
            _lUpper.rotation = Quaternion.AngleAxis(35f * stagger.Open, root.forward) * _lUpper.rotation;
            HoldShield();
            PoseRightArm(Vector3.Lerp(RestHand, new Vector3(0.62f, -0.10f, -0.18f), stagger.Open));
        }

        private void HoldShield()
        {
            if (enemyVisual.shield != null)
                enemyVisual.shield.position = _lHand.position + enemyVisual.transform.rotation * enemyVisual.shieldOffset;
        }

        /// <summary>Gövde vuruşun geldiği tarafa döner: yazıyı okumadan da anlaşılsın.</summary>
        private void TwistTorso(float blend)
        {
            var side = -Mathf.Cos(_telegraph.StrikeSide * Mathf.Deg2Rad);
            var lean = _telegraph.IsHeavy ? -14f : -8f;
            _spine.rotation = Quaternion.AngleAxis(18f * side * blend, enemyVisual.transform.up) *
                              Quaternion.AngleAxis(lean * blend, enemyVisual.transform.right) * _spine.rotation;
        }

        private void Breathe() =>
            _spine.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * 2.2f) * 2.2f, enemyVisual.transform.right) * _spine.rotation;

        private void PoseFall()
        {
            var body = enemyVisual.animator.transform;
            if (_fall <= 0.001f)
            {
                body.localRotation = _restRotation;
                return;
            }
            var k = Smooth(_fall);
            body.localPosition += new Vector3(0f, -0.68f * k, -0.35f * k);
            body.localRotation = _restRotation * Quaternion.Euler(68f * k, 0f, 12f * k);
            HoldShield();
        }

        /// <summary>Silahın kalkacağı yer; düşmanın solu ekranda sağdır.</summary>
        private Vector3 WindupHand()
        {
            var radians = _telegraph.StrikeSide * Mathf.Deg2Rad;
            var x = Mathf.Cos(radians);
            var y = Mathf.Sin(radians);
            return new Vector3(0.08f - 0.55f * x, 0.10f + (y > 0f ? 0.58f : 0.45f) * y, 0.08f + 0.06f * x);
        }

        private void UpdateGuardPreview(bool activeRound, float dt)
        {
            if (enemyVisual == null || enemyVisual.shield == null)
            {
                _previewBlend = 0f;
                return;
            }

            var anticipated = activeRound &&
                              _telegraph.Act == EnemyAct.Ready &&
                              _defense != null && _defense.Fsm != null &&
                              _defense.Fsm.CurrentState == DefenseState.Observing &&
                              _defense.AdaptiveStrategy != null
                ? _defense.AdaptiveStrategy.AnticipatedAction
                : null;

            var showPreview = anticipated.HasValue && anticipated.Value != DefenseAction.Dodge;
            _previewBlend = Mathf.MoveTowards(_previewBlend, showPreview ? 1f : 0f, (showPreview ? 6f : 8f) * dt);
            if (_previewBlend <= 0.001f || !anticipated.HasValue)
                return;

            var t = Smooth(_previewBlend);
            Vector3 offset;
            Vector3 tiltEuler;
            switch (anticipated.Value)
            {
                case DefenseAction.GuardLeft:
                    offset = new Vector3(-0.12f, 0.14f, 0.04f);
                    tiltEuler = new Vector3(0f, 14f, 0f);
                    break;
                case DefenseAction.GuardRight:
                    offset = new Vector3(0.14f, 0.14f, 0.05f);
                    tiltEuler = new Vector3(0f, -14f, 0f);
                    break;
                default:
                    offset = new Vector3(0f, 0.26f, 0.04f);
                    tiltEuler = new Vector3(-18f, 0f, 0f);
                    break;
            }

            var rootRot = enemyVisual.transform.rotation;
            enemyVisual.shield.position += rootRot * (offset * t);
            enemyVisual.shield.rotation = enemyVisual.shield.rotation * Quaternion.Euler(tiltEuler * t);
        }

        private void PoseRightArm(Vector3 handLocal)
        {
            if (enemyVisual == null) return;
            var rootRot = enemyVisual.transform.rotation;
            var chest = (_lUpper.position + _rUpper.position) * 0.5f;
            var handWorld = chest + rootRot * handLocal;

            var upperLen = Vector3.Distance(_rUpper.position, _rLower.position);
            var lowerLen = Vector3.Distance(_rLower.position, _rHand.position);
            var shoulder = _rUpper.position;
            var toHand = handWorld - shoulder;
            var dist = Mathf.Clamp(toHand.magnitude, 0.05f, upperLen + lowerLen - 0.001f);
            var dir = toHand.normalized;

            var a = (upperLen * upperLen - lowerLen * lowerLen + dist * dist) / (2f * dist);
            var h = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - a * a));
            var bendHint = rootRot * new Vector3(0.7f, -1f, -0.3f);
            var bend = Vector3.ProjectOnPlane(bendHint, dir).normalized;
            var elbow = shoulder + dir * a + bend * h;

            _rUpper.rotation = Quaternion.FromToRotation(_rLower.position - _rUpper.position, elbow - _rUpper.position) * _rUpper.rotation;
            _rLower.rotation = Quaternion.FromToRotation(_rHand.position - _rLower.position, shoulder + dir * dist - _rLower.position) * _rLower.rotation;
        }

        private void CreateGlintParticles()
        {
            var go = new GameObject("AxeGlintParticles");
            go.transform.SetParent(transform, false);
            _glintFx = go.AddComponent<ParticleSystem>();
            _glintFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            _glintMain = _glintFx.main;
            _glintMain.loop = true;
            _glintMain.playOnAwake = false;
            _glintMain.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            _glintMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            _glintMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            _glintMain.startColor = new Color(2.4f, 1.85f, 0.55f, 1f);
            _glintMain.simulationSpace = ParticleSystemSimulationSpace.World;
            _glintMain.maxParticles = 96;

            _glintEmission = _glintFx.emission;
            _glintEmission.enabled = false;
            _glintEmission.rateOverTime = 36f;

            var shape = _glintFx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.09f;

            var sizeLife = _glintFx.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            _glintTex = CreateSparkTexture(32);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _glintTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _glintTex);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                _glintMaterial = mat;
                var psr = _glintFx.GetComponent<ParticleSystemRenderer>();
                psr.sharedMaterial = mat;
            }
        }

        private void UpdateGlint(float progress)
        {
            if (_glintFx == null) return;
            _glintFx.transform.position = _rHand.position + enemyVisual.transform.rotation * new Vector3(0f, 0.32f, 0.14f);
            var heavy = _telegraph.IsHeavy;
            _glintMain.startSize = new ParticleSystem.MinMaxCurve(heavy ? 0.12f : 0.06f, heavy ? 0.24f : 0.14f);
            _glintMain.startColor = heavy || progress >= 0.7f
                ? new Color(2.8f, 0.72f, 0.28f, 1f)
                : new Color(2.4f, 1.85f, 0.55f, 1f);
            if (_glintEmission.enabled) return;
            _glintEmission.enabled = true;
            _glintFx.Play();
        }

        private void StopGlint()
        {
            if (_glintFx != null && _glintEmission.enabled) _glintEmission.enabled = false;
        }

        private void OnCutTaken(float angle)
        {
            if (_glintFx == null) return;
            StopGlint();
            var chest = (_lUpper.position + _rUpper.position) * 0.5f;
            _glintFx.transform.position = chest + enemyVisual.transform.rotation * new Vector3(0f, 0.14f, 0.34f);
            _glintMain.startColor = new Color(3.2f, 2.7f, 1.25f, 1f);
            _glintFx.Emit(38);
        }

        private static Texture2D CreateSparkTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    var a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
