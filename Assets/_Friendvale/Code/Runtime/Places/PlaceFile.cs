using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.Places
{
    /// <summary>
    /// The inside of a house, or its machines, as tools/art/make_places.py wrote them (Resources/Places). Read while the game goes on: the
    /// file comes from storage by itself, the sums run on another thread, and the pieces go to the graphics chip one a frame.
    /// </summary>
    public sealed class PlaceFile
    {
        const int PointSize = 32;
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        };

        /// <summary>A box nobody walks or drives through: its middle, size and turn about the upright.</summary>
        public struct Solid { public Vector3 at, size; public float turn; }

        public readonly Dictionary<string, Mesh> Pieces = new Dictionary<string, Mesh>();
        public Solid[] Solids { get; private set; } = Array.Empty<Solid>();
        public bool Ready { get; private set; }

        sealed class Raw { public string name; public byte[] points; public ushort[] tri; public int count; public Bounds box; }

        /// <summary>Run as a coroutine; Ready says when all is there.</summary>
        public IEnumerator Load(string name)
        {
            var asked = Resources.LoadAsync<TextAsset>("Places/" + name);
            while (!asked.isDone) yield return null;
            var file = asked.asset as TextAsset;
            if (file == null) throw new ArgumentException("No such place: " + name);
            var bytes = file.bytes;
            Resources.UnloadAsset(file);
            var work = Task.Run(() => Read(bytes));
            while (!work.IsCompleted) yield return null;
            var (raws, solids) = work.Result;
            foreach (var r in raws) { Pieces[r.name] = Make(name, r); yield return null; }
            Solids = solids;
            Ready = true;
        }

        /// <summary>All at once, for pictures and tests.</summary>
        public static PlaceFile Now(string name)
        {
            var f = new PlaceFile();
            var (raws, solids) = Read(Resources.Load<TextAsset>("Places/" + name).bytes);
            foreach (var r in raws) f.Pieces[r.name] = Make(name, r);
            f.Solids = solids;
            f.Ready = true;
            return f;
        }

        static (List<Raw>, Solid[]) Read(byte[] d)
        {
            if (Encoding.ASCII.GetString(d, 0, 4) != "FVP1") throw new FormatException("Not a Friendvale place");
            int at = 8, count = BitConverter.ToInt32(d, 4);
            var raws = new List<Raw>(count);
            for (int k = 0; k < count; k++)
            {
                int letters = BitConverter.ToInt32(d, at); at += 4;
                var r = new Raw { name = Encoding.UTF8.GetString(d, at, letters) }; at += letters;
                r.count = BitConverter.ToInt32(d, at); int nt = BitConverter.ToInt32(d, at + 4); at += 8;
                r.points = new byte[r.count * PointSize]; Buffer.BlockCopy(d, at, r.points, 0, r.points.Length); at += r.points.Length;
                r.tri = new ushort[nt]; Buffer.BlockCopy(d, at, r.tri, 0, nt * 2); at += (nt + nt % 2) * 2;
                Vector3 low = Vector3.one * 1e6f, high = -low;
                for (int i = 0; i < r.points.Length; i += PointSize)
                {
                    var p = new Vector3(BitConverter.ToSingle(r.points, i), BitConverter.ToSingle(r.points, i + 4), BitConverter.ToSingle(r.points, i + 8));
                    low = Vector3.Min(low, p); high = Vector3.Max(high, p);
                }
                r.box = new Bounds((low + high) * 0.5f, high - low);
                raws.Add(r);
            }
            var solids = new Solid[BitConverter.ToInt32(d, at)]; at += 4;
            for (int i = 0; i < solids.Length; i++, at += 28)
            {
                float F(int k) => BitConverter.ToSingle(d, at + k * 4);
                solids[i] = new Solid { at = new Vector3(F(0), F(1), F(2)), size = new Vector3(F(3), F(4), F(5)), turn = F(6) };
            }
            return (raws, solids);
        }

        static Mesh Make(string file, Raw r)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            var mesh = new Mesh { name = file + " " + r.name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertexBufferParams(r.count, Layout);
            mesh.SetVertexBufferData(r.points, 0, 0, r.points.Length, 0, quiet);
            mesh.SetIndexBufferParams(r.tri.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(r.tri, 0, 0, r.tri.Length, quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, r.tri.Length) { bounds = r.box, vertexCount = r.count }, quiet);
            mesh.bounds = r.box;
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Away()
        {
            foreach (var m in Pieces.Values) if (m != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(m); else UnityEngine.Object.DestroyImmediate(m); }
            Pieces.Clear();
            Ready = false;
        }
    }
}
