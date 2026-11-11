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
        public float holdHeight = 1.95f;

        public ObjectTraits Held { get; private set; }

        /// <summary>What pressing E would do right now, for the HUD (null when nothing).</summary>
        public string Prompt { get; private set; }

        PlayerController player;
        Collider[] heldColliders;
        readonly Collider[] nearby = new Collider[16];

        void Awake() => player = GetComponent<PlayerController>();

        void Update()
        {
            if (Held == null && heldColliders != null) Release(); // destroyed while held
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

        void LateUpdate()
        {
            if (Held == null) return;
            Held.transform.position = transform.position + Vector3.up * holdHeight;
        }

        void PickUp(ObjectTraits item)
        {
            Held = item;
            item.IsCarried = true;
            heldColliders = item.GetComponentsInChildren<Collider>();
            foreach (var c in heldColliders) c.enabled = false;
            if (item.Body != null) item.Body.isKinematic = true;
            player.Carrying = true;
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
