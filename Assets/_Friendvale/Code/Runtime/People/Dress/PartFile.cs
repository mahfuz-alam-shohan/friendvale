using System;

namespace Friendvale.People
{
    /// <summary>One version (near or far) of a head, top or bottom, as tools/people/parts.py wrote it.</summary>
    public sealed class Part
    {
        public int Vertices;
        public float Error;
        public short[] Places;       // x y z, 1/16000 m
        public byte[] Normals;       // x y z, signed bytes
        public byte[] Tangents;      // x y z w, signed bytes
        public ushort[] Uv;
        public byte[] Kinds;         // sheet number, skin, shade
        public byte[] Bones, Weights;
        public ushort[] Triangles;

        public static Part[] Read(byte[] d)
        {
            if (d.Length < 8 || d[0] != 'F' || d[1] != 'V' || d[2] != 'P' || d[3] != '1') throw new FormatException("Not a Friendvale part file");
            var all = new Part[BitConverter.ToInt32(d, 4)];
            int at = 8;
            for (int i = 0; i < all.Length; i++)
            {
                int n = BitConverter.ToInt32(d, at), t = BitConverter.ToInt32(d, at + 4);
                var p = all[i] = new Part { Vertices = n, Error = BitConverter.ToSingle(d, at + 8) };
                at += 12;
                p.Places = new short[n * 3]; Take(p.Places, 2);
                p.Normals = new byte[n * 3]; Take(p.Normals, 1);
                p.Tangents = new byte[n * 4]; Take(p.Tangents, 1);
                p.Uv = new ushort[n * 2]; Take(p.Uv, 2);
                p.Kinds = new byte[n * 3]; Take(p.Kinds, 1);
                p.Bones = new byte[n * 4]; Take(p.Bones, 1);
                p.Weights = new byte[n * 4]; Take(p.Weights, 1);
                p.Triangles = new ushort[t]; Take(p.Triangles, 2);
            }
            return all;

            void Take(Array to, int size)
            {
                Buffer.BlockCopy(d, at, to, 0, to.Length * size);
                at += to.Length * size;
            }
        }
    }
}
