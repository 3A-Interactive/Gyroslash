using System.Collections.Generic;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Round
{
    public class ArenaEnvironment : MonoBehaviour
    {
        private sealed class FlameRig
        {
            public Light light;
            public float phase;
        }

        public RoundManager round;

        private readonly List<Transform> _banners = new List<Transform>();
        private readonly List<Transform> _crowdGroups = new List<Transform>();
        private readonly List<FlameRig> _flames = new List<FlameRig>();
        private readonly List<Material> _createdMaterials = new List<Material>();
        private readonly List<Texture2D> _createdTextures = new List<Texture2D>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();

        private Transform _arenaRoot;
        private Transform _enemy;
        private ParticleSystem _hitSparks;
        private ParticleSystem _blockSparks;
        private ParticleSystem _victoryEmbers;

        private Shader _litShader;
        private Shader _unlitShader;
        private Shader _particleShader;
        private Material _sandMat;
        private Material _travertineMat;
        private Material _darkStoneMat;
        private Material _trimStoneMat;
        private Material _woodMat;
        private Material _darkWoodMat;
        private Material _ironMat;
        private Material _goldMat;
        private Material _crimsonMat;
        private Material _creamClothMat;
        private Material _hillsMat;
        private Material _skyMat;
        private Material _coalMat;
        private Material _flameMat;
        private Material _emberMat;
        private Material _dustMat;
        private Material _sparkMat;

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
            foreach (var mat in _createdMaterials)
                if (mat != null) Destroy(mat);
            foreach (var tex in _createdTextures)
                if (tex != null) Destroy(tex);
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
                f.light.intensity = 3.6f + 0.8f * n1 + 0.4f * n2;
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

            InitMaterials();
            ConfigureAtmosphere();
            BuildColosseum();
            BuildBanners();
            BuildBraziers();
            BuildWallTorches();
            BuildProps();
            BuildCrowd();
            BuildParticles();
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            var sandTex = CreateArenaSandTexture(256, out var sandHeight);
            var stoneTex = CreateTravertineStoneTexture(256, new Color(0.76f, 0.67f, 0.55f), new Color(0.45f, 0.38f, 0.30f), out var stoneHeight);
            var darkStoneTex = CreateTravertineStoneTexture(256, new Color(0.48f, 0.42f, 0.35f), new Color(0.24f, 0.20f, 0.17f), out var darkHeight);
            var woodTex = CreateWoodTexture(128, out var woodHeight);

            var sandNormal = CreateNormalMap(sandHeight, 256, 1.4f);
            var stoneNormal = CreateNormalMap(stoneHeight, 256, 2.2f);
            var darkNormal = CreateNormalMap(darkHeight, 256, 2.4f);
            var woodNormal = CreateNormalMap(woodHeight, 128, 1.8f);

            var skyTex = CreateSkyGradientTexture(128);
            var flameTex = CreateFlameTexture(64);
            var glowTex = CreateGlowTexture(64);
            var speckTex = CreateSpeckTexture(32);

            _sandMat = CreateLitMaterial(sandTex, sandNormal, new Color(0.92f, 0.82f, 0.65f), 0.08f, 0f);
            _travertineMat = CreateLitMaterial(stoneTex, stoneNormal, Color.white, 0.16f, 0.02f);
            _darkStoneMat = CreateLitMaterial(darkStoneTex, darkNormal, Color.white, 0.20f, 0.04f);
            _trimStoneMat = CreateLitMaterial(stoneTex, stoneNormal, new Color(0.95f, 0.89f, 0.78f), 0.24f, 0.02f);
            _woodMat = CreateLitMaterial(woodTex, woodNormal, new Color(0.68f, 0.46f, 0.28f), 0.22f, 0f);
            _darkWoodMat = CreateLitMaterial(woodTex, woodNormal, new Color(0.32f, 0.21f, 0.14f), 0.14f, 0f);
            _ironMat = CreateLitMaterial(null, null, new Color(0.18f, 0.18f, 0.21f), 0.62f, 0.82f);
            _goldMat = CreateLitMaterial(null, null, new Color(0.86f, 0.66f, 0.26f), 0.72f, 0.86f);
            _crimsonMat = CreateLitMaterial(null, null, new Color(0.56f, 0.11f, 0.11f), 0.16f, 0.04f);
            _creamClothMat = CreateLitMaterial(null, null, new Color(0.86f, 0.78f, 0.64f), 0.10f, 0f);
            _hillsMat = CreateLitMaterial(null, null, new Color(0.42f, 0.34f, 0.28f), 0.04f, 0f);

            _skyMat = new Material(_unlitShader);
            if (_skyMat.HasProperty("_BaseMap")) _skyMat.SetTexture("_BaseMap", skyTex);
            if (_skyMat.HasProperty("_MainTex")) _skyMat.SetTexture("_MainTex", skyTex);
            if (_skyMat.HasProperty("_BaseColor")) _skyMat.SetColor("_BaseColor", Color.white);
            if (_skyMat.HasProperty("_Color")) _skyMat.SetColor("_Color", Color.white);
            _createdMaterials.Add(_skyMat);

            _coalMat = CreateLitMaterial(null, null, new Color(0.18f, 0.06f, 0.03f), 0.15f, 0f);
            if (_coalMat.HasProperty("_EmissionColor"))
            {
                _coalMat.EnableKeyword("_EMISSION");
                _coalMat.SetColor("_EmissionColor", new Color(2.4f, 0.55f, 0.08f));
            }

            _flameMat = CreateAdditiveParticleMaterial(flameTex);
            _emberMat = CreateAdditiveParticleMaterial(speckTex);
            _dustMat = CreateAlphaParticleMaterial(glowTex);
            _sparkMat = CreateAdditiveParticleMaterial(speckTex);
        }

        private void ConfigureAtmosphere()
        {
            var sun = FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.color = new Color(1f, 0.84f, 0.62f);
                sun.intensity = 1.75f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.76f;
                sun.transform.rotation = Quaternion.Euler(27f, -40f, 0f);
            }

            var rimGo = new GameObject("EnemyRimLight");
            rimGo.transform.SetParent(_arenaRoot, false);
            rimGo.transform.localPosition = new Vector3(0f, 3.4f, 4.2f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(0.55f, 0.72f, 1.0f);
            rim.range = 10f;
            rim.intensity = 4.6f;
            rim.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.46f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.36f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.18f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.66f, 0.50f, 0.37f);
            RenderSettings.fogDensity = 0.0085f;
        }

        private void BuildColosseum()
        {
            var archRoot = CreateGroup("Architecture");

            AddMesh(archRoot, "SkyDome", ColosseumBuilder.BuildSkyDome(), _skyMat, false, false);
            AddMesh(archRoot, "ArenaSand", ColosseumBuilder.BuildSandFloor(), _sandMat, false, true);
            AddMesh(archRoot, "AmphitheaterBowl", ColosseumBuilder.BuildAmphitheaterBowl(), _travertineMat, true, true);
            AddMesh(archRoot, "TrimAndStairs", ColosseumBuilder.BuildTrimAndStairs(), _trimStoneMat, true, true);
            AddMesh(archRoot, "Colonnade", ColosseumBuilder.BuildArchedColonnade(), _travertineMat, true, true);

            ColosseumBuilder.BuildGateAndTribune(out var gateStone, out var gateIron, out var tribuneGold, out var tribuneVelvet);
            AddMesh(archRoot, "GateAndTribuneStone", gateStone, _darkStoneMat, true, true);
            AddMesh(archRoot, "GateIron", gateIron, _ironMat, true, true);
            AddMesh(archRoot, "TribuneGold", tribuneGold, _goldMat, true, true);
            AddMesh(archRoot, "TribuneVelvet", tribuneVelvet, _crimsonMat, true, true);

            AddMesh(archRoot, "VelariumCrimson", ColosseumBuilder.BuildVelariumAwnings(true), _crimsonMat, true, true);
            AddMesh(archRoot, "VelariumCream", ColosseumBuilder.BuildVelariumAwnings(false), _creamClothMat, true, true);
            AddMesh(archRoot, "VelariumMasts", ColosseumBuilder.BuildVelariumMasts(), _woodMat, true, true);
            AddMesh(archRoot, "HorizonHills", ColosseumBuilder.BuildHorizonHills(), _hillsMat, false, true);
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

            Part(PrimitiveType.Cylinder, mount, "Rod", Vector3.zero, new Vector3(0.05f, width * 0.62f, 0.05f), _woodMat, Quaternion.Euler(0f, 0f, 90f));
            Part(PrimitiveType.Sphere, mount, "FinialL", new Vector3(-width * 0.62f, 0f, 0f), Vector3.one * 0.09f, _goldMat);
            Part(PrimitiveType.Sphere, mount, "FinialR", new Vector3(width * 0.62f, 0f, 0f), Vector3.one * 0.09f, _goldMat);

            var cloth = new GameObject("ClothPivot").transform;
            cloth.SetParent(mount, false);
            Part(PrimitiveType.Cube, cloth, "Body", new Vector3(0f, -height * 0.5f, 0f), new Vector3(width, height, 0.04f), _crimsonMat);
            Part(PrimitiveType.Cube, cloth, "Stripe", new Vector3(0f, -height * 0.5f, -0.025f), new Vector3(width * 0.16f, height * 0.86f, 0.02f), _goldMat);
            Part(PrimitiveType.Cube, cloth, "Hem", new Vector3(0f, -height + 0.07f, -0.025f), new Vector3(width * 0.92f, 0.08f, 0.02f), _goldMat);
            _banners.Add(cloth);
        }

        private void BuildBraziers()
        {
            var root = CreateGroup("Braziers");
            var angles = new[] { -48f, -22f, 22f, 48f, -125f, 125f };
            var radius = 6.35f;

            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);
                CreateBrazier(root, pos, i);
            }
        }

        private void CreateBrazier(Transform parent, Vector3 localPos, int index)
        {
            var root = new GameObject($"Brazier_{index}").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;

            Part(PrimitiveType.Cylinder, root, "Base", new Vector3(0f, 0.12f, 0f), new Vector3(0.74f, 0.12f, 0.74f), _darkStoneMat);
            Part(PrimitiveType.Cylinder, root, "Pedestal", new Vector3(0f, 0.62f, 0f), new Vector3(0.22f, 0.45f, 0.22f), _ironMat);
            Part(PrimitiveType.Cylinder, root, "Bowl", new Vector3(0f, 1.12f, 0f), new Vector3(0.84f, 0.15f, 0.84f), _ironMat);
            Part(PrimitiveType.Cylinder, root, "Rim", new Vector3(0f, 1.26f, 0f), new Vector3(0.90f, 0.04f, 0.90f), _goldMat);

            for (var c = 0; c < 4; c++)
            {
                var a = c * 90f + 25f;
                var logPos = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 0.14f, 1.27f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.14f);
                Part(PrimitiveType.Cube, root, $"Coal_{c}", logPos, new Vector3(0.24f, 0.12f, 0.16f), _coalMat, Quaternion.Euler(12f, a, 15f));
            }
            Part(PrimitiveType.Sphere, root, "CoalCore", new Vector3(0f, 1.24f, 0f), new Vector3(0.46f, 0.14f, 0.46f), _coalMat);

            CreateFlameParticles(root, new Vector3(0f, 1.30f, 0f), 0.34f);
            CreateEmberParticles(root, new Vector3(0f, 1.36f, 0f));

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.90f, 0f);
            var point = lightGo.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = new Color(1f, 0.56f, 0.20f);
            point.range = 6.5f;
            point.intensity = 3.6f;
            point.shadows = LightShadows.None;

            _flames.Add(new FlameRig { light = point, phase = index * 1.91f });
        }

        private void BuildWallTorches()
        {
            var root = CreateGroup("WallTorches");
            var angles = new[] { -75f, -49f, -29f, 29f, 49f, 75f, 145f, -145f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(rad) * 7.42f, 1.68f, Mathf.Cos(rad) * 7.42f);
                var rot = Quaternion.Euler(0f, angles[i], 0f);
                var torch = new GameObject($"Torch_{i}").transform;
                torch.SetParent(root, false);
                torch.localPosition = pos;
                torch.localRotation = rot;

                Part(PrimitiveType.Cube, torch, "Bracket", new Vector3(0f, 0f, -0.14f), new Vector3(0.08f, 0.12f, 0.30f), _ironMat);
                Part(PrimitiveType.Cylinder, torch, "Handle", new Vector3(0f, 0.22f, -0.32f), new Vector3(0.06f, 0.32f, 0.06f), _darkWoodMat, Quaternion.Euler(-22f, 0f, 0f));
                Part(PrimitiveType.Sphere, torch, "Head", new Vector3(0f, 0.52f, -0.44f), new Vector3(0.14f, 0.18f, 0.14f), _coalMat);
                CreateFlameParticles(torch, new Vector3(0f, 0.56f, -0.44f), 0.18f);
            }
        }

        private void BuildProps()
        {
            var props = CreateGroup("Props");

            CreateWeaponRack(props, new Vector3(-6.45f, 0f, 2.2f), Quaternion.Euler(0f, 75f, 0f));
            CreateWeaponRack(props, new Vector3(6.45f, 0f, 2.2f), Quaternion.Euler(0f, -75f, 0f));

            CreateBarrel(props, new Vector3(-5.6f, 0f, 4.3f));
            CreateBarrel(props, new Vector3(-6.2f, 0f, 3.8f));
            CreateBarrel(props, new Vector3(5.6f, 0f, 4.3f));
            CreateChariotWheel(props, new Vector3(6.1f, 0.58f, 3.65f), Quaternion.Euler(14f, -62f, 0f));

            CreateTrainingPell(props, new Vector3(-5.2f, 0f, -0.8f), Quaternion.Euler(0f, 35f, 0f));
            CreateTrainingPell(props, new Vector3(5.2f, 0f, -0.8f), Quaternion.Euler(0f, -35f, 0f));

            CreateSandbagPile(props, new Vector3(-4.4f, 0f, 5.4f), 18f);
            CreateSandbagPile(props, new Vector3(4.5f, 0f, 5.2f), -22f);
            CreateWallChains(props);
        }

        private void CreateWeaponRack(Transform parent, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject("WeaponRack").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = rot;

            Part(PrimitiveType.Cube, root, "PostL", new Vector3(-0.7f, 0.75f, 0f), new Vector3(0.10f, 1.5f, 0.10f), _woodMat);
            Part(PrimitiveType.Cube, root, "PostR", new Vector3(0.7f, 0.75f, 0f), new Vector3(0.10f, 1.5f, 0.10f), _woodMat);
            Part(PrimitiveType.Cube, root, "RailLow", new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 0.09f, 0.09f), _woodMat);
            Part(PrimitiveType.Cube, root, "RailHigh", new Vector3(0f, 1.25f, 0f), new Vector3(1.5f, 0.09f, 0.09f), _woodMat);

            for (var i = -1; i <= 1; i++)
            {
                var x = i * 0.42f;
                Part(PrimitiveType.Cylinder, root, $"Spear_{i}", new Vector3(x, 0.95f, 0.06f), new Vector3(0.04f, 0.95f, 0.04f), _woodMat, Quaternion.Euler(8f, 0f, 0f));
                Part(PrimitiveType.Cube, root, $"Tip_{i}", new Vector3(x, 1.92f, 0.20f), new Vector3(0.08f, 0.22f, 0.03f), _ironMat, Quaternion.Euler(8f, 0f, 0f));
            }
            Part(PrimitiveType.Cylinder, root, "DisplayShield", new Vector3(0f, 0.68f, -0.08f), new Vector3(0.78f, 0.04f, 0.78f), _crimsonMat, Quaternion.Euler(82f, 0f, 0f));
            Part(PrimitiveType.Sphere, root, "ShieldBoss", new Vector3(0f, 0.68f, -0.12f), new Vector3(0.20f, 0.20f, 0.10f), _goldMat);
        }

        private void CreateBarrel(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Barrel").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            Part(PrimitiveType.Cylinder, root, "Bot", new Vector3(0f, 0.16f, 0f), new Vector3(0.56f, 0.16f, 0.56f), _woodMat);
            Part(PrimitiveType.Cylinder, root, "Mid", new Vector3(0f, 0.45f, 0f), new Vector3(0.64f, 0.20f, 0.64f), _woodMat);
            Part(PrimitiveType.Cylinder, root, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(0.56f, 0.16f, 0.56f), _woodMat);
            Part(PrimitiveType.Cylinder, root, "HoopLow", new Vector3(0f, 0.22f, 0f), new Vector3(0.61f, 0.04f, 0.61f), _ironMat);
            Part(PrimitiveType.Cylinder, root, "HoopHigh", new Vector3(0f, 0.68f, 0f), new Vector3(0.61f, 0.04f, 0.61f), _ironMat);
        }

        private void CreateChariotWheel(Transform parent, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject("ChariotWheel").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = rot;

            Part(PrimitiveType.Cylinder, root, "Hub", Vector3.zero, new Vector3(0.20f, 0.16f, 0.20f), _ironMat, Quaternion.Euler(90f, 0f, 0f));
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f;
                var rad = a * Mathf.Deg2Rad;
                var rRot = Quaternion.Euler(0f, 0f, a);
                Part(PrimitiveType.Cube, root, $"Spoke_{i}", Vector3.zero, new Vector3(0.06f, 1.10f, 0.06f), _woodMat, rRot);
                var rimPos = new Vector3(Mathf.Sin(rad) * 0.56f, Mathf.Cos(rad) * 0.56f, 0f);
                Part(PrimitiveType.Cube, root, $"Rim_{i}", rimPos, new Vector3(0.48f, 0.10f, 0.09f), _darkWoodMat, Quaternion.Euler(0f, 0f, -a));
            }
        }

        private void CreateTrainingPell(Transform parent, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject("TrainingPost").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = rot;

            Part(PrimitiveType.Cylinder, root, "Base", new Vector3(0f, 0.08f, 0f), new Vector3(0.55f, 0.08f, 0.55f), _darkStoneMat);
            Part(PrimitiveType.Cylinder, root, "Post", new Vector3(0f, 0.85f, 0f), new Vector3(0.24f, 0.80f, 0.24f), _woodMat);
            Part(PrimitiveType.Cube, root, "Crossbar", new Vector3(0f, 1.25f, 0f), new Vector3(0.85f, 0.10f, 0.10f), _darkWoodMat);
            Part(PrimitiveType.Cylinder, root, "Band1", new Vector3(0f, 0.72f, 0f), new Vector3(0.27f, 0.06f, 0.27f), _crimsonMat);
            Part(PrimitiveType.Cylinder, root, "Band2", new Vector3(0f, 1.02f, 0f), new Vector3(0.27f, 0.06f, 0.27f), _crimsonMat);
        }

        private void CreateSandbagPile(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("SupplyPile").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Part(PrimitiveType.Cube, root, "Crate", new Vector3(0f, 0.35f, 0f), new Vector3(0.88f, 0.70f, 0.72f), _darkWoodMat);
            Part(PrimitiveType.Cube, root, "SmallCrate", new Vector3(0.68f, 0.22f, 0.14f), new Vector3(0.50f, 0.44f, 0.48f), _woodMat, Quaternion.Euler(0f, 18f, 0f));
            Part(PrimitiveType.Cube, root, "Band1", new Vector3(0.68f, 0.34f, 0.14f), new Vector3(0.53f, 0.05f, 0.51f), _ironMat, Quaternion.Euler(0f, 18f, 0f));
            Part(PrimitiveType.Cube, root, "Band2", new Vector3(0f, 0.52f, 0f), new Vector3(0.91f, 0.06f, 0.75f), _ironMat);
        }

        private void CreateWallChains(Transform parent)
        {
            var angles = new[] { -54f, -34f, 34f, 54f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(rad) * 7.38f, 1.25f, Mathf.Cos(rad) * 7.38f);
                var rot = Quaternion.Euler(0f, angles[i], 0f);
                Part(PrimitiveType.Sphere, parent, $"Ring_{i}", pos, new Vector3(0.16f, 0.16f, 0.08f), _goldMat, rot);
                for (var link = 1; link <= 4; link++)
                    Part(PrimitiveType.Cube, parent, $"Chain_{i}_{link}", pos - Vector3.up * (link * 0.14f), new Vector3(0.05f, 0.11f, 0.05f), _ironMat, rot);
            }
        }

        private void BuildCrowd()
        {
            var crowdRoot = CreateGroup("Crowd");
            const int groupCount = 6;

            if (TryBakeEnemySpectatorPoses(out var poseMeshes, out var baseTex))
            {
                var tints = new[]
                {
                    new Color(1.00f, 0.86f, 0.82f),
                    new Color(1.00f, 0.95f, 0.82f),
                    new Color(0.88f, 0.94f, 0.86f),
                    new Color(0.86f, 0.90f, 0.98f),
                    new Color(0.98f, 0.96f, 0.92f),
                    new Color(0.88f, 0.82f, 0.76f)
                };

                for (var i = 0; i < groupCount; i++)
                {
                    var mat = CreateLitMaterial(baseTex, null, tints[i % tints.Length], 0.14f, 0.02f);
                    var mesh = ColosseumBuilder.BuildBakedCrowdGroup(poseMeshes, i, groupCount);
                    var go = AddMesh(crowdRoot, $"CrowdGroup_{i}", mesh, mat, true, true);
                    _crowdGroups.Add(go.transform);
                }

                for (var p = 0; p < poseMeshes.Length; p++)
                    if (poseMeshes[p] != null) Destroy(poseMeshes[p]);
                return;
            }

            var fallbackTex = CreateCrowdPaletteTexture();
            var fallbackMat = CreateLitMaterial(fallbackTex, null, Color.white, 0.12f, 0f);
            for (var i = 0; i < groupCount; i++)
            {
                var mesh = ColosseumBuilder.BuildSculptedCrowdGroup(i, groupCount);
                var go = AddMesh(crowdRoot, $"CrowdGroup_{i}", mesh, fallbackMat, true, true);
                _crowdGroups.Add(go.transform);
            }
        }

        private bool TryBakeEnemySpectatorPoses(out Mesh[] poseMeshes, out Texture baseTex)
        {
            poseMeshes = null;
            baseTex = null;

            var enemyVisual = FindAnyObjectByType<EnemyVisual>();
            if (enemyVisual == null || enemyVisual.animator == null || !enemyVisual.animator.isHuman)
                return false;

            var sourceRoot = enemyVisual.animator.gameObject;
            var clone = Instantiate(sourceRoot);
            clone.name = "SpectatorBakeTemp";
            clone.transform.position = Vector3.zero;
            clone.transform.rotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;

            var cloneAnim = clone.GetComponent<Animator>();
            if (cloneAnim == null || !cloneAnim.isHuman)
            {
                Destroy(clone);
                return false;
            }

            var renderers = new List<SkinnedMeshRenderer>();
            foreach (var smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                var lower = smr.name.ToLowerInvariant();
                if (lower.Contains("axe") || lower.Contains("shield"))
                {
                    smr.gameObject.SetActive(false);
                    continue;
                }
                renderers.Add(smr);
            }
            if (renderers.Count == 0)
            {
                Destroy(clone);
                return false;
            }
            cloneAnim.enabled = false;

            var mat = renderers[0].sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseMap")) baseTex = mat.GetTexture("_BaseMap");
                if (baseTex == null && mat.HasProperty("_MainTex")) baseTex = mat.GetTexture("_MainTex");
            }

            var lUp = cloneAnim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLow = cloneAnim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var rUp = cloneAnim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLow = cloneAnim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var spine = cloneAnim.GetBoneTransform(HumanBodyBones.Spine);
            var head = cloneAnim.GetBoneTransform(HumanBodyBones.Head);

            var restBones = new[] { lUp, lLow, rUp, rLow, spine, head };
            var restRot = new Quaternion[restBones.Length];
            for (var i = 0; i < restBones.Length; i++)
                if (restBones[i] != null) restRot[i] = restBones[i].localRotation;

            poseMeshes = new Mesh[4];
            var raw = new Mesh();
            for (var pose = 0; pose < 4; pose++)
            {
                for (var i = 0; i < restBones.Length; i++)
                    if (restBones[i] != null) restBones[i].localRotation = restRot[i];

                if (pose == 0)
                {
                    RotateBone(lUp, new Vector3(-115f, 0f, -20f));
                    RotateBone(lLow, new Vector3(-25f, 0f, 0f));
                    RotateBone(rUp, new Vector3(-110f, 0f, 20f));
                    RotateBone(rLow, new Vector3(-30f, 0f, 0f));
                    RotateBone(head, new Vector3(-8f, 6f, 0f));
                }
                else if (pose == 1)
                {
                    RotateBone(rUp, new Vector3(-135f, 0f, 18f));
                    RotateBone(rLow, new Vector3(-20f, 0f, 0f));
                    RotateBone(lUp, new Vector3(12f, 0f, -18f));
                    RotateBone(spine, new Vector3(8f, -10f, 0f));
                }
                else if (pose == 2)
                {
                    RotateBone(lUp, new Vector3(-130f, 0f, -18f));
                    RotateBone(lLow, new Vector3(-25f, 0f, 0f));
                    RotateBone(rUp, new Vector3(18f, 0f, 15f));
                    RotateBone(head, new Vector3(5f, -12f, 0f));
                }
                else
                {
                    RotateBone(lUp, new Vector3(-55f, 28f, -10f));
                    RotateBone(lLow, new Vector3(-65f, 0f, 0f));
                    RotateBone(rUp, new Vector3(-55f, -28f, 10f));
                    RotateBone(rLow, new Vector3(-65f, 0f, 0f));
                    RotateBone(spine, new Vector3(10f, 0f, 0f));
                }

                var mb = new ColosseumBuilder.MeshBuilder();
                for (var rIdx = 0; rIdx < renderers.Count; rIdx++)
                {
                    var smr = renderers[rIdx];
                    raw.Clear();
                    smr.BakeMesh(raw, false);
                    var toRoot = clone.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    var verts = raw.vertices;
                    var norms = raw.normals;
                    for (var v = 0; v < verts.Length; v++)
                    {
                        verts[v] = toRoot.MultiplyPoint3x4(verts[v]);
                        if (norms != null && v < norms.Length)
                            norms[v] = toRoot.MultiplyVector(norms[v]).normalized;
                    }
                    raw.vertices = verts;
                    if (norms != null && norms.Length == verts.Length) raw.normals = norms;
                    mb.AddBakedMesh(raw, Vector3.zero, Quaternion.identity, 1f);
                }
                poseMeshes[pose] = mb.ToMesh($"SpectatorPose_{pose}");
            }
            Destroy(raw);

            Destroy(clone);
            return true;
        }

        private static void RotateBone(Transform bone, Vector3 euler)
        {
            if (bone != null)
                bone.localRotation = bone.localRotation * Quaternion.Euler(euler);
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
            main.startColor = new Color(2.2f, 1.05f, 0.28f, 0.92f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = scale * 0.48f;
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
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.12f));

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _flameMat;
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            main.startColor = new Color(2.0f, 0.9f, 0.25f, 1f);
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
            psr.sharedMaterial = _emberMat;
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
            psr.sharedMaterial = _dustMat;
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
            psr.sharedMaterial = _sparkMat;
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
            psr.sharedMaterial = _emberMat;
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

        private Material CreateLitMaterial(Texture tex, Texture2D normalMap, Color color, float smoothness, float metallic)
        {
            var mat = new Material(_litShader);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (normalMap != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalMap);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.65f);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            _createdMaterials.Add(mat);
            return mat;
        }

        private Material CreateAdditiveParticleMaterial(Texture2D tex)
        {
            var mat = new Material(_particleShader);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            _createdMaterials.Add(mat);
            return mat;
        }

        private Material CreateAlphaParticleMaterial(Texture2D tex)
        {
            var mat = new Material(_particleShader);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            _createdMaterials.Add(mat);
            return mat;
        }

        private Texture2D CreateArenaSandTexture(int size, out float[] heightMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            heightMap = new float[size * size];
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var coarse = Mathf.PerlinNoise(x * 0.07f, y * 0.07f);
                    var fine = Mathf.PerlinNoise(x * 0.32f + 19f, y * 0.32f + 7f);
                    var grit = Mathf.PerlinNoise(x * 0.85f + 41f, y * 0.85f + 13f);
                    var h = 0.55f * coarse + 0.30f * fine + 0.15f * grit;
                    heightMap[y * size + x] = h;
                    var v = Mathf.Lerp(0.70f, 1.0f, h);
                    pixels[y * size + x] = new Color(v, v * 0.94f, v * 0.84f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateTravertineStoneTexture(int size, Color light, Color dark, out float[] heightMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            heightMap = new float[size * size];
            var pixels = new Color[size * size];
            var rows = 4;
            var cols = 2;
            var blockH = size / rows;
            var blockW = size / cols;

            for (var y = 0; y < size; y++)
            {
                var row = y / blockH;
                var yInBlock = y % blockH;
                var xShift = (row % 2) * (blockW / 2);
                for (var x = 0; x < size; x++)
                {
                    var xInBlock = (x + xShift) % blockW;
                    var mortar = yInBlock < 3 || xInBlock < 3;
                    var n = Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 11f);
                    var pore = Mathf.PerlinNoise(x * 0.45f + 29f, y * 0.20f + 5f);
                    var h = mortar ? 0.1f : 0.45f + 0.35f * n + 0.20f * pore;
                    heightMap[y * size + x] = h;
                    var c = Color.Lerp(dark, light, 0.72f * n + 0.28f * pore);
                    if (yInBlock >= blockH - 4 && yInBlock < blockH - 1) c *= 1.08f;
                    if (yInBlock >= 3 && yInBlock < 7) c *= 0.88f;
                    pixels[y * size + x] = mortar ? dark * 0.65f : c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateWoodTexture(int size, out float[] heightMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            heightMap = new float[size * size];
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var grain = Mathf.PerlinNoise(x * 0.08f, y * 0.55f);
                    var seam = (y % (size / 4)) < 2;
                    var h = seam ? 0.15f : 0.4f + 0.6f * grain;
                    heightMap[y * size + x] = h;
                    var v = Mathf.Lerp(0.62f, 1f, grain) * (seam ? 0.62f : 1f);
                    pixels[y * size + x] = new Color(v, v * 0.92f, v * 0.82f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateNormalMap(float[] heightMap, int size, float strength)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var yPrev = (y - 1 + size) % size;
                var yNext = (y + 1) % size;
                for (var x = 0; x < size; x++)
                {
                    var xPrev = (x - 1 + size) % size;
                    var xNext = (x + 1) % size;
                    var dx = (heightMap[y * size + xNext] - heightMap[y * size + xPrev]) * strength;
                    var dy = (heightMap[yNext * size + x] - heightMap[yPrev * size + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateSkyGradientTexture(int height)
        {
            var tex = new Texture2D(4, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var horizon = new Color(0.92f, 0.66f, 0.42f);
            var mid = new Color(0.54f, 0.58f, 0.72f);
            var zenith = new Color(0.18f, 0.28f, 0.48f);
            for (var y = 0; y < height; y++)
            {
                var t = y / (float)(height - 1);
                var c = t < 0.28f
                    ? Color.Lerp(horizon, mid, t / 0.28f)
                    : Color.Lerp(mid, zenith, Mathf.SmoothStep(0f, 1f, (t - 0.28f) / 0.72f));
                for (var x = 0; x < 4; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateCrowdPaletteTexture()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            var palette = new Color[]
            {
                new Color(0.64f, 0.16f, 0.14f),
                new Color(0.18f, 0.34f, 0.58f),
                new Color(0.76f, 0.58f, 0.22f),
                new Color(0.24f, 0.44f, 0.24f),
                new Color(0.78f, 0.72f, 0.60f),
                new Color(0.46f, 0.24f, 0.48f),
                new Color(0.66f, 0.34f, 0.16f),
                new Color(0.32f, 0.26f, 0.22f),
                new Color(0.88f, 0.70f, 0.56f),
                new Color(0.76f, 0.56f, 0.42f),
                new Color(0.58f, 0.40f, 0.28f),
                new Color(0.92f, 0.78f, 0.64f),
                new Color(0.18f, 0.12f, 0.09f),
                new Color(0.36f, 0.22f, 0.12f),
                new Color(0.62f, 0.46f, 0.22f),
                new Color(0.68f, 0.66f, 0.64f)
            };
            for (var i = 0; i < 16; i++)
                tex.SetPixel(i % 4, i / 4, palette[i]);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateFlameTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var ny = y / (float)(size - 1);
                var widthAtY = Mathf.Lerp(0.44f, 0.08f, Mathf.Pow(ny, 0.8f));
                for (var x = 0; x < size; x++)
                {
                    var nx = Mathf.Abs(x / (float)(size - 1) - 0.5f);
                    var sway = Mathf.Sin(ny * 6.28f) * 0.04f;
                    var dx = Mathf.Abs(nx + sway) / Mathf.Max(0.05f, widthAtY);
                    var vMask = Mathf.Sin(Mathf.Clamp01(ny) * Mathf.PI);
                    var a = Mathf.Clamp01(1f - dx) * vMask;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateGlowTexture(int size)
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
                    var a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateSpeckTexture(int size)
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
                    var a = Mathf.Clamp01((0.9f - d) * 3f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _createdTextures.Add(tex);
            return tex;
        }
    }
}
