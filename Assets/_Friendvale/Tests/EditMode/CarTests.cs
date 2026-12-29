using System.IO;
using Friendvale.Cars;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>Holds the cars to their share of the phone (docs/speed-budget.md) and their papers in order.</summary>
    public class CarTests
    {
        [Test]
        public void EveryKind_KeepsItsShare()
        {
            int[] most = { 11600, 3400, 1500, 700 };
            foreach (var kind in CarKinds.All)
            {
                var m = CarModel.Get(kind.file);
                Assert.AreEqual(4, m.Meshes.Length, kind.id);
                for (int i = 0; i < 4; i++)
                {
                    long tris = 0;
                    for (int s = 0; s < m.Meshes[i].subMeshCount; s++) tris += m.Meshes[i].GetIndexCount(s) / 3;
                    Assert.LessOrEqual(tris, most[i], $"{kind.id}, version {i}");
                    Assert.LessOrEqual(m.Meshes[i].subMeshCount, i < 2 ? 2 : 1, $"{kind.id}: draws of version {i}");
                }
                Assert.IsNotNull(m.Sheet, kind.id + ": colour sheet");
                Assert.IsNotNull(m.Surface, kind.id + ": surface sheet");
                Assert.LessOrEqual(m.Sheet.width, 2048);
                Assert.Greater(m.Sheet.mipmapCount, 8, "Smaller versions for far away keep it from flickering");
            }
        }

        [Test]
        public void EveryKind_IsWhole()
        {
            foreach (var kind in CarKinds.All)
            {
                var m = CarModel.Get(kind.file);
                Assert.IsTrue(CarModel.Shader.isSupported);
                Assert.That(m.WheelRadius, Is.InRange(0.28f, 0.45f), kind.id);
                Assert.AreEqual(m.WheelRadius, m.Axles.y, 0.02f, kind.id + ": wheels stand on the ground");
                Assert.That(m.Box.size.z, Is.InRange(3.6f, 5.4f), kind.id);
                Assert.GreaterOrEqual(kind.colours.Length, 4);
                foreach (var seat in kind.seats) Assert.IsTrue(m.Box.Contains(seat), kind.id + ": a seat outside the car");
                Assert.Less(kind.seats[0].x, 0f, "Traffic keeps right, so the driver sits on the left");
            }
        }

        [Test]
        public void EveryKind_HasItsCreditLine()
        {
            string text = File.ReadAllText("Assets/_Friendvale/Art/Cars/LICENCES.md");
            foreach (var kind in CarKinds.All) StringAssert.Contains($"| {kind.id} | \"", text);
        }

        [Test]
        public void Steering_GetsCalmer_WithSpeed()
        {
            Assert.AreEqual(35f, CarBody.MostSteer(2f, 3f), 0.01f);
            Assert.Less(CarBody.MostSteer(30f, 3f), 4f);
        }
    }
}
