using System;
using System.Collections.Generic;
using Inkventors.Objects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Clicks on things, like Scribblenauts: the player walks up to what was clicked and picks it
    /// up, hands the carried object to whoever wants it (NPC, locked gate, a hungry animal),
    /// gets on or off a mount, or drops what it carries when clicked itself.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHands : MonoBehaviour
    {
        public float reach = 1.7f;
        [Tooltip("Height of a carried object's center above the feet.")]
        public float holdHeight = 1.0f;
        [Tooltip("Seconds without getting closer to a clicked object before giving up (a wall, a gap).")]
        public float stuckTime = 1f;

        public ObjectTraits Held { get; private set; }

        /// <summary>What clicking under the cursor would do right now, for the HUD (null when nothing).</summary>
        public string Prompt { get; private set; }

        PlayerController player;
        Collider[] heldColliders;
        Vector3 heldCenterOffset, heldExtents;
        CarryIK ik;
        Component walkingTo;
        Action onArrival;
        float lastX, movedAt;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            player = GetComponent<PlayerController>();
            var animator = player.animator != null ? player.animator : GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman && !animator.TryGetComponent(out ik))
                ik = animator.gameObject.AddComponent<CarryIK>();
        }

        void Update()
        {
            if (Held == null && heldColliders != null) Release(); // destroyed while held
            UpdateHold(); // before the Animator runs, so the hand IK uses this frame's grips
            UpdateWalk();
            UpdatePrompt();
        }

        /// <summary>A click (not a drag) on <paramref name="clicked"/>, or on nothing.</summary>
        public void Click(Collider clicked)
        {
            if (player.InputBlocked || clicked == null) return;
            var action = ActionFor(clicked, out var target, out _);
            if (action == null) return;
            // Getting off and dropping need no walk.
            if (player.Riding || target == player) action();
            else WalkTo(target, action);
        }

        /// <summary>The interactive thing under the screen point, if any (ground and walls stop the search).</summary>
        public static Collider Pick(Camera camera, Vector2 screen)
        {
            var ray = camera.ScreenPointToRay(screen);
            int count = Physics.RaycastNonAlloc(ray, hits, 200f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, 0, count, Comparer);
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c.GetComponentInParent<ObjectTraits>() != null || c.GetComponentInParent<IItemReceiver>() != null ||
                    c.GetComponentInParent<IMountable>() != null || c.GetComponentInParent<PlayerController>() != null)
                    return c;
                if (!c.isTrigger) return null;
            }
            return null;
        }

        static readonly IComparer<RaycastHit> Comparer =
            Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        /// <summary>What a click on <paramref name="clicked"/> does, with its HUD label; null when nothing.</summary>
        Action ActionFor(Collider clicked, out Component target, out string label)
        {
            target = null;
            label = null;
            if (player.Riding)
            {
                var mount = clicked.GetComponentInParent<IMountable>();
                if (mount == null || mount != player.Mount) return null;
                target = (Component)mount;
                label = player.Mount.GetOffLabel;
                return () => player.GetOff();
            }

            var traits = ObjectTraits.Of(clicked);
            if (Held != null)
            {
                if (clicked.GetComponentInParent<PlayerController>() == player)
                {
                    target = player;
                    label = "soltar";
                    return Drop;
                }
                var receiver = clicked.GetComponentInParent<IItemReceiver>();
                if (receiver != null && receiver.Wants(Held))
                {
                    var item = Held;
                    target = (Component)receiver;
                    label = $"entregar {item.DisplayName.ToLowerInvariant()}";
                    return () =>
                    {
                        if (Held != item || !receiver.Wants(item)) return;
                        Release();
                        receiver.Receive(item);
                    };
                }
                if (traits != null && traits != Held && traits.GetComponent<Carryable>() != null)
                {
                    var other = traits;
                    target = other;
                    label = $"trocar por {other.DisplayName.ToLowerInvariant()}";
                    return () =>
                    {
                        if (other == null || other.IsCarried) return;
                        Drop();
                        PickUp(other);
                    };
                }
                return null;
            }

            if (traits != null && !traits.IsCarried && traits.GetComponent<Carryable>() != null)
            {
                target = traits;
                label = $"pegar {traits.DisplayName.ToLowerInvariant()}";
                return () => { if (Held == null && traits != null && !traits.IsCarried) PickUp(traits); };
            }
            var mountable = clicked.GetComponentInParent<IMountable>();
            if (mountable != null)
            {
                target = (Component)mountable;
                label = mountable.GetOnLabel;
                return () => player.GetOn(mountable);
            }
            return null;
        }

        void WalkTo(Component target, Action action)
        {
            walkingTo = target;
            onArrival = action;
            lastX = transform.position.x;
            movedAt = Time.time;
            player.WalkTarget = BoundsOf(target).center.x;
        }

        void UpdateWalk()
        {
            if (onArrival == null) return;
            if (walkingTo == null || player.InputBlocked) { StopWalking(); return; }
            var bounds = BoundsOf(walkingTo);
            var chest = transform.position + Vector3.up * 0.9f;
            if (Vector3.Distance(bounds.ClosestPoint(chest), chest) <= reach)
            {
                var action = onArrival;
                StopWalking();
                action();
                return;
            }
            // The arrow keys took over.
            if (player.WalkTarget == null) { StopWalking(); return; }
            if (Mathf.Abs(transform.position.x - lastX) > 0.1f)
            {
                lastX = transform.position.x;
                movedAt = Time.time;
            }
            else if (Time.time - movedAt > stuckTime)
            {
                StopWalking();
                GameMessages.Show("Não consigo chegar lá!");
                return;
            }
            player.WalkTarget = bounds.center.x;
        }

        void StopWalking()
        {
            walkingTo = null;
            onArrival = null;
            player.WalkTarget = null;
        }

        static Bounds BoundsOf(Component c)
        {
            bool any = false;
            var bounds = new Bounds(c.transform.position, Vector3.zero);
            foreach (var r in c.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        void LateUpdate() => UpdateHold();

        /// <summary>
        /// Holds the object in front of the chest: small things in the right hand,
        /// bigger ones between both hands.
        /// </summary>
        void UpdateHold()
        {
            if (Held == null)
            {
                if (ik != null) ik.RightGrip = ik.LeftGrip = null;
                return;
            }
            var forward = player.visual != null ? player.visual.forward : Vector3.right * player.FacingSign;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.right * player.FacingSign;
            var right = Vector3.Cross(Vector3.up, forward);
            var feet = transform.position;

            float depth = Mathf.Abs(forward.x) * heldExtents.x + Mathf.Abs(forward.z) * heldExtents.z;
            float width = Mathf.Abs(right.x) * heldExtents.x + Mathf.Abs(right.z) * heldExtents.z;
            bool small = Mathf.Max(heldExtents.x, heldExtents.y, heldExtents.z) < 0.22f;

            Vector3 center;
            if (small)
            {
                center = feet + Vector3.up * (holdHeight - 0.05f) + forward * (0.3f + depth) + right * 0.12f;
                if (ik != null) { ik.RightGrip = center + Vector3.down * heldExtents.y * 0.6f; ik.LeftGrip = null; }
            }
            else
            {
                // Hugged against the chest: near face close to the body, hands on its sides.
                center = feet + Vector3.up * holdHeight + forward * (0.12f + depth * 0.85f);
                var grip = center - forward * depth * 0.45f + Vector3.down * Mathf.Min(heldExtents.y * 0.3f, 0.12f);
                float side = Mathf.Min(width * 0.9f, 0.45f);
                if (ik != null)
                {
                    ik.RightGrip = grip + right * side;
                    ik.LeftGrip = grip - right * side;
                }
            }
            Held.transform.position = center - heldCenterOffset;
        }

        void PickUp(ObjectTraits item)
        {
            Held = item;
            item.IsCarried = true;
            heldColliders = item.GetComponentsInChildren<Collider>();
            foreach (var c in heldColliders) c.enabled = false;
            // Things that fell over (a torch, an ice cream) are held standing up again.
            if (item.definition != null) item.transform.rotation = Quaternion.Euler(0, item.definition.yaw, 0);
            var bounds = new Bounds(item.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in item.GetComponentsInChildren<Renderer>())
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            heldCenterOffset = bounds.center - item.transform.position;
            heldExtents = bounds.extents;
            if (item.Body != null) item.Body.isKinematic = true;
            player.Carrying = true;
            player.CarriedMass = item.definition != null ? item.definition.mass : 1f;
        }

        void Drop()
        {
            var item = Held;
            Release();
            item.transform.position = transform.position + new Vector3(player.FacingSign * 0.9f, 1.2f, 0f);
            if (item.Body != null && !item.definition.anchored)
                item.Body.linearVelocity = new Vector3(player.FacingSign * 2.5f, 1.5f, 0f);
        }

        void Release()
        {
            if (Held != null)
            {
                Held.IsCarried = false;
                if (Held.Body != null) Held.Body.isKinematic = Held.definition != null && Held.definition.anchored;
            }
            if (heldColliders != null)
                foreach (var c in heldColliders)
                    if (c != null) c.enabled = true;
            Held = null;
            heldColliders = null;
            player.Carrying = false;
        }

        void UpdatePrompt()
        {
            Prompt = null;
            var camera = Camera.main;
            var mouse = Mouse.current;
            if (camera == null || mouse == null || player.InputBlocked) return;
            var hovered = Pick(camera, mouse.position.ReadValue());
            if (hovered != null && ActionFor(hovered, out _, out var label) != null) Prompt = $"Clique: {label}";
            else if (Held != null) Prompt = "Clique no personagem: soltar";
        }
    }

    /// <summary>Something that accepts items: an NPC with a request, a locked gate.</summary>
    public interface IItemReceiver
    {
        bool Wants(ObjectTraits item);
        void Receive(ObjectTraits item);
    }
}
