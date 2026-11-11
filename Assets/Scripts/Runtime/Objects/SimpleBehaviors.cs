using Inkventors.Gameplay;
using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>The player can pick it up with E, carry it overhead, drop it or hand it over.</summary>
    public class Carryable : MonoBehaviour { }

    /// <summary>
    /// Ladders: the player climbs with W/S while inside it. Its colliders become triggers so the
    /// player passes through the rungs instead of bumping into them.
    /// </summary>
    public class Climbable : MonoBehaviour
    {
        void Start()
        {
            foreach (var c in GetComponentsInChildren<Collider>())
            {
                if (c is MeshCollider mc) mc.convex = true;
                c.isTrigger = true;
            }
        }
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
    /// Hot-air balloon, a mount: once the player gets in (E) it rises, then the rider steers it
    /// with A/D and W/S. It stops at walls and never sinks into the ground.
    /// </summary>
    public class Floater : MonoBehaviour, IMovingPlatform, IMountable
    {
        public float riseHeight = 4.5f;
        public float riseSpeed = 1.2f;
        public float steerSpeed = 2.4f;
        public float climbSpeed = 1.6f;
        public float maxExtraHeight = 2f;
        [Tooltip("How high the rider's feet sit above the bottom of the basket.")]
        public float seatHeight = 0.12f;

        public Vector3 Velocity { get; private set; }
        public string GetOnLabel => "subir no balão";
        public string GetOffLabel => "descer do balão";

        Vector3 start;
        bool started, risen;
        Vector2 steer;
        Rigidbody body;
        BoxCollider basket;
        float height = 3f, halfWidth = 1f;
        readonly RaycastHit[] hits = new RaycastHit[8];

        void Start()
        {
            start = transform.position;
            body = GetComponent<Rigidbody>();
            basket = GetComponent<BoxCollider>();
            if (TryGetComponent<ObjectTraits>(out var traits))
            {
                var size = Vector3.Scale(traits.LocalRendererBounds().size, transform.lossyScale);
                height = size.y;
                halfWidth = Mathf.Max(size.x, size.z) * 0.5f;
            }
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

        public void OnMounted(PlayerController rider) => started = true;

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
            float topY = start.y + riseHeight;

            if (!risen)
            {
                target.y = Mathf.MoveTowards(pos.y, topY, riseSpeed * dt);
                if (topY - target.y < 0.01f)
                {
                    risen = true;
                    if (PlayerController.Instance != null && PlayerController.Instance.Mount == (IMountable)this)
                        GameMessages.Show("A/D: guiar o balão · W/S: subir e descer", 4f);
                }
            }
            else
            {
                if (Mathf.Abs(steer.x) > 0.01f && !Blocked(Mathf.Sign(steer.x)))
                    target.x += steer.x * steerSpeed * dt;
                if (Mathf.Abs(steer.y) > 0.01f)
                    target.y = Mathf.Clamp(pos.y + steer.y * climbSpeed * dt, FloorY(pos), topY + maxExtraHeight);
            }
            Velocity = (target - pos) / dt;
            if (body != null) body.MovePosition(target);
            else transform.position = target;
        }

        /// <summary>True when something solid is just ahead of the basket or the envelope.</summary>
        bool Blocked(float side)
        {
            var b = Basket;
            float top = b.min.y + height;
            foreach (float y in new[] { b.center.y, (b.center.y + top) * 0.5f, top - 0.3f })
            {
                var from = new Vector3(b.center.x, y, 0f);
                float reach = (y == b.center.y ? b.extents.x : halfWidth) + 0.3f;
                int count = Physics.RaycastNonAlloc(from, Vector3.right * side, hits, reach, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (!IsOwnOrRider(hits[i].collider)) return true;
            }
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
