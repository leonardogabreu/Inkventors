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
        const string ImportMarker = "inkventors-character-v2";

        [MenuItem("Inkventors/Build Characters")]
        public static void BuildAll()
        {
            Build("protagonista", 1.75f, PlayerController);
            Build("fazendeira", 1.65f, NpcController);
            Build("feirante", 1.75f, NpcController);
            Build("cozinheira", 1.68f, NpcController);
            Build("menino", 1.4f, NpcController);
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
            DetachBackProp(id, folder, model, animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest), material);
            model.AddComponent<Gameplay.FootAligner>();

            Directory.CreateDirectory(PrefabsRoot);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsRoot}/{id}.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.ImportAsset($"{PrefabsRoot}/{id}.prefab", ImportAssetOptions.ForceUpdate);
            Debug.Log($"[Inkventors] Built character {id}");
        }

        /// <summary>
        /// A big separate part behind the back (the protagonist's pencil) bends with the spine
        /// when skinned. Cut it out of the skinned mesh into a rigid mesh held by the chest bone.
        /// </summary>
        static void DetachBackProp(string id, string folder, GameObject model, Transform chest, Material material)
        {
            var skinned = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinned == null || chest == null) return;
            var space = model.transform.parent;
            var baked = new Mesh();
            skinned.BakeMesh(baked, true);
            var world = baked.vertices.Select(v => skinned.transform.TransformPoint(v)).ToArray();
            var normals = baked.normals.Select(n => skinned.transform.TransformDirection(n)).ToArray();
            Object.DestroyImmediate(baked);

            // Parts are groups of triangles joined by shared corners (welded by position).
            var source = skinned.sharedMesh;
            var corner = world.Select(p => Vector3Int.RoundToInt(space.InverseTransformPoint(p) * 2000f)).ToArray();
            var part = new Dictionary<Vector3Int, Vector3Int>();
            Vector3Int Find(Vector3Int c)
            {
                while (part.TryGetValue(c, out var up) && up != c) c = up;
                return c;
            }
            foreach (var c in corner) part[c] = c;
            var triangles = source.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                var a = Find(corner[triangles[t]]);
                part[a] = Find(corner[triangles[t + 1]]);
                part[Find(corner[triangles[t + 1]])] = Find(corner[triangles[t + 2]]);
            }

            // The prop: a part wholly behind the body (it faces +Z) and taller than a third of it.
            var bodyBounds = ObjectPrefabBuilder.GetRendererBounds(model);
            var prop = Enumerable.Range(0, world.Length).GroupBy(i => Find(corner[i]))
                .Select(g => g.ToList())
                .FirstOrDefault(g =>
                {
                    var local = g.Select(i => space.InverseTransformPoint(world[i])).ToList();
                    return local.Max(p => p.z) < bodyBounds.center.z - 0.03f && local.Max(p => p.y) - local.Min(p => p.y) > bodyBounds.size.y / 3f;
                });
            if (prop == null) return;
            var inProp = new HashSet<int>(prop);

            var body = Object.Instantiate(source);
            body.name = $"{id}_corpo";
            var held = new List<int>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var indices = source.GetTriangles(sub);
                var kept = new List<int>();
                for (int t = 0; t < indices.Length; t += 3)
                    (inProp.Contains(indices[t]) ? held : kept).AddRange(new[] { indices[t], indices[t + 1], indices[t + 2] });
                body.SetTriangles(kept, sub);
            }
            skinned.sharedMesh = ObjectPrefabBuilder.SaveMesh(body, $"{folder}/{id}_corpo.asset");

            var used = held.Distinct().ToList();
            var remap = used.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
            var uv = source.uv;
            var rigid = new Mesh { name = $"{id}_lapis" };
            rigid.SetVertices(used.Select(v => chest.InverseTransformPoint(world[v])).ToList());
            rigid.SetNormals(used.Select(v => chest.InverseTransformDirection(normals[v])).ToList());
            if (uv.Length == world.Length) rigid.SetUVs(0, used.Select(v => uv[v]).ToList());
            rigid.SetTriangles(held.Select(v => remap[v]).ToList(), 0);
            rigid.RecalculateBounds();

            var holder = new GameObject("Lapis");
            holder.transform.SetParent(chest, false);
            holder.AddComponent<MeshFilter>().sharedMesh = ObjectPrefabBuilder.SaveMesh(rigid, $"{folder}/{id}_lapis.asset");
            holder.AddComponent<MeshRenderer>().sharedMaterial = material;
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
                        bool climb = n.Contains("ladder") || n.Contains("climb");
                        bool carry = n.Contains("carregar");
                        clip.loopTime = !oneShot;
                        clip.lockRootRotation = true;
                        // Carry clips (Mixamo) walk forward: leave that as root motion, which is discarded.
                        clip.lockRootPositionXZ = !carry;
                        // The climb clip rises during each cycle; baking that into the pose made the
                        // body snap back down every loop. As root motion it is discarded instead.
                        clip.lockRootHeightY = !n.Contains("jump") && !climb;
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
            controller.AddParameter("Carrying", AnimatorControllerParameterType.Bool);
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

            // Same locomotion, but leaning under a load (arms in front, heavier steps).
            var carryClips = clips.Where(c => c.name.ToLowerInvariant().Contains("carregar")).ToList();
            AnimatorState carrying = null;
            if (carryClips.Count > 0)
            {
                carrying = controller.CreateBlendTreeInController("Carregando", out var carryTree, 0);
                carryTree.blendParameter = "Speed";
                carryTree.useAutomaticThresholds = false;
                AddChild(carryTree, Find(carryClips, "parado"), 0f);
                AddChild(carryTree, Find(carryClips, "andando"), 2f);
                AddChild(carryTree, Find(carryClips, "correndo"), 4.5f);
                Link(locomotion, carrying, AnimatorConditionMode.If, "Carrying", 0.2f);
                Link(carrying, locomotion, AnimatorConditionMode.IfNot, "Carrying", 0.2f);
            }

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

            if (carrying != null)
            {
                var carryToAir = Link(carrying, air, AnimatorConditionMode.IfNot, "Grounded", 0.1f);
                carryToAir.AddCondition(AnimatorConditionMode.IfNot, 0, "Climbing");
                var fromClimbCarrying = climb.AddTransition(carrying);
                fromClimbCarrying.AddCondition(AnimatorConditionMode.IfNot, 0, "Climbing");
                fromClimbCarrying.AddCondition(AnimatorConditionMode.If, 0, "Carrying");
                fromClimbCarrying.duration = 0.15f;
                var landCarrying = Link(air, carrying, AnimatorConditionMode.If, "Grounded", 0.15f);
                landCarrying.AddCondition(AnimatorConditionMode.If, 0, "Carrying");
                land.AddCondition(AnimatorConditionMode.IfNot, 0, "Carrying");
                fromClimb.AddCondition(AnimatorConditionMode.IfNot, 0, "Carrying");
            }
            return controller;
        }

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, string parameter, float duration)
        {
            var t = from.AddTransition(to);
            t.AddCondition(mode, 0, parameter);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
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
