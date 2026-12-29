// GEÇİCİ: asset'leri CI'da bağlar ve oyundan kare alır. Birleştirmeden önce silinir.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Round;
using Gyroslash.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gyroslash.EditorTools
{
    [InitializeOnLoad]
    public static class CiShots
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        const string Out = "CiOut";
        static IEnumerator<int> _run;
        static int _wait, _ticks;
        static readonly Dictionary<Camera, int> Masks = new Dictionary<Camera, int>();

        static CiShots()
        {
            if (!SessionState.GetBool("CiShots", false)) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            AssetSceneSetup.Setup();
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Check();
            SessionState.SetBool("CiShots", true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Check()
        {
            var v = UnityEngine.Object.FindAnyObjectByType<EnemyVisual>();
            foreach (var m in v.GetComponentsInChildren<EnemyModel>(true))
            {
                Debug.Log($"CIK model {m.name} tip={m.kind} vuruş={m.moves.strikes.Length} bekle={m.moves.idle.length:F2} döngü={m.moves.idle.isLooping} dip={m.moves.knockOutKnees}");
                foreach (var t in m.GetComponentsInChildren<Transform>(true))
                    if (t.name is "Rig" or "Hips" or "Head" or "RightHand" or "LeftHand" or "WeaponTip" or "Shields" or "Sword")
                        Debug.Log($"CIK {t.name} {v.transform.InverseTransformPoint(t.position):F3} ölçek {t.lossyScale:F3}");
                Debug.Log("CIK normal " + string.Join(",", m.normalOnly.Select(x => x.name)) + " patron " + string.Join(",", m.bossOnly.Select(x => x.name)));
            }
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.timeSinceStartup > 400) EditorApplication.Exit(1);
                return;
            }
            // Ekran kartı yok: kareler sadece Shot içinde çizilsin.
            foreach (var c in Camera.allCameras) if (c.cullingMask != 0) { Masks[c] = c.cullingMask; c.cullingMask = 0; }
            _ticks++;
            if (_ticks % 100 == 0) Debug.Log($"CIK tik {_ticks} {EditorApplication.timeSinceStartup:F0} sn");
            if (EditorApplication.timeSinceStartup > 1500) { Debug.Log("CIK süre doldu"); EditorApplication.Exit(1); return; }
            if (_wait-- > 0) return;
            _run ??= Script();
            try
            {
                if (_run.MoveNext()) { _wait = _run.Current; return; }
                Debug.Log("CIK bitti");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static object Get(object o, string f) => o.GetType().GetField(f, Any).GetValue(o);
        static void Set(object o, string f, object v) => o.GetType().GetField(f, Any).SetValue(o, v);
        static object Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, Any).Invoke(o, a);
        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();

        static IEnumerator<int> Script()
        {
            Time.captureFramerate = 30;
            yield return 60;
            var flow = Find<GameFlow>();
            var round = Find<RoundManager>();
            StorySession.StartNew();
            foreach (var boss in new[] { false, true })
            {
                var name = boss ? "patron" : "savasci";
                var fight = new FightDefinition("deneme", "Kapıdaki Adam", "", 10, EnemyKind.Warrior);
                typeof(FightDefinition).GetProperty("IsBoss").SetValue(fight, boss);
                typeof(GameFlow).GetProperty("CurrentFight").SetValue(flow, fight);
                Call(flow, "LeaveTownFor", FlowState.Fight, (Action)(() => Call(flow, "BeginFight")));
                yield return 90;
                for (var i = 0; i < 400 && round.Model.State != RoundState.Running; i++) yield return 1;
                var pose = Find<EnemyPose>();
                var visual = Find<EnemyVisual>();
                Debug.Log($"CIK {name} model={visual.Model?.name} poz={pose.enabled}");
                if (!boss)
                    for (var i = 0; i < 200; i++) { Film(); yield return 0; }
                pose.enabled = false;
                var brain = Find<EnemyCombatTelegraph>();
                brain.enabled = false;
                for (var i = 0; i < 30; i++) yield return 1;
                Shot(name + "_bekle");
                foreach (var side in boss ? new[] { 180f } : new[] { 180f, 0f, 90f, 35f, 215f, 270f })
                    for (var i = 0; i < 58; i++)
                    {
                        visual.Attack(side, i / 30f, 1f);
                        if (!boss) Film();
                        if (i is 22 or 28 or 31) Shot($"{name}_v{side}_{i}", 640, 360, 80);
                        yield return 1;
                    }
                for (var i = 0; i < 42; i++) { visual.Stagger(i / 30f, 1.5f); if (!boss) Film(); if (i == 15) Shot(name + "_sendele", 640, 360, 80); yield return 1; }
                for (var i = 0; i < 50; i++) { visual.Daze(i / 30f); if (!boss) Film(); yield return 1; }
                Shot(name + "_diz", 640, 360, 80);
                for (var i = 0; i < 50; i++) { visual.KnockOut(i / 30f, true); if (!boss) Film(); yield return 1; }
                Shot(name + "_dus", 640, 360, 80);
                pose.enabled = true;
                brain.enabled = true;
                flow.ReturnToMenu();
                yield return 10;
            }
        }

        static int _film;
        static void Film()
        {
            if (_film % 2 == 0) Shot($"f{_film / 2:0000}", 640, 360, 92);
            _film++;
        }

        static void Shot(string name, int w = 1280, int h = 720, int q = 88)
        {
            var cam = Camera.main != null ? Camera.main : Camera.allCameras[0];
            if (Masks.TryGetValue(cam, out var mask)) cam.cullingMask = mask;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.02f;
                }
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"{Out}/{name}.jpg", tex.EncodeToJPG(q));
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }
    }
}
