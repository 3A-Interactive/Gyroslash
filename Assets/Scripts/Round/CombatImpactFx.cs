using System.Collections;
using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Motion;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Round
{
    /// <summary>
    /// Vuruşun sonucunu ve yönünü hissettirir. Karar vermez, RoundManager'ın sonuçlarını dinler:
    ///   - Vuruş duraklaması: isabet, güçlü isabet, blok ve savuşturma farklı uzunlukta durur.
    ///   - Ağır çekim: düşman düşünce ve savuşturmada; duraklamanın hemen ardından.
    ///   - Yakınlaşma: vuruşta kısa bir sokulma, düşman karşı saldırıya hazırlanırken yavaş bir daralma.
    ///   - Parlama: isabet alan düşman bir an aydınlanır; savuşturmada çelik halkası açılır, düşen düşman toz kaldırır.
    ///   - Kamera itmesi: isabette kesme yönüne, blokta ters yöne (kılıcın geri tepti).
    ///   - Kesik izi: düşmanın üstünde, tam savurma açısında.
    ///   - Kıvılcım: isabette kesme yönüne, blokta kalkandan geldiği tarafa saçılır.
    /// Duraklama, ağır çekim ve kamera hareketi ayarlardan kapatılabilir; iz ve kıvılcım bilgi taşıdığı için hep açıktır.
    ///
    /// Sıra: Update'te kameranın itmesiz halini herkesten önce geri koyar, itmeyi LateUpdate'te ekler.
    /// Böylece oyun mantığı (kılıç yönü, saldırı açısı) itilmiş kamerayı görmez.
    /// </summary>
    [DefaultExecutionOrder(-600)]
    public sealed class CombatImpactFx : MonoBehaviour
    {
        private const float FlashSeconds = 0.09f;
        private const float RingSeconds = 0.32f;
        private const float LongestFrame = 0.1f;
        private const float MarkLife = 0.26f;

        private sealed class Mark
        {
            public SpriteRenderer renderer;
            public float age = 999f;
            public float length;
            public float thickness;
            public Color color;
        }

        private readonly Dictionary<long, float> _swingAngles = new Dictionary<long, float>();
        private readonly Mark[] _marks = new Mark[3];
        private RoundManager _round;
        private AttackDetector _detector;
        private Transform _enemy;
        private EnemyVisual _enemyVisual;
        private Transform _camera;
        private ParticleSystem _sparks;
        private Material _sparkMaterial;
        private Texture2D _sparkTexture;
        private int _nextMark;
        private int _powerFrame = -1;
        private int _perfectFrame = -1;

        private readonly TimeDip _dip = new TimeDip();
        private bool _ownsTime;
        private float _writtenScale = 1f;

        private EnemyCombatTelegraph _telegraph;
        private readonly List<Renderer> _enemyRenderers = new List<Renderer>();
        private MaterialPropertyBlock _flashBlock;
        private float _flashAge = 999f;
        private bool _flashOn;

        private SpriteRenderer _ring;
        private Sprite _ringSprite;
        private Texture2D _ringTexture;
        private float _ringAge = 999f;
        private ParticleSystem _sand;

        private Quaternion _cameraRest;
        private Camera _cameraLens;
        private float _fovRest;
        private float _zoomPunch;   // derece; anlık sokulma, söner
        private float _tension;     // derece; karşı saldırı beklerken
        private bool _cameraKicked;
        private Vector2 _kick;      // derece: x sağa, y yukarı
        private float _kickRoll;

        /// <summary>Şu an zamanı bu script mi yavaşlatıyor? (müzik boğuklaşsın diye)</summary>
        public static bool IsSlowMotion { get; private set; }

        public static CombatImpactFx Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<CombatImpactFx>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<CombatImpactFx>() : null;
        }

        private void Start()
        {
            _round = FindAnyObjectByType<RoundManager>();
            _detector = FindAnyObjectByType<AttackDetector>();
            _enemyVisual = FindAnyObjectByType<EnemyVisual>();
            var target = FindAnyObjectByType<SwordTarget>();
            _enemy = target != null ? target.transform : null;
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            _cameraLens = Camera.main;
            _camera = _cameraLens != null ? _cameraLens.transform : null;

            CreateMarks();
            CreateSparks();
            CreateRing();
            CreateSand();
            _flashBlock = new MaterialPropertyBlock();
            if (_enemyVisual != null)
                foreach (var r in _enemyVisual.GetComponentsInChildren<Renderer>(true))
                    if (r is SkinnedMeshRenderer || r is MeshRenderer) _enemyRenderers.Add(r);

            if (_detector != null) _detector.AttackEmitted += OnAttack;
            if (_telegraph != null)
            {
                _telegraph.PerfectParried += OnPerfectParry;
                _telegraph.CounterRedirected += OnRedirect;
            }
            if (_round == null) return;
            _round.SpecialHitTriggered += OnSpecialHit;
            _round.ResultApplied += OnResult;
            _round.ParryResolved += OnParry;
            _round.HealthChanged += OnHealth;
            _round.PlayerStruck += OnStruck;
        }

        private void OnDestroy()
        {
            if (_detector != null) _detector.AttackEmitted -= OnAttack;
            if (_round != null)
            {
                _round.SpecialHitTriggered -= OnSpecialHit;
                _round.ResultApplied -= OnResult;
                _round.ParryResolved -= OnParry;
                _round.HealthChanged -= OnHealth;
                _round.PlayerStruck -= OnStruck;
            }
            if (_telegraph != null)
            {
                _telegraph.PerfectParried -= OnPerfectParry;
                _telegraph.CounterRedirected -= OnRedirect;
            }
            if (_sparkMaterial != null) Destroy(_sparkMaterial);
            if (_sparkTexture != null) Destroy(_sparkTexture);
            if (_ringSprite != null) Destroy(_ringSprite);
            if (_ringTexture != null) Destroy(_ringTexture);
        }

        private void OnDisable()
        {
            RestoreCamera();
            ReleaseTime();
            ClearFlash();
        }

        private void Update()
        {
            RestoreCamera();
            DriveTime();

            // Kare takılırsa efekt bir anda bitmesin.
            var dt = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            var decay = Mathf.Exp(-13f * dt);
            _kick *= decay;
            _kickRoll *= decay;
            _zoomPunch *= Mathf.Exp(-(IsSlowMotion ? 1.2f : 9f) * dt);
            var counter = _telegraph != null && _telegraph.IsCounterActive && GamePreferences.ImpactShakeEnabled;
            _tension = Mathf.Lerp(_tension, counter ? 2f + 4f * _telegraph.CounterProgress : 0f, 1f - Mathf.Exp(-(counter ? 4f : 14f) * dt));
            AnimateMarks(dt);
            AnimateRing(dt);
            AnimateFlash(dt);
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            var zoom = _zoomPunch + _tension;
            if (_kick.sqrMagnitude < 0.0004f && Mathf.Abs(_kickRoll) < 0.02f && zoom < 0.02f) return;
            _cameraRest = _camera.localRotation;
            _fovRest = _cameraLens.fieldOfView;
            _camera.localRotation = _cameraRest * Quaternion.Euler(-_kick.y, _kick.x, _kickRoll);
            _cameraLens.fieldOfView = _fovRest - zoom;
            _cameraKicked = true;
        }

        private void RestoreCamera()
        {
            if (!_cameraKicked) return;
            _cameraKicked = false;
            if (_camera == null) return;
            _camera.localRotation = _cameraRest;
            _cameraLens.fieldOfView = _fovRest;
        }

        private void OnAttack(AttackEvent e)
        {
            if (_swingAngles.Count > 64) _swingAngles.Clear();
            _swingAngles[e.AttackId] = e.SwingAngle;
        }

        // RoundManager bunu ResultApplied'dan hemen önce yollar.
        private void OnSpecialHit(bool isPower, bool isGuardBreak)
        {
            _powerFrame = Time.frameCount;
            if (!isGuardBreak) return;
            // Gard kırıldı: kalkandan çelik saçılır.
            ShowRing(ShieldPoint(), new Color(0.62f, 0.84f, 1f));
            Burst(ShieldPoint(), Vector2.up, 40, new Color(0.70f, 0.88f, 1f));
            Zoom(3.5f);
        }

        // ParryResolved'dan hemen önce gelir.
        private void OnPerfectParry() => _perfectFrame = Time.frameCount;

        /// <summary>Düşman aldattı, yön değişti: küçük bir irkilme.</summary>
        private void OnRedirect(string _) => Kick(new Vector2(0f, 0.9f));

        private void OnHealth(int health, int change)
        {
            // Darbe yiyince OnParry zaten sallıyor; burası süre dolunca giden can için.
            if (change < 0 && _kick.sqrMagnitude < 1f) Kick(new Vector2(0f, -2.4f));
        }

        /// <summary>Blok ve kırılan gard. Temiz yenen vuruş ve savuşturma OnParry'de.</summary>
        private void OnStruck(StrikeReport report)
        {
            if (report.Result != StrikeResult.Blocked && report.Result != StrikeResult.GuardBroken) return;
            var broken = report.Result == StrikeResult.GuardBroken;
            var from = Direction(report.Strike.Side);
            Stop(broken ? 0.12f : 0.05f);
            Kick(-from * (broken ? 4f : report.Strike.Heavy ? 2.6f : 1.5f));
            var clash = Vector3.Lerp(BodyPoint(), _camera != null ? _camera.position : BodyPoint(), 0.45f);
            Burst(clash, from, broken ? 44 : 26, broken ? new Color(1f, 0.45f, 0.25f) : new Color(0.70f, 0.88f, 1f));
            if (broken) ShowRing(clash, new Color(1f, 0.5f, 0.3f));
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            var power = _powerFrame == Time.frameCount;
            if (!_swingAngles.TryGetValue(result.AttackId, out var angle)) return;
            var direction = Direction(angle);

            switch (result.Outcome)
            {
                case CombatOutcome.Hit:
                    Stop(defeated ? 0.14f : power ? 0.10f : 0.06f);
                    Kick(direction * (power || defeated ? 2.6f : 1.5f));
                    Zoom(power ? 3f : 1.4f);
                    Flash();
                    ShowMark(BodyPoint(), angle, power ? 1.5f : 1.15f, power ? 0.16f : 0.10f,
                        power ? new Color(1f, 0.93f, 0.72f) : new Color(1f, 0.55f, 0.38f));
                    Burst(BodyPoint(), direction, power ? 44 : 24, new Color(1f, 0.55f, 0.2f));
                    if (defeated) KnockOut();
                    break;
                case CombatOutcome.Blocked:
                    Stop(0.045f);
                    Kick(-direction * 1.1f);
                    Burst(ShieldPoint(), -direction, 26, new Color(0.62f, 0.82f, 1f));
                    break;
            }
        }

        private void OnParry(bool success, int points, bool defeated)
        {
            if (success)
            {
                var angle = _detector != null && _detector.LastEvent != null ? _detector.LastEvent.SwingAngle : 0f;
                Stop(0.12f);
                Kick(Direction(angle) * 2.2f);
                Zoom(4f);
                Flash();
                ShowRing(BodyPoint(), new Color(1f, 0.88f, 0.58f));
                ShowMark(BodyPoint(), angle, 1.6f, 0.14f, new Color(1f, 0.84f, 0.47f));
                Burst(BodyPoint(), Direction(angle), 40, new Color(1f, 0.86f, 0.5f));
                if (defeated) KnockOut();
                else if (_perfectFrame == Time.frameCount) Slow(0.32f, 0.30f, 0.22f);
                else Slow(0.10f, 0.22f, 0.35f);
                return;
            }
            // Darbeyi oyuncu yedi: baş geriye savrulur.
            Stop(0.08f);
            Kick(new Vector2(-2f, 4.2f));
            if (GamePreferences.ImpactShakeEnabled) _kickRoll = 4f;
        }

        private void KnockOut()
        {
            Slow(0.45f, 0.40f, 0.22f);
            Zoom(8f);
            ShowRing(BodyPoint(), new Color(1f, 0.70f, 0.40f));
            StartCoroutine(FallDust());
        }

        /// <summary>Toz, düşman yere değerken kalkar (oyun zamanıyla: ağır çekimde o da gecikir).</summary>
        private IEnumerator FallDust()
        {
            yield return new WaitForSeconds(0.28f);
            if (_enemy == null || _sand == null) yield break;
            _sand.transform.position = _enemy.position + Vector3.up * 0.06f;
            _sand.Emit(46);
            Kick(new Vector2(0f, -0.9f));
        }

        private static Vector2 Direction(float angle)
        {
            var radians = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private void Kick(Vector2 degrees)
        {
            if (!GamePreferences.ImpactShakeEnabled) return;
            _kick = degrees;
            _kickRoll = -degrees.x * 0.5f;
        }

        private void Zoom(float degrees)
        {
            if (GamePreferences.ImpactShakeEnabled) _zoomPunch = Mathf.Max(_zoomPunch, degrees);
        }

        private void Stop(float seconds)
        {
            if (!CanTakeTime()) return;
            _dip.Stop(Time.unscaledTime, seconds);
            DriveTime();
        }

        private void Slow(float hold, float ease, float scale)
        {
            if (!CanTakeTime()) return;
            _dip.Slow(Time.unscaledTime, hold, ease, scale);
            DriveTime();
        }

        // Duraklatma menüsü zamanı zaten durdurduysa karışma.
        private bool CanTakeTime() =>
            GamePreferences.ImpactShakeEnabled && (_ownsTime || Mathf.Approximately(Time.timeScale, 1f));

        private void DriveTime()
        {
            if (_ownsTime && !Mathf.Approximately(Time.timeScale, _writtenScale))
            {
                // Arada duraklatma menüsü açıldı ya da oyun menüye döndü: timeScale artık onun.
                _ownsTime = false;
                IsSlowMotion = false;
                _dip.Clear();
                return;
            }
            if (!_dip.IsActive(Time.unscaledTime))
            {
                ReleaseTime();
                return;
            }
            _ownsTime = true;
            IsSlowMotion = true;
            Time.timeScale = _writtenScale = _dip.Evaluate(Time.unscaledTime);
        }

        private void ReleaseTime()
        {
            _dip.Clear();
            IsSlowMotion = false;
            if (!_ownsTime) return;
            _ownsTime = false;
            if (Mathf.Approximately(Time.timeScale, _writtenScale)) Time.timeScale = 1f;
        }

        private void Flash() => _flashAge = 0f;

        /// <summary>İsabet alan düşman bir an aydınlanır. Materyale dokunmaz: zırh rengini başka script değiştiriyor.</summary>
        private void AnimateFlash(float dt)
        {
            if (_flashAge >= FlashSeconds)
            {
                ClearFlash();
                return;
            }
            var k = 1f - _flashAge / FlashSeconds;
            _flashAge += dt;
            _flashOn = true;
            foreach (var r in _enemyRenderers)
            {
                if (r == null) continue;
                var materials = r.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty("_BaseColor")) continue;
                    var color = materials[i].GetColor("_BaseColor");
                    var bright = color * (1f + 1.1f * k) + new Color(0.16f, 0.12f, 0.09f, 0f) * k;
                    bright.a = color.a;
                    _flashBlock.SetColor("_BaseColor", bright);
                    r.SetPropertyBlock(_flashBlock, i);
                }
            }
        }

        private void ClearFlash()
        {
            if (!_flashOn) return;
            _flashOn = false;
            foreach (var r in _enemyRenderers)
            {
                if (r == null) continue;
                var count = r.sharedMaterials.Length;
                for (var i = 0; i < count; i++) r.SetPropertyBlock(null, i);
            }
        }

        private void CreateRing()
        {
            const int size = 128;
            _ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var r = new Vector2(i % size + 0.5f - size * 0.5f, i / size + 0.5f - size * 0.5f).magnitude / (size * 0.5f);
                // Dışı keskin, içi yumuşak halka.
                var a = r < 0.9f ? Mathf.Pow(Mathf.Clamp01((r - 0.55f) / 0.35f), 3f) : Mathf.Clamp01((0.98f - r) / 0.08f);
                pixels[i] = new Color(1f, 1f, 1f, a);
            }
            _ringTexture.SetPixels(pixels);
            _ringTexture.Apply();
            _ringSprite = Sprite.Create(_ringTexture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, size);
            var go = new GameObject("ImpactRing");
            go.transform.SetParent(transform, false);
            _ring = go.AddComponent<SpriteRenderer>();
            _ring.sprite = _ringSprite;
            _ring.enabled = false;
        }

        private void ShowRing(Vector3 position, Color color)
        {
            if (_camera == null) return;
            _ringAge = 0f;
            _ring.color = color;
            _ring.transform.SetPositionAndRotation(position, _camera.rotation);
            _ring.enabled = true;
            AnimateRing(0f);
        }

        private void AnimateRing(float dt)
        {
            if (_ring == null || !_ring.enabled) return;
            _ringAge += dt;
            var t = _ringAge / RingSeconds;
            if (t >= 1f)
            {
                _ring.enabled = false;
                return;
            }
            _ring.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 2.1f, 1f - Mathf.Pow(1f - t, 3f));
            var color = _ring.color;
            color.a = 0.85f * (1f - t) * (1f - t);
            _ring.color = color;
        }

        private void CreateSand()
        {
            var material = Resources.Load<Material>("Arena/Dust");
            if (material == null) return;
            var go = new GameObject("FallDust");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            _sand = go.AddComponent<ParticleSystem>();
            _sand.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _sand.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.70f, 0.47f, 0.22f), new Color(0.94f, 0.80f, 0.58f, 0.34f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = _sand.emission;
            emission.enabled = false;

            var shape = _sand.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;   // yere yatık, dışa doğru halka
            shape.angle = 72f;
            shape.radius = 0.35f;

            var drag = _sand.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.25f;
            drag.dampen = 0.12f;

            var size = _sand.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.6f));

            var fade = _sand.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = _sand.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Vector3 BodyPoint()
        {
            if (_enemy == null) return Vector3.zero;
            var point = _enemy.position + Vector3.up * 1.2f;
            return _camera != null ? point + (_camera.position - point).normalized * 0.45f : point;
        }

        private Vector3 ShieldPoint()
        {
            if (_enemyVisual == null || _enemyVisual.shield == null) return BodyPoint();
            var point = _enemyVisual.shield.position;
            return _camera != null ? point + (_camera.position - point).normalized * 0.15f : point;
        }

        private void CreateMarks()
        {
            for (var i = 0; i < _marks.Length; i++)
            {
                var go = new GameObject($"SlashMark_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = HudStyle.SlashLine;
                sr.enabled = false;
                _marks[i] = new Mark { renderer = sr };
            }
        }

        private void ShowMark(Vector3 position, float angle, float length, float thickness, Color color)
        {
            if (_camera == null) return;
            var mark = _marks[_nextMark];
            _nextMark = (_nextMark + 1) % _marks.Length;
            mark.age = 0f;
            mark.length = length;
            mark.thickness = thickness;
            mark.color = color;
            mark.renderer.transform.SetPositionAndRotation(position, _camera.rotation * Quaternion.Euler(0f, 0f, angle));
            mark.renderer.enabled = true;
            ApplyMark(mark);
        }

        private void AnimateMarks(float dt)
        {
            for (var i = 0; i < _marks.Length; i++)
            {
                var mark = _marks[i];
                if (mark == null || !mark.renderer.enabled) continue;
                mark.age += dt;
                if (mark.age >= MarkLife) mark.renderer.enabled = false;
                else ApplyMark(mark);
            }
        }

        private static void ApplyMark(Mark mark)
        {
            var t = mark.age / MarkLife;
            var grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.25f), 3f);
            var size = mark.renderer.sprite.bounds.size;
            mark.renderer.transform.localScale = new Vector3(
                mark.length * Mathf.Lerp(0.5f, 1f, grow) / size.x,
                mark.thickness * (1f - t) / size.y,
                1f);
            mark.color.a = 1f - t * t;
            mark.renderer.color = mark.color;
        }

        private void CreateSparks()
        {
            var go = new GameObject("ImpactSparks");
            go.transform.SetParent(transform, false);
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;     // duraklama sırasında da uçsunlar
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.gravityModifier = 0.7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 128;

            var emission = _sparks.emission;
            emission.enabled = false;

            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.04f;

            var size = _sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = _sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.5f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                _sparkTexture = CreateDotTexture(16);
                _sparkMaterial = new Material(shader) { mainTexture = _sparkTexture };
                renderer.sharedMaterial = _sparkMaterial;
            }
        }

        /// <summary>Beyaz, kenarı yumuşak nokta; rengi parçacık verir.</summary>
        private static Texture2D CreateDotTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            for (var i = 0; i < pixels.Length; i++)
            {
                var distance = new Vector2(i % size + 0.5f - half, i / size + 0.5f - half).magnitude / half;
                pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - distance) * 2f));
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void Burst(Vector3 position, Vector2 screenDirection, int count, Color color)
        {
            if (_sparks == null || _camera == null) return;
            // Ekran yönü + biraz oyuncuya doğru.
            var world = _camera.rotation * new Vector3(screenDirection.x, screenDirection.y, -0.45f);
            _sparks.transform.SetPositionAndRotation(position, Quaternion.LookRotation(world));
            var main = _sparks.main;
            main.startColor = color;
            _sparks.Emit(count);
        }
    }
}
