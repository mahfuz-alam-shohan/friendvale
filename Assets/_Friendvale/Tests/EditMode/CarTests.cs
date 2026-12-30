using System.IO;
using Friendvale.Cars;
using Friendvale.People;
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
            int[] most = { 12100, 3400, 1500, 700 };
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
        public void EverybodyFits_WithBothHandsOnTheWheel()
        {
            foreach (var kind in CarKinds.All)
            {
                Assert.AreEqual(kind.seats.Length, kind.leans.Length, kind.id);
                Assert.AreEqual(kind.seats.Length, kind.roofs.Length, kind.id);
                var car = new GameObject("Car").AddComponent<Car>();
                car.Show(kind, Color.white);
                foreach (string sex in new[] { "m", "f" })
                    foreach (float steer in new[] { -30f, 0f, 30f })
                    {
                        car.Steer = steer;
                        var bones = Wardrobe.Skeleton(sex);
                        var body = new SeatedBody();
                        body.Make(bones, car.Seat(0));
                        var wheel = new Vector3(car.Model.Column.x, car.Model.Column.y, car.Model.Column.z);
                        foreach (int hand in new[] { Bone.FingersL, Bone.FingersR })
                        {
                            var at = new Vector3(body.At[hand].X, body.At[hand].Y, body.At[hand].Z);
                            Assert.AreEqual(0.185f, Vector3.Distance(at, wheel), 0.05f, $"{kind.id}, {sex}, steering {steer}: a hand is off the wheel");
                        }
                        Assert.Less(body.At[Bone.EyeL].Y + 0.12f, kind.roofs[0] + 0.03f, $"{kind.id}, {sex}: the head goes through the roof");
                        // Bones keep their length on the way in.
                        body.StandsHere(bones, Straight(), (Vec[])bones.Rest.Clone());
                        for (float t = 0f; t <= 1f; t += 0.25f)
                        {
                            body.Make(bones, car.Seat(0), t);
                            for (int i = 1; i < Bone.Count; i++) Assert.AreEqual(bones.Offset[i].Length, (body.At[i] - body.At[bones.Parent[i]]).Length, 0.004f, $"{kind.id}: bone {i} at {t}");
                        }
                    }
                Object.DestroyImmediate(car.gameObject);
            }
        }

        /// <summary>Each person's pose must be on their own renderer: on the material, two who sit side by side were drawn in the same seat.</summary>
        [Test]
        public void TwoInOneCar_SitSideBySide()
        {
            var car = new GameObject("Car").AddComponent<Car>();
            var driver = new GameObject("Driver").AddComponent<Person>();
            var friend = new GameObject("Friend").AddComponent<Person>();
            try
            {
                var kind = CarKinds.All[0];
                car.Show(kind, Color.white);
                driver.Wear(new Look("m", "m03", "red_henley", "indigo_jeans"));
                friend.Wear(new Look("m", "m03", "red_henley", "indigo_jeans"));
                car.Hold(driver, 0);
                car.Hold(friend, 1);
                foreach (bool shadow in new[] { false, true })
                    Assert.AreEqual(kind.seats[1].x - kind.seats[0].x, Hips(friend, shadow) - Hips(driver, shadow), 0.02f, shadow ? "The shadows" : "The bodies");
            }
            finally { foreach (var o in new Component[] { driver, friend, car }) Object.DestroyImmediate(o.gameObject); }

            static float Hips(Person p, bool shadow)
            {
                var props = new MaterialPropertyBlock();
                (shadow ? p.transform.Find("Shadow").GetComponent<Renderer>() : p.Body).GetPropertyBlock(props);
                var rows = props.GetVectorArray("_Bones");
                Assert.IsNotNull(rows, "The pose isn't on the renderer");
                return rows[Bone.Hips * 3].w;
            }
        }

        static Turn[] Straight()
        {
            var t = new Turn[Bone.Count];
            for (int i = 0; i < t.Length; i++) t[i] = Turn.None;
            return t;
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
            Assert.Less(CarBody.MostSteer(30f, 3f), 6f);
        }

        [Test]
        public void Look_PacksIntoEightBytes_AndWaterTakesDustFromBelow()
        {
            foreach (var f in CarKinds.Finishes)
            {
                var a = new CarLook(f.id, new Color32(27, 63, 120, 255), 0.6f, 0.4f) { dustTop = 0.2f };
                var b = CarLook.Unpack(a.Pack());
                Assert.AreEqual(f.id, b.finish); Assert.AreEqual(a.colour, b.colour);
                Assert.AreEqual(0.6f, b.dust, 0.003f); Assert.AreEqual(0.2f, b.dustTop, 0.003f); Assert.AreEqual(0.4f, b.fuel, 0.003f);
            }
            var car = new CarLook("matt", Color.red, 1f);
            car.Water(0.5f, 1f);
            Assert.Less(car.dust, 0.12f, "Shallow water washes wheels and doors");
            Assert.AreEqual(1f, car.dustTop, "but doesn't reach the roof");
            car.Water(3f, 1f);
            Assert.AreEqual(0f, car.dustTop); Assert.AreEqual(1f, car.wetTop);
            for (int i = 0; i < 130; i++) car.Dry(1f, 0f);
            Assert.AreEqual(0f, car.wet); Assert.AreEqual(0f, car.wetTop);
        }

        [Test]
        public void Look_CarriesOtherWheels()
        {
            foreach (var k in CarKinds.All)
            {
                var a = new CarLook("satin", new Color32(27, 63, 120, 255), 0.3f, 0.7f) { rims = k.id };
                var b = CarLook.Unpack(a.Pack());
                Assert.AreEqual(k.id, b.rims); Assert.AreEqual("satin", b.finish);
            }
        }

        [Test]
        public void Crashes_HurtAsMuchAsTheyAreFast_AndTheGarageMendsAll()
        {
            var m = CarModel.Get(CarKinds.Find("sedan").file);
            CarHurt At(float kmh)
            {
                var h = new CarHurt();
                h.Take(new Vector3(0.5f, 0.5f, m.Box.max.z), new Vector3(0f, 0f, -1f), kmh / 3.6f, 0.5f, m.Box.extents, m.Axles, 0.5f);
                return h;
            }
            Assert.IsTrue(At(10f).Whole, "A push while parking leaves nothing");
            Assert.IsFalse(At(30f).Wreck);
            Assert.Greater(At(50f).Part(0), At(30f).Part(0));
            Assert.IsTrue(At(100f).Wreck, "A crash at 100 ends the drive");
            Assert.IsTrue(At(100f).Lost(Friendvale.Cars.Sheet.Front), "and the bumper lies on the road");
            var worst = At(100f); worst.burnt = 1f;
            for (int i = 0; i < 5; i++) { Assert.Greater(worst.Part(i), 0f); }
            for (int i = 0; i < 5; i++) worst.Mend(i);
            for (int i = 0; i < 5; i++) Assert.AreEqual(0f, worst.Part(i), "part " + i);
            Assert.IsTrue(worst.Whole);
        }

        [Test]
        public void BentCars_StayInsideTheirShare()
        {
            foreach (var kind in CarKinds.All)
            {
                var m = CarModel.Get(kind.file);
                var h = new CarHurt();
                h.Take(new Vector3(0.5f, 0.5f, m.Box.max.z), new Vector3(0.1f, 0f, -1f), 22f, 0.6f, m.Box.extents, m.Axles, 0.6f);
                var making = CarShape.Begin(kind, h, null);
                CarShape s;
                while ((s = making.Ready()) == null) System.Threading.Thread.Sleep(2);
                Assert.IsTrue(s.Hurt);
                Assert.Less(s.Meshes[0].GetIndexCount(0) / 3, 18000, kind.id);
                Assert.Less(s.Meshes[s.Meshes.Length - 1].GetIndexCount(0) / 3, 1200, kind.id);
            }
        }

        [Test]
        public void Places_FitTheirShares()
        {
            foreach (var (name, most) in new[] { ("garage", 36000), ("carwash", 36000), ("petrol", 36000), ("petrol_out", 30000), ("carwash_out", 12000) })
            {
                var f = Friendvale.Places.PlaceFile.Now(name);
                long tris = 0;
                foreach (var p in f.Pieces.Values) tris += p.GetIndexCount(0) / 3;
                Debug.Log($"[Friendvale] Place {name}: {f.Pieces.Count} pieces, {tris} triangles, {f.Solids.Length} solid boxes.");
                Assert.LessOrEqual(tris, most, name);
                f.Away();
            }
            Assert.GreaterOrEqual(CarKinds.Paints.Length, 20);
        }

        [Test]
        public void EveryCar_HasItsFinish_AndTheTownHasThemAll()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var k in CarKinds.All) Assert.AreEqual("matt", CarKinds.Finish(k.finish).id, k.id);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Resources.Load<TextAsset>("Cars/parked").text, "\"finish\": \"(\\w+)\"")) seen.Add(m.Groups[1].Value);
            foreach (var f in CarKinds.Finishes) Assert.IsTrue(seen.Contains(f.id), f.id);
        }
    }
}
