using System;
using System.Runtime.InteropServices;

namespace Friendvale.People
{
    /// <summary>The half of a corner that places it: all that shadows need.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PlaceVertex
    {
        public float X, Y, Z;
        public uint Weights, Bones;     // four bytes each
    }

    /// <summary>The half of a corner that colours it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PaintVertex
    {
        public uint Normal, Tangent;    // signed bytes
        public ushort U, V;
        public uint Tint;               // r g b / 2.5, spare
        public uint Kind;               // sheet number x 85, skin, shade, spare
    }

    public sealed class DressedMesh
    {
        public PlaceVertex[] Places;
        public PaintVertex[] Paints;
        public ushort[] Triangles;
        public float Error;
        public int TopFrom, BottomFrom;     // the head's corners come first, then the top's from here, then the bottom's from there

        /// <summary>0 head, 1 top, 2 bottom.</summary>
        public int PartOf(int corner) => corner < TopFrom ? 0 : corner < BottomFrom ? 1 : 2;
    }

    /// <summary>
    /// Puts a head, a top and a bottom together into one mesh, so a dressed person is a single draw. Trousers are drawn in
    /// under the hem of the top, and hands, arms and legs take on the skin colour of the head. Plain C#, runs on any thread;
    /// tools/people/dressed.py does the same sums, and a test holds the two together.
    /// </summary>
    public static class Dresser
    {
        public const float TintRange = 2.5f;
        const int Ways = 32, Heights = 10;
        const float FirstHeight = 0.80f, HeightStep = 0.03f;

        public static DressedMesh Dress(Catalog.Item head, Part headPart, Catalog.Item top, Part topPart, Catalog.Item bottom, Part bottomPart)
        {
            int n = headPart.Vertices + topPart.Vertices + bottomPart.Vertices;
            if (n > 65535) throw new ArgumentException("Too many corners for one person");
            var m = new DressedMesh { Places = new PlaceVertex[n], Paints = new PaintVertex[n], Error = Math.Max(headPart.Error, Math.Max(topPart.Error, bottomPart.Error)) };
            Copy(headPart, m, 0, null, null);
            Copy(topPart, m, headPart.Vertices, head.tone, top.tone);
            int legs = headPart.Vertices + topPart.Vertices;
            Copy(bottomPart, m, legs, head.tone, bottom.tone);
            m.TopFrom = headPart.Vertices;
            m.BottomFrom = legs;
            var gone = TuckIn(m.Places, legs, bottomPart.Vertices, top.hem, top.room);

            var t = new ushort[headPart.Triangles.Length + topPart.Triangles.Length + bottomPart.Triangles.Length];
            int k = 0;
            foreach (ushort i in headPart.Triangles) t[k++] = i;
            foreach (ushort i in topPart.Triangles) t[k++] = (ushort)(i + headPart.Vertices);
            var b = bottomPart.Triangles;
            for (int i = 0; i < b.Length; i += 3)
            {
                if (gone[b[i]] && gone[b[i + 1]] && gone[b[i + 2]]) continue;
                t[k++] = (ushort)(b[i] + legs);
                t[k++] = (ushort)(b[i + 1] + legs);
                t[k++] = (ushort)(b[i + 2] + legs);
            }
            Array.Resize(ref t, k);
            m.Triangles = t;
            return m;
        }

        static void Copy(Part p, DressedMesh m, int at, float[] want, float[] has)
        {
            float r = 1f, g = 1f, b = 1f;
            if (want != null)
            {
                r = Bend.Clamp(want[0] / Math.Max(has[0], 1e-3f), 0.05f, TintRange);
                g = Bend.Clamp(want[1] / Math.Max(has[1], 1e-3f), 0.05f, TintRange);
                b = Bend.Clamp(want[2] / Math.Max(has[2], 1e-3f), 0.05f, TintRange);
            }
            for (int i = 0; i < p.Vertices; i++)
            {
                m.Places[at + i] = new PlaceVertex
                {
                    X = p.Places[i * 3] / 16000f, Y = p.Places[i * 3 + 1] / 16000f, Z = p.Places[i * 3 + 2] / 16000f,
                    Weights = BitConverter.ToUInt32(p.Weights, i * 4), Bones = BitConverter.ToUInt32(p.Bones, i * 4)
                };
                byte sheet = p.Kinds[i * 3], skin = p.Kinds[i * 3 + 1], shade = p.Kinds[i * 3 + 2];
                float s = sheet > 0 && want != null ? skin / 255f : 0f;
                m.Paints[at + i] = new PaintVertex
                {
                    Normal = Bytes(p.Normals[i * 3], p.Normals[i * 3 + 1], p.Normals[i * 3 + 2], 0),
                    Tangent = BitConverter.ToUInt32(p.Tangents, i * 4),
                    U = p.Uv[i * 2], V = p.Uv[i * 2 + 1],
                    Tint = Bytes(Share(1f + (r - 1f) * s), Share(1f + (g - 1f) * s), Share(1f + (b - 1f) * s), 0),
                    Kind = Bytes((byte)(sheet * 85), skin, shade, 0)
                };
            }
        }

        static byte Share(float v) => (byte)Math.Round(v / TintRange * 255f);
        static uint Bytes(byte a, byte b, byte c, byte d) => (uint)(a | b << 8 | c << 16 | d << 24);

        /// <summary>Draws the trousers in under the hem, and says which corners lie so far above it that nobody ever sees them.</summary>
        static bool[] TuckIn(PlaceVertex[] v, int from, int count, float[] hem, float[] room)
        {
            var gone = new bool[count];
            for (int c = 0; c < count; c++)
            {
                ref var p = ref v[from + c];
                float a = (float)((Math.Atan2(p.X, p.Z) + Math.PI) / (2 * Math.PI) * Ways);
                int i = (int)Math.Floor(a);
                float f = a - i;
                i %= Ways;
                int j = (i + 1) % Ways;
                float h = hem[i] * (1f - f) + hem[j] * f, limit;
                if (p.Y >= h)
                {
                    limit = 9f;
                    if (p.Y >= FirstHeight)
                    {
                        int k = (int)Bend.Clamp((p.Y - FirstHeight) / HeightStep, 0f, Heights - 1.001f);
                        limit = Math.Min(limit, Math.Min(Math.Min(room[i * Heights + k], room[j * Heights + k]), Math.Min(room[i * Heights + k + 1], room[j * Heights + k + 1])));
                    }
                }
                else
                {
                    // Below the hem the room opens out again.
                    int k = (int)Bend.Clamp((float)Math.Ceiling((h - FirstHeight) / HeightStep), 0f, Heights - 1);
                    limit = Math.Min(room[i * Heights + k], room[j * Heights + k]) + (h - p.Y);
                }
                limit -= 0.009f;
                gone[c] = p.Y > h + 0.05f;
                float d = (float)Math.Sqrt(p.X * p.X + p.Z * p.Z);
                if (d <= limit) continue;
                float s = Math.Max(limit, 0.03f) / Math.Max(d, 1e-6f);
                p.X *= s;
                p.Z *= s;
            }
            return gone;
        }
    }
}
