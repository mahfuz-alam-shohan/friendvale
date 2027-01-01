using Friendvale.World.Map;
using UnityEngine;
using Paints = Friendvale.EditorTools.ModelLibrary.Paints;
using Spot = Friendvale.World.Map.ServicePlaces.Spot;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The plots for cars: garage, car wash and petrol station. Their houses have real openings; "shut" pieces fill those from afar and near by
    /// until the inside is loaded (Runtime/Places). Yards are oil-stained concrete with a little of everything standing about.
    /// </summary>
    public sealed partial class TownBuilder
    {
        static readonly Color32 Worn = new Color32(232, 228, 220, 255), Dirt = new Color32(206, 198, 186, 255);

        void Service(PlotData d, Plot p, Paints paints)
        {
            p.shut = new MeshBatch();
            float hw = d.width * 0.5f;
            foreach (var e in ServicePlaces.Drives(d))
            {
                Drive(d, e.Along, e.Half);
                for (float a = -e.Half; a <= e.Half + 0.01f; a += e.Half * 0.5f) gates.Add(World(d, e.Along + a, 0f));
            }
            if (d.building == ServicePlaces.Petrol) PetrolStation(d, p, paints, hw);
            else if (d.building == ServicePlaces.CarWash) CarWash(d, p, paints, hw);
            else Garage(d, p, paints, hw);
        }

        /// <summary>The house itself, open near by, shut from afar.</summary>
        void OpenHouse(PlotData d, Plot p, string model, Spot at, Paints paints)
        {
            Put(p, model, at.Along, at.Back, at.Turn, paints, true, false, ServicePlaces.Floor);
            var to = Local(d, at.Along, at.Back, ServicePlaces.Floor);
            lib.Append(p.shut, model + "_shut", to, d.yaw + at.Turn, paints);
            lib.Append(p.far, model + "_shut", to, d.yaw + at.Turn, paints, true);
            var m = lib.Get(model);
            Solid(d, at.Along + (m.min.x + m.max.x) * 0.5f, at.Back + (m.min.z + m.max.z) * 0.5f, (m.max.x - m.min.x) * 0.5f + 0.3f, (m.max.z - m.min.z) * 0.5f + 0.3f);
        }

        void Yard(PlotData d, Plot p, float x0, float x1, float z0, float z1)
        {
            // Poured in pieces of a few metres, each a little different; the joints are in the concrete's own picture.
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 5f)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 5f));
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float roll = Roll(d.id * 71 + i * 13 + k * 37 + (int)(x0 * 3f), 83);
                    var paint = Color32Lerp(Worn, Dirt, roll);
                    float a = Mathf.Lerp(x0, x1, i / (float)nx), b = Mathf.Lerp(x0, x1, (i + 1f) / nx), c = Mathf.Lerp(z0, z1, k / (float)nz), e = Mathf.Lerp(z0, z1, (k + 1f) / nz);
                    Paved(p, a, b, c, e, ServicePlaces.Yard, Surface.Concrete, paint);
                }
            // Its rim, down into the grass.
            foreach (var m in new[] { p.near, p.far })
            {
                Vector3 P(float x, float z, float up) => Local(d, x, z, up);
                const float hi = ServicePlaces.Yard, lo = -0.06f;
                m.Quad(P(x0, z0, lo), P(x1, z0, lo), P(x1, z0, hi), P(x0, z0, hi), P(0f, -1f, 0f), Surface.Concrete, Dirt);
                m.Quad(P(x0, z1, lo), P(x1, z1, lo), P(x1, z1, hi), P(x0, z1, hi), P(0f, 1f, 0f), Surface.Concrete, Dirt);
                m.Quad(P(x0, z0, lo), P(x0, z1, lo), P(x0, z1, hi), P(x0, z0, hi), P(-1f, 0f, 0f), Surface.Concrete, Dirt);
                m.Quad(P(x1, z0, lo), P(x1, z1, lo), P(x1, z1, hi), P(x1, z0, hi), P(1f, 0f, 0f), Surface.Concrete, Dirt);
            }
            Edge(d, x0, x1, z0, z1);
            Solid(d, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f, (x1 - x0) * 0.5f, (z1 - z0) * 0.5f);
        }

        static Color32 Color32Lerp(Color32 a, Color32 b, float t) => new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);

        void Paved(Plot p, float x0, float x1, float z0, float z1, float up, Surface s, Color32 paint)
        {
            Vector3 a = Local(p.data, x0, z0, up), b = Local(p.data, x1, z0, up), c = Local(p.data, x1, z1, up), e = Local(p.data, x0, z1, up);
            foreach (var m in new[] { p.near, p.far }) m.Face(a, b, c, e, Vector3.up, s, paint, 0f, 1f, 1f, 1f, 1f);
        }

        // ---------------------------------------------------------------- lamplight at night, known beforehand like the pools under the street lamps

        /// <summary>A pool of light flat on a yard: even in the middle, where many lamps shine together, soft over the last `soft` metres.</summary>
        void Pool(PlotData d, float along, float back, float halfAlong, float halfBack, float soft)
        {
            const float up = ServicePlaces.Yard + 0.02f, even = 0.34f;
            float[] X = { -halfAlong, soft - halfAlong, halfAlong - soft, halfAlong }, Z = { -halfBack, soft - halfBack, halfBack - soft, halfBack }, U = { -1f, -even, even, 1f };
            // In the middle the number stays the same, so that the light does; its sign doesn't matter to the lamp's sum.
            float W(int k) => Mathf.Abs(U[k]);
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 3; k++)
                    gleams.Add(new Gleam
                    {
                        a = World(d, along + X[i], back + Z[k], up), b = World(d, along + X[i + 1], back + Z[k], up),
                        c = World(d, along + X[i + 1], back + Z[k + 1], up), d = World(d, along + X[i], back + Z[k + 1], up),
                        ua = new Vector2(W(i), W(k)), ub = new Vector2(W(i + 1), W(k)), uc = new Vector2(W(i + 1), W(k + 1)), ud = new Vector2(W(i), W(k + 1)), layers = 3,
                    });
        }

        /// <summary>Light that falls out of a window or an open door on the ground before it. (ox, oz): the way out, on the plot.</summary>
        void Spill(PlotData d, float along, float back, float half, float ox, float oz, float far, float dim, int layers = 2)
        {
            const float up = ServicePlaces.Yard + 0.016f;
            Vector3 P(float s, float way) => World(d, along + oz * s + ox * way, back - ox * s + oz * way, up);
            float wide = half + far * 0.45f;
            // Soft sides, an even middle.
            var sides = new[] { (-1f, 1f), (-0.55f, 0f), (0.55f, 0f), (1f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                var (p, u) = sides[i]; var (q, w) = sides[i + 1];
                float Near(float s) => Mathf.Abs(s) > 0.9f ? s * (half + 0.25f) : s * half * 1.5f;
                gleams.Add(new Gleam
                {
                    a = P(Near(p), 0f), b = P(Near(q), 0f), c = P(q * wide, far), d = P(p * wide, far),
                    ua = new Vector2(u, dim), ub = new Vector2(w, dim), uc = new Vector2(w, 1f), ud = new Vector2(u, 1f), layers = layers,
                });
            }
        }

        /// <summary>An upright piece of a wall that looks along (ox, oz), lit more at its foot or its top.</summary>
        void Lit(PlotData d, float along, float back, float half, float ox, float oz, float y0, float y1, float dim0, float dim1)
        {
            Vector3 P(float s, float y) => World(d, along + oz * s, back - ox * s, y);
            gleams.Add(new Gleam
            {
                a = P(-half, y0), b = P(half, y0), c = P(half, y1), d = P(-half, y1),
                ua = new Vector2(0f, dim0), ub = new Vector2(0f, dim0), uc = new Vector2(0f, dim1), ud = new Vector2(0f, dim1), layers = 2,
            });
        }

        static readonly (float x, float z)[] Round4 = { (0f, -1f), (1f, 0f), (0f, 1f), (-1f, 0f) };

        void PetrolLights(PlotData d)
        {
            float mid = ServicePlaces.Canopy.Back;
            Pool(d, 0f, mid, 12f, 7.4f, 4.2f);
            // The roof's underside, and its columns (tools/art/service.py: canopy).
            const float under = ServicePlaces.Yard + 4.45f - 0.014f;
            foreach (float s in new[] { -1f, 1f })
                gleams.Add(new Gleam
                {
                    a = World(d, -7.4f, mid, under), b = World(d, 7.4f, mid, under), c = World(d, 7.4f, mid + s * 4.3f, under), d = World(d, -7.4f, mid + s * 4.3f, under),
                    ua = new Vector2(0.4f, 0.3f), ub = new Vector2(0.4f, 0.3f), uc = new Vector2(0.4f, 0.58f), ud = new Vector2(0.4f, 0.58f), layers = 2,
                });
            foreach (float x in new[] { -5.3f, 0f, 5.3f })
                foreach (var (ox, oz) in Round4)
                {
                    float low = ox != 0f ? 0.21f : 0.19f, high = ox != 0f ? 0.17f : 0.15f, wLow = ox != 0f ? 0.19f : 0.21f, wHigh = ox != 0f ? 0.15f : 0.17f;
                    Lit(d, x + ox * (low + 0.008f), mid + oz * (low + 0.008f), wLow, ox, oz, 0.19f, 1.15f, 0.45f, 0.5f);
                    Lit(d, x + ox * (high + 0.008f), mid + oz * (high + 0.008f), wHigh, ox, oz, 1.15f, 4.48f, 0.5f, 0.62f);
                }
            // The shop: light out of its windows and its door, and the wall round them under the small lamps.
            float front = ServicePlaces.Shop.Back - 3.6f;
            foreach (float x in new[] { -3.25f, 3.25f }) Spill(d, x, front - 0.02f, 1.85f, 0f, -1f, 3.4f, 0.45f);
            Spill(d, 0f, front - 0.02f, 0.85f, 0f, -1f, 3.2f, 0.4f);
            foreach (var (a, b) in new[] { (-5.6f, -5.1f), (-1.4f, -0.85f), (0.85f, 1.4f), (5.1f, 5.6f) })
                Lit(d, (a + b) * 0.5f, front - 0.012f, (b - a) * 0.5f, 0f, -1f, 0.55f, 3.2f, 0.62f, 0.4f);
        }

        void GarageLights(PlotData d)
        {
            var at = ServicePlaces.GarageHouse;
            float front = at.Back - 5.62f;
            foreach (float x in new[] { ServicePlaces.LiftX, ServicePlaces.SecondBay }) Spill(d, at.Along + x, front, 2.15f, 0f, -1f, 5.8f, 0.15f, 3);
        }

        void WashLights(PlotData d)
        {
            var at = ServicePlaces.WashHouse;
            foreach (float s in new[] { -1f, 1f }) Spill(d, at.Along + s * (ServicePlaces.WashHalf + 0.03f), at.Back, 2.05f, s, 0f, 4.2f, 0.35f);
        }

        /// <summary>A painted line on a yard.</summary>
        void Mark(Plot p, float x0, float x1, float z0, float z1, Color32 paint)
        {
            float up = ServicePlaces.Yard + 0.008f;
            foreach (var m in new[] { p.near, p.far }) m.Face(Local(p.data, x0, z0, up), Local(p.data, x1, z0, up), Local(p.data, x1, z1, up), Local(p.data, x0, z1, up), Vector3.up, Surface.Paint, paint, 0f, 1f, 1f, 1f, 1f);
        }

        /// <summary>The four corners of a bay for one car; its length runs along the street, or back from it. The same bay shines when a car comes (Runtime/Places/Berth.cs).</summary>
        void Bay(Plot p, float along, float back, bool alongStreet, Color32 paint)
        {
            const float wide = ServicePlaces.BayWide * 0.5f, far = ServicePlaces.BayLong * 0.5f, line = 0.11f, longer = 1.25f, shorter = 0.6f;
            foreach (float s in new[] { -1f, 1f })
                foreach (float t in new[] { -1f, 1f })
                {
                    void Piece(float u0, float u1, float v0, float v1)      // u: its length, v: its width
                    {
                        float a = Mathf.Min(u0, u1), b = Mathf.Max(u0, u1), c = Mathf.Min(v0, v1), e = Mathf.Max(v0, v1);
                        if (alongStreet) Mark(p, along + a, along + b, back + c, back + e, paint); else Mark(p, along + c, along + e, back + a, back + b, paint);
                    }
                    Piece(s * far, s * (far - longer), t * wide, t * (wide - line));
                    Piece(s * far, s * (far - line), t * (wide - line), t * (wide - shorter));
                }
        }

        /// <summary>An arrow 2.2 m long on a yard; (ox, oz) is where it points: along the street, back from it.</summary>
        void Arrow(Plot p, float along, float back, float ox, float oz, Color32 paint)
        {
            const float up = ServicePlaces.Yard + 0.008f;
            Vector3 P(float ahead, float side) => Local(p.data, along + ox * ahead + oz * side, back + oz * ahead - ox * side, up);
            foreach (var m in new[] { p.near, p.far })
            {
                m.Face(P(-1.1f, -0.09f), P(0.2f, -0.09f), P(0.2f, 0.09f), P(-1.1f, 0.09f), Vector3.up, Surface.Paint, paint, 0f, 1f, 1f, 1f, 1f);
                m.Triangle(P(1.1f, 0f), P(0.2f, 0.36f), P(0.2f, -0.36f), Vector3.up, Surface.Paint, paint);
            }
        }

        /// <summary>The yard's piece between the street and the plot, one width with the drive.</summary>
        void Mouth(PlotData d, Plot p, float along, float half, float to) => Yard(d, p, along - half, along + half, 0.55f, to);

        static readonly Color32 LineWhite = new Color32(226, 224, 214, 255), LineYellow = new Color32(222, 180, 74, 255);

        void Behind(PlotData d, Plot p, float hw, float from)
        {
            var wood = new Paints { wall = new Color32(218, 198, 174, 255), roof = new Color32(176, 60, 48, 255), accent = Iron };
            Run(p, "fence_board", new Vector2(-hw + 0.25f, from), new Vector2(-hw + 0.25f, d.depth - 0.25f), wood);
            Run(p, "fence_board", new Vector2(hw - 0.25f, from), new Vector2(hw - 0.25f, d.depth - 0.25f), wood);
            Run(p, "fence_board", new Vector2(-hw + 0.25f, d.depth - 0.25f), new Vector2(hw - 0.25f, d.depth - 0.25f), wood);
        }

        void PetrolStation(PlotData d, Plot p, Paints paints, float hw)
        {
            const float to = 17.4f;
            foreach (var e in ServicePlaces.Drives(d)) Mouth(d, p, e.Along, e.Half, 4.6f);
            Yard(d, p, -20.5f, 20.5f, 4.6f, to);
            OpenHouse(d, p, "petrol", ServicePlaces.Shop, paints);
            Put(p, "canopy", ServicePlaces.Canopy.Along, ServicePlaces.Canopy.Back, 0f, paints, true, false, ServicePlaces.Yard);
            Put(p, "price_board", ServicePlaces.Prices.Along, ServicePlaces.Prices.Back, 0f, paints, true, false, 0.02f);
            Solid(d, ServicePlaces.Prices.Along, ServicePlaces.Prices.Back, 1.1f, 0.4f);
            // From afar the pumps are plain blocks; near by the real ones stand round them.
            foreach (float x in ServicePlaces.Pumps)
            {
                Crate(p.far, Local(d, x, ServicePlaces.Canopy.Back, 0.95f), d.yaw, new Vector3(0.62f, 1.7f, 0.36f), paints.accent);
                Crate(p.far, Local(d, x, ServicePlaces.Canopy.Back, 1.35f), d.yaw, new Vector3(0.64f, 0.5f, 0.38f), LineWhite);
            }
            Crate(p.far, Local(d, ServicePlaces.Charger.Along, ServicePlaces.Charger.Back, 0.9f), d.yaw, new Vector3(0.5f, 1.6f, 0.3f), LineWhite);
            // Lanes on both sides of the pumps; places for cars that wait, one with a charger.
            foreach (float s in new[] { -1f, 1f })
                for (float x = -6.6f; x < 6.6f; x += 2.2f) Mark(p, x, x + 1.2f, 11f + s * 3.65f, 11f + s * 3.65f + 0.1f, LineYellow);
            // A bay beside each pump, and the way to them from the drive one comes to first.
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in ServicePlaces.Pumps) Bay(p, x, 11f + s * ServicePlaces.Lane, true, LineWhite);
                Arrow(p, 7.4f, 11f + s * ServicePlaces.Lane, -1f, 0f, LineWhite);
                Arrow(p, -7.4f, 11f + s * ServicePlaces.Lane, -1f, 0f, LineWhite);
            }
            for (int i = 0; i < 3; i++) Mark(p, 11.2f + i * 3f, 11.3f + i * 3f, 11.9f, 16.6f, LineWhite);
            Mark(p, 14.5f, 16.9f, 12.2f, 12.3f, new Color32(96, 168, 110, 255));
            Put(p, "bin", -7.2f, 16.6f, 0f, Street, false, false, 0.06f);
            Put(p, "bin", 3.9f, 16.7f, 0f, Street, false, false, 0.06f);
            Put(p, "planter", 6.9f, 16.5f, 0f, Street, true, false, 0.06f);
            Put(p, "bench", -9.6f, 17.0f, 0f, Street, true, false, 0.06f);
            Put(p, "shed", 13f, 23.5f, 0f, new Paints { wall = new Color32(214, 204, 188, 255), roof = paints.roof, accent = paints.accent });
            var tidy = new Paints { wall = MeshBatch.White, roof = MeshBatch.White, accent = ModelLibrary.Hex("#24282C") };
            // At the ends of the pumps' island: in the lanes they said "closed" to everybody who came to fill up.
            foreach (float x in new[] { -5.3f, 5.3f }) Loosen("cone", World(d, x + (x > 0f ? 2.5f : -2.5f), 11f, 0.06f), 20f, new Paints { wall = ModelLibrary.Hex("#D9541E"), roof = MeshBatch.White, accent = Iron });
            // Green strips to the street and the neighbours.
            for (int i = 0; i < 9; i++) Grow(i % 3 == 1 ? "flowers" : "shrub", World(d, -8.6f + i * 2.15f, 2.2f + Roll(i, 85) * 0.7f), 0.7f + Roll(i, 86) * 0.4f, d.id * 131 + 40 + i);
            Grow("linden", World(d, -hw + 3f, 27f), 1.05f, d.id * 131 + 1);
            Grow("birch", World(d, -hw + 9f, 31f), 1f, d.id * 131 + 2);
            Grow("maple", World(d, hw - 4f, 30f), 1.1f, d.id * 131 + 3);
            Grow("birch", World(d, 4f, 32f), 0.95f, d.id * 131 + 4);
            Behind(d, p, hw, 18f);
            PetrolLights(d);
        }

        void CarWash(PlotData d, Plot p, Paints paints, float hw)
        {
            const float mid = 19f;
            foreach (var e in ServicePlaces.Drives(d)) Yard(d, p, e.Along - 3.4f, e.Along + 3.4f, 0.55f, mid + 3.6f);
            Yard(d, p, -13.6f, -ServicePlaces.WashHalf + 0.05f, mid - 2.6f, mid + 2.6f);
            Yard(d, p, ServicePlaces.WashHalf - 0.05f, 13.6f, mid - 2.6f, mid + 2.6f);
            Yard(d, p, -13.6f, 13.6f, 6.4f, mid - 3.6f);        // before the hall: places to wash by hand and to dry
            OpenHouse(d, p, "carwash", ServicePlaces.WashHouse, paints);
            // Arrows' worth of paint: which way in, where to stand.
            foreach (float s in new[] { -1f, 1f })
            {
                for (float x = -13f; x < -7f; x += 1.55f) Mark(p, x, x + 1f, mid + s * 1.5f - 0.06f, mid + s * 1.5f + 0.06f, LineYellow);
                Arrow(p, s * 9.4f, mid, 1f, 0f, LineWhite);
            }
            Arrow(p, -17f, 10f, 0f, 1f, LineWhite);
            for (int i = 0; i < 4; i++) Mark(p, -2.2f + i * 3.4f, -2.1f + i * 3.4f, 7.4f, 12.4f, LineWhite);
            Put(p, "bin", 9.6f, 14.9f, 0f, Street, false, false, 0.06f);
            Put(p, "bin", -10.6f, 14.7f, 0f, Street, false, false, 0.06f);
            Put(p, "bench", -12.2f, 14.8f, 0f, Street, true, false, 0.06f);
            for (int i = 0; i < 11; i++) Grow(i % 4 == 2 ? "flowers" : "shrub", World(d, -11f + i * 2.2f, 2.6f + Roll(i, 87) * 1.6f), 0.75f + Roll(i, 88) * 0.4f, d.id * 131 + 40 + i);
            Grow("maple", World(d, -6f, 3.6f), 0.95f, d.id * 131 + 1);
            Grow("linden", World(d, 6.4f, 3.4f), 0.9f, d.id * 131 + 2);
            Grow("birch", World(d, -hw + 4f, d.depth - 5f), 1.05f, d.id * 131 + 3);
            Grow("oak", World(d, hw - 5f, d.depth - 5f), 0.95f, d.id * 131 + 4);
            Grow("birch", World(d, 2f, d.depth - 3.6f), 1f, d.id * 131 + 5);
            Behind(d, p, hw, 24f);
            WashLights(d);
        }

        void Garage(PlotData d, Plot p, Paints paints, float hw)
        {
            var at = ServicePlaces.GarageHouse;
            foreach (var e in ServicePlaces.Drives(d)) Mouth(d, p, e.Along, e.Half, 2.4f);
            Yard(d, p, -11.5f, 13.6f, 2.4f, at.Back - 5.55f);
            Yard(d, p, 10.7f, 17.4f, at.Back - 5.55f, 24f);     // beside the hall, where old things gather
            OpenHouse(d, p, "garage", at, paints);
            // In line with the lift's door.
            foreach (float s in new[] { -1f, 1f })
                for (float z = 4.4f; z < at.Back - 6.8f; z += 1.55f) Mark(p, at.Along + ServicePlaces.LiftX + s * 1.5f - 0.06f, at.Along + ServicePlaces.LiftX + s * 1.5f + 0.06f, z, z + 1f, LineYellow);
            Arrow(p, at.Along + ServicePlaces.LiftX, 7.4f, 0f, 1f, LineWhite);
            for (int i = 0; i < 4; i++) Mark(p, -11.2f + i * 2.9f, -11.1f + i * 2.9f, 4.8f, 9.8f, LineWhite);
            Put(p, "bin", -2.9f, at.Back - 6f, 0f, Street, false, false, 0.06f);
            Put(p, "bench", -4.9f, at.Back - 5.2f, 0f, Street, true, false, 0.06f);
            Put(p, "shed", 14.4f, 21.4f, 0f, new Paints { wall = new Color32(206, 192, 172, 255), roof = paints.roof, accent = paints.accent });
            Stack(d, p, 12.2f, 13.4f, 5); Stack(d, p, 12.95f, 13.1f, 3); Stack(d, p, 12.5f, 14.2f, 2);
            foreach (float z in new[] { 15.3f, 16.0f }) Barrel(d, p, 12.1f, z, z > 15.5f ? new Color32(150, 54, 44, 255) : new Color32(58, 92, 138, 255));
            Loosen("cone", World(d, -7.6f, 12.2f, 0.06f), 12f, new Paints { wall = ModelLibrary.Hex("#D9541E"), roof = MeshBatch.White, accent = Iron });
            for (int i = 0; i < 5; i++) Grow(i % 3 == 1 ? "flowers" : "shrub", World(d, -17f + i * 1.9f, 1.8f + Roll(i, 89) * 0.5f), 0.7f + Roll(i, 90) * 0.4f, d.id * 131 + 40 + i);
            Grow("oak", World(d, -hw + 4.4f, 24.5f), 1.05f, d.id * 131 + 1);
            Grow("birch", World(d, -hw + 3.4f, 8f), 0.95f, d.id * 131 + 2);
            Grow("maple", World(d, 6f, 27f), 0.95f, d.id * 131 + 3);
            // Uncut grass between the old things and along the walls.
            Uncut(d, new Vector2(17.5f, 11f), new Vector2(17.5f, 24f), 0.4f, 0.2f, 10);
            Uncut(d, new Vector2(-6.8f, 11.6f), new Vector2(-6.8f, 21f), 0.45f, 0.14f, 8);
            Uncut(d, new Vector2(-6.4f, 22.7f), new Vector2(10.6f, 22.7f), 0.45f, 0.14f, 9);
            Behind(d, p, hw, 14f);
            GarageLights(d);
        }

        /// <summary>A plain upright box, far version only.</summary>
        static void Crate(MeshBatch m, Vector3 c, float yaw, Vector3 size, Color32 paint)
        {
            float a = yaw * Mathf.PI / 180f;
            Vector3 x = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * (size.x * 0.5f), z = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (size.z * 0.5f), y = Vector3.up * (size.y * 0.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Quad(c + x * s - z - y, c + x * s + z - y, c + x * s + z + y, c + x * s - z + y, x * s, Surface.Paint, paint);
                m.Quad(c + z * s - x - y, c + z * s + x - y, c + z * s + x + y, c + z * s - x + y, z * s, Surface.Paint, paint);
            }
            m.Quad(c + y - x - z, c + y + x - z, c + y + x + z, c + y - x + z, Vector3.up, Surface.Paint, paint);
        }

        /// <summary>Old tyres, one on the other.</summary>
        void Stack(PlotData d, Plot p, float along, float back, int many)
        {
            var rubber = new Color32(48, 47, 47, 255);
            for (int i = 0; i < many; i++)
            {
                float lean = (Roll(d.id * 17 + i + (int)(along * 9f), 92) - 0.5f) * 0.09f;
                Round(p.near, Local(d, along + lean, back + lean * 0.6f, ServicePlaces.Yard + 0.015f + i * 0.215f), 0.33f, 0.20f, 0.205f, 14, rubber);
            }
            Round(p.far, Local(d, along, back, ServicePlaces.Yard), 0.32f, 0.2f, 0.215f * many, 7, rubber);
            Solid(d, along, back, 0.35f, 0.35f);
        }

        void Barrel(PlotData d, Plot p, float along, float back, Color32 paint)
        {
            Round(p.near, Local(d, along, back, ServicePlaces.Yard), 0.29f, 0f, 0.88f, 14, paint);
            Round(p.far, Local(d, along, back, ServicePlaces.Yard), 0.29f, 0f, 0.88f, 7, paint);
        }

        /// <summary>An upright ring (or, without a hole, a drum), standing at `foot`.</summary>
        static void Round(MeshBatch m, Vector3 foot, float r, float hole, float high, int sides, Color32 paint)
        {
            var dark = new Color32((byte)(paint.r * 0.55f), (byte)(paint.g * 0.55f), (byte)(paint.b * 0.55f), 255);
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides, b = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)), up = Vector3.up * high, soft = Vector3.up * (high * (hole > 0f ? 0.16f : 0.02f));
                float inner = hole > 0f ? 0.92f : 0.985f;
                m.Quad(foot + p * (r * inner), foot + q * (r * inner), foot + q * r + soft, foot + p * r + soft, p + q - Vector3.up * 0.5f, Surface.Paint, dark);
                m.Quad(foot + p * r + soft, foot + q * r + soft, foot + q * r + up - soft, foot + p * r + up - soft, p + q, Surface.Paint, paint);
                m.Quad(foot + p * r + up - soft, foot + q * r + up - soft, foot + q * (r * inner) + up, foot + p * (r * inner) + up, p + q + Vector3.up, Surface.Paint, paint);
                if (hole > 0f)
                {
                    m.Quad(foot + p * (r * inner) + up, foot + q * (r * inner) + up, foot + q * hole + up * 0.97f, foot + p * hole + up * 0.97f, Vector3.up, Surface.Paint, paint);
                    m.Quad(foot + p * hole + up * 0.97f, foot + q * hole + up * 0.97f, foot + q * hole, foot + p * hole, -(p + q), Surface.Paint, dark);
                }
                else m.Triangle(foot + up, foot + p * (r * inner) + up, foot + q * (r * inner) + up, Vector3.up, Surface.Paint, paint);
            }
        }
    }
}
