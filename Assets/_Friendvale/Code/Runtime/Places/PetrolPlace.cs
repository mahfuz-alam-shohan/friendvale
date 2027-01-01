using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>The petrol station: two pumps with a hose on each side, a charger, cans for those who ran dry somewhere, and a small shop to walk into.</summary>
    public sealed class PetrolPlace : Place
    {
        sealed class Pump { public Transform at, hose; }

        readonly Pump[] pumps = new Pump[ServicePlaces.Pumps.Length];
        /// <summary>A bay on both sides of each pump, and the one before the charger.</summary>
        readonly Berth[] bays = new Berth[ServicePlaces.Pumps.Length * 2 + 1];
        int bay;                // the one that is meant
        Transform charger, cans;
        CarBody car;            // the one being filled
        Vector3 outlet, flap;
        Rope rope;
        Transform nozzle;
        Transform used;         // the hose that hangs on the pump otherwise
        bool carrying;
        float pouring = -1f;

        public PetrolPlace(PlotData plot) : base(plot) { }

        protected override ServicePlaces.Spot House => ServicePlaces.Shop;
        protected override ServicePlaces.Spot Outside => ServicePlaces.Canopy;
        protected override string InsideFile => "petrol";
        public override Vector4 Lamps { get { var p = (Home.position + Yard.position) * 0.5f; return new Vector4(p.x, p.y + 1.2f, p.z, 14f); } }
        protected override Vector3 Room => new Vector3(5.6f, 0.10f, 3.6f);
        protected override string OutsideFile => "petrol_out";
        protected override bool Used => car != null || carrying || bays[bay] != null && bays[bay].Rolling;

        protected override void SetOut()
        {
            var size = new Vector2(ServicePlaces.BayWide * 0.5f, ServicePlaces.BayLong * 0.5f);
            for (int i = 0; i < bays.Length - 1; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                // Sideways: from close to the pump to as far out as the lane goes.
                bays[i] = new Berth(Yard, new Vector3(ServicePlaces.Pumps[i / 2], 0f, s * ServicePlaces.Lane), true, size) { From = -5f, To = 5f, Aside = 2.3f, Left = s > 0f ? -1.1f : -99f, Right = s < 0f ? 1.1f : 99f };
            }
            bays[bays.Length - 1] = new Berth(Yard, new Vector3(ServicePlaces.ChargeBay.Along - ServicePlaces.Canopy.Along, 0f, ServicePlaces.ChargeBay.Back - ServicePlaces.Canopy.Back), false, size)
                { From = -5f, To = 1.6f, Aside = 2.2f, Right = 0.6f, Room = -1f };
            glow = new Berth.Glow(Yard, size);
            for (int i = 0; i < pumps.Length; i++)
            {
                var p = pumps[i] = new Pump { at = Piece(outside, "pump", Yard, sunny, true) };
                p.at.localPosition = new Vector3(ServicePlaces.Pumps[i], 0f, 0f);
                p.hose = Piece(outside, "pump_hose", p.at, sunny, false);
                Box(p.at, new Vector3(0f, 0.95f, 0f), new Vector3(0.8f, 1.9f, 0.55f));
                Box(p.at, new Vector3(0f, 0.06f, 0f), new Vector3(1.4f, 0.16f, 0.9f));
            }
            charger = Piece(outside, "charger", Yard, sunny, true);
            Stand(charger, ServicePlaces.Charger);
            Box(charger, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.45f));
            for (int i = 0; i < 3; i++)
            {
                var c = Piece(outside, "can", Yard, sunny, true);
                Stand(c, new ServicePlaces.Spot(ServicePlaces.Cans.Along + (i - 1) * 0.30f, ServicePlaces.Cans.Back, i * 9f - 8f));
                c.localPosition += Vector3.up * 0.39f;
                if (i == 1) cans = c;
            }
        }

        void Stand(Transform t, in ServicePlaces.Spot s)
        {
            ServicePlaces.At(Plot, s, out float x, out float z, out float turn);
            t.SetPositionAndRotation(new Vector3(x, Yard.position.y, z), Quaternion.Euler(0f, turn, 0f));
        }

        protected override void TakeIn() { HangUp(); bays[bay]?.Stop(); Dim(); charger = cans = null; }

        /// <summary>The bay for this car: the nearest free one. It stays with the one it has until another is clearly nearer.</summary>
        void Choose(CarBody c)
        {
            int last = bays.Length - 1;
            if (c.Car.Kind.electric) { bay = last; return; }
            int best = -1; float least = float.MaxValue;
            for (int i = 0; i < last; i++)
            {
                if (bays[i].Taken(c)) continue;
                float far = bays[i].Far(c) - (i == bay ? 0.8f : 0f);
                if (far < least) { least = far; best = i; }
            }
            if (best >= 0) bay = best; else if (bay == last) bay = 0;
        }

        /// <summary>This car can be served from where it is.</summary>
        bool Served(CarBody c) => bays[bay] != null && (bay == bays.Length - 1) == c.Car.Kind.electric && bays[bay].Takes(c) && bays[bay].Clear(c);

        public override int Offer(out string icon, out string words, out float share)
        {
            icon = words = null; share = -1f;
            if (car != null) { bool e = car.Car.Kind.electric; icon = "stop"; words = e ? "Unplug" : "That's enough"; share = car.Car.Look.fuel; return 5; }
            var mine = Mine;
            if (bays[bay] != null && bays[bay].Rolling) { icon = mine != null && mine.Car.Kind.electric ? "bolt" : "pump"; words = "Rolling in"; share = bays[bay].Share; return 5; }
            if (mine != null)
            {
                if (outside == null || !outside.Ready || !Slow(mine) || !Served(mine) || mine.Car.Look.fuel > Full || mine.Damage.Burning >= 0f) return 0;
                if (mine.Car.Kind.electric) { icon = "bolt"; words = "Charge it"; return 5; }
                icon = "pump"; words = "Fill it up"; return 5;
            }
            if (!OnFoot) return 0;
            if (pouring >= 0f) { icon = "can"; words = "Pouring"; share = pouring; return 6; }
            if (carrying)
            {
                if (Thirsty() == null) return 0;
                icon = "can"; words = "Pour it in"; return 6;
            }
            if (cans == null || Flat(places.transform.position, cans.position) > 1.7f) return 0;
            icon = "can"; words = "Take a can"; return 4;
        }

        const float Full = 0.985f;

        public override bool Tell(out string icon, out string words)
        {
            icon = "pump"; words = null;
            if (outside == null || !outside.Ready || carrying || !Here(Yard, 21f, ServicePlaces.Canopy.Back, out var c)) return false;
            if (c == null) { words = "Come by car to fill it up"; return true; }
            if (c.Damage.Burning >= 0f) return false;
            bool current = c.Car.Kind.electric;
            if (current) icon = "bolt";
            if (c.Car.Look.fuel > Full) words = current ? "The battery is full" : "The tank is full";
            else if (Served(c)) words = "Stop here";
            else words = current ? "Park in the bay by the charger" : "Park in the bay beside a pump";
            return true;
        }

        /// <summary>A car within reach that a can of petrol would help.</summary>
        CarBody Thirsty()
        {
            if (CarPark.Current == null) return null;
            foreach (var c in CarPark.Current.Cars)
                if (c != null && !c.Car.Kind.electric && c.Car.Look.fuel < 0.8f && Vector3.Distance(c.transform.position, places.transform.position) < 3.2f) return c;
            return null;
        }

        public override void Do()
        {
            if (car != null) { HangUp(); return; }
            if (bays[bay] != null && bays[bay].Rolling) return;
            if (Mine != null) { bays[bay].Begin(Mine); return; }
            if (pouring >= 0f) return;
            if (carrying) { pouring = 0f; return; }
            carrying = true;
            places.Carry(Piece(outside, "can", null, sunny, true));
        }

        void Begin(CarBody c)
        {
            car = c;
            var model = c.Car.Model;
            Vector3 flat = c.transform.InverseTransformPoint(charger.position);
            if (c.Car.Kind.electric)
            {
                outlet = charger.TransformPoint(new Vector3(0.1f, 1.15f, -0.24f));
                nozzle = Piece(outside, "plug", null, sunny, false);
                used = null;
            }
            else
            {
                var pump = pumps[bay / 2];
                float s = Mathf.Sign(Yard.InverseTransformPoint(c.transform.position).z);
                outlet = pump.at.TransformPoint(new Vector3(0.28f, 1.35f, s * 0.24f));
                flat = c.transform.InverseTransformPoint(pump.at.position);
                nozzle = Piece(outside, "nozzle", null, sunny, false);
                used = s < 0f ? pump.hose : null;
                if (used != null) used.gameObject.SetActive(false);
            }
            // The flap is behind the rear wheel arch, on the side that looks at the pump.
            float side = flat.x < 0f ? -1f : 1f;
            flap = new Vector3(side * (model.Axles.x + 0.09f), 0.80f, model.Axles.w + 0.34f);
            nozzle.SetPositionAndRotation(c.transform.TransformPoint(flap + new Vector3(side * 0.10f, 0.03f, 0f)), c.transform.rotation * Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f));
            rope = Rope.Make(sunny, 0.017f, new Color32(26, 26, 28, 255));
            c.Car.Main = true;
        }

        /// <summary>For pictures: the car at a pump, being filled.</summary>
        internal void Still(CarBody c)
        {
            bay = 0;
            c.Stand(Yard.TransformPoint(new Vector3(ServicePlaces.Pumps[0], 0f, -ServicePlaces.Lane)), Yard.eulerAngles.y - 90f);
            Begin(c);
            Hose();
        }

        internal void HangUp()
        {
            if (used != null) used.gameObject.SetActive(true);
            if (nozzle != null) Gone(nozzle.gameObject);
            if (rope != null) Gone(rope.gameObject);
            nozzle = null; rope = null; used = null;
            if (car != null) CarPark.Current?.Keep();
            car = null;
        }

        protected override void Step(float dt)
        {
            if (carrying && !OnFoot && pouring < 0f && Mine != null) { carrying = false; places.Carry(null); }       // it goes into the boot, and back to the station
            if (pouring >= 0f)
            {
                var c = Thirsty();
                if (c == null) pouring = -1f;
                else
                {
                    pouring += dt / 3f;
                    Fill(c, dt / 3f * 0.25f);
                    if (pouring >= 1f) { pouring = -1f; carrying = false; places.Carry(null); CarPark.Current?.Keep(); }
                }
            }
            Ground(dt);
            if (car == null) return;
            var look = car.Car.Look;
            // Driving off, or full: the hose goes back.
            if (Mine != car || !Stands(car) || car.Gas > 0.3f || look.fuel >= 1f) { HangUp(); return; }
            Fill(car, dt * (car.Car.Kind.electric ? 0.07f : 0.11f));
            Noises.Make(Noise.Motor, outlet, car.Car.Kind.electric ? 0.3f : 0.8f);
            Hose();
        }

        /// <summary>The bay that is meant shines; a car that was taken rolls into it, and the hose goes in.</summary>
        void Ground(float dt)
        {
            if (glow == null) return;
            var mine = Mine;
            var b = bays[bay];
            if (b.Rolling)
            {
                if (mine == null) b.Stop();
                else if (b.Roll(dt))
                {
                    mine.Held = false;
                    Noises.Say("knock_soft", mine.transform.TransformPoint(0f, 0.8f, 0f), 0.5f);
                    Begin(mine);
                }
                glow.Show(b, 1f, true, -1f, dt);
                return;
            }
            if (car != null) { glow.Show(b, 1f, true, car.Car.Look.fuel, dt); return; }
            bool comes = !carrying && Here(Yard, 24f, ServicePlaces.Canopy.Back, out var c) && c != null && c.Car.Look.fuel <= Full && c.Damage.Burning < 0f;
            if (comes) Choose(mine);
            b = bays[bay];
            glow.Show(comes ? b : null, comes ? b.Heading(mine) : 1f, comes && Served(mine), -1f, dt);
        }

        void Hose()
        {
            var end = car.transform.TransformPoint(flap);
            var away = (car.transform.TransformPoint(flap + new Vector3(Mathf.Sign(flap.x), 0f, 0f)) - end).normalized;
            rope.Hang(outlet, away * -0.6f + Vector3.down * 0.3f, end + away * 0.24f, away, 0.35f, Yard.position.y);
        }

        static void Fill(CarBody c, float much)
        {
            var look = c.Car.Look;
            look.fuel = Mathf.Min(1f, look.fuel + much);
            c.Car.Wear(look);
            c.Damage.Dry = false;
            c.Used = true;
        }
    }
}
