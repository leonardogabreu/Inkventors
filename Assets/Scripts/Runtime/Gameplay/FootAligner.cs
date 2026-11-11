using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Puts a rigged character's soles on its parent's pivot. The build step aligns the model in its
    /// bind pose, which can leave the animated feet floating; this measures the posed mesh once
    /// (after the Animator has run) and moves the model down or up to match.
    /// </summary>
    public class FootAligner : MonoBehaviour
    {
        int frames;

        void LateUpdate()
        {
            // Wait a couple of frames so the Animator has posed the skeleton.
            if (++frames < 3) return;
            enabled = false;

            var pivot = transform.parent;
            if (pivot == null) return;

            float minY = float.MaxValue;
            var mesh = new Mesh();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(mesh, true);
                var matrix = r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) minY = Mathf.Min(minY, matrix.MultiplyPoint3x4(v).y);
            }
            Destroy(mesh);
            if (minY == float.MaxValue) return;

            transform.position += Vector3.up * (pivot.position.y - minY);
        }
    }
}
