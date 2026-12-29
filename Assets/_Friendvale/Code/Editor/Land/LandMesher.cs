using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Turns the map's ground height into triangles: a square is cut in halves again and again, only where
    /// the ground needs it (right-triangulated irregular network). Flat ground costs a few triangles, a
    /// hillside more, and a road's edge gets every metre.
    /// </summary>
    public sealed class LandMesher
    {
        readonly int size, grid;
        readonly ushort[] coords;     // a and b of every triangle of the full tree
        readonly int triangles, parents;

        public LandMesher(int size)
        {
            this.size = size;
            grid = size + 1;
            triangles = size * size * 2 - 2;
            parents = triangles - size * size;
            coords = new ushort[triangles * 4];
            for (int i = 0; i < triangles; i++)
            {
                int id = i + 2, ax = 0, ay = 0, bx = 0, by = 0, cx = 0, cy = 0;
                if ((id & 1) != 0) { bx = by = cx = size; } else { ax = ay = cy = size; }
                while ((id >>= 1) > 1)
                {
                    int mx = (ax + bx) >> 1, my = (ay + by) >> 1;
                    if ((id & 1) != 0) { bx = ax; by = ay; ax = cx; ay = cy; }
                    else { ax = bx; ay = by; bx = cx; by = cy; }
                    cx = mx; cy = my;
                }
                coords[i * 4] = (ushort)ax; coords[i * 4 + 1] = (ushort)ay; coords[i * 4 + 2] = (ushort)bx; coords[i * 4 + 3] = (ushort)by;
            }
        }

        public sealed class Result
        {
            public readonly List<int> points = new List<int>();   // grid index of each corner
            public readonly List<int> tris = new List<int>();
        }

        /// <summary>height and care (how much an error matters there, 1 is normal) per grid point, row by row.</summary>
        public Result Cut(float[] height, float[] care, float maxError)
        {
            var errors = new float[grid * grid];
            for (int i = triangles - 1; i >= 0; i--)
            {
                int ax = coords[i * 4], ay = coords[i * 4 + 1], bx = coords[i * 4 + 2], by = coords[i * 4 + 3];
                int mx = (ax + bx) >> 1, my = (ay + by) >> 1, cx = mx + my - ay, cy = my + ax - mx;
                int m = my * grid + mx;
                float e = Math.Abs((height[ay * grid + ax] + height[by * grid + bx]) * 0.5f - height[m]) * care[m];
                if (e > errors[m]) errors[m] = e;
                if (i < parents)
                {
                    int left = ((ay + cy) >> 1) * grid + ((ax + cx) >> 1), right = ((by + cy) >> 1) * grid + ((bx + cx) >> 1);
                    errors[m] = Math.Max(errors[m], Math.Max(errors[left], errors[right]));
                }
            }

            var r = new Result();
            var index = new Dictionary<int, int>();
            int Point(int x, int y)
            {
                int k = y * grid + x;
                if (!index.TryGetValue(k, out int n)) { index[k] = n = r.points.Count; r.points.Add(k); }
                return n;
            }
            void Split(int ax, int ay, int bx, int by, int cx, int cy)
            {
                int mx = (ax + bx) >> 1, my = (ay + by) >> 1;
                if (Math.Abs(ax - cx) + Math.Abs(ay - cy) > 1 && errors[my * grid + mx] > maxError)
                {
                    Split(cx, cy, ax, ay, mx, my);
                    Split(bx, by, cx, cy, mx, my);
                    return;
                }
                // Clockwise from above, as Unity wants.
                bool flip = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax) > 0;
                r.tris.Add(Point(ax, ay)); r.tris.Add(flip ? Point(cx, cy) : Point(bx, by)); r.tris.Add(flip ? Point(bx, by) : Point(cx, cy));
            }
            Split(0, 0, size, size, size, 0);
            Split(size, size, 0, 0, 0, size);
            return r;
        }

        /// <summary>The ground's own direction at a point.</summary>
        public static Vector3 Normal(float x, float z, float step)
        {
            float dx = MapLayout.HeightAt(x + step, z) - MapLayout.HeightAt(x - step, z);
            float dz = MapLayout.HeightAt(x, z + step) - MapLayout.HeightAt(x, z - step);
            return new Vector3(-dx, 2f * step, -dz).normalized;
        }
    }
}
