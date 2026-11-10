using System;
using System.IO;
using System.Linq;
using Inkventors.Gameplay;
using Inkventors.UI;
using Inkventors.Words;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Prototype.unity from code: a small 2.5D level with a high ledge
    /// and a goal the player can only reach by creating objects to climb on.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Prototype.unity";
        const string MaterialsDir = "Assets/Art/Materials";
        const string UiDir = "Assets/UI";
        static readonly Color SkyColor = new Color(0.80f, 0.86f, 0.92f);

        [MenuItem("Inkventors/Build Prototype Scene")]
        public static void Build()
        {
            var library = ObjectCatalogSync.Sync();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            new GameObject("Ambiente").AddComponent<SceneAmbient>().Apply();
            RenderSettings.skybox = null;

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

            BuildLevel();
            var player = BuildPlayer(new Vector3(-6f, 0f, 0f));

            var spawner = new GameObject("Criador").AddComponent<ObjectSpawner>();
            spawner.library = library;
            spawner.anchor = player.transform;

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            camera.fieldOfView = 35f;
            var follow = camera.gameObject.AddComponent<CameraFollow>();
            follow.target = player.transform;
            camera.transform.position = player.transform.position + follow.offset;
            camera.transform.rotation = Quaternion.Euler(6f, 0f, 0f);

            var ui = BuildUI(spawner, player.GetComponent<PlayerController>());

            var goal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            goal.name = "Objetivo";
            goal.transform.position = new Vector3(13f, 5f, 0f);
            goal.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            goal.transform.localScale = Vector3.one * 0.6f;
            goal.GetComponent<Renderer>().sharedMaterial = Mat("Objetivo", new Color(1f, 0.78f, 0.15f));
            goal.GetComponent<Collider>().isTrigger = true;
            var trigger = goal.AddComponent<GoalTrigger>();
            trigger.ui = ui;

            EditorSceneManager.SaveScene(scene, ScenePath);
            SetAsFirstBuildScene();
            Debug.Log($"[Inkventors] Built {ScenePath}");
        }

        static void BuildLevel()
        {
            var level = new GameObject("Fase").transform;
            var ground = Mat("Chao", new Color(0.55f, 0.63f, 0.45f));
            var stone = Mat("Pedra", new Color(0.62f, 0.60f, 0.58f));

            Box("Chao", level, new Vector3(0f, -5f, 0f), new Vector3(60f, 10f, 6f), ground);
            Box("Degrau", level, new Vector3(-12f, 0.75f, 0f), new Vector3(3f, 1.5f, 6f), stone);
            Box("Plataforma Alta", level, new Vector3(13f, 2f, 0f), new Vector3(6f, 4f, 6f), stone);
            Box("Parede Esquerda", level, new Vector3(-30.5f, 5f, 0f), new Vector3(1f, 10f, 6f), stone);
            Box("Parede Direita", level, new Vector3(30.5f, 5f, 0f), new Vector3(1f, 10f, 6f), stone);
        }

        static GameObject BuildPlayer(Vector3 position)
        {
            var player = new GameObject("Jogador");
            player.transform.position = position;

            var collider = player.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.9f, 0f);
            collider.height = 1.8f;
            collider.radius = 0.35f;
            collider.sharedMaterial = NoFriction();

            var body = player.AddComponent<Rigidbody>();
            body.mass = 60f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Corpo";
            UnityEngine.Object.DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(visual, false);
            capsule.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            capsule.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            capsule.GetComponent<Renderer>().sharedMaterial = Mat("Jogador", new Color(0.93f, 0.45f, 0.25f));

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Frente";
            UnityEngine.Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(visual, false);
            nose.transform.localPosition = new Vector3(0f, 1.4f, 0.33f);
            nose.transform.localScale = new Vector3(0.4f, 0.15f, 0.15f);
            nose.GetComponent<Renderer>().sharedMaterial = Mat("Detalhe", new Color(0.2f, 0.22f, 0.26f));

            var controller = player.AddComponent<PlayerController>();
            controller.visual = visual;
            return player;
        }

        static WordInputUI BuildUI(ObjectSpawner spawner, PlayerController player)
        {
            Directory.CreateDirectory(UiDir);
            string themePath = $"{UiDir}/InkventorsTheme.tss";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath);
            }

            string panelPath = $"{UiDir}/PanelSettings.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);

            var go = new GameObject("UI");
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var ui = go.AddComponent<WordInputUI>();
            ui.spawner = spawner;
            ui.player = player;
            return ui;
        }

        static void Box(string name, Transform parent, Vector3 center, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.isStatic = true;
            box.transform.SetParent(parent, false);
            box.transform.position = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Material Mat(string name, Color color)
        {
            Directory.CreateDirectory(MaterialsDir);
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Inkventors/FlatLit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static PhysicsMaterial NoFriction()
        {
            string path = $"{MaterialsDir}/SemAtrito.asset";
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                Directory.CreateDirectory(MaterialsDir);
                mat = new PhysicsMaterial("SemAtrito")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                };
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        static void SetAsFirstBuildScene()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---- Batch-mode check: build everything and confirm typed words find their objects. ----
        // (Visual checks use the live Editor's Game view; batch-mode renders of this scene come out black.)

        public static void BuildAndSmokeTestBatch()
        {
            try
            {
                ObjectPrefabBuilder.BuildAll();
                Build();
                int failures = SmokeTest();
                EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static int SmokeTest()
        {
            var library = AssetDatabase.LoadAssetAtPath<ObjectLibrary>(ObjectCatalogSync.LibraryPath);
            library.BuildIndex();
            var expected = new (string typed, string id)[]
            {
                ("Dinossauro", "dinossauro"), ("as árvores", "arvore"), ("uma gota d'água", "gota_dagua"),
                ("T-Rex", "dinossauro"), ("nuvem", null),
            };
            int failures = 0;
            foreach (var (typed, id) in expected)
            {
                string found = library.TryFind(typed, out var def) ? def.id : null;
                bool ok = found == id && (def == null || def.prefab != null);
                if (!ok) failures++;
                Debug.Log($"[Inkventors] Smoke {(ok ? "OK" : "FAIL")}: '{typed}' -> {found ?? "not found"}");
            }
            return failures;
        }
    }
}
