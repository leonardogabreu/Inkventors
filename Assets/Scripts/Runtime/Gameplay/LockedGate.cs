using System;
using Inkventors.Objects;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Gate that opens with a key (handed over or touching it) or with a linked pressure plate.</summary>
    public class LockedGate : MonoBehaviour, IItemReceiver
    {
        public PressurePlate plate;
        public float openDepth = 4.5f;

        public bool Open { get; private set; }

        Vector3 closedPosition;
        float nextScan;

        void Start()
        {
            closedPosition = transform.position;
            if (plate != null) plate.Changed += pressed => SetOpen(pressed);
        }

        void Update()
        {
            var target = closedPosition + (Open ? Vector3.down * openDepth : Vector3.zero);
            transform.position = Vector3.MoveTowards(transform.position, target, 3f * Time.deltaTime);

            if (Open || Time.time < nextScan) return;
            nextScan = Time.time + 0.25f;
            foreach (var t in ObjectTraits.All)
                if (!t.IsCarried && t.HasTag("chave") && DistanceTo(t.transform.position) < 1.3f)
                {
                    Receive(t);
                    break;
                }
        }

        float DistanceTo(Vector3 point)
        {
            float best = float.MaxValue;
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.enabled) best = Mathf.Min(best, Vector3.Distance(c.ClosestPoint(point), point));
            return best;
        }

        public bool Wants(ObjectTraits item) => !Open && item != null && item.HasTag("chave");

        public string GiveLabel(ObjectTraits item) => "Abrir com a chave";

        public void Receive(ObjectTraits item)
        {
            item.Vanish();
            Effects.Sparkle(transform.position + Vector3.up * 1.5f);
            GameMessages.Show("A chave abriu o portão!");
            plate = null;
            SetOpen(true);
        }

        void SetOpen(bool open)
        {
            if (Open == open) return;
            Open = open;
            if (open) GameMessages.Show("O portão abriu!");
        }
    }
}
