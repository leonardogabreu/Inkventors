using UnityEngine;

namespace Inkventors.Words
{
    /// <summary>One thing the player can create by writing its name.</summary>
    [CreateAssetMenu(menuName = "Inkventors/Object Definition")]
    public class ObjectDefinition : ScriptableObject
    {
        [Tooltip("Stable id; matches the folder in Assets/Art/Objects.")]
        public string id;

        [Tooltip("Name shown to the player, with accents.")]
        public string displayName;

        [Tooltip("Words and synonyms that create this object (accents and plurals are handled automatically).")]
        public string[] words;

        [Tooltip("Height in meters (1 unit = 1 meter).")]
        public float height = 1f;

        [Tooltip("Mass in kg for physics.")]
        public float mass = 10f;

        [Tooltip("Stays fixed on the ground where it appears (trees, houses) instead of falling and being pushed.")]
        public bool anchored;

        public GameObject prefab;
    }
}
