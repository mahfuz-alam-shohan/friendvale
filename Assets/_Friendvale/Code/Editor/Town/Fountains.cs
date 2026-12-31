using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The water of the square's fountain: up from the top in a small bell, over the rims of both bowls in thin sheets, and rippled water in all
    /// three. The measures are those of the stone (tools/art/civic.py, fountain). Water.shader makes it move; no code runs for it in the game.
    /// </summary>
    static class Fountains
    {
        const string Picture = "Assets/_Friendvale/Art/Effects/Water/water.png";
        const float Pull = 9.8f, Reach = 150f;   // it has faded out by then (Water.shader)

        public static void Assemble(List<Vector3> spots, string dir, Action<GameObject> place)
        {
            if (spots.Count == 0) return;
            var mesh = Water();
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
            var mat = new Material(LandBuilder.Find("Friendvale/Water")) { name = "FountainWater" };
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Picture);
            if (picture == null) throw new Exception("No picture of water: " + Picture);
            mat.SetTexture("_Water", picture);
            AssetDatabase.CreateAsset(mat, $"{dir}/FountainWater.mat");
            foreach (var at in spots)
            {
                var go = new GameObject("Fountain water");
                go.transform.position = at;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                LandBuilder.Quiet(r, mat);
                // Not drawn at all past its reach. 58 degree view, and Low's LOD bias: the others draw it further than need be, never less.
                var group = go.AddComponent<LODGroup>();
                group.localReferencePoint = mesh.bounds.center;
                group.size = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                group.SetLODs(new[] { new LOD(group.size / (2f * (Reach + group.size) * 0.5543f) * 0.6f, new Renderer[] { r }) });
                place(go);
            }
        }

        /// <summary>Seen from outside the far side is drawn first: pools, then the sheets from the lowest up.</summary>
        internal static Mesh Water()
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var kind = new List<Vector2>(); var tris = new List<int>();

            // Rings of corners: how far out, how high, the picture's second number, how much.
            void Lathe(int round, bool still, params (float r, float y, float v, float much)[] rings)
            {
                int first = pos.Count;
                for (int j = 0; j < rings.Length; j++)
                    for (int i = 0; i <= round; i++)
                    {
                        float a = i * 2f * Mathf.PI / round;
                        // A sheet is never quite round.
                        float r = rings[j].r * (still ? 1f : 1f + 0.012f * Mathf.Sin(a * 5f + j * 0.6f));
                        pos.Add(new Vector3(Mathf.Cos(a) * r, rings[j].y, Mathf.Sin(a) * r));
                        uv.Add(new Vector2(i / (float)round, rings[j].v));
                        kind.Add(new Vector2(still ? 1f : 0f, rings[j].much));
                    }
                for (int j = 0; j + 1 < rings.Length; j++)
                    for (int i = 0; i < round; i++)
                    {
                        int k = first + j * (round + 1) + i, n = k + round + 1;
                        tris.Add(k); tris.Add(n); tris.Add(n + 1); tris.Add(k); tris.Add(n + 1); tris.Add(k + 1);
                    }
            }

            // Water that leaves at one height with some speed outwards and upwards, until it lands.
            void Falls(int round, int rows, float r, float y, float outwards, float up, float land, float from, float to)
            {
                float whole = (up + Mathf.Sqrt(up * up + 2f * Pull * (y - land))) / Pull;
                var rings = new (float, float, float, float)[rows + 1];
                for (int j = 0; j <= rows; j++)
                {
                    float t = whole * j / rows;
                    rings[j] = (r + outwards * t, y + up * t - 0.5f * Pull * t * t, t, Mathf.Lerp(from, to, j / (float)rows));
                }
                Lathe(round, false, rings);
            }

            Lathe(40, true, (3.05f, 0.515f, 3.05f, 0f), (2.4f, 0.515f, 2.4f, 0.12f), (1.95f, 0.515f, 1.95f, 0.55f), (1.63f, 0.515f, 1.63f, 1f), (1.35f, 0.515f, 1.35f, 0.5f), (0.5f, 0.515f, 0.5f, 0.1f));
            Lathe(32, true, (1.405f, 2.132f, 1.4f, 0.1f), (1.0f, 2.125f, 1f, 0.15f), (0.68f, 2.125f, 0.68f, 0.9f), (0.15f, 2.125f, 0.15f, 0.2f));
            Lathe(20, true, (0.525f, 2.892f, 0.52f, 0.3f), (0.33f, 2.888f, 0.33f, 0.9f), (0.08f, 2.888f, 0.08f, 0.6f));
            Falls(40, 7, 1.405f, 2.132f, 0.38f, 0f, 0.515f, 0.85f, 0.62f);
            Falls(24, 5, 0.525f, 2.892f, 0.36f, 0f, 2.125f, 0.9f, 0.7f);
            Falls(16, 8, 0.02f, 3.22f, 0.47f, 2.3f, 2.89f, 1f, 0.7f);

            var mesh = new Mesh { name = "FountainWater" };
            mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetUVs(1, kind); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
