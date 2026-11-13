using System;
using System.Collections.Generic;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>
    /// Walking, idle, eating and flapping made in code, for animals whose rig came with
    /// bones but no clips (Meshy's Smart Rig). The prefab builder finds the legs, arms,
    /// tail and head and fills these fields; every frame starts again from the rest pose.
    /// The model faces +Z, like every object model.
    /// </summary>
    public class ProceduralGait : MonoBehaviour
    {
        [Serializable]
        public class Limb
        {
            public Transform upper;
            public Transform lower;
            public Transform foot;
            [Tooltip("Offset in the step cycle (0..1).")]
            public float phase;
            [Tooltip("-1 on the left of the body, +1 on the right.")]
            public float side;
            [Tooltip("Hip to foot, in this object's local space.")]
            public float length;
        }

        public Transform body;
        public Transform spine;
        public Transform neck;
        public Transform jaw;
        public Limb[] legs = new Limb[0];
        public Limb[] arms = new Limb[0];
        public Transform[] tail = new Transform[0];

        public float legSwing = 24f;
        public float kneeBend = 35f;
        public float maxStepsPerSecond = 3f;

        /// <summary>Walking speed in m/s, set by the animal each physics step.</summary>
        [NonSerialized] public float Speed;
        [NonSerialized] public bool Eating;
        [NonSerialized] public bool Flying;

        readonly List<(Transform bone, Vector3 position, Quaternion rotation)> rest = new List<(Transform, Vector3, Quaternion)>();
        float phase;
        float walk;
        float eat;

        void Awake()
        {
            var bones = new HashSet<Transform> { body, spine, neck, jaw };
            foreach (var limb in legs) { bones.Add(limb.upper); bones.Add(limb.lower); bones.Add(limb.foot); }
            foreach (var limb in arms) { bones.Add(limb.upper); bones.Add(limb.lower); }
            bones.UnionWith(tail);
            foreach (var bone in bones)
                if (bone != null) rest.Add((bone, bone.localPosition, bone.localRotation));
        }

        void LateUpdate()
        {
            foreach (var (bone, position, rotation) in rest)
            {
                bone.localPosition = position;
                bone.localRotation = rotation;
            }

            float dt = Time.deltaTime;
            bool walking = Speed > 0.05f && !Flying;
            walk = Mathf.MoveTowards(walk, walking ? 1f : 0f, dt * 4f);
            eat = Mathf.MoveTowards(eat, Eating ? 1f : 0f, dt * 4f);

            float scale = transform.lossyScale.y;
            float legLength = legs.Length > 0 ? legs[0].length * scale : 0.3f;
            float stepsPerSecond = Mathf.Min(Speed / Mathf.Max(legLength * 2.5f, 0.05f), maxStepsPerSecond);
            phase = Mathf.Repeat(phase + stepsPerSecond * dt, 1f);
            float time = Time.time;

            Vector3 up = transform.up;
            Vector3 forward = transform.forward;
            Vector3 right = transform.right;

            // A swung leg is shorter in height: lower the body by the planted legs' rise.
            float drop = 0f;
            foreach (var leg in legs)
            {
                float a = (phase + leg.phase) * Mathf.PI * 2f;
                float swing = Mathf.Sin(a) * legSwing * walk;
                if (Mathf.Cos(a) <= 0f)
                    drop = Mathf.Max(drop, leg.length * scale * (1f - Mathf.Cos(swing * Mathf.Deg2Rad)));
            }
            if (body != null) body.position -= up * drop;

            if (spine != null)
            {
                // Bipeds lean into the walk and waddle a little.
                float waddle = Mathf.Sin(phase * Mathf.PI * 2f) * 3f * walk;
                Rotate(spine, 8f * walk, right);
                Rotate(spine, waddle, forward);
            }

            if (neck != null)
            {
                float breathe = Mathf.Sin(time * 2f) * 2f;
                float nod = Mathf.Sin(phase * Mathf.PI * 4f) * 3f * walk;
                float peck = (0.5f + 0.5f * Mathf.Sin(time * 12f)) * 10f * eat;
                Rotate(neck, breathe + nod + peck, right);
            }
            if (jaw != null)
                Rotate(jaw, Mathf.Abs(Mathf.Sin(time * 12f)) * 30f * eat, right);

            foreach (var leg in legs)
            {
                float a = (phase + leg.phase) * Mathf.PI * 2f;
                float hip = -Mathf.Sin(a) * legSwing * walk;
                // Bend the knee only while the foot travels forward in the air.
                float knee = leg.lower != null ? Mathf.Max(0f, Mathf.Cos(a)) * kneeBend * walk : 0f;
                Rotate(leg.upper, hip, right);
                Rotate(leg.lower, knee, right);
                // Keep the foot level, or its toes dig into the ground on the back swing.
                Rotate(leg.foot, -(hip + knee), right);
            }

            foreach (var arm in arms)
            {
                if (Flying)
                {
                    float flap = Mathf.Sin(time * (Speed > 0.05f ? 16f : 11f)) * 38f;
                    Rotate(arm.upper, arm.side * flap, forward);
                    if (arm.lower != null) Rotate(arm.lower, arm.side * flap * 0.4f, forward);
                }
                else
                {
                    // Swing with the steps; lift the food to the mouth while eating.
                    float a = (phase + arm.phase) * Mathf.PI * 2f;
                    Rotate(arm.upper, -Mathf.Sin(a) * 15f * walk - 35f * eat, right);
                }
            }

            float tailScale = 3f / Mathf.Max(3, tail.Length);
            for (int i = 0; i < tail.Length; i++)
            {
                // A wave down the tail: slow at rest, at step pace when walking.
                float wave = Mathf.Lerp(Mathf.Sin(time * 1.5f - i * 0.7f) * 5f,
                                        Mathf.Sin(phase * Mathf.PI * 2f - i * 0.9f) * 9f, walk);
                Rotate(tail[i], wave * tailScale, up);
            }
        }

        static void Rotate(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
