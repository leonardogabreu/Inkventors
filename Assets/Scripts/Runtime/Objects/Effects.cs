using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>
    /// Low-poly particle bursts made of small flat-lit cubes, so effects match the art style
    /// without a separate particle shader.
    /// </summary>
    public static class Effects
    {
        static Material baseMaterial;
        static readonly System.Collections.Generic.Dictionary<Color, Material> materials = new();

        public static void Burst(Vector3 position, Color color, int count = 10, float speed = 2.5f, float size = 0.18f, float gravity = 0f)
        {
            var root = new GameObject("Efeito");
            root.transform.position = position;
            var burst = root.AddComponent<EffectBurst>();
            burst.gravity = gravity;
            var material = MaterialFor(color);
            for (int i = 0; i < count; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(cube.GetComponent<Collider>());
                cube.GetComponent<Renderer>().sharedMaterial = material;
                cube.transform.SetParent(root.transform, false);
                cube.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.3f);
                cube.transform.localRotation = Random.rotation;
                var dir = Random.onUnitSphere;
                dir.z *= 0.3f;
                burst.Add(cube.transform, dir * speed * Random.Range(0.5f, 1f));
            }
        }

        public static void Smoke(Vector3 position) => Burst(position, new Color(0.85f, 0.87f, 0.9f), 12, 1.2f, 0.25f, -1.5f);
        public static void Explosion(Vector3 position) => Burst(position, new Color(1f, 0.55f, 0.15f), 22, 6f, 0.3f);
        public static void Sparkle(Vector3 position) => Burst(position, new Color(1f, 0.85f, 0.25f), 14, 3f, 0.14f);
        public static void Debris(Vector3 position, Color color) => Burst(position, color, 16, 5f, 0.3f, 9.8f);

        static Material MaterialFor(Color color)
        {
            if (materials.TryGetValue(color, out var cached) && cached != null) return cached;
            if (baseMaterial == null) baseMaterial = new Material(Shader.Find("Inkventors/FlatLit"));
            var material = new Material(baseMaterial) { color = color };
            materials[color] = material;
            return material;
        }
    }

    public class EffectBurst : MonoBehaviour
    {
        public float lifetime = 0.8f;
        public float gravity;

        readonly System.Collections.Generic.List<(Transform t, Vector3 v, Vector3 scale)> parts = new();
        float age;

        public void Add(Transform part, Vector3 velocity) => parts.Add((part, velocity, part.localScale));

        void Update()
        {
            age += Time.deltaTime;
            float k = 1f - age / lifetime;
            for (int i = 0; i < parts.Count; i++)
            {
                var (t, v, s) = parts[i];
                v.y -= gravity * Time.deltaTime;
                parts[i] = (t, v, s);
                t.localPosition += v * Time.deltaTime;
                t.localScale = s * Mathf.Max(0f, k);
            }
            if (age >= lifetime) Destroy(gameObject);
        }
    }
}
