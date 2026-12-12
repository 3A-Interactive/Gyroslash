using System.Linq;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Phone;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gyroslash.EditorTools
{
    /// <summary>
    /// Menü: Gyroslash → Asset'leri Sahneye Tak
    /// Asset Store paketlerini test sahnesine takar (önce "Telefon Test Sahnesini Kur" çalışmış olmalı, değilse onu da çalıştırır):
    ///   - Kapsül düşman yerine Axe Warrior (+ sol elinde kalkan, EnemyVisual ile poz)
    ///   - Küp kılıç yerine Medieval Sword (bıçak trigger collider'ı yeni boya göre)
    ///   - Sword Sound Pack sesleri (CombatAudio)
    ///   - Zemin, kamera göz hizası
    /// Tekrar çalıştırmak güvenli. Paketler projede yoksa (ekip arkadaşı import etmediyse) o kısmı atlar ve söyler.
    /// </summary>
    public static class AssetSceneSetup
    {
        const string WarriorPrefab = "Assets/Axe Warrior/Prefab/Axe_Warrior_1.prefab";
        const string ShieldPrefab = "Assets/Korzanowski/Wooden shield pack/Prefabs/shield1.prefab";
        const string SwordPrefab = "Assets/OtherworldForge/MedievalSword/Prefabs/MedievalSword.prefab";
        const string SwordMaterial = "Assets/OtherworldForge/MedievalSword/Materials/SourceSurface.mat";
        const string SoundFolder = "Assets/SwordSoundPack";

        // Ses dosyalarının adları anlamsız (SWORD_01...). Dalga şekline bakarak ayırdık:
        // yavaş yükselen gürültü = savuruş, keskin başlangıç = vuruş, uzun çınlama = blok. Kulakla düzeltilebilir.
        static readonly int[] SwingIds = { 12, 17, 19, 9 };
        static readonly int[] HitIds = { 11, 1, 28, 5 };
        static readonly int[] BlockIds = { 22, 6, 10, 24 };

        [MenuItem("Gyroslash/Asset'leri Sahneye Tak")]
        public static void Setup()
        {
            PhoneTestSceneSetup.Setup();

            var camera = Camera.main;
            var cam = camera.transform;
            if (cam.position.y < 1.5f)
            {
                Undo.RecordObject(cam, "Kamera");
                cam.position = new Vector3(cam.position.x, 1.6f, cam.position.z);
            }
            var flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            var groundY = cam.position.y - 1.6f;

            var missing = "";

            // --- Zemin ---
            if (GameObject.Find("Ground") == null)
            {
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Ground";
                Undo.RegisterCreatedObjectUndo(ground, "Ground");
                ground.transform.position = new Vector3(cam.position.x, groundY, cam.position.z) + flatForward * 2f;
                ground.transform.localScale = new Vector3(2f, 1f, 2f);
                SetColor(ground.GetComponent<Renderer>(), new Color(0.35f, 0.33f, 0.3f));
            }

            // --- Düşman ---
            var warriorAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WarriorPrefab);
            var shieldAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ShieldPrefab);
            if (warriorAsset == null) missing += " Axe Warrior,";
            if (shieldAsset == null) missing += " Wooden Shield Pack,";
            if (warriorAsset != null && Object.FindAnyObjectByType<EnemyVisual>() == null)
            {
                foreach (var old in Object.FindObjectsByType<SwordTarget>(FindObjectsSortMode.None))
                    if (old.name == "TestEnemy") Undo.DestroyObjectImmediate(old.gameObject);

                var enemy = new GameObject("Enemy");
                Undo.RegisterCreatedObjectUndo(enemy, "Enemy");
                enemy.transform.position = new Vector3(cam.position.x, groundY, cam.position.z) + flatForward * 1.6f;
                enemy.transform.rotation = Quaternion.LookRotation(-flatForward, Vector3.up); // oyuncuya bak

                var body = (GameObject)PrefabUtility.InstantiatePrefab(warriorAsset, enemy.transform);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                // Sol eldeki balta yerine kalkan gelecek.
                var axeL = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Axe_L");
                if (axeL != null) axeL.gameObject.SetActive(false);

                var col = enemy.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 1.0f, 0f);
                col.height = 1.9f;
                col.radius = 0.3f;
                enemy.AddComponent<SwordTarget>();

                var visual = enemy.AddComponent<EnemyVisual>();
                visual.defense = Object.FindAnyObjectByType<EnemyDefenseLink>();
                visual.animator = body.GetComponent<Animator>();

                if (shieldAsset != null)
                {
                    var shield = (GameObject)PrefabUtility.InstantiatePrefab(shieldAsset, enemy.transform);
                    shield.name = "Shield";
                    foreach (var c in shield.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    shield.transform.localScale = Vector3.one * 0.9f;
                    visual.shield = shield.transform;
                }
            }

            // --- Oyuncunun kılıcı ---
            var sword = Object.FindAnyObjectByType<SwordController>();
            var swordAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SwordPrefab);
            if (swordAsset == null) missing += " Medieval Sword,";
            // Her seferinde: paketi kendi hesabından yeni import eden arkadaşta materyal yine pembe gelir.
            FixBuiltInMaterial(SwordMaterial);
            if (swordAsset != null && sword.transform.Find("SwordModel") == null)
            {

                var pivot = sword.transform;
                foreach (var n in new[] { "Hilt", "Blade" })
                {
                    var t = pivot.Find(n);
                    if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
                }

                var model = (GameObject)PrefabUtility.InstantiatePrefab(swordAsset, pivot);
                model.name = "SwordModel";
                // Paketin kılıcı +Y'ye bakıyor; bizim pivot'ta bıçak +Z'de.
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                model.transform.localScale = Vector3.one * 0.85f;
                foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

                // Bıçak boyu: modelin sınırlarından (ölçekli). Kabzadan sonrası bıçak.
                var length = 1.11f * 0.85f;
                var blade = new GameObject("Blade");
                Undo.RegisterCreatedObjectUndo(blade, "Blade");
                blade.transform.SetParent(pivot, false);
                var box = blade.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 0f, (0.18f + length) * 0.5f);
                box.size = new Vector3(0.09f, 0.04f, length - 0.18f);

                var view = Object.FindAnyObjectByType<CombatDebugView>();
                if (view != null) view.bladeLength = length;
            }

            // --- Sesler ---
            var audio = sword.GetComponent<CombatAudio>();
            if (audio == null) audio = Undo.AddComponent<CombatAudio>(sword.gameObject);
            audio.swingClips = Clips(SwingIds);
            audio.hitClips = Clips(HitIds);
            audio.blockClips = Clips(BlockIds);
            if (audio.swingClips.Length == 0) missing += " Sword Sound Pack,";

            EditorSceneManager.MarkSceneDirty(sword.gameObject.scene);
            if (missing.Length > 0)
                Debug.LogWarning("[Gyroslash] Projede olmayan paketler atlandı:" + missing.TrimEnd(',') + ". Package Manager → My Assets'ten import et.");
            Debug.Log("[Gyroslash] Asset'ler sahneye takıldı.");
        }

        static AudioClip[] Clips(int[] ids) =>
            ids.Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundFolder}/SWORD_{i:00}.wav"))
               .Where(c => c != null).ToArray();

        /// <summary>Paket Built-in Standard shader kullanıyor, URP'de pembe görünür. URP Lit'e çevir, dokuyu taşı.</summary>
        static void FixBuiltInMaterial(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null || urp == null || mat.shader == urp) return;
            var tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            var color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            Undo.RecordObject(mat, "URP materyal");
            mat.shader = urp;
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        static void SetColor(Renderer renderer, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (renderer != null && shader != null)
                renderer.sharedMaterial = new Material(shader) { color = color };
        }
    }
}
