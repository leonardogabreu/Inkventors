using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Inkventors.Gameplay;
using Inkventors.Objects;
using Inkventors.UI;
using Inkventors.Words;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// Builds every level scene from code (Assets/Scenes/Levels) and sets the build order.
    /// Edit the level methods below and run Inkventors → Build All Levels.
    /// </summary>
    public static class LevelBuilder
    {
        const string ScenesDir = "Assets/Scenes/Levels";
        const string MaterialsDir = "Assets/Art/Materials";
        const string UiDir = "Assets/UI";
        static readonly Color SkyColor = new Color(0.80f, 0.86f, 0.92f);

        static ObjectLibrary library;
        static Transform level;

        [MenuItem("Inkventors/Build All Levels")]
        public static void BuildAllMenu() => BuildAll();

        public static List<string> BuildAll()
        {
            library = ObjectCatalogSync.Sync();
            Directory.CreateDirectory(ScenesDir);
            var scenes = new List<string>
            {
                Build("Fase01_PrimeirosTracos", PrimeirosTracos),
                Build("Fase02_FazendeiraFaminta", FazendeiraFaminta),
                Build("Fase03_FogoNoTunel", FogoNoTunel),
                Build("Fase04_OVao", OVao),
                Build("Fase05_OPortao", OPortao),
                Build("Fase06_OGuardiao", OGuardiao),
                Build("Laboratorio", Laboratorio),
            };
            EditorBuildSettings.scenes = scenes.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Debug.Log($"[Inkventors] Built {scenes.Count} levels.");
            return scenes;
        }

        // ---------------------------------------------------------------- levels

        static void PrimeirosTracos(Rig rig)
        {
            rig.Manager(1, "Primeiros traços", "Alcance a estrela no alto da plataforma.",
                "escreva o nome de algo que ajude a subir, como uma escada.");
            Ground(-14, 24);
            Walls(-14, 24);
            Block("Plataforma Alta", 9, 24, 0, 4.2f, Stone, grassTop: true);
            Star(16, 5.4f);
            Scenery(-12, 8, 1);
            AddBackdrop(Backdrop.Theme.Campo, -14, 24, 1);
            rig.PlayerAt(-8);
        }

        static void FazendeiraFaminta(Rig rig)
        {
            rig.Manager(2, "A fazendeira faminta", "A fazendeira está com fome. Leve algo para ela comer!",
                "escreva uma comida, clique nela para pegar e clique na fazendeira para entregar.");
            Ground(-14, 20);
            Walls(-14, 20);
            var star = Star(12, 1.2f);
            var npc = Npc("fazendeira", 6f);
            var quest = npc.AddComponent<QuestGiver>();
            quest.npcName = "Fazendeira";
            quest.request = "Ai, que fome... Trabalhei o dia todo! Você me traz algo para comer?";
            quest.thanks = "Hmm, que delícia! Muito obrigada! Pegue esta estrela.";
            quest.wantedTag = "comida";
            quest.activateOnComplete = new[] { star };
            Scenery(-12, 18, 2);
            AddBackdrop(Backdrop.Theme.Campo, -14, 20, 2);
            rig.PlayerAt(-8);
        }

        static void FogoNoTunel(Rig rig)
        {
            rig.Manager(3, "Fogo no túnel", "Uma fogueira bloqueia o túnel. Apague o fogo para passar!",
                "o que apaga fogo? Água, gelo, um extintor...");
            Ground(-14, 24);
            Walls(-14, 24);
            Block("Rocha do Túnel", 2, 11, 2.7f, 14f, Stone, grassTop: true);
            Place("fogueira", new Vector3(6.5f, 0f, 0f));
            Star(18, 1.2f);
            Scenery(-12, 2, 3);
            Scenery(12, 22, 4);
            AddBackdrop(Backdrop.Theme.Entardecer, -14, 24, 3);
            rig.PlayerAt(-8);
        }

        static void OVao(Rig rig)
        {
            rig.Manager(4, "O vão", "Atravesse o buraco para chegar à estrela.",
                "uma ponte, um trampolim ou até um balão podem ajudar.");
            rig.manager.killHeight = -6f;
            Ground(-14, 2);
            Ground(11, 30);
            Walls(-14, 30);
            Star(22, 1.2f);
            Scenery(-12, 1, 5);
            Scenery(12, 28, 6);
            AddBackdrop(Backdrop.Theme.Montanhas, -14, 30, 4);
            rig.PlayerAt(-8);
        }

        static void OPortao(Rig rig)
        {
            rig.Manager(5, "O portão", "Passe pelo portão e pelo muro. Existe mais de um jeito!",
                "portões abrem com chaves, placas de pressão gostam de coisas pesadas e muros rachados não aguentam uma bomba.");
            Ground(-14, 28);
            Walls(-14, 28);

            var plate = PressurePlate(2f);
            var gate = Place("portao", new Vector3(8f, 0f, 0f));
            var lockedGate = gate.AddComponent<LockedGate>();
            lockedGate.plate = plate;
            Block("Muro sobre o portão", 6.6f, 9.4f, 3.55f, 14f, Stone);

            Place("muro_rachado", new Vector3(15f, 0f, 0f));
            Star(22, 1.2f);
            Scenery(-12, 0, 7);
            Scenery(17, 26, 8);
            AddBackdrop(Backdrop.Theme.Floresta, -14, 28, 5);
            rig.PlayerAt(-8);
        }

        static void OGuardiao(Rig rig)
        {
            rig.Manager(6, "O guardião", "Um cachorro bravo bloqueia a passagem. Dê um jeito de distraí-lo!",
                "do que os cachorros mais gostam de comer?");
            Ground(-14, 26);
            Walls(-14, 26);
            Block("Rocha do Corredor", 2, 12, 2.4f, 14f, Stone, grassTop: true);
            var dog = Place("cachorro", new Vector3(7.5f, 0f, 0f), 235f);
            var animal = dog.AddComponent<Animal>();
            animal.guardian = true;
            Star(19, 1.2f);
            Scenery(-12, 2, 9);
            Scenery(13, 24, 10);
            AddBackdrop(Backdrop.Theme.Floresta, -14, 26, 6);
            rig.PlayerAt(-8);
        }

        static void Laboratorio(Rig rig)
        {
            rig.Manager(7, "Laboratório livre", "Escreva o que quiser e experimente as combinações!", "");
            Ground(-24, 44);
            Walls(-24, 44);
            Block("Degrau", 14, 20, 0, 2f, Stone, grassTop: true);
            Block("Torre", 30, 36, 0, 5f, Stone, grassTop: true);
            Place("fogueira", new Vector3(24f, 0f, 0f));
            Scenery(-22, 42, 11);
            AddBackdrop(Backdrop.Theme.Campo, -24, 44, 7);
            rig.PlayerAt(-4);
        }

        // ---------------------------------------------------------------- rig

        class Rig
        {
            public LevelManager manager;
            public PlayerController player;
            public Camera camera;

            public void Manager(int number, string title, string objective, string hint)
            {
                manager.levelNumber = number;
                manager.title = title;
                manager.objective = objective;
                manager.hint = hint;
            }

            public void PlayerAt(float x)
            {
                player.transform.position = new Vector3(x, 0.05f, 0f);
                var follow = camera.GetComponent<CameraFollow>();
                camera.transform.position = player.transform.position + follow.offset;
            }
        }

        static string Build(string name, Action<Rig> fill)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Random.InitState(name.GetHashCode());
            var rig = CreateRig();
            level = new GameObject("Fase").transform;
            fill(rig);
            string path = $"{ScenesDir}/{name}.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        static Rig CreateRig()
        {
            var rig = new Rig();
            new GameObject("Ambiente").AddComponent<SceneAmbient>().Apply();
            RenderSettings.skybox = null;

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

            rig.player = BuildPlayer();

            var spawner = new GameObject("Criador").AddComponent<ObjectSpawner>();
            spawner.library = library;
            spawner.anchor = rig.player.transform;

            rig.camera = new GameObject("Main Camera").AddComponent<Camera>();
            rig.camera.tag = "MainCamera";
            rig.camera.clearFlags = CameraClearFlags.SolidColor;
            rig.camera.backgroundColor = SkyColor;
            rig.camera.fieldOfView = 35f;
            rig.camera.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
            rig.camera.gameObject.AddComponent<CameraFollow>().target = rig.player.transform;

            var panel = PanelSettingsAsset();
            var input = new GameObject("UI Escrever").AddComponent<UIDocument>();
            input.panelSettings = panel;
            var words = input.gameObject.AddComponent<WordInputUI>();
            words.spawner = spawner;
            words.player = rig.player;
            var hud = new GameObject("UI Fase").AddComponent<UIDocument>();
            hud.panelSettings = panel;
            hud.sortingOrder = 1;
            hud.gameObject.AddComponent<GameHud>();

            rig.manager = new GameObject("Gerenciador da Fase").AddComponent<LevelManager>();
            return rig;
        }

        static PlayerController BuildPlayer()
        {
            var player = new GameObject("Jogador");
            var collider = player.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.9f, 0f);
            collider.height = 1.8f;
            collider.radius = 0.35f;
            collider.sharedMaterial = NoFriction();
            player.AddComponent<Rigidbody>().mass = 60f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f);

            Animator animator = null;
            var character = CharacterBuilder.Load("protagonista");
            if (character != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(character, visual);
                animator = model.GetComponentInChildren<Animator>();
            }
            else
            {
                var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(capsule.GetComponent<Collider>());
                capsule.transform.SetParent(visual, false);
                capsule.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                capsule.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
                capsule.GetComponent<Renderer>().sharedMaterial = Mat("Jogador", new Color(0.93f, 0.45f, 0.25f));
            }

            var controller = player.AddComponent<PlayerController>();
            controller.visual = visual;
            controller.animator = animator;
            player.AddComponent<PlayerHands>();
            return controller;
        }

        // ---------------------------------------------------------------- pieces

        static Material Grass => Mat("Chao", new Color(0.55f, 0.66f, 0.42f));
        static Material Earth => Mat("Terra", new Color(0.52f, 0.40f, 0.30f));
        static Material Stone => Mat("Pedra", new Color(0.62f, 0.60f, 0.58f));

        /// <summary>Walkable ground from x0 to x1: a grass layer over deep earth.</summary>
        static void Ground(float x0, float x1)
        {
            Box("Grama", new Vector3((x0 + x1) / 2, -0.2f, 0), new Vector3(x1 - x0, 0.4f, 6f), Grass);
            Box("Terra", new Vector3((x0 + x1) / 2, -5.2f, 0), new Vector3(x1 - x0, 9.6f, 6f), Earth);
        }

        /// <summary>Invisible walls at the level's ends, with ground drawn on past them as far as the camera sees.</summary>
        static void Walls(float x0, float x1)
        {
            const float beyond = 40f;
            foreach (float x in new[] { x0 - 0.5f, x1 + 0.5f })
                Box("Limite", new Vector3(x, 6f, 0), new Vector3(1f, 30f, 6f), Stone).GetComponent<Renderer>().enabled = false;
            foreach (var (from, to) in new[] { (x0 - beyond, x0), (x1, x1 + beyond) })
            {
                Object.DestroyImmediate(Box("Grama além", new Vector3((from + to) / 2, -0.2f, 0), new Vector3(to - from, 0.4f, 6f), Grass).GetComponent<Collider>());
                Object.DestroyImmediate(Box("Terra além", new Vector3((from + to) / 2, -5.2f, 0), new Vector3(to - from, 9.6f, 6f), Earth).GetComponent<Collider>());
            }
        }

        static void Block(string name, float x0, float x1, float y0, float y1, Material material, bool grassTop = false)
        {
            Box(name, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0), new Vector3(x1 - x0, y1 - y0, 6f), material);
            if (grassTop) Box(name + " (grama)", new Vector3((x0 + x1) / 2, y1 + 0.1f, 0), new Vector3(x1 - x0, 0.2f, 6f), Grass);
        }

        static GameObject Box(string name, Vector3 center, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.isStatic = true;
            box.transform.SetParent(level, false);
            box.transform.position = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        /// <summary>Places a catalog object; its behaviors are installed when the level starts.</summary>
        static GameObject Place(string id, Vector3 position, float? yaw = null)
        {
            var def = library.Get(id);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, level);
            go.name = def.id;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw ?? def.yaw, 0f));
            go.transform.localScale = Vector3.one * def.height;
            go.AddComponent<ObjectTraits>().definition = def;
            return go;
        }

        /// <summary>A copy of an object with no physics, behind the play plane, for decoration.</summary>
        static void Decoration(string id, Vector3 position, float height, float yaw)
        {
            var def = library.Get(id);
            if (def == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, level);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Cenário " + def.id;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (go.TryGetComponent<Rigidbody>(out var body)) Object.DestroyImmediate(body);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * height;
            go.isStatic = true;
        }

        /// <summary>Sky, far ground, hills, mountains and clouds in the level's theme, built when it starts.</summary>
        static void AddBackdrop(Backdrop.Theme theme, float x0, float x1, int seed)
        {
            var backdrop = new GameObject("Fundo").AddComponent<Backdrop>();
            backdrop.transform.SetParent(level, false);
            backdrop.theme = theme;
            backdrop.minX = x0;
            backdrop.maxX = x1;
            backdrop.seed = seed;
            backdrop.skyShader = Shader.Find("Inkventors/SkyGradient");
            backdrop.flatShader = Shader.Find("Inkventors/FlatLit");
        }

        /// <summary>Trees, rocks and mushrooms behind the play area.</summary>
        static void Scenery(float x0, float x1, int seed)
        {
            Random.InitState(seed * 7919);
            for (float x = x0; x < x1; x += Random.Range(3.5f, 6.5f))
            {
                float roll = Random.value;
                if (roll < 0.55f) Decoration("arvore", new Vector3(x, 0f, Random.Range(2.2f, 2.9f)), Random.Range(2.8f, 4.2f), Random.Range(0f, 360f));
                else if (roll < 0.85f) Decoration("pedra", new Vector3(x, 0f, Random.Range(1.6f, 2.6f)), Random.Range(0.5f, 1.1f), Random.Range(0f, 360f));
                else Decoration("cogumelo", new Vector3(x, 0f, Random.Range(1.6f, 2.4f)), Random.Range(0.5f, 0.9f), Random.Range(0f, 360f));
            }
        }

        static GameObject Star(float x, float y)
        {
            var def = library.Get("estrela");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, level);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Estrela";
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (go.TryGetComponent<Rigidbody>(out var body)) Object.DestroyImmediate(body);
            go.transform.SetPositionAndRotation(new Vector3(x, y - def.height * 0.5f, 0f), Quaternion.Euler(0f, 180f, 0f));
            go.transform.localScale = Vector3.one * def.height;
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.5f, 0f);
            trigger.radius = 0.75f;
            go.AddComponent<GoalTrigger>();
            return go;
        }

        static GameObject Npc(string id, float x)
        {
            var prefab = CharacterBuilder.Load(id);
            GameObject npc;
            if (prefab != null) npc = (GameObject)PrefabUtility.InstantiatePrefab(prefab, level);
            else
            {
                npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                npc.transform.SetParent(level, false);
                Object.DestroyImmediate(npc.GetComponent<Collider>());
            }
            npc.name = "NPC " + id;
            npc.transform.SetPositionAndRotation(new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
            var collider = npc.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.85f, 0f);
            collider.height = 1.7f;
            collider.radius = 0.35f;
            return npc;
        }

        static PressurePlate PressurePlate(float x)
        {
            var root = new GameObject("Placa de Pressão");
            root.transform.SetParent(level, false);
            root.transform.position = new Vector3(x, 0f, 0f);
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Base";
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            frame.transform.localScale = new Vector3(2f, 0.08f, 2f);
            frame.GetComponent<Renderer>().sharedMaterial = Stone;
            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Placa";
            Object.DestroyImmediate(top.GetComponent<Collider>());
            top.transform.SetParent(root.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            top.transform.localScale = new Vector3(1.6f, 0.1f, 1.6f);
            top.GetComponent<Renderer>().sharedMaterial = Mat("Placa", new Color(0.95f, 0.75f, 0.2f));
            var plate = root.AddComponent<PressurePlate>();
            plate.plateVisual = top.transform;
            return plate;
        }

        static PanelSettings PanelSettingsAsset()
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
            return panel;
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
            if (mat != null) return mat;
            Directory.CreateDirectory(MaterialsDir);
            mat = new PhysicsMaterial("SemAtrito")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------------------------------------------------------------- batch check

        /// <summary>Batch mode: rebuild objects, characters and levels, then check word lookup.</summary>
        public static void RebuildEverythingBatch()
        {
            try
            {
                ObjectPrefabBuilder.BuildAll();
                CharacterBuilder.BuildAll();
                BuildAll();
                int failures = CheckWords();
                EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Inkventors/Rebuild Everything")]
        public static void RebuildEverything()
        {
            ObjectPrefabBuilder.BuildAll();
            CharacterBuilder.BuildAll();
            BuildAll();
            CheckWords();
        }

        static int CheckWords()
        {
            var lib = AssetDatabase.LoadAssetAtPath<ObjectLibrary>(ObjectCatalogSync.LibraryPath);
            lib.BuildIndex();
            var expected = new (string typed, string id)[]
            {
                ("Dinossauro", "dinossauro"), ("as árvores", "arvore"), ("uma gota d'água", "gota_dagua"),
                ("escadas", "escada"), ("um extintor", "extintor"), ("as maçãs", "maca"), ("cama elástica", "trampolim"),
                ("cachorros", "cachorro"), ("balões", "balao"), ("fogo", "fogueira"), ("estrela", null), ("nuvem", null),
            };
            int failures = 0;
            foreach (var (typed, id) in expected)
            {
                string found = lib.TryFind(typed, out var def) ? def.id : null;
                bool ok = found == id && (def == null || def.prefab != null);
                if (!ok) failures++;
                Debug.Log($"[Inkventors] Word check {(ok ? "OK" : "FAIL")}: '{typed}' -> {found ?? "not found"}");
            }
            return failures;
        }
    }
}
