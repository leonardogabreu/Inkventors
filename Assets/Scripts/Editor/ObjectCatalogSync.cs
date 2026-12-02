using System;
using System.IO;
using Inkventors.Words;
using UnityEditor;
using UnityEngine;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// ArtSource/ObjectCatalog.json is the source of truth for words, sizes and physics.
    /// This writes one ObjectDefinition asset per entry plus the ObjectLibrary the game reads.
    /// </summary>
    public static class ObjectCatalogSync
    {
        const string CatalogPath = "ArtSource/ObjectCatalog.json";
        public const string DefinitionsDir = "Assets/Data/Objects";
        public const string LibraryPath = "Assets/Data/ObjectLibrary.asset";
        const string CommonWordsPath = "Assets/Data/PalavrasComuns.txt";

        [Serializable]
        class Catalog { public Entry[] objects; }

        [Serializable]
        class Entry
        {
            public string id;
            public string displayName;
            public string[] words;
            public bool spawnable = true;
            public float height = 1f;
            public float length;
            public float mass = 10f;
            public bool anchored;
            public float yaw = 155f;
            public string[] tags;
            public string food;
            public string eats;
        }

        [MenuItem("Inkventors/Rebuild Objects (prefabs + catalog)")]
        public static void RebuildAll()
        {
            ObjectPrefabBuilder.BuildAll();
            Sync();
        }

        public static ObjectLibrary Sync()
        {
            var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(CatalogPath));
            Directory.CreateDirectory(DefinitionsDir);

            var library = AssetDatabase.LoadAssetAtPath<ObjectLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ObjectLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.objects.Clear();
            library.commonWords = AssetDatabase.LoadAssetAtPath<TextAsset>(CommonWordsPath);

            foreach (var entry in catalog.objects)
            {
                string path = $"{DefinitionsDir}/{entry.id}.asset";
                var def = AssetDatabase.LoadAssetAtPath<ObjectDefinition>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<ObjectDefinition>();
                    AssetDatabase.CreateAsset(def, path);
                }
                def.id = entry.id;
                def.displayName = entry.displayName;
                def.words = entry.words ?? Array.Empty<string>();
                def.spawnable = entry.spawnable;
                def.height = entry.height;
                def.length = entry.length;
                def.mass = entry.mass;
                def.anchored = entry.anchored;
                def.yaw = entry.yaw;
                def.tags = entry.tags ?? Array.Empty<string>();
                def.food = entry.food;
                def.eats = entry.eats;
                def.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ObjectPrefabBuilder.PrefabsRoot}/{entry.id}.prefab");
                if (def.prefab == null)
                    Debug.LogWarning($"[Inkventors] No prefab for '{entry.id}' yet; it will not be spawnable.");
                else
                    library.objects.Add(def);
                EditorUtility.SetDirty(def);
            }

            EditorUtility.SetDirty(library);
            library.BuildIndex();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Inkventors] Catalog synced: {library.objects.Count} spawnable objects.");
            return library;
        }
    }
}
