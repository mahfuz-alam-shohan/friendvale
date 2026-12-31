using System;
using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>One knock that stayed: where on the car as it was new, which way it went in, how deep, and half as wide as what it hit.</summary>
    [Serializable]
    public struct Dent
    {
        public Vector3 at, into;
        public float deep, wide, seed;
    }

    /// <summary>The sheets of metal a car is made of (tools/cars/ready/panels.py marks them).</summary>
    public enum Sheet : byte { None, Front, Rear, Hood, Boot, Roof, WingL, WingR, DoorL, DoorR, BackDoorL, BackDoorR, SideL, SideR, MirrorL, MirrorR }

    /// <summary>Panes of glass.</summary>
    public enum Pane : byte { Front, Rear, DoorL, DoorR, BackL, BackR }

    /// <summary>
    /// What crashes do to a car's shape. The metal folds up in front of what it hit in straight, sharp folds, bonnet and boot lid stand up,
    /// each sheet jumps a little out of its seams, lost sheets leave the engine bare, glass cracks or falls out. The sums are made once
    /// after a crash, away from the game's own thread, on a copy of the car; after that the car costs what it did before.
    /// Plain C#, tried out without Unity by tools/cars/hurt.
    /// </summary>
    public static class CarDents
    {
        /// <summary>One version of a car as plain lists.</summary>
        public sealed class Parts
        {
            public Vector3[] V, N;
            public Vector4[] X;
            public Vector2[] U;
            public Color32[] C;
            /// <summary>Which sheet; whether hidden behind the skin; how bare the metal is (0 to 1); how badly bent (0 to 1).</summary>
            public byte[] K; public bool[] H; public float[] Bare, Bad;
            public int Count;
            /// <summary>Triangles: bodywork first, then windows.</summary>
            public int[] Solid, Glass;

            public void Room(int n)
            {
                if (n <= V.Length) return;
                n = Math.Max(n, V.Length * 3 / 2);
                Array.Resize(ref V, n); Array.Resize(ref N, n); Array.Resize(ref X, n); Array.Resize(ref U, n); Array.Resize(ref C, n);
                Array.Resize(ref K, n); Array.Resize(ref H, n); Array.Resize(ref Bare, n); Array.Resize(ref Bad, n);
            }

            public int Copy(int i)
            {
                Room(Count + 1);
                V[Count] = V[i]; N[Count] = N[i]; X[Count] = X[i]; U[Count] = U[i]; C[Count] = C[i]; K[Count] = K[i]; H[Count] = H[i]; Bare[Count] = Bare[i]; Bad[Count] = Bad[i];
                return Count++;
            }

            public Parts Clone()
            {
                var p = (Parts)MemberwiseClone();
                p.V = (Vector3[])V.Clone(); p.N = (Vector3[])N.Clone(); p.X = (Vector4[])X.Clone(); p.U = (Vector2[])U.Clone(); p.C = (Color32[])C.Clone();
                p.K = (byte[])K.Clone(); p.H = (bool[])H.Clone(); p.Bare = (float[])Bare.Clone(); p.Bad = (float[])Bad.Clone();
                p.Solid = (int[])Solid.Clone(); p.Glass = (int[])Glass.Clone();
                return p;
            }
        }

        /// <summary>The room people sit in: it gives way little.</summary>
        public struct Cage
        {
            public Vector3 Low, High;
            public float At(Vector3 p)
            {
                float x = Mathf.Max(0f, Mathf.Max(Low.x - p.x, p.x - High.x)), y = Mathf.Max(0f, Mathf.Max(Low.y - p.y, p.y - High.y)), z = Mathf.Max(0f, Mathf.Max(Low.z - p.z, p.z - High.z));
                return 1f - Soft(0f, 0.3f, Mathf.Sqrt(x * x + y * y + z * z));
            }
        }

        const int Wheels4 = 4, Ground = 24, Steering = 5;

        static float Soft(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>Folded sheet: up and down again, -1 to 1. Steel bends round a little at the fold; dead straight it looked like folded paper.</summary>
        static float Fold(float u) { float f = Mathf.Abs((u - Mathf.Floor(u)) * 4f - 2f) - 1f; return f * (1.35f - 0.35f * f * f); }

        static float Noise(Vector3 p, float f, float k)
        {
            float a = (p.x * 1.7f + p.y * 0.9f + p.z * 1.3f) * f + k, b = (p.x * -0.8f + p.y * 1.9f + p.z * 0.7f) * f + 2.1f * k, c = (p.x * 1.1f - p.y * 0.6f - p.z * 1.8f) * f + 0.7f * k;
            float sa = Mathf.Sin(a), sb = Mathf.Sin(b);
            return (sa + Mathf.Sin(b + 0.8f * sa) + Mathf.Sin(c + 0.9f * sb)) / 3f;
        }

        /// <summary>Where a point goes in one crash, and how badly the metal there is bent.</summary>
        public static Vector3 Push(Vector3 p, in Dent d, in Cage cage, bool hidden, out float bad)
        {
            Vector3 n = d.into, r = p - d.at;
            float D = d.deep, s = Vector3.Dot(r, n), L = 2.3f * D + 0.22f;
            bad = 0f;
            if (s > L) return p;
            var q = r - n * s;
            float side = Mathf.Sqrt(q.x * q.x + q.y * q.y * 0.3f + q.z * q.z) + 0.06f * Noise(p, 5f, 4f);
            float h = 1f - Soft(0.62f * d.wide, d.wide + 0.16f + 0.35f * D, side);
            if (h <= 0f) return p;
            float t = Mathf.Clamp01(s / L), soft = 1f - 0.72f * cage.At(p);
            float move = D * Mathf.Pow(1f - t, 1.25f) + (s < 0f ? -s * 0.8f * Soft(0f, 0.12f, D) : 0f);
            // Layers behind the skin give way, so they never show through.
            if (hidden) move += Mathf.Min(0.055f, D * 0.5f);
            var o = p + n * (move * h * soft);
            bad = Mathf.Clamp01(h * soft * Mathf.Pow(1f - t, 0.7f) * Mathf.Min(1f, D / 0.14f));

            // Folds run across the push, broken by slanting ones: sheet metal buckles in straight lines, it does not swell.
            var u = Mathf.Abs(n.y) < 0.8f ? new Vector3(-n.z, 0f, n.x) : new Vector3(1f, 0f, 0f);
            u.Normalize();
            var v = Vector3.Cross(u, n);
            float a = Vector3.Dot(q, u), b = Vector3.Dot(q, v), wave = 0.15f + 0.22f * D;
            float f1 = Fold(s / wave + 0.55f * Fold(a / 0.62f + 0.3f) + 0.35f * Fold(b / 0.5f) + d.seed);
            float f2 = Fold((a * 0.8f + s * 0.6f) / 0.27f + 0.4f * Fold(b / 0.41f + 0.2f) + d.seed * 3f);
            float f3 = Fold((b * 0.9f - a * 0.45f + s * 0.4f) / 0.33f + 0.1f);
            float high = Mathf.Min(0.085f, 0.035f + 0.11f * D) * bad * (hidden ? 0.45f : 1f);
            o.x += (f2 * 0.55f + f3 * 0.25f) * high * 0.8f;
            o.y += (f1 * 0.9f + f2 * 0.25f) * high * 0.62f;
            o.z += (f3 * 0.4f + f1 * 0.2f) * high * 0.8f;

            // Bonnet and boot lid stand up like a tent.
            float lid = Soft(0.55f, 0.85f, p.y) * Mathf.Abs(n.z) * h * soft;
            if (lid > 0f) o.y += D * 0.62f * Mathf.Min(t / 0.45f, (1f - t) / 0.55f) * lid;
            return o;
        }

        // ---------------------------------------------------------------- smaller pieces

        static long Place(Vector3 v) => ((long)Mathf.RoundToInt(v.x * 1e4f) + 100000L) * 1000000L * 1000000L + ((long)Mathf.RoundToInt(v.y * 1e4f) + 100000L) * 1000000L + (Mathf.RoundToInt(v.z * 1e4f) + 100000L);

        static int[] Places(Parts m, float grain = 1f)
        {
            var seen = new Dictionary<long, int>(m.Count);
            var to = new int[m.Count];
            for (int i = 0; i < m.Count; i++)
            {
                long k = Place(m.V[i] * grain);
                if (!seen.TryGetValue(k, out int at)) seen[k] = at = i;
                to[i] = at;
            }
            return to;
        }

        static int Bone(in Color32 c) => c.r;
        static bool Moves(in Color32 c) { int b = Bone(c) & 15; return !(b >= 1 && b <= Steering) && c.r < Ground; }

        /// <summary>
        /// Cuts sheets near the dents into smaller pieces, so they can fold: the longest edge of a piece first, which keeps them well shaped.
        /// Edges are known by their places, so both sides of a seam are cut alike and no cracks open.
        /// </summary>
        static void Finer(Parts m, Dent[] dents, float size, int most)
        {
            int full = (m.Solid.Length + m.Glass.Length) / 3 + most;
            var near = new bool[0];
            var cut = new HashSet<long>();
            var wish = new List<(float len, long edge)>();
            var mids = new Dictionary<long, int>();
            var made = new List<int>();
            int began = 0;
            var place = Places(m);
            for (int round = 0; round < 9; round++)
            {
                if ((m.Solid.Length + m.Glass.Length) / 3 > full) break;
                Array.Resize(ref near, m.V.Length);
                for (int i = began; i < m.Count; i++) near[i] = Near(m, dents, i);
                began = m.Count;
                cut.Clear(); mids.Clear(); wish.Clear();
                for (int part = 0; part < 2; part++)
                {
                    var T = part == 0 ? m.Solid : m.Glass;
                    for (int t = 0; t < T.Length; t += 3)
                    {
                        if (!near[T[t]] && !near[T[t + 1]] && !near[T[t + 2]]) continue;
                        int k = Longest(m, T, t, out float len);
                        if (len > size * size) wish.Add((len, Edge(place, T[t + k], T[t + (k + 1) % 3], m.Count)));
                    }
                }
                // The longest first, until the share is used up.
                int left = (full - (m.Solid.Length + m.Glass.Length) / 3) / 2;
                if (wish.Count > 2 * left) wish.Sort((p, q) => p.len != q.len ? q.len.CompareTo(p.len) : p.edge.CompareTo(q.edge));
                foreach (var w in wish) { if (cut.Count >= left) break; cut.Add(w.edge); }
                if (cut.Count == 0) break;
                int before = m.Count;
                for (int part = 0; part < 2; part++)
                {
                    var T = part == 0 ? m.Solid : m.Glass;
                    made.Clear();
                    for (int t = 0; t < T.Length; t += 3)
                    {
                        int a = T[t], b = T[t + 1], c = T[t + 2], x = Half(a, b), y = Half(b, c), z = Half(c, a);
                        int n = (x >= 0 ? 1 : 0) + (y >= 0 ? 1 : 0) + (z >= 0 ? 1 : 0);
                        if (n == 0) { Tri(a, b, c); continue; }
                        if (n == 3) { Tri(a, x, z); Tri(x, b, y); Tri(z, y, c); Tri(x, y, z); continue; }
                        if (n == 1)
                        {
                            while (x < 0) { int q = a; a = b; b = c; c = q; q = x; x = y; y = z; z = q; }
                            Tri(a, x, c); Tri(x, b, c);
                            continue;
                        }
                        while (z >= 0) { int q = a; a = b; b = c; c = q; q = x; x = y; y = z; z = q; }
                        Tri(x, b, y);
                        if ((m.V[a] - m.V[y]).sqrMagnitude < (m.V[x] - m.V[c]).sqrMagnitude) { Tri(a, x, y); Tri(a, y, c); }
                        else { Tri(a, x, c); Tri(x, y, c); }
                    }
                    if (part == 0) m.Solid = made.ToArray(); else m.Glass = made.ToArray();
                }
                if (m.Count == before) break;
                place = Places(m);
                int Half(int a, int b)
                {
                    if (!cut.Contains(Edge(place, a, b, before))) return -1;
                    long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                    if (mids.TryGetValue(key, out int at)) return at;
                    at = m.Copy(a);
                    m.V[at] = (m.V[a] + m.V[b]) * 0.5f;
                    m.N[at] = (m.N[a] + m.N[b]).normalized;
                    m.U[at] = (m.U[a] + m.U[b]) * 0.5f;
                    var w = (m.X[a] + m.X[b]) * 0.5f; w.w = m.X[a].w; m.X[at] = w;
                    m.C[at] = new Color32(m.C[a].r, (byte)((m.C[a].g + m.C[b].g) / 2), (byte)((m.C[a].b + m.C[b].b) / 2), (byte)((m.C[a].a + m.C[b].a) / 2));
                    m.H[at] = m.H[a] && m.H[b];
                    // Between two sheets the new corner goes to either one, so a tear between them runs unevenly.
                    if (m.K[a] != m.K[b] && Noise(m.V[at], 23f, 1f) > 0f) m.K[at] = m.K[b];
                    return mids[key] = at;
                }
                void Tri(int a, int b, int c) { made.Add(a); made.Add(b); made.Add(c); }
            }
        }

        static long Edge(int[] place, int a, int b, int count) { long p = place[a], q = place[b]; return p < q ? p * count + q : q * count + p; }

        static int Longest(Parts m, int[] T, int t, out float len)
        {
            int best = 0; len = -1f;
            for (int k = 0; k < 3; k++) { float l = (m.V[T[t + k]] - m.V[T[t + (k + 1) % 3]]).sqrMagnitude; if (l > len) { len = l; best = k; } }
            return best;
        }

        static bool Near(Parts m, Dent[] dents, int i)
        {
            if (!Moves(m.C[i])) return false;
            foreach (var d in dents)
            {
                var r = m.V[i] - d.at;
                float s = Vector3.Dot(r, d.into);
                if (s < 2.3f * d.deep + 0.25f && (r - d.into * s).sqrMagnitude < Sq(d.wide + 0.3f + 0.5f * d.deep)) return true;
            }
            return false;
        }

        static float Sq(float x) => x * x;

        // ---------------------------------------------------------------- the whole car

        /// <summary>The car after its crashes. `m` is changed. version: 0 the one seen from near.</summary>
        public static Parts Bend(Parts m, CarHurt hurt, in Cage cage, Parts bay, int version)
        {
            if (hurt.Whole) return m;
            var dents = hurt.dents ?? Array.Empty<Dent>();
            bool fine = version == 0;
            bool cuts = dents.Length > 0 && version < 2;
            Drop(m, hurt, cuts);
            if (version < 2 && (hurt.Lost(Sheet.Hood) || hurt.Lost(Sheet.Front))) { Clear(m, cage); Add(m, bay); }
            Panes(m, hurt, fine);
            if (dents.Length > 0)
            {
                if (fine) Finer(m, dents, 0.080f, 4000); else if (version == 1) Finer(m, dents, 0.17f, 700);
                if (cuts) Drop(m, hurt, false);      // now the torn edge is as fine as the folds
                int count = m.Count;
                var old = new Vector3[count];
                Array.Copy(m.V, old, count);
                for (int i = 0; i < count; i++)
                {
                    if (!Moves(m.C[i])) continue;
                    float bad = 0f;
                    var p = m.V[i];
                    foreach (var d in dents) { p = Push(p, d, cage, m.H[i], out float b); bad = Mathf.Max(bad, b); }
                    m.V[i] = p;
                    m.Bad[i] = bad;
                }
                Jump(m, old, dents);
                if (fine) Crumbs(m);
                Creases(m, 0.62f);
                Scrape(m, hurt.newLamps);
            }
            return m;
        }

        /// <summary>Takes away what fell off. whole: only what lies wholly in a lost sheet, the edge is torn later.</summary>
        static void Drop(Parts m, CarHurt hurt, bool whole)
        {
            if (hurt.gone == 0 && (hurt.wheels >> 4) == 0) return;
            m.Solid = Keep(m.Solid); m.Glass = Keep(m.Glass);
            int[] Keep(int[] T)
            {
                int n = 0;
                for (int t = 0; t < T.Length; t += 3)
                {
                    int i = T[t], bone = m.C[i].r & 15;
                    if (m.C[i].r < Ground && (Hangs(i, T[t + 1], T[t + 2]) || bone >= 1 && bone <= Wheels4 && (hurt.wheels >> (bone + 3) & 1) != 0)) continue;
                    T[n] = T[t]; T[n + 1] = T[t + 1]; T[n + 2] = T[t + 2]; n += 3;
                }
                Array.Resize(ref T, n);
                return T;
            }
            // A piece that belongs mostly to a lost sheet goes with it, and so does one that ties it to the bonnet; they stayed hanging in the air.
            bool Hangs(int a, int b, int c)
            {
                int lost = Gone(a) + Gone(b) + Gone(c);
                if (whole) return lost == 3;
                return lost > 1 || lost == 1 && (m.K[a] == (byte)Sheet.Hood || m.K[b] == (byte)Sheet.Hood || m.K[c] == (byte)Sheet.Hood);
            }
            int Gone(int i) => m.K[i] != 0 && (hurt.gone >> m.K[i] & 1) != 0 ? 1 : 0;
        }

        /// <summary>The black sheets the car was made with under its bonnet make room for the engine.</summary>
        static void Clear(Parts m, in Cage cage)
        {
            int n = 0;
            float back = cage.High.z + 0.22f;
            for (int t = 0; t < m.Solid.Length; t += 3)
            {
                bool inner = true;
                for (int k = 0; k < 3 && inner; k++) { int i = m.Solid[t + k]; var p = m.V[i]; inner = m.K[i] == 0 && m.H[i] && m.C[i].r == 0 && p.z > back && Mathf.Abs(p.x) < 0.70f && p.y > 0.26f; }
                if (inner) continue;
                m.Solid[n] = m.Solid[t]; m.Solid[n + 1] = m.Solid[t + 1]; m.Solid[n + 2] = m.Solid[t + 2]; n += 3;
            }
            Array.Resize(ref m.Solid, n);
        }

        /// <summary>Small bits that hang on nothing any more fall off with the rest.</summary>
        static void Crumbs(Parts m)
        {
            var root = Places(m, 0.5f);
            int Top(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            for (int t = 0; t < m.Solid.Length; t += 3) for (int k = 1; k < 3; k++) { int a = Top(m.Solid[t]), b = Top(m.Solid[t + k]); if (a != b) root[b] = a; }
            var area = new float[m.Count]; var bad = new float[m.Count];
            for (int t = 0; t < m.Solid.Length; t += 3)
            {
                int i = m.Solid[t], r = Top(i);
                area[r] += Vector3.Cross(m.V[m.Solid[t + 1]] - m.V[i], m.V[m.Solid[t + 2]] - m.V[i]).magnitude * 0.5f;
                bad[r] = Mathf.Max(bad[r], m.Bad[i]);
            }
            int n = 0;
            for (int t = 0; t < m.Solid.Length; t += 3)
            {
                int r = Top(m.Solid[t]);
                if (bad[r] > 0.45f && area[r] < 0.03f && m.Bare[m.Solid[t]] >= 0f) continue;
                m.Solid[n] = m.Solid[t]; m.Solid[n + 1] = m.Solid[t + 1]; m.Solid[n + 2] = m.Solid[t + 2]; n += 3;
            }
            Array.Resize(ref m.Solid, n);
        }

        static void Add(Parts m, Parts bay)
        {
            if (bay == null) return;
            int first = m.Count;
            m.Room(first + bay.Count);
            // Its dark comes from a hidden corner of the car's own sheet.
            var dark = Vector2.zero;
            for (int i = 0; i < first; i++) if (m.H[i] && m.K[i] == 0 && m.C[i].r == 0 && m.V[i].y < 0.45f) { dark = m.U[i]; break; }
            for (int i = 0; i < bay.Count; i++)
            {
                int k = m.Count++;
                m.V[k] = bay.V[i]; m.N[k] = bay.N[i]; m.X[k] = new Vector4(1f, 0f, 0f, 1f); m.U[k] = dark; m.C[k] = default; m.K[k] = 0; m.H[k] = false; m.Bare[k] = bay.Bare[i]; m.Bad[k] = 0f;
            }
            var T = new int[m.Solid.Length + bay.Solid.Length];
            Array.Copy(m.Solid, T, m.Solid.Length);
            for (int i = 0; i < bay.Solid.Length; i++) T[m.Solid.Length + i] = bay.Solid[i] + first;
            m.Solid = T;
        }

        /// <summary>Which pane a window's triangle belongs to.</summary>
        public static Pane PaneOf(Parts m, int[] T, int t)
        {
            int bone = m.C[T[t]].r & 15;
            if (bone == 6) return Pane.DoorL;
            if (bone == 7) return Pane.DoorR;
            Vector3 a = m.V[T[t]], b = m.V[T[t + 1]], c = m.V[T[t + 2]], n = Vector3.Cross(b - a, c - a).normalized, mid = (a + b + c) / 3f;
            if (Mathf.Abs(n.x) > 0.62f) return mid.x < 0f ? Pane.BackL : Pane.BackR;
            return mid.z > 0f ? Pane.Front : Pane.Rear;
        }

        /// <summary>Side windows fall out and leave a few teeth in the frame; the big panes hold together, full of cracks.</summary>
        static void Panes(Parts m, CarHurt hurt, bool fine)
        {
            if (hurt.panes == 0) return;
            var kept = new List<int>(m.Glass.Length);
            var teeth = new List<int>();
            for (int t = 0; t < m.Glass.Length; t += 3)
            {
                bool window = m.C[m.Glass[t]].r < Ground;
                var pane = window ? PaneOf(m, m.Glass, t) : Pane.Front;
                bool out_ = window && hurt.Out(pane);
                if (out_ && !fine) continue;
                (out_ ? teeth : kept).AddRange(new[] { m.Glass[t], m.Glass[t + 1], m.Glass[t + 2] });
                if (!window || out_ || !hurt.Cracked(pane)) continue;
                // The web of cracks lies on its own picture, its middle where the knock was. It is kept where windows need no bumps.
                Vector3 mid = pane == Pane.Rear ? hurt.webRear : hurt.webFront;
                for (int k = 0; k < 3; k++)
                {
                    int i = m.Glass[t + k];
                    m.Bare[i] = 1f;
                    m.X[i] = new Vector4(Mathf.Clamp((m.V[i].x - mid.x) / 1.35f, -1f, 1f), Mathf.Clamp((m.V[i].z - mid.z) * (pane == Pane.Rear ? 1f : -1f) / 1.1f, -1f, 1f), 0f, 1f);
                }
            }
            if (teeth.Count > 0) Teeth(m, teeth, kept);
            m.Glass = kept.ToArray();
        }

        static void Teeth(Parts m, List<int> T, List<int> kept)
        {
            // The pane is cut small; what stays is close to the rim, unevenly.
            var part = m.Clone();
            part.Solid = Array.Empty<int>();
            part.Glass = T.ToArray();
            var place = Places(part);
            var edges = new Dictionary<long, (int a, int b, int n)>();
            for (int t = 0; t < part.Glass.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = part.Glass[t + k], b = part.Glass[t + (k + 1) % 3];
                    long e = Edge(place, a, b, part.Count);
                    edges.TryGetValue(e, out var was);
                    edges[e] = (a, b, was.n + 1);
                }
            var rim = new List<(Vector3, Vector3)>();
            foreach (var e in edges.Values) if (e.n == 1) rim.Add((part.V[e.a], part.V[e.b]));
            var all = new[] { new Dent { at = part.V[part.Glass[0]], into = Vector3.up, deep = 10f, wide = 10f } };
            int first = part.Count;
            Finer(part, all, 0.085f, 900);
            for (int i = first; i < part.Count; i++)
            {
                m.Room(m.Count + 1);
                int k = m.Count++;
                m.V[k] = part.V[i]; m.N[k] = part.N[i]; m.X[k] = part.X[i]; m.U[k] = part.U[i]; m.C[k] = part.C[i]; m.K[k] = part.K[i]; m.H[k] = part.H[i]; m.Bare[k] = 0f; m.Bad[k] = 0f;
            }
            for (int t = 0; t < part.Glass.Length; t += 3)
            {
                Vector3 mid = (part.V[part.Glass[t]] + part.V[part.Glass[t + 1]] + part.V[part.Glass[t + 2]]) / 3f;
                float far = float.MaxValue;
                foreach (var (a, b) in rim)
                {
                    var ab = b - a;
                    float u = Mathf.Clamp01(Vector3.Dot(mid - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    far = Mathf.Min(far, (a + ab * u - mid).sqrMagnitude);
                }
                float keep = 0.022f + 0.050f * Mathf.Max(0f, Noise(mid, 13f, 2f) + (mid.y < 1.05f ? 0.35f : -0.1f));
                if (far < keep * keep) { kept.Add(part.Glass[t]); kept.Add(part.Glass[t + 1]); kept.Add(part.Glass[t + 2]); }
            }
        }

        /// <summary>Each sheet jumps out of its place a little, about its own middle, so the seams open; the bonnet springs up at the front.</summary>
        static void Jump(Parts m, Vector3[] old, Dent[] dents)
        {
            var bad = new float[16]; var n = new int[16]; var mid = new Vector3[16]; var back = new float[16];
            for (int i = 0; i < 16; i++) back[i] = 9f;
            float seed = 0f;
            foreach (var d in dents) seed += d.seed * 9f;
            for (int i = 0; i < m.Count; i++)
            {
                if (!Moves(m.C[i])) continue;
                int k = m.K[i];
                bad[k] += m.Bad[i]; n[k]++; mid[k] += old[i]; back[k] = Mathf.Min(back[k], old[i].z);
            }
            var turn = new Vector3[16]; var move = new Vector3[16]; var on = new bool[16];
            for (int k = 1; k < 16; k++)
            {
                if (n[k] == 0) continue;
                float much = bad[k] / n[k];
                if (much < 0.03f) continue;
                on[k] = true;
                mid[k] /= n[k];
                float a = Mathf.Sin(12.9f * (k + 1) + seed), b = Mathf.Sin(78.2f * (k + 1) + seed), c = Mathf.Sin(37.7f * (k + 1) + seed), t = Mathf.Min(1f, much * 1.7f), s = Mathf.Min(1f, much * 2f);
                turn[k] = new Vector3(a * 0.07f, b * 0.06f, c * 0.05f) * t;
                move[k] = new Vector3(Mathf.Abs(mid[k].x) > 0.3f ? 0.02f * Mathf.Sign(mid[k].x) : 0.008f * a, 0.012f * b, 0.01f * c) * s;
                if (k == (int)Sheet.Hood) { mid[k] = new Vector3(0f, 0.9f, back[k]); turn[k] = new Vector3(-0.17f * Mathf.Min(1f, much * 1.6f), 0.03f * b * t, 0.03f * c * t); move[k] = Vector3.zero; }
            }
            for (int i = 0; i < m.Count; i++)
            {
                int k = m.K[i];
                if (on[k] && Moves(m.C[i])) m.V[i] += Vector3.Cross(turn[k], m.V[i] - mid[k]) + move[k];
            }
        }

        /// <summary>Sharp edges where metal is folded: at every corner only the faces that lie nearly in one plane share their light.</summary>
        static void Creases(Parts m, float same)
        {
            int solid = m.Solid.Length, all = solid + m.Glass.Length;
            var T = new int[all];
            Array.Copy(m.Solid, T, solid); Array.Copy(m.Glass, 0, T, solid, m.Glass.Length);
            var face = new Vector3[all / 3]; var size = new float[all / 3];
            var heads = new Dictionary<long, int>();
            var next = new List<(int face, int next)>();
            var place = Places(m, 2f);
            for (int t = 0; t < all; t += 3)
            {
                if (m.Bad[T[t]] < 0.05f && m.Bad[T[t + 1]] < 0.05f && m.Bad[T[t + 2]] < 0.05f) continue;
                var f = Vector3.Cross(m.V[T[t + 1]] - m.V[T[t]], m.V[T[t + 2]] - m.V[T[t]]);
                size[t / 3] = f.magnitude;
                face[t / 3] = size[t / 3] > 1e-10f ? f / size[t / 3] : Vector3.zero;
                for (int k = 0; k < 3; k++)
                {
                    long at = Corner(T[t + k]);
                    next.Add((t / 3, heads.TryGetValue(at, out int h) ? h : -1));
                    heads[at] = next.Count - 1;
                }
            }
            var made = new Dictionary<(int, int, int, int), int>();
            var used = new bool[m.Count];
            int first = m.Count;
            var normal = (Vector3[])m.N.Clone();
            for (int t = 0; t < all; t += 3)
            {
                if (size[t / 3] == 0f) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = T[t + k];
                    var n = Vector3.zero;
                    for (int e = heads[Corner(i)]; e >= 0; e = next[e].next)
                    {
                        int o = next[e].face;
                        if (Vector3.Dot(face[o], face[t / 3]) > same) n += face[o] * size[o];
                    }
                    float w = Mathf.Min(1f, m.Bad[i] * 5f);
                    n = (n.normalized * w + normal[i] * (1f - w)).normalized;
                    var key = (i, Mathf.RoundToInt(n.x * 24f), Mathf.RoundToInt(n.y * 24f), Mathf.RoundToInt(n.z * 24f));
                    if (!made.TryGetValue(key, out int to))
                    {
                        if (!used[i]) { used[i] = true; to = i; } else to = m.Copy(i);
                        m.N[to] = n;
                        made[key] = to;
                    }
                    T[t + k] = to;
                }
            }
            // A corner that was changed may still serve a whole face that never came by; that is less than a tenth bent and doesn't show.
            Array.Copy(T, m.Solid, solid); Array.Copy(T, solid, m.Glass, 0, m.Glass.Length);
            long Corner(int i) => (long)place[i] * 16 + m.K[i];
        }

        /// <summary>Paint goes where the metal met something and on the sharpest folds; lamps that were hit are dark.</summary>
        static void Scrape(Parts m, bool lampsWork)
        {
            for (int i = 0; i < m.Count; i++)
            {
                float bad = m.Bad[i];
                if (bad <= 0f) continue;
                if (m.Bare[i] >= 0f) m.Bare[i] = Mathf.Max(m.Bare[i], bad * 0.98f);
                var c = m.C[i];
                if (!lampsWork && bad > 0.15f && c.r == 0) m.C[i] = new Color32(c.r, 0, 0, 0);
            }
        }

        /// <summary>Keeps only the wheels (those that are still on), or everything but the wheels.</summary>
        public static void Wheels(Parts m, bool only, int lost)
        {
            int n = 0;
            for (int t = 0; t < m.Solid.Length; t += 3)
            {
                int bone = m.C[m.Solid[t]].r & 15;
                bool wheel = m.C[m.Solid[t]].r < Ground && bone >= 1 && bone <= Wheels4;
                if (wheel != only || only && (lost >> (bone - 1) & 1) != 0) continue;
                m.Solid[n] = m.Solid[t]; m.Solid[n + 1] = m.Solid[t + 1]; m.Solid[n + 2] = m.Solid[t + 2]; n += 3;
            }
            Array.Resize(ref m.Solid, n);
            if (only) m.Glass = Array.Empty<int>();
        }

        /// <summary>Moves one car's wheels to where another's are, as big as those.</summary>
        public static void Fit(Parts m, Vector4 from, Vector4 to, float size)
        {
            for (int i = 0; i < m.Count; i++)
            {
                int bone = m.C[i].r & 15;
                if (bone < 1 || bone > Wheels4) continue;
                float side = (bone & 1) == 1 ? -1f : 1f;
                Vector3 a = new Vector3(side * from.x, from.y, bone < 3 ? from.z : from.w), b = new Vector3(side * to.x, to.y, bone < 3 ? to.z : to.w);
                var p = (m.V[i] - a) * size;
                m.V[i] = b + p;
            }
        }

        // ---------------------------------------------------------------- to and from the car's file

        public const int PointSize = 36;

        /// <summary>One version out of the car's own file. `marks`: a byte a point, sheet and hidden (128).</summary>
        public static Parts Read(byte[] d, int at, int points, int solid, int glass, byte[] marks, int mark)
        {
            var m = new Parts { Count = points, V = new Vector3[points], N = new Vector3[points], X = new Vector4[points], U = new Vector2[points], C = new Color32[points], K = new byte[points], H = new bool[points], Bare = new float[points], Bad = new float[points], Solid = new int[solid], Glass = new int[glass] };
            for (int i = 0; i < points; i++)
            {
                int p = at + i * PointSize;
                m.V[i] = new Vector3(BitConverter.ToSingle(d, p), BitConverter.ToSingle(d, p + 4), BitConverter.ToSingle(d, p + 8));
                m.N[i] = new Vector3(S(p + 12), S(p + 14), S(p + 16));
                m.X[i] = new Vector4(S(p + 20), S(p + 22), S(p + 24), S(p + 26));
                m.C[i] = new Color32(d[p + 28], d[p + 29], d[p + 30], d[p + 31]);
                m.U[i] = new Vector2(BitConverter.ToUInt16(d, p + 32) / 65535f, BitConverter.ToUInt16(d, p + 34) / 65535f);
                if (marks != null) { m.K[i] = (byte)(marks[mark + i] & 15); m.H[i] = (marks[mark + i] & 128) != 0; }
            }
            at += points * PointSize;
            for (int i = 0; i < solid; i++) m.Solid[i] = BitConverter.ToUInt16(d, at + i * 2);
            at += solid * 2;
            for (int i = 0; i < glass; i++) m.Glass[i] = BitConverter.ToUInt16(d, at + i * 2);
            return m;
            float S(int p) => BitConverter.ToInt16(d, p) / 32767f;
        }

        /// <summary>The points as the graphics chip takes them, without those nothing uses any more.</summary>
        public static byte[] Write(Parts m, out ushort[] tri, out int points)
        {
            var to = new int[m.Count];
            points = 0;
            for (int part = 0; part < 2; part++) foreach (int i in part == 0 ? m.Solid : m.Glass) if (to[i] == 0) to[i] = ++points;
            if (points > 65535) throw new InvalidOperationException("Too many points in a bent car: " + points);
            var d = new byte[points * PointSize];
            for (int i = 0; i < m.Count; i++)
            {
                if (to[i] == 0) continue;
                int p = (to[i] - 1) * PointSize;
                F(p, m.V[i].x); F(p + 4, m.V[i].y); F(p + 8, m.V[i].z);
                S(p + 12, m.N[i].x); S(p + 14, m.N[i].y); S(p + 16, m.N[i].z); S(p + 18, m.Bare[i]);
                S(p + 20, m.X[i].x); S(p + 22, m.X[i].y); S(p + 24, m.X[i].z); S(p + 26, m.X[i].w);
                d[p + 28] = m.C[i].r; d[p + 29] = m.C[i].g; d[p + 30] = m.C[i].b; d[p + 31] = m.C[i].a;
                W(p + 32, m.U[i].x); W(p + 34, m.U[i].y);
            }
            tri = new ushort[m.Solid.Length + m.Glass.Length];
            for (int i = 0; i < m.Solid.Length; i++) tri[i] = (ushort)(to[m.Solid[i]] - 1);
            for (int i = 0; i < m.Glass.Length; i++) tri[m.Solid.Length + i] = (ushort)(to[m.Glass[i]] - 1);
            return d;
            void F(int p, float v) { int b = BitConverter.SingleToInt32Bits(v); d[p] = (byte)b; d[p + 1] = (byte)(b >> 8); d[p + 2] = (byte)(b >> 16); d[p + 3] = (byte)(b >> 24); }
            void S(int p, float v) { int b = Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f); d[p] = (byte)b; d[p + 1] = (byte)(b >> 8); }
            void W(int p, float v) { int b = Mathf.RoundToInt(Mathf.Clamp01(v) * 65535f); d[p] = (byte)b; d[p + 1] = (byte)(b >> 8); }
        }

        /// <summary>One lost sheet as it lies on the road: only what belongs to it, bent like the rest.</summary>
        public static Parts Only(Parts m, Sheet which, int wheel = 0)
        {
            var T = new List<int>();
            for (int t = 0; t < m.Solid.Length; t += 3) if (m.C[m.Solid[t]].r < Ground && (wheel > 0 ? (m.C[m.Solid[t]].r & 15) == wheel : m.K[m.Solid[t]] == (byte)which)) { T.Add(m.Solid[t]); T.Add(m.Solid[t + 1]); T.Add(m.Solid[t + 2]); }
            m.Solid = T.ToArray();
            m.Glass = Array.Empty<int>();
            return m;
        }
    }

    /// <summary>A kind of car's file in memory while cars of that kind get bent. Made once, then only read, so any thread may use it.</summary>
    public sealed class CarFile
    {
        public readonly string Name;
        public readonly int Levels;
        readonly byte[] data, marks;
        readonly int[] at, points, solid, glass, mark;
        readonly CarDents.Parts bay;
        readonly CarDents.Cage cage;

        public CarFile(string name, byte[] data, byte[] marks, byte[] bay, Vector4 axles, Vector3 low, Vector3 high)
        {
            Name = name; this.data = data; this.marks = marks;
            this.bay = CarFit.Bay(bay, axles, high.z);
            cage = CarFit.Cage(axles, low, high);
            Levels = BitConverter.ToInt32(data, 8);
            at = new int[Levels]; points = new int[Levels]; solid = new int[Levels]; glass = new int[Levels]; mark = new int[Levels];
            int p = 12 + BitConverter.ToInt32(data, 4) * 4, k = 0;
            for (int i = 0; i < Levels; i++)
            {
                points[i] = BitConverter.ToInt32(data, p); solid[i] = BitConverter.ToInt32(data, p + 4); glass[i] = BitConverter.ToInt32(data, p + 8);
                at[i] = p + 16; mark[i] = k;
                p += 16 + points[i] * CarDents.PointSize + (solid[i] + glass[i]) * 2; k += points[i];
            }
        }

        public CarDents.Parts Read(int level) => CarDents.Read(data, at[level], points[level], solid[level], glass[level], marks, mark[level]);

        /// <summary>One version of the car after its crashes.</summary>
        public CarDents.Parts Bent(CarHurt hurt, int level) => CarDents.Bend(Read(level), hurt, cage, bay, level);

        /// <summary>A sheet that comes off, bent as it was in that moment.</summary>
        public CarDents.Parts Lost(CarHurt before, CarHurt now, Sheet sheet, int wheel = 0)
        {
            var with = now.Copy();
            with.gone = before.gone;
            with.wheels = before.wheels;
            with.panes = 0;
            return CarDents.Only(wheel > 0 ? Read(1) : CarDents.Bend(Read(1), with, cage, null, 1), sheet, wheel);
        }
    }

    /// <summary>Fits what crashes need to one kind of car.</summary>
    public static class CarFit
    {
        /// <summary>From behind the front wheels to the rear seats' backs.</summary>
        public static CarDents.Cage Cage(Vector4 axles, Vector3 low, Vector3 high) => new CarDents.Cage
        {
            Low = new Vector3(-axles.x + 0.10f, 0.35f, axles.w + 0.25f),
            High = new Vector3(axles.x - 0.10f, high.y - 0.07f, axles.z - 0.84f),
        };

        /// <summary>The engine and what is round it (tools/cars/ready/bay.py), at this car's front.</summary>
        public static CarDents.Parts Bay(byte[] d, Vector4 axles, float nose)
        {
            int n = BitConverter.ToInt32(d, 0), t = BitConverter.ToInt32(d, 4);
            var m = new CarDents.Parts { Count = n, V = new Vector3[n], N = new Vector3[n], Bare = new float[n], Solid = new int[t] };
            for (int i = 0; i < n; i++)
            {
                int p = 8 + i * 32;
                float F(int k) => BitConverter.ToSingle(d, p + k * 4);
                m.V[i] = new Vector3(F(0) * axles.x / 0.8f, F(1), F(2) + (F(7) > 0.5f ? nose - 2.37f : axles.z - 1.49f));
                m.N[i] = new Vector3(F(3), F(4), F(5));
                m.Bare[i] = F(6);
            }
            for (int i = 0; i < t; i++) m.Solid[i] = BitConverter.ToUInt16(d, 8 + n * 32 + i * 2);
            return m;
        }
    }
}
