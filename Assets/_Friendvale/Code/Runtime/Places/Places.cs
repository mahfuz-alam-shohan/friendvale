using System.Collections;
using System.Collections.Generic;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>
    /// Garage, car wash and petrol station of the map, wherever their plots are, and what can be done there. Also what follows the player
    /// about: the petrol can in their hand and the call for a tow. PlayerController adds it.
    /// </summary>
    [DefaultExecutionOrder(70)]     // after the car has moved
    public sealed class Places : MonoBehaviour
    {
        public static Places Current { get; private set; }
        public readonly List<Place> All = new List<Place>();
        public GaragePlace Garage { get; private set; }
        public WashPlace Wash { get; private set; }
        public PetrolPlace Petrol { get; private set; }
        /// <summary>How dark the picture is while a car is towed.</summary>
        public float Dark { get; private set; }
        public bool Towing { get; private set; }

        PlayerController player;
        MapData known;
        Transform ground;           // holds them: the player itself walks about
        Material room, sunny;
        Place offers;

        void Awake() { Current = this; player = GetComponent<PlayerController>(); }

        void OnDestroy()
        {
            Shader.SetGlobalVector(LampLight, Vector4.zero);
            foreach (var p in All) p.Close();
            if (ground != null) Destroy(ground.gameObject);
            if (room != null) Destroy(room);
            if (sunny != null) Destroy(sunny);
            if (Current == this) { Current = null; Deed.Nothing(); Deed.Fuel = -1f; }
        }

        internal Transform Ground => ground;

        internal Material Skin(Material town, bool sun)
        {
            ref var m = ref sun ? ref sunny : ref room;
            if (m != null) return m;
            m = new Material(Resources.Load<Shader>("Places/Room")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_Albedo", town.GetTexture("_Albedo"));
            m.SetTexture("_Surface", town.GetTexture("_Surface"));
            if (sun) m.EnableKeyword("_SUN");
            return m;
        }

        void Find()
        {
            known = MapLayout.Current;
            ground = new GameObject("Places for cars").transform;
            foreach (var d in ServicePlaces.All(known))
            {
                Place p = d.building == ServicePlaces.Garage ? Garage = new GaragePlace(d) : d.building == ServicePlaces.CarWash ? Wash = new WashPlace(d) : (Place)(Petrol = new PetrolPlace(d));
                All.Add(p);
                p.Begin(this);
            }
        }

        void Update()
        {
            if (known == null) { if (MapLayout.Current == null) return; Find(); }
            float dt = Time.deltaTime;
            var eye = SceneStage.Active && Camera.main != null ? Camera.main.transform.position : transform.position;
            int best = 0;
            string icon = null, words = null;
            float share = -1f;
            offers = null;
            string say = null, sayIcon = null;
            bool tow = false;
            bool may = !SceneStage.Active && !Towing && !player.Led && (Ride.Current == null || !Ride.Current.Led);
            foreach (var p in All)
            {
                p.Look(eye, dt);
                if (!may) continue;
                int n = p.Offer(out var i, out var w, out float s);
                if (n > best) { best = n; icon = i; words = w; share = s; offers = p; }
                if (say == null && p.Tell(out var hi, out var hw)) { say = hw; sayIcon = hi; }
            }
            var car = Ride.Current != null ? Ride.Current.Own : null;        // a passenger has nothing to do with fuel and tows
            if (may && best == 0)
            {
                var stuck = car != null ? car : Ride.Current != null ? Ride.Current.Beside : null;
                if (stuck != null && !stuck.Followed && stuck.Damage.Stuck && Mathf.Abs(stuck.Speed) < 0.4f && stuck.Damage.Burning < 0f && !(Ride.Current?.Moving ?? false) && Garage != null && !Garage.Has(stuck)) { icon = "tow"; words = "Call a tow"; tow = true; towed = stuck; }
            }
            if (icon != null) Deed.Offer(icon, words, share); else if (say != null) Deed.Tell(sayIcon, say); else Deed.Nothing();
            Deed.Fuel = car != null ? car.Car.Look.fuel : -1f;
            Deed.Electric = car != null && car.Car.Kind.electric;
            if (icon != null && Deed.Take()) { if (tow) StartCoroutine(Tow(towed)); else offers.Do(); }
        }

        /// <summary>All places as they look when somebody is there, for pictures in the editor. End takes them away.</summary>
        internal static Places Still()
        {
            var p = new GameObject("Places for a picture").AddComponent<Places>();
            p.Find();
            foreach (var shell in FindObjectsByType<PlaceShell>(FindObjectsSortMode.None))
                foreach (var place in p.All) if (place.Plot.id == shell.plot) place.Now(shell);
            return p;
        }

        internal void End()
        {
            Shader.SetGlobalVector(LampLight, Vector4.zero);
            foreach (var p in All) p.Close();
            DestroyImmediate(ground.gameObject);
            DestroyImmediate(gameObject);
        }

        CarBody towed;

        /// <summary>The picture goes dark; when it comes back the car stands on the garage's lift and the player beside it.</summary>
        public IEnumerator Tow(CarBody car)
        {
            if (Towing || Garage == null) yield break;
            Towing = true;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f) { Dark = Mathf.SmoothStep(0f, 1f, t); yield return null; }
            Dark = 1f;
            if (Ride.Current != null && Ride.Current.In != null) Ride.Current.GetOut(true);
            yield return null;
            car.Held = true;                        // it goes nowhere while the town is fetched
            var world = FindFirstObjectByType<WorldStart>();
            var beside = Garage.Home.TransformPoint(new Vector3(1.6f, 0f, -3.2f));
            Garage.PutOnLift(car);
            if (world != null)
            {
                world.Go(beside.x, beside.z, 0.25f);
                yield return null;
                for (float t = 0f; !world.Ready && t < 15f; t += Time.unscaledDeltaTime) yield return null;
                player.Face(Garage.Home.eulerAngles.y - 60f);
            }
            for (float t = 0f; !Garage.Inside && t < 6f; t += Time.unscaledDeltaTime) yield return null;
            Garage.PutOnLift(car);
            car.Held = false;
            var look = car.Car.Look;
            if (look.fuel < 0.25f) { look.fuel = 0.25f; car.Car.Wear(look); car.Damage.Dry = false; }       // they put a little in
            CarPark.Current?.Keep();
            Towing = false;
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.2f) { Dark = Mathf.SmoothStep(0f, 1f, t); yield return null; }
            Dark = 0f;
        }

        // ---------------------------------------------------------------- what the player carries

        Transform carried;

        /// <summary>Puts something into the player's right hand, or takes it away (null).</summary>
        internal void Carry(Transform thing)
        {
            if (carried != null && carried != thing) Destroy(carried.gameObject);
            carried = thing;
        }

        /// <summary>Where the right hand is and which way it hangs. False while nobody has a hand to show.</summary>
        internal static bool Hand(out Vector3 at)
        {
            at = default;
            var body = PlayerBody.Current;
            if (body == null || body.Person == null || !body.Person.Dressed || body.Person.Mover == null) return false;
            body.Person.BonePlace(Bone.FingersR, out at, out _);
            return true;
        }

        SoftShade shade;

        /// <summary>The shade under whoever stands inside one of the houses.</summary>
        internal void Shade(Vector3 feet, float turn)
        {
            foreach (var p in All)
                if (p.Inside && p.Covers(feet, out float floor)) { (shade ??= new SoftShade(ground)).Under(feet, floor, turn); return; }
            shade?.Hide();
        }

        internal static readonly int LampAt = Shader.PropertyToID("_FvLampAt"), LampLight = Shader.PropertyToID("_FvLampLight"), NightId = Shader.PropertyToID("_FvNight");

        /// <summary>At night the lamps of the nearest place light cars and people there as well.</summary>
        internal void Light(Vector3 eye)
        {
            float night = Shader.GetGlobalVector(NightId).x, best = 60f;
            Place near = null;
            if (night > 0.02f) foreach (var p in All) { float far = Flat(eye, p.Home.position); if (far < best) { best = far; near = p; } }
            StreetLamps.Light(eye, night);
            if (near == null)
            {
                Shader.SetGlobalVector(LampAt, new Vector4(0f, -9999f, 0f, 1f));
                Shader.SetGlobalVector(LampLight, StreetLamps.Colour * night);
                return;
            }
            var at = near.Lamps;
            Shader.SetGlobalVector(LampAt, new Vector4(at.x, at.y, at.z, 1f / at.w));
            Shader.SetGlobalVector(LampLight, new Vector4(1.05f, 0.92f, 0.70f, 0f) * night);
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        void LateUpdate()
        {
            if (known != null) Light(transform.position);
            var body = PlayerBody.Current;
            if (body != null && !body.Sitting && !body.Away && known != null) Shade(player.transform.position, player.transform.eulerAngles.y); else shade?.Hide();
            if (carried == null) return;
            if (!Hand(out var at)) return;
            carried.position = at;
        }
    }
}
