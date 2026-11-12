using System.Collections.Generic;
using Inkventors.Words;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>
    /// Links a scene object to its definition and turns the definition's tags into behavior
    /// components. Used by both written objects and objects placed in a level.
    /// </summary>
    public class ObjectTraits : MonoBehaviour
    {
        public ObjectDefinition definition;

        static readonly List<ObjectTraits> all = new List<ObjectTraits>();

        /// <summary>Every live object with traits (small lists; scanned by animals and receivers).</summary>
        public static IReadOnlyList<ObjectTraits> All => all;

        public Rigidbody Body { get; private set; }
        public string Id => definition != null ? definition.id : name;
        public string DisplayName => definition != null ? definition.displayName : name;
        public bool IsCarried { get; set; }

        bool setUp;

        public bool HasTag(string tag) => definition != null && definition.HasTag(tag);

        public static ObjectTraits Of(Component c) => c != null ? c.GetComponentInParent<ObjectTraits>() : null;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
        void Start() => Setup();

        /// <summary>Applies physics and installs behaviors once. Safe to call more than once.</summary>
        public void Setup()
        {
            if (setUp || definition == null) return;
            setUp = true;

            Body = GetComponent<Rigidbody>();
            if (Body != null)
            {
                Body.mass = definition.mass;
                Body.isKinematic = definition.anchored;
                // 2.5D: stay on the play plane and only tip over sideways.
                Body.constraints = RigidbodyConstraints.FreezePositionZ
                                 | RigidbodyConstraints.FreezeRotationX
                                 | RigidbodyConstraints.FreezeRotationY;
            }
            ObjectBehaviors.Install(this);
        }

        /// <summary>Removes the object with a small shrink, optionally leaving a puff of particles.</summary>
        public void Vanish(Color? puff = null)
        {
            if (puff.HasValue) Effects.Burst(transform.position + Vector3.up * 0.3f, puff.Value, 8, 1.5f);
            if (Body != null) Body.isKinematic = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            gameObject.AddComponent<ShrinkAndDestroy>();
        }

        /// <summary>Bounds of all renderers, in this object's local space.</summary>
        public Bounds LocalRendererBounds()
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh != null)
                    Encapsulate(ref bounds, ref any, filter.sharedMesh.bounds, transform.worldToLocalMatrix * filter.transform.localToWorldMatrix);
            }
            // Rigged animals: the current pose (the renderer's own box is loose).
            foreach (var skinned in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                bakedPose ??= new Mesh();
                skinned.BakeMesh(bakedPose, true);
                bakedPose.RecalculateBounds();
                Encapsulate(ref bounds, ref any, bakedPose.bounds, transform.worldToLocalMatrix * skinned.transform.localToWorldMatrix);
            }
            return bounds;
        }

        static Mesh bakedPose;

        static void Encapsulate(ref Bounds bounds, ref bool any, Bounds b, Matrix4x4 toLocal)
        {
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = toLocal.MultiplyPoint3x4(corner);
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }

        /// <summary>
        /// Replaces the mesh colliders with one box over the bottom part of the object
        /// (a bridge deck, a balloon basket), so it can be walked on.
        /// </summary>
        public void UseBaseCollider(float heightFraction, float widthFraction = 1f)
        {
            foreach (var mc in GetComponentsInChildren<MeshCollider>()) Destroy(mc);
            var b = LocalRendererBounds();
            var box = gameObject.AddComponent<BoxCollider>();
            float h = b.size.y * heightFraction;
            box.center = new Vector3(b.center.x, b.min.y + h * 0.5f, b.center.z);
            box.size = new Vector3(b.size.x * widthFraction, h, Mathf.Max(b.size.z * widthFraction, 0.6f));
        }
    }

    /// <summary>Shrinks to nothing, then destroys the object.</summary>
    public class ShrinkAndDestroy : MonoBehaviour
    {
        public float duration = 0.35f;
        Vector3 start;
        float t;

        void Start() => start = transform.localScale;

        void Update()
        {
            t += Time.deltaTime / duration;
            transform.localScale = start * Mathf.Max(0.01f, 1f - t);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
