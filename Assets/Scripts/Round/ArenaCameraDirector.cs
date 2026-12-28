using System;
using System.Collections.Generic;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    public sealed class ArenaCameraDirector : MonoBehaviour
    {
        private enum State
        {
            InCombat,
            Orbiting,
            Descending,
            Ascending
        }

        private readonly List<Renderer> _swordRenderers = new List<Renderer>();

        private Camera _combatCamera;
        private Camera _menuCamera;
        private Vector3 _arenaCenter;
        private Quaternion _arenaRot = Quaternion.identity;

        private State _state = State.InCombat;
        private Vector3 _fromPos;
        private Quaternion _fromRot = Quaternion.identity;
        private float _fromFov = 60f;
        private float _elapsed;
        private float _duration = 1.75f;
        private Action _onDescentComplete;
        private bool _swordVisible = true;
        private bool _initialized;

        public static ArenaCameraDirector Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<ArenaCameraDirector>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<ArenaCameraDirector>() : null;
        }

        private void Start()
        {
            EnsureInitialized();
            if (_initialized && FindAnyObjectByType<MainMenu>() != null && _state == State.InCombat)
                EnterOrbitImmediate();
        }

        private void Update()
        {
            if (!_initialized || _menuCamera == null || _combatCamera == null) return;
            // Menü kamerası ekranın tamamını örter; dövüş kamerası altında boşuna çizmesin.
            _combatCamera.enabled = !_menuCamera.gameObject.activeSelf;

            if (_state == State.Orbiting)
            {
                ComputeOrbitPose(Time.unscaledTime, out var pos, out var rot);
                _menuCamera.transform.position = pos;
                _menuCamera.transform.rotation = rot;
                _menuCamera.fieldOfView = 54f;
                return;
            }

            if (_state == State.Descending)
            {
                _elapsed += Time.unscaledDeltaTime;
                var u = Mathf.Clamp01(_elapsed / _duration);
                var s = u * u * u * (u * (u * 6f - 15f) + 10f);

                var p0 = _fromPos;
                var p2 = _combatCamera.transform.position;
                var p1 = Vector3.Lerp(p0, p2, 0.52f) + Vector3.up * 1.85f;
                var inv = 1f - s;
                _menuCamera.transform.position = inv * inv * p0 + 2f * inv * s * p1 + s * s * p2;
                _menuCamera.transform.rotation = Quaternion.Slerp(_fromRot, _combatCamera.transform.rotation, s);
                _menuCamera.fieldOfView = Mathf.Lerp(_fromFov, _combatCamera.fieldOfView, s);

                if (u >= 0.85f) SetSwordVisible(true);

                if (u >= 1f)
                {
                    _state = State.InCombat;
                    _menuCamera.gameObject.SetActive(false);
                    _combatCamera.enabled = true;
                    SetSwordVisible(true);
                    var callback = _onDescentComplete;
                    _onDescentComplete = null;
                    callback?.Invoke();
                }
                return;
            }

            if (_state == State.Ascending)
            {
                _elapsed += Time.unscaledDeltaTime;
                var u = Mathf.Clamp01(_elapsed / _duration);
                var s = u * u * u * (u * (u * 6f - 15f) + 10f);

                ComputeOrbitPose(Time.unscaledTime, out var targetPos, out var targetRot);
                _menuCamera.transform.position = Vector3.Lerp(_fromPos, targetPos, s);
                _menuCamera.transform.rotation = Quaternion.Slerp(_fromRot, targetRot, s);
                _menuCamera.fieldOfView = Mathf.Lerp(_fromFov, 54f, s);

                if (u >= 1f)
                    _state = State.Orbiting;
            }
        }

        private void OnDisable()
        {
            if (_combatCamera != null) _combatCamera.enabled = true;
            SetSwordVisible(true);
        }

        private void OnDestroy()
        {
            SetSwordVisible(true);
            if (_menuCamera != null) Destroy(_menuCamera.gameObject);
        }

        public void EnterOrbitImmediate()
        {
            EnsureInitialized();
            if (!_initialized || _menuCamera == null) return;
            _state = State.Orbiting;
            SetSwordVisible(false);
            _menuCamera.gameObject.SetActive(true);
            ComputeOrbitPose(Time.unscaledTime, out var pos, out var rot);
            _menuCamera.transform.position = pos;
            _menuCamera.transform.rotation = rot;
            _menuCamera.fieldOfView = 54f;
        }

        public void BeginDescent(Action onComplete)
        {
            EnsureInitialized();
            if (!_initialized || _menuCamera == null || _combatCamera == null)
            {
                onComplete?.Invoke();
                return;
            }

            _onDescentComplete = onComplete;
            _menuCamera.gameObject.SetActive(true);
            _fromPos = _menuCamera.transform.position;
            _fromRot = _menuCamera.transform.rotation;
            _fromFov = _menuCamera.fieldOfView;
            _elapsed = 0f;
            _duration = 1.75f;
            _state = State.Descending;
        }

        public void ReturnToOrbit()
        {
            EnsureInitialized();
            if (!_initialized || _menuCamera == null || _combatCamera == null) return;

            _onDescentComplete = null;
            SetSwordVisible(false);
            _menuCamera.gameObject.SetActive(true);
            _fromPos = _combatCamera.transform.position;
            _fromRot = _combatCamera.transform.rotation;
            _fromFov = _combatCamera.fieldOfView;
            _elapsed = 0f;
            _duration = 1.15f;
            _state = State.Ascending;
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _combatCamera = Camera.main;
            if (_combatCamera == null) return;

            var cam = _combatCamera.transform;
            var flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            var groundY = cam.position.y - 1.6f;
            _arenaCenter = new Vector3(cam.position.x, groundY, cam.position.z) + flatForward * 1.4f;
            _arenaRot = Quaternion.LookRotation(flatForward, Vector3.up);

            CacheSwordRenderers();
            CreateMenuCamera();
            _initialized = true;
        }

        private void ComputeOrbitPose(float t, out Vector3 worldPos, out Quaternion worldRot)
        {
            var angleDeg = Mathf.Sin(t * 0.16f) * 20f - 34f;
            var rad = angleDeg * Mathf.Deg2Rad;
            var radius = 12.2f;
            var height = 7.4f + Mathf.Sin(t * 0.27f) * 0.35f;
            var localPos = new Vector3(Mathf.Sin(rad) * radius, height, -Mathf.Cos(rad) * radius);
            var lookTarget = _arenaCenter + _arenaRot * new Vector3(-1.35f, 1.35f, 0.9f);
            worldPos = _arenaCenter + _arenaRot * localPos;
            worldRot = Quaternion.LookRotation((lookTarget - worldPos).normalized, Vector3.up);
        }

        private void CacheSwordRenderers()
        {
            _swordRenderers.Clear();
            var sword = FindAnyObjectByType<SwordController>();
            if (sword == null) return;
            foreach (var r in sword.GetComponentsInChildren<Renderer>(true))
            {
                if (r.enabled) _swordRenderers.Add(r);
            }
        }

        private void CreateMenuCamera()
        {
            var go = new GameObject("MenuCamera");
            go.transform.SetParent(transform, false);
            _menuCamera = go.AddComponent<Camera>();
            _menuCamera.CopyFrom(_combatCamera);
            _menuCamera.depth = _combatCamera.depth + 10f;
            _menuCamera.allowMSAA = true;
            _menuCamera.allowHDR = true;
            _menuCamera.clearFlags = CameraClearFlags.SolidColor;
            _menuCamera.backgroundColor = new Color(0.55f, 0.44f, 0.35f);
            go.SetActive(false);
        }

        private void SetSwordVisible(bool visible)
        {
            if (_swordVisible == visible) return;
            _swordVisible = visible;
            for (var i = 0; i < _swordRenderers.Count; i++)
            {
                if (_swordRenderers[i] != null)
                    _swordRenderers[i].enabled = visible;
            }
        }
    }
}
