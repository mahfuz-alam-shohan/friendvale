using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Friendvale.Online;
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
                Debug.Log($"[Friendvale] Online: friend shown {room.Friends[0].Shown.X:0.0} of {x:0.0} m, {server.Count(Wire.Move)} movements sent");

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
    }
}
