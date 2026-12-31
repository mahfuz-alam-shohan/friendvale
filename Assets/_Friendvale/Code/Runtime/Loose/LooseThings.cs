using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// The bins, signs, cones and balls of one block of town. They stand in one mesh, so untouched they cost one draw for the whole block and
    /// nothing else. Near the player each also has a sleeping body with its weight and shape; the first knock wakes it, its triangles leave the
    /// block's mesh and it moves by itself until it rests. Once everybody is far away it stands where it belongs again.
    /// </summary>
    public sealed class LooseThings : MonoBehaviour
    {
        /// <summary>One piece: where it stands (in this block's space) and which corners and triangles of the mesh are its own.</summary>
        [Serializable]
        public struct Item { public string kind; public Vector3 at; public float yaw; public int corner, corners, index, indices; }

        /// <summary>Loose things have a layer of their own: wheels don't climb them, cameras look past them.</summary>
        public const int Layer = 1;
        const float Near = 60f, Far = 75f, Tidy = 110f;

        public Item[] items = new Item[0];

        LooseBody[] bodies;
        MeshFilter filter;
        MeshRenderer look;
        Mesh whole, left;       // the mesh as it was built, and what is left of it now
        Bounds area;

        internal static readonly List<LooseThings> Blocks = new List<LooseThings>();

        void OnEnable()
        {
            filter = GetComponent<MeshFilter>();
            look = GetComponent<MeshRenderer>();
            if (whole == null) whole = filter.sharedMesh;
            bodies = new LooseBody[items.Length];
            area = whole.bounds;
            area.center += transform.position;
            Blocks.Add(this);
            LooseWatch.Begin();
        }

        void OnDisable()
        {
            Blocks.Remove(this);
            for (int i = 0; i < bodies.Length; i++) Away(i);
        }

        /// <summary>A look now and then: who needs a body, who doesn't any more.</summary>
        internal void Look(Vector3 who)
        {
            bool near = area.SqrDistance(who) < Far * Far;
            for (int i = 0; i < items.Length; i++)
            {
                var b = bodies[i];
                if (b == null)
                {
                    if (near && Flat(transform.position + items[i].at - who) < Near) bodies[i] = Body(i);
                    continue;
                }
                float home = Flat(transform.position + items[i].at - who);
                if (!b.Moved) { if (home > Far) Away(i); }
                else if (home > Tidy && Flat(b.transform.position - who) > Tidy) Away(i);
            }
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        /// <summary>Every frame: which of the woken ones really moved?</summary>
        internal void Follow()
        {
            foreach (var b in bodies)
                if (b != null && !b.Moved && !b.Rigid.IsSleeping() && b.Shifted) Take(b);
        }

        LooseBody Body(int i)
        {
            var it = items[i];
            var kind = LooseKinds.Find(it.kind);
            var go = new GameObject(it.kind) { layer = Layer };
            go.transform.SetParent(transform, false);
            go.transform.localPosition = it.at;
            kind.Shape(go, it.yaw);
            var r = go.AddComponent<Rigidbody>();
            r.mass = kind.weight;
            r.linearDamping = 0.05f;
            r.angularDamping = kind.rolls;
            r.maxAngularVelocity = 45f;
            r.maxDepenetrationVelocity = 4f;
            r.sleepThreshold = 0.02f;
            if (kind.shape == "sign") r.centerOfMass = new Vector3(0f, kind.height * 0.45f, 0f);
            else if (kind.shape != "ball") r.centerOfMass = new Vector3(0f, kind.height * (kind.shape == "cone" ? 0.22f : 0.42f), 0f);
            var b = go.AddComponent<LooseBody>();
            b.Begin(i, kind, r);
            r.Sleep();
            return b;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Corner { public Vector3 at; public uint normal, colour; public Vector2 uv; public uint kind; }

        /// <summary>Its triangles leave the block's mesh and go with the body.</summary>
        void Take(LooseBody b)
        {
            var it = items[b.Number];
            using (var data = Mesh.AcquireReadOnlyMeshData(whole))
            {
                var corners = data[0].GetVertexData<Corner>(0);
                var index = data[0].GetIndexData<ushort>();
                var v = new Corner[it.corners]; var t = new ushort[it.indices];
                for (int i = 0; i < v.Length; i++) { v[i] = corners[it.corner + i]; v[i].at -= it.at; }
                for (int i = 0; i < t.Length; i++) t[i] = (ushort)(index[it.index + i] - it.corner);
                var own = new Mesh { name = it.kind, hideFlags = HideFlags.DontSave };
                own.SetVertexBufferParams(v.Length, whole.GetVertexAttributes());
                own.SetVertexBufferData(v, 0, 0, v.Length);
                own.SetIndexBufferParams(t.Length, IndexFormat.UInt16);
                own.SetIndexBufferData(t, 0, 0, t.Length);
                own.SetSubMesh(0, new SubMeshDescriptor(0, t.Length));
                own.RecalculateBounds();
                b.Show(own, look);
            }
            if (left == null)
            {
                left = Instantiate(whole);
                left.name = whole.name + " (left)";
                left.hideFlags = HideFlags.DontSave;
                filter.sharedMesh = left;
            }
            Fill(it, true);
        }

        /// <summary>Closes a piece's triangles to nothing, or opens them again.</summary>
        void Fill(in Item it, bool empty)
        {
            var t = new ushort[it.indices];
            if (!empty)
                using (var data = Mesh.AcquireReadOnlyMeshData(whole))
                {
                    var index = data[0].GetIndexData<ushort>();
                    for (int i = 0; i < t.Length; i++) t[i] = index[it.index + i];
                }
            left.SetIndexBufferData(t, 0, it.index, t.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        void Away(int i)
        {
            var b = bodies[i];
            if (b == null) return;
            bodies[i] = null;
            if (b.Moved && left != null) Fill(items[i], false);
            b.End();
            foreach (var other in bodies) if (other != null && other.Moved) return;
            if (left == null) return;
            filter.sharedMesh = whole;
            Destroy(left);
            left = null;
        }

        /// <summary>The body of the piece nearest to a place, for tests and pictures.</summary>
        public static LooseBody Closest(Vector3 at, string kind)
        {
            LooseBody best = null; float least = float.MaxValue;
            foreach (var block in Blocks)
                foreach (var b in block.bodies)
                {
                    if (b == null || kind != null && b.Kind.id != kind) continue;
                    float d = (b.transform.position - at).sqrMagnitude;
                    if (d < least) { least = d; best = b; }
                }
            return best;
        }
    }

    /// <summary>One loose thing near the player: asleep until something knocks it.</summary>
    public sealed class LooseBody : MonoBehaviour
    {
        /// <summary>Told when a loose thing is knocked: what, where, and how hard (metres a second).</summary>
        public static event Action<LooseKind, Vector3, float> Knocked;

        public int Number { get; private set; }
        public LooseKind Kind { get; private set; }
        public Rigidbody Rigid { get; private set; }
        /// <summary>It left its place and draws itself.</summary>
        public bool Moved { get; private set; }

        Vector3 home;
        Mesh own;

        internal void Begin(int number, LooseKind kind, Rigidbody rigid)
        {
            Number = number; Kind = kind; Rigid = rigid;
            home = transform.position;
        }

        /// <summary>By more than settling does.</summary>
        internal bool Shifted => (Rigid.position - home).sqrMagnitude > 0.012f * 0.012f || Mathf.Abs(Rigid.rotation.w) < 0.99995f;

        internal void Show(Mesh mesh, MeshRenderer like)
        {
            Moved = true;
            own = mesh;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = like.sharedMaterial;
            r.shadowCastingMode = like.shadowCastingMode;
            r.receiveShadows = like.receiveShadows;
            r.lightProbeUsage = like.lightProbeUsage;
            r.reflectionProbeUsage = like.reflectionProbeUsage;
            r.motionVectorGenerationMode = like.motionVectorGenerationMode;
            Rigid.interpolation = RigidbodyInterpolation.Interpolate;
        }

        internal void End()
        {
            if (own != null) Destroy(own);
            Destroy(gameObject);
        }

        void OnCollisionEnter(Collision c)
        {
            float fast = c.relativeVelocity.magnitude;
            if (fast > 0.7f) Knocked?.Invoke(Kind, transform.position, fast);
            Bump(c, fast);
        }

        float nextFling;

        void OnCollisionStay(Collision c) => Bump(c, c.relativeVelocity.magnitude);

        /// <summary>
        /// A real bumper is round and gives: it takes a thing along and lifts it. A box would tip a cone over, press it down and drive across it.
        /// Light things leave a little faster than the car, heavy ones slower; what is hit near the car's corner goes off to that side.
        /// </summary>
        void Bump(Collision c, float fast)
        {
            var car = c.rigidbody;
            if (fast < 2.5f || Time.time < nextFling || car == null || car.mass < 300f) return;
            var at = c.GetContact(0).point;
            var going = car.GetPointVelocity(at);
            going.y = 0f;
            float speed = going.magnitude;
            if (speed < 2.5f || Vector3.Dot(Rigid.worldCenterOfMass - car.worldCenterOfMass, going) < 0f) return;      // only what lies ahead of it
            nextFling = Time.time + 0.08f;       // short: when the next cone in a row stops it, the bumper is there again within a quarter of a second
            var way = going / speed;
            var side = Vector3.Cross(Vector3.up, way);
            float light = Mathf.InverseLerp(24f, 3f, Rigid.mass), off = Mathf.Clamp(Vector3.Dot(at - car.worldCenterOfMass, side), -1f, 1f);
            var want = way * (speed * Mathf.Lerp(0.55f, 1.15f, light)) + side * (speed * 0.22f * off) + Vector3.up * Mathf.Min(2.2f, speed * 0.2f * light);
            Rigid.AddForce(want - Rigid.linearVelocity, ForceMode.VelocityChange);
        }

        /// <summary>Somebody on foot walks into it: light things roll and tip, heavy ones only sway. For a CharacterController's own report.</summary>
        public static void Push(ControllerColliderHit hit, Vector3 going)
        {
            var r = hit.rigidbody;
            if (r == null || r.isKinematic || hit.gameObject.layer != LooseThings.Layer || hit.moveDirection.y < -0.4f) return;
            going.y = 0f;
            float fast = going.magnitude;
            if (fast < 0.3f) return;
            var way = going / fast;
            // A foot gives a ball a kick; a heavier thing gets what a hip gives it, about 60 newtons.
            float have = Vector3.Dot(r.linearVelocity, way), want = r.mass < 1f ? fast * 1.35f + 0.6f : fast;
            float gives = Mathf.Min((want - have) * r.mass, r.mass < 1f ? 10f : 60f * Time.deltaTime * 2f);
            if (gives <= 0f) return;
            r.AddForceAtPosition(way * gives, r.mass < 1f ? r.worldCenterOfMass : hit.point, ForceMode.Impulse);
            if (r.mass < 1f) r.AddForce(Vector3.up * gives * 0.14f, ForceMode.Impulse);
        }
    }

    /// <summary>Goes round the blocks five times a second; between that only the few woken things are looked at.</summary>
    sealed class LooseWatch : MonoBehaviour
    {
        static LooseWatch one;
        CellStreamer streamer;
        float wait;

        internal static void Begin()
        {
            if (one != null || !Application.isPlaying) return;
            var go = new GameObject("Loose things") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            one = go.AddComponent<LooseWatch>();
        }

        void Update()
        {
            if (LooseThings.Blocks.Count == 0) return;
            wait -= Time.deltaTime;
            if (wait <= 0f)
            {
                wait = 0.2f;
                if (streamer == null) streamer = FindFirstObjectByType<CellStreamer>();
                if (streamer != null && streamer.target != null)
                {
                    var who = streamer.target.position;
                    foreach (var b in LooseThings.Blocks) b.Look(who);
                }
            }
            foreach (var b in LooseThings.Blocks) b.Follow();
        }
    }
}
