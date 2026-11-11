using Inkventors.Objects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// E: pick up the nearest carryable object, hand the carried one to someone who wants it
    /// (NPC, locked gate), drop it in front of the player, or get on and off a mount.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHands : MonoBehaviour
    {
        public float reach = 1.7f;
        [Tooltip("Height of a carried object's center above the feet.")]
        public float holdHeight = 1.0f;

        public ObjectTraits Held { get; private set; }

        /// <summary>What pressing E would do right now, for the HUD (null when nothing).</summary>
        public string Prompt { get; private set; }

        PlayerController player;
        Collider[] heldColliders;
        Vector3 heldCenterOffset, heldExtents;
        CarryIK ik;
        readonly Collider[] nearby = new Collider[16];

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
            UpdatePrompt();

            var keyboard = Keyboard.current;
            if (keyboard == null || player.InputBlocked || !keyboard.eKey.wasPressedThisFrame) return;

            if (player.Riding)
            {
                player.GetOff();
            }
            else if (Held != null)
            {
                var receiver = FindReceiver(Held);
                if (receiver != null)
                {
                    var item = Held;
                    Release();
                    receiver.Receive(item);
                }
                else Drop();
            }
            else
            {
                var target = FindCarryable();
                if (target != null) PickUp(target);
                else player.GetOn(FindMountable());
            }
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

        ObjectTraits FindCarryable()
        {
            ObjectTraits best = null;
            float bestDistance = reach;
            foreach (var t in ObjectTraits.All)
            {
                if (t.IsCarried || t.GetComponent<Carryable>() == null) continue;
                float d = Vector2.Distance(t.transform.position, transform.position + Vector3.up * 0.3f);
                if (d < bestDistance) { best = t; bestDistance = d; }
            }
            return best;
        }

        IMountable FindMountable()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.8f, reach, nearby, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var mount = nearby[i].GetComponentInParent<IMountable>();
                if (mount != null) return mount;
            }
            return null;
        }

        IItemReceiver FindReceiver(ObjectTraits item)
        {
            foreach (var hit in Physics.OverlapSphere(transform.position + Vector3.up, reach + 0.8f, ~0, QueryTriggerInteraction.Collide))
            {
                var receiver = hit.GetComponentInParent<IItemReceiver>();
                if (receiver != null && receiver.Wants(item)) return receiver;
            }
            return null;
        }

        void UpdatePrompt()
        {
            if (player.Riding)
            {
                Prompt = $"E: {player.Mount.GetOffLabel}";
            }
            else if (Held != null)
            {
                var receiver = FindReceiver(Held);
                Prompt = receiver != null ? $"E: entregar {Held.DisplayName.ToLowerInvariant()}" : "E: soltar";
            }
            else
            {
                var target = FindCarryable();
                var mount = target == null ? FindMountable() : null;
                Prompt = target != null ? $"E: pegar {target.DisplayName.ToLowerInvariant()}"
                       : mount != null ? $"E: {mount.GetOnLabel}"
                       : null;
            }
        }
    }

    /// <summary>Something that accepts items: an NPC with a request, a locked gate.</summary>
    public interface IItemReceiver
    {
        bool Wants(ObjectTraits item);
        void Receive(ObjectTraits item);
    }
}
