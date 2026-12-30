using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Every tree and bush of the map: the town's own (street trees, gardens) and the wild ones each land kind
    /// asks for. Makes the shared shapes, the list TreeField draws from, one flat-picture mesh per cell for the
    /// distance, and trunks one can't walk through.
    /// </summary>
    public static class PlantBuilder
    {
        const string Nature = ProjectSetup.Root + "/Art/Nature";
        static readonly string[] Shapes =
        {
            "oak0", "oak1", "oak2", "maple0", "maple1", "maple2", "linden0", "linden1", "linden2", "birch0", "birch1", "birch2",
            "apple0", "apple1", "poplar0", "poplar1", "spruce0", "spruce1", "spruce2",
            "shrub0", "shrub1", "rosebush", "wildbush", "lavender", "fern", "rock0", "rock1", "rock2", "rock3",
        };
        const int FirstSmall = 19, FirstRock = 25;
        /// <summary>Half a trunk's width in metres, by shape (tools/art/nature.py).</summary>
        static readonly float[] Girth = { .34f, .34f, .34f, .24f, .24f, .24f, .27f, .27f, .27f, .15f, .15f, .15f, .15f, .15f, .24f, .24f, .19f, .19f, .19f };

        struct Entry { public Vector3 at; public int shape; public float yaw, size; }
        static readonly List<Entry>[] cells = new List<Entry>[MapLayout.CellsPerSide * MapLayout.CellsPerSide];
        static ModelLibrary lib;

        static int ShapeOf(string kind, int seed)
        {
            seed &= 0x7fffffff;
            switch (kind)
            {
                case "oak": return seed % 3;
                case "maple": return 3 + seed % 3;
                case "linden": return 6 + seed % 3;
                case "birch": return 9 + seed % 3;
                case "apple": return 12 + seed % 2;
                case "poplar": return 14 + seed % 2;
                case "pine": case "spruce": return 16 + seed % 3;
                case "shrub": return new[] { 19, 20, 19, 21 }[seed % 4];
                case "flowers": return new[] { 23, 21, 23, 24 }[seed % 4];
                case "bush": return seed % 5 == 0 ? 21 : 22;
                case "fern": return 24;
                case "rock": return FirstRock + seed % 4;
                default: throw new Exception("Unknown plant: " + kind);
            }
        }

        public static Friendvale.PlantSet Make(string dir, TownBuilder town)
        {
            ProjectSetup.RemakeFolder(dir);
            lib = ModelLibrary.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(Nature + "/plants.bytes").bytes);
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<Entry>();
            foreach (var p in town.plants) Add(p.kind, p.at, p.yaw, p.size, p.seed);
            Wild(town);
            Rocks(town);
            Feet(town);

            var set = ScriptableObject.CreateInstance<Friendvale.PlantSet>();
            set.name = "Plants";
            set.leaves = LeafMaterial(dir + "/Leaves.mat", "Friendvale/Foliage", Nature + "/leaves.png", true);
            set.shapeNames = Shapes;
            set.near = new Mesh[Shapes.Length]; set.far = new Mesh[Shapes.Length];
            set.height = new float[Shapes.Length]; set.small = new bool[Shapes.Length];
            for (int i = 0; i < Shapes.Length; i++)
            {
                set.near[i] = MeshPacker.Plant(lib.Get(Shapes[i]), "Tree " + Shapes[i], TreeField.Sides);
                set.far[i] = MeshPacker.Plant(lib.Get(Shapes[i], true), "Tree " + Shapes[i] + " far", TreeField.Sides, true);
                MeshPacker.Save(set.near[i], $"{dir}/{set.near[i].name}.asset", false);
                MeshPacker.Save(set.far[i], $"{dir}/{set.far[i].name}.asset", false);
                set.height[i] = lib.Get(Shapes[i]).max.y + (i < FirstRock ? 0.3f : 0f);
                set.small[i] = i >= FirstSmall;
            }
            var at = new List<Vector3>(); var shape = new List<byte>(); var yaw = new List<byte>(); var size = new List<float>();
            set.cellStart = new int[cells.Length + 1];
            for (int c = 0; c < cells.Length; c++)
            {
                set.cellStart[c] = at.Count;
                foreach (var e in cells[c]) { at.Add(e.at); shape.Add((byte)e.shape); yaw.Add((byte)((int)(e.yaw / 360f * 256f) & 255)); size.Add(e.size); }
            }
            set.cellStart[cells.Length] = at.Count;
            set.at = at.ToArray(); set.shape = shape.ToArray(); set.yaw = yaw.ToArray(); set.size = size.ToArray();
            AssetDatabase.CreateAsset(set, dir + "/Plants.asset");
            Debug.Log($"[Friendvale] {at.Count} trees and bushes planted.");
            return set;
        }

        internal static Material LeafMaterial(string path, string shader, string texture, bool instancing)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (tex == null) throw new Exception("Picture missing: " + texture);
            var m = new Material(LandBuilder.Find(shader)) { name = System.IO.Path.GetFileNameWithoutExtension(path), enableInstancing = instancing };
            m.SetTexture("_BaseMap", tex);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void Add(string kind, Vector3 at, float yaw, float size, int seed)
        {
            MapLayout.CellOf(at.x, at.z, out int cx, out int cz);
            cells[cz * MapLayout.CellsPerSide + cx].Add(new Entry { at = at, shape = ShapeOf(kind, seed), yaw = yaw, size = size });
        }

        /// <summary>How much of the sky each square metre of a cell loses to the crowns above it (0 open, 1 closed).</summary>
        internal static float[] Shade(int cx, int cz, int side)
        {
            var open = new float[side * side];
            for (int i = 0; i < open.Length; i++) open[i] = 1f;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = cx + dx, nz = cz + dz;
                if (nx < 0 || nz < 0 || nx >= MapLayout.CellsPerSide || nz >= MapLayout.CellsPerSide) continue;
                foreach (var e in cells[nz * MapLayout.CellsPerSide + nx])
                {
                    if (e.shape >= FirstRock) continue;
                    var m = lib.Get(Shapes[e.shape]);
                    float r = Mathf.Max(0.8f, ((m.max.x + m.max.z) * 0.5f + 0.5f) * e.size * 0.85f), k = e.shape >= FirstSmall ? 0.35f : 0.62f;
                    float x = e.at.x - cx * MapLayout.CellSize, z = e.at.z - cz * MapLayout.CellSize, reach = r * 1.8f;
                    for (int iz = Mathf.Max(0, (int)(z - reach)); iz <= Mathf.Min(side - 1, (int)(z + reach)); iz++)
                    for (int ix = Mathf.Max(0, (int)(x - reach)); ix <= Mathf.Min(side - 1, (int)(x + reach)); ix++)
                    {
                        float ax = ix + 0.5f - x, az = iz + 0.5f - z;
                        open[iz * side + ix] *= 1f - k * Mathf.Exp(-(ax * ax + az * az) / (r * r));
                    }
                }
            }
            for (int i = 0; i < open.Length; i++) open[i] = Mathf.Min(0.75f, 1f - open[i]);
            return open;
        }

        /// <summary>Bare earth and old leaves round every trunk, dark soil under bushes, and grass that the mower or the deer left there.</summary>
        static void Feet(TownBuilder town)
        {
            foreach (var cell in cells)
                foreach (var e in cell)
                {
                    var m = lib.Get(Shapes[e.shape]);
                    float x = e.at.x, z = e.at.z;
                    if (e.shape >= FirstRock) town.feet.Rock(x, z, Mathf.Min(m.max.x, m.max.z) * e.size);
                    else if (e.shape >= FirstSmall)
                    {
                        bool low = Shapes[e.shape] == "lavender" || Shapes[e.shape] == "fern";
                        town.feet.Bush(x, z, (low ? 0.22f : m.max.x * 0.62f) * e.size, low);
                        continue;
                    }
                    else town.feet.Tree(x, z, Girth[e.shape] * e.size);
                    if (town.Bare(x, z, 0.3f)) continue;
                    int seed = LandBuilder.Hash((int)(x * 10f), (int)(z * 10f), 83);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (seed % 628) * 0.01f + i * 1.7f, foot = e.shape >= FirstRock ? Mathf.Min(m.max.x, m.max.z) * e.size * 0.9f : Girth[e.shape] * e.size * 1.7f;
                        foot += 0.06f + 0.14f * ((seed >> (i * 3)) & 7) / 7f;
                        town.Tuft(x + Mathf.Cos(a) * foot, z + Mathf.Sin(a) * foot, 0f, 4 + ((seed >> i) & 3));
                    }
                }
        }

        /// <summary>Wild trees over the whole map, as each land kind asks: one chance per 16 m², from the place itself.</summary>
        static void Wild(TownBuilder town)
        {
            var map = MapLayout.Current;
            var kinds = map.landKinds;
            var w = new float[kinds.Length];
            const int step = 4;
            for (int gz = 0; gz < MapLayout.MapSize / step; gz++)
            for (int gx = 0; gx < MapLayout.MapSize / step; gx++)
            {
                int hash = LandBuilder.Hash(gx, gz, 7);
                float x = (gx + 0.12f + 0.76f * (hash % 97) / 97f) * step, z = (gz + 0.12f + 0.76f * (hash / 97 % 97) / 97f) * step;
                MapLayout.LandAt(x, z, w);
                float expected = 0f;
                for (int k = 0; k < kinds.Length; k++)
                {
                    if (w[k] <= 0f || kinds[k].trees == null) continue;
                    foreach (var t in kinds[k].trees) expected += w[k] * t.perHectare;
                }
                float all = expected;
                // Open country gathers its trees into groves with clear land between; real woods stay as they are.
                float grove = LandBuilder.Noise(x / 90f, z / 90f, 57) * 0.7f + LandBuilder.Noise(x / 31f, z / 31f, 58) * 0.3f;
                grove = Mathf.Clamp01((grove - 0.60f) / 0.10f);
                expected *= Mathf.Lerp(0.18f + 7f * grove * grove, 1f, Mathf.Clamp01((expected - 25f) / 60f));
                float roll = hash / 9409 % 10007 / 10007f * 10000f / (step * step);   // trees a hectare this spot would need
                if (roll >= expected) continue;
                float run = 0f, share = expected / Mathf.Max(0.001f, all);
                string species = null;
                for (int k = 0; k < kinds.Length && species == null; k++)
                {
                    if (w[k] <= 0f || kinds[k].trees == null) continue;
                    foreach (var t in kinds[k].trees)
                    {
                        run += w[k] * t.perHectare * share;
                        if (roll < run) { species = t.species; break; }
                    }
                }
                if (species == null) continue;
                bool small = species == "bush" || species == "fern";
                if (town.Taken(x, z, small ? 1.2f : 3.6f)) continue;
                float size = small ? 0.8f + (hash % 13) * 0.04f : 0.85f + (hash % 11) * 0.045f;
                Add(species, new Vector3(x, MapLayout.HeightAt(x, z) - 0.04f, z), hash % 360, size, hash / 31);
            }
        }

        /// <summary>Rocks lie in groups, thickest where a land kind is stony.</summary>
        static void Rocks(TownBuilder town)
        {
            var kinds = MapLayout.Current.landKinds;
            var w = new float[kinds.Length];
            const int step = 6;
            for (int gz = 0; gz < MapLayout.MapSize / step - 1; gz++)
            for (int gx = 0; gx < MapLayout.MapSize / step - 1; gx++)
            {
                int hash = LandBuilder.Hash(gx, gz, 19);
                float x = (gx + hash % 101 / 101f) * step, z = (gz + hash / 101 % 101 / 101f) * step;
                MapLayout.LandAt(x, z, w);
                float n = 0f;
                for (int k = 0; k < kinds.Length; k++) n += w[k] * kinds[k].rocksPerHectare;
                n *= 3f * Mathf.Clamp01(LandBuilder.Noise(x / 17f, z / 17f, 44) * 2.6f - 1.2f);
                if (hash / 10201 % 9973 / 9973f >= n * step * step / 10000f || town.Taken(x, z, 2.2f)) continue;
                float size = 0.35f + 0.9f * Mathf.Pow(hash / 7 % 89 / 89f, 2f);
                Add("rock", new Vector3(x, MapLayout.HeightAt(x, z), z), hash % 360, size, hash / 53);
            }
        }

        /// <summary>All trees of n by n cells as flat pictures in one mesh; null if there are none.</summary>
        public static GameObject Flat(int cx, int cz, int n, string dir, Material mat)
        {
            var v = new List<Vector3>(); var col = new List<Color32>(); var uv = new List<Vector2>(); var corner = new List<Vector2>(); var t = new List<int>();
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize, low = float.MaxValue, high = float.MinValue;
            float wide = n * MapLayout.CellSize;
            for (int dz = 0; dz < n; dz++)
            for (int dx = 0; dx < n; dx++)
            foreach (var e in cells[(cz + dz) * MapLayout.CellsPerSide + cx + dx])
            {
                if (e.shape >= FirstSmall) continue;
                var m = lib.Get(Shapes[e.shape] + "#flat");
                int k = v.Count, tone = LandBuilder.Hash((int)(e.at.x * 7f), (int)(e.at.z * 7f), 3);
                var c = new Color32((byte)(214 + tone % 41), (byte)(222 + tone / 41 % 33), (byte)(206 + tone / 1353 % 41), 255);
                for (int i = 0; i < 4; i++)
                {
                    v.Add(new Vector3(e.at.x - ox, e.at.y, e.at.z - oz)); col.Add(c);
                    uv.Add(new Vector2(m.uv[i].x, m.uv[i].y)); corner.Add(new Vector2(m.pos[i].x, m.pos[i].y) * e.size);
                }
                foreach (int i in m.tri) t.Add(k + i);
                low = Mathf.Min(low, e.at.y); high = Mathf.Max(high, e.at.y + m.max.y * e.size);
            }
            if (t.Count == 0) return null;
            var mesh = new Mesh { name = $"FlatTrees_{cx:00}_{cz:00}" };
            if (v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetUVs(0, uv); mesh.SetUVs(1, corner); mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(new Vector3(wide * 0.5f, (low + high) * 0.5f, wide * 0.5f), new Vector3(wide + 12f, high - low + 1f, wide + 12f));
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
            var go = new GameObject($"Flat trees {cx},{cz}");
            go.transform.position = new Vector3(ox, 0f, oz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            LandBuilder.Quiet(go.AddComponent<MeshRenderer>(), mat);
            return go;
        }

        /// <summary>Trunks of one cell as simple capsules; null if it has no trees.</summary>
        public static GameObject Trunks(int cx, int cz)
        {
            GameObject go = null;
            foreach (var e in cells[cz * MapLayout.CellsPerSide + cx])
            {
                bool rock = e.shape >= FirstRock;
                if (e.shape >= FirstSmall && (!rock || e.size < 0.5f)) continue;
                if (go == null)
                {
                    go = new GameObject($"Trunks {cx},{cz}");
                    go.transform.position = new Vector3(cx * MapLayout.CellSize, 0f, cz * MapLayout.CellSize);
                }
                if (rock)
                {
                    var ball = go.AddComponent<SphereCollider>();
                    ball.radius = 1f * e.size;
                    ball.center = e.at - go.transform.position + Vector3.up * (0.15f * e.size);
                    continue;
                }
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = 0.32f * e.size; c.height = 3f;
                c.center = e.at - go.transform.position + Vector3.up * 1.4f;
            }
            return go;
        }
    }
}
