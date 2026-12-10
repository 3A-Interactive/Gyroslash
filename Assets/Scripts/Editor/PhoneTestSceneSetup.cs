using Gyroslash.Phone;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gyroslash.EditorTools
{
    /// <summary>
    /// Menü: Gyroslash → Telefon Test Sahnesini Kur
    /// Açık sahneye telefon sistemini ve basit bir kılıç ekler. Her şeyi Undo ile geri alabilirsin (Ctrl+Z).
    ///
    /// Oluşturduğu yapı:
    ///   PhoneSystems     (PhoneReceiver + FakePhone + PhoneDebugHud)
    ///   Main Camera
    ///     └ SwordPivot   (SwordController; el gibi, ekranın sağ altında)
    ///         ├ Hilt     (kabza, küçük küp)
    ///         └ Blade    (bıçak, +Z yönünde uzun ince küp)
    /// </summary>
    public static class PhoneTestSceneSetup
    {
        [MenuItem("Gyroslash/Telefon Test Sahnesini Kur")]
        public static void Setup()
        {
            if (Object.FindAnyObjectByType<PhoneReceiver>() != null)
            {
                EditorUtility.DisplayDialog("Gyroslash", "Sahnede zaten bir PhoneReceiver var. Önce eskisini sil.", "Tamam");
                return;
            }

            var camera = Camera.main;
            if (camera == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 1.6f, 0f);
                Undo.RegisterCreatedObjectUndo(camGo, "Kamera");
            }

            // --- Telefon sistemleri ---
            var systems = new GameObject("PhoneSystems");
            Undo.RegisterCreatedObjectUndo(systems, "PhoneSystems");
            var receiver = systems.AddComponent<PhoneReceiver>();
            systems.AddComponent<FakePhone>();
            var hud = systems.AddComponent<PhoneDebugHud>();

            // --- Kılıç ---
            var pivot = new GameObject("SwordPivot");
            Undo.RegisterCreatedObjectUndo(pivot, "SwordPivot");
            pivot.transform.SetParent(camera.transform, false);
            pivot.transform.localPosition = new Vector3(0.35f, -0.35f, 0.6f);

            var sword = pivot.AddComponent<SwordController>();
            sword.receiver = receiver;
            sword.reference = camera.transform;

            CreatePart("Hilt", pivot.transform, new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0.05f, 0.2f), new Color(0.35f, 0.2f, 0.1f));
            CreatePart("Blade", pivot.transform, new Vector3(0f, 0f, 0.55f), new Vector3(0.03f, 0.08f, 0.9f), new Color(0.8f, 0.85f, 0.9f));

            hud.receiver = receiver;
            hud.sword = sword;

            Selection.activeGameObject = systems;
            EditorSceneManager.MarkSceneDirty(systems.scene);
            Debug.Log("[Gyroslash] Telefon test sahnesi kuruldu. Play'e bas, sağ tık basılıyken fareyi oynat.");
        }

        private static void CreatePart(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            // Kılıç kendi kendine bir şeye çarpmasın; çarpışmayı ileride ayrı kuracağız.
            Object.DestroyImmediate(go.GetComponent<Collider>());

            var renderer = go.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                var mat = new Material(shader) { color = color };
                renderer.sharedMaterial = mat;
            }
        }
    }
}
