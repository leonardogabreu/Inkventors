using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// Builds character prefabs from Meshy rigs in Assets/Art/Characters/&lt;id&gt;/:
    /// &lt;id&gt;.fbx (rigged model) plus &lt;id&gt;@*.fbx (animations). Sets humanoid import,
    /// the shared flat-lit material and an Animator Controller.
    /// </summary>
    public static class CharacterBuilder
    {
        public const string CharactersRoot = "Assets/Art/Characters";
        public const string PrefabsRoot = "Assets/Prefabs/Characters";
        const string ImportMarker = "inkventors-character-v1";

        [MenuItem("Inkventors/Build Characters")]
        public static void BuildAll()
        {
            Build("protagonista", 1.75f, PlayerController);
            Build("fazendeira", 1.65f, NpcController);
            AssetDatabase.SaveAssets();
        }

        public static GameObject Load(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsRoot}/{id}.prefab");

        static void Build(string id, float height, System.Func<string, List<AnimationClip>, AnimatorController> makeController)
        {
            string folder = $"{CharactersRoot}/{id}";
            string basePath = $"{folder}/{id}.fbx";
            if (!File.Exists(basePath))
            {
                Debug.LogWarning($"[Inkventors] No rig for {id} at {basePath}.");
                return;
            }
            ConfigureImporters(id, folder);

            var clips = Directory.GetFiles(folder, $"{id}@*.fbx")
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p.Replace('\\', '/')))
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();
            Debug.Log($"[Inkventors] {id} clips: {string.Join(", ", clips.Select(c => c.name))}");

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            var root = new GameObject(id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            Unpack(model);

            var bounds = ObjectPrefabBuilder.GetRendererBounds(model);
            if (bounds.size.y > 0.01f) model.transform.localScale *= height / bounds.size.y;
            bounds = ObjectPrefabBuilder.GetRendererBounds(model);
            model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            var material = MaterialFor(id, folder);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();

            if (!model.TryGetComponent<Animator>(out var animator)) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = makeController(folder, clips);
            model.AddComponent<Gameplay.FootAligner>();

            Directory.CreateDirectory(PrefabsRoot);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsRoot}/{id}.prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[Inkventors] Built character {id}");
        }

        static GameObject Unpack(GameObject instance)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(instance))
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return instance;
        }

        static void ConfigureImporters(string id, string folder)
        {
            foreach (var path in Directory.GetFiles(folder, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || importer.userData == ImportMarker) continue;
                bool isBase = Path.GetFileNameWithoutExtension(path) == id;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = !isBase;
                importer.SaveAndReimport();

                if (!isBase)
                {
                    var clips = importer.defaultClipAnimations;
                    string fileTag = Path.GetFileNameWithoutExtension(path).Split('@').Last();
                    foreach (var clip in clips)
                    {
                        // Single-clip files take the file's name (andar, correr) so controllers can find them.
                        if (clips.Length == 1) clip.name = fileTag;
                        string n = clip.name.ToLowerInvariant();
                        bool oneShot = n.Contains("jump") || n.Contains("wave");
                        clip.loopTime = !oneShot;
                        clip.lockRootRotation = true;
                        clip.lockRootPositionXZ = true;
                        clip.lockRootHeightY = !n.Contains("jump");
                        clip.keepOriginalOrientation = true;
                        clip.keepOriginalPositionXZ = true;
                        clip.keepOriginalPositionY = true;
                    }
                    importer.clipAnimations = clips;
                }
                importer.userData = ImportMarker;
                importer.SaveAndReimport();
            }
        }

        static Material MaterialFor(string id, string folder)
        {
            string path = $"{folder}/{id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Inkventors/FlatLit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", ObjectPrefabBuilder.LoadSizedTexture($"{folder}/{id}_base_color.png"));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AnimationClip Find(List<AnimationClip> clips, params string[] keys) =>
            clips.FirstOrDefault(c => keys.Any(k => c.name.ToLowerInvariant().Contains(k)));

        static AnimatorController PlayerController(string folder, List<AnimationClip> clips)
        {
            string path = $"{folder}/{Path.GetFileName(folder)}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Climbing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            // Hand IK lets the player hold carried objects.
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var sm = controller.layers[0].stateMachine;

            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            AddChild(tree, Find(clips, "idle", "extras"), 0f);
            AddChild(tree, Find(clips, "walk", "andar"), 2.5f);
            AddChild(tree, Find(clips, "run", "correr"), 5f);
            sm.defaultState = locomotion;

            var air = sm.AddState("Air");
            air.motion = Find(clips, "jump");
            var climb = sm.AddState("Climb");
            climb.motion = Find(clips, "ladder", "climb");
            climb.speedParameterActive = true;
            climb.speedParameter = "VerticalSpeed";

            var toClimb = sm.AddAnyStateTransition(climb);
            toClimb.AddCondition(AnimatorConditionMode.If, 0, "Climbing");
            toClimb.duration = 0.1f;
            toClimb.canTransitionToSelf = false;
            var fromClimb = climb.AddTransition(locomotion);
            fromClimb.AddCondition(AnimatorConditionMode.IfNot, 0, "Climbing");
            fromClimb.duration = 0.15f;

            var toAir = locomotion.AddTransition(air);
            toAir.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            toAir.hasExitTime = false;
            toAir.duration = 0.1f;
            var land = air.AddTransition(locomotion);
            land.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            land.hasExitTime = false;
            land.duration = 0.15f;
            return controller;
        }

        static AnimatorController NpcController(string folder, List<AnimationClip> clips)
        {
            string path = $"{folder}/{Path.GetFileName(folder)}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Happy", AnimatorControllerParameterType.Trigger);
            var sm = controller.layers[0].stateMachine;
            var idle = sm.AddState("Idle");
            idle.motion = Find(clips, "idle", "extras");
            sm.defaultState = idle;
            var wave = sm.AddState("Wave");
            wave.motion = Find(clips, "wave");
            var toWave = idle.AddTransition(wave);
            toWave.AddCondition(AnimatorConditionMode.If, 0, "Happy");
            toWave.hasExitTime = false;
            toWave.duration = 0.2f;
            var back = wave.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.25f;
            return controller;
        }

        static void AddChild(BlendTree tree, Motion motion, float threshold)
        {
            if (motion != null) tree.AddChild(motion, threshold);
        }
    }
}
