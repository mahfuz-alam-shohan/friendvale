using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Trees, grass and flowers for phones, made from code and textures drawn here.
    ///
    /// A tree is a trunk with branches and a crown of leaf cards (small crossed squares showing a
    /// cluster of leaves or needles, cut out by the texture's alpha). Crown normals point out from
    /// the crown's middle, so a crown shades like one soft shape. Kinds: oak (broad round crown),
    /// birch (white bark, light airy crown), pine (tiers of needle branches), poplar (tall and narrow).
    ///
    /// Each kind has three shapes made once and shared by every tree in the world (placed with its
    /// own turn and size), so trees cost little memory. Each shape has a near and a far version and
    /// is hidden past the fog.
    /// </summary>
    public static class TreeKit
    {
        public const int ShapesPerSpecies = 3;
        public static readonly string[] Species = { "oak", "birch", "pine", "poplar" };

        static readonly Dictionary<string, Mesh[]> meshes = new Dictionary<string, Mesh[]>(); // species -> [shape * 2 + lod]
        static Material bark, birchBark, leaves, leavesDeep, birchLeaves, needles, poplarLeaves;
        public static GameObject GrassPrefab;
        public static readonly Dictionary<string, GameObject> FlowerPrefabs = new Dictionary<string, GameObject>();

        public static void Prepare(string texDir, string matDir, string meshDir, Material barkMat)
        {
            meshes.Clear();
            FlowerPrefabs.Clear();
            bark = barkMat;
            var leafTex = Save(DrawLeaves(), texDir + "/leaves.png");
            var needleTex = Save(DrawNeedles(), texDir + "/needles.png");
            var birchTex = Save(DrawBirchBark(), texDir + "/birchbark.png");
            leaves = CutoutMaterial(matDir + "/LeafCards.mat", leafTex, new Color(0.88f, 0.96f, 0.82f));
            leavesDeep = CutoutMaterial(matDir + "/LeafCardsDeep.mat", leafTex, new Color(0.72f, 0.84f, 0.7f));
            birchLeaves = CutoutMaterial(matDir + "/BirchLeaves.mat", leafTex, new Color(1.08f, 1.12f, 0.78f));
            poplarLeaves = CutoutMaterial(matDir + "/PoplarLeaves.mat", leafTex, new Color(0.8f, 0.92f, 0.7f));
            needles = CutoutMaterial(matDir + "/PineNeedles.mat", needleTex, new Color(0.85f, 0.95f, 0.85f));
            birchBark = ProjectSetup.MakeLitMaterial(matDir + "/BirchBark.mat", "BirchBark", Color.white, null, Vector2.one, 0.15f);
            birchBark.SetTexture("_BaseMap", birchTex);
            EditorUtility.SetDirty(birchBark);

            foreach (var sp in Species)
            {
                var list = new Mesh[ShapesPerSpecies * 2];
                for (int s = 0; s < ShapesPerSpecies; s++)
                for (int lod = 0; lod < 2; lod++)
                {
                    var mesh = BuildShape(sp, s, lod);
                    mesh.name = $"Tree_{sp}{s}_LOD{lod}";
                    AssetDatabase.CreateAsset(mesh, $"{meshDir}/{mesh.name}.asset");
                    list[s * 2 + lod] = mesh;
                }
                meshes[sp] = list;
            }

            // Grass clumps and flowers for the ground near the player (drawn by the terrain, instanced).
            var grassTex = Save(DrawGrass(), texDir + "/grass.png");
            var grassMat = CutoutMaterial(matDir + "/GrassClump.mat", grassTex, new Color(0.86f, 0.95f, 0.8f));
            GrassPrefab = ClumpPrefab("GrassClump", ClumpMesh(meshDir + "/GrassClump.asset", 0.9f, 0.55f, 3), grassMat, meshDir);
            var flowerTex = Save(DrawFlowers(), texDir + "/flowers.png");
            var flowerMesh = ClumpMesh(meshDir + "/FlowerClump.asset", 0.5f, 0.42f, 2);
            var tints = new Dictionary<string, Color>
            {
                { "white", new Color(1f, 1f, 0.97f) }, { "yellow", new Color(1f, 0.86f, 0.25f) },
                { "purple", new Color(0.72f, 0.5f, 0.95f) }, { "red", new Color(0.95f, 0.3f, 0.25f) },
                { "blue", new Color(0.5f, 0.65f, 1f) },
            };
            foreach (var pair in tints)
            {
                var m = CutoutMaterial($"{matDir}/Flowers_{pair.Key}.mat", flowerTex, pair.Value);
                FlowerPrefabs[pair.Key] = ClumpPrefab("Flowers_" + pair.Key, flowerMesh, m, meshDir);
            }
        }

        /// A tree of a kind at pos (already on the ground), turned by yaw, scaled by size.
        public static GameObject Tree(string species, Vector3 pos, float yaw, float size, int seed)
        {
            if (!meshes.TryGetValue(species, out var list)) list = meshes["oak"];
            int shape = (int)((uint)seed % ShapesPerSpecies);
            Material wood = species == "birch" ? birchBark : bark;
            Material leaf = species == "birch" ? birchLeaves : species == "pine" ? needles : species == "poplar" ? poplarLeaves
                          : ((uint)seed / 7) % 3 == 0 ? leavesDeep : leaves;

            var root = new GameObject("Tree " + species);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = Vector3.one * size;

            var renderers = new Renderer[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var go = new GameObject("LOD" + lod);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = list[shape * 2 + lod];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { wood, leaf };
                r.shadowCastingMode = ShadowCastingMode.On;
                renderers[lod] = r;
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(0.12f, new[] { renderers[0] }),
                new LOD(0.04f, new[] { renderers[1] }), // hidden past ~200 m, where the fog has covered it
            });
            group.RecalculateBounds();

            var c = root.AddComponent<CapsuleCollider>();
            c.radius = 0.35f;
            c.height = 3f;
            c.center = new Vector3(0f, 1.5f, 0f);
            return root;
        }

        // ---------------------------------------------------------------- tree shapes

        sealed class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> wood = new List<int>();
            public readonly List<int> leaf = new List<int>();
        }

        static Mesh BuildShape(string species, int shape, int lod)
        {
            int seed = 7001 + shape * 31 + System.Array.IndexOf(Species, species) * 997;
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new Builder();

            switch (species)
            {
                case "pine": Pine(b, R, shape, lod); break;
                case "birch": Broadleaf(b, R, lod, 9f + shape * 1.2f, 0.15f, 1.7f + R() * 0.5f, 1.55f, 0.75f, 34, 1.3f); break;
                case "poplar": Broadleaf(b, R, lod, 13f + shape * 1.5f, 0.22f, 1.5f + R() * 0.3f, 3.0f, 0.5f, 40, 1.7f); break;
                default: Broadleaf(b, R, lod, 7.5f + shape * 1.1f, 0.24f + shape * 0.03f, 2.6f + R() * 1.0f, 0.85f, 0.55f, 40, 2.1f); break;
            }

            var mesh = new Mesh();
            mesh.SetVertices(b.v);
            mesh.SetNormals(b.n);
            mesh.SetUVs(0, b.uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(b.wood, 0);
            mesh.SetTriangles(b.leaf, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// Oak, birch, poplar: a crown shaped as an egg (rx wide, rx * tall high) on a trunk.
        static void Broadleaf(Builder b, System.Func<float> R, int lod, float height, float trunkR, float rx, float tall, float trunkShare, int clusters, float card)
        {
            float ry = rx * tall;
            var crown = new Vector3((R() - 0.5f) * 0.4f, height - ry, (R() - 0.5f) * 0.4f);
            float trunkTop = crown.y + ry * 0.35f;
            float firstBranch = Mathf.Max(1.8f, crown.y - ry * trunkShare);
            Limb(b, Vector3.zero, new Vector3(crown.x, trunkTop, crown.z), trunkR * 1.3f, trunkR * 0.35f, lod == 0 ? 7 : 5);

            if (lod == 0)
            {
                const int branches = 5;
                for (int i = 0; i < branches; i++)
                {
                    float a = (i + R() * 0.6f) / branches * Mathf.PI * 2f;
                    float y = Mathf.Lerp(firstBranch, crown.y + ry * 0.2f, R());
                    var from = new Vector3(crown.x * y / trunkTop, y, crown.z * y / trunkTop);
                    var to = crown + new Vector3(Mathf.Cos(a) * rx * 0.75f, (y - crown.y) * 0.4f + ry * (0.15f + R() * 0.35f), Mathf.Sin(a) * rx * 0.75f);
                    Limb(b, from, to, trunkR * 0.42f, trunkR * 0.12f, 4);
                }
            }

            int count = lod == 0 ? clusters : clusters / 3;
            for (int i = 0; i < count; i++)
            {
                var d = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f);
                if (d.sqrMagnitude < 0.01f) d = Vector3.up;
                d.Normalize();
                if (d.y < -0.4f) d.y *= 0.6f;
                float k = lod == 0 ? 0.55f + R() * 0.45f : 0.45f + R() * 0.35f;
                var p = crown + new Vector3(d.x * rx, d.y * ry, d.z * rx) * k;
                float size = (lod == 0 ? 0.85f + R() * 0.4f : 1.45f + R() * 0.4f) * card;
                float yaw = R() * 360f;
                int cards = lod == 0 ? 3 : 2;
                for (int q = 0; q < cards; q++)
                {
                    var rot = Quaternion.Euler(q == 2 ? 60f + R() * 30f : (R() - 0.5f) * 30f, yaw + q * 90f, (R() - 0.5f) * 20f);
                    Card(b, p, rot * Vector3.right * (size * 0.5f), rot * Vector3.up * (size * 0.5f), crown, new Vector3(rx, ry, rx), R() > 0.5f, R() > 0.5f);
                }
            }
        }

        /// Pine: a straight trunk with tiers of drooping needle branches, wide at the bottom, narrow at the top.
        static void Pine(Builder b, System.Func<float> R, int shape, int lod)
        {
            float height = 11f + shape * 1.6f;
            float trunkR = 0.24f + shape * 0.03f;
            float baseY = 2.2f + R() * 0.6f;
            float rMax = 2.6f + shape * 0.3f;
            Limb(b, Vector3.zero, new Vector3(0f, height, 0f), trunkR * 1.3f, 0.04f, lod == 0 ? 6 : 4);

            int tiers = lod == 0 ? 9 : 5;
            int perTier = lod == 0 ? 6 : 4;
            var center = new Vector3(0f, (baseY + height) * 0.5f, 0f);
            var radii = new Vector3(rMax, (height - baseY) * 0.6f, rMax);
            for (int t = 0; t < tiers; t++)
            {
                float f = t / (float)(tiers - 1);
                float y = Mathf.Lerp(baseY, height - 0.6f, f);
                float r = Mathf.Lerp(rMax, 0.5f, Mathf.Pow(f, 0.85f)) * (0.9f + R() * 0.2f);
                float turn = R() * 360f;
                for (int i = 0; i < perTier; i++)
                {
                    float a = turn + i * 360f / perTier + (R() - 0.5f) * 20f;
                    var rot = Quaternion.Euler(0f, a, 0f);
                    var outward = rot * Vector3.forward;
                    // A branch card lying almost flat, pointing out and a little down.
                    var mid = new Vector3(0f, y, 0f) + outward * (r * 0.5f) + Vector3.down * (r * 0.12f);
                    var along = (outward * 0.97f + Vector3.down * 0.25f).normalized * (r * 0.55f);
                    var across = (rot * Vector3.right) * (r * 0.42f + 0.25f);
                    across = Quaternion.AngleAxis(25f, along) * across;
                    Card(b, mid, along, across, center, radii, R() > 0.5f, false);
                }
            }
            // A spire of upright cards at the top.
            var top = new Vector3(0f, height - 0.9f, 0f);
            for (int q = 0; q < 2; q++)
            {
                var rot = Quaternion.Euler(0f, q * 90f, 0f);
                Card(b, top, rot * Vector3.right * 0.55f, Vector3.up * 1.1f, center, radii, false, false);
            }
        }

        /// A tapered round limb from a to c.
        static void Limb(Builder b, Vector3 a, Vector3 c, float ra, float rc, int sides)
        {
            var axis = (c - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var side2 = Vector3.Cross(axis, side);
            float len = Vector3.Distance(a, c);
            int start = b.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = i / (float)sides * Mathf.PI * 2f;
                var dir = side * Mathf.Cos(t) + side2 * Mathf.Sin(t);
                b.v.Add(a + dir * ra); b.n.Add(dir); b.uv.Add(new Vector2(i / (float)sides * ra * 4f, 0f));
                b.v.Add(c + dir * rc); b.n.Add(dir); b.uv.Add(new Vector2(i / (float)sides * ra * 4f, len / 2f));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = start + i * 2;
                b.wood.AddRange(new[] { k, k + 2, k + 1, k + 2, k + 3, k + 1 });
            }
        }

        /// One card centred at p with half-size vectors right and up, lit as part of the round crown.
        static void Card(Builder b, Vector3 p, Vector3 right, Vector3 up, Vector3 crown, Vector3 radii, bool flipU, bool flipV)
        {
            int start = b.v.Count;
            var corners = new[] { p - right - up, p + right - up, p - right + up, p + right + up };
            var uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var o = corners[i] - crown;
                var nrm = new Vector3(o.x / radii.x, o.y / radii.y, o.z / radii.z).normalized + Vector3.up * 0.25f;
                b.v.Add(corners[i]);
                b.n.Add(nrm.normalized);
                var u = uvs[i];
                if (flipU) u.x = 1f - u.x;
                if (flipV) u.y = 1f - u.y;
                b.uv.Add(u);
            }
            b.leaf.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
        }

        // ---------------------------------------------------------------- grass and flower clumps

        /// A clump: `cards` upright squares crossing at the middle, width w, height h, standing on the ground.
        static Mesh ClumpMesh(string path, float w, float h, int cards)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int q = 0; q < cards; q++)
            {
                var rot = Quaternion.Euler(0f, q * 180f / cards + 15f, 0f);
                var r = rot * Vector3.right * (w * 0.5f);
                int s = v.Count;
                v.Add(-r); v.Add(r); v.Add(-r + Vector3.up * h); v.Add(r + Vector3.up * h);
                for (int i = 0; i < 4; i++) n.Add((Vector3.up + (i < 2 ? Vector3.zero : rot * Vector3.forward * 0.3f)).normalized);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                t.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
            }
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static GameObject ClumpPrefab(string name, Mesh mesh, Material mat, string dir)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------------------------------------------------------------- materials and drawn textures

        static Material CutoutMaterial(string path, Texture2D tex, Color tint)
        {
            var m = ProjectSetup.MakeLitMaterial(path, Path.GetFileNameWithoutExtension(path), tint, null, Vector2.one, 0.1f);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Save(Color32[] px, string path)
        {
            int size = (int)Mathf.Sqrt(px.Length);
            Bleed(px, size);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Fills clear pixels with nearby colour (alpha stays 0), so mipmaps don't darken cut-out edges.
        static void Bleed(Color32[] px, int S)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                var src = (Color32[])px.Clone();
                for (int y = 1; y < S - 1; y++)
                for (int x = 1; x < S - 1; x++)
                {
                    int i = y * S + x;
                    if (src[i].a != 0 || src[i].g != 0) continue;
                    int[] nb = { i - 1, i + 1, i - S, i + S };
                    foreach (int j in nb)
                    {
                        if (src[j].g == 0) continue;
                        px[i] = new Color32(src[j].r, src[j].g, src[j].b, 0);
                        break;
                    }
                }
            }
        }

        static void Put(Color32[] px, int S, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= S || y >= S) return;
            px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
        }

        static void Line(Color32[] px, int S, Vector2 a, Vector2 b, float width, Color c0, Color c1)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 1.5f) + 1;
            int w = Mathf.Max(0, Mathf.RoundToInt(width * 0.5f));
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                var p = Vector2.Lerp(a, b, t);
                var c = Color.Lerp(c0, c1, t);
                for (int dy = -w; dy <= w; dy++)
                for (int dx = -w; dx <= w; dx++)
                    Put(px, S, (int)p.x + dx, (int)p.y + dy, c);
            }
        }

        /// A cluster of leaves in many greens, a few twigs, thinning towards the edge.
        static Color32[] DrawLeaves()
        {
            const int S = 512;
            var px = new Color32[S * S];
            var rnd = new System.Random(424242);
            float R() => (float)rnd.NextDouble();
            float c0 = S * 0.5f;
            var brown = new Color(0.27f, 0.2f, 0.14f);
            for (int i = 0; i < 9; i++)
            {
                float a = R() * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Line(px, S, new Vector2(c0, c0) + dir * (R() * 40f), new Vector2(c0, c0) + dir * (150f + R() * 70f), 3f, brown, brown);
            }
            for (int i = 0; i < 950; i++)
            {
                float r = Mathf.Sqrt(R()) * S * 0.44f;
                float a = R() * Mathf.PI * 2f;
                var c = new Vector2(c0 + Mathf.Cos(a) * r, c0 + Mathf.Sin(a) * r);
                float len = 16f + R() * 16f, wid = len * (0.36f + R() * 0.1f);
                float dirA = a + (R() - 0.5f) * 1.8f;
                var along = new Vector2(Mathf.Cos(dirA), Mathf.Sin(dirA));
                var across = new Vector2(-along.y, along.x);
                var baseCol = Color.HSVToRGB(0.2f + R() * 0.11f, 0.45f + R() * 0.3f, 0.26f + R() * 0.34f) * Mathf.Lerp(0.7f, 1.05f, r / (S * 0.44f));
                int x0 = Mathf.FloorToInt(c.x - len), x1 = Mathf.CeilToInt(c.x + len);
                int y0 = Mathf.FloorToInt(c.y - len), y1 = Mathf.CeilToInt(c.y + len);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(S - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(S - 1, x1); x++)
                {
                    var o = new Vector2(x + 0.5f, y + 0.5f) - c;
                    float u = Vector2.Dot(o, along) + len * 0.5f;
                    float v = Vector2.Dot(o, across);
                    if (u < 0f || u > len) continue;
                    float half = wid * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * u / len), 0.75f);
                    if (Mathf.Abs(v) > half) continue;
                    float shade = 0.82f + 0.28f * (u / len) - 0.18f * (Mathf.Abs(v) / Mathf.Max(half, 0.01f));
                    if (Mathf.Abs(v) < 0.6f) shade *= 0.8f;
                    Put(px, S, x, y, baseCol * shade);
                }
            }
            return px;
        }

        /// Pine branches: twigs along the card with many short needles either side.
        static Color32[] DrawNeedles()
        {
            const int S = 512;
            var px = new Color32[S * S];
            var rnd = new System.Random(5150);
            float R() => (float)rnd.NextDouble();
            var twig = new Color(0.3f, 0.22f, 0.15f);
            for (int b = 0; b < 7; b++)
            {
                // Twigs fan out from the middle of the left edge (the trunk side) to the right.
                var from = new Vector2(10f, S * 0.5f + (R() - 0.5f) * 60f);
                var to = new Vector2(S * (0.75f + R() * 0.2f), S * 0.5f + (b - 3) * S * 0.1f + (R() - 0.5f) * 30f);
                Line(px, S, from, to, 3f, twig, twig);
                var dir = (to - from).normalized;
                var side = new Vector2(-dir.y, dir.x);
                float len = Vector2.Distance(from, to);
                for (float t = 30f; t < len; t += 2.2f)
                {
                    var p = from + dir * t;
                    float nl = (18f + R() * 22f) * Mathf.Lerp(1f, 0.55f, t / len);
                    var col = Color.HSVToRGB(0.27f + R() * 0.07f, 0.55f + R() * 0.25f, 0.18f + R() * 0.22f);
                    var tip = col * 1.25f;
                    float s1 = R() > 0.5f ? 1f : -1f;
                    Line(px, S, p, p + (side * s1 + dir * 0.45f).normalized * nl, 1.4f, col, tip);
                    Line(px, S, p, p + (-side * s1 + dir * 0.45f).normalized * nl, 1.4f, col, tip);
                }
            }
            return px;
        }

        /// White birch bark with dark marks across it (tiles down the trunk).
        static Color32[] DrawBirchBark()
        {
            const int S = 256;
            var px = new Color32[S * S];
            var rnd = new System.Random(808);
            float R() => (float)rnd.NextDouble();
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float g = 0.8f + 0.1f * Noise(x / 16f, y / 64f, 16, 3) + 0.05f * Noise(x / 4f, y / 8f, 64, 5);
                Put(px, S, x, y, new Color(g, g * 0.98f, g * 0.94f));
            }
            for (int i = 0; i < 140; i++)
            {
                float x = R() * S, y = R() * S, len = 6f + R() * 26f;
                var dark = new Color(0.12f, 0.11f, 0.1f) * (0.8f + R() * 0.5f);
                for (int dx = 0; dx < len; dx++)
                {
                    int th = 1 + (int)(R() * 2.5f);
                    for (int dy = 0; dy < th; dy++) Put(px, S, ((int)x + dx) % S, ((int)y + dy) % S, dark);
                }
            }
            return px;
        }

        /// A clump of grass blades rising from the bottom middle, darker at the root, lighter at the tips.
        static Color32[] DrawGrass()
        {
            const int S = 256;
            var px = new Color32[S * S];
            var rnd = new System.Random(77);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 150; i++)
            {
                var root = new Vector2(S * (0.15f + R() * 0.7f), 0f);
                float h = S * (0.45f + R() * 0.5f);
                var tip = root + new Vector2((R() - 0.5f) * S * 0.5f, h);
                var mid = Vector2.Lerp(root, tip, 0.5f) + new Vector2((R() - 0.5f) * 14f, 0f);
                var dark = Color.HSVToRGB(0.22f + R() * 0.06f, 0.6f, 0.18f + R() * 0.1f);
                var light = Color.HSVToRGB(0.18f + R() * 0.08f, 0.45f + R() * 0.2f, 0.45f + R() * 0.3f);
                Line(px, S, root, mid, 2.4f, dark, Color.Lerp(dark, light, 0.5f));
                Line(px, S, mid, tip, 1.4f, Color.Lerp(dark, light, 0.5f), light);
            }
            return px;
        }

        /// A few white blossoms on thin stems (tinted per colour by the material).
        static Color32[] DrawFlowers()
        {
            const int S = 256;
            var px = new Color32[S * S];
            var rnd = new System.Random(31337);
            float R() => (float)rnd.NextDouble();
            var stem = new Color(0.22f, 0.4f, 0.16f);
            for (int i = 0; i < 9; i++)
            {
                var root = new Vector2(S * (0.2f + R() * 0.6f), 0f);
                var head = new Vector2(root.x + (R() - 0.5f) * 40f, S * (0.45f + R() * 0.45f));
                Line(px, S, root, head, 2f, stem, stem);
                float pr = 9f + R() * 7f;
                for (int p = 0; p < 6; p++)
                {
                    float a = p / 6f * Mathf.PI * 2f + R();
                    var pc = head + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * pr * 0.7f;
                    for (int y = -(int)pr; y <= pr; y++)
                    for (int x = -(int)pr; x <= pr; x++)
                    {
                        if (x * x + y * y > pr * pr * 0.35f) continue;
                        float shade = 0.85f + 0.15f * (1f - (x * x + y * y) / (pr * pr * 0.35f));
                        Put(px, S, (int)pc.x + x, (int)pc.y + y, new Color(shade, shade, shade));
                    }
                }
                for (int y = -3; y <= 3; y++)
                for (int x = -3; x <= 3; x++)
                    if (x * x + y * y <= 9) Put(px, S, (int)head.x + x, (int)head.y + y, new Color(0.95f, 0.75f, 0.2f));
            }
            return px;
        }

        /// Smooth noise that wraps every `period` cells.
        internal static float Noise(float x, float y, int period, int salt)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float a = Lattice(xi, yi, period, salt), b = Lattice(xi + 1, yi, period, salt);
            float c = Lattice(xi, yi + 1, period, salt), d = Lattice(xi + 1, yi + 1, period, salt);
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }

        static float Lattice(int x, int y, int period, int salt)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + salt * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }
    }
}
