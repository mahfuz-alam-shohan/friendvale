using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>Unity meshes in a compact form (32 bytes a corner) from the builder's lists.</summary>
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

        static sbyte S(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);
        static byte B(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);

        /// <summary>Buildings and streets: surface number and spare number go into the last four bytes.</summary>
        public static Mesh Building(string name, params MeshBatch[] parts)
        {
            var v = new List<Corner>(); var t = new List<int>();
            foreach (var b in parts)
            {
                int k = v.Count;
                for (int i = 0; i < b.pos.Count; i++)
                    v.Add(new Corner
                    {
                        pos = b.pos[i], nx = S(b.nrm[i].x), ny = S(b.nrm[i].y), nz = S(b.nrm[i].z), col = b.col[i],
                        uv = new Vector2(b.uv[i].x, b.uv[i].y), kind = new Color32((byte)Mathf.RoundToInt(b.uv[i].z), B(b.uv[i].w / 4f), 0, 0),
                    });
                foreach (int i in b.tri) t.Add(k + i);
            }
            return Make(name, v, t);
        }

        /// <summary>Trees and bushes: how much the wind moves a corner, and its rhythm.</summary>
        public static Mesh Plant(ModelLibrary.Model m, string name)
        {
            var v = new List<Corner>(m.pos.Length);
            for (int i = 0; i < m.pos.Length; i++)
                v.Add(new Corner
                {
                    pos = m.pos[i], nx = S(m.nrm[i].x), ny = S(m.nrm[i].y), nz = S(m.nrm[i].z), col = m.mask[i],
                    uv = new Vector2(m.uv[i].x, m.uv[i].y), kind = new Color32(B(m.uv[i].z), B(m.uv[i].w), 0, 0),
                });
            return Make(name, v, new List<int>(m.tri));
        }

        static Mesh Make(string name, List<Corner> v, List<int> t)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertexBufferParams(v.Count, Layout);
            mesh.SetVertexBufferData(v, 0, 0, v.Count);
            mesh.indexFormat = v.Count < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32;
            mesh.SetTriangles(t, 0, true);
            MeshUtility.Optimize(mesh);
            return mesh;
        }

        /// <summary>Saves a mesh; one that nothing stands on gives its memory copy back in the game.</summary>
        public static void Save(Mesh mesh, string path, bool solid)
        {
            if (!solid)
            {
                var so = new SerializedObject(mesh);
                var p = so.FindProperty("m_IsReadable");
                if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            AssetDatabase.CreateAsset(mesh, path);
        }
    }
}
