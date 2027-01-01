using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Friendvale.Cars;
using Friendvale.Online;
using Friendvale.Places;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Friendvale.Tests
{
    /// <summary>
    /// The petrol station, the car wash and the garage as a player comes to them: from the menu into a car, along the street and in, with nothing
    /// but thumbs on the buttons that are on the screen. Alone, and as a guest in a friend's town. The same drive is filmed when FRIENDVALE_FILM is "places".
    /// </summary>
    public sealed class PlacesFromTheStreetTests
    {
        static WorldStart start;
        static CarBody car;
        static readonly HashSet<string> told = new HashSet<string>();
        static Action<bool> roll = on => { };     // the film's camera on or off; nothing in a test
        static Action settle = () => { };

        static Screens Screen => Screens.Current;
        static Show Show => Screens.Current.Show;
        static float Step => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        // From the street to a careless stop near where it is done: a metre or more short, half a metre beside (docs/town.md has the plots).
        static readonly Vector2[] ToPump = { new Vector2(846f, 877.9f), new Vector2(862f, 880.3f), new Vector2(872.7f, 876.15f), new Vector2(873.4f, 868f), new Vector2(882.6f, 868.35f) };
        static readonly Vector2[] FromPump = { new Vector2(884.35f, 867.75f), new Vector2(893f, 867.75f), new Vector2(901f, 869f), new Vector2(902f, 880f), new Vector2(915f, 882.5f) };
        static readonly Vector2[] ToWash = { new Vector2(1206f, 890.6f), new Vector2(1186f, 888f), new Vector2(1177.2f, 880.65f), new Vector2(1177.4f, 858.05f), new Vector2(1168.2f, 857.95f) };
        static readonly Vector2[] ToLift = { new Vector2(1169.4f, 886f), new Vector2(1169.4f, 903f), new Vector2(1169.9f, 911.5f), new Vector2(1175f, 913.5f), new Vector2(1183.5f, 913.75f) };

        [TearDown]
        public void Close()
        {
            OnlinePlay.TurnOff();
            ScreensLink.Server = ServerAddress.Players;
            PlayerPrefs.DeleteKey("online.world");
            Screens.Always = false;
            Controls.Now.Reset();
            if (Screens.Current != null) Object.DestroyImmediate(Screens.Current.gameObject);
            PlayerPrefs.DeleteKey("cars.looks");
            PlayerPrefs.DeleteKey("people.look");
        }

        // ---------------------------------------------------------------- what a thumb does

        /// <summary>The place itself brought the car to where it belongs.</summary>
        static void Stands(float x, float z, float yaw, string where)
        {
            var p = car.transform.position;
            Assert.Less(new Vector2(p.x - x, p.z - z).magnitude, 0.08f, $"Not in {where}: {p:0.00}");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(car.transform.eulerAngles.y, yaw)), 1.5f, $"Askew in {where}");
        }

        /// <summary>Steering on the right, pedals on the left, as some like it.</summary>
        static void Mirror()
        {
            var frame = new Controls.Frame(Screen.Pen.Wide, Screen.Pen.Tall, Show.SafeLeft, Show.SafeRight);
            var all = new[] { Controls.Part.Gas, Controls.Part.Brake, Controls.Part.Steer };
            var to = new List<Vector2>();
            foreach (var p in all) { var s = Spot(p); to.Add(new Vector2(Screen.Pen.Wide - s.X, s.Y)); }
            for (int n = 0; n < 2; n++) for (int i = 0; i < all.Length; i++) Controls.Now.Put(all[i], to[i].x, to[i].y, frame);
            Assert.Greater(Spot(Controls.Part.Steer).X, Screen.Pen.Wide * 0.5f);
            Assert.Less(Spot(Controls.Part.Gas).X, Screen.Pen.Wide * 0.5f);
        }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float t = 0f; !done() && t < seconds; t += Step)
            {
                if (Deed.Hint != null) told.Add(Deed.Hint);
                yield return null;
            }
            Assert.IsTrue(done(), $"{what} (button {Deed.Icon ?? "none"} \"{Deed.Words}\", hint \"{Deed.Hint}\", car at {(car != null ? car.transform.position.ToString("0.0") : "-")}, {(car != null ? car.Speed : 0f):0.0} m/s)");
        }

        static IEnumerator For(float seconds) { for (float t = 0f; t < seconds; t += Step) yield return null; }

        static Controls.Spot Spot(Controls.Part part) => Controls.Now.At(part, new Controls.Frame(Screen.Pen.Wide, Screen.Pen.Tall, Show.SafeLeft, Show.SafeRight));

        static void Press(string name)
        {
            foreach (var p in Show.Places) if (p.name == name) { Screen.Press(p.x, p.y); return; }
            Assert.Fail("no button " + name);
        }

        /// <summary>The button in the middle, pressed where it is seen.</summary>
        static void PressDeed() => Screen.Press(Screen.Pen.Wide * 0.5f, Screen.Pen.Tall - 244f);

        /// <summary>0 steers, 1 is on the gas, 2 on the brake. A pedal gives less the further the thumb slides down on it.</summary>
        static void Pedal(int thumb, Controls.Part part, float much)
        {
            var s = Spot(part);
            float y = s.Y - s.HalfTall * 0.7f;
            bool on = much > 0f;
            Screen.Thumb(thumb, s.X, on && pressed[thumb] ? y + Mathf.Max(0f, 1.12f - Mathf.Clamp(much, 0.25f, 1f)) * 190f : y, on);
            pressed[thumb] = on;
        }

        static readonly bool[] pressed = new bool[3];

        static void Steer(float share, bool on = true)
        {
            var s = Spot(Controls.Part.Steer);
            Screen.Thumb(0, s.X + (pressed[0] ? Mathf.Sign(share) * Mathf.Pow(Mathf.Abs(share), 1f / 1.35f) * 184f * s.Size : 0f), s.Y, on);
            pressed[0] = on;
        }

        // ---------------------------------------------------------------- driving along a line

        static List<Vector2> Rounded(Vector2[] line, float radius)
        {
            var all = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Length - 1; i++)
            {
                Vector2 a = line[i - 1], b = line[i], c = line[i + 1];
                float r = Mathf.Min(radius, Mathf.Min((a - b).magnitude, (c - b).magnitude) * 0.5f);
                Vector2 s = b + (a - b).normalized * r, e = b + (c - b).normalized * r;
                for (int k = 0; k <= 8; k++) { float t = k / 8f; all.Add((1f - t) * (1f - t) * s + 2f * t * (1f - t) * b + t * t * e); }
            }
            all.Add(line[line.Length - 1]);
            return all;
        }

        static Vector2 On(List<Vector2> way, float metres)
        {
            for (int i = 1; i < way.Count; i++)
            {
                float d = (way[i] - way[i - 1]).magnitude;
                if (metres <= d || i == way.Count - 1) return way[i - 1] + (way[i] - way[i - 1]) / Mathf.Max(d, 1e-5f) * metres;     // straight on past the end
                metres -= d;
            }
            return way[0];
        }

        /// <summary>Looks a little ahead and steers there, slows down for bends and stops at the end. For `seconds` at most, if given.</summary>
        static IEnumerator Drive(Vector2[] line, float radius, float top, float seconds = 0f)
        {
            var way = Rounded(line, radius);
            float whole = 0f, along = 0f, still = 0f;
            for (int i = 1; i < way.Count; i++) whole += (way[i] - way[i - 1]).magnitude;
            var axles = car.Car.Model.Axles;
            float wheels = axles.z - axles.w;
            bool arrived = false;
            for (float t = 0f; ; t += Step)
            {
                if (Deed.Hint != null) told.Add(Deed.Hint);
                Vector3 p = car.transform.position, f = car.transform.forward, rear = car.transform.TransformPoint(0f, 0f, axles.w);
                var at = new Vector2(p.x, p.z);
                while (along < whole && (On(way, along + 0.1f) - at).sqrMagnitude < (On(way, along) - at).sqrMagnitude) along += 0.1f;
                float speed = car.Speed, left = whole - along;
                if (seconds > 0f && t > seconds) break;
                if (left < 0.45f) arrived = true;
                if (arrived && speed < 0.25f) { still += Step; if (still > 0.3f) break; } else still = 0f;
                Assert.Less(t, 60f, $"Stuck on the way at {p:0.0}, {left:0.0} m before the end, {speed:0.0} m/s");

                var aim = On(way, along + 2.6f + 0.35f * Mathf.Max(0f, speed)) - new Vector2(rear.x, rear.z);
                float off = Vector2.SignedAngle(aim, new Vector2(f.x, f.z));      // to the right is more
                float wants = Mathf.Atan2(2f * wheels * Mathf.Sin(off * Mathf.Deg2Rad), aim.magnitude) * Mathf.Rad2Deg;
                Steer(Mathf.Clamp(wants / CarBody.MostSteer(speed, wheels), -1f, 1f));

                float bend = 0f;
                for (float k = 2f; k <= 8f && along + k + 2f < whole; k += 2f)
                    bend = Mathf.Max(bend, Vector2.Angle(On(way, along + k) - On(way, along + k - 2f), On(way, along + k + 2f) - On(way, along + k)) * Mathf.Deg2Rad * 0.5f);
                float goal = arrived ? 0f : Mathf.Max(0.7f, Mathf.Min(top, Mathf.Min(Mathf.Sqrt(2.2f / Mathf.Max(bend, 0.001f)), Mathf.Sqrt(3f * Mathf.Max(0f, left - 0.3f)))));
                float more = goal - speed;
                // The brake is let go once the car stands: held on, it drives backwards.
                Pedal(1, Controls.Part.Gas, more > 0.25f ? 0.25f + more * 0.16f : 0f);
                Pedal(2, Controls.Part.Brake, (more < -0.6f || arrived) && speed > 0.25f ? 0.25f - more * 0.16f : 0f);
                yield return null;
            }
            Steer(0f, false); Pedal(1, Controls.Part.Gas, 0f); Pedal(2, Controls.Part.Brake, 0f);
            yield return null;
        }

        /// <summary>A little further back down the street: brings the car and whoever drives it to the beginning of a drive, which takes too long to come to by road.</summary>
        static IEnumerator Bring(Vector2[] line)
        {
            var d = line[1] - line[0];
            float turn = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            var at = new Vector3(line[0].x, World.Map.MapLayout.HeightAt(line[0].x, line[0].y), line[0].y);
            start.Go(at.x, at.z, 0.3f);
            car.Stand(at + Vector3.up * 0.05f, turn);
            yield return null;
            yield return Until(() => start.Ready, 40f, "the town never came");
            if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 5f, CarBody.Ground, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
            car.Stand(at + Vector3.up * 0.03f, turn);
            yield return For(1.5f);      // the houses and insides near here come
            settle();
        }

        // ---------------------------------------------------------------- the way a player goes

        static IEnumerator Play()
        {
            Screens.Always = true;
            ScreensLink.Server = "";        // a test never goes to the players' own server
            for (int i = 0; i < pressed.Length; i++) pressed[i] = false;
            told.Clear();
            car = null;
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            start = Object.FindAnyObjectByType<WorldStart>();
            yield return Until(() => Show.On == Show.Page.Menu && !Show.Busy, 90f, "the menu never came");
            Press("play");
            yield return Until(() => Show.Free && start.Ready, 60f, "playing never started");
            yield return For(1.5f);
        }

        static IEnumerator GetIn()
        {
            float best = float.MaxValue;
            foreach (var c in CarPark.Current.Cars)
            {
                float d = Vector3.Distance(c.transform.position, start.player.transform.position);
                if (!c.Car.Kind.electric && d < best) { best = d; car = c; }
            }
            Assert.IsNotNull(car, "no car near the square");
            var feet = start.player.GetComponent<CharacterController>();
            feet.enabled = false;
            start.player.transform.position = CarPark.Door(car, -1) + Vector3.up * 0.1f;
            feet.enabled = true;
            yield return Until(() => Wheel.CanGetIn, 5f, "the car can't be got into");
            var door = Spot(Controls.Part.GetIn);
            Screen.Press(door.X, door.Y);
            yield return Until(() => Ride.Current.In == car && Wheel.Driving, 10f, "the player never sat at the wheel");
            yield return For(0.6f);
        }

        static void Looks(float fuel, float dust)
        {
            var look = car.Car.Look;
            look.fuel = fuel; look.dust = look.dustTop = dust;
            car.Car.Wear(look);
        }

        static IEnumerator FillUp()
        {
            Looks(0.42f, 0.9f);
            yield return Bring(ToPump);
            roll(true);
            yield return Drive(ToPump, 7f, 9f);
            yield return Until(() => Deed.Icon == "pump", 4f, "No button beside the pump");
            yield return For(0.8f);
            PressDeed();
            yield return Until(() => car.Car.Look.fuel > 0.45f, 14f, "The button was pressed and nothing was filled");
            Stands(884.35f, 867.75f, 90f, "the bay beside the pump");
            yield return Until(() => car.Car.Look.fuel > 0.985f && Deed.Icon == null, 20f, "The tank never got full");
            yield return Until(() => Deed.Hint == "The tank is full", 4f, "Nobody said that the tank is full");
            yield return For(1f);
            yield return Drive(FromPump, 6f, 7f, 3.5f);
            roll(false);
            Assert.IsTrue(told.Contains("Park in the bay beside a pump"), "No hint on the way to the pump");
        }

        static IEnumerator WashIt(WashPlace wash)
        {
            Looks(1f, 0.95f);
            yield return Bring(ToWash);
            roll(true);
            yield return Drive(ToWash, 8f, 8f);
            yield return Until(() => Deed.Icon == "wash", 4f, "No button in the hall");
            yield return For(0.8f);
            PressDeed();
            yield return Until(() => wash.Washing, 3f, "The button was pressed and the wash never began");
            yield return Until(() => Deed.Words == "Washing", 14f, "The car never came to the middle of the hall");
            Stands(1160f, 857.65f, 270f, "the middle of the hall");
            yield return For(8f);
            roll(false);
            yield return Until(() => !wash.Washing || Deed.Share > 0.8f, 40f, "The wash hangs");
            roll(true);
            yield return Until(() => !wash.Washing, 30f, "The wash never ended");
            Assert.Less(car.Car.Look.dust + car.Car.Look.dustTop, 0.02f, "Not clean");
            yield return Until(() => Deed.Hint == "All clean. Drive on out", 3f, "Nobody said that it is done");
            yield return For(1.2f);
            roll(false);
            Assert.IsTrue(told.Contains("Line up with the door at the side"), "No hint on the way to the wash");
        }

        static IEnumerator MendIt(GaragePlace garage)
        {
            var hurt = car.Damage.Hurt.Copy();
            hurt.Take(new Vector3(0.4f, 0.55f, car.Car.Model.Box.max.z), new Vector3(0f, 0f, -1f), 10f, 0.6f, car.Car.Model.Box.extents, car.Car.Model.Axles, 0.5f);
            car.Damage.Set(hurt);
            yield return Until(() => !car.Damage.Busy, 10f, "never bent");
            yield return Bring(ToLift);
            roll(true);
            yield return Drive(ToLift, 7f, 8f);
            yield return Until(() => Deed.Icon == "wrench", 4f, "No button on the lift");
            yield return For(0.8f);
            PressDeed();
            yield return Until(() => Show.On == Show.Page.Garage && !Show.Busy, 20f, "The button was pressed and the workshop never opened");
            Stands(1191.55f, 913.35f, 90f, "the lift");
            yield return For(1.2f);
            float left = Mathf.Max(176f, Show.SafeLeft + 64f);
            Assert.Greater(garage.Hurt(0), 0.02f);
            Screen.Press(left + 120f, 890f);        // repair it all
            yield return Until(() => garage.Work < 1f, 2f, "No repair");
            yield return Until(() => garage.Work >= 1f && !car.Damage.Busy, 25f, "The repair never ended");
            Assert.AreEqual(0f, garage.Hurt(0), 0.001f);
            yield return For(0.8f);
            Screen.Press(left + 40f, 250f);         // the colours
            yield return For(0.7f);
            foreach (int i in new[] { 6, 12 })
            {
                int colour = i == garage.ColourNow ? i + 1 : i;
                Screen.Press(left + 62f + colour % 5 * 146f, 408f + colour / 5 * 146f);
                yield return For(1.3f);
                Assert.AreEqual(colour, garage.ColourNow, "The paint stays as it was");
            }
            Screen.Press(left + 50f, 112f);         // back
            yield return Until(() => Show.Free && !Show.Busy, 20f, "No way out of the workshop");
            yield return For(1.2f);
            roll(false);
            Assert.IsTrue(told.Contains("Drive onto the lift"), "No hint on the way to the lift");
        }

        // ---------------------------------------------------------------- a friend's town

        static byte[] Welcome(ulong seed)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var w = new List<byte> { Wire.Welcome, 2 };
            var time = BitConverter.GetBytes(now);
            for (int i = 0; i < 6; i++) w.Add(time[i]);
            w.AddRange(BitConverter.GetBytes(seed));
            w.Add(4);       // this server shares cars
            w.AddRange(Encoding.ASCII.GetBytes("BCD234"));
            w.Add(1);
            w.AddRange(new byte[] { 1, Wire.Owner | Wire.HasMove, 4 });
            w.AddRange(Encoding.ASCII.GetBytes("Rana"));
            var move = new byte[Movement.Bytes];
            new Movement { WhenMs = now, X = 1000f, Z = 1000f, Height = 1f }.Pack(move, 0);
            w.AddRange(move);
            return w.ToArray();
        }

        static void Serve(TinyServer server, byte[] message)
        {
            if (message[0] == Wire.Hello) { server.Say(Welcome(77)); server.Say(new byte[] { Wire.TakenSeats }); }
            else if (message[0] == Wire.Sit && message[1] != 0)
            {
                var seats = new byte[6];
                seats[0] = Wire.TakenSeats; seats[1] = message[1];
                if (message[2] < 4) seats[2 + message[2]] = 2;
                server.Say(seats);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EachIsDrivenTo_AndUsed([Values(false, true)] bool online)
        {
            roll = on => { }; settle = () => { };
            yield return Play();
            using var server = online ? new TinyServer(Serve) : null;
            if (online)
            {
                // Joined the way the friends page does it: the screens give up on a world that they didn't see begin.
                ScreensLink.Server = server.Address.ToString();
                Assert.IsTrue(Together.Link.Join("BCD234"));
                var room = OnlinePlay.Room;
                yield return Until(() => room.Cars.On, 15f, "The cars never became shared");
                yield return For(3f);       // a guest's town puts its cars out again
            }
            if (online) Mirror();       // one of the two goes with the steering on the other side
            yield return GetIn();
            yield return FillUp();
            yield return WashIt(Friendvale.Places.Places.Current.Wash);
            yield return MendIt(Friendvale.Places.Places.Current.Garage);
            if (online) Assert.AreEqual(RoomState.Here, OnlinePlay.Room.State);
            Debug.Log($"[Friendvale] Petrol, wash and garage used from the street{(online ? " in a friend's town" : "")}, with thumbs only.");
        }

        // ---------------------------------------------------------------- the film

        /// <summary>Not a test: the same, filmed with what the player sees and hears (Code/Editor/Pictures/ServiceFilm.cs). Needs graphics.</summary>
        [UnityTest, Timeout(3000000)]
        public IEnumerator Film()
        {
            if (Environment.GetEnvironmentVariable("FRIENDVALE_FILM") != "places") Assert.Ignore("only when this film is asked for");
            LogAssert.ignoreFailingMessages = true;
            // The film's maker lives with the editor's tools, which a test can't name.
            var maker = Type.GetType("Friendvale.EditorTools.ServiceFilm, Friendvale.Editor");
            Assert.IsNotNull(maker, "no film maker");
            T Of<T>(string name) where T : Delegate => (T)Delegate.CreateDelegate(typeof(T), maker.GetMethod(name));
            Of<Action>("Phone")();
            yield return Play();
            roll = Of<Action<bool>>("Roll");
            settle = Of<Action>("Settle");
            yield return GetIn();
            Of<Action<GameObject>>("Begin")(start.player.gameObject);
            var frames = new GameObject("Film");
            frames.AddComponent<FilmCloses>().Then = Of<Action>("Picture");
            frames.AddComponent<FilmOpens>().Then = Of<Action>("Opens");
            try
            {
                yield return Bring(ToPump);
                roll(true);
                yield return For(0.8f);
                Press("map");
                yield return Until(() => Show.On == Show.Page.Map, 10f, "the map never opened");
                yield return For(3.2f);
                Show.Back();
                yield return Until(() => Show.Free, 10f, "the map never closed");
                roll(false);
                yield return FillUp();
                yield return WashIt(Friendvale.Places.Places.Current.Wash);
                yield return MendIt(Friendvale.Places.Places.Current.Garage);
            }
            finally
            {
                Object.Destroy(frames);
                Of<Action>("End")();
                roll = on => { }; settle = () => { };
            }
        }
    }

    [DefaultExecutionOrder(-32000)]
    public sealed class FilmOpens : MonoBehaviour
    {
        public Action Then;
        void Update() => Then?.Invoke();
    }

    /// <summary>At the very end of a frame, when everything has moved and is ready to be drawn.</summary>
    [DefaultExecutionOrder(32000)]
    public sealed class FilmCloses : MonoBehaviour
    {
        public Action Then;
        void LateUpdate() => Then?.Invoke();
    }
}
