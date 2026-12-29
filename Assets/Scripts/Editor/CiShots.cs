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
            if (EditorApplication.timeSinceStartup > 1900) { Debug.Log("CIK süre doldu"); EditorApplication.Exit(1); return; }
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
            var qte = Find<QteRunner>();
            var brain = Find<EnemyCombatTelegraph>();
            var visual = Find<EnemyVisual>();
            foreach (var boss in new[] { false, true })
                for (var kind = 1; kind <= 5; kind++)
                {
                    StorySession.StartNew();
                    var tag = (boss ? "patron" : "tip") + kind;
                    var fight = new FightDefinition("deneme", "Deneme", "", 10, (EnemyKind)kind);
                    typeof(FightDefinition).GetProperty("IsBoss").SetValue(fight, boss);
                    if (boss) typeof(FightDefinition).GetProperty("EnemyName").SetValue(fight, new[] { "", "Efendi Brutus", "Demir Drusus", "Maskeli Cellat", "Kızıl Nerva", "Kasap Varro" }[kind]);
                    // Çekim kasabayı atlıyor, menüyü elle kapat.
                    foreach (var menu in UnityEngine.Object.FindObjectsByType<Gyroslash.Round.MainMenu>())
                    {
                        typeof(Gyroslash.Round.MainMenu).GetProperty("IsOpen").SetValue(menu, false);
                        ((GameObject)Get(menu, "_root"))?.SetActive(false);
                    }
                    typeof(GameFlow).GetProperty("CurrentFight").SetValue(flow, fight);
                    Call(flow, "LeaveTownFor", FlowState.Fight, (Action)(() => Call(flow, "BeginFight")));
                    yield return 60;
                    for (var i = 0; i < 3000 && round.Model.State != RoundState.Running; i++) yield return 1;
                    Debug.Log($"CIK {tag} model={visual.Model?.name} tarz={brain.Kind} patron={brain.BossRound} durum={round.Model.State}");
                    var shot = false;
                    var prompts = 0;
                    var open = false;
                    for (var i = 0; i < (boss ? 120 : 150); i++)
                    {
                        if (qte.IsOpen && !open) prompts++;
                        open = qte.IsOpen;
                        if (open && !shot && qte.Progress > 0.55f)
                        {
                            shot = true;
                            Debug.Log($"CIK {tag} ok={qte.Angle} yan={brain.StrikeSide} {qte.Label}");
                            var hud = Find<Gyroslash.Round.RoundHud>();
                            var group = (CanvasGroup)Get(hud, "_contentGroup");
                            var rect = (RectTransform)Get(hud, "_guideRoot");
                            var canvas = hud.GetComponentInChildren<Canvas>(true);
                            Debug.Log($"CIK hud açık={hud.isActiveAndEnabled} alfa={group.alpha} ok alfa={((CanvasGroup)Get(hud, "_guideGroup")).alpha} aktif={rect.gameObject.activeInHierarchy} yer={rect.position} kamera={canvas.worldCamera} kip={canvas.renderMode} kök={canvas.isRootCanvas} açık={canvas.enabled} ölçek={canvas.transform.localScale} katman={canvas.gameObject.layer} udt={Time.unscaledDeltaTime}");
                            group.alpha = 1f;
                            Shot(tag + "_ok", 1920, 1080, 90);
                        }
                        // ilk vuruş insin, sonrakileri oyuncu karşılasın
                        if (open && prompts > 1 && qte.Progress > 0.7f) Call(brain, "OnPromptCut", QteKind.Attack, qte.Angle, (long)i);
                        if (i > (boss ? 60 : 0)) Film();
                        yield return 0;
                    }
                    if (kind == 2)
                    {
                        brain.Guard.Drain(9999f);
                        Call(brain, "OpenGuard");
                        round.AnnounceGuardBreak();
                        for (var i = 0; i < 16; i++) { Film(); yield return 0; }
                        Shot(tag + "_gard", 1920, 1080, 90);
                    }
                    if (!boss && kind == 5)
                        for (var i = 0; i < 50; i++) { Find<EnemyPose>().enabled = false; visual.KnockOut(i / 30f, false); Film(); yield return 0; }
                    Find<EnemyPose>().enabled = true;
                    flow.ReturnToMenu();
                    yield return 40;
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
