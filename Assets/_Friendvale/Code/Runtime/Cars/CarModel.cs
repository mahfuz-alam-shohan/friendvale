using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Friendvale.Cars
{
    /// <summary>One kind of car as tools/cars/ready wrote it: meshes from near to far, two sheets and the places of its wheels.</summary>
    public sealed class CarModel
    {
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2),
        };

        public Mesh[] Meshes;
        /// <summary>How far each version may lie beside the finest one, metres.</summary>
        public float[] Errors;
        public Texture2D Sheet, Surface;
        public Vector4 Axles, Column;
        /// <summary>Where the front doors turn: x to the side, y along the car. Zero for a car whose doors stay shut.</summary>
        public Vector2 Hinge;
        public float WheelRadius;
        /// <summary>The space the body fills, wheels included.</summary>
        public Bounds Box;

        static readonly Dictionary<string, CarModel> known = new Dictionary<string, CarModel>();
        static Texture2D dust;
        static Cubemap mirror;
        static Shader shader;

        public static Shader Shader => shader != null ? shader : shader = Resources.Load<Shader>("Cars/Car");
        /// <summary>What paint, chrome and windows mirror: all round, 8 sizes from sharp to dull (tools/cars/mirror.py).</summary>
        public static Cubemap Mirror
        {
            get
            {
                if (mirror != null) return mirror;
                const int side = 128;
                var file = Resources.Load<TextAsset>("Cars/mirror");
                var data = file.bytes;
                mirror = new Cubemap(side, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.MipChain) { name = "Mirror", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                int at = 0;
                for (int n = side, m = 0; n > 0; n /= 2, m++)
                    for (int face = 0; face < 6; face++, at += n * n * 4) mirror.SetPixelData(data, m, (CubemapFace)face, at);
                mirror.Apply(false, true);
                Resources.UnloadAsset(file);
                return mirror;
            }
        }

        public static Texture2D Dust => dust != null ? dust : dust = Resources.Load<Texture2D>("Cars/dust");

        /// <summary>Loads a kind once; every car of that kind shares it.</summary>
        public static CarModel Get(string file)
        {
            if (known.TryGetValue(file, out var m) && m.Meshes[0] != null) return m;
            var data = Resources.Load<TextAsset>("Cars/" + file);
            if (data == null) throw new ArgumentException("No such car: " + file);
            m = Read(data.bytes, file);
            m.Sheet = Resources.Load<Texture2D>("Cars/" + file + "_color");
            m.Surface = Resources.Load<Texture2D>("Cars/" + file + "_surface");
            Resources.UnloadAsset(data);
            return known[file] = m;
        }

        /// <summary>A kind's own file once more, with what crashes need to know of it. The last two kinds are kept.</summary>
        public static CarFile File(string file)
        {
            int at = files.FindIndex(f => f.Name == file);
            if (at >= 0) { var f = files[at]; files.RemoveAt(at); files.Add(f); return f; }
            var model = Get(file);
            TextAsset data = Resources.Load<TextAsset>("Cars/" + file), marks = Resources.Load<TextAsset>("Cars/" + file + "_sheets"), bay = Resources.Load<TextAsset>("Cars/bay");
            var made = new CarFile(file, data.bytes, marks.bytes, bay.bytes, model.Axles, model.Box.min, model.Box.max);
            Resources.UnloadAsset(data); Resources.UnloadAsset(marks); Resources.UnloadAsset(bay);
            if (files.Count > 1) files.RemoveAt(0);
            files.Add(made);
            return made;
        }

        static readonly List<CarFile> files = new List<CarFile>();

        /// <summary>A mesh from points as CarDents writes them.</summary>
        public static Mesh Make(string name, byte[] points, int count, ushort[] tri, int solid, Bounds room)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertexBufferParams(count, Layout);
            mesh.SetVertexBufferData(points, 0, 0, count * CarDents.PointSize, 0, quiet);
            mesh.SetIndexBufferParams(tri.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(tri, 0, 0, tri.Length, quiet);
            int glass = tri.Length - solid;
            mesh.subMeshCount = glass > 0 ? 2 : 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, solid) { bounds = room, vertexCount = count }, quiet);
            if (glass > 0) mesh.SetSubMesh(1, new SubMeshDescriptor(solid, glass) { bounds = room, vertexCount = count }, quiet);
            mesh.bounds = room;
            mesh.UploadMeshData(true);
            return mesh;
        }

        public static CarModel Read(byte[] d, string name)
        {
            if (d.Length < 12 || d[0] != 'F' || d[1] != 'V' || d[2] != 'C' || d[3] != '1') throw new FormatException("Not a Friendvale car file");
            int numbers = BitConverter.ToInt32(d, 4), levels = BitConverter.ToInt32(d, 8), at = 12;
            var n = new float[numbers];
            Buffer.BlockCopy(d, at, n, 0, numbers * 4);
            at += numbers * 4;
            var m = new CarModel
            {
                Axles = new Vector4(n[0], n[1], n[2], n[3]), WheelRadius = n[4], Column = new Vector4(n[5], n[6], n[7], n[8]), Hinge = new Vector2(n[15], n[16]),
                Box = new Bounds { min = new Vector3(n[9], n[10], n[11]), max = new Vector3(n[12], n[13], n[14]) },
                Meshes = new Mesh[levels], Errors = new float[levels],
            };
            var room = m.Box;
            room.Expand(new Vector3(1.8f, 0.5f, 0.5f));   // steered wheels and open doors stay inside
            for (int i = 0; i < levels; i++)
            {
                int points = BitConverter.ToInt32(d, at), solid = BitConverter.ToInt32(d, at + 4), glass = BitConverter.ToInt32(d, at + 8);
                m.Errors[i] = BitConverter.ToSingle(d, at + 12);
                at += 16;
                var own = new byte[points * CarDents.PointSize];
                Buffer.BlockCopy(d, at, own, 0, own.Length);
                at += own.Length;
                var tri = new ushort[solid + glass];
                Buffer.BlockCopy(d, at, tri, 0, tri.Length * 2);
                at += tri.Length * 2;
                m.Meshes[i] = Make(name + " " + i, own, points, tri, solid, room);
            }
            return m;
        }
    }
}
