using Inkventors.Gameplay;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>
    /// A campfire: flickers, pushes the player back, sets flammable things alight and goes out
    /// when something tagged "apaga_fogo" reaches it. A carryable fire (a torch) burns from its
    /// tip, with a smaller reach, and never hurts the player holding it.
    /// </summary>
    public class Fire : MonoBehaviour
    {
        public float radius = 1.1f;

        public event System.Action Extinguished;
        public bool Burning { get; private set; } = true;

        Vector3 baseScale;
        float nextCheck;
        float nextMessage;
        bool handheld;
        Vector3 flameLocal;

        void Start()
        {
            handheld = GetComponent<Carryable>() != null;
            if (!handheld) return;
            radius = 0.6f;
            if (TryGetComponent<ObjectTraits>(out var traits))
            {
                var b = traits.LocalRendererBounds();
                flameLocal = new Vector3(b.center.x, b.max.y - b.size.y * 0.1f, b.center.z);
            }
        }

        void Update()
        {
            if (!Burning) return;
            if (!handheld && GetComponent<SpawnPop>() == null)
            {
                if (baseScale == Vector3.zero) baseScale = transform.localScale;
                float flicker = 1f + 0.035f * Mathf.Sin(Time.time * 13f) + 0.02f * Mathf.Sin(Time.time * 29f);
                transform.localScale = new Vector3(baseScale.x, baseScale.y * flicker, baseScale.z);
            }
            if (Random.value < 0.05f) Effects.Burst(Center + Vector3.up * (handheld ? 0.1f : 0.3f), new Color(1f, 0.6f, 0.15f), 1, 1f, 0.1f, -3f);

            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.15f;
            Check();
        }

        Vector3 Center => handheld
            ? transform.TransformPoint(flameLocal)
            : transform.position + Vector3.up * 0.4f * (baseScale == Vector3.zero ? 1f : baseScale.y);

        void Check()
        {
            float r = radius * Mathf.Max(1f, transform.lossyScale.x);
            foreach (var hit in Physics.OverlapSphere(Center, r + 3f, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                float distance = Vector3.Distance(hit.ClosestPoint(Center), Center);

                var extinguisher = hit.GetComponentInParent<Extinguisher>();
                if (extinguisher != null && distance <= r + extinguisher.reach)
                {
                    PutOut(extinguisher);
                    return;
                }
                if (distance > r) continue;

                var player = hit.GetComponentInParent<PlayerController>();
                if (player != null && handheld) continue;
                if (player != null)
                {
                    var away = player.transform.position - transform.position;
                    player.Knockback(new Vector3(Mathf.Sign(away.x == 0 ? -1 : away.x), 0.6f, 0).normalized, 7f);
                    if (Time.time > nextMessage)
                    {
                        GameMessages.Show("Ai! Está muito quente!");
                        nextMessage = Time.time + 2f;
                    }
                    continue;
                }
                var flammable = hit.GetComponentInParent<Flammable>();
                if (flammable != null) flammable.Ignite();
            }
        }

        void PutOut(Extinguisher extinguisher)
        {
            Burning = false;
            if (extinguisher.reach > 0f) Effects.Burst(extinguisher.transform.position + Vector3.up, Color.white, 16, 3f, 0.2f);
            Effects.Smoke(Center);
            Effects.Smoke(Center + Vector3.up * 0.5f);
            GameMessages.Show("O fogo apagou!");
            Extinguished?.Invoke();

            var traits = extinguisher.GetComponent<ObjectTraits>();
            if (extinguisher.consumed && traits != null) traits.Vanish();
            if (TryGetComponent<ObjectTraits>(out var self)) self.Vanish();
            else Destroy(gameObject);
        }
    }
}
