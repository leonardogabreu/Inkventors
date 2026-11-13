using System.Collections.Generic;
using System.IO;
using System.Linq;
using Inkventors.Objects;
using Inkventors.Words;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// Turns every Meshy model in Assets/Art/Objects/&lt;word&gt;/&lt;word&gt;.glb into a
    /// game-ready prefab in Assets/Prefabs/Objects: shared flat-lit material,
    /// normalized to 1 unit tall with the pivot at the bottom center, plus physics.
    /// </summary>
    public static class ObjectPrefabBuilder
    {
        public const string ObjectsRoot = "Assets/Art/Objects";
        public const string PrefabsRoot = "Assets/Prefabs/Objects";
        const string ShaderName = "Inkventors/FlatLit";

        [MenuItem("Inkventors/Build Object Prefabs")]
        public static void BuildAllMenu() => BuildAll();

        public static List<string> BuildAll()
        {
            var built = new List<string>();
            Directory.CreateDirectory(PrefabsRoot);
            foreach (var dir in Directory.GetDirectories(ObjectsRoot))
            {
                string word = Path.GetFileName(dir);
                string glbPath = $"{ObjectsRoot}/{word}/{word}.glb";
                if (!File.Exists(glbPath))
                {
                    Debug.LogWarning($"[Inkventors] Missing {glbPath}, skipped.");
                    continue;
                }
                if (Build(word, glbPath)) built.Add(word);
            }
            AssetDatabase.SaveAssets();
            // A prefab already loaded keeps stale links to the rebuilt mesh and controller assets.
            foreach (var word in built) AssetDatabase.ImportAsset($"{PrefabsRoot}/{word}.prefab", ImportAssetOptions.ForceUpdate);
            Debug.Log($"[Inkventors] Built {built.Count} object prefabs: {string.Join(", ", built)}");
            return built;
        }

        static bool Build(string word, string glbPath)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (source == null)
            {
                Debug.LogError($"[Inkventors] Could not load {glbPath} (is glTFast installed?).");
                return false;
            }

            var root = new GameObject(word);
            var model = (GameObject)Object.Instantiate(source);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            NormalizeToUnitHeight(model);
            ApplySharedMaterial(word, model);
            if (!AddAnimator(word, glbPath, model)) AddProceduralGait(word, model);
            AddMouth(word, model);
            AddPhysics(root, model);

            string prefabPath = $"{PrefabsRoot}/{word}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return true;
        }

        static void NormalizeToUnitHeight(GameObject model)
        {
            var bounds = GetRendererBounds(model);
            float scale = bounds.size.y > 0.0001f ? 1f / bounds.size.y : 1f;
            model.transform.localScale *= scale;
            var offset = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            model.transform.localPosition -= offset;
        }

        /// <summary>World bounds of the baked (posed) skinned meshes.</summary>
        static Bounds PosedBounds(GameObject model)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skinned.BakeMesh(mesh, true);
                foreach (var v in mesh.vertices)
                {
                    var p = skinned.transform.TransformPoint(v);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
                Object.DestroyImmediate(mesh);
            }
            return bounds;
        }

        public static Bounds GetRendererBounds(GameObject go)
        {
            // A skinned renderer's stored box is loose (the bear floated on it): measure its vertices.
            var renderers = go.GetComponentsInChildren<Renderer>().Where(r => !(r is SkinnedMeshRenderer)).ToArray();
            bool skinned = go.GetComponentInChildren<SkinnedMeshRenderer>() != null;
            if (renderers.Length == 0 && !skinned) return new Bounds(go.transform.position, Vector3.zero);
            var bounds = skinned ? PosedBounds(go) : renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static void ApplySharedMaterial(string word, GameObject model)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Inkventors] Shader {ShaderName} not found.");
                return;
            }

            int index = 0;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string matPath = $"{ObjectsRoot}/{word}/{word}_{index++}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(shader);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    mat.shader = shader;
                    mat.SetTexture("_BaseMap", LoadSizedTexture($"{ObjectsRoot}/{word}/{word}_base_color.png") ?? FindBaseColorTexture(mats[i]));
                    EditorUtility.SetDirty(mat);
                    mats[i] = mat;
                }
                renderer.sharedMaterials = mats;
            }
        }

        public const int MaxTextureSize = 1024;

        /// <summary>
        /// Loads a loose texture with game-friendly import settings (capped size, compressed).
        /// Using it instead of the GLB's embedded 2K texture keeps builds small.
        /// </summary>
        public static Texture2D LoadSizedTexture(string path)
        {
            if (!File.Exists(path)) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.maxTextureSize != MaxTextureSize || importer.textureCompression != TextureImporterCompression.Compressed))
            {
                importer.maxTextureSize = MaxTextureSize;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture FindBaseColorTexture(Material source)
        {
            if (source == null) return null;
            foreach (var name in new[] { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" })
                if (source.HasProperty(name) && source.GetTexture(name) != null)
                    return source.GetTexture(name);
            foreach (var name in source.GetTexturePropertyNames())
                if (name.ToLowerInvariant().Contains("basecolor") && source.GetTexture(name) != null)
                    return source.GetTexture(name);
            Debug.LogWarning($"[Inkventors] No base color texture found on material {source.name}.");
            return null;
        }

        static void AddPhysics(GameObject root, GameObject model)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = true;
            }
            // Rigged models have no MeshFilter: one box over the rest pose.
            if (model.GetComponentInChildren<MeshFilter>() == null)
            {
                var bounds = GetRendererBounds(model);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
            var body = root.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        /// <summary>
        /// Rigged models (animals rigged on the Meshy site) get a small controller:
        /// a rest pose and the walk clip from the GLB, switched by the "Moving" bool.
        /// </summary>
        static bool AddAnimator(string word, string glbPath, GameObject model)
        {
            if (model.GetComponentInChildren<SkinnedMeshRenderer>() == null) return false;
            var walk = AssetDatabase.LoadAllAssetsAtPath(glbPath).OfType<AnimationClip>().FirstOrDefault();
            if (walk == null) return false;

            // Rebuilt in place so the asset, and the prefab's link to it, stays the same.
            string path = $"{ObjectsRoot}/{word}/{word}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = controller.layers[0].stateMachine;
            foreach (var state in sm.states) sm.RemoveState(state.state);
            foreach (var parameter in controller.parameters) controller.RemoveParameter(parameter);
            controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            var rest = sm.AddState("Parado");
            sm.defaultState = rest;
            var walking = sm.AddState("Andar");
            walking.motion = GroundedCopy(word, walk, model);
            Transition(rest, walking, AnimatorConditionMode.If);
            Transition(walking, rest, AnimatorConditionMode.IfNot);
            AssetDatabase.SaveAssetIfDirty(controller);

            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            return true;
        }

        /// <summary>
        /// Site-rigged clips can carry the body off its rest spot (forward and above the
        /// ground), which makes the animal float while walking and jump when it stops.
        /// Saves a copy whose root bone is shifted so the cycle stays over the rest pose
        /// and every frame touches the ground (the dog walk dips a monkey's long feet into it).
        /// Scale curves are dropped: the site's retarget shrinks the whole body while walking.
        /// </summary>
        static AnimationClip GroundedCopy(string word, AnimationClip source, GameObject model)
        {
            var skinned = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var hips = skinned.rootBone;
            if (hips == null || hips.parent == null) return source;
            string hipsPath = AnimationUtility.CalculateTransformPath(hips, model.transform);
            var hipsCurves = AnimationUtility.GetCurveBindings(source)
                .Where(b => b.path == hipsPath && b.propertyName.StartsWith("m_LocalPosition."))
                .ToDictionary(b => b, b => AnimationUtility.GetEditorCurve(source, b));
            var times = hipsCurves.Values.SelectMany(c => c.keys).Select(k => k.time).Distinct().OrderBy(t => t).ToList();
            if (times.Count == 0) return source;

            var clip = new AnimationClip { name = $"{word}_andar", frameRate = source.frameRate };
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
                if (!binding.propertyName.StartsWith("m_LocalScale."))
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationUtility.GetEditorCurve(source, binding));

            var pose = model.GetComponentsInChildren<Transform>()
                .Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToList();
            var rest = PosedBounds(model);
            var lows = new List<float>();
            Vector3 center = Vector3.zero;
            foreach (float time in times)
            {
                clip.SampleAnimation(model, time);
                var b = PosedBounds(model);
                lows.Add(b.min.y);
                center += b.center / times.Count;
            }
            foreach (var (t, position, rotation, scale) in pose)
            {
                t.localPosition = position;
                t.localRotation = rotation;
                t.localScale = scale;
            }

            foreach (var (binding, curve) in hipsCurves)
            {
                int axis = binding.propertyName[^1] - 'x';
                var keys = new Keyframe[times.Count];
                for (int k = 0; k < times.Count; k++)
                {
                    var shiftWorld = new Vector3(rest.center.x - center.x, rest.min.y - lows[k], rest.center.z - center.z);
                    var shift = hips.parent.InverseTransformVector(shiftWorld);
                    keys[k] = new Keyframe(times[k], curve.Evaluate(times[k]) + shift[axis]);
                }
                var grounded = new AnimationCurve(keys);
                for (int k = 0; k < keys.Length; k++) grounded.SmoothTangents(k, 0f);
                AnimationUtility.SetEditorCurve(clip, binding, grounded);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = $"{ObjectsRoot}/{word}/{word}_andar.anim";
            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }
            EditorUtility.CopySerialized(clip, saved);
            Object.DestroyImmediate(clip);
            AssetDatabase.SaveAssetIfDirty(saved);
            return saved;
        }

        /// <summary>Mouth height (fraction of the model's height) of animals that get a jaw bone.</summary>
        static readonly Dictionary<string, float> MouthHeights = new Dictionary<string, float>
        {
            ["dinossauro"] = 0.712f,
        };

        /// <summary>
        /// Models rigged with bones only (the site's Smart Rig) get a ProceduralGait. Legs, arms,
        /// tail and neck are found from where the bones sit; a missing tail and the jaw get new
        /// bones on a copy of the mesh. Arms come down from the T-pose unless the animal flies
        /// (then they are wings).
        /// </summary>
        static void AddProceduralGait(string word, GameObject model)
        {
            var skinned = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinned == null || skinned.bones.Length == 0) return;
            // The prefab root: ground at y = 0, one unit tall, facing +Z.
            var space = model.transform.parent;
            Vector3 At(Transform t) => space.InverseTransformPoint(t.position);

            var bones = new HashSet<Transform>(skinned.bones.Where(b => b != null));
            var root = skinned.rootBone != null ? skinned.rootBone : skinned.bones[0];
            int ChildCount(Transform t) => t.Cast<Transform>().Count(bones.Contains);

            // Chains run from just after a fork out to a leaf bone.
            var chains = new List<List<Transform>>();
            foreach (var leaf in bones.Where(b => ChildCount(b) == 0))
            {
                var chain = new List<Transform> { leaf };
                while (bones.Contains(chain[0].parent) && chain[0].parent != root && ChildCount(chain[0].parent) == 1)
                    chain.Insert(0, chain[0].parent);
                if (chain.Count >= 2) chains.Add(chain);
            }

            var gait = model.AddComponent<ProceduralGait>();
            gait.body = root;
            var legs = new List<(List<Transform> chain, int upper)>();
            List<Transform> tail = null, head = null;
            var arms = new List<List<Transform>>();
            foreach (var chain in chains)
            {
                var tip = At(chain[^1]);
                // A leg has a mostly vertical segment and ends at the ground.
                int upper = chain.FindIndex(b => b != chain[^1] && IsDownward(At(b), At(chain[chain.IndexOf(b) + 1])));
                if (chain.Average(b => At(b).z) < At(root).z) tail = chain;
                else if (tip.y < 0.15f && upper >= 0) legs.Add((chain, upper));
                else if (Mathf.Abs(tip.x - At(chain[0]).x) > 0.2f) arms.Add(chain);
                else if (head == null || tip.y + tip.z > At(head[^1]).y + At(head[^1]).z) head = chain;
            }

            float centerX = legs.Count > 0 ? legs.Average(l => At(l.chain[0]).x) : At(root).x;
            float centerZ = legs.Count > 0 ? legs.Average(l => At(l.chain[0]).z) : At(root).z;
            gait.legs = legs.Select(l =>
            {
                var upper = l.chain[l.upper];
                float side = At(upper).x > centerX ? 1f : -1f;
                bool front = legs.Count >= 4 && At(upper).z > centerZ;
                return new ProceduralGait.Limb
                {
                    upper = upper,
                    lower = l.upper + 1 < l.chain.Count - 1 ? l.chain[l.upper + 1] : null,
                    foot = l.upper + 2 < l.chain.Count - 1 ? l.chain[l.upper + 2] : null,
                    side = side,
                    phase = (side > 0 ? 0.5f : 0f) + (front ? 0.25f : 0f),
                    length = At(upper).y - At(l.chain[^1]).y,
                };
            }).ToArray();

            var definition = Definition(word);
            bool flies = definition != null && definition.HasTag("voa");
            gait.arms = arms.Select(chain =>
            {
                float side = At(chain[^1]).x > At(chain[0]).x ? 1f : -1f;
                // Past the collarbone, if the chain has one.
                int shoulder = chain.Count > 3 ? 1 : 0;
                if (!flies) Fold(chain, shoulder, side, space);
                return new ProceduralGait.Limb
                {
                    upper = chain[shoulder],
                    lower = shoulder + 1 < chain.Count - 1 ? chain[shoulder + 1] : null,
                    side = side,
                    phase = side > 0 ? 0f : 0.5f,
                };
            }).ToArray();

            if (head != null)
            {
                gait.neck = head[0];
                if (legs.Count == 2)
                {
                    // Bipeds lean from the bone that leaves the hips toward the head.
                    var hips = legs[0].chain[0].parent;
                    var t = head[0];
                    while (t.parent != null && t.parent != hips && bones.Contains(t.parent)) t = t.parent;
                    if (t.parent == hips) gait.spine = t;
                }
            }

            var rig = new SkinRig(word, skinned, space);
            if (tail == null) tail = rig.AddTail(At(root).z - 0.15f);
            gait.tail = tail?.ToArray() ?? new Transform[0];
            if (head != null && MouthHeights.TryGetValue(word, out float mouth))
                gait.jaw = rig.AddJaw(head.OrderByDescending(rig.WeightOf).First(), mouth);
            rig.Save();
        }

        /// <summary>Saves a generated mesh, overwriting the asset in place so links to it survive rebuilds.</summary>
        public static Mesh SaveMesh(Mesh mesh, string path)
        {
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, saved);
            Object.DestroyImmediate(mesh);
            AssetDatabase.SaveAssetIfDirty(saved);
            return saved;
        }

        static ObjectDefinition Definition(string word) =>
            AssetDatabase.LoadAssetAtPath<ObjectDefinition>($"{ObjectCatalogSync.DefinitionsDir}/{word}.asset");

        /// <summary>
        /// From the T-pose to tucked arms, like a T-Rex: the upper arm down along the body, the
        /// forearm pointing forward and the hand bent down.
        /// </summary>
        static void Fold(List<Transform> chain, int shoulder, float side, Transform space)
        {
            void Turn(int i, float degrees, Vector3 axis)
            {
                if (i < chain.Count - 1) chain[i].rotation = Quaternion.AngleAxis(degrees, axis) * chain[i].rotation;
            }
            Turn(shoulder, -side * 75f, space.forward);
            Turn(shoulder, -20f, space.right);
            Turn(shoulder + 1, -95f, space.right);
            Turn(shoulder + 2, 45f, space.right);
        }

        /// <summary>
        /// A "Boca" point at the tip of an animal's snout, where it holds the food it eats. It hangs
        /// from the bone that moves the snout, so it follows the head.
        /// </summary>
        static void AddMouth(string word, GameObject model)
        {
            var definition = Definition(word);
            if (definition == null || !definition.HasTag("animal")) return;
            var space = model.transform.parent;
            Vector3 tip = Vector3.zero;
            Transform holder = null;
            float best = float.MinValue;
            void Consider(Vector3 world, Transform owner)
            {
                var p = space.InverseTransformPoint(world);
                // The snout is the front of the upper body (models face +Z, one unit tall).
                if (p.y < 0.45f || p.z <= best) return;
                best = p.z;
                tip = p;
                holder = owner;
            }
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                var vertices = baked.vertices;
                var weights = skinned.sharedMesh.boneWeights;
                for (int i = 0; i < vertices.Length; i++)
                    Consider(skinned.transform.TransformPoint(vertices[i]), skinned.bones[weights[i].boneIndex0]);
                Object.DestroyImmediate(baked);
            }
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                foreach (var v in filter.sharedMesh.vertices) Consider(filter.transform.TransformPoint(v), filter.transform);
            if (holder == null) return;

            var mouth = new GameObject("Boca").transform;
            mouth.SetParent(holder, false);
            mouth.position = space.TransformPoint(tip + new Vector3(0f, -0.04f, -0.04f));
        }

        static bool IsDownward(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return -d.y > new Vector2(d.x, d.z).magnitude;
        }

        /// <summary>
        /// Adds bones to a skinned mesh: new transforms, their bind poses, and vertex weights
        /// moved onto them. The edited mesh is saved next to the model as &lt;word&gt;_rig.asset.
        /// </summary>
        class SkinRig
        {
            readonly string word;
            readonly SkinnedMeshRenderer skinned;
            readonly Transform space;
            readonly List<Transform> bones;
            readonly List<Matrix4x4> bindposes;
            readonly BoneWeight[] weights;
            readonly Vector3[] vertices;
            bool changed;

            public SkinRig(string word, SkinnedMeshRenderer skinned, Transform space)
            {
                this.word = word;
                this.skinned = skinned;
                this.space = space;
                bones = skinned.bones.ToList();
                bindposes = skinned.sharedMesh.bindposes.ToList();
                weights = skinned.sharedMesh.boneWeights;
                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                vertices = baked.vertices.Select(v => space.InverseTransformPoint(skinned.transform.TransformPoint(v))).ToArray();
                Object.DestroyImmediate(baked);
            }

            public float WeightOf(Transform bone)
            {
                int index = bones.IndexOf(bone);
                return weights.Sum(w => Get(w, index));
            }

            /// <summary>Three bones down the mesh behind <paramref name="startZ"/>, if there is a tail there.</summary>
            public List<Transform> AddTail(float startZ)
            {
                var tailVertices = Enumerable.Range(0, vertices.Length).Where(i => vertices[i].z < startZ).ToList();
                if (tailVertices.Count < vertices.Length * 0.03f) return null;
                float endZ = tailVertices.Min(i => vertices[i].z);
                if (startZ - endZ < 0.15f) return null;

                int parentIndex = tailVertices.GroupBy(i => Dominant(weights[i])).OrderByDescending(g => g.Count()).First().Key;
                const int count = 3;
                var tail = new List<Transform>();
                var parent = bones[parentIndex];
                for (int k = 0; k < count; k++)
                {
                    float z = Mathf.Lerp(startZ, endZ, (float)k / count);
                    var slice = tailVertices.Where(i => Mathf.Abs(vertices[i].z - z) < (startZ - endZ) / (count * 2)).ToList();
                    var center = slice.Count > 0 ? slice.Aggregate(Vector3.zero, (s, i) => s + vertices[i]) / slice.Count : space.InverseTransformPoint(parent.position);
                    parent = AddBone($"Tail{k}", parent, new Vector3(center.x, center.y, z));
                    tail.Add(parent);
                }

                foreach (int i in tailVertices)
                {
                    float u = (startZ - vertices[i].z) / (startZ - endZ);
                    var share = new Dictionary<int, float>();
                    for (int k = 0; k < count; k++)
                    {
                        float hat = k == count - 1 && u * count > k ? 1f : Mathf.Max(0f, 1f - Mathf.Abs(u * count - k));
                        if (hat > 0f) share[bones.IndexOf(tail[k])] = hat;
                    }
                    // Fade in from the hips so the base of the tail does not crease.
                    weights[i] = Mix(weights[i], share, Mathf.SmoothStep(0f, 1f, u / 0.15f));
                }
                return tail;
            }

            /// <summary>A jaw hinged under <paramref name="head"/> that takes the head's vertices below the mouth.</summary>
            public Transform AddJaw(Transform head, float mouthHeight)
            {
                // The upper teeth hang below the mouth line: white vertices stay on the head.
                var texture = new Texture2D(2, 2);
                string texturePath = $"{ObjectsRoot}/{word}/{word}_base_color.png";
                bool painted = File.Exists(texturePath) && texture.LoadImage(File.ReadAllBytes(texturePath));
                var uv = skinned.sharedMesh.uv;
                bool IsTooth(int i)
                {
                    if (!painted || uv.Length != vertices.Length) return false;
                    var c = texture.GetPixelBilinear(uv[i].x, uv[i].y);
                    return Mathf.Min(c.r, c.g, c.b) > 0.75f && Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b) < 0.15f;
                }

                int headIndex = bones.IndexOf(head);
                var hinge = space.InverseTransformPoint(head.position);
                var jaw = AddBone("Jaw", head, new Vector3(hinge.x, mouthHeight, hinge.z));
                int jawIndex = bones.Count - 1;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float onHead = Get(weights[i], headIndex);
                    if (onHead <= 0f || IsTooth(i)) continue;
                    float below = Mathf.Clamp01((mouthHeight - vertices[i].y) / 0.02f);
                    float ahead = Mathf.Clamp01((vertices[i].z - hinge.z) / 0.05f);
                    float moved = onHead * below * ahead;
                    if (moved <= 0f) continue;
                    var w = ToDictionary(weights[i]);
                    w[headIndex] -= moved;
                    w[jawIndex] = moved;
                    weights[i] = FromDictionary(w);
                }
                Object.DestroyImmediate(texture);
                return jaw;
            }

            Transform AddBone(string name, Transform parent, Vector3 position)
            {
                var bone = new GameObject(name).transform;
                bone.SetParent(parent, false);
                bone.position = space.TransformPoint(position);
                bones.Add(bone);
                bindposes.Add(bone.worldToLocalMatrix * skinned.transform.localToWorldMatrix);
                changed = true;
                return bone;
            }

            public void Save()
            {
                string path = $"{ObjectsRoot}/{word}/{word}_rig.asset";
                if (!changed)
                {
                    AssetDatabase.DeleteAsset(path);
                    return;
                }
                var mesh = Object.Instantiate(skinned.sharedMesh);
                mesh.name = $"{word}_rig";
                mesh.boneWeights = weights;
                mesh.bindposes = bindposes.ToArray();
                skinned.sharedMesh = SaveMesh(mesh, path);
                skinned.bones = bones.ToArray();
            }

            static float Get(BoneWeight w, int bone) =>
                (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f) +
                (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);

            static int Dominant(BoneWeight w) => ToDictionary(w).OrderByDescending(p => p.Value).First().Key;

            static BoneWeight Mix(BoneWeight original, Dictionary<int, float> share, float amount)
            {
                var w = ToDictionary(original);
                foreach (var key in w.Keys.ToList()) w[key] *= 1f - amount;
                float total = share.Values.Sum();
                foreach (var (bone, weight) in share)
                    w[bone] = (w.TryGetValue(bone, out float x) ? x : 0f) + weight / total * amount;
                return FromDictionary(w);
            }

            static Dictionary<int, float> ToDictionary(BoneWeight w)
            {
                var d = new Dictionary<int, float>();
                void Add(int bone, float weight) { if (weight > 0f) d[bone] = (d.TryGetValue(bone, out float x) ? x : 0f) + weight; }
                Add(w.boneIndex0, w.weight0);
                Add(w.boneIndex1, w.weight1);
                Add(w.boneIndex2, w.weight2);
                Add(w.boneIndex3, w.weight3);
                return d;
            }

            static BoneWeight FromDictionary(Dictionary<int, float> d)
            {
                var top = d.Where(p => p.Value > 0f).OrderByDescending(p => p.Value).Take(4).ToArray();
                float sum = top.Sum(p => p.Value);
                var w = new BoneWeight();
                if (top.Length > 0) { w.boneIndex0 = top[0].Key; w.weight0 = top[0].Value / sum; }
                if (top.Length > 1) { w.boneIndex1 = top[1].Key; w.weight1 = top[1].Value / sum; }
                if (top.Length > 2) { w.boneIndex2 = top[2].Key; w.weight2 = top[2].Value / sum; }
                if (top.Length > 3) { w.boneIndex3 = top[3].Key; w.weight3 = top[3].Value / sum; }
                return w;
            }
        }

        static void Transition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            var t = from.AddTransition(to);
            t.AddCondition(mode, 0, "Moving");
            t.hasExitTime = false;
            t.duration = 0.15f;
        }
    }
}
