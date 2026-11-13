using System.Collections.Generic;
using UnityEngine;

namespace Inkventors.UI
{
    /// <summary>
    /// A picture of one object for the object menu: rendered alone (moved for a moment to a layer
    /// only the snapshot camera sees), framed like the game camera sees it.
    /// </summary>
    public static class ObjectSnapshot
    {
        const int Layer = 31;
        static Camera camera;

        public static RenderTexture Take(GameObject subject, int size, Color background, RenderTexture target = null)
        {
            if (subject == null) return target;
            var bounds = BoundsOf(subject);

            if (target == null || target.width != size)
            {
                if (target != null) target.Release();
                target = new RenderTexture(size, size, 24) { name = "ObjectSnapshot", antiAliasing = 4 };
            }
            var cam = Camera();
            cam.targetTexture = target;
            cam.backgroundColor = background;
            // Seen from the front: frame the width and height, not the depth.
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y, 0.05f) * 1.15f;
            float distance = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            var view = UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.forward : Vector3.forward;
            cam.transform.position = bounds.center - view * distance;
            cam.transform.rotation = Quaternion.LookRotation(view, Vector3.up);
            float depth = bounds.extents.magnitude;
            cam.nearClipPlane = Mathf.Max(0.01f, distance - depth * 2f);
            cam.farClipPlane = distance + depth * 2f;

            var layers = new List<(GameObject go, int layer)>();
            foreach (var t in subject.GetComponentsInChildren<Transform>())
            {
                layers.Add((t.gameObject, t.gameObject.layer));
                t.gameObject.layer = Layer;
            }
            cam.Render();
            foreach (var (go, layer) in layers) go.layer = layer;
            cam.targetTexture = null;
            return target;
        }

        /// <summary>World bounds of what is drawn of <paramref name="subject"/>, in its current pose.</summary>
        public static Bounds BoundsOf(GameObject subject)
        {
            bool any = false;
            var bounds = new Bounds(subject.transform.position, Vector3.one);
            foreach (var r in subject.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || !r.enabled) continue;
                var b = r is SkinnedMeshRenderer skinned ? PosedBounds(skinned) : r.bounds;
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            return bounds;
        }

        static Mesh baked;

        /// <summary>World bounds of the current pose (a skinned renderer's own box is loose).</summary>
        static Bounds PosedBounds(SkinnedMeshRenderer skinned)
        {
            baked ??= new Mesh();
            skinned.BakeMesh(baked, true);
            baked.RecalculateBounds();
            var local = baked.bounds;
            var result = new Bounds(skinned.transform.TransformPoint(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                result.Encapsulate(skinned.transform.TransformPoint(local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return result;
        }

        static Camera Camera()
        {
            if (camera != null) return camera;
            var go = new GameObject("ObjectSnapshotCamera") { hideFlags = HideFlags.HideAndDontSave };
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 30f;
            return camera;
        }
    }
}
