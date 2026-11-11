using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Short "pop" when an object is created: grows from zero with a small overshoot.</summary>
    public class SpawnPop : MonoBehaviour
    {
        const float Duration = 0.35f;
        const float MinScale = 0.01f; // never zero: physics dislikes zero-scale colliders

        Vector3 targetScale;
        float time;

        /// <summary>The size it is growing to.</summary>
        public Vector3 TargetScale => targetScale;

        void Awake()
        {
            targetScale = transform.localScale;
            transform.localScale = targetScale * MinScale;
        }

        void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / Duration);
            transform.localScale = targetScale * Mathf.Max(MinScale, EaseOutBack(t));
            if (t >= 1f) Destroy(this);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
