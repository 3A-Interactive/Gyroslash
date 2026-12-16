using Gyroslash.Combat;
using Gyroslash.Phone;
using Gyroslash.Round;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gyroslash.EditorTools
{
    /// <summary>
    /// Menü: Gyroslash → Telefon Test Sahnesini Kur
    /// Açık sahneye telefon + saldırı sistemini, basit bir kılıç ve bir deneme düşmanı ekler.
    /// Tekrar çalıştırmak güvenli: olan parçaya dokunmaz, sadece eksikleri ekler (eski sahneyi yükseltmek için de bu).
    /// Her şey Undo ile geri alınabilir (Ctrl+Z).
    ///
    /// Oluşturduğu yapı:
    ///   PhoneSystems     (PhoneReceiver + FakePhone + PhoneDebugHud + AttackDetector + EnemyDefenseLink + CombatDebugView)
    ///   Main Camera
    ///     └ SwordPivot   (SwordController + SwordContact + kinematik Rigidbody; el gibi, ekranın sağ altında)
    ///         ├ Hilt     (kabza, collider yok)
    ///         └ Blade    (bıçak, +Z yönünde, trigger collider)
    ///   TestEnemy        (kapsül + SwordTarget; Latif'in gerçek düşmanı gelince silinir)
    /// </summary>
    public static class PhoneTestSceneSetup
    {
        [MenuItem("Gyroslash/Telefon Test Sahnesini Kur")]
        public static void Setup()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 1.6f, 0f);
                Undo.RegisterCreatedObjectUndo(camGo, "Kamera");
            }

            // --- Telefon + saldırı sistemleri ---
            var receiver = Object.FindAnyObjectByType<PhoneReceiver>();
            GameObject systems;
            if (receiver == null)
            {
                systems = new GameObject("PhoneSystems");
                Undo.RegisterCreatedObjectUndo(systems, "PhoneSystems");
                receiver = systems.AddComponent<PhoneReceiver>();
            }
            else
            {
                systems = receiver.gameObject;
            }
            var hud = GetOrAdd<PhoneDebugHud>(systems);
            var fakePhone = GetOrAdd<FakePhone>(systems);
            var detector = GetOrAdd<AttackDetector>(systems);
            var defense = GetOrAdd<EnemyDefenseLink>(systems);
            var debugView = GetOrAdd<CombatDebugView>(systems);
            GetOrAdd<RoundManager>(systems);
            GetOrAdd<RoundHud>(systems);
            GetOrAdd<PauseMenu>(systems);
            GetOrAdd<RoundAudio>(systems);
            GetOrAdd<CombatInputGate>(systems);
            GetOrAdd<ArenaCameraDirector>(systems);
            GetOrAdd<SwingJudge>(systems);
            GetOrAdd<SwordSlashFx>(systems);
            GetOrAdd<MainMenu>(systems);
            GetOrAdd<ArenaEnvironment>(systems);
            GetOrAdd<EnemyCombatTelegraph>(systems);

            // --- Kılıç ---
            var sword = Object.FindAnyObjectByType<SwordController>();
            if (sword == null)
            {
                var pivotGo = new GameObject("SwordPivot");
                Undo.RegisterCreatedObjectUndo(pivotGo, "SwordPivot");
                pivotGo.transform.SetParent(camera.transform, false);
                pivotGo.transform.localPosition = new Vector3(0.35f, -0.35f, 0.6f);
                sword = pivotGo.AddComponent<SwordController>();
                sword.receiver = receiver;
                sword.reference = camera.transform;

                CreatePart("Hilt", pivotGo.transform, Vector3.zero, new Vector3(0.05f, 0.05f, 0.2f), new Color(0.35f, 0.2f, 0.1f), false);
                CreatePart("Blade", pivotGo.transform, new Vector3(0f, 0f, 0.55f), new Vector3(0.03f, 0.08f, 0.9f), new Color(0.8f, 0.85f, 0.9f), true);
            }
            var pivot = sword.gameObject;

            // Eski sahnede bıçağın collider'ı silinmişti: geri ekle.
            var blade = pivot.transform.Find("Blade");
            if (blade != null && blade.GetComponent<Collider>() == null)
            {
                var col = Undo.AddComponent<BoxCollider>(blade.gameObject);
                col.isTrigger = true;
            }

            // Trigger olayları için kinematik Rigidbody (kılıcı fizik değil biz döndürüyoruz).
            var rb = GetOrAdd<Rigidbody>(pivot);
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var contact = GetOrAdd<SwordContact>(pivot);

            // --- Bağlantılar ---
            hud.receiver = receiver;
            hud.sword = sword;
            hud.fakePhone = fakePhone;
            hud.detector = detector;
            hud.defense = defense;
            fakePhone.receiver = receiver;
            detector.sword = sword;
            contact.detector = detector;
            defense.detector = detector;
            defense.contact = contact;
            debugView.detector = detector;
            debugView.contact = contact;
            debugView.defense = defense;

            // --- Deneme düşmanı ---
            if (Object.FindAnyObjectByType<SwordTarget>() == null)
            {
                var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                enemy.name = "TestEnemy";
                Undo.RegisterCreatedObjectUndo(enemy, "TestEnemy");
                // Kameranın ~1.5 m önü: kılıç savrulunca içinden geçecek kadar yakın.
                var cam = camera.transform;
                var flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
                enemy.transform.position = new Vector3(cam.position.x, cam.position.y - 0.6f, cam.position.z) + flatForward * 1.5f;
                enemy.transform.localScale = new Vector3(0.6f, 1f, 0.6f);
                enemy.AddComponent<SwordTarget>();
                SetColor(enemy.GetComponent<Renderer>(), new Color(0.7f, 0.25f, 0.2f));
            }
            debugView.target = Object.FindAnyObjectByType<SwordTarget>();

            Selection.activeGameObject = systems;
            EditorSceneManager.MarkSceneDirty(systems.scene);
            Debug.Log("[Gyroslash] Test sahnesi hazır. Play → sağ tık basılıyken fare = kılıcı çevir, sol tık = savur.");
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static void CreatePart(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color, bool triggerCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            var col = go.GetComponent<Collider>();
            if (triggerCollider)
                col.isTrigger = true;           // bıçak: düşmana değince SwordContact haber verir
            else
                Object.DestroyImmediate(col);   // kabza: temas alanı değil

            SetColor(go.GetComponent<Renderer>(), color);
        }

        private static void SetColor(Renderer renderer, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (renderer != null && shader != null)
                renderer.sharedMaterial = new Material(shader) { color = color };
        }
    }
}
