using System;
using Friendvale.Cars;
using Friendvale.Online;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>A car as it travels to friends. Needs Unity, so it runs only there (server/game-check leaves Unity*.cs out).</summary>
    public class UnityCarStateTests
    {
        static CarNow Battered(int seed)
        {
            var r = new System.Random(seed);
            float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            var hurt = new CarHurt();
            for (int i = r.Next(0, 10); i > 0; i--)
                hurt.Take(new Vector3(F(-1f, 1f), F(0.2f, 1.4f), F(-2.4f, 2.4f)), new Vector3(F(-1f, 1f), F(-1f, 0.3f), F(-1f, 1f)), F(3f, 40f), F(0.1f, 1.4f),
                    new Vector3(0.9f, 0.7f, 2.2f), new Vector4(0.8f, 0.3f, 1.3f, -1.3f), F(0f, 1f));
            return new CarNow { Place = new Vector3(F(-1000f, 3000f), F(-5f, 60f), F(0f, 2000f)), Turn = F(0f, 360f), Look = CarLook.Unpack(0), Hurt = hurt, Burning = seed % 3 == 0 ? F(0f, 34f) : -1f };
        }

        [Test]
        public void ACar_ArrivesAsItWasSent_AndPackedAgainItIsTheSame()
        {
            var bytes = new byte[CarState.Most];
            for (int seed = 0; seed < 500; seed++)
            {
                var car = Battered(seed);
                int length = CarState.Pack(car, bytes);
                Assert.LessOrEqual(length, Wire.MaxCarBytes);
                var sent = new byte[length];
                Array.Copy(bytes, sent, length);
                Assert.IsTrue(CarState.Unpack(sent, out var there));
                Assert.Less(Vector3.Distance(car.Place, there.Place), 0.03f);
                Assert.AreEqual(0f, Mathf.DeltaAngle(car.Turn, there.Turn), 0.03f);
                Assert.AreEqual(car.Hurt.gone, there.Hurt.gone);
                Assert.AreEqual(car.Hurt.panes, there.Hurt.panes);
                Assert.AreEqual(car.Hurt.wheels, there.Hurt.wheels);
                Assert.AreEqual(car.Hurt.dents.Length, there.Hurt.dents.Length);
                Assert.AreEqual(car.Burning < 0f, there.Burning < 0f);
                // Otherwise two phones would go on telling each other about the same car.
                Assert.AreEqual(length, CarState.Pack(there, bytes));
                for (int i = 0; i < length; i++) Assert.AreEqual(sent[i], bytes[i], $"car {seed}, byte {i}");
                Assert.IsFalse(CarState.OtherDamage(sent, bytes, length));
            }
        }

        [Test]
        public void WrongBytes_AreNoCar()
        {
            Assert.IsFalse(CarState.Unpack(null, out _));
            Assert.IsFalse(CarState.Unpack(new byte[5], out _));
            Assert.IsFalse(CarState.Unpack(new byte[CarState.Plain + 3], out _));
        }
    }
}
