using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Friendvale.Cars;
using Friendvale.Online;
using Friendvale.People;
using Friendvale.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>Online play in the real game world: a friend comes, walks, and leaves.</summary>
    public class OnlinePlayTests
    {
        const ulong Seed = 0x0123456789ABCDEF;

        static long ServerNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static byte[] Packed(float x, float z, float speed)
        {
            var bytes = new byte[Movement.Bytes];
            new Movement { WhenMs = ServerNow, X = x, Z = z, Height = 1f, Direction = 0.25f, Speed = speed }.Pack(bytes, 0);
            return bytes;
        }

        static void Answer(TinyServer server, byte[] message)
        {
            if (message[0] != Wire.Hello) return;
            var welcome = new List<byte> { Wire.Welcome, 2 };
            var time = BitConverter.GetBytes(ServerNow);
            for (int i = 0; i < 6; i++) welcome.Add(time[i]);
            welcome.AddRange(BitConverter.GetBytes(Seed));
            welcome.Add(0);
            welcome.AddRange(Encoding.ASCII.GetBytes("BCD234"));
            welcome.Add(1);
            welcome.AddRange(new byte[] { 1, Wire.Owner | Wire.HasMove, 4 });
            welcome.AddRange(Encoding.ASCII.GetBytes("Rana"));
            welcome.AddRange(Packed(1000f, 1000f, 0f));
            server.Say(welcome.ToArray());
        }

        [TearDown]
        public void TearDown()
        {
            OnlinePlay.TurnOff();
        }

        /// <summary>
        /// The world's cells load one after the other. A test must not end while they do, or they would
        /// arrive in the next test's world.
        /// </summary>
        static IEnumerator LoadWorld()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = UnityEngine.Object.FindAnyObjectByType<WorldStart>();
            for (float end = Time.realtimeSinceStartup + 60f; !start.Ready && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsTrue(start.Ready, "The world didn't finish loading");
        }

        [UnityTest]
        public IEnumerator SwitchedOff_TheGameRunsWithoutIt()
        {
            yield return LoadWorld();
            Assert.IsNull(OnlinePlay.Room);
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<OnlinePlay>());
        }

        [UnityTest]
        public IEnumerator AFriend_IsSeenWalking_AndGoes()
        {
            yield return LoadWorld();
            ulong ownSeed = WorldTime.Seed.Value;
            using (var server = new TinyServer(Answer))
            {
                var room = OnlinePlay.TurnOn(server.Address);
                Assert.IsTrue(room.Join("BCD234", "Mitu"));
                for (float end = Time.realtimeSinceStartup + 10f; room.State != RoomState.Here && Time.realtimeSinceStartup < end;) yield return null;
                Assert.AreEqual(RoomState.Here, room.State);
                Assert.AreEqual(Seed, WorldTime.Seed.Value);
                yield return null;

                var look = UnityEngine.Object.FindAnyObjectByType<FriendLook>();
                Assert.IsNotNull(look, "Rana can't be seen");
                Assert.AreEqual(1000f, look.transform.position.x, 0.02f);
                Assert.Greater(look.GetComponentsInChildren<MeshRenderer>().Length, 0);
                Assert.AreEqual(0, look.GetComponentsInChildren<Collider>().Length);

                float start = Time.realtimeSinceStartup, x = 1000f, next = 0f;
                while (Time.realtimeSinceStartup - start < 2f)
                {
                    if (Time.realtimeSinceStartup >= next)
                    {
                        next = Time.realtimeSinceStartup + 0.1f;
                        x = 1000f + 6f * (Time.realtimeSinceStartup - start);
                        var moves = new List<byte> { Wire.Moves, 1 };
                        moves.AddRange(Packed(x, 1000f, 6f));
                        server.Say(moves.ToArray());
                    }
                    yield return null;
                }
                Assert.That(look.transform.position.x, Is.InRange(1006f, x + 0.5f));
                Assert.AreEqual(90f, look.transform.eulerAngles.y, 0.1f);
                Assert.Greater(server.Count(Wire.Move), 0, "This player's place was not sent");

                server.Say(new byte[] { Wire.Gone, 1, 0 });
                for (int i = 0; i < 30 && room.Friends.Count > 0; i++) yield return null;
                yield return null;
                Assert.IsTrue(look == null, "Rana left but can still be seen");

                OnlinePlay.TurnOff();
                yield return null;
                Assert.AreEqual(ownSeed, WorldTime.Seed.Value);
            }
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------------------------------------------------------- cars

        static byte[] Drives(CarBody car, Vector3 place, float speed)
        {
            var bytes = new byte[Movement.Bytes];
            new Movement { WhenMs = ServerNow, X = place.x, Z = place.z, Height = place.y, Direction = Mathf.Repeat(car.transform.eulerAngles.y / 360f, 1f), Speed = speed, Action = Movement.Driving }.Pack(bytes, 0);
            var moves = new List<byte> { Wire.Moves, 1 };
            moves.AddRange(bytes);
            return moves.ToArray();
        }

        /// <summary>Rana (number 1) says ten times a second where their car is, for this long.</summary>
        static IEnumerator Drive(TinyServer server, CarBody car, Vector3 from, Vector3 step, float seconds)
        {
            float start = Time.realtimeSinceStartup, next = 0f;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                float t = Time.realtimeSinceStartup - start;
                if (t >= next) { next = t + 0.1f; server.Say(Drives(car, from + step * t, step.magnitude)); }
                yield return null;
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AFriendsCar_GoesWithThem_AndTakesThePlayerAlong()
        {
            yield return LoadWorld();
            for (int i = 0; i < 120; i++) yield return null;
            using (var server = new TinyServer((s, message) =>
            {
                if (message[0] != Wire.Hello) return;
                var welcome = new List<byte> { Wire.Welcome, 2 };
                var time = BitConverter.GetBytes(ServerNow);
                for (int i = 0; i < 6; i++) welcome.Add(time[i]);
                welcome.AddRange(BitConverter.GetBytes(Seed));
                welcome.Add(4);         // this server shares cars
                welcome.AddRange(Encoding.ASCII.GetBytes("BCD234"));
                welcome.Add(1);
                welcome.AddRange(new byte[] { 1, Wire.Owner | Wire.HasMove, 4 });
                welcome.AddRange(Encoding.ASCII.GetBytes("Rana"));
                welcome.AddRange(Packed(1000f, 1000f, 0f));
                s.Say(welcome.ToArray());
                s.Say(new byte[] { Wire.TakenSeats });
            }))
            {
                var room = OnlinePlay.TurnOn(server.Address);
                Assert.IsTrue(room.Join("BCD234", "Mitu"));
                for (float end = Time.realtimeSinceStartup + 10f; !room.Cars.On && Time.realtimeSinceStartup < end;) yield return null;
                Assert.IsTrue(room.Cars.On, "The cars never became shared");
                for (int i = 0; i < 90; i++) yield return null;     // a guest's town puts its cars out again

                var player = UnityEngine.Object.FindAnyObjectByType<WorldStart>().player;
                CarBody car = null;
                float best = float.MaxValue;
                foreach (var c in CarPark.Current.Cars)
                {
                    float d = Vector3.Distance(c.transform.position, player.transform.position);
                    if (c.Car.Kind.seats.Length > 1 && d < best) { best = d; car = c; }
                }
                Assert.IsNotNull(car, "No car in a friend's town");
                byte number = (byte)car.Number;

                // Rana gets in: the car is theirs, and the seat beside them is free.
                var home = car.transform.position;
                server.Say(new byte[] { Wire.TakenSeats, number, 1, 0, 0, 0 });
                yield return Drive(server, car, home, Vector3.zero, 1.5f);
                Assert.IsTrue(car.Followed && car.Runs && !car.Driven, "Rana's car doesn't follow them");
                Assert.IsTrue(Ride.Friends);
                Assert.IsFalse(Ride.SeatFree(car, 0), "Two at one wheel");
                Assert.IsTrue(Ride.SeatFree(car, 1));

                // The player gets in beside them.
                var feet = player.GetComponent<CharacterController>();
                feet.enabled = false;
                player.transform.position = CarPark.Door(car, 1) + Vector3.up * 0.1f;
                feet.enabled = true;
                yield return null; yield return null;
                var ride = Ride.Current;
                Assert.AreSame(car, ride.Beside);
                ride.GetIn(car, 0);
                Assert.IsNull(ride.In, "The player took the wheel out of Rana's hands");
                ride.GetIn(car, 1);
                for (float t = 0f; ride.Moving && t < 5f; t += Time.deltaTime) yield return Drive(server, car, home, Vector3.zero, 0.05f);
                Assert.AreEqual(1, ride.Seat);
                Assert.IsNull(ride.Own, "Only Rana drives");
                Assert.Greater(server.Count(Wire.Sit), 0, "The seat was not asked for");
                server.Say(new byte[] { Wire.TakenSeats, number, 1, 2, 0, 0 });

                // Off they go: evenly, without a jump, and the player with them.
                var ahead = car.transform.forward * 5f;
                float most = 0f;
                var last = car.transform.position;
                var sits = new GameObject("Watches the seat").AddComponent<SitsInIt>();
                sits.Car = car.transform;
                var drive = Drive(server, car, home, ahead, 4f);
                while (drive.MoveNext())
                {
                    yield return drive.Current;
                    most = Mathf.Max(most, Vector3.Distance(last, car.transform.position) / Mathf.Max(Time.deltaTime, 0.01f));
                    last = car.transform.position;
                }
                float gone = Vector3.Distance(home, car.transform.position);
                LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("A friend's car went"));     // this test takes no other lines
                Debug.Log($"[Friendvale] A friend's car went {gone:0.0} m, at most {most:0.0} m a second.");
                Assert.That(gone, Is.InRange(14f, 22f));
                Assert.Less(most, 15f, "The car jumped");
                Assert.Less(Vector3.Distance(player.transform.position, car.transform.position), 3f, "The player was left behind");
                Assert.Greater(sits.Looks, 10);
                Assert.Less(sits.Most, 0.01f, "The player's body slid about in the seat");
                UnityEngine.Object.Destroy(sits.gameObject);
                ride.GetOut();
                Assert.IsFalse(ride.Moving, "Nobody gets out of a moving car");

                // Rana's phone is gone. The car rolls out, the player sits safely and can get out.
                server.Say(new byte[] { Wire.TakenSeats, number, 0, 2, 0, 0 });
                server.Say(new byte[] { Wire.Gone, 1, 0 });
                yield return null; yield return null;
                for (int i = 0; i < 60; i++) yield return new WaitForFixedUpdate();
                Assert.IsFalse(car.Followed);
                Assert.AreSame(car, ride.In);
                for (float t = 0f; Mathf.Abs(car.Speed) > 1.5f && t < 20f; t += Time.deltaTime) yield return null;
                ride.GetOut();
                for (float t = 0f; ride.Moving && t < 5f; t += Time.deltaTime) yield return null;
                Assert.IsNull(ride.In);
                Assert.IsTrue(player.enabled && player.HasCamera, "The player walks again");
                Assert.Greater(Vector3.Distance(player.transform.position, car.transform.position), 1f);

                OnlinePlay.TurnOff();
                yield return null;
                Assert.IsFalse(CarPark.Current.Guest, "The own cars are back");
            }
            LogAssert.NoUnexpectedReceived();
        }
    }
}
