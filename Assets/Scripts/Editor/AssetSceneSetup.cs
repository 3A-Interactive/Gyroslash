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
    /// Menü: Gyroslash → Dövüşçü Asset'lerini Sahneye Tak
    /// Düşman, kalkanlar, kılıç ve kılıç sesleri Tools/modeller ile Tools/ses altındaki betiklerden üretilir.
    /// Sahne zaten bağlı gelir; bu menü modelleri yeniden ürettikten ya da sahneyi bozduktan sonra içindir:
    /// içe aktarma ayarlarını ve materyalleri kurar, SampleScene'deki düşmanı ve kılıcı yenileriyle değiştirir.
    /// Collider'lara ve script ayarlarına dokunmaz. Tekrar çalıştırmak güvenli.
    /// </summary>
    public static class AssetSceneSetup
    {
        const string Warrior = "Assets/Art/Warrior/Warrior";
        const string Shields = "Assets/Art/Weapons/Shields";
        const string Sword = "Assets/Art/Weapons/Sword";
        const string Sounds = "Assets/Audio/Sword/sword_";

        [MenuItem("Gyroslash/Dövüşçü Asset'lerini Sahneye Tak")]
        public static void Setup()
        {
            ImportModel(Warrior, true);
            ImportModel(Shields, false);
            ImportModel(Sword, false);

            var visual = Object.FindAnyObjectByType<EnemyVisual>();
            var sword = Object.FindAnyObjectByType<SwordController>();
            if (visual == null || sword == null)
            {
                Debug.LogError("[Gyroslash] Sahnede düşman ya da kılıç yok. Önce Assets/Scenes/SampleScene'i aç.");
                return;
            }

            // --- Düşman ---
            ClearChildren(visual.transform);
            var body = Place(Warrior, visual.transform, "Warrior");
            var shield = Place(Shields, visual.transform, "Shield");
            shield.transform.localScale = Vector3.one * 0.9f;
            foreach (Transform variant in shield.transform)
                variant.gameObject.SetActive(variant.name == "ShieldVariant_0");
            foreach (Transform part in body.transform)
                if (part.name.StartsWith("A2_") || part.name.StartsWith("A3_"))
                    part.gameObject.SetActive(false);
            Undo.RecordObject(visual, "Düşman");
            visual.animator = body.GetComponent<Animator>();
            visual.shield = shield.transform;
            visual.shieldOffset = new Vector3(0f, -0.02f, 0.21f);

            // --- Oyuncunun kılıcı: model +Y'ye bakar, pivot'ta bıçak +Z'dedir ---
            ClearChildren(sword.transform, "Blade");
            var holder = new GameObject("SwordModel").transform;
            Undo.RegisterCreatedObjectUndo(holder.gameObject, "SwordModel");
            holder.SetParent(sword.transform, false);
            holder.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Place(Sword, holder, "Sword");

            // --- Sesler ---
            var audio = sword.GetComponent<CombatAudio>();
            Undo.RecordObject(audio, "Sesler");
            audio.swingClips = Clips("swing");
            audio.hitClips = Clips("hit");
            audio.blockClips = Clips("block");

            EditorSceneManager.MarkSceneDirty(sword.gameObject.scene);
            Debug.Log("[Gyroslash] Dövüşçü asset'leri sahneye takıldı.");
        }

        static void ClearChildren(Transform parent, string keep = null)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
                if (parent.GetChild(i).name != keep)
                    Undo.DestroyObjectImmediate(parent.GetChild(i).gameObject);
        }

        static GameObject Place(string path, Transform parent, string name)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx"), parent);
            Undo.RegisterCreatedObjectUndo(instance, name);
            instance.name = name;
            return instance;
        }

        static AudioClip[] Clips(string kind) =>
            Enumerable.Range(1, 5).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Sounds}{kind}_{i}.wav"))
                .Where(c => c != null).ToArray();

        static void ImportModel(string path, bool humanoid)
        {
            var mask = (TextureImporter)AssetImporter.GetAtPath(path + "_M.png");
            mask.sRGBTexture = false;
            mask.alphaIsTransparency = false;
            mask.SaveAndReimport();

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path + ".mat");
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_D.png"));
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_M.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            var model = (ModelImporter)AssetImporter.GetAtPath(path + ".fbx");
            model.bakeAxisConversion = false; // FBX zaten Unity eksenleriyle yazılıyor, açılırsa model arkasını döner
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            model.animationType = humanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (humanoid)
            {
                model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                model.humanDescription = Humanoid(path);
            }
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), System.IO.Path.GetFileName(path)), mat);
            model.SaveAndReimport();
        }

        /// <summary>Kemik adları HumanBodyBones ile aynı verildi, eşleme birebir. Model kolları aşağıda durur; Unity T pozu ister.</summary>
        static HumanDescription Humanoid(string path)
        {
            var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx"));
            copy.name = System.IO.Path.GetFileName(path);
            var all = copy.GetComponentsInChildren<Transform>(true);
            foreach (var side in new[] { "Left", "Right" })
            {
                var upper = all.First(t => t.name == side + "UpperArm");
                var lower = all.First(t => t.name == side + "LowerArm");
                var hand = all.First(t => t.name == side + "Hand");
                var outward = Vector3.right * Mathf.Sign(upper.position.x);
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, outward) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, outward) * lower.rotation;
            }
            var description = new HumanDescription
            {
                human = HumanTrait.BoneName.Where(bone => all.Any(t => t.name == bone)).Select(bone => new HumanBone
                {
                    boneName = bone, humanName = bone, limit = new HumanLimit { useDefaultValues = true }
                }).ToArray(),
                skeleton = all.Select(t => new SkeletonBone
                {
                    name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f
            };
            Object.DestroyImmediate(copy);
            return description;
        }
    }
}
