using System;
using System.Collections.Generic;
using Friendvale.World.Map;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Paints the map from the map data: land, woods, roads and houses in calm flat colours, north up. The big map and the little
    /// round one both show this one picture, so it follows every change of the map data by itself. Plain C#.
    /// </summary>
    public sealed class MapPainter
    {
        readonly int size;
        readonly float k;               // pixels a metre
        readonly float mapSize;
        readonly float[] r, g, b;

        MapPainter(int size, float mapSize)
        {
            this.size = size;
            this.mapSize = mapSize;
            k = size / mapSize;
            r = new float[size * size];
            g = new float[size * size];
            b = new float[size * size];
        }

        struct Paint
        {
            public float R, G, B;
            public static implicit operator Paint(int hex) => new Paint { R = hex >> 16 & 255, G = hex >> 8 & 255, B = hex & 255 };
        }

        /// <summary>Red, green, blue for each pixel, the upper left first.</summary>
        public static byte[] Make(MapData map, IEnumerable<PlotData> more, int size)
        {
            var p = new MapPainter(size, map.mapSize);
            p.Fill(0xC2DDA0);
            foreach (var l in map.lands) if (!Wooded(l.kind)) p.Patch(l, Open(l.kind), 0f);
            foreach (var l in map.lands) if (Wooded(l.kind)) p.Patch(l, 0x9CC67C, 6f);
            foreach (var l in map.lands) if (Wooded(l.kind)) p.Trees(l);

            var square = map.town.square;
            if (map.town.built) p.Slab(square.x, square.z, square.width, square.depth, 0f, 0xA9D186);
            foreach (var road in map.roads) if (road.built) p.Road(road, 5.5f, 0x93B07E);
            foreach (var road in map.roads) if (road.built && road.kind != "flyover") p.Road(road, 2f, 0xFFFFFF);
            foreach (var road in map.roads) if (road.built && road.kind == "flyover") { p.Road(road, 6f, 0x9FA79F); p.Road(road, 2f, 0xFFFFFF); }
            if (map.town.built)
            {
                p.Line(square.x, square.z - square.depth * 0.5f, square.x, square.z + square.depth * 0.5f, 5f, 0xF4F0E3);
                p.Line(square.x - square.width * 0.5f, square.z, square.x + square.width * 0.5f, square.z, 5f, 0xF4F0E3);
                foreach (var plot in map.town.plots) p.House(plot);
            }
            foreach (var plot in more) p.House(plot);

            var bytes = new byte[size * size * 3];
            for (int i = 0; i < size * size; i++)
            {
                bytes[i * 3] = (byte)(p.r[i] + 0.5f);
                bytes[i * 3 + 1] = (byte)(p.g[i] + 0.5f);
                bytes[i * 3 + 2] = (byte)(p.b[i] + 0.5f);
            }
            return bytes;
        }

        static bool Wooded(string kind) => kind.Contains("wood") || kind.Contains("pine") || kind.Contains("birch");

        static Paint Open(string kind) => kind == "wildflowers" ? 0xD9D98E : kind == "drymeadow" ? 0xD6D389 : kind == "farmland" ? 0xCFD98B : kind == "rockyhill" ? 0xC3C9A4 : 0xC2DDA0;

        void Fill(Paint c)
        {
            for (int i = 0; i < r.Length; i++) { r[i] = c.R; g[i] = c.G; b[i] = c.B; }
        }

        /// <summary>Covers pixels around a place where `inside` (metres to the edge, positive inside) says so, with soft edges.</summary>
        void Cover(float x0, float z0, float x1, float z1, Func<float, float, float> inside, Paint c, float share = 1f)
        {
            int left = Math.Max(0, (int)(x0 * k) - 1), right = Math.Min(size - 1, (int)(x1 * k) + 1);
            int up = Math.Max(0, (int)((mapSize - z1) * k) - 1), down = Math.Min(size - 1, (int)((mapSize - z0) * k) + 1);
            for (int y = up; y <= down; y++)
            {
                float z = mapSize - (y + 0.5f) / k;
                for (int x = left; x <= right; x++)
                {
                    float a = inside((x + 0.5f) / k, z) * k + 0.5f;
                    if (a <= 0f) continue;
                    a = Math.Min(1f, a) * share;
                    int i = y * size + x;
                    r[i] += (c.R - r[i]) * a;
                    g[i] += (c.G - g[i]) * a;
                    b[i] += (c.B - b[i]) * a;
                }
            }
        }

        static float Any(int i, int seed)
        {
            double v = Math.Sin(i * 12.9898 + seed * 78.233) * 43758.5453;
            return (float)(v - Math.Floor(v));
        }

        /// <summary>A patch of land with a soft wavy edge.</summary>
        void Patch(LandArea l, Paint c, float grow)
        {
            float a1 = Any(1, l.id) * 6.28f, a2 = Any(2, l.id) * 6.28f, a3 = Any(3, l.id) * 6.28f, most = (l.radius + grow) * 1.15f;
            Cover(l.x - most, l.z - most, l.x + most, l.z + most, (x, z) =>
            {
                float dx = x - l.x, dz = z - l.z, d = MathF.Sqrt(dx * dx + dz * dz), a = MathF.Atan2(dz, dx);
                float edge = (l.radius + grow) * (1f + 0.05f * MathF.Sin(a * 2f + a1) + 0.045f * MathF.Sin(a * 3f + a2) + 0.03f * MathF.Sin(a * 5f + a3));
                return edge - d;
            }, c);
        }

        void Trees(LandArea l)
        {
            int n = (int)(l.radius * l.radius / 80f);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float a = Any(i, l.id + 7) * 6.2832f, far = MathF.Sqrt(Any(i, l.id + 31)) * l.radius * 0.95f, t = 2.8f + Any(i, l.id + 3) * 2.2f;
                    float x = l.x + MathF.Cos(a) * far + (pass == 0 ? t * 0.22f : 0f), z = l.z + MathF.Sin(a) * far - (pass == 0 ? t * 0.3f : 0f);
                    Cover(x - t, z - t, x + t, z + t, (px, pz) => t - MathF.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z)), pass == 0 ? 0x6B9C55 : 0x7FB064);
                }
        }

        void Slab(float x, float z, float w, float d, float yaw, Paint c)
        {
            float a = yaw * MathF.PI / 180f, cos = MathF.Cos(a), sin = MathF.Sin(a), most = (w + d) * 0.5f;
            Cover(x - most, z - most, x + most, z + most, (px, pz) =>
            {
                float dx = px - x, dz = pz - z, u = dx * cos - dz * sin, v = dx * sin + dz * cos;
                return Math.Min(w * 0.5f - Math.Abs(u), d * 0.5f - Math.Abs(v));
            }, c);
        }

        /// <summary>A house stands behind its front garden. The front faces the street.</summary>
        void House(PlotData p)
        {
            if (p.building == "park" || p.building == "pond") return;
            float w = Math.Min(p.width * 0.62f, 17f), d = Math.Min(p.depth * 0.4f, 11f), back = p.setback + d * 0.5f, a = p.yaw * MathF.PI / 180f;
            float x = p.x + MathF.Sin(a) * back, z = p.z + MathF.Cos(a) * back;
            if (ServicePlaces.Is(p.building))
            {
                // Its paved yard, the house at the back and, at the pumps, the roof over them.
                void Part(ServicePlaces.Spot s, float wide, float deep, Paint c) { ServicePlaces.At(p, s, out float px, out float pz, out float turn); Slab(px, pz, wide, deep, turn, c); }
                Part(new ServicePlaces.Spot(0f, p.depth * 0.45f), p.width * 0.9f, p.depth * 0.82f, 0xD9D6CC);
                if (p.building == ServicePlaces.Garage) Part(ServicePlaces.GarageHouse, 16f, 10f, 0x6F8396);
                else if (p.building == ServicePlaces.CarWash) Part(ServicePlaces.WashHouse, 13f, 6f, 0x6F8396);
                else { Part(ServicePlaces.Shop, 12f, 7f, 0x6F8396); Part(ServicePlaces.Canopy, 13f, 7.5f, 0xF2EFE6); }
                return;
            }
            if (p.building == "playground") { Slab(x, z, 14f, 14f, p.yaw, 0xE3D3A2); return; }
            bool shop = p.building.StartsWith("shop") || p.building == "school";
            Slab(x + 0.8f, z - 1f, w, d, p.yaw, 0x8FAF77);      // a little shade
            Slab(x, z, w, d, p.yaw, shop ? 0x6F8396 : 0xCF8A69);
        }

        void Line(float x0, float z0, float x1, float z1, float wide, Paint c)
        {
            float half = wide * 0.5f, dx = x1 - x0, dz = z1 - z0, len = Math.Max(1e-4f, dx * dx + dz * dz);
            Cover(Math.Min(x0, x1) - half, Math.Min(z0, z1) - half, Math.Max(x0, x1) + half, Math.Max(z0, z1) + half, (x, z) =>
            {
                float t = Math.Clamp(((x - x0) * dx + (z - z0) * dz) / len, 0f, 1f), ex = x - x0 - dx * t, ez = z - z0 - dz * t;
                return half - MathF.Sqrt(ex * ex + ez * ez);
            }, c);
        }

        void Road(RoadData road, float more, Paint c)
        {
            for (int i = 0; i + 1 < road.points.Length; i++)
                Line(road.points[i].x, road.points[i].z, road.points[i + 1].x, road.points[i + 1].z, road.width + more, c);
        }
    }
}
