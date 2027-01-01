using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Unity meshes in a compact form (32 bytes a corner) from the builder's lists. The places stand apart from the rest (two streams):
    /// the phone's chip first sorts all triangles into its tiles and draws the shadows, and for both it then reads 12 bytes a corner
    /// and not 32. It also packs better for the download. The picture is the same.
    /// </summary>
    public static class MeshPacker
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Corner
        {
            public Vector3 pos;
            public sbyte nx, ny, nz, nw;
            public Color32 col;
            public Vector2 uv;
            public Color32 kind;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        };

        /// What is left of a corner when its place stands apart.
        [StructLayout(LayoutKind.Sequential)]
        struct Rest
        {
            public sbyte nx, ny, nz, nw;
            public Color32 col;
            public Vector2 uv;
            public Color32 kind;
        }

        static readonly VertexAttributeDescriptor[] Apart =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4, 1),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 1),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4, 1),
        };

        static sbyte S(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);
        static byte B(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);

        /// <summary>
        /// Buildings and streets: surface number, spare number and the height over the ground (for damp wall feet, up to 8 m)
        /// go into the last four bytes. `at` is where the mesh will stand.
        /// </summary>
        public static Mesh Building(string name, Vector3 at, params MeshBatch[] parts) => Building(name, at, true, parts);

        /// <summary>reorder false: corners and triangles keep the order they were added in and each corner stays in one piece, for meshes whose pieces are taken out again (LooseThings reads them).</summary>
        public static Mesh Building(string name, Vector3 at, bool reorder, params MeshBatch[] parts)
        {
            var v = new List<Corner>(); var t = new List<int>();
            foreach (var b in parts)
            {
                int k = v.Count;
                for (int i = 0; i < b.pos.Count; i++)
                    v.Add(new Corner
                    {
                        pos = b.pos[i], nx = S(b.nrm[i].x), ny = S(b.nrm[i].y), nz = S(b.nrm[i].z), col = b.col[i],
                        uv = new Vector2(b.uv[i].x, b.uv[i].y), kind = new Color32((byte)Mathf.RoundToInt(b.uv[i].z), B(b.uv[i].w / 4f), B((at.y + b.pos[i].y - Friendvale.World.Map.MapLayout.HeightAt(at.x + b.pos[i].x, at.z + b.pos[i].z)) / 8f), 0),
                    });
                foreach (int i in b.tri) t.Add(k + i);
            }
            return Make(name, v, t, reorder, reorder);
        }

        /// <summary>
        /// Trees and bushes: how much the wind moves a corner, and its rhythm. sides: how many orders of its leaves, one for
        /// each side one looks from.
        /// </summary>
        public static Mesh Plant(ModelLibrary.Model m, string name, int sides = 1)
        {
            var v = new List<Corner>(m.pos.Length);
            for (int i = 0; i < m.pos.Length; i++)
                v.Add(new Corner
                {
                    pos = m.pos[i], nx = S(m.nrm[i].x), ny = S(m.nrm[i].y), nz = S(m.nrm[i].z), col = m.mask[i],
                    uv = new Vector2(m.uv[i].x, m.uv[i].y), kind = new Color32(B(m.uv[i].z), B(m.uv[i].w), 0, 0),
                });
            var mesh = Make(name, v, new List<int>(m.tri), false, true);
            // A tuft's corners share one spot in the model and are spread by the shader, so leave room for them.
            var size = mesh.bounds;
            size.Expand(new Vector3(1.6f, 1.2f, 1.6f));
            // The same triangles once for each side one can look from, front leaves first and wood last: leaves
            // behind others are then never worked out (about a third less work per tree, same picture).
            if (sides > 1)
            {
                mesh.subMeshCount = sides;
                int n = m.tri.Length / 3;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var to = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var key = new float[n]; var order = new int[n];
                    for (int i = 0; i < n; i++)
                    {
                        int k = m.tri[i * 3];
                        bool leaf = m.mask[k].g > 63;
                        // Two triangles make a tuft; the small number keeps them together and in order.
                        key[i] = (leaf ? -Vector3.Dot(m.pos[k], to) : 1000f - Vector3.Dot(m.pos[k], to)) + i * 1e-6f; order[i] = i;
                    }
                    System.Array.Sort(key, order);
                    var t = new int[n * 3];
                    for (int i = 0; i < n; i++) for (int j = 0; j < 3; j++) t[i * 3 + j] = m.tri[order[i] * 3 + j];
                    mesh.SetTriangles(t, s, false);
                }
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var part = mesh.GetSubMesh(s);
                part.bounds = size;
                mesh.SetSubMesh(s, part, MeshUpdateFlags.DontRecalculateBounds);
            }
            mesh.bounds = size;
            return mesh;
        }

        static Mesh Make(string name, List<Corner> v, List<int> t, bool reorder, bool apart)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertexBufferParams(v.Count, apart ? Apart : Layout);
            if (apart)
            {
                var place = new Vector3[v.Count]; var rest = new Rest[v.Count];
                for (int i = 0; i < v.Count; i++)
                {
                    var c = v[i];
                    place[i] = c.pos;
                    rest[i] = new Rest { nx = c.nx, ny = c.ny, nz = c.nz, nw = c.nw, col = c.col, uv = c.uv, kind = c.kind };
                }
                mesh.SetVertexBufferData(place, 0, 0, place.Length, 0);
                mesh.SetVertexBufferData(rest, 0, 0, rest.Length, 1);
            }
            else mesh.SetVertexBufferData(v, 0, 0, v.Count);
            mesh.indexFormat = v.Count < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32;
            mesh.SetTriangles(t, 0, false);
            if (reorder) MeshUtility.Optimize(mesh);
            // Unity works out no size for meshes in this packed form, so it is set here; without it a street
            // disappears as soon as its middle leaves the screen.
            if (v.Count > 0)
            {
                Vector3 lo = v[0].pos, hi = lo;
                foreach (var c in v) { lo = Vector3.Min(lo, c.pos); hi = Vector3.Max(hi, c.pos); }
                var size = new Bounds((lo + hi) * 0.5f, hi - lo);
                var part = mesh.GetSubMesh(0);
                part.bounds = size;
                mesh.SetSubMesh(0, part, MeshUpdateFlags.DontRecalculateBounds);
                mesh.bounds = size;
            }
            return mesh;
        }

        /// <summary>Saves a mesh; one that nothing stands on gives its memory copy back in the game.</summary>
        public static void Save(Mesh mesh, string path, bool solid)
        {
            var size = mesh.bounds;
            if (!solid)
            {
                var so = new SerializedObject(mesh);
                var p = so.FindProperty("m_IsReadable");
                if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            mesh.bounds = size;
            AssetDatabase.CreateAsset(mesh, path);
            if ((mesh.bounds.size - size.size).sqrMagnitude > 0.01f) Debug.LogError($"[Friendvale] {mesh.name} lost its size: {mesh.bounds} instead of {size}.");
        }
    }
}
