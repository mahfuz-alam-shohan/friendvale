using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The ready-made models (houses, shops, lamps, fences...) made by tools/art/make_library.py and kept in
    /// Art/Building/models.bytes. Each has a near version and a light far version ("name#far").
    /// Colours in a model say which paint goes where; Append mixes in the plot's own paints.
    /// </summary>
    public sealed class ModelLibrary
    {
        public sealed class Model
        {
            public string name;
            public Vector3[] pos, nrm;
            public Vector4[] uv;       // u, v, layer, spare
            public Color32[] mask;     // shade, wall paint, roof paint, accent paint
            public int[] tri;
            public Vector3 min, max;
        }

        readonly Dictionary<string, Model> models = new Dictionary<string, Model>();

        public IEnumerable<string> Names => models.Keys;
        public bool Has(string name) => models.ContainsKey(name);

        public Model Get(string name, bool far = false)
        {
            if (models.TryGetValue(far ? name + "#far" : name, out var m)) return m;
            throw new Exception($"No model called '{name}'{(far ? " (far version)" : "")} in models.bytes");
        }

        public static ModelLibrary Load(byte[] data)
        {
            var lib = new ModelLibrary();
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "FVM1") throw new Exception("models.bytes is not a Friendvale model file");
                int count = r.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    var m = new Model { name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())) };
                    int nv = r.ReadInt32(), nt = r.ReadInt32();
                    m.pos = new Vector3[nv]; m.nrm = new Vector3[nv]; m.uv = new Vector4[nv]; m.mask = new Color32[nv]; m.tri = new int[nt];
                    for (int i = 0; i < nv; i++) m.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) m.nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) { m.uv[i].x = r.ReadSingle(); m.uv[i].y = r.ReadSingle(); }
                    for (int i = 0; i < nv; i++) { m.uv[i].z = r.ReadSingle(); m.uv[i].w = r.ReadSingle(); }
                    for (int i = 0; i < nv; i++) m.mask[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    for (int i = 0; i < nt; i++) m.tri[i] = nv < 65536 ? r.ReadUInt16() : r.ReadInt32();
                    m.min = m.max = nv > 0 ? m.pos[0] : Vector3.zero;
                    foreach (var p in m.pos) { m.min = Vector3.Min(m.min, p); m.max = Vector3.Max(m.max, p); }
                    lib.models[m.name] = m;
                }
            }
            return lib;
        }

        /// <summary>The paints of one building or object.</summary>
        public struct Paints
        {
            public Color32 wall, roof, accent;
            public static readonly Paints None = new Paints { wall = MeshBatch.White, roof = MeshBatch.White, accent = MeshBatch.White };
        }

        /// <summary>Adds a model to a batch: turned by yaw degrees, moved to `at` (both in the batch's space), maybe mirrored.</summary>
        public void Append(MeshBatch b, string name, Vector3 at, float yaw, Paints paints, bool far = false, bool mirror = false, float scale = 1f, float shade = 1f)
        {
            var m = Get(name, far);
            float a = yaw * Mathf.PI / 180f, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            float fx = mirror ? -1f : 1f;
            int start = b.pos.Count;
            Vector3 Turn(Vector3 p) => new Vector3(p.x * fx * cos + p.z * sin, p.y, -p.x * fx * sin + p.z * cos);
            for (int i = 0; i < m.pos.Length; i++)
            {
                b.pos.Add(Turn(m.pos[i]) * scale + at);
                b.nrm.Add(Turn(m.nrm[i]));
                var t = m.uv[i];
                if (mirror && (int)t.z != (int)Surface.Glass && !Letters(t.z)) t.x = -t.x;
                if (mirror && Letters(t.z)) t.x = MirrorSign(m, i);
                b.uv.Add(t);
                var k = m.mask[i];
                b.col.Add(new Color32(Mix(k.g, paints.wall.r, k.b, paints.roof.r, k.a, paints.accent.r),
                                      Mix(k.g, paints.wall.g, k.b, paints.roof.g, k.a, paints.accent.g),
                                      Mix(k.g, paints.wall.b, k.b, paints.roof.b, k.a, paints.accent.b),
                                      (byte)(k.r * shade)));
            }
            for (int i = 0; i < m.tri.Length; i += 3)
            {
                b.tri.Add(start + m.tri[i]);
                b.tri.Add(start + m.tri[mirror ? i + 2 : i + 1]);
                b.tri.Add(start + m.tri[mirror ? i + 1 : i + 2]);
            }
        }

        static bool Letters(float surface) => (int)surface == (int)Surface.Signs || (int)surface == (int)Surface.Signs2;

        // Lettering must not come out mirrored: swap a sign's left and right within its own board.
        static float MirrorSign(Model m, int i)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int k = Math.Max(0, i - 15); k < Math.Min(m.uv.Length, i + 16); k++)
            {
                if ((int)m.uv[k].z != (int)m.uv[i].z || (m.nrm[k] - m.nrm[i]).sqrMagnitude > 0.01f) continue;
                lo = Mathf.Min(lo, m.uv[k].x); hi = Mathf.Max(hi, m.uv[k].x);
            }
            return lo + hi - m.uv[i].x;
        }

        static byte Mix(byte w, byte wall, byte r, byte roof, byte a, byte accent)
        {
            float v = 1f;
            v *= 1f + (wall / 255f - 1f) * (w / 255f);
            v *= 1f + (roof / 255f - 1f) * (r / 255f);
            v *= 1f + (accent / 255f - 1f) * (a / 255f);
            return (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
        }

        public static Color32 Hex(string s)
        {
            if (string.IsNullOrEmpty(s)) return MeshBatch.White;
            if (s[0] == '#') s = s.Substring(1);
            int v = Convert.ToInt32(s, 16);
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }
    }
}
