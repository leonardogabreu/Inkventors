using System;
using System.Collections.Generic;
using Inkventors.Objects;
using Inkventors.Words;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Creates library objects in the 2.5D play plane (z = 0).</summary>
    public class ObjectSpawner : MonoBehaviour
    {
        public ObjectLibrary library;

        [Tooltip("Objects appear in front of this transform (usually the player).")]
        public Transform anchor;

        [Tooltip("Horizontal distance in front of the anchor.")]
        public float forwardOffset = 1.5f;

        [Tooltip("Extra drop height above the ground.")]
        public float dropHeight = 0.5f;

        [Tooltip("Objects that fall below this height are removed.")]
        public float killHeight = -20f;

        public event Action<ObjectDefinition, GameObject> Spawned;

        readonly List<GameObject> spawned = new List<GameObject>();
        ObjectPlacer placer;

        public IReadOnlyList<GameObject> SpawnedObjects => spawned;

        void Awake()
        {
            if (!TryGetComponent(out placer)) placer = gameObject.AddComponent<ObjectPlacer>();
        }

        public void ClearAll()
        {
            foreach (var go in spawned)
                if (go != null) Destroy(go);
            spawned.Clear();
        }

        public bool TrySpawn(string typed, out ObjectDefinition definition)
        {
            if (library == null || !library.TryFind(typed, out definition))
            {
                definition = null;
                return false;
            }
            var go = Spawn(definition, SpawnPosition(definition));
            // With a mouse, the player decides where it goes; without one it just drops.
            if (UnityEngine.InputSystem.Mouse.current != null) placer.Begin(go, true);
            return true;
        }

        public Vector3 SpawnPosition(ObjectDefinition definition)
        {
            if (anchor == null) return new Vector3(0, dropHeight, 0);
            float side = anchor.TryGetComponent<IFacing>(out var facing) ? facing.FacingSign : 1f;
            float width = definition.height * 0.6f;
            float x = anchor.position.x + side * (forwardOffset + width * 0.5f);
            float y = anchor.position.y + dropHeight;

            // In front of a wall or gate: come closer to the player instead of landing on top of it.
            float minX = anchor.position.x + side * 0.75f;
            bool foundSpace = false;
            for (float candidate = x; side * (candidate - minX) >= 0f; candidate -= side * 0.25f)
            {
                if (!Physics.CheckSphere(new Vector3(candidate, anchor.position.y + 0.6f, 0f), 0.25f, ~0, QueryTriggerInteraction.Ignore))
                {
                    x = candidate;
                    foundSpace = true;
                    break;
                }
            }
            // Pressed against a wall: drop it from above the player's head instead.
            var overHead = new Vector3(anchor.position.x, anchor.position.y + 2.4f, 0f);
            if (!foundSpace && !Physics.CheckSphere(overHead, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                return overHead;
            // Land on top of whatever is there (ground, a platform, another object)
            // instead of appearing inside it.
            // Probe from just under the ceiling (tunnels), or from high up when the spot is
            // inside something solid (a ledge wall) so the object lands on top of it.
            float probeTop = anchor.position.y + SurfaceProbeHeight;
            var start = new Vector3(x, anchor.position.y + 0.6f, 0f);
            if (!Physics.CheckSphere(start, 0.2f, ~0, QueryTriggerInteraction.Ignore) &&
                Physics.Raycast(start, Vector3.up, out var ceiling, SurfaceProbeHeight, ~0, QueryTriggerInteraction.Ignore))
                probeTop = ceiling.point.y - 0.05f;
            if (TryFindSurface(x, probeTop, out float top))
                y = Mathf.Max(y, top + dropHeight);
            return new Vector3(x, y, 0);
        }

        const float SurfaceProbeHeight = 12f;
        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Top of the first solid thing below (x, fromY), ignoring the player.</summary>
        public bool TryFindSurface(float x, float fromY, out float top)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(x, fromY, 0), Vector3.down, hits, fromY + 100f, ~0, QueryTriggerInteraction.Ignore);
            top = float.MinValue;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (anchor != null && hits[i].collider.transform.IsChildOf(anchor)) continue;
                if (hits[i].distance < nearest)
                {
                    nearest = hits[i].distance;
                    top = hits[i].point.y;
                }
            }
            return nearest < float.MaxValue;
        }

        void Update()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                var go = spawned[i];
                if (go != null && go.transform.position.y >= killHeight) continue;
                if (go != null) Destroy(go);
                spawned.RemoveAt(i);
            }
        }

        public GameObject Spawn(ObjectDefinition definition, Vector3 position)
        {
            var go = Place(definition, position);
            float side = anchor != null && anchor.TryGetComponent<IFacing>(out var facing) ? facing.FacingSign : 1f;

            if (definition.HasTag("ponte") && anchor != null)
            {
                // Lay the bridge flat in front of the player, deck level with their feet,
                // so it spans a gap instead of falling into it.
                var bounds = GetBounds(go);
                float nearEdge = anchor.position.x + side * 0.4f;
                float centerX = nearEdge + side * bounds.extents.x;
                float deckTop = bounds.min.y + bounds.size.y * 0.3f;
                go.transform.position += new Vector3(centerX - bounds.center.x, anchor.position.y - deckTop, 0f);
            }
            else if (definition.anchored && TryFindSurface(position.x, position.y + 0.1f, out float top))
            {
                go.transform.position = new Vector3(position.x, top, 0);
            }

            go.AddComponent<SpawnPop>();
            spawned.Add(go);
            Spawned?.Invoke(definition, go);
            return go;
        }

        /// <summary>Instantiates a definition at its size and orientation, with traits set up. Also used by levels.</summary>
        public static GameObject Place(ObjectDefinition definition, Vector3 position, float? yaw = null)
        {
            var go = Instantiate(definition.prefab, position, Quaternion.Euler(0, yaw ?? definition.yaw, 0));
            go.name = definition.id;
            go.transform.localScale = Vector3.one * definition.height;
            if (definition.length > 0f)
            {
                float lengthAtScale = GetBounds(go).size.x;
                if (lengthAtScale > 0.01f) go.transform.localScale *= definition.length / lengthAtScale;
            }

            if (!go.TryGetComponent<ObjectTraits>(out var traits)) traits = go.AddComponent<ObjectTraits>();
            traits.definition = definition;
            traits.Setup();
            return go;
        }

        static Bounds GetBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }
    }

    /// <summary>Anything that faces left or right on the play plane.</summary>
    public interface IFacing
    {
        /// <summary>+1 facing right, -1 facing left.</summary>
        float FacingSign { get; }
    }
}
