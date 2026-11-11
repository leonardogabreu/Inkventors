using System;
using Inkventors.Objects;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>The level's star: touching it completes the level.</summary>
    [RequireComponent(typeof(Collider))]
    public class GoalTrigger : MonoBehaviour
    {
        public float spinSpeed = 90f;
        bool reached;

        void Update() => transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        void OnTriggerEnter(Collider other)
        {
            if (reached || other.GetComponentInParent<PlayerController>() == null) return;
            reached = true;
            Effects.Sparkle(transform.position);
            Effects.Sparkle(transform.position + Vector3.up * 0.5f);
            LevelManager.Instance?.Complete();
            gameObject.SetActive(false);
        }
    }
}
