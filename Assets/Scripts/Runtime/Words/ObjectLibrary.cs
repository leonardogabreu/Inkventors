using System.Collections.Generic;
using UnityEngine;

namespace Inkventors.Words
{
    /// <summary>Every object the game knows, searchable by any of its words.</summary>
    [CreateAssetMenu(menuName = "Inkventors/Object Library")]
    public class ObjectLibrary : ScriptableObject
    {
        public List<ObjectDefinition> objects = new List<ObjectDefinition>();

        Dictionary<string, ObjectDefinition> index;

        public ObjectDefinition Get(string id) => objects.Find(d => d != null && d.id == id);

        public bool TryFind(string typed, out ObjectDefinition definition)
        {
            if (index == null) BuildIndex();
            foreach (string key in WordNormalizer.Candidates(typed))
                if (index.TryGetValue(key, out definition))
                    return true;
            definition = null;
            return false;
        }

        public void BuildIndex()
        {
            index = new Dictionary<string, ObjectDefinition>();
            foreach (var def in objects)
            {
                if (def == null || !def.spawnable) continue;
                Add(def.id, def);
                Add(def.displayName, def);
                if (def.words == null) continue;
                foreach (var word in def.words) Add(word, def);
            }
        }

        void Add(string word, ObjectDefinition def)
        {
            string key = WordNormalizer.Normalize(word);
            if (key.Length == 0) return;
            if (index.TryGetValue(key, out var existing) && existing != def)
                Debug.LogWarning($"[Inkventors] '{word}' is used by both {existing.id} and {def.id}; keeping {existing.id}.");
            else
                index[key] = def;
        }

        void OnValidate() => index = null;
    }
}
