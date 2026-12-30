using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Friendvale.Online;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>The message format. The server's tests check the same bytes (server/protocol/known-bytes.txt).</summary>
    public class WireTests
    {
        const long Now = 1766930400123;

        static readonly Movement Walk = new Movement
        {
            WhenMs = Now, X = 600.5f, Z = 719.25f, Height = 1.5f, Direction = 0.25f, Speed = 6f, Action = 0
        };

        static readonly Movement Drive = new Movement
        {
            WhenMs = 1766930399876, X = -1024f, Z = 3071.984375f, Height = 383.96875f, Direction = 0.9921875f, Speed = 62f, Action = 15
        };

        static Dictionary<string, string> known;

        [OneTimeSetUp]
        public void ReadKnownBytes()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (!File.Exists(Path.Combine(folder.FullName, "server/protocol/known-bytes.txt"))) folder = folder.Parent;
            known = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(Path.Combine(folder.FullName, "server/protocol/known-bytes.txt")))
            {
                int middle = line.IndexOf(" = ", StringComparison.Ordinal);
                if (line.Length > 0 && line[0] != '#') known.Add(line.Substring(0, middle), line.Substring(middle + 3));
            }
        }

        static string Hex(byte[] bytes, int length)
        {
            return BitConverter.ToString(bytes, 0, length).Replace("-", "").ToLowerInvariant();
        }

        static MessageReader Read(string name)
        {
            string hex = known[name];
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return new MessageReader(bytes, bytes.Length);
        }

        [Test]
        public void Movement_PacksToTheKnownBytes()
        {
            var bytes = new byte[Movement.Bytes];
            Walk.Pack(bytes, 0);
            Assert.AreEqual(known["move-walk"], Hex(bytes, bytes.Length));
            Drive.Pack(bytes, 0);
            Assert.AreEqual(known["move-drive"], Hex(bytes, bytes.Length));
        }

        [Test]
        public void Hello_PacksToTheKnownBytes()
        {
            var key = new byte[Wire.KeyBytes];
            for (int i = 0; i < key.Length; i++) key[i] = (byte)(i + 1);
            var bytes = new byte[Wire.LargestSent];
            int length = OnlineRoom.WriteHello(bytes, 258, key, "Mitu মিতু");
            Assert.AreEqual(known["hello"], Hex(bytes, length));
        }

        [Test]
        public void LongNames_StillFitInOneMessage()
        {
            var bytes = new byte[Wire.LargestSent];
            int length = OnlineRoom.WriteHello(bytes, 1, new byte[Wire.KeyBytes], new StringBuilder().Insert(0, "😀", 90).ToString());
            Assert.AreEqual(4 + Wire.KeyBytes + 1 + 4 * Wire.MaxNameLetters, length);
        }

        [Test]
        public void KnownMovements_ReadBack()
        {
            var moves = Read("moves");
            Assert.AreEqual(Wire.Moves, moves.Byte());
            Assert.AreEqual(1, moves.Byte());
            Assert.AreEqual(Walk, moves.Move(Now + 300));
            Assert.AreEqual(250, moves.Byte());
            Assert.AreEqual(Drive, moves.Move(Now + 300));
            Assert.AreEqual(0, moves.Left);
            Assert.IsFalse(moves.Broken);
        }

        [Test]
        public void KnownWelcome_ReadsBack()
        {
            var m = Read("welcome");
            Assert.AreEqual(Wire.Welcome, m.Byte());
            Assert.AreEqual(3, m.Byte());
            Assert.AreEqual(Now, m.Time());
            Assert.AreEqual(0x0123456789abcdefUL, m.Seed());
            Assert.AreEqual(3, m.Byte());
            Assert.AreEqual("BCD234", m.Text(Wire.CodeLetters));
            Assert.AreEqual(2, m.Byte());
            Assert.AreEqual(1, m.Byte());
            Assert.AreEqual(Wire.Owner | Wire.HasMove, m.Byte());
            Assert.AreEqual("Rana", m.Text(m.Byte()));
            Assert.AreEqual(Walk, m.Move(Now));
            Assert.AreEqual(2, m.Byte());
            Assert.AreEqual(Wire.Away, m.Byte());
            Assert.AreEqual("মিতু", m.Text(m.Byte()));
            Assert.AreEqual(0, m.Left);
            Assert.IsFalse(m.Broken);
        }

        [Test]
        public void KnownMarks_ReadBack()
        {
            var m = Read("marks");
            Assert.AreEqual(Wire.Marks, m.Byte());
            Assert.AreEqual(3, m.Byte());
            Assert.AreEqual(0x0123456789abcdefUL, m.Seed());
            Assert.AreEqual(250, m.Byte());
            Assert.AreEqual(0x0123456789abcdefUL, m.Seed());
            Assert.AreEqual(0, m.Left);
            Assert.AreEqual(known["delete"], Hex(new[] { Wire.Delete }, 1));
        }

        [Test]
        public void MovementTime_IsTheOneNearestToNow()
        {
            var bytes = new byte[Movement.Bytes];
            foreach (long late in new long[] { 0, 1, 150, 4000, 8000, -1, -3000, -8000 })
            {
                foreach (long now in new[] { Now, Now + 7777, Now + 16383 })
                {
                    var move = Walk;
                    move.WhenMs = now - late;
                    move.Pack(bytes, 0);
                    Assert.AreEqual(now - late, Movement.Unpack(bytes, 0, now).WhenMs);
                }
            }
        }

        [Test]
        public void BadNumbers_BecomeRealPlaces()
        {
            var bytes = new byte[Movement.Bytes];
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e30f, -1e30f })
            {
                new Movement { X = bad, Z = bad, Height = bad, Direction = 0f, Speed = bad }.Pack(bytes, 0);
                var back = Movement.Unpack(bytes, 0, 0);
                Assert.That(back.X, Is.InRange(-1024f, 3072f));
                Assert.That(back.Height, Is.InRange(-128f, 384f));
            }
        }

        [Test]
        public void SlowWalk_IsNeverSentAsStandingStill()
        {
            var bytes = new byte[Movement.Bytes];
            var slow = Walk;
            slow.Speed = 0.06f;
            slow.Pack(bytes, 0);
            Assert.Greater(Movement.Unpack(bytes, 0, Now).Speed, 0f);
        }

        [Test]
        public void ShortMessages_ReadAsBroken_AndNeverThrow()
        {
            foreach (var pair in known)
            {
                for (int length = 0; length < pair.Value.Length / 2; length++)
                {
                    var bytes = new byte[length];
                    for (int i = 0; i < length; i++) bytes[i] = Convert.ToByte(pair.Value.Substring(i * 2, 2), 16);
                    var m = new MessageReader(bytes, length);
                    m.Text(200);
                    m.Move(Now);
                    m.Time();
                    m.Seed();
                    Assert.IsTrue(m.Broken);
                }
            }
        }
    }
}
