using Inkventors.Gameplay;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>
    /// Simple animal brain: wanders around home, walks (or flies) to food it likes, eats it and rests.
    /// A guardian stays put and pushes the player away until it is lured off with food.
    /// </summary>
    public class Animal : MonoBehaviour
    {
        public float speed = 2.2f;
        public float wanderRange = 3f;
        public float sightRange = 12f;
        public bool guardian;
        public string guardMessage = "Grrr... Au! Au!";

        enum State { Wander, Seek, Eat, Rest }

        State state;
        ObjectTraits traits;
        Rigidbody body;
        Transform model;
        Animator animator;
        ProceduralGait gait;
        Vector3 home;
        ObjectTraits target;
        float wanderTarget;
        float timer;
        float facing = 1f;
        bool flies;
        float nextScan;
        float nextGuardMessage;

        void Start()
        {
            traits = GetComponent<ObjectTraits>();
            body = GetComponent<Rigidbody>();
            model = transform.Find("Model");
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController == null) animator = null;
            gait = GetComponentInChildren<ProceduralGait>();
            home = transform.position;
            flies = traits != null && traits.HasTag("voa");
            if (flies) home += Vector3.up * 2f;
            if (gait != null) gait.Flying = flies;
            PickWanderTarget();
        }

        bool configured;

        void FixedUpdate()
        {
            if (body == null || traits == null || traits.IsCarried) return;
            if (!configured)
            {
                // After ObjectTraits.Setup, which sets the generic object physics.
                configured = true;
                body.isKinematic = false;
                body.useGravity = !flies;
                body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            }
            ScanForFood();

            float vx = 0f;
            switch (state)
            {
                case State.Wander:
                    if (guardian) break;
                    if (timer > 0) { timer -= Time.fixedDeltaTime; break; }
                    vx = Mathf.Sign(wanderTarget - transform.position.x) * speed * 0.5f;
                    if (Mathf.Abs(wanderTarget - transform.position.x) < 0.2f) { timer = Random.Range(1f, 3f); PickWanderTarget(); }
                    break;
                case State.Seek:
                    if (target == null) { state = State.Wander; break; }
                    float dx = target.transform.position.x - transform.position.x;
                    vx = Mathf.Sign(dx) * speed;
                    if (Mathf.Abs(dx) < 0.9f) StartEating();
                    break;
                case State.Eat:
                    timer -= Time.fixedDeltaTime;
                    if (timer <= 0f) FinishEating();
                    break;
                case State.Rest:
                    break;
            }

            var v = body.linearVelocity;
            v.x = vx;
            if (flies)
            {
                float targetY = (state == State.Seek && target != null ? target.transform.position.y + 0.3f : home.y) + Mathf.Sin(Time.time * 2f) * 0.3f;
                v.y = (targetY - transform.position.y) * 2f;
            }
            body.linearVelocity = v;
            if (Mathf.Abs(vx) > 0.05f) facing = Mathf.Sign(vx);

            AnimateModel(vx);
            GuardPath();
        }

        void ScanForFood()
        {
            if (Time.time < nextScan || state == State.Eat || state == State.Rest) return;
            nextScan = Time.time + 0.4f;
            string eats = traits.definition != null ? traits.definition.eats : null;
            if (string.IsNullOrEmpty(eats)) return;

            ObjectTraits best = null;
            float bestDistance = sightRange;
            foreach (var other in ObjectTraits.All)
            {
                if (other == traits || other.IsCarried || other.definition == null || other.definition.food != eats) continue;
                float d = Vector3.Distance(other.transform.position, transform.position);
                if (d < bestDistance) { best = other; bestDistance = d; }
            }
            if (best != null && best != target)
            {
                target = best;
                // Walk into the food instead of pushing it ahead (a long bear never reached it).
                foreach (var mine in GetComponentsInChildren<Collider>())
                    foreach (var theirs in best.GetComponentsInChildren<Collider>())
                        Physics.IgnoreCollision(mine, theirs, true);
                state = State.Seek;
                if (guardian) GameMessages.Show($"{traits.DisplayName} sentiu o cheiro de {best.DisplayName.ToLowerInvariant()}!");
            }
        }

        void StartEating()
        {
            state = State.Eat;
            timer = 1.5f;
            if (target != null && target.Body != null) target.Body.isKinematic = true;
        }

        void FinishEating()
        {
            if (target != null)
            {
                Effects.Burst(target.transform.position + Vector3.up * 0.2f, new Color(0.9f, 0.6f, 0.4f), 8, 2f, 0.1f, 6f);
                Destroy(target.gameObject);
            }
            GameMessages.Show("Nhac! Que delícia!");
            target = null;
            guardian = false;
            state = State.Rest;
            // A fed animal lets the player walk past.
            var player = PlayerController.Instance;
            if (player != null)
                foreach (var mine in GetComponentsInChildren<Collider>())
                    foreach (var theirs in player.GetComponentsInChildren<Collider>())
                        Physics.IgnoreCollision(mine, theirs, true);
        }

        void GuardPath()
        {
            if (!guardian || state != State.Wander) return;
            var player = PlayerController.Instance;
            if (player == null) return;
            float dx = player.transform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 1.6f || Mathf.Abs(player.transform.position.y - transform.position.y) > 2f) return;
            facing = Mathf.Sign(dx);
            player.Knockback(new Vector3(Mathf.Sign(dx), 0.5f, 0f).normalized, 6f);
            if (Time.time > nextGuardMessage)
            {
                GameMessages.Show(guardMessage);
                nextGuardMessage = Time.time + 2f;
            }
        }

        void PickWanderTarget() => wanderTarget = home.x + Random.Range(-wanderRange, wanderRange);

        // Held by the placer: stop walking in the air.
        void OnDisable()
        {
            if (animator != null) animator.SetBool("Moving", false);
            if (gait != null) gait.Speed = 0f;
        }

        void AnimateModel(float vx)
        {
            // Turn toward the walking direction, three-quarters to the camera.
            bool moving = Mathf.Abs(vx) > 0.05f;
            float yaw = facing > 0 ? 125f : 235f;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, yaw, 0), 10f * Time.fixedDeltaTime);
            if (animator != null)
            {
                // Rigged: the walk clip, played faster when running to food.
                animator.SetBool("Moving", moving);
                animator.speed = moving ? Mathf.Clamp(Mathf.Abs(vx) / (speed * 0.5f), 0.8f, 1.6f) : 1f;
            }
            if (gait != null)
            {
                // Rigged without clips: legs, tail and jaw moved in code.
                gait.Speed = Mathf.Abs(vx);
                gait.Eating = state == State.Eat;
            }
            if (model == null) return;
            // Unrigged animals hop while moving; all of them bob while eating.
            var p = model.localPosition;
            float hop = state == State.Eat ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.04f
                      : moving && animator == null && gait == null ? Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.08f : 0f;
            model.localPosition = new Vector3(p.x, Mathf.Lerp(p.y, BaseY + hop, 0.5f), p.z);
        }

        float? baseY;
        float BaseY => baseY ??= model != null ? model.localPosition.y : 0f;
    }
}
