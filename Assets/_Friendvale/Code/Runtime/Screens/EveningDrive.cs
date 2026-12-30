using System.Collections.Generic;
using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The start screen's and the menu's film: two friends in a red car drive round the town in evening sun, the camera behind
    /// them. One lap over the flyover, the lane at the hill, Orchard Lane and Willow Lane, and round again. Only the way and the
    /// camera are here, as plain sums, so the game (MenuStage) and the pictures (EveningPictures) show the same.
    /// </summary>
    public sealed class EveningDrive
    {
        public const float Lens = 42f, Usual = 2412f / 1080f, Speed = 8.5f, FromX = 1017f;
        const float Lane = 1.8f, Corner = 7.5f, Step = 4f, InCorners = 4.5f;

        /// <summary>The middle of the roads of the lap, anticlockwise from the flyover's western foot.</summary>
        static readonly Vector2[] Roads =
        {
            new Vector2(880f, 884f), new Vector2(1168f, 884f), new Vector2(1215f, 890f), new Vector2(1250f, 925f), new Vector2(1262f, 985f), new Vector2(1262f, 1060f),
            new Vector2(1246f, 1120f), new Vector2(1214f, 1150f), new Vector2(1168f, 1158f), new Vector2(880f, 1158f)
        };

        public readonly Vector3[] Points;      // the lane, a little more than one lap
        public readonly float Lap, From;       // metres of one lap; where the film starts
        readonly float[] at;
        readonly List<Vector2> bends = new List<Vector2>();     // from and to, metres of the lap: the two tight ones

        public EveningDrive(MapData map)
        {
            var ring = Ring();
            // Even steps along it, once round and two hundred metres more, so that there always is road ahead.
            float all = 0f;
            for (int i = 0; i < ring.Count; i++) all += (ring[(i + 1) % ring.Count] - ring[i]).magnitude;
            Lap = all;
            int n = Mathf.RoundToInt(all / Step), more = Mathf.CeilToInt(200f / Step);
            float step = all / n;
            Points = new Vector3[n + more + 1];
            at = new float[Points.Length];
            int k = 0;
            float into = 0f;
            for (int i = 0; i < Points.Length; i++)
            {
                Vector2 a = ring[k % ring.Count], b = ring[(k + 1) % ring.Count];
                while (into > (b - a).magnitude) { into -= (b - a).magnitude; k++; a = ring[k % ring.Count]; b = ring[(k + 1) % ring.Count]; }
                var p = Vector2.Lerp(a, b, into / Mathf.Max(1e-4f, (b - a).magnitude));
                Points[i] = new Vector3(p.x, MapLayout.HeightAt(p.x, p.y) + Bridge(map, p), p.y);
                if (i > 0) at[i] = at[i - 1] + step;
                if (i > 0 && i < n && Points[i].z < 900f && Points[i - 1].x < FromX && Points[i].x >= FromX) From = at[i - 1] + (FromX - Points[i - 1].x) / Mathf.Max(0.01f, Points[i].x - Points[i - 1].x) * step;
                into += step;
            }
        }

        /// <summary>The lane as a ring with round corners.</summary>
        List<Vector2> Ring()
        {
            int n = Roads.Length;
            var ring = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Roads[(i + n - 1) % n], b = Roads[i], c = Roads[(i + 1) % n], one = (b - a).normalized, two = (c - b).normalized;
                Vector2 rightOne = new Vector2(one.y, -one.x), rightTwo = new Vector2(two.y, -two.x);
                float turn = Vector2.Angle(one, two) * Mathf.Deg2Rad;
                // Where the two lanes cross, and how far before that the bend begins.
                var cross = b + (rightOne + rightTwo).normalized * (Lane / Mathf.Cos(turn * 0.5f));
                float wide = turn > 1f ? Corner : 34f;
                float cut = Mathf.Min(wide * Mathf.Tan(turn * 0.5f), Mathf.Min((b - a).magnitude, (c - b).magnitude) * 0.49f);
                Vector2 begin = cross - one * cut, end = cross + two * cut;
                float r = cut / Mathf.Tan(turn * 0.5f);
                var middle = begin - rightOne * r;       // every bend goes left
                float before = 0f;
                for (int q = 0; q + 1 < ring.Count; q++) before += (ring[q + 1] - ring[q]).magnitude;
                if (ring.Count > 0) before += (begin - ring[ring.Count - 1]).magnitude;
                if (turn > 1f) bends.Add(new Vector2(before, before + turn * r));
                int parts = Mathf.Max(3, Mathf.CeilToInt(turn * r / 1.5f));
                for (int q = 0; q <= parts; q++)
                {
                    float t = turn * q / parts;
                    ring.Add(middle + rightOne * (r * Mathf.Cos(t)) + one * (r * Mathf.Sin(t)));
                }
                if ((ring[ring.Count - 1] - end).magnitude > 0.5f) throw new System.InvalidOperationException("The evening drive's bend " + i + " doesn't close");
            }
            return ring;
        }

        /// <summary>How high the flyover is above the ground here.</summary>
        static float Bridge(MapData map, Vector2 p)
        {
            foreach (var road in map.roads)
            {
                if (!road.built || road.kind != "flyover") continue;
                for (int i = 0; i + 1 < road.points.Length; i++)
                {
                    var a = road.points[i]; var b = road.points[i + 1];
                    if (Mathf.Abs(p.y - a.z) > road.width * 0.5f || p.x < Mathf.Min(a.x, b.x) || p.x > Mathf.Max(a.x, b.x)) continue;
                    return Mathf.Lerp(a.h, b.h, (p.x - a.x) / (b.x - a.x));
                }
            }
            return 0f;
        }

        /// <summary>The lane after so many metres of the lap; before 0 and after the end it goes round.</summary>
        public Vector3 Along(float metres)
        {
            metres = Mathf.Repeat(metres, Lap);
            float step = at[1];
            int i = Mathf.Min((int)(metres / step), Points.Length - 2);
            return Vector3.Lerp(Points[i], Points[i + 1], metres / step - i);
        }

        /// <summary>One moment of the drive: it pulls away softly, slows down for the two tight bends and speeds up again.</summary>
        public void Go(ref float metres, ref float speed, float seconds, float dt)
        {
            const float wait = 0.25f, up = 4.2f;
            float u = Mathf.Clamp01((seconds - wait) / up), want = Speed * u * u * (3f - 2f * u);
            foreach (var bend in bends)
            {
                float to = Mathf.Repeat(bend.x - metres, Lap), into = Mathf.Repeat(metres - bend.x, Lap);
                if (into < bend.y - bend.x) want = Mathf.Min(want, InCorners);
                else want = Mathf.Min(want, Mathf.Sqrt(InCorners * InCorners + 2f * 1.4f * to));
            }
            speed = want < speed ? Mathf.Max(want, speed - 2.5f * dt) : Mathf.Min(want, speed + 3.2f * dt);
            metres = Mathf.Repeat(metres + speed * dt, Lap);
        }

        /// <summary>1 in a tight bend, falling softly to 0 fourteen metres before and after it.</summary>
        float InBend(float metres)
        {
            float most = 0f;
            foreach (var bend in bends)
            {
                float half = (bend.y - bend.x) * 0.5f, off = Mathf.Abs(Mathf.Repeat(metres - bend.x - half + Lap * 0.5f, Lap) - Lap * 0.5f) - half;
                float t = Mathf.Clamp01(1f - off / 14f);
                most = Mathf.Max(most, t * t * (3f - 2f * t));
            }
            return most;
        }

        /// <summary>
        /// The lens for a screen of this shape. Long screens show the start picture cut at the top and bottom, so the film is
        /// taken just as tight and fits under it.
        /// </summary>
        public static float LensFor(float aspect) => aspect <= Usual ? Lens : 2f * Mathf.Atan(Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad) * Usual / aspect) * Mathf.Rad2Deg;

        /// <summary>
        /// Where the camera is and looks. `metres` is the car's rear axle on the lap, `near` 0 is the start picture and 1 the menu,
        /// `room` 1 when a sheet covers the left, `seconds` moves it a little like a hand would.
        /// </summary>
        public void Camera(Car car, float metres, float near, float room, float seconds, float width, float height, out Vector3 eye, out Quaternion look, out float lens)
        {
            float aspect = width / Mathf.Max(1f, height), sway = near * Mathf.Clamp01(seconds * 0.1f);
            lens = LensFor(aspect);
            float back = Mathf.Lerp(11.5f, 6.4f + 0.9f * Mathf.Sin(seconds * 0.11f) * sway, near), side = Mathf.Lerp(3.2f, 2.7f + 0.25f * Mathf.Sin(seconds * 0.17f) * sway, near);
            float up = Mathf.Lerp(1.9f, 1.05f + 0.14f * Mathf.Sin(seconds * 0.13f) * sway, near);
            // Behind the car on the lane itself, so that it swings after it through the bends and never leaves the road: in the
            // tight ones, where street signs stand at the inner corner, it stays right behind.
            float behind = metres - car.Model.Axles.w - back;
            side *= 1f - 0.75f * InBend(behind);
            Vector3 a = Along(behind - 2.5f), b = Along(behind + 2.5f), p = Along(behind), way = b - a;
            way.y = 0f;
            way.Normalize();
            p.y = (a.y + b.y + p.y + Along(behind - 5f).y + Along(behind + 5f).y) * 0.2f;
            eye = p - new Vector3(way.z, 0f, -way.x) * side + Vector3.up * up;

            // The car stays at one place of the picture: so many degrees right of the middle, or in what a sheet leaves free.
            var to = car.transform.position + Vector3.up * 1.05f - eye;
            float half = Mathf.Atan(Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg, k = Mathf.Min(height / 1080f, width / 1800f), wide = width / k, tall = height / k;
            float free = Mathf.Atan((ClothesShot.Free(wide, tall, out _) - wide * 0.5f) / (tall * 0.5f / Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad))) * Mathf.Rad2Deg;
            float menu = Mathf.Min(22f, half * 0.55f), right = Mathf.Lerp(Mathf.Lerp(13.8f, menu, near), Mathf.Max(menu, free), room);
            float turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - right, flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
            look = Quaternion.Euler(-Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg - Mathf.Lerp(7.6f, 3.2f, near), turn, 0f);
        }

        /// <summary>The red coupe.</summary>
        public static CarKind Kind => CarKinds.Find("coupe");

        /// <summary>The drive for this car. Its line knows how high the flyover is.</summary>
        public CarScene Drive(Car car) => new CarScene(car, Points, true);
    }
}
