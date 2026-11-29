using System.Collections.Generic;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// The scenery behind a level, built in code when it starts so every level shares one low-poly
    /// look: a gradient sky, ground running to the horizon, a band of trees, three ranges of hills
    /// and mountains further and further back (fading into the sky through fog) and drifting
    /// clouds. The camera's perspective gives the layers their parallax. A theme picks the colors.
    /// </summary>
    public class Backdrop : MonoBehaviour
    {
        public enum Theme { Campo, Entardecer, Montanhas, Floresta }

        public Theme theme;
        [Tooltip("Horizontal span of the level; the layers reach past it as far as the camera can see.")]
        public float minX = -20f, maxX = 40f;
        public int seed = 1;
        public Shader skyShader;
        public Shader flatShader;

        class Palette
        {
            public Color top, horizon, ground, trees, trunks, near, mid, far, snow = Color.white, sun;
            public bool pines, snowCaps;
            // The top of the view is about 35 m up at the mountains' distance.
            public float mountainHeight = 26f, treeDensity = 1f;
            public int clouds = 8;
        }

        static Palette PaletteOf(Theme theme) => theme switch
        {
            Theme.Entardecer => new Palette
            {
                top = new Color(0.36f, 0.42f, 0.72f), horizon = new Color(0.98f, 0.72f, 0.52f),
                ground = new Color(0.52f, 0.55f, 0.33f), trees = new Color(0.27f, 0.36f, 0.27f), trunks = new Color(0.33f, 0.24f, 0.2f),
                near = new Color(0.47f, 0.47f, 0.38f), mid = new Color(0.58f, 0.45f, 0.5f), far = new Color(0.55f, 0.45f, 0.6f),
                sun = new Color(1f, 0.82f, 0.66f), pines = true, treeDensity = 0.6f, clouds = 7,
            },
            Theme.Montanhas => new Palette
            {
                top = new Color(0.33f, 0.55f, 0.85f), horizon = new Color(0.82f, 0.88f, 0.95f),
                ground = new Color(0.5f, 0.6f, 0.42f), trees = new Color(0.2f, 0.38f, 0.3f), trunks = new Color(0.36f, 0.27f, 0.2f),
                near = new Color(0.45f, 0.55f, 0.4f), mid = new Color(0.48f, 0.52f, 0.55f), far = new Color(0.52f, 0.56f, 0.66f),
                sun = new Color(1f, 0.97f, 0.92f), pines = true, snowCaps = true, mountainHeight = 34f, treeDensity = 0.7f, clouds = 6,
            },
            Theme.Floresta => new Palette
            {
                top = new Color(0.4f, 0.62f, 0.82f), horizon = new Color(0.78f, 0.88f, 0.84f),
                ground = new Color(0.42f, 0.56f, 0.34f), trees = new Color(0.17f, 0.4f, 0.24f), trunks = new Color(0.34f, 0.24f, 0.17f),
                near = new Color(0.26f, 0.46f, 0.3f), mid = new Color(0.33f, 0.5f, 0.42f), far = new Color(0.45f, 0.58f, 0.6f),
                sun = new Color(1f, 0.96f, 0.88f), pines = true, treeDensity = 2f, mountainHeight = 26f, clouds = 7,
            },
            _ => new Palette
            {
                top = new Color(0.4f, 0.64f, 0.92f), horizon = new Color(0.84f, 0.9f, 0.96f),
                ground = new Color(0.55f, 0.66f, 0.42f), trees = new Color(0.33f, 0.56f, 0.28f), trunks = new Color(0.42f, 0.3f, 0.22f),
                near = new Color(0.48f, 0.64f, 0.38f), mid = new Color(0.45f, 0.6f, 0.48f), far = new Color(0.5f, 0.6f, 0.68f),
                sun = new Color(1f, 0.97f, 0.92f), mountainHeight = 24f, clouds = 9,
            },
        };

        System.Random random;
        Palette palette;

        void Awake() => Build();

        public void Build()
        {
            random = new System.Random(seed);
            palette = PaletteOf(theme);
            var camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = palette.horizon;
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 1000f);
                BuildSky(camera);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette.horizon;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 450f;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) light.color = palette.sun;

            BuildGround();
            BuildTrees(8f, 18f);
            BuildRange("Morros", 24f, 14f, 3f, 6f, 3.5f, palette.near, false);
            BuildRange("Serra", 60f, 30f, 7f, 15f, 8f, palette.mid, false);
            BuildRange("Montanhas", 150f, 60f, palette.mountainHeight * 0.45f, palette.mountainHeight, 18f, palette.far, palette.snowCaps);
            BuildClouds();
        }

        // ------------------------------------------------------------------ layers

        void BuildSky(Camera camera)
        {
            const float distance = 900f;
            float height = 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f;
            float width = height * 3f;
            var quad = new MeshBuilder();
            quad.Quad(0, new Vector3(-width / 2, -height / 2, 0), new Vector3(width / 2, -height / 2, 0),
                         new Vector3(width / 2, height / 2, 0), new Vector3(-width / 2, height / 2, 0));
            var sky = Part("Céu", quad.Build(), new Material(skyShader), camera.transform);
            sky.transform.localPosition = new Vector3(0, 0, distance);
            sky.transform.localRotation = Quaternion.identity;
            // The level line sits above the middle of the view by the camera's downward tilt.
            float pitch = camera.transform.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
            float horizon = 0.5f + distance * Mathf.Tan(pitch * Mathf.Deg2Rad) / height;
            var material = sky.GetComponent<MeshRenderer>().sharedMaterial;
            material.SetColor("_TopColor", palette.top);
            material.SetColor("_HorizonColor", palette.horizon);
            material.SetFloat("_Horizon", Mathf.Clamp01(horizon));
        }

        void BuildGround()
        {
            float margin = Reach(400f);
            var ground = new MeshBuilder();
            ground.Quad(0, new Vector3(minX - margin, -0.02f, 3f), new Vector3(minX - margin, -0.02f, 400f),
                           new Vector3(maxX + margin, -0.02f, 400f), new Vector3(maxX + margin, -0.02f, 3f));
            Part("Chão ao longe", ground.Build(), Flat(palette.ground), transform);
        }

        /// <summary>Round trees (or pines) standing on the ground between the play area and the hills.</summary>
        void BuildTrees(float z0, float z1)
        {
            var trees = new MeshBuilder();
            float x0 = minX - Reach(z1), x1 = maxX + Reach(z1);
            for (float x = x0; x < x1; x += Range(2.5f, 7f) / palette.treeDensity)
            {
                var foot = new Vector3(x + Range(-1f, 1f), 0f, Range(z0, z1));
                float size = Range(2.2f, 4.5f);
                trees.Box(1, foot + Vector3.up * size * 0.2f, new Vector3(size * 0.08f, size * 0.4f, size * 0.08f));
                if (palette.pines)
                {
                    for (int tier = 0; tier < 3; tier++)
                    {
                        float radius = size * (0.36f - tier * 0.08f);
                        trees.Cone(0, foot + Vector3.up * size * (0.3f + tier * 0.22f), radius, size * 0.4f, 6, (float)random.NextDouble() * 60f);
                    }
                }
                else trees.Blob(0, foot + Vector3.up * size * 0.62f, new Vector3(size * 0.38f, size * 0.32f, size * 0.38f), random);
            }
            Part("Árvores ao fundo", trees.Build(), new[] { Flat(palette.trees), Flat(palette.trunks) }, transform);
        }

        /// <summary>
        /// A range of hills from <paramref name="z"/> back by <paramref name="depth"/>: a low-poly grid
        /// whose middle rows rise to a ridge. Snowy peaks get their own white submesh.
        /// </summary>
        void BuildRange(string name, float z, float depth, float low, float high, float step, Color color, bool snow)
        {
            float x0 = minX - Reach(z + depth), x1 = maxX + Reach(z + depth);
            var xs = new List<float>();
            for (float x = x0; x < x1 + step; x += step * Range(0.7f, 1.3f)) xs.Add(x);
            float[] rows = { 0f, 0.35f, 0.6f, 1f };
            float[] lift = { 0f, 0.75f, 1f, 0.35f };
            float offset = Range(0f, 1000f);
            var grid = new Vector3[xs.Count, rows.Length];
            for (int i = 0; i < xs.Count; i++)
            {
                float n = Mathf.PerlinNoise(xs[i] / (step * 4f) + offset, offset * 0.5f);
                float ridge = Mathf.Lerp(low, high, n * n * 1.4f);
                for (int r = 0; r < rows.Length; r++)
                {
                    float jitter = r == 0 ? 0f : Range(-0.15f, 0.15f) * step;
                    float y = r == 0 ? 0f : ridge * lift[r] * Range(0.85f, 1.1f);
                    grid[i, r] = new Vector3(xs[i] + jitter, y, z + rows[r] * depth + jitter);
                }
            }

            float snowLine = high * 0.72f;
            var range = new MeshBuilder();
            for (int i = 0; i < xs.Count - 1; i++)
                for (int r = 0; r < rows.Length - 1; r++)
                {
                    var a = grid[i, r]; var b = grid[i, r + 1]; var c = grid[i + 1, r + 1]; var d = grid[i + 1, r];
                    // Alternate the diagonal so the facets don't line up.
                    if ((i + r) % 2 == 0) { Triangle(range, a, b, c, snow, snowLine); Triangle(range, a, c, d, snow, snowLine); }
                    else { Triangle(range, a, b, d, snow, snowLine); Triangle(range, b, c, d, snow, snowLine); }
                }
            Part(name, range.Build(), new[] { Flat(color), Flat(palette.snow) }, transform);
        }

        static void Triangle(MeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, bool snow, float snowLine) =>
            mesh.Triangle(snow && (a.y + b.y + c.y) / 3f > snowLine ? 1 : 0, a, b, c);

        void BuildClouds()
        {
            var clouds = new GameObject("Nuvens").transform;
            clouds.SetParent(transform, false);
            var material = Flat(Color.white);
            material.SetFloat("_AmbientBoost", 1.5f);
            float x0 = minX - Reach(140f), x1 = maxX + Reach(140f);
            for (int i = 0; i < palette.clouds; i++)
            {
                var cloud = new MeshBuilder();
                int puffs = random.Next(3, 6);
                float size = Range(5f, 10f);
                for (int p = 0; p < puffs; p++)
                {
                    var center = new Vector3((p - puffs / 2f) * size * 0.55f, Range(-0.3f, 0.6f) * size * 0.3f, Range(-1f, 1f) * size * 0.2f);
                    float r = size * Range(0.4f, 0.65f);
                    cloud.Blob(0, center, new Vector3(r, r * 0.6f, r * 0.8f), random);
                }
                var go = Part("Nuvem", cloud.Build(), material, clouds);
                go.transform.position = new Vector3(Range(x0, x1), Range(16f, 34f), Range(80f, 160f));
                var drift = go.AddComponent<Drift>();
                drift.speed = Range(0.3f, 0.9f);
                drift.minX = x0;
                drift.maxX = x1;
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>How far left or right of the level the camera can see at depth <paramref name="z"/>.</summary>
        static float Reach(float z) => (z + 15f) * 0.7f + 10f;

        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        Material Flat(Color color)
        {
            var material = new Material(flatShader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Cull", 0f); // seen from either side, whatever the winding
            return material;
        }

        static GameObject Part(string name, Mesh mesh, Material material, Transform parent) => Part(name, mesh, new[] { material }, parent);

        static GameObject Part(string name, Mesh mesh, Material[] materials, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (materials.Length > mesh.subMeshCount) System.Array.Resize(ref materials, mesh.subMeshCount);
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>Slides a cloud sideways, wrapping around the level's span.</summary>
        public class Drift : MonoBehaviour
        {
            public float speed, minX, maxX;

            void Update()
            {
                var p = transform.position;
                p.x += speed * Time.deltaTime;
                if (p.x > maxX) p.x = minX;
                transform.position = p;
            }
        }

        /// <summary>Collects triangles per submesh. The shader shades each triangle flat, so vertices are shared freely.</summary>
        class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int>[] triangles = { new List<int>(), new List<int>() };

            public void Triangle(int sub, Vector3 a, Vector3 b, Vector3 c)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles[sub].Add(i); triangles[sub].Add(i + 1); triangles[sub].Add(i + 2);
            }

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(sub, a, b, c);
                Triangle(sub, a, c, d);
            }

            public void Box(int sub, Vector3 center, Vector3 size)
            {
                var h = size * 0.5f;
                Vector3 V(float x, float y, float z) => center + Vector3.Scale(h, new Vector3(x, y, z));
                Quad(sub, V(-1, -1, -1), V(-1, 1, -1), V(1, 1, -1), V(1, -1, -1));
                Quad(sub, V(1, -1, 1), V(1, 1, 1), V(-1, 1, 1), V(-1, -1, 1));
                Quad(sub, V(-1, -1, 1), V(-1, 1, 1), V(-1, 1, -1), V(-1, -1, -1));
                Quad(sub, V(1, -1, -1), V(1, 1, -1), V(1, 1, 1), V(1, -1, 1));
            }

            public void Cone(int sub, Vector3 baseCenter, float radius, float height, int sides, float turn)
            {
                var tip = baseCenter + Vector3.up * height;
                for (int s = 0; s < sides; s++)
                {
                    float a0 = (turn + 360f * s / sides) * Mathf.Deg2Rad, a1 = (turn + 360f * (s + 1) / sides) * Mathf.Deg2Rad;
                    var p0 = baseCenter + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                    var p1 = baseCenter + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                    Triangle(sub, p0, tip, p1);
                    Triangle(sub, p1, baseCenter, p0);
                }
            }

            /// <summary>A lumpy low-poly ball (an icosahedron split once, its corners pushed in and out).</summary>
            public void Blob(int sub, Vector3 center, Vector3 radii, System.Random random)
            {
                int salt = random.Next();
                foreach (var (a, b, c) in Icosphere())
                {
                    Vector3 P(Vector3 v)
                    {
                        // Same corner, same push: neighbouring faces stay joined.
                        float k = 0.85f + 0.3f * Hash(v, salt);
                        return center + Vector3.Scale(v * k, radii);
                    }
                    Triangle(sub, P(a), P(b), P(c));
                }
            }

            static float Hash(Vector3 v, int salt)
            {
                int h = Mathf.RoundToInt(v.x * 1000f) * 73856093 ^ Mathf.RoundToInt(v.y * 1000f) * 19349663 ^ Mathf.RoundToInt(v.z * 1000f) * 83492791 ^ salt;
                return (h & 0xffff) / 65535f;
            }

            static List<(Vector3, Vector3, Vector3)> icosphere;

            static List<(Vector3, Vector3, Vector3)> Icosphere()
            {
                if (icosphere != null) return icosphere;
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                var v = new[]
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                icosphere = new List<(Vector3, Vector3, Vector3)>();
                for (int i = 0; i < f.Length; i += 3)
                {
                    var a = v[f[i]].normalized; var b = v[f[i + 1]].normalized; var c = v[f[i + 2]].normalized;
                    var ab = (a + b).normalized; var bc = (b + c).normalized; var ca = (c + a).normalized;
                    icosphere.Add((a, ab, ca)); icosphere.Add((ab, b, bc)); icosphere.Add((ca, bc, c)); icosphere.Add((ab, bc, ca));
                }
                return icosphere;
            }

            public Mesh Build()
            {
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                int used = triangles[1].Count > 0 ? 2 : 1;
                mesh.subMeshCount = used;
                for (int s = 0; s < used; s++) mesh.SetTriangles(triangles[s], s);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
