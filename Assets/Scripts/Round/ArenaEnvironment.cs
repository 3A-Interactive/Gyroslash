using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Gyroslash.Round
{
    public class ArenaEnvironment : MonoBehaviour
    {
        private sealed class FlameRig
        {
            public Light light;
            public float phase;
            public float intensity;
        }

        public RoundManager round;

        private readonly List<Transform> _banners = new List<Transform>();
        private readonly List<Transform> _crowdGroups = new List<Transform>();
        private readonly List<FlameRig> _flames = new List<FlameRig>();
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();

        private readonly ArenaProps _props = new ArenaProps();

        private Transform _arenaRoot;
        private Transform _enemy;
        private ParticleSystem _hitSparks;
        private ParticleSystem _blockSparks;
        private ParticleSystem _victoryEmbers;

        private VolumeProfile _look;

        private float _crowdExcitement;
        private float _crowdPhase;
        private float _bannerPhase;
        private float _flamePhase;

        private void Start()
        {
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            var target = FindAnyObjectByType<SwordTarget>();
            if (target != null) _enemy = target.transform;

            BuildArena();

            if (round != null)
            {
                round.ResultApplied += OnCombatResult;
                round.ParryResolved += OnParryResolved;
            }
        }

        private void OnDestroy()
        {
            if (round != null)
            {
                round.ResultApplied -= OnCombatResult;
                round.ParryResolved -= OnParryResolved;
            }
            foreach (var mesh in _createdMeshes)
                if (mesh != null) Destroy(mesh);
            if (_look != null) Destroy(_look);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            _crowdExcitement = Mathf.MoveTowards(_crowdExcitement, 0f, 0.50f * dt);
            _crowdPhase += dt * (2.2f + _crowdExcitement * 2.4f);
            _bannerPhase += dt * 1.45f;
            _flamePhase += dt * 10.5f;

            for (var i = 0; i < _banners.Count; i++)
            {
                var sway = Mathf.Sin(_bannerPhase + i * 1.15f) * 4.0f;
                var twist = Mathf.Cos(_bannerPhase * 0.65f + i * 0.7f) * 1.6f;
                _banners[i].localRotation = Quaternion.Euler(sway, twist, 0f);
            }

            for (var i = 0; i < _flames.Count; i++)
            {
                var f = _flames[i];
                if (f.light == null) continue;
                var n1 = Mathf.Sin(_flamePhase + f.phase);
                var n2 = Mathf.Cos(_flamePhase * 1.57f + f.phase * 1.6f);
                f.light.intensity = f.intensity * (1f + 0.20f * n1 + 0.10f * n2);
            }

            var waveHeight = 0.048f + _crowdExcitement * 0.11f;
            for (var i = 0; i < _crowdGroups.Count; i++)
            {
                var speedScale = 0.78f + i * 0.11f;
                var ampScale = 0.82f + (i % 3) * 0.14f;
                var phase = _crowdPhase * speedScale + i * 1.37f;
                var bounce = Mathf.Abs(Mathf.Sin(phase)) * waveHeight * ampScale;
                var sway = Mathf.Sin(phase * 0.5f) * (0.025f + _crowdExcitement * 0.03f);
                _crowdGroups[i].localPosition = new Vector3(sway, bounce, 0f);
            }
        }

        private void OnCombatResult(CombatResult result, int points, bool defeated)
        {
            var center = _enemy != null
                ? _enemy.position + Vector3.up * 1.15f
                : _arenaRoot.TransformPoint(new Vector3(0f, 1.15f, 0.2f));

            if (defeated)
            {
                _crowdExcitement = Mathf.Min(1.5f, _crowdExcitement + 1.3f);
                EmitBurst(_hitSparks, center, 28, new Color(1.8f, 1.4f, 0.45f));
                if (_victoryEmbers != null)
                {
                    _victoryEmbers.transform.position = center + Vector3.up * 0.6f;
                    _victoryEmbers.Emit(55);
                }
                return;
            }

            switch (result.Outcome)
            {
                case CombatOutcome.Hit:
                    _crowdExcitement = Mathf.Min(1.1f, _crowdExcitement + 0.50f);
                    EmitBurst(_hitSparks, center, 16, new Color(1.8f, 0.72f, 0.28f));
                    break;
                case CombatOutcome.Blocked:
                    _crowdExcitement = Mathf.Min(0.8f, _crowdExcitement + 0.22f);
                    EmitBurst(_blockSparks, center + (_arenaRoot.forward * -0.25f), 20, new Color(1.2f, 1.6f, 2.0f));
                    break;
            }
        }

        private void OnParryResolved(bool success, int points, bool defeated)
        {
            if (!success) return;

            var center = _enemy != null
                ? _enemy.position + Vector3.up * 1.15f
                : _arenaRoot.TransformPoint(new Vector3(0f, 1.15f, 0.2f));
            _crowdExcitement = Mathf.Min(1.5f, _crowdExcitement + 1.35f);
            EmitBurst(_hitSparks, center, 35, new Color(2.2f, 1.8f, 0.55f));
            EmitBurst(_blockSparks, center + (_arenaRoot.forward * -0.25f), 25, new Color(2.4f, 2.2f, 1.4f));

            if (defeated && _victoryEmbers != null)
            {
                _victoryEmbers.transform.position = center + Vector3.up * 0.6f;
                _victoryEmbers.Emit(55);
            }
        }

        private static void EmitBurst(ParticleSystem ps, Vector3 worldPos, int count, Color color)
        {
            if (ps == null) return;
            ps.transform.position = worldPos;
            var main = ps.main;
            main.startColor = color;
            ps.Emit(count);
        }

        private void BuildArena()
        {
            var cam = Camera.main != null ? Camera.main.transform : transform;
            var flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            var groundY = cam.position.y - 1.6f;

            var oldGround = GameObject.Find("Ground");
            if (oldGround != null)
            {
                var oldRenderer = oldGround.GetComponent<Renderer>();
                if (oldRenderer != null) oldRenderer.enabled = false;
            }

            _arenaRoot = new GameObject("ArenaEnvironment").transform;
            _arenaRoot.SetParent(transform, false);
            _arenaRoot.position = new Vector3(cam.position.x, groundY, cam.position.z) + flatForward * 1.4f;
            _arenaRoot.rotation = Quaternion.LookRotation(flatForward, Vector3.up);

            ConfigureAtmosphere();
            BuildColosseum();
            BuildBanners();
            BuildBraziers();
            BuildWallTorches();
            BuildProps();
            PolishFighters();
            BuildCrowd();
            BuildParticles();
            CaptureReflections();
        }

        /// <summary>
        /// Materyaller Assets/Resources/Arena altında asset olarak durur (üreten: Gyroslash → Arena Doku ve
        /// Materyallerini Üret). Renk ya da parlaklık ayarı için materyali Inspector'dan değiştirmek yeterli.
        /// </summary>
        private Material Mat(string name)
        {
            if (_materials.TryGetValue(name, out var mat)) return mat;
            mat = Resources.Load<Material>("Arena/" + name);
            if (mat == null)
                Debug.LogError($"[ArenaEnvironment] Resources/Arena/{name}.mat yok. Menü: Gyroslash → Arena Doku ve Materyallerini Üret");
            _materials[name] = mat;
            return mat;
        }

        private void ConfigureAtmosphere()
        {
            var sun = FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.useColorTemperature = false;
                sun.color = new Color(1f, 0.91f, 0.79f);
                sun.intensity = 1.55f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.88f;
                sun.transform.rotation = Quaternion.Euler(56f, -40f, 0f); // velaryumun ortasından düşmanın üstüne düşer
            }

            var rimGo = new GameObject("EnemyRimLight");
            rimGo.transform.SetParent(_arenaRoot, false);
            rimGo.transform.localPosition = new Vector3(0f, 3.4f, 4.2f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(0.55f, 0.72f, 1.0f);
            rim.range = 10f;
            rim.intensity = 3.2f;
            rim.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.52f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.38f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.27f, 0.18f); // kumdan seken ışık
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.80f, 0.68f, 0.54f);
            RenderSettings.fogDensity = 0.0075f;

            BuildLook();
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
                SmoothEdges(c);
        }

        private static void SmoothEdges(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }

        /// <summary>Renk ve parlaklık ayarı. Sahnedeki Global Volume'a dokunmadan üstüne biner.</summary>
        private void BuildLook()
        {
            _look = ScriptableObject.CreateInstance<VolumeProfile>();
            var color = _look.Add<ColorAdjustments>();
            color.postExposure.Override(0f);
            color.contrast.Override(12f);
            color.saturation.Override(6f);
            var tones = _look.Add<ShadowsMidtonesHighlights>();
            tones.shadows.Override(new Vector4(0.94f, 0.97f, 1.08f, 0f));
            tones.highlights.Override(new Vector4(1.02f, 1.00f, 0.97f, 0f));
            var bloom = _look.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.62f);

            var go = new GameObject("ArenaLook");
            go.transform.SetParent(_arenaRoot, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = _look;
        }

        /// <summary>Metal yüzeyler (kılıç, zırh, bronz) boş göğü değil arenayı yansıtsın diye bir kez çekilir.</summary>
        private void CaptureReflections()
        {
            var go = new GameObject("ArenaReflection");
            go.transform.SetParent(_arenaRoot, false);
            go.transform.localPosition = new Vector3(0f, 1.8f, -0.8f);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(40f, 30f, 40f);
            probe.nearClipPlane = 2.2f; // düşman ve kılıç yansımaya girmesin
            probe.RenderProbe();
        }

        /// <summary>
        /// Asset Store modellerinin materyalleri repoda olmadığı için ayarları burada, çalışma anındaki kopyada yapılır.
        /// Kılıcın modeline, pivotuna ve ölçüsüne dokunulmaz.
        /// </summary>
        private static void PolishFighters()
        {
            var enemy = FindAnyObjectByType<EnemyVisual>();
            if (enemy != null && enemy.GetComponent<EnemyStance>() == null)
                enemy.gameObject.AddComponent<EnemyStance>();

            var sword = FindAnyObjectByType<Gyroslash.Phone.SwordController>();
            var model = sword != null ? sword.transform.Find("SwordModel") : null;
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.material.SetFloat("_Metallic", 0.55f);
                r.material.SetFloat("_Smoothness", 0.62f);
            }
        }

        private void BuildColosseum()
        {
            var archRoot = CreateGroup("Architecture");

            AddMesh(archRoot, "SkyDome", ColosseumBuilder.BuildSkyDome(), Mat("Sky"), false, false);
            AddMesh(archRoot, "ArenaSand", ColosseumBuilder.BuildSandFloor(), Mat("Sand"), false, true);
            AddMesh(archRoot, "AmphitheaterBowl", ColosseumBuilder.BuildAmphitheaterBowl(), Mat("Stone"), true, true);
            AddMesh(archRoot, "TrimAndStairs", ColosseumBuilder.BuildTrimAndStairs(), Mat("TrimStone"), true, true);
            AddMesh(archRoot, "Colonnade", ColosseumBuilder.BuildArchedColonnade(), Mat("Stone"), true, true);

            ColosseumBuilder.BuildGateAndTribune(out var gateStone, out var gateIron, out var tribuneGold, out var tribuneVelvet);
            AddMesh(archRoot, "GateAndTribuneStone", gateStone, Mat("DarkStone"), true, true);
            AddMesh(archRoot, "GateIron", gateIron, Mat("Iron"), true, true);
            AddMesh(archRoot, "TribuneGold", tribuneGold, Mat("Bronze"), true, true);
            AddMesh(archRoot, "TribuneVelvet", tribuneVelvet, Mat("Crimson"), true, true);

            AddMesh(archRoot, "VelariumCrimson", ColosseumBuilder.BuildVelariumAwnings(true), Mat("Crimson"), true, true);
            AddMesh(archRoot, "VelariumCream", ColosseumBuilder.BuildVelariumAwnings(false), Mat("Cream"), true, true);
            AddMesh(archRoot, "VelariumMasts", ColosseumBuilder.BuildVelariumMasts(), Mat("Wood"), true, true);
            AddMesh(archRoot, "HorizonHills", ColosseumBuilder.BuildHorizonHills(), Mat("Hills"), false, true);
        }

        private void BuildBanners()
        {
            var root = CreateGroup("Banners");
            var angles = new[] { -60f, -38f, -20f, 20f, 38f, 60f, 115f, -115f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(rad) * 7.38f, 1.98f, Mathf.Cos(rad) * 7.38f);
                var rot = Quaternion.Euler(0f, angles[i], 0f);
                CreateBanner(root, pos, rot, 0.85f, 1.45f, i);
            }

            CreateBanner(root, new Vector3(-2.8f, 7.65f, 7.15f), Quaternion.identity, 0.95f, 1.75f, 90);
            CreateBanner(root, new Vector3(2.8f, 7.65f, 7.15f), Quaternion.identity, 0.95f, 1.75f, 91);
        }

        private void CreateBanner(Transform parent, Vector3 localPos, Quaternion localRot, float width, float height, int seed)
        {
            var mount = new GameObject($"Banner_{seed}").transform;
            mount.SetParent(parent, false);
            mount.localPosition = localPos;
            mount.localRotation = localRot;

            Part(PrimitiveType.Cylinder, mount, "Rod", Vector3.zero, new Vector3(0.05f, width * 0.62f, 0.05f), Mat("DarkWood"), Quaternion.Euler(0f, 0f, 90f));
            Part(PrimitiveType.Sphere, mount, "FinialL", new Vector3(-width * 0.62f, 0f, 0f), Vector3.one * 0.09f, Mat("Bronze"));
            Part(PrimitiveType.Sphere, mount, "FinialR", new Vector3(width * 0.62f, 0f, 0f), Vector3.one * 0.09f, Mat("Bronze"));

            var cloth = AddMesh(mount, "ClothPivot", BuildBannerCloth(width, height, seed), Mat("Banner"), true, true).transform;
            _banners.Add(cloth);
        }

        /// <summary>Kıvrımlı, etek ucu kırlangıç kuyruğu kesimli sancak. Ön yüzü yerel -Z.</summary>
        private static Mesh BuildBannerCloth(float width, float height, int seed)
        {
            var mb = new ColosseumBuilder.MeshBuilder();
            const int cols = 10;
            const int rows = 8;
            Vector3 P(int i, int j)
            {
                var u = i / (float)cols;
                var v = j / (float)rows; // 0 üst, 1 alt
                var bottom = height * (0.86f + 0.14f * Mathf.Abs(2f * u - 1f));
                var fold = Mathf.Sin(u * 15f + seed) * 0.035f * Mathf.Lerp(0.35f, 1f, v);
                return new Vector3((u - 0.5f) * width * Mathf.Lerp(1f, 0.95f, v), -bottom * v, -0.06f + fold);
            }
            for (var i = 0; i < cols; i++)
            for (var j = 0; j < rows; j++)
                mb.AddDoubleQuad(P(i, j + 1), P(i, j), P(i + 1, j), P(i + 1, j + 1), Uv(i, j + 1), Uv(i, j), Uv(i + 1, j), Uv(i + 1, j + 1));
            return mb.ToMesh("BannerCloth");

            Vector2 Uv(int i, int j) => new Vector2(i / (float)cols, 1f - j / (float)rows);
        }

        private static Vector3 OnRing(float angleDeg, float radius, float y) => ColosseumBuilder.RingPoint(angleDeg, radius, y);

        private void BuildBraziers()
        {
            var root = CreateGroup("Braziers");
            var angles = new[] { -48f, -22f, 22f, 48f, -125f, 125f };
            for (var i = 0; i < angles.Length; i++)
            {
                var pos = OnRing(angles[i], 6.35f, 0f);
                _props.Brazier(pos, i);
                CreateFlameParticles(root, pos + Vector3.up * 1.16f, 0.66f);
                CreateEmberParticles(root, pos + Vector3.up * 1.40f);
                CreateFireLight(root, pos + Vector3.up * 1.95f, 6.5f, 2.6f, i * 1.91f);
            }
        }

        private void BuildWallTorches()
        {
            var root = CreateGroup("WallTorches");
            var angles = new[] { -75f, -49f, -29f, 29f, 49f, 75f, 145f, -145f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rot = Quaternion.Euler(0f, angles[i], 0f);
                var pos = OnRing(angles[i], 7.50f, 1.38f);
                _props.Torch(pos, rot);
                CreateFlameParticles(root, pos + rot * new Vector3(0f, 0.50f, -0.35f), 0.30f);
                CreateFireLight(root, pos + rot * new Vector3(0f, 0.62f, -0.75f), 3.2f, 0.7f, i * 2.37f + 0.6f);
            }
        }

        private void CreateFireLight(Transform parent, Vector3 localPos, float range, float intensity, float phase)
        {
            var go = new GameObject("FireLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var point = go.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = new Color(1f, 0.54f, 0.20f);
            point.range = range;
            point.intensity = intensity;
            point.shadows = LightShadows.None;
            _flames.Add(new FlameRig { light = point, phase = phase, intensity = intensity });
        }

        private void BuildProps()
        {
            _props.WeaponRack(new Vector3(-6.45f, 0f, 2.2f), Quaternion.Euler(0f, -71f, 0f));
            _props.WeaponRack(new Vector3(6.45f, 0f, 2.2f), Quaternion.Euler(0f, 71f, 0f));

            _props.Barrel(new Vector3(-5.55f, 0f, 4.25f), 10f);
            _props.Barrel(new Vector3(-6.15f, 0f, 3.75f), 70f);
            _props.Barrel(new Vector3(-5.05f, 0f, 3.65f), 62f, lying: true);
            _props.Barrel(new Vector3(5.6f, 0f, 4.3f), 35f);
            _props.ChariotWheel(new Vector3(6.35f, 0.58f, 3.55f), Quaternion.Euler(12f, 61f, 0f));

            _props.TrainingPell(new Vector3(-5.2f, 0f, -0.8f), Quaternion.Euler(0f, -60f, 0f));
            _props.TrainingPell(new Vector3(5.2f, 0f, -0.8f), Quaternion.Euler(0f, 60f, 0f));

            _props.Crate(new Vector3(-4.4f, 0f, 5.4f), 18f, new Vector3(0.88f, 0.70f, 0.72f));
            _props.Crate(new Vector3(-3.75f, 0f, 5.35f), -14f, new Vector3(0.50f, 0.44f, 0.48f));
            _props.Crate(new Vector3(4.5f, 0f, 5.2f), -22f, new Vector3(0.88f, 0.70f, 0.72f));
            _props.Crate(new Vector3(4.45f, 0.70f, 5.22f), 9f, new Vector3(0.50f, 0.40f, 0.46f));

            foreach (var angle in new[] { -54f, -34f, 34f, 54f, 98f, -98f })
                _props.WallChain(OnRing(angle, 7.52f, 1.45f), Quaternion.Euler(0f, angle, 0f), 5);
            _props.Rubble(150);

            var root = CreateGroup("Props");
            foreach (var batch in _props.Batches)
                AddMesh(root, batch.Key, batch.Value.ToMesh("ArenaProps_" + batch.Key), Mat(batch.Key), true, true);
        }

        private void BuildCrowd()
        {
            var root = CreateGroup("Crowd");
            const int groupCount = 6;
            for (var i = 0; i < groupCount; i++)
                _crowdGroups.Add(AddMesh(root, $"CrowdGroup_{i}", ArenaCrowd.BuildGroup(i, groupCount), Mat("Crowd"), true, true).transform);
        }

        private void BuildParticles()
        {
            var root = CreateGroup("Particles");
            CreateDustParticles(root, new Vector3(0f, 2.3f, 1.5f));
            _hitSparks = CreateSparkSystem(root, "HitSparks", 4.2f);
            _blockSparks = CreateSparkSystem(root, "BlockSparks", 5.0f);
            _victoryEmbers = CreateVictoryEmbersSystem(root);
        }

        private void CreateFlameParticles(Transform parent, Vector3 localPos, float scale)
        {
            var go = new GameObject("FlameParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(scale * 0.75f, scale * 1.35f);
            main.startColor = new Color(2.4f, 1.05f, 0.30f, 0.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = scale * 0.36f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.58f), 0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.55f),
                    new GradientColorKey(new Color(0.4f, 0.10f, 0.04f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.22f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorLife.color = grad;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mat("Flame");
            ps.Play();
        }

        private void CreateEmberParticles(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("EmberParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.036f);
            main.startColor = new Color(2.2f, 0.75f, 0.18f, 1f);
            main.maxParticles = 28;

            var emission = ps.emission;
            emission.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 1.6f;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mat("Ember");
            ps.Play();
        }

        private void CreateDustParticles(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("ArenaDust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startColor = new Color(1f, 0.88f, 0.62f, 0.30f);
            main.maxParticles = 70;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(13f, 4.5f, 13f);

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.90f, 0.66f), 0f), new GradientColorKey(new Color(1f, 0.90f, 0.66f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.4f), new GradientAlphaKey(0f, 1f) });
            colorLife.color = grad;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mat("Dust");
            ps.Play();
        }

        private ParticleSystem CreateSparkSystem(Transform parent, string name, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
            main.gravityModifier = 1.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.14f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mat("Ember");
            return ps;
        }

        private ParticleSystem CreateVictoryEmbersSystem(Transform parent)
        {
            var go = new GameObject("VictoryEmbers");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.gravityModifier = 0.25f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(2.4f, 1.8f, 0.45f), new Color(1.9f, 0.85f, 0.22f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.7f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mat("Ember");
            return ps;
        }

        private GameObject AddMesh(Transform parent, string name, Mesh mesh, Material material, bool castShadows, bool receiveShadows)
        {
            _createdMeshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            return go;
        }

        private Transform CreateGroup(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_arenaRoot, false);
            return go.transform;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material material, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localRot.HasValue) go.transform.localRotation = localRot.Value;

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                Destroy(col);
            }

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            return go;
        }
    }
}
