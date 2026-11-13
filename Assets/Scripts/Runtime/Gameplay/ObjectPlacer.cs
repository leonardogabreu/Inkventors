using System.Collections.Generic;
using Inkventors.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Lets the player choose where written objects go, like Scribblenauts. A new object hangs in
    /// front of the player and follows the mouse until a click places it (Esc or right click
    /// removes it). Objects already created can be dragged with the left button; a quick click
    /// without dragging goes to <see cref="PlayerHands"/> instead.
    /// While held, the object is frozen (no physics, collisions or behaviors). Spots where it would
    /// sit inside the ground, a wall or another body are refused: the object turns see-through and
    /// red, and the HUD draws a red X over it.
    /// </summary>
    public class ObjectPlacer : MonoBehaviour
    {
        public static ObjectPlacer Instance { get; private set; }

        [Tooltip("How deep the object may sink into something before the spot is refused.")]
        public float tolerance = 0.04f;
        [Tooltip("A press turns into a drag after moving this many pixels or lasting this long.")]
        public float dragPixels = 8f;
        public float dragSeconds = 0.25f;

        public bool Placing => held != null;
        /// <summary>True while a new object waits for its first click (as opposed to a drag).</summary>
        public bool PlacingNew => held != null && fresh;
        /// <summary>The held object can't be placed where it is.</summary>
        public bool Blocked { get; private set; }
        /// <summary>World bounds of the held object at its full size.</summary>
        public Bounds HeldBounds { get; private set; }

        ObjectSpawner spawner;
        GameObject held;
        ObjectTraits traits;
        bool fresh;
        bool dragging;
        Vector3 grabOffset;
        Vector3 returnPosition;
        Quaternion returnRotation;
        Vector2 lastMouse;
        bool mouseKnown;
        Bounds localBounds;

        readonly List<Behaviour> paused = new List<Behaviour>();
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material[]> originals = new List<Material[]>();
        readonly List<Material[]> ghosts = new List<Material[]>();
        readonly List<ShadowCastingMode> shadows = new List<ShadowCastingMode>();
        readonly Collider[] nearby = new Collider[32];
        bool ghostShown;
        bool active;
        Collider pressed;
        bool pressPending;
        Vector2 pressScreen;
        float pressTime;
        // Button edges tracked by hand: simulated input changes the state without the per-frame flags.
        bool leftHeld, rightHeld, leftDown, leftUp, rightDown;

        void Awake()
        {
            Instance = this;
            spawner = GetComponent<ObjectSpawner>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Picks up an object: a new one follows the mouse until a click, an old one until release.</summary>
        public void Begin(GameObject go, bool isNew)
        {
            if (held != null)
            {
                // A new word while the last object is still in hand: leave it there if it fits.
                if (!Blocked && !StillPopping()) Place();
                else Cancel();
            }
            if (go == null || !go.TryGetComponent(out traits)) return;
            ObjectMenu.Close();

            held = go;
            active = true;
            fresh = isNew;
            dragging = !isNew;
            returnPosition = go.transform.position;
            returnRotation = go.transform.rotation;
            traits.IsCarried = true; // animals and hands leave it alone

            foreach (var b in go.GetComponentsInChildren<MonoBehaviour>())
            {
                if (b is ObjectTraits || b is SpawnPop || !b.enabled) continue;
                b.enabled = false;
                paused.Add(b);
            }
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                c.enabled = false;
                colliders.Add(c);
            }
            if (traits.Body != null)
            {
                if (!traits.Body.isKinematic) traits.Body.linearVelocity = Vector3.zero;
                traits.Body.isKinematic = true;
            }

            // Upright, as it was created; bounds measured in its own space so the pop-in scale doesn't matter.
            if (traits.definition != null) SetPose(go.transform.position, Quaternion.Euler(0, traits.definition.yaw, 0));
            localBounds = traits.LocalRendererBounds();
            BuildGhost();

            // A drag starts from Update, where the cursor is current; a new object reads it on its first frame.
            var mouse = Mouse.current;
            mouseKnown = dragging && mouse != null;
            if (mouseKnown) lastMouse = mouse.position.ReadValue();
            if (dragging && CursorOnPlane(out var point)) grabOffset = go.transform.position - point;
            else grabOffset = go.transform.position - FullBounds(go.transform.position).center;
            MoveTo(go.transform.position);
        }

        void Update()
        {
            ReadButtons();
            if (held == null)
            {
                if (active) Clear(); // destroyed while held (Delete key)
                UpdatePress();
                return;
            }

            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var player = PlayerController.Instance;
            if (player != null && player.InputBlocked) return; // typing the next word
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { Cancel(); return; }
            if (mouse == null) return;
            if (rightDown) { Cancel(); return; }

            // Follow the mouse only once it moves, so a new object first shows up in front of the player.
            var screen = mouse.position.ReadValue();
            if (!mouseKnown) { lastMouse = screen; mouseKnown = true; }
            if ((screen - lastMouse).sqrMagnitude > 0.5f && CursorOnPlane(out var point))
            {
                lastMouse = screen;
                MoveTo(point + grabOffset);
            }
            else Refresh();

            bool release = dragging ? leftUp : leftDown;
            if (!release || StillPopping()) return;
            if (!Blocked) Place();
            else if (dragging) Cancel();
            else GameMessages.Show("Aqui não cabe!");
        }

        void ReadButtons()
        {
            var mouse = Mouse.current;
            bool left = mouse != null && mouse.leftButton.isPressed;
            bool right = mouse != null && mouse.rightButton.isPressed;
            leftDown = left && !leftHeld;
            leftUp = !left && leftHeld;
            rightDown = right && !rightHeld;
            leftHeld = left;
            rightHeld = right;
        }

        /// <summary>A press on something becomes a drag (created objects only) or, if let go soon, a click.</summary>
        void UpdatePress()
        {
            var mouse = Mouse.current;
            var player = PlayerController.Instance;
            var camera = Camera.main;
            if (mouse == null || camera == null || LevelManager.LevelComplete || (player != null && player.InputBlocked))
            {
                pressPending = false;
                return;
            }
            var screen = mouse.position.ReadValue();
            if (leftDown && ObjectMenu.IsOpen)
            {
                // Presses on the menu are its own; anywhere else close it (and may open another).
                if (ObjectMenu.Covers != null && ObjectMenu.Covers(screen))
                {
                    pressPending = false;
                    return;
                }
                ObjectMenu.Close();
            }
            if (leftDown)
            {
                pressPending = true;
                pressed = PlayerHands.Pick(camera, screen);
                pressScreen = screen;
                pressTime = Time.time;
            }
            if (!pressPending) return;

            if (leftUp)
            {
                pressPending = false;
                var hands = player != null ? player.GetComponent<PlayerHands>() : null;
                if (hands != null) hands.Click(pressed);
                return;
            }
            bool drag = (screen - pressScreen).magnitude > dragPixels || Time.time - pressTime > dragSeconds;
            if (!drag) return;
            pressPending = false;
            var target = Draggable(pressed, player);
            if (target != null) Begin(target.gameObject, false);
        }

        ObjectTraits Draggable(Collider clicked, PlayerController player)
        {
            var target = ObjectTraits.Of(clicked);
            if (target == null || target.IsCarried || spawner == null || !IsSpawned(target.gameObject)) return null;
            if (player != null)
            {
                if (player.Riding && player.Mount is Component mount && mount.gameObject == target.gameObject) return null;
                if (player.Climbing && target.GetComponent<Climbable>() != null) return null;
            }
            return target;
        }

        bool IsSpawned(GameObject go)
        {
            foreach (var s in spawner.SpawnedObjects)
                if (s == go) return true;
            return false;
        }

        /// <summary>Moves the held object (for tests and the mouse) and re-checks the spot.</summary>
        public void MoveTo(Vector3 position)
        {
            if (held == null) return;
            position.z = 0f;
            var definition = traits.definition;
            // Ground things (ladders, trees, fires) sit on whatever is under them; bridges stay where put.
            bool snap = definition != null && definition.anchored && !definition.HasTag("ponte");
            bool floating = false;
            if (snap)
            {
                if (spawner != null && spawner.TryFindSurface(position.x, position.y + 0.3f, out float top)) position.y = top;
                else floating = true;
            }
            SetPose(position, held.transform.rotation);
            Refresh(floating);
        }

        void Refresh(bool floating = false)
        {
            HeldBounds = FullBounds(held.transform.position);
            SetBlocked(floating || Overlaps());
        }

        /// <summary>True when the held object, at full size, sinks into anything solid.</summary>
        bool Overlaps()
        {
            var b = HeldBounds;
            int count = Physics.OverlapBoxNonAlloc(b.center, b.extents, nearby, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            if (count == 0) return false;

            // Colliders are switched on only for this check (no physics step runs in between,
            // so nothing touches them) and measured at the size the object will have.
            var pop = held.GetComponent<SpawnPop>();
            var scale = held.transform.localScale;
            if (pop != null) held.transform.localScale = pop.TargetScale;
            bool bridge = traits.HasTag("ponte");
            bool blocked = false;
            foreach (var own in colliders)
            {
                if (own == null || own.isTrigger) continue;
                // A bridge deck is meant to rest sunk into the two edges it joins: it only
                // counts as blocked if it still hits something when lifted by its thickness.
                float lift = bridge && own is BoxCollider box ? box.size.y * own.transform.lossyScale.y : 0f;
                var ownPosition = own.transform.position + Vector3.up * lift;
                own.enabled = true;
                for (int i = 0; i < count && !blocked; i++)
                {
                    var other = nearby[i];
                    if (other == own || other.transform.IsChildOf(held.transform)) continue;
                    if (Physics.ComputePenetration(own, ownPosition, own.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out _, out float depth)
                        && depth > tolerance)
                        blocked = true;
                }
                own.enabled = false;
                if (blocked) break;
            }
            held.transform.localScale = scale;
            return blocked;
        }

        Bounds FullBounds(Vector3 position)
        {
            var pop = held.GetComponent<SpawnPop>();
            var scale = pop != null ? pop.TargetScale : held.transform.localScale;
            var matrix = Matrix4x4.TRS(position, held.transform.rotation, scale);
            var result = new Bounds(matrix.MultiplyPoint3x4(localBounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = localBounds.center + Vector3.Scale(localBounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                result.Encapsulate(matrix.MultiplyPoint3x4(corner));
            }
            return result;
        }

        /// <summary>Moves the body too, or physics (interpolation) would pull the transform back.</summary>
        void SetPose(Vector3 position, Quaternion rotation)
        {
            held.transform.SetPositionAndRotation(position, rotation);
            if (traits.Body != null)
            {
                traits.Body.position = position;
                traits.Body.rotation = rotation;
            }
        }

        bool StillPopping() => held != null && held.GetComponent<SpawnPop>() != null;

        bool CursorOnPlane(out Vector3 point)
        {
            point = default;
            var camera = Camera.main;
            var mouse = Mouse.current;
            if (camera == null || mouse == null) return false;
            var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (Mathf.Abs(ray.direction.z) < 1e-4f) return false;
            float t = -ray.origin.z / ray.direction.z;
            if (t <= 0f) return false;
            point = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>Leaves the held object where it is and lets it come alive.</summary>
        public void Place()
        {
            if (held == null) return;
            var go = held;
            Release();
            Effects.Burst(HeldBounds.center, Color.white, 6, 1.5f, 0.08f);
            if (go.TryGetComponent<ObjectTraits>(out var t) && t.Body != null && t.definition != null)
                t.Body.isKinematic = t.definition.anchored;
        }

        /// <summary>A new object is removed; a dragged one goes back where it was.</summary>
        public void Cancel()
        {
            if (held == null) return;
            var go = held;
            bool remove = fresh;
            if (!remove)
            {
                SetPose(returnPosition, returnRotation);
                if (traits.Body != null && traits.definition != null) traits.Body.isKinematic = traits.definition.anchored;
            }
            Release();
            if (remove) Destroy(go);
        }

        void Release()
        {
            ShowGhost(false);
            foreach (var c in colliders) if (c != null) c.enabled = true;
            foreach (var b in paused) if (b != null) b.enabled = true;
            if (traits != null) traits.IsCarried = false;
            Clear();
        }

        void Clear()
        {
            foreach (var m in ghosts)
                foreach (var g in m) if (g != null) Destroy(g);
            active = false;
            held = null;
            traits = null;
            Blocked = false;
            ghostShown = false;
            paused.Clear();
            colliders.Clear();
            renderers.Clear();
            originals.Clear();
            ghosts.Clear();
            shadows.Clear();
        }

        void SetBlocked(bool value)
        {
            Blocked = value;
            ShowGhost(value);
        }

        void BuildGhost()
        {
            foreach (var r in held.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var source = r.sharedMaterials;
                var copies = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    var m = source[i] != null ? new Material(source[i]) : null;
                    if (m != null && m.HasProperty("_SrcBlend"))
                    {
                        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZTest", (float)CompareFunction.Always);
                        m.renderQueue = (int)RenderQueue.Transparent;
                        var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                        m.SetColor("_BaseColor", new Color(c.r, c.g * 0.55f, c.b * 0.55f, 0.45f));
                    }
                    copies[i] = m;
                }
                renderers.Add(r);
                originals.Add(source);
                ghosts.Add(copies);
                shadows.Add(r.shadowCastingMode);
            }
        }

        void ShowGhost(bool show)
        {
            if (show == ghostShown) return;
            ghostShown = show;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sharedMaterials = show ? ghosts[i] : originals[i];
                renderers[i].shadowCastingMode = show ? ShadowCastingMode.Off : shadows[i];
            }
        }
    }
}
