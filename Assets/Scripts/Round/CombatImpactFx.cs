using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Round
{
    /// <summary>
    /// Vuruşun sonucunu ve yönünü hissettirir. Karar vermez, RoundManager'ın sonuçlarını dinler:
    ///   - Vuruş duraklaması: isabet, güçlü isabet, blok ve savuşturma farklı uzunlukta durur.
    ///   - Kamera itmesi: isabette kesme yönüne, blokta ters yöne (kılıcın geri tepti).
    ///   - Kesik izi: düşmanın üstünde, tam savurma açısında.
    ///   - Kıvılcım: isabette kesme yönüne, blokta kalkandan geldiği tarafa saçılır.
    /// Duraklama ve kamera itmesi ayarlardan kapatılabilir; iz ve kıvılcım bilgi taşıdığı için hep açıktır.
    ///
    /// Sıra: Update'te kameranın itmesiz halini herkesten önce geri koyar, itmeyi LateUpdate'te ekler.
    /// Böylece oyun mantığı (kılıç yönü, saldırı açısı) itilmiş kamerayı görmez.
    /// </summary>
    [DefaultExecutionOrder(-600)]
    public sealed class CombatImpactFx : MonoBehaviour
    {
        private const float StopScale = 0.04f;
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
        private bool _powerHit;

        private bool _stopping;
        private float _stopUntil;

        private Quaternion _cameraRest;
        private bool _cameraKicked;
        private Vector2 _kick;      // derece: x sağa, y yukarı
        private float _kickRoll;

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
            _camera = Camera.main != null ? Camera.main.transform : null;

            CreateMarks();
            CreateSparks();

            if (_detector != null) _detector.AttackEmitted += OnAttack;
            if (_round == null) return;
            _round.SpecialHitTriggered += OnSpecialHit;
            _round.ResultApplied += OnResult;
            _round.ParryResolved += OnParry;
        }

        private void OnDestroy()
        {
            if (_detector != null) _detector.AttackEmitted -= OnAttack;
            if (_round != null)
            {
                _round.SpecialHitTriggered -= OnSpecialHit;
                _round.ResultApplied -= OnResult;
                _round.ParryResolved -= OnParry;
            }
            if (_sparkMaterial != null) Destroy(_sparkMaterial);
            if (_sparkTexture != null) Destroy(_sparkTexture);
        }

        private void OnDisable()
        {
            RestoreCamera();
            EndStop();
        }

        private void Update()
        {
            RestoreCamera();
            if (_stopping && (Time.unscaledTime >= _stopUntil || !Mathf.Approximately(Time.timeScale, StopScale)))
                EndStop();

            var dt = Time.unscaledDeltaTime;
            var decay = Mathf.Exp(-13f * dt);
            _kick *= decay;
            _kickRoll *= decay;
            AnimateMarks(dt);
        }

        private void LateUpdate()
        {
            if (_camera == null || (_kick.sqrMagnitude < 0.0004f && Mathf.Abs(_kickRoll) < 0.02f)) return;
            _cameraRest = _camera.localRotation;
            _camera.localRotation = _cameraRest * Quaternion.Euler(-_kick.y, _kick.x, _kickRoll);
            _cameraKicked = true;
        }

        private void RestoreCamera()
        {
            if (!_cameraKicked) return;
            _cameraKicked = false;
            if (_camera != null) _camera.localRotation = _cameraRest;
        }

        private void OnAttack(AttackEvent e)
        {
            if (_swingAngles.Count > 64) _swingAngles.Clear();
            _swingAngles[e.AttackId] = e.SwingAngle;
        }

        // RoundManager bunu ResultApplied'dan hemen önce yollar.
        private void OnSpecialHit(bool isPower, bool isGuardBreak) => _powerHit = isPower || isGuardBreak;

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            var power = _powerHit;
            _powerHit = false;
            if (!_swingAngles.TryGetValue(result.AttackId, out var angle)) return;
            var direction = Direction(angle);

            switch (result.Outcome)
            {
                case CombatOutcome.Hit:
                    Stop(defeated ? 0.16f : power ? 0.10f : 0.06f);
                    Kick(direction * (power || defeated ? 2.6f : 1.5f));
                    ShowMark(BodyPoint(), angle, power ? 1.5f : 1.15f, power ? 0.16f : 0.10f,
                        power ? new Color(1f, 0.93f, 0.72f) : new Color(1f, 0.55f, 0.38f));
                    Burst(BodyPoint(), direction, power ? 34 : 18, new Color(1f, 0.55f, 0.2f));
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
                ShowMark(BodyPoint(), angle, 1.6f, 0.14f, new Color(1f, 0.84f, 0.47f));
                return;
            }
            // Darbeyi oyuncu yedi: baş geriye savrulur.
            Stop(0.08f);
            Kick(new Vector2(-2f, 4.2f));
            _kickRoll = 4f;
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

        private void Stop(float seconds)
        {
            if (!GamePreferences.ImpactShakeEnabled) return;
            // Duraklatma menüsü zamanı zaten durdurduysa karışma.
            if (!_stopping && !Mathf.Approximately(Time.timeScale, 1f)) return;
            _stopping = true;
            _stopUntil = Mathf.Max(_stopUntil, Time.unscaledTime + seconds);
            Time.timeScale = StopScale;
        }

        private void EndStop()
        {
            if (!_stopping) return;
            _stopping = false;
            _stopUntil = 0f;
            // Arada duraklatma menüsü açıldıysa timeScale artık onundur.
            if (Mathf.Approximately(Time.timeScale, StopScale)) Time.timeScale = 1f;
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
