using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>
    /// The garage: drive (or be towed) onto the lift, and its screen opens. New paint, finish and wheels are there at once; repairs take a few
    /// seconds each. The camera stands in the hall and goes round the car with a finger.
    /// </summary>
    public sealed class GaragePlace : Place, IWorkshop
    {
        const float High = 0.45f, Lens = 58f;
        static readonly Vector3 Lift = new Vector3(ServicePlaces.LiftX, 0f, ServicePlaces.LiftZ);
        /// <summary>The cars whose wheels lie on the shelf, in the order of the picture (Screens/rims).</summary>
        static readonly string[] Shelf = { "sedan", "sport", "coupe", "hatch", "electric", "suv" };

        Transform arms;
        CarBody car;            // the one being worked on
        float height, wants, round = 29f, spark;
        bool open, taken;       // taken: it stands on the lift and the screen is about to open
        Berth lift;

        public GaragePlace(PlotData plot) : base(plot) { }

        protected override ServicePlaces.Spot House => ServicePlaces.GarageHouse;
        protected override string InsideFile => "garage";
        protected override Vector3 Room => new Vector3(8.6f, 0.02f, 5.6f);
        protected override bool Used => open || taken || lift != null && lift.Rolling;

        protected override void Furnish()
        {
            arms = Piece(inside, "lift_arms", Home, room, false);
            arms.localPosition = Lift + Vector3.up * (0.02f + height);
            // From the yard, in line with the door and nose first; on the lift either way round.
            var size = new Vector2(ServicePlaces.BayWide * 0.5f, ServicePlaces.BayLong * 0.5f);
            lift = new Berth(Home, Lift + Vector3.up * 0.02f, false, size) { From = -9.5f, To = 2.6f, Door = 5f, Aside = 1.7f, Wider = 0.9f, Turned = 0.7f, NoseFirst = true, Straight = 2.5f, Room = -1f };
            glow = new Berth.Glow(Home, size);
        }

        protected override void Unfurnish() { lift?.Stop(); lift = null; Dim(); arms = null; }

        /// <summary>On the lift, or in line before its door: from there the car rolls onto it by itself.</summary>
        bool Served(CarBody c) => lift != null && lift.Takes(c) && lift.Clear(c);

        /// <summary>Whether this car stands on the lift.</summary>
        public bool Has(CarBody c)
        {
            if (c == null) return false;
            var p = Home.InverseTransformPoint(c.transform.position) - Lift;
            return Mathf.Abs(p.x) < 1.7f && Mathf.Abs(p.z) < 2.6f && Mathf.Abs(p.y) < 0.8f && Mathf.Abs(Home.InverseTransformDirection(c.transform.forward).z) > 0.78f;      // the lift itself puts it straight
        }

        CarBody OnLift()
        {
            var mine = Mine;
            if (mine != null) return Slow(mine) && Served(mine) ? mine : null;
            if (!OnFoot || CarPark.Current == null || Vector3.Distance(places.transform.position, Home.TransformPoint(Lift)) > 5f) return null;
            foreach (var c in CarPark.Current.Cars) if (c != null && Has(c)) return c;
            return null;
        }

        public override int Offer(out string icon, out string words, out float share)
        {
            icon = "wrench"; words = "Open the workshop"; share = -1f;
            if (lift != null && lift.Rolling) { words = "Rolling in"; share = lift.Share; return 5; }
            if (taken) return 0;
            return Inside && OnLift() != null ? 5 : 0;
        }

        public override bool Tell(out string icon, out string words)
        {
            icon = "wrench"; words = null;
            if (!Inside || !Here(Home, 13f, ServicePlaces.GarageHouse.Back, out var c)) return false;
            words = c == null ? "Come by car for paint, wheels and repairs" : Served(c) ? "Stop here" : "Drive onto the lift";
            return true;
        }

        public override void Do()
        {
            if (taken || lift != null && lift.Rolling) return;
            car = OnLift();
            if (car != null && car == Mine) { lift.Begin(car); return; }
            if (car != null && Screens.Current != null) Screens.Current.Show.EnterGarage();
        }

        /// <summary>Stands a car on the lift, its nose the way it came in.</summary>
        public void PutOnLift(CarBody c)
        {
            bool outward = Home.InverseTransformDirection(c.transform.forward).z < 0f;
            c.Stand(Home.TransformPoint(Lift + Vector3.up * 0.03f), Home.eulerAngles.y + (outward ? 180f : 0f));
        }

        /// <summary>The screen opens: the car goes up. Called while the picture is covered.</summary>
        public void Enter()
        {
            if (car == null) return;
            open = true; taken = false;
            car.Held = true;
            PutOnLift(car);
            height = 0f; wants = High; round = 29f; work = 1f;
            car.Car.Main = true;
        }

        /// <summary>For pictures: the car up on the lift.</summary>
        internal void Still(CarBody c, float turn)
        {
            car = c;
            PutOnLift(c);
            height = High; round = turn;
            Rise();
        }

        public void Leave()
        {
            if (!open) return;
            open = false;
            wants = height = 0f;
            Rise();
            PutOnLift(car);
            car.Held = false;
            car.Car.Drop = Vector4.zero;
            if (Mine != car) car.Car.Main = false;
            car.Used = true;
            CarPark.Current?.Keep();
            car = null;
        }

        void Rise()
        {
            if (arms != null) arms.localPosition = Lift + Vector3.up * (0.02f + height);
            if (car == null) return;
            var p = car.transform.position;
            car.transform.position = new Vector3(p.x, Home.position.y + 0.03f + height, p.z);
            car.Rigid.position = car.transform.position;
            car.Car.Drop = Vector4.one * (0.07f * Mathf.Clamp01(height / 0.12f));       // the wheels hang
        }

        protected override void Step(float dt)
        {
            Ground(dt);
            if (!open) return;
            if (height != wants) Noises.Make(Noise.Motor, Home.position, 0.9f);
            if (height != wants) { height = Mathf.MoveTowards(height, wants, dt * 0.30f); Rise(); }
            Repairing(dt);
        }

        /// <summary>The place before the lift shines; a car that was taken rolls onto it, and the workshop opens.</summary>
        void Ground(float dt)
        {
            if (glow == null || open) { glow?.Show(null, 1f, false, -1f, dt); return; }
            var mine = Mine;
            if (lift.Rolling)
            {
                if (mine == null || mine != car) { lift.Stop(); car = null; }
                else if (lift.Roll(dt)) { taken = true; Noises.Say("knock_wrench", Home.TransformPoint(Lift), 0.5f); }
            }
            if (taken && !lift.Rolling)
            {
                // The map may be open just now; the workshop waits for it.
                var screens = Screens.Current;
                if (car == null || mine != car || screens == null) { taken = false; if (car != null) car.Held = false; }
                else if (screens.Show.Free) screens.Show.EnterGarage();
            }
            bool busy = lift.Rolling || taken, here = Here(Home, 15f, ServicePlaces.GarageHouse.Back, out var c) && c != null;
            glow.Show(busy || here ? lift : null, !busy && here ? lift.Heading(c) : 1f, busy || here && Served(c), -1f, dt);
        }

        /// <summary>The camera for this screen; turned: how far a thumb moved it, in the screen's own units.</summary>
        public void Camera(Camera cam, float turned, float wide, float tall)
        {
            round = Mathf.Clamp(round - turned * 0.16f, 8f, 152f);
            var middle = Lift + new Vector3(0f, 1.15f, 0.1f);
            // As far away as the hall allows in that direction.
            float a = round * Mathf.Deg2Rad;
            var way = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
            float far = 5.5f;
            if (way.x > 0.01f) far = Mathf.Min(far, (7.9f - middle.x) / way.x);
            far = Mathf.Min(far, way.z > 0.01f ? (4.1f - middle.z) / way.z : way.z < -0.01f ? (-5.2f - middle.z) / way.z : far);
            var eye = middle + way * far + Vector3.up * 0.62f;
            // The car stands in the middle of what the sheet leaves free.
            float from = Show.GarageTop - tall * 0.5f * Pen.Slope, aside = (from + wide) * 0.5f - wide * 0.5f, lens = tall * 0.5f / Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad);
            var to = middle - eye;
            float heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - Mathf.Atan2(aside, lens) * Mathf.Rad2Deg, down = Mathf.Atan2(eye.y - middle.y - height * 0.5f, far) * Mathf.Rad2Deg;
            cam.transform.SetPositionAndRotation(Home.TransformPoint(eye), Home.rotation * Quaternion.Euler(down, heading, 0f));
            cam.fieldOfView = Lens;
        }

        // ---------------------------------------------------------------- what the screen asks

        CarLook Look { get => car.Car.Look; set => car.Car.Wear(value); }

        public string Name => car != null ? car.Car.Kind.name : "";
        public int Colours => CarKinds.Paints.Length;
        public Color32 Colour(int i) => CarKinds.Paint(i);

        public int ColourNow
        {
            get
            {
                if (car == null) return -1;
                Color32 c = Look.Colour;
                for (int i = 0; i < Colours; i++) { var p = Colour(i); if (p.r == c.r && p.g == c.g && p.b == c.b) return i; }
                return -1;
            }
            set { if (car == null) return; var l = Look; l.colour = CarKinds.Paints[value]; Fresh(ref l); Look = l; }
        }

        public int FinishNow
        {
            get => car == null ? 0 : Mathf.Max(0, System.Array.FindIndex(CarKinds.Finishes, f => f.id == Look.finish));
            set { if (car == null) return; var l = Look; l.finish = CarKinds.Finishes[value].id; Fresh(ref l); Look = l; }
        }

        /// <summary>Nobody paints over dust.</summary>
        static void Fresh(ref CarLook l) => l.dust = l.dustTop = l.wet = l.wetTop = 0f;

        public int Rims => Shelf.Length;
        public int RimNow
        {
            get => car == null ? 0 : System.Array.IndexOf(Shelf, string.IsNullOrEmpty(Look.rims) ? car.Car.Kind.id : Look.rims);
            set { if (car != null) car.Damage.Wheels(Shelf[value]); }
        }

        public float Hurt(int part) => car == null ? 0f : car.Damage.Hurt.Part(part);

        float work = 1f;
        int doing, todo, bolts;

        public float Work => work;

        public void Repair()
        {
            if (car == null || work < 1f) return;
            todo = 0;
            for (int i = 0; i < 5; i++) if (Hurt(i) > 0.001f) todo |= 1 << i;
            if (todo == 0) return;
            doing = -1;
            work = 0f;
        }

        void Repairing(float dt)
        {
            if (work >= 1f || car == null) return;
            const float each = 1.3f;
            int many = 0;
            for (int i = 0; i < 5; i++) many += todo >> i & 1;
            work = Mathf.Min(1f, work + dt / (many * each));
            int now = Mathf.Min(many - 1, (int)(work * many));
            spark -= dt;
            if (spark <= 0f)
            {
                spark = 0.12f;
                if ((bolts = (bolts + 1) % 11) == 0) Noises.Say("knock_wrench", Home.position, 0.55f);
                var side = car.transform.TransformPoint(new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 0.8f), Random.Range(1.4f, 2.2f)));
                Puffs.Burst(Puff.Spark, side, Vector3.up * 0.8f, 0.03f, 2.2f, 5);
            }
            while (doing < now || work >= 1f && doing < many - 1)
            {
                doing++;
                int n = -1;
                for (int i = 0; i < 5; i++) if ((todo >> i & 1) != 0 && ++n == doing) { car.Damage.Mend(i); break; }
            }
        }
    }
}
