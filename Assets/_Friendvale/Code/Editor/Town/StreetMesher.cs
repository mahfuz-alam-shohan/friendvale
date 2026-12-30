using System;
using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Turns the road network into street surfaces: asphalt with its markings cut into it (nothing floats on
    /// top, so nothing flickers), kerbs, grass verges, pavements, rounded junction corners, zebra crossings,
    /// country roads with gravel edges, and flyovers with parapets, piers and solid ramps.
    /// Every face goes to the batch of the place it lies in; all of it shares the building material.
    /// </summary>
    public sealed class StreetMesher
    {
        // A town street from the kerb outwards, in metres.
        public const float KerbTop = 0.18f, VergeEnd = 1.75f, WalkEnd = 3.75f;
        public const float KerbHeight = 0.13f, WalkHeight = 0.15f;
        // A flyover from the kerb outwards.
        const float DeckWalkEnd = 1.75f, ParapetWidth = 0.24f, ParapetHeight = 0.95f, DeckDepth = 1.05f;
        const float SolidBelow = 2.5f;   // ramps lower than this are filled in

        static readonly Color32 Line = new Color32(222, 222, 216, 255);
        static readonly Color32 Kerb = new Color32(205, 203, 198, 255);
        static readonly Color32 Concrete = new Color32(196, 194, 188, 255);
        static readonly Color32 White = MeshBatch.White;
        public static readonly Color32 DrivePaint = new Color32(228, 222, 214, 255);

        readonly RoadNet net;
        readonly Func<Vector3, MeshBatch> batchAt;
        public Func<Vector3, MeshBatch> nearAt, farAt;      // for what only shows up close, and what stands for it far away

        public StreetMesher(RoadNet net, Func<Vector3, MeshBatch> batchAt)
        {
            this.net = net;
            this.batchAt = batchAt;
        }

        public void Build()
        {
            foreach (var e in net.edges)
            {
                if (e.Flyover) Flyover(e);
                else if (e.road.kind == "lane") Lane(e);
                else
                {
                    Carriage(e);
                    foreach (int side in new[] { -1, 1 })
                        Side(Lowered(e, side, e.trimFrom, e.Length - e.trimTo), e.Street, e.Street && aged(e.road) ? e.road.id * 7 + side + 2 : 0);
                }
            }
            foreach (var n in net.nodes) if (n.Junction || n.Bend) Junction(n);
        }

        // ---------------------------------------------------------------- lines along a road

        struct Step { public Vector3 p; public Vector3 outward; public float drop; }

        /// <summary>Is this road one where years have moved the kerbstones?</summary>
        public Func<Friendvale.World.Map.RoadData, bool> aged = r => false;

        /// <summary>A driveway meeting a street: the kerb and verge are lowered and paved there.</summary>
        public struct Driveway { public Vector3 at; public float half; }

        public readonly List<Driveway> driveways = new List<Driveway>();

        /// <summary>How far a point beside the road is from the pavement's outer edge (positive: further out), at the nearest street.</summary>
        public static float FromPavement(RoadNet net, Vector3 w)
        {
            float best = float.MaxValue;
            foreach (var e in net.edges)
                if (e.Street && !e.Flyover && Beside(e, w, out _, out float lateral))
                    best = Mathf.Abs(Mathf.Abs(lateral) - e.Half - WalkEnd) < Mathf.Abs(best) ? Mathf.Abs(lateral) - e.Half - WalkEnd : best;
            return best;
        }

        /// <summary>Where along an edge a point lies, and how far to its right.</summary>
        static bool Beside(RoadNet.Edge e, Vector3 w, out float along, out float lateral)
        {
            along = 0f; lateral = float.MaxValue;
            for (float s = 0f; s <= e.Length; s += 0.25f)
            {
                var d = w - e.At(s); d.y = 0f;
                if (Mathf.Abs(Vector3.Dot(d, e.Dir(s))) > 0.2f) continue;
                float x = Vector3.Dot(d, Right(e.Dir(s)));
                if (Mathf.Abs(x) < Mathf.Abs(lateral)) { lateral = x; along = s; }
            }
            return lateral < float.MaxValue;
        }

        static List<float> Stops(RoadNet.Edge e, float a, float b, float step)
        {
            var list = new List<float> { a };
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
            for (int i = 1; i <= n; i++) list.Add(a + (b - a) * i / n);
            return list;
        }

        static float StepOf(RoadNet.Edge e) => e.road.points.Length == 2 && !e.Flyover ? 10f : 4f;

        static Vector3 Right(Vector3 dir) => new Vector3(dir.z, 0f, -dir.x);

        static List<Step> Kerbline(RoadNet.Edge e, int side, float a, float b)
        {
            var list = new List<Step>();
            foreach (float s in Stops(e, a, b, StepOf(e)))
            {
                var o = Right(e.Dir(s)) * side;
                list.Add(new Step { p = e.At(s) + o * e.Half, outward = o });
            }
            return list;
        }

        /// <summary>The kerb line with its driveways: extra steps where the kerb goes down and comes up again.</summary>
        List<Step> Lowered(RoadNet.Edge e, int side, float a, float b)
        {
            if (!e.Street) return Kerbline(e, side, a, b);
            var stops = new List<(float s, float drop)>();
            foreach (float s in Stops(e, a, b, StepOf(e))) stops.Add((s, 0f));
            foreach (var d in driveways)
            {
                if (!Beside(e, d.at, out float s, out float lateral) || lateral * side <= 0f || Mathf.Abs(Mathf.Abs(lateral) - e.Half - WalkEnd) > 1.5f) continue;
                float outer = d.half + 0.7f;
                if (s - outer < a || s + outer > b) continue;
                stops.RemoveAll(x => Mathf.Abs(x.s - s) < outer + 0.3f && x.s > a + 0.01f && x.s < b - 0.01f);
                stops.Add((s - outer, 0f)); stops.Add((s - d.half, 1f)); stops.Add((s + d.half, 1f)); stops.Add((s + outer, 0f));
            }
            stops.Sort((x, y) => x.s.CompareTo(y.s));
            var list = new List<Step>();
            foreach (var (s, drop) in stops)
            {
                var o = Right(e.Dir(s)) * side;
                list.Add(new Step { p = e.At(s) + o * e.Half, outward = o, drop = drop });
            }
            return list;
        }

        // ---------------------------------------------------------------- the road surface

        void Carriage(RoadNet.Edge e)
        {
            float a = e.trimFrom, b = e.Length - e.trimTo;
            bool crossA = e.Street && e.from.Junction, crossB = e.Street && e.to.Junction;
            float half = e.Half;
            if (crossA) { Crossing(e, a, 1); a += 5f; }
            if (crossB) { Crossing(e, b, -1); b -= 5f; }
            if (b - a < 0.5f) return;

            // Across: edge line (country roads), lane, centre line, lane, edge line.
            const float c = 0.06f;
            var cuts = e.Street ? new[] { -half, -c, c, half } : new[] { -half, -half + 0.3f, -half + 0.42f, -c, c, half - 0.42f, half - 0.3f, half };
            int mid = cuts.Length / 2 - 1;
            // Along: dashes 3 m long with 4.5 m gaps, cut into the surface.
            var stops = new List<float> { a };
            var dash = new List<bool>();
            float s = a + 2f;
            float step = StepOf(e);
            void To(float x, bool painted)
            {
                float last = stops[stops.Count - 1];
                int n = Mathf.Max(1, Mathf.CeilToInt((x - last) / step));
                for (int i = 1; i <= n; i++) { stops.Add(last + (x - last) * i / n); dash.Add(painted); }
            }
            while (s + 3f < b - 1.5f) { To(s, false); To(s + 3f, true); s += 7.5f; }
            To(b, false);

            for (int i = 0; i + 1 < stops.Count; i++)
            {
                Vector3 p0 = e.At(stops[i]), p1 = e.At(stops[i + 1]);
                Vector3 r0 = Right(e.Dir(stops[i])), r1 = Right(e.Dir(stops[i + 1]));
                var batch = batchAt((p0 + p1) * 0.5f);
                for (int k = 0; k + 1 < cuts.Length; k++)
                {
                    bool line = k == mid ? dash[i] : !e.Street && (k == 1 || k == cuts.Length - 3);
                    float s0 = !line && k == 0 ? 0.72f : 1f, s1 = !line && k == cuts.Length - 2 ? 0.72f : 1f;
                    batch.Face(p0 + r0 * cuts[k], p0 + r0 * cuts[k + 1], p1 + r1 * cuts[k + 1], p1 + r1 * cuts[k], Vector3.up,
                        line ? Surface.Paint : Surface.Asphalt, line ? Line : White, 0f, s0, s1, s1, s0);
                }
            }
        }

        /// <summary>The last 5 m before a junction: a zebra crossing and a stop line. way 1: from the start inwards; -1 from the end.</summary>
        void Crossing(RoadNet.Edge e, float at, int way)
        {
            float half = e.Half;
            Vector3 P(float s, float x) { var d = e.Dir(at + s * way); return e.At(at + s * way) + Right(d) * x; }
            var batch = batchAt(P(2f, 0f));
            void Q(float s0, float s1, float x0, float x1, bool paint) =>
                batch.Quad(P(s0, x0), P(s0, x1), P(s1, x1), P(s1, x0), Vector3.up, paint ? Surface.Paint : Surface.Asphalt, paint ? Line : White);
            Q(0f, 0.6f, -half, half, false);
            int bars = Mathf.RoundToInt(half * 2f);
            for (int i = 0; i < bars; i++) Q(0.6f, 3.4f, -half + i, -half + i + 0.5f, false);
            for (int i = 0; i < bars; i++) Q(0.6f, 3.4f, -half + i + 0.5f, -half + i + 1f, true);
            Q(3.4f, 4.2f, -half, half, false);
            // Traffic keeps right: the stop line covers the half that drives towards the junction.
            float a = way == 1 ? -half : 0.06f, b = way == 1 ? -0.06f : half;
            Q(4.2f, 4.6f, a, b, true);
            Q(4.2f, 4.6f, way == 1 ? -0.06f : -half, way == 1 ? half : 0.06f, false);
            Q(4.6f, 5f, -half, half, false);
        }

        // ---------------------------------------------------------------- kerb, verge, pavement; or a gravel edge

        struct Band { public float d0, y0, d1, y1; public Surface s; public Color32 c; public float a0, a1; }

        static readonly Band[] StreetSide =
        {
            new Band { d0 = 0f, y0 = 0f, d1 = 0.02f, y1 = KerbHeight, s = Surface.Paving, c = Kerb, a0 = 0.6f, a1 = 1f },
            new Band { d0 = 0.02f, y0 = KerbHeight, d1 = KerbTop, y1 = KerbHeight, s = Surface.Paving, c = Kerb, a0 = 1f, a1 = 1f },
            new Band { d0 = KerbTop, y0 = KerbHeight, d1 = VergeEnd, y1 = WalkHeight, s = Surface.Lawn, c = White, a0 = 0.9f, a1 = 0.9f },
            new Band { d0 = VergeEnd, y0 = WalkHeight, d1 = WalkEnd, y1 = WalkHeight, s = Surface.Paving, c = White, a0 = 1f, a1 = 1f },
            new Band { d0 = WalkEnd, y0 = WalkHeight, d1 = WalkEnd + 0.05f, y1 = -0.1f, s = Surface.Paving, c = Kerb, a0 = 0.9f, a1 = 0.5f },
        };

        static readonly Band[] CountrySide =
        {
            new Band { d0 = 0f, y0 = 0f, d1 = 0.7f, y1 = -0.02f, s = Surface.Soil, c = new Color32(235, 222, 200, 255), a0 = 1f, a1 = 0.95f },
            new Band { d0 = 0.7f, y0 = -0.02f, d1 = 1.5f, y1 = -0.16f, s = Surface.Soil, c = new Color32(215, 205, 180, 255), a0 = 0.95f, a1 = 0.8f },
        };

        void Side(List<Step> line, bool street, int old = 0)
        {
            var bands = street ? StreetSide : CountrySide;
            for (int i = old > 0 ? 2 : 0; i < bands.Length; i++) Sweep(line, bands[i], batchAt);
            if (old <= 0) return;
            Stones(line, old);
            // The dark ground in the joints between them.
            var joint = new Color32(96, 88, 78, 255);
            Sweep(line, new Band { d0 = 0.035f, y0 = -0.02f, d1 = 0.045f, y1 = KerbHeight - 0.045f, s = Surface.Paving, c = joint, a0 = 0.4f, a1 = 0.5f }, nearAt);
            Sweep(line, new Band { d0 = 0.045f, y0 = KerbHeight - 0.045f, d1 = KerbTop + 0.05f, y1 = KerbHeight - 0.045f, s = Surface.Paving, c = joint, a0 = 0.5f, a1 = 0.5f }, nearAt);
            Sweep(line, bands[0], farAt); Sweep(line, bands[1], farAt);      // one straight kerb from afar
        }

        static float Chance(int a, int salt)
        {
            unchecked { uint h = (uint)(a * 374761393 + salt * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
        }

        /// <summary>
        /// Kerbstones a metre long that frost, roots and wheels have moved: one a little sunk, the next pushed up or tilted
        /// towards the road, a few chipped at the edge, each with its own weather and a dark joint between them.
        /// </summary>
        void Stones(List<Step> line, int seed)
        {
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Step p = line[i], q = line[i + 1];
                float len = (q.p - p.p).magnitude;
                int n = Mathf.Max(1, Mathf.RoundToInt(len));
                var along = (q.p - p.p) / Mathf.Max(0.01f, len);
                for (int k = 0; k < n; k++)
                {
                    int id = seed * 4093 + i * 131 + k;
                    float t0 = k / (float)n, t1 = (k + 1) / (float)n;
                    Vector3 o0 = Vector3.Lerp(p.outward, q.outward, t0), o1 = Vector3.Lerp(p.outward, q.outward, t1);
                    float d0 = Mathf.Lerp(p.drop, q.drop, t0), d1 = Mathf.Lerp(p.drop, q.drop, t1);
                    // Most stones lie almost right; one in six has really gone.
                    float bad = Chance(id, 5) < 0.17f ? 1f : 0.32f;
                    float up = (Chance(id, 1) - 0.62f) * 0.055f * bad, tip = (Chance(id, 2) - 0.5f) * 0.045f * bad, slide = (Chance(id, 3) - 0.6f) * 0.052f * bad, turn = (Chance(id, 4) - 0.5f) * 0.04f * bad;
                    float grey = 0.86f + 0.14f * Chance(id, 6);
                    var paint = new Color32((byte)(Kerb.r * grey), (byte)(Kerb.g * grey), (byte)(Kerb.b * (grey - 0.02f)), 255);
                    const float joint = 0.007f, back = KerbTop + 0.07f;
                    Vector3 A = Vector3.Lerp(p.p, q.p, t0) + along * joint, B = Vector3.Lerp(p.p, q.p, t1) - along * joint;
                    float hA = Mathf.Lerp(KerbHeight, 0.03f, d0) + (up + tip) * (1f - d0), hB = Mathf.Lerp(KerbHeight, 0.03f, d1) + (up - tip) * (1f - d1);
                    float sA = slide + turn, sB = slide - turn;
                    Vector3 fA = A + o0 * sA, fB = B + o1 * sB;                                   // the foot, at the road
                    Vector3 eA = A + o0 * (sA + 0.022f) + Vector3.up * hA, eB = B + o1 * (sB + 0.022f) + Vector3.up * hB;     // its upper edge
                    Vector3 bA = A + o0 * back + Vector3.up * hA, bB = B + o1 * back + Vector3.up * hB;                      // under the grass behind it
                    fA -= Vector3.up * 0.02f; fB -= Vector3.up * 0.02f;
                    var m = nearAt((A + B) * 0.5f);
                    var road = -(o0 + o1);
                    if (Chance(id, 7) < 0.13f)
                    {
                        // A corner knocked off by a wheel.
                        float c = 0.14f + 0.2f * Chance(id, 8);
                        Vector3 cut = Vector3.Lerp(eA, eB, c), low = Vector3.Lerp(eA, fA, 0.55f) + o0 * 0.004f, inn = eA + o0 * 0.05f;
                        m.Face(fA, fB, eB, cut, road + Vector3.up * 0.3f, Surface.Paving, paint, 0f, 0.55f, 0.55f, 1f, 0.95f);
                        m.Face(fA, cut, cut, low, road, Surface.Paving, paint, 0f, 0.55f, 0.9f, 0.9f, 0.7f);
                        m.Face(low, cut, inn, inn, road + Vector3.up, Surface.Paving, paint, 0f, 0.62f, 0.72f, 0.72f, 0.72f);
                        m.Face(cut, eB, bB, inn, Vector3.up, Surface.Paving, paint, 0f, 1f, 1f, 0.8f, 1f);
                        m.Face(inn, bB, bA, bA, Vector3.up, Surface.Paving, paint, 0f, 1f, 0.8f, 0.8f, 0.8f);
                    }
                    else
                    {
                        m.Face(fA, fB, eB, eA, road + Vector3.up * 0.3f, Surface.Paving, paint, 0f, 0.55f, 0.55f, 1f, 1f);
                        m.Face(eA, eB, bB, bA, Vector3.up, Surface.Paving, paint, 0f, 1f, 1f, 0.8f, 0.8f);
                    }
                    // The two ends of one that has moved, seen where the neighbour stands lower; dark, like the joint.
                    if (bad < 1f) continue;
                    m.Face(fA, eA, bA, bA - Vector3.up * 0.1f, -along, Surface.Paving, paint, 0f, 0.35f, 0.5f, 0.45f, 0.35f);
                    m.Face(fB, eB, bB, bB - Vector3.up * 0.1f, along, Surface.Paving, paint, 0f, 0.35f, 0.5f, 0.45f, 0.35f);
                }
            }
        }

        void Sweep(List<Step> line, Band b, Func<Vector3, MeshBatch> to)
        {
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Step p = line[i], q = line[i + 1];
                // At a driveway the kerb's top comes down almost to the road.
                Vector3 H(float y, float drop) => Vector3.up * (Mathf.Abs(y - KerbHeight) < 0.001f ? Mathf.Lerp(y, 0.03f, drop) : y);
                Vector3 a0 = p.p + p.outward * b.d0 + H(b.y0, p.drop), a1 = p.p + p.outward * b.d1 + H(b.y1, p.drop);
                Vector3 c0 = q.p + q.outward * b.d0 + H(b.y0, q.drop), c1 = q.p + q.outward * b.d1 + H(b.y1, q.drop);
                bool drive = p.drop > 0.5f && q.drop > 0.5f && b.s == Surface.Lawn;
                // The visible side: up for flat parts, towards the road for the kerb, away from it for the outer edge.
                var facing = Vector3.up + (b.y1 > b.y0 + 0.05f ? -p.outward : b.y1 < b.y0 - 0.05f ? p.outward : Vector3.zero);
                to((a0 + c1) * 0.5f).Face(a0, c0, c1, a1, facing, drive ? Surface.Paving : b.s, drive ? DrivePaint : b.c, 0f, b.a0, b.a0, b.a1, b.a1);
            }
        }

        // ---------------------------------------------------------------- junctions

        void Junction(RoadNet.Node n)
        {
            var rim = new List<Vector3>();
            for (int i = 0; i < n.arms.Count; i++)
            {
                var a = n.arms[i]; var b = n.arms[(i + 1) % n.arms.Count];
                var da = new Vector3(a.dir.x, 0f, a.dir.y); var db = new Vector3(b.dir.x, 0f, b.dir.y);
                var leftA = new Vector3(-da.z, 0f, da.x); var rightB = new Vector3(db.z, 0f, -db.x);
                Vector3 pa = EdgePoint(a, leftA), pb = EdgePoint(b, rightB);
                var line = new List<Step> { new Step { p = pa, outward = leftA } };
                if (RoadNet.Corner(a, b, out float ta, out float tb))
                {
                    var qa = n.pos + da * ta + leftA * a.edge.Half;
                    var qb = n.pos + db * tb + rightB * b.edge.Half;
                    var centre = qa + leftA * RoadNet.CornerRadius;
                    if ((qa - pa).sqrMagnitude > 0.01f) line.Add(new Step { p = qa, outward = leftA });
                    const int k = 6;
                    for (int j = 1; j < k; j++)
                    {
                        var o = -Vector3.Slerp(-leftA, -rightB, j / (float)k).normalized; // from the kerb towards the corner's middle
                        line.Add(new Step { p = centre - o * RoadNet.CornerRadius, outward = o });
                    }
                    line.Add(new Step { p = qb, outward = rightB });
                }
                else if (n.Bend)
                {
                    // The outer side of a bend swings round the same middle as the inner one.
                    var centre = n.pos + (da + db).normalized * (a.trim / Mathf.Sqrt((1f + Vector3.Dot(da, db)) * 0.5f));
                    const int k = 12;
                    for (int j = 1; j < k; j++)
                    {
                        var o = Vector3.Slerp(leftA, rightB, j / (float)k).normalized;
                        line.Add(new Step { p = centre + o * (pa - centre).magnitude, outward = o });
                    }
                }
                if ((line[line.Count - 1].p - pb).sqrMagnitude > 0.01f) line.Add(new Step { p = pb, outward = rightB });
                bool street = a.edge.Street || b.edge.Street;
                if (street) Side(line, true); else Side(line, false);
                rim.Add(EdgePoint(a, -leftA));
                foreach (var s in line) rim.Add(s.p);
            }
            var batch = batchAt(n.pos);
            for (int i = 0; i < rim.Count; i++)
            {
                Vector3 p = rim[i], q = rim[(i + 1) % rim.Count];
                if ((p - q).sqrMagnitude > 1e-4f) batch.Triangle(n.pos, p, q, Vector3.up, Surface.Asphalt, White);
            }
        }

        static Vector3 EdgePoint(RoadNet.Arm a, Vector3 side)
        {
            float s = a.atStart ? a.trim : a.edge.Length - a.trim;
            var d = a.edge.Dir(s);
            var r = Right(d);
            if (Vector3.Dot(r, side) < 0f) r = -r;
            return a.edge.At(s) + r * a.edge.Half;
        }

        // ---------------------------------------------------------------- dirt lanes

        void Lane(RoadNet.Edge e)
        {
            float half = e.Half;
            float[] x = { -half - 0.5f, -half * 0.75f, -half * 0.22f, half * 0.22f, half * 0.75f, half + 0.5f };
            float[] y = { -0.1f, 0.02f, 0.03f, 0.03f, 0.02f, -0.1f };
            var soil = new Color32(240, 224, 196, 255);
            var stops = Stops(e, e.trimFrom, e.Length - e.trimTo, 4f);
            for (int i = 0; i + 1 < stops.Count; i++)
            {
                Vector3 p0 = e.At(stops[i]), p1 = e.At(stops[i + 1]);
                Vector3 r0 = Right(e.Dir(stops[i])), r1 = Right(e.Dir(stops[i + 1]));
                var batch = batchAt((p0 + p1) * 0.5f);
                for (int k = 0; k + 1 < x.Length; k++)
                {
                    float a = k == 1 || k == 3 ? 0.88f : 1f;
                    batch.Face(p0 + r0 * x[k] + Vector3.up * y[k], p0 + r0 * x[k + 1] + Vector3.up * y[k + 1],
                        p1 + r1 * x[k + 1] + Vector3.up * y[k + 1], p1 + r1 * x[k] + Vector3.up * y[k], Vector3.up,
                        k == 2 ? Surface.Lawn : Surface.Soil, k == 2 ? White : soil, 0f, a, a, a, a);
                }
            }
        }

        // ---------------------------------------------------------------- flyovers

        /// <summary>Where the piers of a flyover stand: evenly either side of its middle, so the middle span stays open for the road below.</summary>
        public static List<float> Piers(RoadNet.Edge e)
        {
            var list = new List<float>();
            float mid = e.Length * 0.5f;
            foreach (int way in new[] { -1, 1 })
                for (float d = 11.5f; d < mid; d += 19f)
                {
                    float s = mid + d * way;
                    if (Above(e, s) > SolidBelow + 0.6f) list.Add(s);
                }
            return list;
        }

        /// <summary>Height of a road's surface above the ground at s.</summary>
        public static float Above(RoadNet.Edge e, float s)
        {
            var p = e.At(s);
            return p.y - Friendvale.World.Map.MapLayout.HeightAt(p.x, p.z);
        }

        void Flyover(RoadNet.Edge e)
        {
            Carriage(e);
            float half = e.Half;
            float outer = half + DeckWalkEnd + ParapetWidth;
            var stops = Stops(e, 0f, e.Length, 4f);
            foreach (int side in new[] { -1, 1 })
            {
                var line = Kerbline(e, side, 0f, e.Length);
                Sweep(line, StreetSide[0], batchAt);
                Sweep(line, new Band { d0 = 0.02f, y0 = KerbHeight, d1 = DeckWalkEnd, y1 = KerbHeight, s = Surface.Paving, c = White, a0 = 1f, a1 = 0.75f }, batchAt);
                float t = DeckWalkEnd, w = ParapetWidth, h = ParapetHeight;
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    Step p = line[i], q = line[i + 1];
                    var b = batchAt((p.p + q.p) * 0.5f);
                    Vector3 P(Step s, float d, float y) => s.p + s.outward * d + Vector3.up * y;
                    var up = Vector3.up;
                    b.Face(P(p, t, KerbHeight), P(q, t, KerbHeight), P(q, t, h), P(p, t, h), -p.outward, Surface.Plaster, Concrete, 0f, 0.7f, 0.7f, 1f, 1f);
                    b.Quad(P(p, t - 0.04f, h), P(q, t - 0.04f, h), P(q, t + w + 0.04f, h), P(p, t + w + 0.04f, h), up, Surface.Paving, White);
                    float ga = Above(e, stops[i]), gb = Above(e, stops[i + 1]);
                    float la = ga < SolidBelow ? -ga - 0.3f : -DeckDepth, lb = gb < SolidBelow ? -gb - 0.3f : -DeckDepth;
                    if (ga < SolidBelow != gb < SolidBelow) { la = -ga - 0.3f; lb = -gb - 0.3f; }
                    b.Face(P(p, t + w, h), P(q, t + w, h), P(q, t + w, -0.15f), P(p, t + w, -0.15f), p.outward, Surface.Plaster, Concrete, 0f, 1f, 1f, 0.95f, 0.95f);
                    b.Face(P(p, t + w, -0.15f), P(q, t + w, -0.15f), P(q, t + w, lb), P(p, t + w, la), p.outward,
                        la < -DeckDepth - 0.01f || lb < -DeckDepth - 0.01f ? Surface.PaleBrick : Surface.Plaster, Concrete, 0f, 0.95f, 0.95f, 0.72f, 0.72f);
                }
            }
            for (int i = 0; i + 1 < stops.Count; i++)
            {
                float ga = Above(e, stops[i]), gb = Above(e, stops[i + 1]);
                if (ga < SolidBelow && gb < SolidBelow) continue;
                Vector3 p0 = e.At(stops[i]), p1 = e.At(stops[i + 1]);
                Vector3 r0 = Right(e.Dir(stops[i])), r1 = Right(e.Dir(stops[i + 1]));
                var batch = batchAt((p0 + p1) * 0.5f);
                var down = Vector3.down * DeckDepth;
                if (ga < SolidBelow != gb < SolidBelow)
                {
                    // The end wall where the solid ramp becomes a bridge.
                    bool first = ga < SolidBelow;
                    var c = first ? p1 : p0; var r = first ? r1 : r0; float g = first ? gb : ga;
                    var f = (first ? 1f : -1f) * (p1 - p0);
                    batch.Face(c + r * -outer + down, c + r * outer + down, c + r * outer + Vector3.down * (g + 0.3f), c + r * -outer + Vector3.down * (g + 0.3f), f,
                        Surface.PaleBrick, Concrete, 0f, 0.5f, 0.5f, 0.7f, 0.7f);
                    continue;
                }
                // Underside: two girders with a shallow bay between them.
                float[] x = { -outer, -outer * 0.62f, -outer * 0.56f, outer * 0.56f, outer * 0.62f, outer };
                float[] y = { -DeckDepth, -DeckDepth, -0.55f, -0.55f, -DeckDepth, -DeckDepth };
                for (int k = 0; k + 1 < x.Length; k++)
                    batch.Face(p0 + r0 * x[k] + Vector3.up * y[k], p0 + r0 * x[k + 1] + Vector3.up * y[k + 1], p1 + r1 * x[k + 1] + Vector3.up * y[k + 1], p1 + r1 * x[k] + Vector3.up * y[k],
                        Vector3.down + (k == 1 ? Vector3.right * 0.01f : Vector3.zero), Surface.Plaster, Concrete, 0f, 0.62f, 0.62f, 0.62f, 0.62f);
            }

            foreach (float s in Piers(e))
            {
                var p = e.At(s); var d = e.Dir(s); var r = Right(d);
                float g = Above(e, s);
                var batch = batchAt(p);
                // A cap beam and two round columns.
                Box(batch, p + Vector3.down * (DeckDepth + 0.4f), r, d, outer * 0.86f, 0.4f, 0.65f, Surface.Plaster, Concrete, 0.8f);
                foreach (int side in new[] { -1, 1 })
                    Column(batch, p + r * side * outer * 0.52f + Vector3.down * (g + 0.1f), g - DeckDepth - 0.7f, 0.48f, 10);
            }
        }

        /// <summary>A box centred at c with half sizes along r, up and d.</summary>
        public static void Box(MeshBatch b, Vector3 c, Vector3 r, Vector3 d, float hr, float hu, float hd, Surface s, Color32 paint, float shade = 1f)
        {
            var u = Vector3.up;
            void F(Vector3 n, Vector3 p, Vector3 q, float hn, float hp, float hq, float a)
            {
                var m = c + n * hn;
                b.Face(m - p * hp - q * hq, m + p * hp - q * hq, m + p * hp + q * hq, m - p * hp + q * hq, n, s, paint, 0f, a, a, a, a);
            }
            F(r, d, u, hr, hd, hu, shade); F(-r, d, u, hr, hd, hu, shade);
            F(d, r, u, hd, hr, hu, shade); F(-d, r, u, hd, hr, hu, shade);
            F(u, r, d, hu, hr, hd, 1f); F(-u, r, d, hu, hr, hd, shade * 0.7f);
        }

        static void Column(MeshBatch b, Vector3 foot, float height, float radius, int sides)
        {
            int start = b.pos.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = i / (float)sides * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                for (int k = 0; k < 2; k++)
                {
                    b.pos.Add(foot + n * radius + Vector3.up * height * k);
                    b.nrm.Add(n);
                    b.uv.Add(new Vector4(-i / (float)sides, height * k / 3f, (int)Surface.Plaster, 0f));
                    b.col.Add(new Color32(Concrete.r, Concrete.g, Concrete.b, (byte)(k == 0 ? 150 : 185)));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int q = start + i * 2;
                b.tri.Add(q); b.tri.Add(q + 1); b.tri.Add(q + 2);
                b.tri.Add(q + 1); b.tri.Add(q + 3); b.tri.Add(q + 2);
            }
        }
    }
}
