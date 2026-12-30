using Friendvale.EditorTools;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    public class FootingsTests
    {
        static readonly int Side = (int)MapLayout.CellSize;

        static Color32[] Lawn()
        {
            var a = new Color32[Side * Side];
            for (int i = 0; i < a.Length; i++) a[i] = new Color32(255, 0, 0, 128);
            return a;
        }

        [Test]
        public void ATrunk_StandsInBareShadedEarth_AndTheLawnRoundItStaysGreen()
        {
            var feet = new Footings();
            float x = 3f * Side + 40.5f, z = 4f * Side + 70.5f;
            feet.Tree(x, z, 0.3f);
            var map = feet.Stamp(Lawn(), Side, 3, 4, out int across);
            Assert.AreEqual(Side * Footings.Fine, across);
            Color32 At(float dx, float dz) => map[(int)((70.5f + dz) * Footings.Fine) * across + (int)((40.5f + dx) * Footings.Fine)];
            Assert.Greater(At(0f, 0f).g, 200, "bare earth at the trunk");
            Assert.Less(At(0f, 0f).a, 60, "hardly any light there");
            Assert.AreEqual(255, At(6f, 0f).r, "grass six metres away");
            Assert.AreEqual(0, At(6f, 0f).g);
        }

        [Test]
        public void ACellWithNothingOnIt_KeepsItsSmallMap()
        {
            var feet = new Footings();
            feet.Tree(20f, 20f, 0.3f);
            var lawn = Lawn();
            Assert.AreSame(lawn, feet.Stamp(lawn, Side, 5, 5, out int across));
            Assert.AreEqual(Side, across);
        }

        [Test]
        public void AMarkOnTheLineBetweenTwoCells_IsTheSameOnBothSides()
        {
            var feet = new Footings();
            feet.Tree(4f * Side, 2f * Side + 64f, 0.34f);
            var west = feet.Stamp(Lawn(), Side, 3, 2, out int across);
            var east = feet.Stamp(Lawn(), Side, 4, 2, out _);
            int row = 64 * Footings.Fine;
            Assert.AreEqual(west[row * across + across - 1].g, east[row * across].g, 40);
        }

        [Test]
        public void ShadeOnPaving_FacesUp_AndEndsWithTheSurfacesOwnShade()
        {
            var m = new MeshBatch();
            Footings.Under(m, Vector3.zero, 30f, Vector3.zero, 0.8f, 0.3f, 0.3f, Surface.Paving, 0.3f, 1f);
            Footings.Disc(m, new Vector3(5f, 0f, 0f), new Vector3(1f, 0.02f, 0f), 0.5f, 0.77f, 1.9f, Surface.Lawn, 0.2f, 0.9f, 7);
            for (int i = 0; i < m.tri.Count; i += 3)
            {
                Vector3 a = m.pos[m.tri[i]], b = m.pos[m.tri[i + 1]], c = m.pos[m.tri[i + 2]];
                Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, "a face looks down");
            }
            Assert.AreEqual(255, m.col[4].a);
            Assert.AreEqual(229, m.col[m.col.Count - 1].a, 1);
        }
    }
}
