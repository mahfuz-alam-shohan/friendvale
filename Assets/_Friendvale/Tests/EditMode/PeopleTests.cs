using System.Collections.Generic;
using Friendvale.People;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>People: every line of the catalog can really be worn, and bodies move without sliding feet.</summary>
    public sealed class PeopleTests
    {
        static IEnumerable<Catalog.Item> All()
        {
            var c = Wardrobe.Catalog;
            foreach (var i in c.heads) yield return i;
            foreach (var i in c.tops) yield return i;
            foreach (var i in c.bottoms) yield return i;
        }

        [Test]
        public void EverythingInTheCatalogHasItsFiles()
        {
            var c = Wardrobe.Catalog;
            Assert.AreEqual(Bone.Count, c.bones.Length);
            foreach (var i in All())
            {
                bool head = System.Array.IndexOf(c.heads, i) >= 0;
                string sheet = head ? i.id : i.sheet, model = head ? i.id : i.id + "_" + i.sex;
                Assert.IsNotNull(Resources.Load<TextAsset>("People/Models/" + model), model);
                foreach (var end in new[] { "_color", "_surface" })
                {
                    var t = Resources.Load<Texture2D>("People/Sheets/" + sheet + end);
                    Assert.IsNotNull(t, sheet + end);
                    Assert.AreEqual(1024, t.width, sheet + end);
                }
                if (head && i.hair) Assert.IsNotNull(Resources.Load<Texture2D>("People/Sheets/" + sheet + "_hair"), sheet);
            }
        }

        [Test]
        public void ColourAndHairShareOneFormat()
        {
            var c = Resources.Load<Texture2D>("People/Sheets/f01_color");
            var h = Resources.Load<Texture2D>("People/Sheets/f01_hair");
            Assert.AreEqual(c.graphicsFormat, h.graphicsFormat);
            Assert.AreEqual(c.mipmapCount, h.mipmapCount);
        }

        [Test]
        public void AnyWishBecomesALookThatFits()
        {
            var c = Wardrobe.Catalog;
            var odd = c.Fit(new Look("f", "f03", "green_tee", "no such thing"));
            Assert.AreEqual("green_tee", odd.Top);
            Assert.AreEqual("sky_jeans", odd.Bottom);
            // A look saved before some clothes were swapped still becomes whole.
            var old = c.Fit(new Look("m", "m02", "panjabi", "white_salwar"));
            Assert.AreEqual(new Look("m", "m02", "denim_jacket", "light_jeans"), old);
            Assert.AreEqual(odd, Look.Read(odd.ToString()));
            var seen = new HashSet<Look>();
            for (int i = 1; i <= 8; i++) seen.Add(c.FromNumber(i));
            Assert.GreaterOrEqual(seen.Count, 7, "friends should not look alike");
        }

        [Test]
        public void APersonIsOneLightMeshAtEveryDistance()
        {
            var o = Wardrobe.GetNow(new Look("m", "m03", "red_henley", "indigo_jeans"), true);
            try
            {
                Assert.AreEqual(4, o.Meshes.Count);
                int[] most = { 9000, 4600, 2400, 1000 };
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(1, o.Meshes[i].subMeshCount);
                    Assert.LessOrEqual(o.Meshes[i].GetIndexCount(0) / 3, most[i], "triangles at distance " + i);
                }
                Assert.IsNotNull(Wardrobe.Shader);
            }
            finally { Wardrobe.Release(o); }
        }

        /// <summary>A slope down to flat ground at z = 4, and a kerb of 15 cm down at z = 9.</summary>
        sealed class Yard : IGround
        {
            public static float At(float z) => z < 4f ? (4f - z) * 0.25f + 0.15f : z < 9f ? 0.15f : 0f;
            public bool Under(float x, float y, float z, out float height, out Vec up)
            {
                height = At(z);
                up = z < 4f ? new Vec(0f, 1f, 0.25f).Unit : new Vec(0f, 1f, 0f);
                return true;
            }
        }

        /// <summary>A fist ends at the body it is meant for: not in the air beside it, and never inside.</summary>
        [Test]
        public void AFistMeetsTheBody([Values("m", "f")] string sex, [Values(0f, 0.7f, 1.4f)] float sways)
        {
            var wrong = new List<string>();
            foreach (var punch in Townsfolk.Punch.All)
            {
                var a = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), 7u);
                var b = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), 9u);
                float apart = punch.Arm - (sex == "f" ? 0.19f : 0f);
                b.Play(new StoryMove { Motion = b.Motions["guard"], Place = new Vec(0f, 0f, apart), Turn = Mathf.PI, Time = sways });
                var move = new StoryMove { Motion = a.Motions[punch.Move], FadeIn = 0.1f, Aim = punch.Aim };
                const float dt = 1f / 60f;
                // Both have their fists up already, as in the street; the blow comes out of that.
                a.Play(new StoryMove { Motion = a.Motions["guard"] });
                for (int i = 0; i < 40; i++)
                {
                    a.Step(dt, new MoveInput { OnGround = true });
                    b.Step(dt, new MoveInput { Place = new Vec(0f, 0f, apart), Turn = Mathf.PI, OnGround = true });
                }
                a.Play(move);
                float land = move.Motion.Land / move.Motion.Fps, met = float.MaxValue, deep = float.MaxValue;
                int hand = punch.Side >= 0f ? Bone.HandL : Bone.HandR;
                while (a.Story == move && move.Time < land + 0.3f)
                {
                    b.Step(dt, new MoveInput { Place = new Vec(0f, 0f, apart), Turn = Mathf.PI, OnGround = true });
                    a.Against = true;
                    a.FoeHips = b.ShownPlace + b.At[Bone.Hips];
                    a.FoeChest = b.ShownPlace + b.At[Bone.UpperChest];
                    a.FoeHead = b.ShownPlace + b.At[Bone.Head] + b.World[Bone.Head] * new Vec(0f, 0.08f, 0.01f);
                    punch.Strikes(a, move, land);
                    a.Step(dt, new MoveInput { OnGround = true });
                    for (int h = Bone.HandL; ; h = Bone.HandR)
                    {
                        var fist = a.ShownPlace + a.At[h + 2];
                        var up = a.FoeChest - a.FoeHips;
                        float u = Bend.Clamp01(Vec.Dot(fist - a.FoeHips, up) / Vec.Dot(up, up));
                        float off = Mathf.Min((fist - (a.FoeHips + up * u)).Length - 0.15f, (fist - a.FoeHead).Length - 0.125f);
                        deep = Mathf.Min(deep, off);
                        if (h == hand && Mathf.Abs(move.Time - land) < 0.05f) met = Mathf.Min(met, off);
                        if (h == Bone.HandR) break;
                    }
                }
                if (met > 0.12f || deep < -0.03f) wrong.Add($"{punch.Move}: {met * 100f:0} cm off as it lands, {-deep * 100f:0} cm inside");
            }
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        /// <summary>Fists are closed: the fingertips lie in the palm, not bent back over the hand.</summary>
        [Test]
        public void FistsAreClosed([Values("m", "f")] string sex)
        {
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), 3u);
            foreach (string name in new[] { "guard", "punch_left", "punch_right", "punch_low", "punch_wide", "punch_two" })
            {
                m.Play(new StoryMove { Motion = m.Motions[name] });
                for (int f = 0; f < 30; f++) m.Step(1f / 60f, new MoveInput { OnGround = true });
                for (int k = 0; k < 2; k++)
                {
                    int hand = k == 0 ? Bone.HandL : Bone.HandR;
                    float side = k == 0 ? 1f : -1f;
                    // Arms hang down and out at rest: the palm looks inwards and down, the last joint goes on the way of the fingers.
                    var on = (m.Skeleton.Rest[hand + 3] - m.Skeleton.Rest[hand + 2]).Unit * 0.035f;
                    var tip = m.World[hand].Back * (m.At[hand + 3] + m.World[hand + 3] * on - m.At[hand + 2]);
                    Assert.Greater(Vec.Dot(tip, new Vec(side * 0.8f, -0.6f, 0f)), 0.005f, $"{name}, {(k == 0 ? "left" : "right")} hand");
                }
            }
        }

        /// <summary>A face that stares: eyes fixed in the head, or lids that never come down. Eyes hop, people blink, and the body doesn't stand like a post.</summary>
        [Test]
        public void NobodyStares([Values("m", "f")] string sex)
        {
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), 5u) { Ground = new Yard() };
            const float dt = 1f / 30f;
            int blinks = 0, hops = 0, moved = 0, frames = 60 * 30;
            bool shut = false;
            var lastEye = m.World[Bone.EyeL];
            var start = m.At[Bone.HandL];
            for (int f = 0; f < frames; f++)
            {
                m.Step(dt, new MoveInput { Place = new Vec(0f, Yard.At(20f), 20f), OnGround = true });
                var up = m.World[Bone.Head].Back * (m.At[Bone.LidL] - m.At[Bone.Head]);
                if (f == 0) start = m.At[Bone.HandL];
                float down = m.Skeleton.Rest[Bone.LidL].Y - m.Skeleton.Rest[Bone.Head].Y - up.Y;
                if (down > 0.008f && !shut) blinks++;
                shut = down > 0.008f || shut && down > 0.005f;
                var ahead = m.World[Bone.EyeL] * new Vec(0f, 0f, 1f);
                if ((ahead - lastEye * new Vec(0f, 0f, 1f)).Length > 0.05f) hops++;
                lastEye = m.World[Bone.EyeL];
                if ((m.At[Bone.HandL] - start).Length > 0.06f || (m.At[Bone.HandR] - m.At[Bone.HandL]).Length < 0.3f) moved++;
            }
            Assert.That(blinks, Is.InRange(10, 34), "blinks in a minute");
            Assert.Greater(hops, 15, "hops of the eyes in a minute");
            Assert.Greater(moved, frames / 6, "frames in another stance than the first");
        }

        /// <summary>Six people close together: never two with their hands on their hips, their arms folded or a hand at the head, and yet nobody goes without.</summary>
        [Test]
        public void NeighboursStandDifferently()
        {
            var all = new Mover[6];
            var seen = new int[4];
            for (int i = 0; i < all.Length; i++)
            {
                int me = i;
                string sex = i % 2 == 0 ? "m" : "f";
                all[i] = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), (uint)(i * 7919 + 17)) { Ground = new Yard() };
                all[i].Taken = s => { for (int k = 0; k < all.Length; k++) if (k != me && all[k] != null && all[k].Stance == s) return true; return false; };
            }
            for (int f = 0; f < 90 * 30; f++)
            {
                for (int i = 0; i < all.Length; i++) all[i].Step(1f / 30f, new MoveInput { Place = new Vec(i, Yard.At(20f), 20f), OnGround = true });
                for (int s = 1; s < 4; s++)
                {
                    int n = 0;
                    foreach (var m in all) if (m.Stance == s) n++;
                    if (f > 0) Assert.LessOrEqual(n, 1, "people who stand in way " + s);
                    seen[s] += n;
                }
            }
            for (int s = 1; s < 4; s++) Assert.Greater(seen[s], 300, "frames in which somebody stands in way " + s);
        }

        /// <summary>Whatever the recorded movement does with the head: who greets somebody has them before the eyes, but for short glances aside.</summary>
        [Test]
        public void EyesMeetWhoeverComesNear([Values(1, 2, 3, 4, 5, 6)] int number, [Values(-0.7f, 0f, 0.7f)] float aside)
        {
            string sex = (number & 1) == 0 ? "m" : "f";
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), (uint)number * 13u) { Ground = new Yard(), Fine = true };
            const float dt = 1f / 30f;
            int met = 0, all = 0, first = 0;
            for (int f = 0; f < 1500; f++)
            {
                var other = new Vec(aside, Yard.At(20f) + 1.6f, 21.8f);
                bool near = f % 300 >= 150;
                m.Step(dt, new MoveInput { Place = new Vec(0f, Yard.At(20f), 20f), OnGround = true, LookAt = near ? other : (Vec?)null });
                if (f % 300 < 180) continue;      // a second to turn to them
                var eye = m.World[Bone.EyeL] * new Vec(0f, 0f, 1f);
                var to = other - m.ShownPlace - m.At[Bone.EyeL];
                float off = Bend.Wrap((float)(System.Math.Atan2(eye.X, eye.Z) - System.Math.Atan2(to.X, to.Z)));
                all++;
                if (System.Math.Abs(off) < 0.14f) { met++; if (f % 300 < 190) first++; }
            }
            Assert.Greater(met, all * 0.6f, $"looked at them {met} of {all}");
            Assert.GreaterOrEqual(first, 40, $"right after they came: {first} of 50 (a hand at the face may miss one of five)");
        }

        /// <summary>Somebody comes near: about every second one smiles, not all in the same moment, and lets go again. An angry face stays angry.</summary>
        [Test]
        public void SomeSmileAtSomebodyWhoComesNear()
        {
            const float dt = 1f / 30f;
            const int people = 40;
            int smiled = 0, most = 0;
            var smiling = new int[420];
            for (int n = 0; n < people; n++)
            {
                var m = new Mover(Wardrobe.Skeleton("f"), Wardrobe.Motions("f"), (uint)(n * 7 + 3)) { Ground = new Yard() };
                float met = -1f, last = 0f;
                int held = 0;
                for (int f = 0; f < 420; f++)
                {
                    bool near = f >= 150 && f < 360;
                    m.Mood = f >= 370 ? -1f : 0f;
                    m.Step(dt, new MoveInput { Place = new Vec(0f, Yard.At(20f), 20f), OnGround = true, LookAt = near ? new Vec(0.4f, Yard.At(20f) + 1.6f, 22f) : (Vec?)null });
                    float s = m.Face.Smile;
                    if (f < 150) Assert.Less(s, 0.25f, $"person {n} grins alone");
                    if (near) met = System.Math.Max(met, s);
                    if (s > 0.4f) { smiling[f]++; held++; }
                    Assert.Less(System.Math.Abs(s - last), 0.17f, $"person {n}: a face doesn't snap");
                    last = s;
                }
                Assert.LessOrEqual(met, 1f);
                Assert.Less(held, 150, $"person {n}: a grin that stays");
                Assert.Less(last, -0.9f, $"person {n}: angry");
                if (met > 0.4f) smiled++;
            }
            foreach (int now in smiling) most = System.Math.Max(most, now);
            Assert.That(smiled, Is.InRange(people * 35 / 100, people * 75 / 100), "people who smile");
            Assert.Less(most, smiled, "all in the same moment");
        }

        [Test]
        public void EverybodyStandsUpright([Values(1, 2, 3, 4, 5, 6, 7, 8)] int number)
        {
            string sex = (number & 1) == 0 ? "m" : "f";
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), (uint)number * 7u) { Ground = new Yard() };
            const float dt = 1f / 30f;
            float x = 0f, z = 0f, way = 0f;
            // Off the slope and stop, a turn on the spot, down the kerb and stop, a turn while walking and stop, a run and stop.
            var plan = new (float seconds, float speed, float way)[] { (3.4f, 1.5f, 0f), (12f, 0f, 0f), (4f, 0f, 90f), (4f, 0f, 0f), (4f, 1.4f, 0f), (12f, 0f, 0f), (1.5f, 1.5f, 0f), (1.5f, 1.5f, 90f), (6f, 0f, 90f), (2f, 4.6f, 90f), (30f, 0f, 90f) };
            foreach (var part in plan)
            {
                float still = 0f;
                for (float t = 0f; t < part.seconds; t += dt)
                {
                    way = Mathf.MoveTowards(way, part.way, 400f * dt);
                    x += Mathf.Sin(way * Mathf.Deg2Rad) * part.speed * dt;
                    z += Mathf.Cos(way * Mathf.Deg2Rad) * part.speed * dt;
                    m.Step(dt, new MoveInput { Place = new Vec(x, Yard.At(z), z), Turn = way * Mathf.Deg2Rad, OnGround = true });
                    still = part.speed == 0f ? still + dt : 0f;
                    if (still < 2.4f) continue;     // time for the last steps and a turn on the spot
                    var feet = (m.At[Bone.FootL] + m.At[Bone.FootR]) * 0.5f;
                    string when = $"{sex}{number}, at {x:0.0} {z:0.0}, {still:0.0} s after stopping";
                    // The weight is on one leg, so that hip is a little higher; the shoulders stay level over the feet.
                    Assert.Less(Off(m.At[Bone.Neck] - feet), 5f, "body, " + when);
                    Assert.Less(Hang(m.At[Bone.ThighR] - m.At[Bone.ThighL]), 6f, "hips, " + when);
                    Assert.Less(Hang(m.At[Bone.ArmR] - m.At[Bone.ArmL]), 5f, "shoulders, " + when);
                }
            }
            float Off(Vec v) => Mathf.Atan2(v.Flat, v.Y) * Mathf.Rad2Deg;
            float Hang(Vec v) => Mathf.Abs(Mathf.Atan2(v.Y, v.Flat)) * Mathf.Rad2Deg;
        }

        /// <summary>Three people waiting beside each other: not all with the weight on the same leg, and not all in the same pose.</summary>
        [Test]
        public void PeopleDontStandAlike()
        {
            int left = 0, alike = 0;
            const int people = 24;
            Vec last = default;
            for (int n = 1; n <= people; n++)
            {
                var m = new Mover(Wardrobe.Skeleton("m"), Wardrobe.Motions("m"), (uint)n * 31u) { Ground = new Yard() };
                for (int f = 0; f < 10; f++) m.Step(1f / 30f, new MoveInput { Place = new Vec(0f, Yard.At(20f), 20f), OnGround = true });
                if (m.At[Bone.ThighL].Y > m.At[Bone.ThighR].Y) left++;
                var hands = m.At[Bone.HandL] + m.At[Bone.HandR];
                if (n > 1 && (hands - last).Length < 0.03f) alike++;
                last = hands;
            }
            Assert.That(left, Is.InRange(5, people - 5), "weight on the left leg");
            Assert.Less(alike, people / 3, "neighbours in one pose");
        }

        /// <summary>Walking off in the middle of a small move: the hands go on from where they are.</summary>
        [Test]
        public void HandsDontSnapWhenTheyWalkOff([Values(1, 2, 3, 4, 5, 6, 7, 8)] int number)
        {
            string sex = (number & 1) == 0 ? "m" : "f";
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), (uint)number * 7u) { Ground = new Yard() };
            const float dt = 1f / 60f;
            float z = 20f, worst = 0f;
            Vec l = default, r = default;
            for (int f = 0; f < 900; f++)
            {
                bool off = f % 300 >= 200;
                if (off) z += 1.4f * dt;
                m.Step(dt, new MoveInput { Place = new Vec(0f, Yard.At(z), z), OnGround = true });
                if (f > 0) worst = Mathf.Max(worst, Mathf.Max((m.At[Bone.HandL] - l).Length, (m.At[Bone.HandR] - r).Length) / dt);
                l = m.At[Bone.HandL];
                r = m.At[Bone.HandR];
            }
            Assert.Less(worst, 5.5f, "a hand's fastest move beside the body (m/s)");
        }

        [Test]
        public void ComingNearerLegsStayWhereTheyBelong([Values(0f, 1.4f, 4.6f)] float speed)
        {
            // Far away nobody's feet are fitted to the ground. Once they are again, they begin where the feet are then.
            var m = new Mover(Wardrobe.Skeleton("m"), Wardrobe.Motions("m"), 5) { Fine = false };
            for (int i = 0; i < 180; i++)
            {
                if (i == 60) m.Fine = true;
                if (i == 100) m.Fine = false;
                if (i == 140) m.Fine = true;
                m.Step(1f / 30f, new MoveInput { Place = new Vec(900f, 3f, 700f + speed * i / 30f), OnGround = true });
                foreach (int foot in new[] { Bone.FootL, Bone.FootR })
                {
                    var side = m.At[foot] - m.At[Bone.Hips];
                    Assert.Less(Mathf.Abs(side.X), 0.45f, "frame " + i);
                    Assert.Less(side.Y, -0.2f, "frame " + i);
                }
            }
        }

        [Test]
        public void FeetStayWhereTheyLand([Values("m", "f")] string sex, [Values(0.8f, 1.4f, 2.2f, 4.6f)] float speed)
        {
            var m = new Mover(Wardrobe.Skeleton(sex), Wardrobe.Motions(sex), 5);
            const float dt = 1f / 30f;
            Vec[] toes = new Vec[2], ankles = new Vec[2];
            var down = new bool[2];
            float worst = 0f, z = 0f;
            for (int i = 0; i < 300; i++)
            {
                z += speed * dt;
                m.Step(dt, new MoveInput { Place = new Vec(0f, 0f, z), OnGround = true });
                for (int f = 0; f < 2; f++)
                {
                    int foot = f == 0 ? Bone.FootL : Bone.FootR;
                    Vec ankle = m.ShownPlace + m.At[foot], toe = m.ShownPlace + m.At[foot + 1];
                    // A foot rolls from heel to toe: one of the two stands still.
                    if (i > 30 && m.IsDown(f) && down[f]) worst = Mathf.Max(worst, Mathf.Min((toe - toes[f]).Flat, (ankle - ankles[f]).Flat) / dt);
                    toes[f] = toe;
                    ankles[f] = ankle;
                    down[f] = m.IsDown(f);
                }
            }
            Assert.Less(worst, 0.15f, "a standing foot slid (m/s)");
        }
    }
}
