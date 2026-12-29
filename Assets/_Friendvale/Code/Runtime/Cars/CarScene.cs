using System.Collections;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// Drives a car along a drawn line without weight or luck: for stories and later for traffic. The same line gives the same
    /// drive every time, so cameras can be set to it. Wheels turn, steer and follow the road; the body dips when braking.
    /// </summary>
    public sealed class CarScene
    {
        readonly Car car;
        readonly Vector3[] line;
        readonly float[] at;
        float speed, done, dip;

        public float Length => at[at.Length - 1];
        public float Done => done;
        public bool Arrived => done >= Length - 0.01f;

        /// <summary>The line goes through the points in soft curves; heights come from the ground, so they may be left 0 (`over` for a bridge: the points' own heights count).</summary>
        public CarScene(Car car, Vector3[] points, bool over = false)
        {
            this.car = car;
            int parts = Mathf.Max(2, (points.Length - 1) * 16 + 1);
            line = new Vector3[parts];
            at = new float[parts];
            for (int i = 0; i < parts; i++)
            {
                float t = i / 16f;
                int k = Mathf.Min((int)t, points.Length - 2);
                t -= k;
                Vector3 b = points[k], c = points[k + 1], a = k > 0 ? points[k - 1] : b * 2f - c, d = k + 2 < points.Length ? points[k + 2] : c * 2f - b;
                line[i] = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - 3f * c + d - a) * t * t * t);
                if (i > 0) at[i] = at[i - 1] + Flat(line[i] - line[i - 1]).magnitude;
            }
            bridge = over;
        }

        readonly bool bridge;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>The place and direction after so many metres.</summary>
        public Vector3 Along(float metres)
        {
            metres = Mathf.Clamp(metres, 0f, Length);
            int lo = 0, hi = at.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (at[m] <= metres) lo = m; else hi = m; }
            return Vector3.Lerp(line[lo], line[hi], Mathf.InverseLerp(at[lo], at[hi], metres));
        }

        /// <summary>One moment of the drive towards a speed in m/s. It slows down by itself for the end of the line.</summary>
        public void Step(float want, float dt)
        {
            float before = speed;
            float left = Length - done;
            want = Mathf.Min(want, Mathf.Sqrt(2f * 2.5f * Mathf.Max(0f, left)));
            speed = Mathf.MoveTowards(speed, want, (want < speed ? 4f : car.Kind.pull * 0.6f) * dt);
            done = Mathf.Min(Length, done + speed * dt);
            Set(done, dt, dt > 0f ? (speed - before) / dt : 0f);
        }

        /// <summary>Puts the car at a point of the line at once.</summary>
        public void Set(float metres, float dt = 0f, float push = 0f)
        {
            float moved = metres - done;
            done = metres;
            var axles = car.Model.Axles;
            float wheelBase = axles.z - axles.w;
            // The rear axle stays on the line, the front one ahead of it: the car turns as a real one does.
            Vector3 rear = Along(metres), front = Along(metres + wheelBase);
            if (metres + wheelBase > Length) front = rear + (Along(Length) - Along(Mathf.Max(0f, Length - 0.5f))).normalized * wheelBase;
            var way = Flat(front - rear).normalized;
            var next = Flat(Along(Mathf.Min(Length, metres + wheelBase + 1.5f)) - Along(Mathf.Min(Length - 0.2f, metres + wheelBase))).normalized;
            if (next.sqrMagnitude > 0.5f) car.Steer = Mathf.Clamp(Vector3.SignedAngle(way, next, Vector3.up) * 1.2f, -35f, 35f);
            var side = new Vector3(way.z, 0f, -way.x);
            float a = Height(rear), b = Height(rear + way * wheelBase), l = Height(rear + way * wheelBase * 0.5f - side * axles.x), r = Height(rear + way * wheelBase * 0.5f + side * axles.x);
            dip = dt > 0f ? Mathf.Lerp(dip, Mathf.Clamp(push * 0.28f, -1.6f, 1f), 1f - Mathf.Exp(-6f * dt)) : 0f;
            float pitch = Mathf.Atan2(a - b, wheelBase) * Mathf.Rad2Deg, roll = Mathf.Atan2(r - l, axles.x * 2f) * Mathf.Rad2Deg;
            var turned = Quaternion.LookRotation(way) * Quaternion.Euler(pitch - dip, 0f, roll);
            car.transform.SetPositionAndRotation(new Vector3(rear.x, a, rear.z) - turned * new Vector3(0f, 0f, axles.w), turned);
            car.FrontRoll += moved / car.Model.WheelRadius;
            car.RearRoll += moved / car.Model.WheelRadius;
            car.Braking = push < -1f;
        }

        float Height(Vector3 p)
        {
            float land = bridge ? p.y : MapLayout.HeightAt(p.x, p.z);
            return Physics.Raycast(new Vector3(p.x, land + 1.2f, p.z), Vector3.down, out var hit, 2.5f, ~(1 << CarBody.Layer), QueryTriggerInteraction.Ignore) ? hit.point.y : land;
        }

        /// <summary>The whole drive as a coroutine.</summary>
        public IEnumerator Drive(float want)
        {
            while (!Arrived) { Step(want, Time.deltaTime); yield return null; }
            Step(0f, Time.deltaTime);
        }
    }
}
