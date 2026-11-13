using Inkventors.Objects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Side-scrolling movement on the z = 0 plane: walk with A/D or arrows, jump with Space,
    /// climb ladders with W/S. The pivot is at the feet. Input is ignored while typing a word.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour, IFacing
    {
        public static PlayerController Instance { get; private set; }

        public float moveSpeed = 5f;
        public float carrySpeed = 3.2f;
        public float acceleration = 40f;
        public float jumpSpeed = 7.5f;
        public float climbSpeed = 3f;
        public float groundCheckRadius = 0.3f;

        [Tooltip("From this mass (kg) up, the player uses the heavy carrying animation.")]
        public float heavyMass = 5f;

        [Tooltip("Turned to face the walking direction.")]
        public Transform visual;

        [Tooltip("Optional; receives Speed, Grounded, Climbing and VerticalSpeed.")]
        public Animator animator;

        public float FacingSign { get; private set; } = 1f;

        /// <summary>Set by the word input so typing does not move the player.</summary>
        public bool InputBlocked { get; set; }

        /// <summary>Walks toward this x on its own (to reach a clicked object); the arrow keys cancel it.</summary>
        public float? WalkTarget { get; set; }

        /// <summary>Set while carrying something, to walk slower (more so the heavier it is).</summary>
        public bool Carrying { get; set; }

        /// <summary>Mass of what is being carried, in kg.</summary>
        public float CarriedMass { get; set; }

        float CarrySpeed => Mathf.Lerp(carrySpeed + 0.6f, carrySpeed - 1.2f, Mathf.InverseLerp(1f, 100f, CarriedMass));

        public bool Grounded { get; private set; }
        public bool Climbing { get; private set; }
        public IMovingPlatform Platform { get; private set; }

        /// <summary>What the player is riding, or null.</summary>
        public IMountable Mount { get; private set; }
        public bool Riding => Mount != null;

        Rigidbody body;
        Collider[] ownColliders;
        readonly Collider[] overlap = new Collider[12];
        bool jumpQueued;
        float controlLockUntil;
        int ladderContacts;
        Climbable ladder;
        Climbable passingThrough; // ladder whose collision is off while climbing it
        float steepSide;          // +1/-1 while pressing against a fixed surface too steep to walk up
        float climbSide; // which side of the ladder the player hangs on (-1 left, 1 right)

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int GroundedHash = Animator.StringToHash("Grounded");
        static readonly int ClimbingHash = Animator.StringToHash("Climbing");
        static readonly int VerticalHash = Animator.StringToHash("VerticalSpeed");
        static readonly int CarryingHash = Animator.StringToHash("Carrying");
        bool? hasCarryingParameter;

        void Awake()
        {
            Instance = this;
            body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            ownColliders = GetComponentsInChildren<Collider>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (InputBlocked || keyboard == null) return;
            if (keyboard.spaceKey.wasPressedThisFrame) jumpQueued = true;
        }

        void FixedUpdate()
        {
            Vector2 input = ReadInput();
            if (Time.time < controlLockUntil) input = Vector2.zero;
            if (Mathf.Abs(input.x) > 0.01f) FacingSign = Mathf.Sign(input.x);

            if (Riding)
            {
                Ride(input);
                return;
            }

            UpdateGround();
            UpdateClimbing(input);
            UpdateLadderCollision();

            var velocity = body.linearVelocity;
            if (Climbing)
            {
                // Hug the ladder from the side, facing it.
                FacingSign = -climbSide;
                float targetX = ladder.CenterX + climbSide * (ladder.HalfDepthAt(body.position.y + 0.5f) + 0.18f);
                float vx = Mathf.Clamp((targetX - body.position.x) * 12f, -4f, 4f);
                velocity = new Vector3(vx, input.y * climbSpeed, 0f);
                // Nothing to step onto at the top: stay on the last rung instead of climbing into the air.
                if (velocity.y > 0f && body.position.y >= ladder.TopY - 1.0f && !LedgeNear(ladder.TopY))
                    velocity.y = 0f;
                if (jumpQueued)
                {
                    Climbing = false;
                    velocity = new Vector3(climbSide * 3f, jumpSpeed * 0.7f, 0f);
                    FacingSign = climbSide;
                }
            }
            else if (Time.time >= controlLockUntil)
            {
                float target = input.x * (Carrying ? CarrySpeed : moveSpeed);
                float platformX = Platform != null ? Platform.Velocity.x : 0f;
                velocity.x = Mathf.MoveTowards(velocity.x, target + platformX, acceleration * Time.fixedDeltaTime);
                // Pushing into a steep slope (a ladder's side) would slide the player up it.
                if (steepSide != 0f && velocity.x * steepSide > 0f) velocity.x = 0f;
                if (Platform != null && velocity.y < Platform.Velocity.y) velocity.y = Platform.Velocity.y;
                if (jumpQueued && Grounded) velocity.y = jumpSpeed;
            }
            jumpQueued = false;
            steepSide = 0f; // refreshed by OnCollisionStay after this physics step
            body.useGravity = !Climbing;
            body.linearVelocity = velocity;

            TurnVisual();
            UpdateAnimator(velocity);
        }

        void TurnVisual()
        {
            if (visual == null) return;
            float yaw = FacingSign > 0 ? 90f : -90f;
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(0, yaw, 0), 15f * Time.fixedDeltaTime);
        }

        void Ride(Vector2 input)
        {
            // The mount was destroyed (erased, burned): fall from where we are.
            if (Mount is Object alive && alive == null)
            {
                Mount = null;
                body.isKinematic = false;
                return;
            }
            Grounded = true;
            Platform = null;
            Mount.Drive(input);
            body.MovePosition(Mount.SeatPosition);
            if (jumpQueued) GetOff();
            jumpQueued = false;
            TurnVisual();
            UpdateAnimator(Vector3.zero);
        }

        /// <summary>Boards a mount: the player stops using physics and follows its seat.</summary>
        public void GetOn(IMountable mount)
        {
            if (mount == null || Riding) return;
            Climbing = false;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            Mount = mount;
            mount.OnMounted(this);
        }

        /// <summary>Gets off the mount with a small hop toward the facing side.</summary>
        public void GetOff(bool hop = true)
        {
            if (!Riding) return;
            var mount = Mount;
            Mount = null;
            body.isKinematic = false;
            var exit = mount.ExitPosition(FacingSign);
            body.position = exit;
            transform.position = exit;
            body.linearVelocity = hop ? new Vector3(FacingSign * 2.5f, 4f, 0f) : Vector3.zero;
            if (hop) controlLockUntil = Time.time + 0.25f;
            mount.OnDismounted(this);
        }

        /// <summary>Throws the player upward (trampolines, mushrooms).</summary>
        public void Launch(float upwardSpeed)
        {
            if (Riding) return;
            Climbing = false;
            var v = body.linearVelocity;
            v.y = upwardSpeed;
            body.linearVelocity = v;
        }

        /// <summary>Pushes the player away and briefly takes control (fire, guard dogs, explosions).</summary>
        public void Knockback(Vector3 direction, float strength)
        {
            if (Riding) return;
            Climbing = false;
            body.linearVelocity = new Vector3(direction.x, Mathf.Max(direction.y, 0.3f), 0f) * strength;
            controlLockUntil = Time.time + 0.35f;
        }

        /// <summary>Moves the player back to a point (respawn), clearing momentum.</summary>
        public void Teleport(Vector3 position)
        {
            if (Riding) GetOff(false);
            Climbing = false;
            body.position = position;
            transform.position = position;
            body.linearVelocity = Vector3.zero;
        }

        Vector2 ReadInput()
        {
            var keyboard = Keyboard.current;
            if (InputBlocked || keyboard == null) return Vector2.zero;
            var value = Vector2.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) value.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) value.x += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) value.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) value.y -= 1f;
            if (value.x != 0f) WalkTarget = null;
            else if (WalkTarget.HasValue && Mathf.Abs(WalkTarget.Value - body.position.x) > 0.05f)
                value.x = Mathf.Sign(WalkTarget.Value - body.position.x);
            return value;
        }

        void UpdateGround()
        {
            Grounded = false;
            Platform = null;
            var center = transform.position + Vector3.up * (groundCheckRadius * 0.5f);
            int count = Physics.OverlapSphereNonAlloc(center, groundCheckRadius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (System.Array.IndexOf(ownColliders, overlap[i]) >= 0) continue;
                Grounded = true;
                Platform ??= overlap[i].GetComponentInParent<IMovingPlatform>();
            }
        }

        void UpdateClimbing(Vector2 input)
        {
            if (ladderContacts <= 0 || ladder == null) { Climbing = false; return; }
            if (!Climbing && Mathf.Abs(input.y) > 0.1f && !(Grounded && input.y < 0))
            {
                ladder.Measure();
                float dx = body.position.x - ladder.CenterX;
                float side = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : -FacingSign;
                // Walking away from the ladder while pressing W does not grab it.
                if (input.x * side < 0.5f)
                {
                    climbSide = side;
                    Climbing = true;
                }
            }
            if (Climbing && Grounded && input.y < 0) Climbing = false;
            // Pressing away from the ladder lets go.
            if (Climbing && input.x * climbSide > 0.5f) Climbing = false;
        }

        void OnCollisionStay(Collision collision)
        {
            // Only fixed things: movable objects (boxes, the water drop) can still be pushed.
            var other = collision.rigidbody;
            if (other != null && !other.isKinematic) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var n = collision.GetContact(i).normal;
                if (n.y < 0.6f && n.y > -0.3f && Mathf.Abs(n.x) > 0.3f) steepSide = -Mathf.Sign(n.x);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            var found = other.GetComponentInParent<Climbable>();
            if (found == null) return;
            ladderContacts++;
            ladder = found;
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<Climbable>() == null) return;
            ladderContacts = Mathf.Max(0, ladderContacts - 1);
            if (ladderContacts == 0) ladder = null;
            if (ladderContacts == 0 && Climbing)
            {
                Climbing = false;
                // Leaving the top of a ladder: hop toward the side that has a ledge to stand on.
                if (body.linearVelocity.y > 0.1f)
                {
                    float side = LedgeSide();
                    body.linearVelocity = new Vector3(side * 3.5f, 4.5f, 0f);
                    if (side != 0f) controlLockUntil = Time.time + 0.3f;
                }
            }
        }

        /// <summary>
        /// The ladder is solid, so the player turns its collision off while climbing and back on
        /// once clear of it (turning it on while overlapping would shove the player out).
        /// </summary>
        void UpdateLadderCollision()
        {
            if (Climbing && ladder != null && passingThrough != ladder)
            {
                SetLadderCollision(passingThrough, true);
                passingThrough = ladder;
                SetLadderCollision(passingThrough, false);
            }
            else if (!Climbing && passingThrough != null && !Overlaps(passingThrough))
            {
                SetLadderCollision(passingThrough, true);
                passingThrough = null;
            }
        }

        void SetLadderCollision(Climbable target, bool enabled)
        {
            if (target == null) return;
            foreach (var solid in target.Solids)
                foreach (var own in ownColliders)
                    if (solid != null && own != null) Physics.IgnoreCollision(own, solid, !enabled);
        }

        bool Overlaps(Climbable target)
        {
            foreach (var solid in target.Solids)
                foreach (var own in ownColliders)
                    if (solid != null && Physics.ComputePenetration(own, own.transform.position, own.transform.rotation,
                            solid, solid.transform.position, solid.transform.rotation, out _, out _))
                        return true;
            return false;
        }

        /// <summary>Is there somewhere to stand near the given height, beside the player?</summary>
        bool LedgeNear(float height)
        {
            foreach (float side in new[] { 1f, -1f })
            {
                var from = new Vector3(transform.position.x + side * 1.6f, height + 1.2f, 0f);
                if (Physics.Raycast(from, Vector3.down, out var hit, 2.6f, ~0, QueryTriggerInteraction.Ignore) &&
                    IsLedge(hit.collider) && hit.point.y > height - 1.2f)
                    return true;
            }
            return false;
        }

        // Something to step onto: not the player, and not the ladder itself.
        bool IsLedge(Collider c) => System.Array.IndexOf(ownColliders, c) < 0 && c.GetComponentInParent<Climbable>() == null;

        float LedgeSide()
        {
            foreach (float side in new[] { FacingSign, -FacingSign })
            {
                var from = transform.position + new Vector3(side * 1.1f, 0.6f, 0f);
                if (Physics.Raycast(from, Vector3.down, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore) &&
                    IsLedge(hit.collider))
                    return side;
            }
            return 0f;
        }

        void UpdateAnimator(Vector3 velocity)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            float platformX = Platform != null ? Platform.Velocity.x : 0f;
            animator.SetFloat(SpeedHash, Mathf.Abs(velocity.x - platformX));
            animator.SetBool(GroundedHash, Grounded || Climbing);
            animator.SetBool(ClimbingHash, Climbing);
            animator.SetFloat(VerticalHash, Climbing ? Mathf.Abs(velocity.y) : velocity.y);
            hasCarryingParameter ??= System.Array.Exists(animator.parameters, p => p.nameHash == CarryingHash);
            // Light things (an apple, a key) are held in one hand while walking normally.
            if (hasCarryingParameter.Value) animator.SetBool(CarryingHash, Carrying && CarriedMass >= heavyMass);
        }
    }

    /// <summary>Something the player can stand on that moves (balloon basket).</summary>
    public interface IMovingPlatform
    {
        Vector3 Velocity { get; }
    }

    /// <summary>Short gameplay messages shown by the HUD.</summary>
    public static class GameMessages
    {
        public static event System.Action<string, float> Shown;
        public static void Show(string message, float seconds = 2.8f) => Shown?.Invoke(message, seconds);
    }
}
