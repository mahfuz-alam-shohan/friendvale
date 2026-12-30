using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The built roads of the map as a network. Roads meet where they share a point at the same height;
    /// a road passing over another (a flyover) shares no point with it, so the two stay apart.
    /// Works out where each road must stop to leave room for a junction with rounded corners.
    /// </summary>
    public sealed class RoadNet
    {
        public sealed class Edge
        {
            public RoadData road;
            public List<Vector3> line = new List<Vector3>();   // centre line, on the road's surface
            public List<float> along = new List<float>();
            public Node from, to;
            public float trimFrom, trimTo;
            public float Half => road.width * 0.5f;
            public float Length => along[along.Count - 1];
            public bool Street => road.kind == "street";
            public bool Flyover => road.kind == "flyover";

            public Vector3 At(float s)
            {
                Find(s, out int i, out float t);
                return Vector3.Lerp(line[i], line[i + 1], t);
            }

            /// <summary>Direction of travel at s, level, one metre long.</summary>
            public Vector3 Dir(float s)
            {
                var a = At(Mathf.Max(0f, s - 0.6f)); var b = At(Mathf.Min(Length, s + 0.6f));
                var d = b - a; d.y = 0f;
                return d.normalized;
            }

            void Find(float s, out int i, out float t)
            {
                s = Mathf.Clamp(s, 0f, Length);
                i = 0;
                while (i < along.Count - 2 && along[i + 1] < s) i++;
                t = Mathf.Clamp01((s - along[i]) / Mathf.Max(1e-5f, along[i + 1] - along[i]));
            }
        }

        public sealed class Arm
        {
            public Edge edge;
            public bool atStart;
            public Vector2 dir;     // away from the junction
            public float angle;
            public float trim;
        }

        public sealed class Node
        {
            public Vector3 pos;
            public List<Arm> arms = new List<Arm>();
            public bool Junction => arms.Count > 2;
            /// <summary>Two streets that meet at a corner: the road goes round it, with no crossing.</summary>
            public bool Bend => arms.Count == 2 && arms[0].edge.Street && arms[1].edge.Street && !arms[0].edge.Flyover && !arms[1].edge.Flyover && Vector2.Dot(arms[0].dir, arms[1].dir) > -0.94f;
        }

        public readonly List<Edge> edges = new List<Edge>();
        public readonly List<Node> nodes = new List<Node>();

        public const float Lift = 0.04f;           // road surface above the ground
        public const float CornerRadius = 5.5f;

        public static RoadNet Build(MapData map)
        {
            var net = new RoadNet();
            var uses = new Dictionary<(int, int, int), int>();
            (int, int, int) Key(Point p) => (Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z), p.h > 1f ? 1 : 0);
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                foreach (var p in r.points) { uses.TryGetValue(Key(p), out int n); uses[Key(p)] = n + 1; }
            }
            var byKey = new Dictionary<(int, int, int), Node>();
            Node NodeAt(Point p)
            {
                if (byKey.TryGetValue(Key(p), out var n)) return n;
                n = new Node { pos = Surface(p.x, p.z, p.h) };
                byKey[Key(p)] = n;
                net.nodes.Add(n);
                return n;
            }

            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                int start = 0;
                for (int i = 1; i < r.points.Length; i++)
                {
                    bool last = i == r.points.Length - 1;
                    if (!last && uses[Key(r.points[i])] < 2) continue;
                    var e = new Edge { road = r, from = NodeAt(r.points[start]), to = NodeAt(r.points[i]) };
                    Trace(e, r.points, start, i);
                    net.edges.Add(e);
                    start = i;
                }
            }

            foreach (var e in net.edges)
            {
                AddArm(e, true);
                AddArm(e, false);
            }
            foreach (var n in net.nodes)
            {
                n.arms.Sort((p, q) => p.angle.CompareTo(q.angle));
                if (!n.Junction && !n.Bend) continue;
                for (int i = 0; i < n.arms.Count; i++)
                {
                    var a = n.arms[i]; var b = n.arms[(i + 1) % n.arms.Count];
                    if (Corner(a, b, out float ta, out float tb))
                    {
                        a.trim = Mathf.Max(a.trim, ta);
                        b.trim = Mathf.Max(b.trim, tb);
                    }
                }
                foreach (var a in n.arms)
                {
                    a.trim = Mathf.Clamp(a.trim, 1f, a.edge.Length * 0.45f);
                    if (a.atStart) a.edge.trimFrom = a.trim; else a.edge.trimTo = a.trim;
                }
            }
            return net;
        }

        static void AddArm(Edge e, bool atStart)
        {
            var d = atStart ? e.Dir(0f) : -e.Dir(e.Length);
            var node = atStart ? e.from : e.to;
            node.arms.Add(new Arm { edge = e, atStart = atStart, dir = new Vector2(d.x, d.z), angle = Mathf.Atan2(d.z, d.x) });
        }

        /// <summary>Where the rounded corner between two neighbouring arms touches each of them. False when they run straight on.</summary>
        public static bool Corner(Arm a, Arm b, out float alongA, out float alongB)
        {
            float turn = b.angle - a.angle;
            if (turn <= 0f) turn += Mathf.PI * 2f;
            alongA = alongB = 0f;
            if (turn > Mathf.PI - 0.25f) return false;
            // The left edge of a meets the right edge of b.
            var la = new Vector2(-a.dir.y, a.dir.x) * a.edge.Half;
            var rb = new Vector2(b.dir.y, -b.dir.x) * b.edge.Half;
            float cross = a.dir.x * b.dir.y - a.dir.y * b.dir.x;
            var d = rb - la;
            float t = (d.x * b.dir.y - d.y * b.dir.x) / cross;
            float u = (d.x * a.dir.y - d.y * a.dir.x) / cross;
            float extra = CornerRadius / Mathf.Tan(turn * 0.5f);
            alongA = t + extra;
            alongB = u + extra;
            return true;
        }

        public static Vector3 Surface(float x, float z, float h) => new Vector3(x, MapLayout.HeightAt(x, z) + h + Lift, z);

        /// <summary>A smooth line through the road's points: straight between two points, curved through more.</summary>
        static void Trace(Edge e, Point[] p, int from, int to)
        {
            Point P(int i) => p[Mathf.Clamp(i, 0, p.Length - 1)];
            for (int i = from; i < to; i++)
            {
                Point a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                float len = Mathf.Sqrt((c.x - b.x) * (c.x - b.x) + (c.z - b.z) * (c.z - b.z));
                bool straight = p.Length == 2;
                float h = Mathf.Max(b.h, c.h);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / (straight && h <= 0f ? 8f : 4f)));
                for (int s = i == from ? 0 : 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float x = straight ? Mathf.Lerp(b.x, c.x, t) : Spline(a.x, b.x, c.x, d.x, t);
                    float z = straight ? Mathf.Lerp(b.z, c.z, t) : Spline(a.z, b.z, c.z, d.z, t);
                    float y = Mathf.Lerp(b.h, c.h, t);
                    e.line.Add(Surface(x, z, y));
                }
            }
            e.along.Add(0f);
            for (int i = 1; i < e.line.Count; i++)
            {
                var d = e.line[i] - e.line[i - 1]; d.y = 0f;
                e.along.Add(e.along[i - 1] + d.magnitude);
            }
        }

        static float Spline(float a, float b, float c, float d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
        }
    }
}
