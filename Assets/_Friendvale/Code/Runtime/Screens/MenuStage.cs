using System.Collections;
using System.Collections.Generic;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>The clothes screen's picture of the player on the square.</summary>
    public static class ClothesShot
    {
        public static readonly Vector3 Eye = new Vector3(1024f, 0f, 982f), Model = new Vector3(1025.9f, 0f, 985.6f);
        public const float Turn = 202f, Lens = 42f, Down = 7.4f;

        /// <summary>The middle of what the sheet leaves free and of the screen's right edge, half way up, in the screens' design units.</summary>
        public static float Free(float wide, float tall, out float from)
        {
            from = Show.SheetTop - tall * 0.5f * Pen.Slope;
            return (from - 20f + wide) * 0.5f;
        }

        /// <summary>Degrees to the right of north for a screen of this size in pixels: the model stands in the middle of what is free, on tablets too.</summary>
        public static float Heading(float width, float height)
        {
            float k = Mathf.Min(height / 1080f, width / 1800f), wide = width / k, tall = height / k;
            float aside = Free(wide, tall, out _) - wide * 0.5f, lens = tall * 0.5f / Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad);
            return (Mathf.Atan2(Model.x - Eye.x, Model.z - Eye.z) - Mathf.Atan2(aside, lens)) * Mathf.Rad2Deg;
        }

        public static Quaternion Look(float width, float height) => Quaternion.Euler(Down, Heading(width, height), 0f);
    }

    /// <summary>
    /// The living picture behind the start screen and the menu: two friends drive round the town in evening sun (EveningDrive).
    /// For the clothes screen the player stands on the square at noon. Uses the world as it is; the shared clock runs on.
    /// </summary>
    sealed class MenuStage : MonoBehaviour
    {
        WorldStart start;
        SceneStage stage;
        Camera cam;
        EveningDrive way;
        Car car;
        CarScene ride;
        Person driver, friend, model;
        readonly List<Renderer> hidden = new List<Renderer>();
        View showing = View.Play;
        bool moves, wasOn;
        float metres, speed, seconds, room;

        public bool Ready { get; private set; }

        /// <summary>False while the start picture still covers the film: the car waits at its first place.</summary>
        public bool Rolls;

        const float Eye = 1.7f;
        static readonly Look[] Friends = { new Look("f", "f04", "green_tee", "sky_jeans"), new Look("m", "m01", "denim_jacket", "light_jeans") };

        public void Begin(WorldStart world)
        {
            start = world;
            stage = gameObject.AddComponent<SceneStage>();
            cam = Camera.main;
        }

        Look Mine => PlayerBody.Current != null && PlayerBody.Current.Person != null ? PlayerBody.Current.Person.Look : new Look("m", "m03", "red_henley", "indigo_jeans");

        public void Go(View view)
        {
            StopAllCoroutines();
            Ready = false;
            StartCoroutine(view == View.Menu ? Road() : view == View.Clothes ? Square() : view == View.Garage ? Workshop() : Play());
        }

        void Leave()
        {
            if (cam == null) cam = Camera.main;
            if (!SceneStage.Active) { wasOn = start.player.enabled; stage.Take(); }
            // The ground under a player far away may be gone meanwhile, so they wait.
            start.player.enabled = false;
        }

        IEnumerator Road()
        {
            while (!start.Ready) yield return null;
            Leave();
            way ??= new EveningDrive(MapLayout.Current);
            // The first time the film begins where the start picture was taken. Later it goes on where it was.
            if (!Rolls) { metres = way.From; seconds = 0f; speed = 0f; }
            yield return stage.Prepare(way.Along(metres));
            showing = View.Menu;
            Bare(ref model);
            if (car == null)
            {
                car = new GameObject("Car in the menu").AddComponent<Car>();
                car.Main = true;
                car.Show(EveningDrive.Kind, EveningDrive.Kind.Colour(0));
                car.LampsOn = true;
                ride = way.Drive(car);
                driver = Somebody();
                friend = Somebody();
            }
            driver.Wear(Mine);
            friend.Wear(Friends[Mine.Sex == "f" ? 1 : 0]);      // never beside their own double
            stage.HoldTime(TimeOfDay.Evening, true);
            Clear();
            Physics.SyncTransforms();
            ride.Set(metres);
            Sit();
            Follow();
            stage.CutTo(cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            while (!driver.Dressed || !friend.Dressed) yield return null;
            moves = true;
            for (int i = 0; i < 6; i++) yield return null;      // grass, trees and shadows settle before it is seen
            Ready = true;
        }

        IEnumerator Square()
        {
            Leave();
            moves = false;
            var eye = On(ClothesShot.Eye.x, ClothesShot.Eye.z) + Vector3.up * Eye;
            yield return stage.Prepare(eye);
            showing = View.Clothes;
            End();
            if (model == null) model = Somebody();
            model.Wear(Mine);
            stage.HoldTime(TimeOfDay.Noon, true);
            Aim();
            stage.CutTo(eye, cam.transform.rotation, ClothesShot.Lens);
            while (!model.Dressed) yield return null;
            for (int i = 0; i < 6; i++) yield return null;
            Ready = true;
        }

        /// <summary>The car on the garage's lift. The player is there already, so nothing has to be fetched.</summary>
        IEnumerator Workshop()
        {
            Leave();
            showing = View.Garage;
            var garage = Places.Places.Current.Garage;
            garage.Enter();
            garage.Camera(cam, 0f, Wide, Tall);
            stage.CutTo(cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            for (int i = 0; i < 4; i++) yield return null;
            Ready = true;
        }

        static float Unit => Mathf.Max(0.01f, Mathf.Min(Screens.Size.y / 1080f, Screens.Size.x / 1800f));
        static float Wide => Screens.Size.x / Unit;
        static float Tall => Screens.Size.y / Unit;

        IEnumerator Play()
        {
            if (Places.Places.Current != null && Places.Places.Current.Garage != null) Places.Places.Current.Garage.Leave();
            showing = View.Play;
            End();
            Bare(ref model);
            if (SceneStage.Active)
            {
                yield return stage.Prepare(start.player.transform.position);
                stage.GiveBack();
                start.player.enabled = wasOn;
                yield return null;
                FindFirstObjectByType<TownFar>()?.LookAll(cam.transform.position);
                FindFirstObjectByType<GrassField>()?.FillNow(cam.transform.position);
            }
            for (int i = 0; i < 3; i++) yield return null;
            Ready = true;
        }

        /// <summary>The model wears it at once, or as soon as it is loaded.</summary>
        public void Wear(Look look) { if (model != null) model.Wear(look); }

        public void MakeRoom(float share) => room = share;

        static Person Somebody()
        {
            var p = new GameObject("Somebody in the menu").AddComponent<Person>();
            p.Main = true;
            return p;
        }

        static void Bare(ref Person p)
        {
            if (p != null) Destroy(p.gameObject);
            p = null;
        }

        /// <summary>A car that a player left on the lane isn't drawn while the film would drive through it.</summary>
        void Clear()
        {
            Back();
            if (CarPark.Current == null) return;
            foreach (var c in CarPark.Current.Cars)
            {
                if (c == null) continue;
                var p = c.transform.position;
                bool inTheWay = false;
                foreach (var q in way.Points) if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 2.9f * 2.9f) { inTheWay = true; break; }
                if (!inTheWay) continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
            }
        }

        void Back()
        {
            foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }

        void End()
        {
            moves = false;
            Back();
            Bare(ref driver);
            Bare(ref friend);
            if (car != null) Destroy(car.gameObject);
            car = null;
            ride = null;
        }

        void Sit()
        {
            car.Hold(driver, 0);
            car.Hold(friend, 1);
        }

        void Follow()
        {
            way.Camera(car, metres, Show.Near(seconds), room, seconds, Mathf.Max(1, Screens.Size.x), Mathf.Max(1, Screens.Size.y), out var eye, out var look, out float lens);
            cam.transform.SetPositionAndRotation(eye, look);
            cam.fieldOfView = lens;
        }

        void Update()
        {
            if (showing == View.Menu && moves)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f), before = speed;
                if (Rolls)
                {
                    seconds += dt;
                    way.Go(ref metres, ref speed, seconds, dt);
                }
                ride.Set(metres, dt, dt > 0f ? (speed - before) / dt : 0f);
                car.Braking |= speed < 0.05f;     // held with the brake until it pulls away
                Sit();
            }
            else if (showing == View.Clothes && model != null)
            {
                model.Move(On(ClothesShot.Model.x, ClothesShot.Model.z), ClothesShot.Turn, true, 0f, false);
            }
        }

        void LateUpdate()
        {
            if (!SceneStage.Active || cam == null) return;
            // The player waits where they stopped, and must not stand in the picture. PlayerBody shows them again.
            if (PlayerBody.Current != null && PlayerBody.Current.Person != null) PlayerBody.Current.Person.Hidden = true;
            if (showing == View.Menu && moves) Follow();
            else if (showing == View.Clothes) Aim();
            else if (showing == View.Garage) Places.Places.Current.Garage.Camera(cam, Screens.Current != null ? Screens.Current.Show.CarTurned : 0f, Wide, Tall);
        }

        void Aim() => cam.transform.rotation = ClothesShot.Look(Mathf.Max(1, Screens.Size.x), Mathf.Max(1, Screens.Size.y));

        /// <summary>The ground or road under a place.</summary>
        static Vector3 On(float x, float z)
        {
            float y = MapLayout.HeightAt(x, z);
            if (Physics.Raycast(new Vector3(x, y + 1.4f, z), Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            return new Vector3(x, y, z);
        }
    }
}
