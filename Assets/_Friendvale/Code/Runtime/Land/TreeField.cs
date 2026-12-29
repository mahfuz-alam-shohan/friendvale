using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// Draws the trees and bushes near the camera as real models, many of a kind in one draw, without a game
    /// object each. Further out the flat pictures take over (the FarTrees shader folds them away nearer than
    /// the same distance, so a tree is never drawn twice or missed). Distances follow the quality level.
    /// </summary>
    public sealed class TreeField : MonoBehaviour
    {
        public PlantSet plants;

        // Low, Medium, High: full model up to, light model up to (metres).
        static readonly float[] NearTo = { 20f, 38f, 55f };
        static readonly float[] FarTo = { 55f, 85f, 120f };
        static readonly int TreeNearId = Shader.PropertyToID("_FvTreeNear");
        const int Batch = 400;

        List<Matrix4x4>[] nearLists, farLists;
        readonly Plane[] planes = new Plane[6];
        Camera cam;

        public static float FarRange(int level) => FarTo[Mathf.Clamp(level, 0, 2)];

        void OnEnable()
        {
            if (plants == null) return;
            nearLists = Lists(plants.near.Length);
            farLists = Lists(plants.near.Length);
        }

        static List<Matrix4x4>[] Lists(int n)
        {
            var a = new List<Matrix4x4>[n];
            for (int i = 0; i < n; i++) a[i] = new List<Matrix4x4>(16);
            return a;
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || plants == null) return;
            int level = QualitySettings.GetQualityLevel();
            Shader.SetGlobalFloat(TreeNearId, FarRange(level));
            Pick(cam, level, true);
            for (int s = 0; s < nearLists.Length; s++)
            {
                Draw(plants.near[s], nearLists[s], ShadowCastingMode.On);
                Draw(plants.far[s], farLists[s], ShadowCastingMode.Off);
            }
        }

        void Draw(Mesh mesh, List<Matrix4x4> list, ShadowCastingMode shadows)
        {
            if (list.Count == 0) return;
            var rp = new RenderParams(plants.leaves)
            {
                camera = cam,
                shadowCastingMode = shadows,
                receiveShadows = true,
                worldBounds = new Bounds(cam.transform.position, Vector3.one * 260f),
            };
            for (int i = 0; i < list.Count; i += Batch)
                Graphics.RenderMeshInstanced(rp, mesh, 0, list, Mathf.Min(Batch, list.Count - i), i);
        }

        /// <summary>Sorts the plants around a camera into near and far lists, leaving out what it can't see.</summary>
        void Pick(Camera c, int level, bool cull)
        {
            for (int s = 0; s < nearLists.Length; s++) { nearLists[s].Clear(); farLists[s].Clear(); }
            var eye = c.transform.position;
            float near = NearTo[Mathf.Clamp(level, 0, 2)], far = FarRange(level);
            GeometryUtility.CalculateFrustumPlanes(c, planes);
            MapLayout.CellOf(eye.x - far, eye.z - far, out int x0, out int z0);
            MapLayout.CellOf(eye.x + far, eye.z + far, out int x1, out int z1);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cz * MapLayout.CellsPerSide + cx;
                for (int i = plants.cellStart[cell]; i < plants.cellStart[cell + 1]; i++)
                {
                    var p = plants.at[i];
                    float dx = p.x - eye.x, dz = p.z - eye.z, d = dx * dx + dz * dz;
                    int s = plants.shape[i];
                    float reach = plants.small[s] ? far * 0.75f : far;
                    if (d >= reach * reach) continue;
                    float size = plants.size[i], h = plants.height[s] * size;
                    // A tree behind the camera can still throw its shadow into view, so near ones get a wide margin.
                    if (cull && !Seen(new Vector3(p.x, p.y + h * 0.5f, p.z), h * 0.62f + (d < 400f ? 8f : 0f))) continue;
                    var m = Matrix4x4.TRS(p, Quaternion.Euler(0f, plants.yaw[i] * (360f / 256f), 0f), new Vector3(size, size, size));
                    (d < near * near ? nearLists : farLists)[s].Add(m);
                }
            }
        }

        bool Seen(Vector3 centre, float radius)
        {
            for (int i = 0; i < 4; i++) if (planes[i].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        /// <summary>How many triangles the last frame's trees had (for the speed readout and tests).</summary>
        public int LastTriangles()
        {
            long n = 0;
            for (int s = 0; s < nearLists.Length; s++)
                n += nearLists[s].Count * (long)plants.near[s].GetIndexCount(0) + farLists[s].Count * (long)plants.far[s].GetIndexCount(0);
            return (int)(n / 3);
        }

        /// <summary>For the builder's still pictures: the same trees as ordinary objects under one parent.</summary>
        public GameObject Still(Camera c, int level)
        {
            nearLists ??= Lists(plants.near.Length);
            farLists ??= Lists(plants.near.Length);
            Shader.SetGlobalFloat(TreeNearId, FarRange(level));
            Pick(c, level, false);
            var root = new GameObject("Still trees");
            for (int s = 0; s < nearLists.Length; s++)
            {
                foreach (var m in nearLists[s]) Stand(root, plants.near[s], m);
                foreach (var m in farLists[s]) Stand(root, plants.far[s], m);
            }
            return root;
        }

        void Stand(GameObject root, Mesh mesh, Matrix4x4 m)
        {
            var go = new GameObject("t");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            go.transform.localScale = m.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = plants.leaves;
        }
    }
}
