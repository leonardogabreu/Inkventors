using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Inkventors.EditorTools
{
    /// <summary>
    /// Renders preview PNGs of the object prefabs (one per object plus a lineup)
    /// into ArtSource/Previews, so the art can be reviewed without opening the Editor.
    /// Batch: Unity -batchmode -projectPath . -executeMethod Inkventors.EditorTools.PreviewRenderer.BuildAndRenderBatch
    /// </summary>
    public static class PreviewRenderer
    {
        const string OutputDir = "ArtSource/Previews";
        static readonly Color Background = new Color(0.86f, 0.87f, 0.89f);

        public static void BuildAndRenderBatch()
        {
            try
            {
                ObjectPrefabBuilder.BuildAll();
                RenderAll();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Inkventors/Render Object Previews")]
        public static void RenderAll()
        {
            // Otherwise brand-new shader variants render black while compiling in the background.
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();
            var camera = CreateCamera();
            CreateGround();

            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { ObjectPrefabBuilder.PrefabsRoot });
            var lineup = new GameObject("Lineup");
            float x = 0;

            foreach (var guid in guids)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.localScale = Vector3.one * DefaultHeight(prefab.name);

                Frame(camera, ObjectPrefabBuilder.GetRendererBounds(instance));
                Save(camera, 1024, 1024, $"{OutputDir}/{prefab.name}.png");

                var bounds = ObjectPrefabBuilder.GetRendererBounds(instance);
                instance.transform.SetParent(lineup.transform, true);
                instance.transform.position = new Vector3(x + bounds.extents.x, 0, 0);
                x += bounds.size.x + 0.4f;
                instance.SetActive(false);
            }

            foreach (Transform child in lineup.transform) child.gameObject.SetActive(true);
            Frame(camera, ObjectPrefabBuilder.GetRendererBounds(lineup), 0.75f);
            Save(camera, 1600, 900, $"{OutputDir}/_lineup.png");
            Debug.Log($"[Inkventors] Rendered {guids.Length} previews to {OutputDir}");
        }

        // Temporary until object definitions carry their own size.
        static float DefaultHeight(string word) => word switch
        {
            "arvore" => 2.6f,
            "gota_dagua" => 0.6f,
            _ => 1.6f,
        };

        static void SetupLighting()
        {
            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            var ambient = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = sh;
        }

        static Camera CreateCamera()
        {
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            return camera;
        }

        static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 10f;
            var mat = new Material(Shader.Find("Inkventors/FlatLit")) { color = Background };
            ground.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // Three-quarter view from the front, slightly above. Models keep Unity's
        // convention of facing +Z, so the camera sits on the +Z side.
        static void Frame(Camera camera, Bounds bounds, float padding = 0.95f)
        {
            var dir = Quaternion.Euler(-12f, 25f, 0f) * Vector3.forward;
            float radius = bounds.extents.magnitude * padding;
            float distance = radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            camera.transform.position = bounds.center + dir * distance;
            camera.transform.LookAt(bounds.center);
        }

        static void Save(Camera camera, int width, int height, string path)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            camera.targetTexture = rt;
            camera.aspect = (float)width / height;
            camera.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;

            File.WriteAllBytes(path, tex.EncodeToPNG());
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
