using System;
using Inkventors.Objects;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Pressed while enough mass (not counting the player) rests on it.</summary>
    public class PressurePlate : MonoBehaviour
    {
        public float requiredMass = 40f;
        public Vector3 size = new Vector3(1.6f, 0.6f, 2f);
        public Transform plateVisual;

        public bool Pressed { get; private set; }
        public event Action<bool> Changed;

        float nextCheck;
        Vector3 visualUp;

        void Start()
        {
            if (plateVisual != null) visualUp = plateVisual.localPosition;
        }

        void FixedUpdate()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.15f;

            float mass = 0f;
            var seen = new System.Collections.Generic.HashSet<Rigidbody>();
            foreach (var hit in Physics.OverlapBox(transform.position + Vector3.up * size.y * 0.5f, size * 0.5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                var body = hit.attachedRigidbody;
                if (body == null || !seen.Add(body) || body.GetComponent<PlayerController>() != null) continue;
                if (body.transform.IsChildOf(transform)) continue;
                mass += body.mass;
            }
            bool pressed = mass >= requiredMass;
            if (plateVisual != null) plateVisual.localPosition = visualUp + (pressed ? Vector3.down * 0.08f : Vector3.zero);
            if (pressed == Pressed) return;
            Pressed = pressed;
            if (pressed) GameMessages.Show("Click! A placa foi pressionada.");
            Changed?.Invoke(pressed);
        }
    }
}
