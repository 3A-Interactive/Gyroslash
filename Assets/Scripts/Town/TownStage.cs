using System;
using System.Collections.Generic;
using Gyroslash.Round;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gyroslash.Town
{
    public enum TownView
    {
        Map,
        Inn,
        Smith,
        Oracle
    }

    /// <summary>
    /// Kasabanın 3B tarafı: maket, odalar, kamera, günün saati, insanlar. Arenadan uzakta durur ve yalnızca açıkken
    /// çalışır. Güneş ve sis arenayla ortak; açıkken her karede kasabanınki yazılır, kapanınca arena kendininkini geri yazar.
    /// </summary>
    public sealed class TownStage : MonoBehaviour
    {
        private static readonly Vector3 Home = new Vector3(600f, 0f, 0f);
        private static readonly Vector3 InnOffset = new Vector3(0f, -60f, 0f);
        private static readonly Vector3 SmithOffset = new Vector3(60f, -60f, 0f);
        private static readonly Vector3 OracleOffset = new Vector3(-60f, -60f, 0f);

        private struct Pose
        {
            public Vector3 Position;
            public Vector3 Target;
            public float Fov;
        }

        private sealed class Walker
        {
            public Transform Body;
            public Vector3[] Path;
            public float Distance;
            public float Speed;
        }

        private sealed class Flame
        {
            public Light Light;
            public float Intensity;
            public float Phase;
            public bool NightOnly;
        }

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Walker> _walkers = new List<Walker>();
        private readonly List<Flame> _flames = new List<Flame>();
        private readonly Dictionary<TownView, TownInteriorBuilder.Room> _rooms = new Dictionary<TownView, TownInteriorBuilder.Room>();
        private readonly List<Camera> _hiddenCameras = new List<Camera>();

        private TownPalette _palette;
        private Transform _root;
        private Transform _map;
        private Camera _camera;
        private Material _sky;
        private Light _sun;
        private TownPlace? _focus;
        private float _hour = 10f;
        private float _hourTarget = 10f;
        private float _hourSpeed = 2.5f;
        private float _hammer;
        private float _hammerTarget;
        private bool _hammering = true;
        private Vector3 _position;
        private Quaternion _rotation = Quaternion.identity;
        private float _fov;

        public List<TownMapBuilder.Site> Sites { get; private set; }
        public Camera Camera => _camera;
        public TownView View { get; private set; }
        /// <summary>Günün saati, 0-24.</summary>
        public float Hour => Mathf.Repeat(_hour, 24f);
        public bool IsTimeMoving => _hour < _hourTarget;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        public static TownStage Create(Transform parent)
        {
            var go = new GameObject("TownStage");
            go.transform.SetParent(parent, false);
            return go.AddComponent<TownStage>();
        }

        public void Open(float hour)
        {
            if (_root == null) Build();
            _root.gameObject.SetActive(true);
            _hour = _hourTarget = hour;
            HideOtherCameras();
            Show(TownView.Map);
            ApplyLight();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _root.gameObject.SetActive(false);
            foreach (var hidden in _hiddenCameras)
                if (hidden != null) hidden.enabled = true;
            _hiddenCameras.Clear();
            var arena = FindAnyObjectByType<ArenaEnvironment>();
            if (arena != null) arena.ReapplyTimeOfDay();
        }

        /// <summary>Görünümü hemen değiştirir; geçişi örten karartma ekranın işi.</summary>
        public void Show(TownView view)
        {
            View = view;
            _focus = null;
            _map.gameObject.SetActive(view == TownView.Map);
            foreach (var room in _rooms) room.Value.Root.gameObject.SetActive(room.Key == view);
            var pose = CurrentPose();
            _position = pose.Position;
            _rotation = Look(pose);
            _fov = pose.Fov;
            // Odaya girerken kısa bir yaklaşma olsun.
            if (view != TownView.Map) _position -= _rotation * Vector3.forward * 0.9f;
        }

        public List<Transform> Guests(TownView view) => _rooms[view].Guests;

        /// <summary>Haritada kamera bu binaya sokulur; null genel görünüme döner.</summary>
        public void Focus(TownPlace? place) => _focus = place;

        /// <summary>Saati ileri sarar (geriye gitmez, gerekirse ertesi güne geçer).</summary>
        public void AdvanceTo(float hour, float seconds)
        {
            _hour = Mathf.Repeat(_hour, 24f);
            _hourTarget = hour <= _hour ? hour + 24f : hour;
            _hourSpeed = (_hourTarget - _hour) / Mathf.Max(0.1f, seconds);
        }

        /// <summary>Demirci kendi kendine çalışsın mı? Çekiç oyununda kolu oyuncu yönetir.</summary>
        public void SetSmithWorking(bool working) => _hammering = working;

        /// <param name="raise">0: çekiç örste, 1: tepede.</param>
        public void SetHammer(float raise) => _hammerTarget = raise;

        private void Build()
        {
            _palette = new TownPalette();
            _root = new GameObject("TownRoot").transform;
            _root.SetParent(transform, false);
            _root.position = Home;
            _map = Child("Map", Vector3.zero);
            Sites = TownMapBuilder.Build(_map, _palette, _meshes);
            BuildSky();
            BuildWalkers();
            AddFlame(_map, TownMapBuilder.ForgeGlow + new Vector3(2f, 1f, -1f), 9f, 9f, false);
            AddFlame(_map, new Vector3(-12.5f, 2.6f, -3f), 12f, 12f, true);
            AddFlame(_map, new Vector3(0f, 3.4f, -4.5f), 16f, 14f, true);
            AddFlame(_map, new Vector3(0f, 3f, 9.5f), 13f, 12f, true);
            AddFlame(_map, TownMapBuilder.OracleGlow + new Vector3(0f, 0.6f, -1f), 7f, 8f, true, new Color(0.7f, 0.45f, 1f));
            Smoke(_map, TownMapBuilder.InnChimney, 0.9f);
            Smoke(_map, TownMapBuilder.SmithChimney, 1.2f);

            var inn = _rooms[TownView.Inn] = TownInteriorBuilder.Inn(Child("Inn", InnOffset), _palette, _meshes);
            AddFlame(inn.Root, new Vector3(-4.5f, 1.2f, 2.3f), 9f, 9f, false);
            AddFlame(inn.Root, new Vector3(-1.6f, 2.9f, 0.2f), 9f, 9f, false, new Color(1f, 0.72f, 0.42f));
            AddFlame(inn.Root, new Vector3(1.9f, 1.8f, 1.5f), 6f, 3f, false, new Color(1f, 0.72f, 0.42f));
            var smith = _rooms[TownView.Smith] = TownInteriorBuilder.Smith(Child("Smith", SmithOffset), _palette, _meshes);
            AddFlame(smith.Root, new Vector3(-3.9f, 2f, 1.9f), 10f, 13f, false, new Color(1f, 0.45f, 0.16f));
            AddFlame(smith.Root, new Vector3(-1.2f, 1.6f, -0.2f), 4f, 2.6f, false, new Color(1f, 0.45f, 0.16f));
            AddFlame(smith.Root, new Vector3(2.6f, 2.6f, 1.6f), 7f, 6f, false, new Color(1f, 0.75f, 0.48f));
            var oracle = _rooms[TownView.Oracle] = TownInteriorBuilder.Oracle(Child("Oracle", OracleOffset), _palette, _meshes);
            AddFlame(oracle.Root, new Vector3(-1.3f, 1.35f, -0.35f), 5f, 5f, false, new Color(0.66f, 0.45f, 1f));
            AddFlame(oracle.Root, new Vector3(-3.2f, 2.3f, 1.2f), 7f, 3.5f, false);
            AddFlame(oracle.Root, new Vector3(2.2f, 2.1f, 1.8f), 7f, 6f, false);

            BuildCamera();
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional) _sun = light;
        }

        private Transform Child(string name, Vector3 offset)
        {
            var child = new GameObject(name).transform;
            child.SetParent(_root, false);
            child.localPosition = offset;
            return child;
        }

        private void BuildSky()
        {
            _sky = _palette.Copy("Sky");
            var mesh = ColosseumBuilder.BuildSkyDome();
            _meshes.Add(mesh);
            var go = new GameObject("Sky");
            go.transform.SetParent(_map, false);
            go.transform.localPosition = new Vector3(0f, -4f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _sky;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildCamera()
        {
            var go = new GameObject("TownCamera");
            go.transform.SetParent(_root, false);
            _camera = go.AddComponent<Camera>();
            _camera.depth = 50f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 260f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.02f, 0.015f, 0.01f);
            _camera.allowHDR = true;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }

        private void BuildWalkers()
        {
            var tunics = new[] { "Red", "Blue", "Linen", "GrassDark", "Purple", "PlasterWarm", "Leather", "Gold" };
            for (var i = 0; i < 9; i++)
            {
                var kit = new TownKit();
                kit.At(0f, 0f, 0f);
                kit.Person(new TownPerson
                {
                    Tunic = tunics[i % tunics.Length],
                    Skin = i % 3 == 1 ? "SkinDark" : "Skin",
                    Hair = i % 4 == 2 ? "HairGrey" : i % 4 == 3 ? "HairRed" : "Hair",
                    Beard = i % 3 == 0,
                    Hood = i == 4,
                    Wide = i % 5 == 1
                });
                var body = kit.Build(_map, $"Villager_{i}", _palette, _meshes).transform;
                body.localScale = Vector3.one * 0.95f;
                _walkers.Add(new Walker { Body = body, Path = TownMapBuilder.Walks[i % TownMapBuilder.Walks.Length], Distance = i * 7.3f, Speed = 0.75f + i % 4 * 0.16f });
            }
        }

        private void AddFlame(Transform parent, Vector3 at, float range, float intensity, bool nightOnly, Color? color = null)
        {
            var go = new GameObject("TownLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var point = go.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = color ?? new Color(1f, 0.58f, 0.26f);
            point.range = range;
            point.intensity = intensity;
            point.shadows = LightShadows.None;
            _flames.Add(new Flame { Light = point, Intensity = intensity, Phase = _flames.Count * 1.9f, NightOnly = nightOnly });
        }

        private void Smoke(Transform parent, Vector3 at, float scale)
        {
            var go = new GameObject("ChimneySmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = 0.8f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f * scale, 1.1f * scale);
            main.startColor = new Color(0.75f, 0.72f, 0.70f, 0.32f);
            main.maxParticles = 40;
            main.prewarm = true;
            main.loop = true;
            var emission = ps.emission;
            emission.rateOverTime = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var wind = ps.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = 0.45f;
            wind.y = 0f;
            wind.z = 0f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = _palette.Get("Dust");
            ps.Play();
        }

        /// <summary>Kapatılır, yalnızca maskesi sıfırlanmaz: boş çizen kamera da gölge, SSAO ve kenar yumuşatma bedeli öder.</summary>
        private void HideOtherCameras()
        {
            foreach (var other in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (other == _camera || !other.enabled || _hiddenCameras.Contains(other)) continue;
                _hiddenCameras.Add(other);
                other.enabled = false;
            }
        }

        private void OnDestroy()
        {
            Close();
            foreach (var mesh in _meshes)
                if (mesh != null) Destroy(mesh);
            _palette?.Dispose();
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            var dt = Time.unscaledDeltaTime;
            if (_hour < _hourTarget) _hour = Mathf.Min(_hourTarget, _hour + _hourSpeed * dt);
            ApplyLight();
            MoveCamera(dt);
            if (View == TownView.Map) MoveWalkers(dt);
            else MoveHost(dt);
        }

        private Pose CurrentPose()
        {
            switch (View)
            {
                case TownView.Inn:
                    return new Pose { Position = InnOffset + new Vector3(0.45f, 2.05f, -4.3f), Target = InnOffset + new Vector3(0.75f, 1.45f, 2.5f), Fov = 50f };
                case TownView.Smith:
                    return new Pose { Position = SmithOffset + new Vector3(-0.2f, 1.95f, -4.3f), Target = SmithOffset + new Vector3(0.1f, 1.4f, 2.5f), Fov = 50f };
                case TownView.Oracle:
                    return new Pose { Position = OracleOffset + new Vector3(-0.4f, 1.85f, -4f), Target = OracleOffset + new Vector3(0.2f, 1.3f, 1.5f), Fov = 46f };
            }
            var pose = new Pose { Position = new Vector3(0f, 21f, -38f), Target = new Vector3(0f, 1.6f, 1.5f), Fov = 38f };
            if (_focus == null) return pose;
            foreach (var site in Sites)
            {
                if (site.Place != _focus) continue;
                var at = site.Root.localPosition + site.Bounds.center;
                pose.Target = Vector3.Lerp(pose.Target, at, 0.9f);
                pose.Position = Vector3.Lerp(pose.Position, at, 0.5f);
            }
            return pose;
        }

        private static Quaternion Look(Pose pose) => Quaternion.LookRotation(pose.Target - pose.Position);

        private void MoveCamera(float dt)
        {
            var pose = CurrentPose();
            var k = 1f - Mathf.Exp(-(View == TownView.Map ? 3.2f : 2.2f) * dt);
            _position = Vector3.Lerp(_position, pose.Position, k);
            _rotation = Quaternion.Slerp(_rotation, Look(pose), k);
            _fov = Mathf.Lerp(_fov, pose.Fov, k);
            // Durağan resim gibi kalmasın: çok hafif bir salınım.
            var t = Time.unscaledTime;
            var sway = View == TownView.Map ? 0.35f : 0.035f;
            _camera.transform.localPosition = _position + _rotation * new Vector3(Mathf.Sin(t * 0.31f) * sway, Mathf.Sin(t * 0.23f) * sway * 0.6f, 0f);
            _camera.transform.localRotation = _rotation;
            _camera.fieldOfView = _fov;
        }

        private void MoveWalkers(float dt)
        {
            // Gece sokakta az kişi kalır.
            var awake = Mathf.RoundToInt(Mathf.Lerp(_walkers.Count, 2f, Night()));
            for (var i = 0; i < _walkers.Count; i++)
            {
                var walker = _walkers[i];
                walker.Body.gameObject.SetActive(i < awake);
                walker.Distance += walker.Speed * dt;
                var path = walker.Path;
                var total = 0f;
                for (var s = 0; s < path.Length; s++) total += Vector3.Distance(path[s], path[(s + 1) % path.Length]);
                var left = Mathf.Repeat(walker.Distance, total);
                for (var s = 0; s < path.Length; s++)
                {
                    var from = path[s];
                    var to = path[(s + 1) % path.Length];
                    var length = Vector3.Distance(from, to);
                    if (left > length)
                    {
                        left -= length;
                        continue;
                    }
                    var step = walker.Distance * 4.2f;
                    var forward = (to - from) / length;
                    var lane = Vector3.Cross(Vector3.up, forward) * ((i % 3 - 1) * 0.45f);
                    walker.Body.localPosition = from + forward * left + lane + Vector3.up * (0.08f + 0.05f * Mathf.Abs(Mathf.Sin(step)));
                    // Modelin yüzü -Z'ye bakar.
                    var turn = Quaternion.LookRotation(-forward) * Quaternion.Euler(0f, 0f, 3.5f * Mathf.Sin(step));
                    walker.Body.localRotation = Quaternion.Slerp(walker.Body.localRotation, turn, 1f - Mathf.Exp(-6f * dt));
                    break;
                }
            }
        }

        private void MoveHost(float dt)
        {
            if (!_rooms.TryGetValue(View, out var room)) return;
            var t = Time.unscaledTime;
            if (room.Host != null)
                room.Host.localRotation = Quaternion.Euler(1.6f * Mathf.Sin(t * 1.1f), 5f * Mathf.Sin(t * 0.47f), 1.2f * Mathf.Sin(t * 0.8f));
            for (var i = 0; i < room.Guests.Count; i++)
            {
                var guest = room.Guests[i];
                var euler = guest.localEulerAngles;
                guest.localRotation = Quaternion.Euler(3f * Mathf.Sin(t * (0.7f + i * 0.13f) + i), euler.y, 2f * Mathf.Sin(t * 0.9f + i * 2f));
            }
            if (room.HammerArm == null) return;
            if (_hammering)
            {
                // Yavaş kaldır, hızlı indir.
                var beat = Mathf.Repeat(t * 0.75f, 1f);
                _hammerTarget = beat < 0.7f ? Mathf.SmoothStep(0f, 1f, beat / 0.7f) : Mathf.Clamp01(1f - (beat - 0.7f) / 0.09f);
            }
            _hammer = Mathf.Lerp(_hammer, _hammerTarget, 1f - Mathf.Exp(-34f * dt));
            room.HammerArm.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 56f, _hammer), 0f, 0f);
        }

        /// <summary>0: gündüz, 1: gece.</summary>
        private float Night()
        {
            var h = Hour;
            return h < 12f ? 1f - Mathf.InverseLerp(5.2f, 7.4f, h) : Mathf.InverseLerp(17.6f, 20.2f, h);
        }

        private static readonly ArenaTimeOfDay Morning = MakeMorning();

        private static ArenaTimeOfDay MakeMorning()
        {
            var day = ArenaTimeOfDay.Golden;
            day.sun = new Color(1f, 0.80f, 0.58f);
            day.sunIntensity = 1.3f;
            day.sunAngles = new Vector3(26f, 58f, 0f);
            day.ambientSky = new Color(0.46f, 0.50f, 0.62f);
            day.fog = new Color(0.86f, 0.72f, 0.62f);
            day.skyTint = new Color(1f, 0.86f, 0.80f);
            return day;
        }

        private static ArenaTimeOfDay Daylight(float h)
        {
            if (h < 4.5f) return ArenaTimeOfDay.Night;
            if (h < 7f) return ArenaTimeOfDay.Lerp(ArenaTimeOfDay.Night, Morning, (h - 4.5f) / 2.5f);
            if (h < 11f) return ArenaTimeOfDay.Lerp(Morning, ArenaTimeOfDay.Noon, (h - 7f) / 4f);
            if (h < 14f) return ArenaTimeOfDay.Noon;
            if (h < 17f) return ArenaTimeOfDay.Lerp(ArenaTimeOfDay.Noon, ArenaTimeOfDay.Golden, (h - 14f) / 3f);
            if (h < 19f) return ArenaTimeOfDay.Lerp(ArenaTimeOfDay.Golden, ArenaTimeOfDay.Dusk, (h - 17f) / 2f);
            if (h < 21f) return ArenaTimeOfDay.Lerp(ArenaTimeOfDay.Dusk, ArenaTimeOfDay.Night, (h - 19f) / 2f);
            return ArenaTimeOfDay.Night;
        }

        private void ApplyLight()
        {
            var inside = View != TownView.Map;
            var day = Daylight(Hour);
            var night = Night();
            if (_sun != null)
            {
                _sun.color = day.sun;
                _sun.intensity = inside ? 0f : day.sunIntensity;
                _sun.transform.rotation = Quaternion.Euler(day.sunAngles);
            }
            var dim = inside ? 0.62f : 1f;
            RenderSettings.ambientSkyColor = inside ? new Color(0.30f, 0.25f, 0.22f) * dim : day.ambientSky;
            RenderSettings.ambientEquatorColor = inside ? new Color(0.34f, 0.25f, 0.19f) * dim : day.ambientEquator;
            RenderSettings.ambientGroundColor = inside ? new Color(0.20f, 0.14f, 0.10f) * dim : day.ambientGround;
            RenderSettings.fogColor = day.fog;
            RenderSettings.fogDensity = inside ? 0f : 0.0048f + 0.0012f * night;
            if (_sky != null) _sky.SetColor("_BaseColor", day.skyTint);
            _palette.SetGlow("Window", Mathf.Lerp(0.05f, 1.25f, inside ? 1f : night));

            var t = Time.unscaledTime * 9f;
            foreach (var flame in _flames)
            {
                var flicker = 1f + 0.10f * Mathf.Sin(t + flame.Phase) + 0.06f * Mathf.Cos(t * 1.57f + flame.Phase * 1.6f);
                flame.Light.intensity = flame.Intensity * flicker * (flame.NightOnly ? night : 1f);
            }
        }
    }
}
