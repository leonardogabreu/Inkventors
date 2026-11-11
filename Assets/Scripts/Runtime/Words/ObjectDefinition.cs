using System;
using UnityEngine;

namespace Inkventors.Words
{
    /// <summary>One thing that exists in the game: created by writing its name, or placed by a level.</summary>
    [CreateAssetMenu(menuName = "Inkventors/Object Definition")]
    public class ObjectDefinition : ScriptableObject
    {
        [Tooltip("Stable id; matches the folder in Assets/Art/Objects.")]
        public string id;

        [Tooltip("Name shown to the player, with accents.")]
        public string displayName;

        [Tooltip("Words and synonyms that create this object (accents and plurals are handled automatically).")]
        public string[] words;

        [Tooltip("False for level pieces (gates, walls, the star) that the player cannot write.")]
        public bool spawnable = true;

        [Tooltip("Height in meters (1 unit = 1 meter).")]
        public float height = 1f;

        [Tooltip("When above zero, the object is scaled to this length along X instead of using the height.")]
        public float length;

        [Tooltip("Mass in kg for physics.")]
        public float mass = 10f;

        [Tooltip("Stays fixed where it appears (trees, ladders) instead of falling and being pushed.")]
        public bool anchored;

        [Tooltip("Yaw when created. Models face +Z; 155 turns them three-quarters toward the camera, 180 straight at it.")]
        public float yaw = 155f;

        [Tooltip("Properties that give the object its behavior: carregavel, comida, escalavel, elastico, pesado, ponte, " +
                 "apaga_fogo, inflamavel, fogo, chave, explosivo, corta, cortavel, quebravel, flutua, animal, voa.")]
        public string[] tags = Array.Empty<string>();

        [Tooltip("For food: fruta, carne, doce or queijo.")]
        public string food;

        [Tooltip("For animals: the food type they go after.")]
        public string eats;

        public GameObject prefab;

        public bool HasTag(string tag) => tags != null && Array.IndexOf(tags, tag) >= 0;
    }
}
