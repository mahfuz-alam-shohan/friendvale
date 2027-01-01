using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.People
{
    /// <summary>
    /// A person in the world: what they wear, how they move and how they are drawn. The player, friends and townspeople all
    /// are one of these; whoever owns it calls Move once a frame with where the body is, and the rest follows.
    /// One draw per person (and one for the shadow), lighter meshes with distance, nothing at all while out of sight.
    /// </summary>
    public sealed class Person : MonoBehaviour
    {
        /// <summary>The space a body can fill round its spot, for deciding whether it is in sight.</summary>
        public static readonly Bounds Reach = new Bounds(new Vector3(0f, 1.05f, 0f), new Vector3(2.4f, 2.7f, 2.4f));

        static readonly int BonesId = Shader.PropertyToID("_Bones"), DetailId = Shader.PropertyToID("_Detail"),
            SheetsId = Shader.PropertyToID("_Sheets"), SurfacesId = Shader.PropertyToID("_Surfaces");

        /// <summary>Past this the pose is worked out every other frame (the body itself still moves every frame).</summary>
        const float HalfRateFrom = 40f;
        const float FeetUntil = 45f;

        /// <summary>The one the camera follows: always the full mesh and full sheets.</summary>
        public bool Main;

        /// <summary>Set by whoever owns the person, before Move.</summary>
        public bool Crouching, Balancing;
        /// <summary>How high the feet are on a ladder whose foot is `place`; null when not on one.</summary>
        public float? OnLadder;

        public Look Look { get; private set; }
        public Mover Mover { get; private set; }
        public Renderer Body => drawn;
        /// <summary>True once there is something to see.</summary>
        public bool Dressed => outfit != null;

        readonly Vector4[] rows = new Vector4[Bone.Drawn * 3];
        Outfit outfit;
        Material material;
        MaterialPropertyBlock pose;
        MeshFilter filter;
        MeshRenderer drawn, shadow;
        MeshFilter shadowFilter;
        GameObject shade;
        int level = -1;
        float waited, height;
        bool standing;
        int changes;
        MoveInput now;
        static int turnTaker;
        int number;

        bool hidden;
        /// <summary>Not drawn, but still there. With KeepShadow the shadow stays.</summary>
        public bool KeepShadow;
        public bool Hidden
        {
            get => hidden;
            set
            {
                if (hidden == value) return;
                hidden = value;
                drawn.enabled = Dressed && !hidden;
                shadow.enabled = Dressed && (!hidden || KeepShadow);
                if (shade != null && hidden) shade.SetActive(false);
            }
        }

        void Awake() => Begin();

        /// <summary>Awake doesn't run in the editor, where pictures are taken.</summary>
        void Begin()
        {
            if (drawn != null) return;
            number = turnTaker++;
            if (!Application.isPlaying) { pictured.RemoveAll(p => p == null); pictured.Add(this); }
            filter = gameObject.AddComponent<MeshFilter>();
            drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.enabled = false;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            drawn.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            // The shadow map can't show the folds of a sleeve, so the shadow is thrown by a lighter model.
            var thrower = new GameObject("Shadow") { hideFlags = gameObject.hideFlags };
            thrower.transform.SetParent(transform, false);
            shadowFilter = thrower.AddComponent<MeshFilter>();
            shadow = thrower.AddComponent<MeshRenderer>();
            shadow.enabled = false;
            shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            shadow.receiveShadows = false;
            shadow.lightProbeUsage = LightProbeUsage.Off;
            shadow.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Puts on a look; the old one stays until the new one is ready.</summary>
        public void Wear(Look look)
        {
            Begin();
            look = Wardrobe.Catalog.Fit(look);
            if (look.Equals(Look)) return;
            changes++;
            bool other = look.Sex != Look.Sex;
            Look = look;
            if (!Application.isPlaying) { PutOn(Wardrobe.GetNow(look, !Main), other); return; }
            StartCoroutine(Change(look, changes, other));
        }

        IEnumerator Change(Look look, int change, bool other)
        {
            Outfit got = null;
            yield return Wardrobe.Get(look, !Main, this, o => got = o);
            if (got == null) yield break;
            if (change != changes) { Wardrobe.Release(got); yield break; }   // changed their mind meanwhile
            PutOn(got, other || Mover == null || Mover.Skeleton != Wardrobe.Skeleton(look.Sex));
        }

        void PutOn(Outfit o, bool otherBody)
        {
            var old = outfit;
            outfit = o;
            if (Mover == null || otherBody)
            {
                Mover = new Mover(Wardrobe.Skeleton(o.Look.Sex), Wardrobe.Motions(o.Look.Sex), (uint)(number * 7919 + 17)) { Ground = Feet.Shared, Taken = StandsLikeThat };
                Mover.Reset(now);
            }
            if (material == null)
            {
                material = new Material(Wardrobe.Shader) { hideFlags = HideFlags.HideAndDontSave };
                drawn.sharedMaterial = material;
                shadow.sharedMaterial = material;
            }
            material.SetTexture(SheetsId, o.Sheets);
            material.SetTexture(SurfacesId, o.Surfaces);
            level = -1;
            Wardrobe.Release(old);
            Pose(1f / 30f);
            PickLevel();
            drawn.enabled = !hidden;
            shadow.enabled = !hidden || KeepShadow;
        }

        void OnDestroy()
        {
            Wardrobe.Release(outfit);
            outfit = null;
            if (material != null) { if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
        }

        /// <summary>
        /// Where the body is this frame. `place` is the ground under it, `turn` in degrees. The height is smoothed over steps
        /// and kerbs here, so a body that hops up a step in one frame still looks like it climbs it.
        /// </summary>
        public void Move(Vector3 place, float turn, bool onGround, float rise, bool sitting, Vector3? lookAt = null)
        {
            float dt = Application.isPlaying ? Time.deltaTime : 1f / 30f;
            if (dt <= 0f) return;
            rides = false;
            float off = place.y - height;
            if (!onGround || !standing || Mathf.Abs(off) > 1.2f) height = place.y;
            else height += off * (1f - Mathf.Exp(-16f * dt));
            standing = onGround;
            now = new MoveInput
            {
                Place = new Vec(place.x, height, place.z), Turn = turn * Mathf.Deg2Rad, OnGround = onGround, Rise = rise, Sitting = sitting, Crouching = Crouching, Balancing = Balancing, Ladder = OnLadder,
                LookAt = lookAt is Vector3 l ? new Vec(l.x, l.y, l.z) : Somebody(dt, turn)
            };
            if (outfit == null) return;

            waited += dt;
            bool seen = !Application.isPlaying || drawn.isVisible || shadow.isVisible;
            float away = Away();
            Mover.Fine = away < FeetUntil;
            if ((!seen && waited < 0.2f) || (away > HalfRateFrom && ((Time.frameCount + number) & 1) != 0 && waited < 0.1f))
            {
                // Between two poses the body still goes where it goes.
                transform.position = new Vector3(place.x, height, place.z);
                return;
            }
            Pose(waited);
            PickLevel();
            FootShade();
        }

        static readonly List<Person> everybody = new List<Person>();
        /// <summary>The same where pictures and films are taken: nobody is told there when they come and go.</summary>
        static readonly List<Person> pictured = new List<Person>();

        bool StandsLikeThat(int stance)
        {
            foreach (var other in Application.isPlaying ? everybody : pictured)
            {
                if (other == null || other == this || other.hidden || other.rides || other.Mover == null || other.Mover.Stance != stance) continue;
                float x = other.now.Place.X - now.Place.X, z = other.now.Place.Z - now.Place.Z;
                if (x * x + z * z < 36f) return true;
            }
            return false;
        }

        Person sees;
        float seesFor;
        bool rides;

        void OnEnable() => everybody.Add(this);
        void OnDisable() => everybody.Remove(this);

        /// <summary>People notice who stands near them: every now and then somebody in front gets a look in the face.</summary>
        Vec? Somebody(float dt, float turn)
        {
            seesFor -= dt;
            if (seesFor <= 0f)
            {
                bool rest = sees != null;
                sees = null;
                seesFor = rest ? 1.5f + Random.value * 5f : 0.7f;       // not all the time, and with nobody there try again soon
                float nearest = 4.5f;
                var here = transform.position;
                float way = turn * Mathf.Deg2Rad, x = Mathf.Sin(way), z = Mathf.Cos(way);
                if (!rest)
                    foreach (var other in everybody)
                    {
                        if (other == this || other.hidden || other.rides || other.outfit == null || other.Mover == null) continue;
                        var d = other.transform.position - here;
                        float far = new Vector2(d.x, d.z).magnitude;
                        if (far < 0.4f || far > nearest || Mathf.Abs(d.y) > 1.5f || d.x * x + d.z * z < far * 0.35f) continue;
                        nearest = far;
                        sees = other;
                    }
                if (sees != null) seesFor = 2f + Random.value * 4f;
            }
            if (sees == null || sees.outfit == null || sees.hidden || sees.rides) return null;
            sees.BonePlace(Bone.EyeL, out var eye, out _);
            return new Vec(eye.x, eye.y, eye.z);
        }

        SeatedBody seated;

        /// <summary>Remembers how the body stands now beside something with a seat, to go from there into it (SitIn below).</summary>
        public void Board(Transform on)
        {
            if (outfit == null) return;
            seated ??= new SeatedBody((uint)(number * 7919 + 17));
            var turn = Quaternion.Inverse(on.rotation);
            var q = new Turn(turn.x, turn.y, turn.z, turn.w);
            var world = new Turn[Bone.Count];
            var at = new Vec[Bone.Count];
            for (int i = 0; i < Bone.Count; i++)
            {
                var p = on.InverseTransformPoint(transform.TransformPoint(new Vector3(Mover.At[i].X, Mover.At[i].Y, Mover.At[i].Z)));
                world[i] = q * Mover.World[i];
                at[i] = new Vec(p.x, p.y, p.z);
            }
            seated.StandsHere(Mover.Skeleton, world, at);
        }

        /// <summary>Where it will stand after getting out, in the space of what it sits in.</summary>
        public void WillStand(Vector3 place) => seated?.StandsAt(place.x, place.z);

        /// <summary>Sits in something that moves; call it every frame in place of Move. `inside` goes from 0, beside it, to 1, seated.</summary>
        public void SitIn(Transform on, in Seat seat, float inside = 1f)
        {
            if (outfit == null) return;
            seated ??= new SeatedBody((uint)(number * 7919 + 17));
            rides = true;
            transform.SetPositionAndRotation(on.position, on.rotation);
            if (shade != null && shade.activeSelf) shade.SetActive(false);
            if (Application.isPlaying && inside >= 1f && !drawn.isVisible && !shadow.isVisible) return;
            seated.Make(Mover.Skeleton, seat, inside);
            Show(seated.World, seated.At, seated.Face);
            PickLevel();
        }

        void Pose(float dt)
        {
            waited = 0f;
            Mover.Step(Mathf.Min(dt, 0.25f), now);
            var at = Mover.ShownPlace;
            transform.SetPositionAndRotation(new Vector3(at.X, at.Y, at.Z), Quaternion.identity);
            Show(Mover.World, Mover.At, Mover.Face);
        }

        void Show(Turn[] world, Vec[] at, Face face)
        {
            var rest = Mover.Skeleton.Rest;
            for (int i = 0, k = 0; i < Bone.Count; i++, k += 3)
            {
                var q = world[i];
                var p = at[i];
                var r = rest[i];
                float x2 = q.X + q.X, y2 = q.Y + q.Y, z2 = q.Z + q.Z;
                float xx = q.X * x2, yy = q.Y * y2, zz = q.Z * z2, xy = q.X * y2, xz = q.X * z2, yz = q.Y * z2, wx = q.W * x2, wy = q.W * y2, wz = q.W * z2;
                float a = 1f - yy - zz, b = xy - wz, c = xz + wy, d = xy + wz, e = 1f - xx - zz, f = yz - wx, g = xz - wy, h = yz + wx, j = 1f - xx - yy;
                rows[k] = new Vector4(a, b, c, p.X - a * r.X - b * r.Y - c * r.Z);
                rows[k + 1] = new Vector4(d, e, f, p.Y - d * r.X - e * r.Y - f * r.Z);
                rows[k + 2] = new Vector4(g, h, j, p.Z - g * r.X - h * r.Y - j * r.Z);
            }
            Shift(Bone.MouthL, world[Bone.Head] * face.Mouth(-1f));
            Shift(Bone.MouthR, world[Bone.Head] * face.Mouth(1f));
            Shift(Bone.Brow, world[Bone.Head] * face.Brow);
            // Not on the material: Unity draws neighbours that wear the same shader in one go and hands the list over once for all of
            // them, and then everybody sits or stands as the first one does. Lists on the renderer itself are handed over each time.
            pose ??= new MaterialPropertyBlock();
            pose.SetVectorArray(BonesId, rows);
            drawn.SetPropertyBlock(pose);
            shadow.SetPropertyBlock(pose);
        }

        /// <summary>A part of the face: where the head has it, and a little beside.</summary>
        void Shift(int bone, Vec by)
        {
            int from = Bone.Head * 3, to = bone * 3;
            rows[to] = rows[from]; rows[to].w += by.X;
            rows[to + 1] = rows[from + 1]; rows[to + 1].w += by.Y;
            rows[to + 2] = rows[from + 2]; rows[to + 2].w += by.Z;
        }

        static Camera view;

        float Away()
        {
            if (view == null) view = Camera.main;
            return view == null ? 5f : Vector3.Distance(view.transform.position, transform.position);
        }

        /// <summary>
        /// The lightest mesh whose difference stays under about half a pixel, so nobody sees it change. Going back to a finer one
        /// happens a little nearer than leaving it, so a person at the edge doesn't switch to and fro.
        /// </summary>
        void PickLevel()
        {
            int want = 0;
            if (!Main && view != null)
            {
                float pixel = 2f * Away() * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, view.pixelHeight);
                for (int i = 1; i < outfit.Errors.Length; i++)
                    if (outfit.Errors[i] < pixel * (i <= level ? 0.62f : 0.5f)) want = i;
            }
            if (want == level) return;
            level = want;
            filter.sharedMesh = outfit.Meshes[want];
            shadowFilter.sharedMesh = outfit.Meshes[Mathf.Clamp(want + 1, 2, outfit.Meshes.Count - 1)];
            material.SetFloat(DetailId, want >= 2 ? 0f : want == 1 ? 0.7f : 1f);
        }

        /// <summary>A soft patch where somebody touches the ground: faint beside the sun's shadow, strong where that isn't drawn.</summary>
        void FootShade()
        {
            float away = Away();
            bool on = !hidden && away < 60f;
            if (on && shade == null) shade = Feet.MakeShade(transform);
            if (shade == null) return;
            if (shade.activeSelf != on) shade.SetActive(on);
            if (!on) return;
            float reach = SunShadowReach(), strong = reach <= 0f ? 1f : Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(reach * 0.7f, reach * 0.95f, away));
            strong *= Mathf.InverseLerp(60f, 50f, away);
            var hips = Mover.At[Bone.Hips];
            var spot = new Vector3(Mover.ShownPlace.X + hips.X, Mover.ShownPlace.Y, Mover.ShownPlace.Z + hips.Z);
            if (!Feet.Shared.Under(spot.x, spot.y, spot.z, out float ground, out var up)) { ground = spot.y; up = new Vec(0f, 1f, 0f); }
            // Higher up in a jump the patch grows and spreads thin; here it only shrinks, which looks the same and costs nothing.
            float size = 1.15f * Mathf.Clamp01(1.15f - (spot.y - ground) * 0.7f);
            shade.transform.SetPositionAndRotation(new Vector3(spot.x, ground + 0.015f, spot.z), Quaternion.FromToRotation(Vector3.up, new Vector3(up.X, up.Y, up.Z)));
            shade.transform.localScale = new Vector3(size, Mathf.Max(0.001f, strong), size);
        }

        static int askedAt = -1;
        static float sunReach;

        /// <summary>How far from the camera the sun's shadows are drawn; 0 without any.</summary>
        static float SunShadowReach()
        {
            if (askedAt == Time.frameCount && Application.isPlaying) return sunReach;
            askedAt = Time.frameCount;
            var sun = RenderSettings.sun;
            var pipeline = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            bool any = sun != null && sun.isActiveAndEnabled && sun.shadows != LightShadows.None && pipeline != null && pipeline.supportsMainLightShadows;
            return sunReach = any ? pipeline.shadowDistance : 0f;
        }

        /// <summary>What they wear and how it is bent now, three rows a bone, for what sticks to them (Effects/Mayo.cs).</summary>
        internal Outfit Outfit => outfit;
        internal Vector4[] Rows => rows;

        /// <summary>The place of a bone in the world, for things held in a hand or worn on the head.</summary>
        public void BonePlace(int bone, out Vector3 place, out Quaternion turned)
        {
            var p = Mover.ShownPlace + Mover.At[bone];
            var q = Mover.World[bone];
            place = new Vector3(p.X, p.Y, p.Z);
            turned = new Quaternion(q.X, q.Y, q.Z, q.W);
        }
    }
}
