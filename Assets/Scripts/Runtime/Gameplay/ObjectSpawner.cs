using System;
using System.Collections.Generic;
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

        [Tooltip("Yaw so models (which face +Z) turn three-quarters toward the camera.")]
        public float facingYaw = 155f;

        public event Action<ObjectDefinition, GameObject> Spawned;

        readonly List<GameObject> spawned = new List<GameObject>();

        public IReadOnlyList<GameObject> SpawnedObjects => spawned;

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
            Spawn(definition, SpawnPosition(definition));
            return true;
        }

        public Vector3 SpawnPosition(ObjectDefinition definition)
        {
            if (anchor == null) return new Vector3(0, dropHeight, 0);
            float side = anchor.TryGetComponent<IFacing>(out var facing) ? facing.FacingSign : 1f;
            float width = definition.height * 0.6f;
            float x = anchor.position.x + side * (forwardOffset + width * 0.5f);
            float y = anchor.position.y + dropHeight;
            // Land on top of whatever is there (ground, a platform, another object)
            // instead of appearing inside it.
            if (TryFindSurface(x, anchor.position.y + SurfaceProbeHeight, out float top))
                y = Mathf.Max(y, top + dropHeight);
            return new Vector3(x, y, 0);
        }

        const float SurfaceProbeHeight = 12f;
        readonly RaycastHit[] hits = new RaycastHit[16];

        bool TryFindSurface(float x, float fromY, out float top)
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
            var go = Instantiate(definition.prefab, position, Quaternion.Euler(0, facingYaw, 0));
            go.name = definition.id;
            go.transform.localScale = Vector3.one * definition.height;

            if (definition.anchored && TryFindSurface(position.x, position.y + 0.1f, out float top))
                go.transform.position = new Vector3(position.x, top, 0);

            if (go.TryGetComponent<Rigidbody>(out var body))
            {
                body.mass = definition.mass;
                body.isKinematic = definition.anchored;
                // 2.5D: stay on the play plane and only tip over sideways.
                body.constraints = RigidbodyConstraints.FreezePositionZ
                                 | RigidbodyConstraints.FreezeRotationX
                                 | RigidbodyConstraints.FreezeRotationY;
            }

            go.AddComponent<SpawnPop>();
            spawned.Add(go);
            Spawned?.Invoke(definition, go);
            return go;
        }
    }

    /// <summary>Anything that faces left or right on the play plane.</summary>
    public interface IFacing
    {
        /// <summary>+1 facing right, -1 facing left.</summary>
        float FacingSign { get; }
    }
}
