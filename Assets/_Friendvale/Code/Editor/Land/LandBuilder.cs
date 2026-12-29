using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The ground from the map data: one mesh per 128 m cell with a small map of what grows where, and a
    /// simple version of the whole world for the distance (low hills, tiny houses, one picture of the map).
    /// </summary>
    public static class LandBuilder
    {
        const int N = 128;                       // metres and paint pixels per cell
        const string Nature = ProjectSetup.Root + "/Art/Nature";
        static string dir;
        static Texture2DArray grounds;
        static Shader landShader;
        static Material farMat;
        static LandMesher fine, coarse;
        static TownBuilder town;
        static readonly float[] weights = new float[64];

        public static void Prepare(string folder, TownBuilder built)
        {
            dir = folder;
            town = built;
            ProjectSetup.RemakeFolder(dir);
            grounds = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Nature + "/land.jpg");
            landShader = Find("Friendvale/Land");
            if (grounds == null) throw new Exception("Ground sheet missing or not imported as an array: " + Nature + "/land.jpg");
            fine = new LandMesher(N);
            coarse = new LandMesher(32);
        }

        internal static Shader Find(string name)
        {
            var s = Shader.Find(name);
            if (s == null) throw new Exception("Shader not found: " + name);
            if (ShaderUtil.ShaderHasError(s))
            {
                foreach (var m in ShaderUtil.GetShaderMessages(s)) Debug.LogError($"[Friendvale] {name}: {m.message} ({m.file}:{m.line}) {m.platform}");
                throw new Exception("Shader has errors: " + name);
            }
            return s;
        }

        // ---------------------------------------------------------------- what the ground is like at a point

        struct Soil { public float lawn, forest, stone, dry; public float grass; public int k; }

        /// <summary>How much a point belongs to the town's kept green: 1 inside, fading out at its edge.</summary>
        static float Kept(float x, float z)
        {
            var t = MapLayout.Current.town;
            float edge = t.radius * 0.93f + (Noise(x / 34f, z / 34f, 5) - 0.5f) * 26f;
            float d = MapLayout.Distance(x, z, t.x, t.z);
            return Mathf.Clamp01((edge - d) / 14f);
        }

        static Soil At(float x, float z, float steep)
        {
            var kinds = MapLayout.Current.landKinds;
            MapLayout.LandAt(x, z, weights);
            var s = new Soil();
            float g = 0f;
            for (int i = 0; i < kinds.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                var m = kinds[i].ground;
                float sum = Mathf.Max(0.001f, m.grass + m.dry + m.forest + m.rock), w = weights[i];
                g += w * (m.grass + m.dry) / sum; s.dry += w * m.dry / sum; s.forest += w * m.forest / sum; s.stone += w * m.rock / sum;
                s.grass += w * kinds[i].grass;
            }
            float n = Noise(x / 23f, z / 23f, 61), fineN = Noise(x / 5f, z / 5f, 62);
            // Patches, not an even mix: forest floor and stone gather, meadow shows between them.
            s.forest = Mathf.Clamp01(s.forest * (0.55f + 0.9f * (0.6f * n + 0.4f * fineN)));
            s.stone = Mathf.Clamp01(s.stone * (0.2f + 1.5f * (0.5f * n + 0.5f * fineN)) + Mathf.Clamp01((steep - 0.42f) * 3f));
            s.dry = Mathf.Clamp01(s.dry * (0.4f + 1.2f * n));
            float kept = Kept(x, z);
            s.lawn = kept;
            float rest = 1f - kept;
            s.forest *= rest; s.stone *= rest; s.dry *= rest;
            float over = s.lawn + s.forest + s.stone;
            if (over > 1f) { s.lawn /= over; s.forest /= over; s.stone /= over; }
            return s;
        }

        internal static float Noise(float x, float z, int salt)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float u = x - xi, v = z - zi;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi, salt), H(xi + 1, zi, salt), u), Mathf.Lerp(H(xi, zi + 1, salt), H(xi + 1, zi + 1, salt), u), v);
        }

        static float H(int x, int z, int salt) => (Hash(x, z, salt) & 0xFFFF) / 65535f;

        internal static int Hash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + salt * 974634611);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0x7fffffff);
            }
        }

        // ---------------------------------------------------------------- one real cell

        public static GameObject Cell(int cx, int cz)
        {
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;
            int grid = N + 1;
            var h = new float[grid * grid];
            var care = new float[grid * grid];
            for (int z = 0; z < grid; z++)
            for (int x = 0; x < grid; x++)
            {
                float wx = ox + x, wz = oz + z;
                h[z * grid + x] = MapLayout.HeightAt(wx, wz) - UnderRoad(wx, wz, out bool near);
                care[z * grid + x] = near ? 3f : 1f;
            }
            var cut = fine.Cut(h, care, 0.14f);

            int count = cut.points.Count;
            var pos = new List<Vector3>(count); var nrm = new List<Vector3>(count); var uv = new List<Vector2>(count);
            foreach (int p in cut.points)
            {
                int x = p % grid, z = p / grid;
                pos.Add(new Vector3(x, h[p], z));
                nrm.Add(LandMesher.Normal(ox + x, oz + z, 1.5f));
                uv.Add(new Vector2(x / (float)N, z / (float)N));
            }
            var tris = new List<int>(cut.tris);
            int solid = tris.Count;
            Skirt(pos, nrm, uv, null, tris, solid, N, 0.8f);

            var mesh = new Mesh { name = $"Land_{cx:00}_{cz:00}" };
            mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", true);

            var paint = new Color32[N * N];
            var growth = new byte[N * N];
            var shade = PlantBuilder.Shade(cx, cz, N);
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                float wx = ox + x + 0.5f, wz = oz + z + 0.5f;
                float gx = h[z * grid + x + 1] - h[z * grid + x], gz = h[(z + 1) * grid + x] - h[z * grid + x];
                var s = At(wx, wz, Mathf.Sqrt(gx * gx + gz * gz));
                if (s.lawn < 0.99f && town.Lawn(wx, wz, 0.4f)) { s.lawn = 1f; s.forest = s.stone = s.dry = 0f; }
                float dim = shade[z * N + x];
                paint[z * N + x] = new Color(s.lawn, s.forest, s.stone, 0.5f + 0.5f * s.dry * (1f - dim) - 0.5f * dim);
                growth[z * N + x] = Growth(wx, wz, s);
            }
            var map = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = $"LandMap_{cx:00}_{cz:00}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            map.SetPixels32(paint);
            map.Apply(false, false);
            Forget(map);
            AssetDatabase.CreateAsset(map, $"{dir}/{map.name}.asset");
            var mat = new Material(landShader) { name = $"Land_{cx:00}_{cz:00}" };
            mat.SetTexture("_Grounds", grounds);
            mat.SetTexture("_Map", map);
            AssetDatabase.CreateAsset(mat, $"{dir}/{mat.name}.mat");

            var go = new GameObject($"Land {cx},{cz}");
            go.transform.position = new Vector3(ox, 0f, oz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Quiet(go.AddComponent<MeshRenderer>(), mat);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            var land = go.AddComponent<Friendvale.LandCell>();
            land.cx = cx; land.cz = cz; land.growth = growth;
            land.Register();
            return go;
        }

        /// <summary>The game needs no readable copy of this picture.</summary>
        static void Forget(Texture2D t)
        {
            var so = new SerializedObject(t);
            var p = so.FindProperty("m_IsReadable");
            if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        internal static void Quiet(MeshRenderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>The ground dips a little under country roads and lanes, so it never shows through them.</summary>
        static float UnderRoad(float x, float z, out bool near)
        {
            near = false;
            float dip = 0f;
            foreach (var r in MapLayout.Current.roads)
            {
                if (!r.built || r.kind == "flyover") continue;
                float half = r.width * 0.5f + (r.kind == "street" ? StreetMesher.WalkEnd - 1f : 0f);
                float d = MapLayout.NearestOnRoad(r, x, z, half + 8f, out _, out _);
                if (d > half + 7f) continue;
                near = true;
                dip = Mathf.Max(dip, 0.12f * Mathf.Clamp01((half + 1.3f - d) / 0.8f));
            }
            return dip;
        }

        /// <summary>A short curtain down all four edges, so neighbours with other triangles never show a crack.</summary>
        static void Skirt(List<Vector3> pos, List<Vector3> nrm, List<Vector2> uv, List<Color32> col, List<int> tris, int solid, float size, float deep)
        {
            var open = new HashSet<long>();
            for (int i = 0; i < solid; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[i + e], b = tris[i + (e + 1) % 3];
                    if (!open.Remove(((long)b << 32) | (uint)a)) open.Add(((long)a << 32) | (uint)b);
                }
            foreach (long k in open)
            {
                int a = (int)(k >> 32), b = (int)(k & 0xffffffff), s = pos.Count;
                foreach (int i in new[] { a, b })
                {
                    pos.Add(pos[i] + Vector3.down * deep); nrm.Add(nrm[i]); uv.Add(uv[i]);
                    if (col != null) col.Add(col[i]);
                }
                tris.Add(a); tris.Add(s + 1); tris.Add(b); tris.Add(a); tris.Add(s); tris.Add(s + 1);
            }
        }

        static byte Growth(float x, float z, Soil s)
        {
            if (s.lawn > 0.5f || town.Taken(x, z, 0.7f)) return 0;
            int hash = Hash(Mathf.FloorToInt(x), Mathf.FloorToInt(z), 71);
            float roll = hash % 1000 / 1000f, roll2 = hash / 1000 % 1000 / 1000f;
            var kinds = MapLayout.Current.landKinds;
            // Flowers come in drifts.
            float run = 0f;
            for (int c = 0; c < MapLayout.FlowerColors.Length; c++)
            {
                float f = 0f;
                for (int k = 0; k < kinds.Length; k++)
                {
                    if (weights[k] <= 0f || kinds[k].flowers == null) continue;
                    foreach (var fg in kinds[k].flowers) if (fg.color == MapLayout.FlowerColors[c]) f += weights[k] * fg.density;
                }
                if (f <= 0f) continue;
                f *= Mathf.Clamp01(Noise(x / 11f + c * 7f, z / 11f, 90 + c) * 2.4f - 0.9f);
                run += f * 0.8f;
                if (roll < run) return (byte)(3 + c);
            }
            if (roll < run + 0.02f * (1f - s.forest)) return 8;
            float grass = s.grass * (0.55f + 0.75f * Noise(x / 7f, z / 7f, 83)) * (1f - 0.55f * s.stone);
            if (roll2 >= grass) return 0;
            return (byte)(Noise(x / 13f, z / 13f, 84) + s.dry * 0.25f > 0.74f ? 2 : 1);
        }

        // ---------------------------------------------------------------- the distance

        const int Pixels = 1024;
        static readonly Color32 Lawn = new Color32(97, 115, 60, 255), Meadow = new Color32(98, 112, 56, 255), Dry = new Color32(126, 120, 62, 255),
            Forest = new Color32(84, 90, 50, 255), Stone = new Color32(127, 123, 102, 255), Road = new Color32(98, 97, 95, 255), Lane = new Color32(128, 108, 82, 255);

        /// <summary>One picture of the world from above: 2 m a pixel, roads included.</summary>
        public static void FarPicture()
        {
            float m = MapLayout.MapSize / Pixels;
            var px = new Color32[Pixels * Pixels];
            int side = (int)MapLayout.CellSize, across = side / 2;
            var shade = new float[MapLayout.CellsPerSide * MapLayout.CellsPerSide][];
            for (int c = 0; c < shade.Length; c++) shade[c] = PlantBuilder.Shade(c % MapLayout.CellsPerSide, c / MapLayout.CellsPerSide, side);
            for (int z = 0; z < Pixels; z++)
            for (int x = 0; x < Pixels; x++)
            {
                float wx = (x + 0.5f) * m, wz = (z + 0.5f) * m;
                var s = At(wx, wz, 0f);
                var c = Color.Lerp(Meadow, Dry, s.dry);
                c = Color.Lerp(c, Lawn, s.lawn); c = Color.Lerp(c, Forest, s.forest); c = Color.Lerp(c, Stone, s.stone);
                c *= 0.88f + 0.24f * Noise(wx / 37f, wz / 37f, 33);
                foreach (var r in MapLayout.Current.roads)
                {
                    if (!r.built || r.kind == "flyover") continue;
                    float half = r.width * 0.5f, d = MapLayout.NearestOnRoad(r, wx, wz, half + 1f, out _, out _);
                    if (d <= half + 1f) c = Color.Lerp(r.kind == "lane" ? Lane : Road, c, Mathf.Clamp01(d - half));
                }
                c *= 1f - 0.55f * shade[z / across * MapLayout.CellsPerSide + x / across][z % across * 2 * side + x % across * 2];
                c.a = 1f;
                px[z * Pixels + x] = c;
            }
            // A white corner for things that bring their own colour (tiny houses).
            for (int z = 0; z < 16; z++) for (int x = 0; x < 16; x++) px[z * Pixels + x] = new Color32(255, 255, 255, 255);
            var tex = new Texture2D(Pixels, Pixels, TextureFormat.RGB24, true, false) { name = "WorldFromAbove", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            EditorUtility.CompressTexture(tex, TextureFormat.ASTC_6x6, TextureCompressionQuality.Normal);
            Forget(tex);
            AssetDatabase.CreateAsset(tex, dir + "/WorldFromAbove.asset");
            farMat = new Material(Find("Friendvale/FarLand")) { name = "FarLand" };
            farMat.SetTexture("_BaseMap", tex);
            AssetDatabase.CreateAsset(farMat, dir + "/FarLand.mat");
        }

        /// <summary>Several cells' simple land with its tiny houses, as one object: from cell (x0, z0), n by n.</summary>
        public static GameObject FarPiece(int x0, int z0, int n)
        {
            var origin = new Vector3(x0 * MapLayout.CellSize, 0f, z0 * MapLayout.CellSize);
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color32>(); var cell = new List<Vector2>(); var tris = new List<int>();
            for (int cz = z0; cz < z0 + n; cz++)
            for (int cx = x0; cx < x0 + n; cx++)
            {
                var one = FarCell(cx, cz);
                int k = pos.Count;
                var move = new Vector3((cx - x0) * MapLayout.CellSize, 0f, (cz - z0) * MapLayout.CellSize);
                foreach (var p in one.pos) { pos.Add(p + move); cell.Add(new Vector2(cx, cz)); }
                nrm.AddRange(one.nrm); uv.AddRange(one.uv); col.AddRange(one.col);
                foreach (int i in one.tris) tris.Add(k + i);
            }
            var mesh = new Mesh { name = $"Far_{x0:00}_{z0:00}" };
            if (pos.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetColors(col); mesh.SetUVs(0, uv); mesh.SetUVs(1, cell); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
            var go = new GameObject($"Far {x0},{z0}");
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Quiet(go.AddComponent<MeshRenderer>(), farMat);
            return go;
        }

        /// <summary>Something to stand on in a cell that has no real scene.</summary>
        public static GameObject FarFloor(int cx, int cz)
        {
            var one = FarCell(cx, cz);
            var mesh = new Mesh { name = $"FarFloor_{cx:00}_{cz:00}" };
            mesh.SetVertices(one.pos); mesh.SetTriangles(one.tris, 0);
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", true);
            var go = new GameObject($"Floor {cx},{cz}");
            go.transform.position = new Vector3(cx * MapLayout.CellSize, 0f, cz * MapLayout.CellSize);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        sealed class Simple
        {
            public readonly List<Vector3> pos = new List<Vector3>(), nrm = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color32> col = new List<Color32>();
            public readonly List<int> tris = new List<int>();
        }

        static Simple FarCell(int cx, int cz)
        {
            const int n = 32, grid = n + 1;
            const float step = 4f;
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;
            var h = new float[grid * grid]; var care = new float[grid * grid];
            for (int z = 0; z < grid; z++)
            for (int x = 0; x < grid; x++) { h[z * grid + x] = MapLayout.HeightAt(ox + x * step, oz + z * step); care[z * grid + x] = 1f; }
            var cut = coarse.Cut(h, care, 0.7f);
            var one = new Simple();
            var pos = one.pos; var nrm = one.nrm; var uv = one.uv; var col = one.col; var tris = one.tris;
            foreach (int p in cut.points)
            {
                float x = p % grid * step, z = p / grid * step;
                pos.Add(new Vector3(x, h[p], z));
                nrm.Add(LandMesher.Normal(ox + x, oz + z, 4f));
                uv.Add(new Vector2((ox + x) / MapLayout.MapSize, (oz + z) / MapLayout.MapSize));
                col.Add(new Color32(255, 255, 255, 255));
            }
            tris.AddRange(cut.tris);
            Skirt(pos, nrm, uv, col, tris, tris.Count, MapLayout.CellSize, 2.5f);
            foreach (var p in town.plots) TinyHouse(p, cx, cz, new Vector3(ox, 0f, oz), pos, nrm, uv, col, tris);
            return one;
        }

        /// <summary>Walls and a pitched roof in the house's own colours: 10 triangles.</summary>
        static void TinyHouse(TownBuilder.Plot p, int cx, int cz, Vector3 origin, List<Vector3> pos, List<Vector3> nrm, List<Vector2> uv, List<Color32> col, List<int> tris)
        {
            MapLayout.CellOf(p.origin.x, p.origin.z, out int px, out int pz);
            if (px != cx || pz != cz || string.IsNullOrEmpty(p.data.wall) || p.far.pos.Count == 0) return;
            var d = p.data;
            bool big = d.building == "townhall" || d.building == "school";
            float hw = big ? 11f : 5.6f, dp = big ? 10f : 8f, wall = big ? 4.2f : 2.9f, top = wall + (big ? 2.6f : 2.3f), z0 = d.setback;
            Vector3 P(float along, float back, float up)
            {
                MapLayout.PlotPoint(d, along, back, out float x, out float z);
                return new Vector3(x - origin.x, p.origin.y + up, z - origin.z);
            }
            var middle = P(0f, z0 + dp * 0.5f, 1f);
            void Face(Color32 c, params Vector3[] q)
            {
                var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized;
                bool flip = Vector3.Dot(n, q[0] - middle) < 0f;
                int k = pos.Count;
                foreach (var v in q) { pos.Add(v); nrm.Add(flip ? -n : n); uv.Add(new Vector2(6f / Pixels, 6f / Pixels)); col.Add(c); }
                for (int i = 1; i + 1 < q.Length; i++) { tris.Add(k); tris.Add(flip ? k + i + 1 : k + i); tris.Add(flip ? k + i : k + i + 1); }
            }
            Color32 Dim(Color32 c, float f) => new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), 255);
            Color32 w = Dim(ModelLibrary.Hex(d.wall), 0.88f), r = Dim(ModelLibrary.Hex(d.roof), 0.74f);
            float e = 0.5f;
            Face(w, P(-hw, z0, 0f), P(hw, z0, 0f), P(hw, z0, wall), P(-hw, z0, wall));
            Face(w, P(-hw, z0 + dp, 0f), P(hw, z0 + dp, 0f), P(hw, z0 + dp, wall), P(-hw, z0 + dp, wall));
            foreach (float s in new[] { -hw, hw })
                Face(w, P(s, z0, 0f), P(s, z0 + dp, 0f), P(s, z0 + dp, wall), P(s, z0 + dp * 0.5f, top), P(s, z0, wall));
            Face(r, P(-hw - e, z0 - e, wall - 0.2f), P(hw + e, z0 - e, wall - 0.2f), P(hw + e, z0 + dp * 0.5f, top), P(-hw - e, z0 + dp * 0.5f, top));
            Face(r, P(-hw - e, z0 + dp + e, wall - 0.2f), P(hw + e, z0 + dp + e, wall - 0.2f), P(hw + e, z0 + dp * 0.5f, top), P(-hw - e, z0 + dp * 0.5f, top));
        }
    }
}
