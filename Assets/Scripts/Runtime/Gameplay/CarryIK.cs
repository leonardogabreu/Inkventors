using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Puts a humanoid's hands on the object it is carrying, using the Animator's hand IK.
    /// Lives next to the Animator (its layer needs IK Pass on). <see cref="PlayerHands"/> sets the grips.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class CarryIK : MonoBehaviour
    {
        /// <summary>World-space grip points, or null for a free hand.</summary>
        public Vector3? RightGrip { get; set; }
        public Vector3? LeftGrip { get; set; }

        Animator animator;
        float rightWeight, leftWeight;
        Vector3 lastRight, lastLeft; // keeps easing out toward the last grip after letting go

        void Awake() => animator = GetComponent<Animator>();

        void OnAnimatorIK(int layerIndex)
        {
            float step = Time.deltaTime * 8f;
            rightWeight = Mathf.MoveTowards(rightWeight, RightGrip.HasValue ? 1f : 0f, step);
            leftWeight = Mathf.MoveTowards(leftWeight, LeftGrip.HasValue ? 1f : 0f, step);
            if (RightGrip.HasValue) lastRight = RightGrip.Value;
            if (LeftGrip.HasValue) lastLeft = LeftGrip.Value;
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, lastRight);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, leftWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, lastLeft);
        }
    }
}
