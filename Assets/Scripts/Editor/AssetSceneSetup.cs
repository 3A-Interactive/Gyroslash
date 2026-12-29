using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Gyroslash.Combat;
using Gyroslash.Enemy;
using Gyroslash.Phone;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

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
        // Her düşmanın FBX'i yanında klip listesiyle (.json) gelir. İlki yoksa sahnede düşman olmaz, ötekiler eksik olabilir.
        static readonly string[] Enemies = { "Warrior", "Gladiator", "Spearman", "Daggers", "Hammerer" };
        const string Arms = "Assets/Art/Weapons/Arms";     // düşmanların silah ve kalkanları
        const string Sword = "Assets/Art/Weapons/Sword";
        const string Sounds = "Assets/Audio/Sword/sword_";

        [MenuItem("Gyroslash/Dövüşçü Asset'lerini Sahneye Tak")]
        public static void Setup()
        {
            ImportModel(Arms);
            ImportModel(Sword);

            var visual = Object.FindAnyObjectByType<EnemyVisual>();
            var sword = Object.FindAnyObjectByType<SwordController>();
            if (visual == null || sword == null)
            {
                Debug.LogError("[Gyroslash] Sahnede düşman ya da kılıç yok. Önce Assets/Scenes/SampleScene'i aç.");
                return;
            }

            // --- Düşman ---
            ClearChildren(visual.transform);
            foreach (var name in Enemies) AddEnemy(name, visual.transform);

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

        [Serializable]
        sealed class EnemyInfo
        {
            public int kind;
            public float size = 1f;
            public string[] normalOnly, bossOnly;
            public PropInfo[] props;
            public ClipInfo[] clips;
        }

        /// <summary>Elde taşınan silah ya da kalkan. Yönler bekleme duruşunun ilk karesine göre, Unity ekseninde.</summary>
        [Serializable]
        sealed class PropInfo
        {
            public string path, bone, normal, boss;
            public float[] forward, up;
            public float scale;
            public bool guard;
        }

        [Serializable]
        sealed class ClipInfo
        {
            public string name;
            public int first, last;
            public bool loop;
            public float raised, release, contact, speed, knees;
        }

        static void AddEnemy(string name, Transform parent)
        {
            var path = $"Assets/Art/{name}/{name}";
            if (!File.Exists(path + ".json")) return;
            var info = JsonUtility.FromJson<EnemyInfo>(File.ReadAllText(path + ".json"));
            ImportModel(path, info.clips);

            var body = Place(path, parent, name);
            var animator = body.GetComponent<Animator>();
            if (animator == null) animator = body.AddComponent<Animator>();
            var model = body.AddComponent<EnemyModel>();
            var bones = body.GetComponentsInChildren<Transform>(true);
            model.kind = info.kind;
            model.animator = animator;
            model.moves = Moves(path, info.clips);
            model.weaponTip = bones.First(b => b.name == "WeaponTip");
            var normal = Parts(body.transform, info.normalOnly);
            var boss = Parts(body.transform, info.bossOnly);

            // Eldekiler bekleme duruşuna bakılarak takılır, sonra elle birlikte döner.
            model.moves.idle.SampleAnimation(body, 0f);
            foreach (var p in info.props)
            {
                var mount = bones.First(b => b.name == p.bone);
                var prop = Place(p.path, mount, Path.GetFileName(p.path)).transform;
                prop.SetPositionAndRotation(mount.position, parent.rotation * Quaternion.LookRotation(Vector(p.forward), Vector(p.up)));
                prop.localScale = Vector3.one * (p.scale * parent.lossyScale.x / mount.lossyScale.x);
                if (!string.IsNullOrEmpty(p.normal))
                    foreach (Transform variant in prop)
                    {
                        variant.localPosition = Vector3.zero;
                        variant.gameObject.SetActive(variant.name == p.normal);
                        if (variant.name == p.normal) normal.Add(variant.gameObject);
                        if (variant.name == p.boss) boss.Add(variant.gameObject);
                    }
                if (p.guard) model.guard = prop;
            }
            model.normalOnly = normal.Except(boss).ToArray();
            model.bossOnly = boss.Except(normal).ToArray();
            foreach (var part in model.bossOnly) part.SetActive(false);
            body.transform.localScale *= info.size;     // silah da gövdeyle büyür, eller sapta kalır
        }

        static Vector3 Vector(float[] v) => new Vector3(v[0], v[1], v[2]);

        static List<GameObject> Parts(Transform body, string[] prefixes) =>
            body.GetComponentsInChildren<Transform>(true).Where(t => prefixes.Any(p => t.name.StartsWith(p))).Select(t => t.gameObject).ToList();

        static EnemyMoveSet Moves(string path, ClipInfo[] infos)
        {
            var moves = AssetDatabase.LoadAssetAtPath<EnemyMoveSet>(path + "Moves.asset");
            if (moves == null)
            {
                moves = ScriptableObject.CreateInstance<EnemyMoveSet>();
                AssetDatabase.CreateAsset(moves, path + "Moves.asset");
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(path + ".fbx").OfType<AnimationClip>().ToArray();
            AnimationClip Clip(string name) => clips.First(c => c.name == name);
            moves.idle = Clip("Idle");
            moves.walk = Clip("Walk");
            moves.walkSpeed = infos.First(c => c.name == "Walk").speed;
            moves.guardLeft = Clip("GuardLeft");
            moves.guardRight = Clip("GuardRight");
            moves.guardUp = Clip("GuardUp");
            moves.dodge = Clip("Dodge");
            moves.stagger = Clip("Stagger");
            moves.daze = Clip("Daze");
            moves.knockOut = Clip("KnockOut");
            moves.knockOutKnees = infos.First(c => c.name == "KnockOut").knees;
            moves.strikes = infos.Where(c => c.name.StartsWith("Strike_")).Select(c => new EnemyMoveSet.Strike
            {
                side = float.Parse(c.name.Substring(7), CultureInfo.InvariantCulture),
                clip = Clip(c.name), raised = c.raised, release = c.release, contact = c.contact
            }).ToArray();
            EditorUtility.SetDirty(moves);
            return moves;
        }

        static void ImportModel(string path, ClipInfo[] clips = null)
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
            model.importAnimation = clips != null;
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            // Klipler bu iskelet için çözüldü; Humanoid'e çevirmek bilek ve kolları bozar.
            model.animationType = clips != null ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (clips != null)
            {
                model.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                model.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                model.animationRotationError = 0.1f;
                model.animationPositionError = 0.1f;
                model.SaveAndReimport();    // içindeki hareket ancak içe aktarılınca görünür
                var take = model.defaultClipAnimations.First().takeName;
                model.clipAnimations = clips.Select(c => new ModelImporterClipAnimation
                {
                    name = c.name, takeName = take, firstFrame = c.first, lastFrame = c.last, loopTime = c.loop
                }).ToArray();
            }
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), Path.GetFileName(path)), mat);
            model.SaveAndReimport();
        }
    }
}
