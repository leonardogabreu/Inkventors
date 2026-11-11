using Inkventors.Gameplay;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>The player can pick it up with E, carry it overhead, drop it or hand it over.</summary>
    public class Carryable : MonoBehaviour { }

    /// <summary>
    /// Ladders, seen side-on: the player stands beside one, faces it and climbs with W/S.
    /// The ladder is solid; a wider trigger around it is where the player can grab it.
    /// </summary>
    public class Climbable : MonoBehaviour
    {
        [Tooltip("How far beside the ladder the player can grab it.")]
        public float grabMargin = 0.8f;

        [Tooltip("Half thickness of the ladder at its top, as a fraction of the base (it is an A-frame).")]
        public float topTaper = 0.12f;

        /// <summary>Ladder center along x, in world space (the ladder is seen side-on).</summary>
        public float CenterX { get; private set; }

        /// <summary>The ladder's solid colliders (the player ignores them while climbing).</summary>
        public Collider[] Solids { get; private set; } = new Collider[0];

        float bottomY, topY, bottomHalf = 0.15f, topHalf = 0.05f;
        BoxCollider box;
        Vector3 sizedForScale;

        void Start()
        {
            Solids = GetComponentsInChildren<Collider>();
            foreach (var c in Solids)
            {
                if (c is MeshCollider mc) mc.convex = true;
                c.isTrigger = false;
            }
            box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            FitBox();
        }

        void Update()
        {
            // The ladder pops in from a tiny scale; keep the grab margin in meters as it grows.
            if (transform.lossyScale != sizedForScale) FitBox();
        }

        void FitBox()
        {
            var local = Local();
            var scale = transform.lossyScale;
            sizedForScale = scale;
            box.center = local.center;
            box.size = local.size + new Vector3(grabMargin * 2f / Mathf.Max(scale.x, 0.01f), 0f, grabMargin * 2f / Mathf.Max(scale.z, 0.01f));
            Measure();
        }

        Bounds Local()
        {
            var traits = GetComponent<ObjectTraits>();
            return traits != null ? traits.LocalRendererBounds() : new Bounds(Vector3.up, Vector3.one);
        }

        /// <summary>Works out where the ladder's sides are in world space (call again if it moved).</summary>
        public void Measure()
        {
            var local = Local();
            var scale = transform.lossyScale;
            var depthAxis = transform.forward;  // the A-frame opens along its local z
            var widthAxis = transform.right;
            float depth = local.extents.z * scale.z * Mathf.Abs(depthAxis.x);
            float width = local.extents.x * scale.x * Mathf.Abs(widthAxis.x);
            CenterX = transform.TransformPoint(local.center).x;
            bottomHalf = depth + width;
            topHalf = depth * topTaper + width;
            bottomY = transform.TransformPoint(local.min).y;
            topY = bottomY + local.size.y * scale.y;
        }

        /// <summary>Height of the ladder's top in world space.</summary>
        public float TopY => topY;

        /// <summary>Distance from the center to the ladder's side at height <paramref name="y"/>.</summary>
        public float HalfDepthAt(float y) => Mathf.Lerp(bottomHalf, topHalf, Mathf.InverseLerp(bottomY, topY, y));
    }

    /// <summary>Trampolines and mushrooms: launches whatever lands on top.</summary>
    public class Bouncy : MonoBehaviour
    {
        public float bounceSpeed = 13f;

        void OnCollisionEnter(Collision collision)
        {
            var body = collision.rigidbody;
            if (body == null) return;
            var top = GetTop();
            if (collision.collider.bounds.min.y < top - 0.35f) return; // hit from the side

            Effects.Burst(collision.GetContact(0).point, new Color(1f, 1f, 1f), 6, 2f, 0.1f);
            if (body.TryGetComponent<PlayerController>(out var player)) player.Launch(bounceSpeed);
            else body.linearVelocity = new Vector3(body.linearVelocity.x, bounceSpeed * 0.8f, 0f);
        }

        float GetTop()
        {
            float top = float.MinValue;
            foreach (var c in GetComponentsInChildren<Collider>()) top = Mathf.Max(top, c.bounds.max.y);
            return top;
        }
    }

    /// <summary>Puts out fire. Water drops and ice are used up; the extinguisher sprays from a distance.</summary>
    public class Extinguisher : MonoBehaviour
    {
        public float reach;
        public bool consumed = true;

        void Awake()
        {
            var traits = GetComponent<ObjectTraits>();
            if (traits != null && traits.Id == "extintor")
            {
                reach = 3f;
                consumed = false;
            }
        }
    }

    /// <summary>Burns when touched by fire: darkens, then crumbles.</summary>
    public class Flammable : MonoBehaviour
    {
        public float burnTime = 1.5f;
        bool burning;

        public void Ignite()
        {
            if (burning) return;
            burning = true;
            StartCoroutine(Burn());
        }

        System.Collections.IEnumerator Burn()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            for (float t = 0; t < burnTime; t += Time.deltaTime)
            {
                foreach (var r in renderers) r.material.color = Color.Lerp(Color.white, new Color(0.15f, 0.12f, 0.1f), t / burnTime);
                if (Random.value < 0.15f) Effects.Burst(transform.position + Vector3.up * 0.5f, new Color(1f, 0.5f, 0.1f), 2, 1.5f, 0.12f, -2f);
                yield return null;
            }
            Effects.Smoke(transform.position + Vector3.up * 0.5f);
            Destroy(gameObject);
        }
    }

    /// <summary>Cracked walls and similar: destroyed by explosions.</summary>
    public class Breakable : MonoBehaviour
    {
        public void Break()
        {
            var r = GetComponentInChildren<Renderer>();
            var center = r != null ? r.bounds.center : transform.position;
            Effects.Debris(center, new Color(0.6f, 0.58f, 0.55f));
            Effects.Smoke(center);
            Destroy(gameObject);
        }
    }

    /// <summary>Axes: knock down anything tagged "cortavel" (trees) on contact.</summary>
    public class Cutter : MonoBehaviour
    {
        void OnCollisionEnter(Collision collision) => TryCut(collision.collider);
        void OnTriggerEnter(Collider other) => TryCut(other);

        void TryCut(Collider other)
        {
            var target = ObjectTraits.Of(other);
            if (target == null || !target.HasTag("cortavel") || target.Body == null) return;
            Effects.Burst(other.bounds.center, new Color(0.55f, 0.35f, 0.2f), 10, 3f, 0.15f, 9.8f);
            target.Body.isKinematic = false;
            target.Body.AddTorque(Vector3.forward * -target.Body.mass * 2f, ForceMode.Impulse);
            GameMessages.Show($"{target.DisplayName} cortada!");
            Destroy(target.GetComponent<Cutter>());
        }
    }

    /// <summary>Bombs: explode a few seconds after being created, breaking walls and pushing things.</summary>
    public class Explosive : MonoBehaviour
    {
        public float fuseSeconds = 4f;
        public float radius = 3.5f;
        float timer;
        Vector3 baseScale;

        void Update()
        {
            timer += Time.deltaTime;
            if (GetComponent<SpawnPop>() == null)
            {
                if (baseScale == Vector3.zero) baseScale = transform.localScale;
                float pulse = 1f + 0.08f * Mathf.Sin(timer * Mathf.Lerp(6f, 30f, timer / fuseSeconds));
                transform.localScale = baseScale * pulse;
            }
            if (timer >= fuseSeconds) Explode();
        }

        void Explode()
        {
            var center = transform.position + Vector3.up * 0.3f;
            Effects.Explosion(center);
            Effects.Smoke(center);
            foreach (var hit in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                var breakable = hit.GetComponentInParent<Breakable>();
                if (breakable != null) { breakable.Break(); continue; }
                var player = hit.GetComponentInParent<PlayerController>();
                if (player != null) { player.Knockback((player.transform.position - center).normalized, 9f); continue; }
                var body = hit.attachedRigidbody;
                if (body != null && !body.isKinematic) body.AddExplosionForce(body.mass * 12f, center, radius, 0.5f, ForceMode.Impulse);
            }
            GameMessages.Show("BUM!");
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Hot-air balloon, a mount: the player gets in with E and flies it with A/D and W/S.
    /// It stops at walls and ceilings, never sinks into the ground and only goes so high.
    /// </summary>
    public class Floater : MonoBehaviour, IMovingPlatform, IMountable
    {
        public float steerSpeed = 2.4f;
        public float climbSpeed = 1.8f;
        [Tooltip("Highest the basket can go above where the balloon appeared.")]
        public float maxAltitude = 7f;
        [Tooltip("How high the rider's feet sit above the bottom of the basket.")]
        public float seatHeight = -0.08f;

        public Vector3 Velocity { get; private set; }
        public string GetOnLabel => "subir no balão";
        public string GetOffLabel => "descer do balão";

        Vector3 start;
        bool started;
        Vector2 steer;
        Rigidbody body;
        BoxCollider basket;
        Vector3 localSize = new Vector3(0.6f, 1f, 0.6f);
        // Measured from the current scale: the balloon pops in from a tiny size.
        float Height => localSize.y * transform.lossyScale.y;
        float HalfWidth => Mathf.Max(localSize.x * transform.lossyScale.x, localSize.z * transform.lossyScale.z) * 0.5f;
        readonly RaycastHit[] hits = new RaycastHit[8];

        void Start()
        {
            start = transform.position;
            body = GetComponent<Rigidbody>();
            basket = GetComponent<BoxCollider>();
            if (TryGetComponent<ObjectTraits>(out var traits)) localSize = traits.LocalRendererBounds().size;
            GameMessages.Show("Chegue perto do balão e aperte E para subir!");
        }

        Bounds Basket => basket != null ? basket.bounds : new Bounds(transform.position, Vector3.one * 0.5f);

        public Vector3 SeatPosition
        {
            get
            {
                var b = Basket;
                return new Vector3(b.center.x, b.min.y + seatHeight, 0f);
            }
        }

        public Vector3 ExitPosition(float side)
        {
            var b = Basket;
            return new Vector3(b.center.x + side * (b.extents.x + 0.45f), b.max.y + 0.05f, 0f);
        }

        public void OnMounted(PlayerController rider)
        {
            if (!started) GameMessages.Show("A/D: mover o balão · W/S: subir e descer", 4f);
            started = true;
        }

        public void OnDismounted(PlayerController rider) => steer = Vector2.zero;

        public void Drive(Vector2 input) => steer = input;

        void FixedUpdate()
        {
            if (!started)
            {
                Velocity = Vector3.zero;
                return;
            }
            var pos = body != null ? body.position : transform.position;
            var target = pos;
            float dt = Time.fixedDeltaTime;
            if (Mathf.Abs(steer.x) > 0.01f && !Blocked(Mathf.Sign(steer.x)))
                target.x += steer.x * steerSpeed * dt;
            if (steer.y > 0.01f && !CeilingAbove())
                target.y = Mathf.Min(pos.y + steer.y * climbSpeed * dt, Mathf.Max(pos.y, start.y + maxAltitude));
            else if (steer.y < -0.01f)
                target.y = Mathf.Max(pos.y + steer.y * climbSpeed * dt, Mathf.Min(pos.y, FloorY(pos)));
            Velocity = (target - pos) / dt;
            if (body != null) body.MovePosition(target);
            else transform.position = target;
        }

        /// <summary>True when something solid is just ahead of the basket or the envelope.</summary>
        bool Blocked(float side)
        {
            var b = Basket;
            float top = b.min.y + Height;
            foreach (float y in new[] { b.center.y, (b.center.y + top) * 0.5f, top - 0.3f })
            {
                var from = new Vector3(b.center.x, y, 0f);
                float reach = (y == b.center.y ? b.extents.x : HalfWidth) + 0.3f;
                int count = Physics.RaycastNonAlloc(from, Vector3.right * side, hits, reach, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (!IsOwnOrRider(hits[i].collider)) return true;
            }
            return false;
        }

        bool CeilingAbove()
        {
            var b = Basket;
            var from = new Vector3(b.center.x, b.min.y + Height - 0.2f, 0f);
            int count = Physics.RaycastNonAlloc(from, Vector3.up, hits, 0.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!IsOwnOrRider(hits[i].collider)) return true;
            return false;
        }

        /// <summary>Lowest the balloon may go: the ground under the basket, or its start height over a gap.</summary>
        float FloorY(Vector3 pos)
        {
            var b = Basket;
            var from = new Vector3(b.center.x, b.min.y - 0.05f, 0f);
            float best = float.MaxValue;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 30f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!IsOwnOrRider(hits[i].collider)) best = Mathf.Min(best, hits[i].distance);
            float floorOffset = pos.y - b.min.y;
            return best < float.MaxValue ? b.min.y - best + floorOffset + 0.02f : start.y;
        }

        bool IsOwnOrRider(Collider c)
        {
            if (c.transform.IsChildOf(transform)) return true;
            var player = PlayerController.Instance;
            return player != null && c.transform.IsChildOf(player.transform);
        }
    }
}
