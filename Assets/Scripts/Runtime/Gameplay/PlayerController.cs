using UnityEngine;
using UnityEngine.InputSystem;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Side-scrolling movement on the z = 0 plane: walk with A/D or arrows, jump with Space.
    /// The pivot is at the feet. Input is ignored while the player is typing a word.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour, IFacing
    {
        public float moveSpeed = 5f;
        public float acceleration = 40f;
        public float jumpSpeed = 7.5f;
        public float groundCheckRadius = 0.3f;

        [Tooltip("Turned to face the walking direction.")]
        public Transform visual;

        public float FacingSign { get; private set; } = 1f;

        /// <summary>Set by the word input so typing does not move the player.</summary>
        public bool InputBlocked { get; set; }

        Rigidbody body;
        Collider[] ownColliders;
        readonly Collider[] overlap = new Collider[8];
        bool jumpQueued;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            ownColliders = GetComponentsInChildren<Collider>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (InputBlocked || keyboard == null) return;
            if (keyboard.spaceKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                jumpQueued = true;
        }

        void FixedUpdate()
        {
            float input = ReadHorizontal();
            if (Mathf.Abs(input) > 0.01f) FacingSign = Mathf.Sign(input);

            var velocity = body.linearVelocity;
            velocity.x = Mathf.MoveTowards(velocity.x, input * moveSpeed, acceleration * Time.fixedDeltaTime);
            if (jumpQueued && IsGrounded()) velocity.y = jumpSpeed;
            jumpQueued = false;
            body.linearVelocity = velocity;

            if (visual != null)
            {
                var target = Quaternion.Euler(0, FacingSign > 0 ? 90f : -90f, 0);
                visual.localRotation = Quaternion.Slerp(visual.localRotation, target, 15f * Time.fixedDeltaTime);
            }
        }

        float ReadHorizontal()
        {
            var keyboard = Keyboard.current;
            if (InputBlocked || keyboard == null) return 0f;
            float value = 0f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) value -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) value += 1f;
            return value;
        }

        bool IsGrounded()
        {
            var center = transform.position + Vector3.up * (groundCheckRadius * 0.5f);
            int count = Physics.OverlapSphereNonAlloc(center, groundCheckRadius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (System.Array.IndexOf(ownColliders, overlap[i]) < 0)
                    return true;
            return false;
        }
    }
}
