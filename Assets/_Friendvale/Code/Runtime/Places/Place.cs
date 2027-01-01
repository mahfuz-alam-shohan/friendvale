using System.Collections;
using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.Places
{
    /// <summary>
    /// One place for cars. The house stands in the town; what is inside, and what moves, belongs to this class. It comes when somebody is
    /// near enough to look in and goes again when they leave, so a player in the country pays nothing for it.
    /// </summary>
    public abstract class Place
    {
        /// <summary>Metres from the house at which the inside comes and goes; what stands outside is seen from further.</summary>
        const float ComesInside = 46f, GoesInside = 62f, ComesOutside = 120f, GoesOutside = 145f;

        public readonly PlotData Plot;
        /// <summary>The house's own space: its floor, its front towards -z.</summary>
        public Transform Home { get; private set; }
        /// <summary>The space of what stands outside.</summary>
        public Transform Yard { get; private set; }
        public bool Inside => inside != null && inside.Ready && shown;

        protected PlaceFile inside, outside;
        protected Places places;
        protected Material room, sunny;
        bool shown, outShown;
        /// <summary>The light on the ground where a car stops.</summary>
        protected Berth.Glow glow;
        PlaceShell shell;

        protected Place(PlotData plot) { Plot = plot; }

        protected abstract ServicePlaces.Spot House { get; }
        protected virtual ServicePlaces.Spot Outside => House;
        protected abstract string InsideFile { get; }
        /// <summary>Half the house along and across, and how high its floor lies over Home.</summary>
        protected abstract Vector3 Room { get; }
        protected virtual string OutsideFile => null;
        /// <summary>The inside is there: put its machines up.</summary>
        protected virtual void Furnish() { }
        protected virtual void Unfurnish() { }
        protected virtual void SetOut() { }
        protected virtual void TakeIn() { }
        /// <summary>Every frame while anything of it is there.</summary>
        protected virtual void Step(float dt) { }
        /// <summary>What can be done here now, if anything. Higher comes first.</summary>
        public virtual int Offer(out string icon, out string words, out float share) { icon = words = null; share = -1f; return 0; }
        public virtual void Do() { }
        /// <summary>A few words on what to do next, for somebody who is here but not where something can be done.</summary>
        public virtual bool Tell(out string icon, out string words) { icon = words = null; return false; }

        /// <summary>Whether the player is on this plot or slowly passing it: `half` to either side of `of`, from the street, `back` metres before it, to a little behind.</summary>
        protected bool Here(Transform of, float half, float back, out CarBody mine)
        {
            mine = Mine;
            if (Ride.Current == null || Ride.Current.Moving || Ride.Current.In != null && mine == null) return false;
            var p = of.InverseTransformPoint(mine != null ? mine.transform.position : places.transform.position);
            if (Mathf.Abs(p.x) > half || p.z > 7f || Mathf.Abs(p.y) > 3f) return false;
            return mine == null ? p.z > -back : p.z > -back - 7f && Mathf.Abs(mine.Speed) < 9f;
        }

        internal void Begin(Places p)
        {
            places = p;
            Home = At(House, "Inside");
            Yard = At(Outside, "Outside");
        }

        Transform At(in ServicePlaces.Spot s, string name)
        {
            ServicePlaces.At(Plot, s, out float x, out float z, out float turn);
            var t = new GameObject(Plot.building + " " + name).transform;
            t.SetParent(places.Ground, false);
            t.SetPositionAndRotation(new Vector3(x, MapLayout.HeightAt(Plot.x, Plot.z) + ServicePlaces.Floor, z), Quaternion.Euler(0f, turn, 0f));
            return t;
        }

        internal void Look(Vector3 eye, float dt)
        {
            float far = Vector3.Distance(eye, Home.position);
            if (shell == null) shell = PlaceShell.Of(Plot.id);
            if (OutsideFile != null)
            {
                if (outside == null && far < ComesOutside && shell != null) { Skins(); outside = new PlaceFile(); places.StartCoroutine(outside.Load(OutsideFile)); }
                else if (outside != null && far > GoesOutside && !Used) { if (outShown) TakeIn(); outShown = false; Empty(Yard); outside.Away(); outside = null; }
                if (outside != null && outside.Ready && !outShown) { outShown = true; SetOut(); }
            }
            if (inside == null && far < ComesInside && shell != null) { Skins(); inside = new PlaceFile(); places.StartCoroutine(inside.Load(InsideFile)); }
            else if (inside != null && inside.Ready && far > GoesInside && !Used) Shut();
            if (inside != null && inside.Ready && !shown) Open();
            if (shell != null && shell.shut != null && shell.shut.enabled == shown) shell.shut.enabled = !shown;
            if (shown || outShown) Step(dt);
        }

        /// <summary>Is this point under the roof? And if so, how high is the floor there.</summary>
        public bool Covers(Vector3 at, out float floor)
        {
            var p = Home.InverseTransformPoint(at);
            floor = Home.position.y + Room.y;
            return Mathf.Abs(p.x) < Room.x && Mathf.Abs(p.z) < Room.z && p.y > -0.5f && p.y < 3f;
        }

        /// <summary>The middle of what its lamps light at night, and how far they reach.</summary>
        public virtual Vector4 Lamps { get { var p = Home.TransformPoint(0f, 1.2f, -1f); return new Vector4(p.x, p.y, p.z, Room.x + 2.5f); } }

        /// <summary>Something goes on here that must not be cleared away.</summary>
        protected virtual bool Used => false;

        /// <summary>All of it at once, for pictures in the editor.</summary>
        internal void Now(PlaceShell s)
        {
            shell = s;
            Skins();
            inside = PlaceFile.Now(InsideFile);
            if (OutsideFile != null) { outside = PlaceFile.Now(OutsideFile); outShown = true; SetOut(); }
            Open();
            shell.shut.enabled = false;
        }

        void Skins()
        {
            if (room != null) return;
            var town = shell.shut.sharedMaterial;
            room = places.Skin(town, false);
            sunny = places.Skin(town, true);
        }

        void Open()
        {
            shown = true;
            Piece(inside, "room", Home, room, false);
            foreach (var s in inside.Solids)
            {
                var go = new GameObject("Solid") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(Home, false);
                go.transform.localPosition = s.at;
                go.transform.localRotation = Quaternion.Euler(0f, s.turn, 0f);
                go.AddComponent<BoxCollider>().size = s.size;
            }
            Furnish();
        }

        void Shut()
        {
            Unfurnish();
            shown = false;
            Empty(Home);
            inside.Away();
            inside = null;
        }

        protected void Dim() { glow?.Away(); glow = null; }

        protected static void Gone(GameObject o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        static void Empty(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Gone(t.GetChild(i).gameObject);
        }

        internal void Close()
        {
            if (shell != null && shell.shut != null) shell.shut.enabled = true;
            Dim();
            inside?.Away(); outside?.Away();
            inside = outside = null; shown = outShown = false;
        }

        /// <summary>One piece of a file as a thing in the world.</summary>
        protected static Transform Piece(PlaceFile file, string name, Transform on, Material skin, bool shadow)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = file.Pieces[name];
            Quiet(go.AddComponent<MeshRenderer>(), skin).shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go.transform;
        }

        internal static MeshRenderer Quiet(MeshRenderer r, Material skin)
        {
            r.sharedMaterial = skin;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        protected static void Box(Transform on, Vector3 at, Vector3 size)
        {
            var c = on.gameObject.AddComponent<BoxCollider>();
            c.center = at; c.size = size;
        }

        /// <summary>The car somebody sits in here, or stands beside.</summary>
        protected static CarBody Mine => Ride.Current == null || Ride.Current.Moving ? null : Ride.Current.Own;
        protected static bool OnFoot => Ride.Current != null && Ride.Current.In == null && !Ride.Current.Moving;
        protected static bool Stands(CarBody c) => c != null && Mathf.Abs(c.Speed) < 0.8f;
        /// <summary>Slow enough to be taken by the place itself: it stops the car softly.</summary>
        protected static bool Slow(CarBody c) => c != null && !c.Held && Mathf.Abs(c.Speed) < 2.2f;
        protected static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
