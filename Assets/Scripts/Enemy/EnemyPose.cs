using Gyroslash.Round;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Dövüşün o anki işini harekete çevirir: EnemyCombatTelegraph.Act'i okur, EnemyVisual'dan saldırıyı, sendelemeyi ya da
    /// düşmeyi ister. Karar vermez. Silahın ucundaki parıltı da buradadır.
    /// </summary>
    [DefaultExecutionOrder(320)]
    public sealed class EnemyPose : MonoBehaviour
    {
        private const float ShortestStagger = 0.6f;

        public EnemyVisual enemyVisual;

        private EnemyCombatTelegraph _telegraph;
        private EnemyAct _last;
        private float _strikeTime, _windup, _side;
        private bool _wasKneeling;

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
            if (_telegraph == null || enemyVisual == null || enemyVisual.Model == null)
            {
                enabled = false;
                return;
            }
            CreateGlintParticles();
            _telegraph.CutTaken += OnCutTaken;
        }

        private void OnDestroy()
        {
            if (_telegraph != null) _telegraph.CutTaken -= OnCutTaken;
            if (_glintFx != null) Destroy(_glintFx.gameObject);
            if (_glintTex != null) Destroy(_glintTex);
            if (_glintMaterial != null) Destroy(_glintMaterial);
        }

        private void LateUpdate()
        {
            var act = _telegraph.Act;
            if (act != EnemyAct.Windup) StopGlint();
            switch (act)
            {
                case EnemyAct.Windup:
                    _windup = _telegraph.ActDuration;
                    _side = _telegraph.StrikeSide;
                    _strikeTime = _telegraph.ActSeconds;
                    enemyVisual.Attack(_side, _strikeTime, _windup);
                    UpdateGlint(_telegraph.AttackProgress);
                    break;
                case EnemyAct.Strike:
                    // Vuruş nerede kaldıysa oradan sürer; oyuncu erken karşıladıysa da silah havada donmaz.
                    enemyVisual.Attack(_side, _strikeTime + _telegraph.ActSeconds, _windup);
                    break;
                case EnemyAct.Stagger:
                    // Serinin ortasında karşılandı: sendelemeye vakit yok, silahı savrulup hemen yeniden kalkar.
                    if (_telegraph.ActDuration < ShortestStagger)
                        enemyVisual.Attack(_side, _strikeTime + _telegraph.ActSeconds, _windup);
                    else enemyVisual.Stagger(_telegraph.ActSeconds, _telegraph.ActDuration);
                    break;
                case EnemyAct.Finisher:
                    enemyVisual.Daze(_telegraph.ActSeconds);
                    break;
                case EnemyAct.Fallen:
                    if (_last != EnemyAct.Fallen) _wasKneeling = _last == EnemyAct.Finisher;
                    enemyVisual.KnockOut(_telegraph.ActSeconds, _wasKneeling);
                    break;
            }
            _last = act;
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
            var tip = enemyVisual.Model.weaponTip;
            _glintFx.transform.position = tip != null ? tip.position : enemyVisual.transform.position + Vector3.up;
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
            enemyVisual.React(angle, 0.5f);
            if (_glintFx == null || enemyVisual.shield == null) return;
            StopGlint();
            _glintFx.transform.position = enemyVisual.shield.position + enemyVisual.transform.forward * 0.1f;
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
    }
}
