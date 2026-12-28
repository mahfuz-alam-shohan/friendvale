using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Leafy trees for phones. A tree is a bark trunk with branches and a crown of leaf cards
    /// (small crossed squares showing a cluster of leaves, cut out by the texture's alpha). Crown
    /// normals point out from the crown's middle, so the whole crown shades like one soft shape.
    ///
    /// Six tree shapes are made once and shared by every tree in the world (each placed with its own
    /// turn and size), so trees cost little memory. Each shape has a near version (38 clusters,
    /// branches) and a far version (12 bigger clusters); trees are hidden when very small on screen.
    /// The leaf texture is drawn here too, so no outside art is needed.
    /// </summary>
    public static class TreeKit
    {
        public const int Shapes = 6;
        static readonly Mesh[,] meshes = new Mesh[Shapes, 2];
        static Material bark, leaves, leavesDeep;

        public static void Prepare(string texDir, string matDir, string meshDir, Material barkMat)
        {
            bark = barkMat;
            var tex = MakeLeafTexture(texDir + "/leaves.png");
            leaves = MakeLeafMaterial(matDir + "/LeafCards.mat", tex, new Color(0.88f, 0.96f, 0.82f));
            leavesDeep = MakeLeafMaterial(matDir + "/LeafCardsDeep.mat", tex, new Color(0.72f, 0.84f, 0.7f));
            for (int s = 0; s < Shapes; s++)
            for (int lod = 0; lod < 2; lod++)
            {
                var mesh = BuildShape(s, lod);
                mesh.name = $"Tree{s}_LOD{lod}";
                AssetDatabase.CreateAsset(mesh, $"{meshDir}/{mesh.name}.asset");
                meshes[s, lod] = mesh;
            }
        }

        /// A tree standing at pos (on the ground already), turned by yaw, scaled by size (1 = 7.5 to 10.5 m tall).
        public static GameObject Tree(Vector3 pos, float yaw, float size, int seed)
        {
            int shape = (int)((uint)seed % Shapes);
            var leaf = ((uint)seed / Shapes) % 3 == 0 ? leavesDeep : leaves;
            var root = new GameObject("Tree");
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = Vector3.one * size;

            var renderers = new Renderer[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var go = new GameObject("LOD" + lod);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = meshes[shape, lod];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { bark, leaf };
                r.shadowCastingMode = ShadowCastingMode.On;
                renderers[lod] = r;
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(0.12f, new[] { renderers[0] }),
                new LOD(0.05f, new[] { renderers[1] }), // hidden past ~160 m, where the fog has covered it
            });
            group.RecalculateBounds();

            var c = root.AddComponent<CapsuleCollider>();
            c.radius = 0.35f;
            c.height = 3f;
            c.center = new Vector3(0f, 1.5f, 0f);
            return root;
        }

        // ---------------------------------------------------------------- shapes

        sealed class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> barkTris = new List<int>();
            public readonly List<int> leafTris = new List<int>();
        }

        static Mesh BuildShape(int shape, int lod)
        {
            var rnd = new System.Random(7001 + shape * 31);
            float R() => (float)rnd.NextDouble();
            var b = new Builder();

            float height = 7.5f + shape * 0.6f;
            float trunkR = 0.2f + (shape % 3) * 0.04f;
            float rx = 2.3f + R() * 1.1f + shape * 0.12f;
            float ry = rx * (0.8f + R() * 0.25f);
            var crown = new Vector3((R() - 0.5f) * 0.4f, height - ry, (R() - 0.5f) * 0.4f);
            float trunkTop = crown.y + ry * 0.25f;

            // Trunk: slightly bent, wider at the foot.
            var lean = new Vector3((R() - 0.5f) * 0.5f, 0f, (R() - 0.5f) * 0.5f);
            Limb(b, Vector3.zero, new Vector3(crown.x, trunkTop, crown.z) + lean * 0.3f, trunkR * 1.3f, trunkR * 0.45f, lod == 0 ? 7 : 5);

            if (lod == 0)
            {
                int branches = 4 + shape % 2;
                for (int i = 0; i < branches; i++)
                {
                    float a = (i + R() * 0.5f) / branches * Mathf.PI * 2f;
                    float y = crown.y - ry * (0.35f - R() * 0.3f);
                    var from = new Vector3(crown.x * y / trunkTop, y, crown.z * y / trunkTop);
                    var to = crown + new Vector3(Mathf.Cos(a) * rx * 0.7f, ry * (0.1f + R() * 0.4f), Mathf.Sin(a) * rx * 0.7f);
                    Limb(b, from, to, trunkR * 0.45f, trunkR * 0.15f, 4);
                }
            }

            int clusters = lod == 0 ? 38 : 12;
            for (int i = 0; i < clusters; i++)
            {
                // A point in the crown, mostly towards its surface, with a flatter underside.
                var d = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f);
                if (d.sqrMagnitude < 0.01f) d = Vector3.up;
                d.Normalize();
                if (d.y < -0.4f) d.y *= 0.6f;
                float k = lod == 0 ? 0.55f + R() * 0.45f : 0.45f + R() * 0.35f;
                var p = crown + new Vector3(d.x * rx, d.y * ry, d.z * rx) * k;
                float size = lod == 0 ? 1.7f + R() * 0.8f : 2.9f + R() * 0.8f;
                float yaw = R() * 360f;
                int cards = lod == 0 ? 3 : 2;
                for (int q = 0; q < cards; q++)
                {
                    var rot = Quaternion.Euler(q == 2 ? 60f + R() * 30f : (R() - 0.5f) * 30f, yaw + q * 90f, (R() - 0.5f) * 20f);
                    Card(b, p, rot, size, crown, rx, ry, R() > 0.5f, R() > 0.5f);
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(b.v);
            mesh.SetNormals(b.n);
            mesh.SetUVs(0, b.uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(b.barkTris, 0);
            mesh.SetTriangles(b.leafTris, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// A tapered round limb from a to b.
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
                b.barkTris.AddRange(new[] { k, k + 2, k + 1, k + 2, k + 3, k + 1 });
            }
        }

        /// One leaf card: a square facing along rot, lit as part of the round crown.
        static void Card(Builder b, Vector3 p, Quaternion rot, float size, Vector3 crown, float rx, float ry, bool flipU, bool flipV)
        {
            var right = rot * Vector3.right * (size * 0.5f);
            var up = rot * Vector3.up * (size * 0.5f);
            int start = b.v.Count;
            var corners = new[] { p - right - up, p + right - up, p - right + up, p + right + up };
            var uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var o = corners[i] - crown;
                var nrm = new Vector3(o.x / rx, o.y / ry, o.z / rx).normalized + Vector3.up * 0.25f;
                b.v.Add(corners[i]);
                b.n.Add(nrm.normalized);
                var u = uvs[i];
                if (flipU) u.x = 1f - u.x;
                if (flipV) u.y = 1f - u.y;
                b.uv.Add(u);
            }
            b.leafTris.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
        }

        // ---------------------------------------------------------------- leaf texture and materials

        static Material MakeLeafMaterial(string path, Texture2D tex, Color tint)
        {
            var m = ProjectSetup.MakeLitMaterial(path, Path.GetFileNameWithoutExtension(path), tint, null, Vector2.one, 0.12f);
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

        /// Draws a cluster of leaves on a clear background: leaves in many greens, a few twigs,
        /// thinning towards the edge so cards never show a square outline.
        static Texture2D MakeLeafTexture(string path)
        {
            const int S = 512;
            var px = new Color32[S * S];
            var rnd = new System.Random(424242);
            float R() => (float)rnd.NextDouble();
            float c0 = S * 0.5f;

            // Twigs first, under the leaves.
            for (int i = 0; i < 9; i++)
            {
                float a = R() * Mathf.PI * 2f;
                var from = new Vector2(c0, c0) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (R() * 40f);
                var to = new Vector2(c0, c0) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (150f + R() * 70f);
                for (float t = 0f; t <= 1f; t += 1f / 300f)
                {
                    var q = Vector2.Lerp(from, to, t);
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = (int)q.x + dx, y = (int)q.y + dy;
                        if (x >= 0 && y >= 0 && x < S && y < S) px[y * S + x] = new Color32(70, 52, 36, 255);
                    }
                }
            }

            for (int i = 0; i < 950; i++)
            {
                float r = Mathf.Sqrt(R()) * S * 0.44f;
                float a = R() * Mathf.PI * 2f;
                var c = new Vector2(c0 + Mathf.Cos(a) * r, c0 + Mathf.Sin(a) * r);
                float len = 16f + R() * 16f, wid = len * (0.36f + R() * 0.1f);
                float dir = a + (R() - 0.5f) * 1.8f;
                var along = new Vector2(Mathf.Cos(dir), Mathf.Sin(dir));
                var across = new Vector2(-along.y, along.x);
                var baseCol = Color.HSVToRGB(0.2f + R() * 0.11f, 0.45f + R() * 0.3f, 0.26f + R() * 0.34f);
                // Leaves near the middle of the cluster sit in shade.
                baseCol *= Mathf.Lerp(0.7f, 1.05f, r / (S * 0.44f));

                int x0 = Mathf.FloorToInt(c.x - len), x1 = Mathf.CeilToInt(c.x + len);
                int y0 = Mathf.FloorToInt(c.y - len), y1 = Mathf.CeilToInt(c.y + len);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(S - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(S - 1, x1); x++)
                {
                    var o = new Vector2(x + 0.5f, y + 0.5f) - c;
                    float u = Vector2.Dot(o, along) + len * 0.5f; // 0 at the stem, len at the tip
                    float v = Vector2.Dot(o, across);
                    if (u < 0f || u > len) continue;
                    float half = wid * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * u / len), 0.75f);
                    if (Mathf.Abs(v) > half) continue;
                    float shade = 0.82f + 0.28f * (u / len) - 0.18f * (Mathf.Abs(v) / Mathf.Max(half, 0.01f));
                    if (Mathf.Abs(v) < 0.6f) shade *= 0.8f; // middle vein
                    var col = baseCol * shade;
                    px[y * S + x] = new Color32((byte)(Mathf.Clamp01(col.r) * 255), (byte)(Mathf.Clamp01(col.g) * 255), (byte)(Mathf.Clamp01(col.b) * 255), 255);
                }
            }

            // Fill clear pixels with nearby leaf colour (alpha stays 0), so mipmaps don't darken edges.
            var filled = (Color32[])px.Clone();
            for (int pass = 0; pass < 4; pass++)
            {
                for (int y = 1; y < S - 1; y++)
                for (int x = 1; x < S - 1; x++)
                {
                    int i = y * S + x;
                    if (filled[i].a != 0 || (filled[i].r | filled[i].g | filled[i].b) != 0) continue;
                    var nb = filled[i - 1].g != 0 ? filled[i - 1] : filled[i + 1].g != 0 ? filled[i + 1] : filled[i - S].g != 0 ? filled[i - S] : filled[i + S];
                    if (nb.g != 0) filled[i] = new Color32(nb.r, nb.g, nb.b, 0);
                }
            }

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.SetPixels32(filled);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Soft patches of lusher and drier grass, repeating every ~80 m, laid over the grass photo
        /// (as its "detail" map) so the ground never shows the photo's tiling.
        public static Texture2D MakeGroundPatches(string path)
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGB24, false, true);
            var cols = new Color[S * S];
            var lush = new Color(0.40f, 0.50f, 0.41f);
            var dry = new Color(0.60f, 0.53f, 0.40f);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float n = 0.65f * Noise(u * 6f, v * 6f, 6, 3) + 0.35f * Noise(u * 15f, v * 15f, 15, 7);
                float m = Noise(u * 23f, v * 23f, 23, 11);
                var c = Color.Lerp(lush, dry, Mathf.SmoothStep(0.3f, 0.75f, n)) * (0.93f + 0.14f * m);
                cols[y * S + x] = new Color(c.r, c.g, c.b, 1f);
            }
            tex.SetPixels(cols);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Smooth noise that wraps every `period` cells, so the texture repeats without a seam.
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
            uint h = (uint)(x * 374761393 + y * 668265263 + salt * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xffff) / 65535f;
        }
    }
}
