using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.Places
{
    /// <summary>A hose or a cable that hangs between two moving ends. One small mesh, made anew only while an end moves.</summary>
    public sealed class Rope : MonoBehaviour
    {
        const int Links = 18, Sides = 6;
        struct Corner { public Vector3 at; public sbyte nx, ny, nz, nw; public Color32 colour; public Vector2 uv; public Color32 kind; }

        readonly Corner[] corners = new Corner[(Links + 1) * Sides];
        Mesh mesh;
        Vector3 a, b;
        float thick;
        Color32 colour;

        public static Rope Make(Material skin, float thick, Color32 colour)
        {
            var go = new GameObject("Hose") { hideFlags = HideFlags.DontSave };
            var r = go.AddComponent<Rope>();
            r.thick = thick; r.colour = colour;
            r.mesh = new Mesh { name = "Hose", hideFlags = HideFlags.HideAndDontSave };
            r.mesh.MarkDynamic();
            r.mesh.SetVertexBufferParams(r.corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4));
            var tri = new ushort[Links * Sides * 6];
            for (int i = 0, t = 0; i < Links; i++)
                for (int k = 0; k < Sides; k++, t += 6)
                {
                    int p = i * Sides + k, q = i * Sides + (k + 1) % Sides;
                    tri[t] = (ushort)p; tri[t + 1] = (ushort)q; tri[t + 2] = (ushort)(p + Sides);
                    tri[t + 3] = (ushort)q; tri[t + 4] = (ushort)(q + Sides); tri[t + 5] = (ushort)(p + Sides);
                }
            r.mesh.SetIndexBufferParams(tri.Length, IndexFormat.UInt16);
            r.mesh.SetIndexBufferData(tri, 0, 0, tri.Length);
            r.mesh.SetSubMesh(0, new SubMeshDescriptor(0, tri.Length));
            go.AddComponent<MeshFilter>().sharedMesh = r.mesh;
            Place.Quiet(go.AddComponent<MeshRenderer>(), skin);
            return r;
        }

        /// <summary>Hangs from one place to another. out_: the way it leaves the first; floor: it lies on that and goes no lower.</summary>
        public void Hang(Vector3 from, Vector3 out_, Vector3 to, Vector3 into, float slack, float floor)
        {
            if ((from - a).sqrMagnitude < 1e-6f && (to - b).sqrMagnitude < 1e-6f) return;
            a = from; b = to;
            float far = Vector3.Distance(from, to);
            Vector3 p1 = from + out_ * (0.25f + far * 0.2f) + Vector3.down * slack, p2 = to + into * (0.25f + far * 0.2f) + Vector3.down * slack;
            Vector3 Along(float t) { float u = 1f - t; var p = from * (u * u * u) + p1 * (3f * u * u * t) + p2 * (3f * u * t * t) + to * (t * t * t); p.y = Mathf.Max(p.y, floor + thick); return p; }
            Vector3 low = from, high = from;
            for (int i = 0; i <= Links; i++)
            {
                float t = i / (float)Links;
                var p = Along(t);
                low = Vector3.Min(low, p); high = Vector3.Max(high, p);
                var way = (Along(Mathf.Min(1f, t + 0.01f)) - Along(Mathf.Max(0f, t - 0.01f))).normalized;
                var x = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var y = Vector3.Cross(x, way);
                for (int k = 0; k < Sides; k++)
                {
                    float r = k * 2f * Mathf.PI / Sides;
                    var n = x * Mathf.Cos(r) + y * Mathf.Sin(r);
                    corners[i * Sides + k] = new Corner { at = p + n * thick, nx = (sbyte)(n.x * 127f), ny = (sbyte)(n.y * 127f), nz = (sbyte)(n.z * 127f), colour = colour, uv = new Vector2(k * 0.02f, t * far / 1.5f), kind = new Color32(8, 200, 0, 0) };
                }
            }
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 0.1f);
        }

        void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }
    }
}
