using System.Collections.Generic;
using System.IO;
using UnityEditor;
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

        public static Bounds GetRendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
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
            var body = root.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }
    }
}
