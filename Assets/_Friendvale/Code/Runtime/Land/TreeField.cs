using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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

        // Near trees: one list per shape and side one sees them from (see Side). Then light models, then shadows alone.
        List<Matrix4x4>[] nearLists, farLists, shadowLists;
        float[] nearFrom;                       // how far the nearest of each near list stands
        float[] howFar = new float[256];        // the plants in reach, sorted from near to far
        int[] which = new int[256];
        readonly Plane[] planes = new Plane[6];
        Camera cam;
        Light sun;

        public const int Sides = 4;
        public static float FarRange(int level) => FarTo[Mathf.Clamp(level, 0, 2)];

        /// <summary>For tests: the numbers of the plants whose shadows the last Pick drew; null leaves it out.</summary>
        public List<int> casters;

        void OnEnable()
        {
            if (plants != null) MakeLists();
        }

        void MakeLists()
        {
            if (nearLists != null) return;
            nearLists = Lists(plants.near.Length * Sides);
            farLists = Lists(plants.near.Length);
            shadowLists = Lists(plants.near.Length);
            nearFrom = new float[nearLists.Length];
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
            if (sun == null) sun = RenderSettings.sun;
            int level = QualitySettings.GetQualityLevel();
            zoom = ViewZoom.Of(cam);
            Shader.SetGlobalFloat(TreeNearId, FarRange(level) * zoom);
            var pipeline = UniversalRenderPipeline.asset;
            bool shadows = sun != null && sun.shadows != LightShadows.None && pipeline != null && pipeline.supportsMainLightShadows;
            Pick(cam, level, true, sun != null ? -sun.transform.forward : Vector3.up, shadows ? pipeline.shadowDistance : 0f);
            for (int s = 0; s < farLists.Length; s++)
            {
                for (int k = 0; k < Sides; k++)
                {
                    int l = s * Sides + k;
                    Draw(plants.near[s], k, nearLists[l], ShadowCastingMode.Off, NearProps(level), Turn(nearFrom[l]));
                }
                // One list a shape: by the sun's quarter it was four times the draws, which cost the processor more than it saved.
                Draw(plants.far[s], 0, shadowLists[s], ShadowCastingMode.ShadowsOnly, Whole, 0);
                Draw(plants.far[s], 0, farLists[s], ShadowCastingMode.Off, FarProps(level, plants.small[s]), Turns - 1);
            }
        }

        const float Band = 6f;       // metres over which the full model hands over to the light one
        const float SmallShare = 0.75f;
        static readonly int SwapId = Shader.PropertyToID("_FvSwap");
        MaterialPropertyBlock whole, nearProps, farProps, bushProps;
        int propsLevel = -1;
        float zoom = 1f, propsZoom;   // a zoomed scene camera sees full models further out

        MaterialPropertyBlock Whole { get { Props(propsLevel); return whole; } }
        MaterialPropertyBlock NearProps(int level) { Props(level); return nearProps; }
        MaterialPropertyBlock FarProps(int level, bool small) { Props(level); return small ? bushProps : farProps; }

        /// <summary>The distances of the hand-over for the shader (_FvSwap in Foliage.shader).</summary>
        void Props(int level)
        {
            if (whole != null && level == propsLevel && zoom == propsZoom) return;
            propsLevel = level; propsZoom = zoom;
            float near = NearTo[Mathf.Clamp(level, 0, 2)] * zoom, far = FarRange(level) * zoom;
            whole = new MaterialPropertyBlock(); nearProps = new MaterialPropertyBlock(); farProps = new MaterialPropertyBlock(); bushProps = new MaterialPropertyBlock();
            whole.SetVector(SwapId, Vector4.zero);
            nearProps.SetVector(SwapId, new Vector4(0f, 0f, near - 3f, 1f / 3f));
            farProps.SetVector(SwapId, new Vector4(near - Band, 1f / 3.5f, far - 4f, 1f / 4f));
            bushProps.SetVector(SwapId, new Vector4(near - Band, 1f / 3.5f, far * SmallShare - 8f, -1f / 8f));
        }

        // Trees near the camera are drawn before those behind them, so the phone skips the leaves they hide. Unity would sort by
        // state on this chip, so each distance has its own place in the queue: the same material, drawn a moment later.
        const int Turns = 5;
        static readonly float[] TurnFrom = { 9f, 18f, 32f };
        Material[] turns;

        static int Turn(float nearest)
        {
            int t = 0;
            while (t < TurnFrom.Length && nearest > TurnFrom[t]) t++;
            return t;
        }

        Material InTurn(int turn)
        {
            if (turn == 0) return plants.leaves;
            if (turns == null) turns = new Material[Turns];
            if (turns[turn] == null) turns[turn] = new Material(plants.leaves) { renderQueue = plants.leaves.renderQueue + turn, hideFlags = HideFlags.DontSave };
            return turns[turn];
        }

        void OnDestroy()
        {
            if (turns != null) foreach (var m in turns) if (m != null) Destroy(m);
        }

        void Draw(Mesh mesh, int part, List<Matrix4x4> list, ShadowCastingMode shadows, MaterialPropertyBlock props, int turn)
        {
            if (list.Count == 0) return;
            var rp = new RenderParams(InTurn(turn))
            {
                camera = cam,
                shadowCastingMode = shadows,
                receiveShadows = true,
                matProps = props,
                worldBounds = new Bounds(cam.transform.position, Vector3.one * 260f),
            };
            for (int i = 0; i < list.Count; i += Batch)
                Graphics.RenderMeshInstanced(rp, mesh, part, list, Mathf.Min(Batch, list.Count - i), i);
        }

        /// <summary>
        /// Sorts the plants around a camera into near and far lists, leaving out what it can't see. Shadows are
        /// chosen on their own: a tree beside or behind the camera still throws its shadow into the picture.
        /// </summary>
        public void Pick(Camera c, int level, bool cull, Vector3 toSun, float shadowRange)
        {
            MakeLists();
            foreach (var l in nearLists) l.Clear();
            foreach (var l in farLists) l.Clear();
            foreach (var l in shadowLists) l.Clear();
            casters?.Clear();
            var eye = c.transform.position;
            float near = NearTo[Mathf.Clamp(level, 0, 2)] * zoom, far = FarRange(level) * zoom;
            GeometryUtility.CalculateFrustumPlanes(c, planes);
            MapLayout.CellOf(eye.x - far, eye.z - far, out int x0, out int z0);
            MapLayout.CellOf(eye.x + far, eye.z + far, out int x1, out int z1);
            int found = 0;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cz * MapLayout.CellsPerSide + cx;
                for (int i = plants.cellStart[cell]; i < plants.cellStart[cell + 1]; i++)
                {
                    var p = plants.at[i];
                    float dx = p.x - eye.x, dz = p.z - eye.z, d = dx * dx + dz * dz;
                    float reach = plants.small[plants.shape[i]] ? far * SmallShare : far;
                    if (d >= reach * reach) continue;
                    if (found == which.Length) { System.Array.Resize(ref which, found * 2); System.Array.Resize(ref howFar, found * 2); }
                    which[found] = i;
                    howFar[found++] = d;
                }
            }
            System.Array.Sort(howFar, which, 0, found);
            for (int l = 0; l < nearFrom.Length; l++) nearFrom[l] = 1e9f;
            for (int f = 0; f < found; f++)
            {
                int i = which[f], s = plants.shape[i];
                var p = plants.at[i];
                float dx = p.x - eye.x, dz = p.z - eye.z, d = howFar[f];
                float size = plants.size[i], h = plants.height[s] * size, r = h * 0.62f;
                var middle = new Vector3(p.x, p.y + h * 0.5f, p.z);
                bool seen = !cull || Seen(middle, r);
                bool casts = shadowRange > 0f && ShadowSeen(middle, r, h, toSun, eye, shadowRange);
                if (!seen && !casts) continue;
                var m = Stands(i);
                if (casts) { shadowLists[s].Add(m); casters?.Add(i); }
                if (!seen) continue;
                if (d < near * near)
                {
                    int l = s * Sides + Side(dx, dz, plants.yaw[i] * (360f / 256f));
                    if (nearLists[l].Count == 0) nearFrom[l] = Mathf.Sqrt(d);
                    nearLists[l].Add(m);
                }
                if (d > (near - Band) * (near - Band)) farLists[s].Add(m);
            }
        }

        // A plant never moves, so where it stands is worked out once, the first time it comes into reach, and not again every frame.
        Matrix4x4[] stands;
        bool[] stood;

        Matrix4x4 Stands(int i)
        {
            if (stands == null || stands.Length != plants.at.Length) { stands = new Matrix4x4[plants.at.Length]; stood = new bool[plants.at.Length]; }
            if (!stood[i])
            {
                float size = plants.size[i];
                stands[i] = Matrix4x4.TRS(plants.at[i], Quaternion.Euler(0f, plants.yaw[i] * (360f / 256f), 0f), new Vector3(size, size, size));
                stood[i] = true;
            }
            return stands[i];
        }

        /// <summary>
        /// Which quarter one looks at a tree from. Its model holds the same leaves in four orders, front ones first,
        /// so the phone never works out leaves that others hide.
        /// </summary>
        static int Side(float dx, float dz, float yaw) =>
            Quarter(Mathf.Atan2(-dx, -dz) * Mathf.Rad2Deg - yaw);

        static int Quarter(float degrees) => Mathf.RoundToInt(degrees / (360f / Sides)) & (Sides - 1);

        bool Seen(Vector3 centre, float radius)
        {
            for (int i = 0; i < 4; i++) if (planes[i].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        /// <summary>Whether any of a tree's shadow can be in the picture: its ball, drawn out along the light to the ground.</summary>
        bool ShadowSeen(Vector3 centre, float radius, float height, Vector3 toSun, Vector3 eye, float range)
        {
            if (toSun.y < 0.05f) return false;
            // Until the top of the tree has reached the ground, not only its middle: with a low sun the tip of the shadow
            // lies twenty metres beyond that of the middle. 3 m more, for ground that falls away.
            var end = centre - toSun * ((height + 3f) / toSun.y);
            for (int i = 0; i < 4; i++)
                if (planes[i].GetDistanceToPoint(centre) < -radius && planes[i].GetDistanceToPoint(end) < -radius) return false;
            var along = end - centre;
            float t = Mathf.Clamp01(Vector3.Dot(eye - centre, along) / along.sqrMagnitude);
            return (centre + along * t - eye).sqrMagnitude < (range + radius) * (range + radius);
        }

        /// <summary>How many triangles the last frame's trees had (for the speed readout and tests).</summary>
        public int LastTriangles()
        {
            long n = 0;
            for (int s = 0; s < farLists.Length; s++)
            {
                for (int k = 0; k < Sides; k++) n += nearLists[s * Sides + k].Count * (long)plants.near[s].GetIndexCount(0);
                n += farLists[s].Count * (long)plants.far[s].GetIndexCount(0);
            }
            return (int)(n / 3);
        }

        /// <summary>For the builder's still pictures: the same trees as ordinary objects under one parent.</summary>
        public GameObject Still(Camera c, int level)
        {
            Shader.SetGlobalFloat(TreeNearId, FarRange(level));
            Pick(c, level, false, Vector3.up, 0f);
            var root = new GameObject("Still trees");
            for (int s = 0; s < farLists.Length; s++)
            {
                for (int k = 0; k < Sides; k++) foreach (var m in nearLists[s * Sides + k]) Stand(root, plants.near[s], m, NearProps(level));
                foreach (var m in farLists[s]) Stand(root, plants.far[s], m, FarProps(level, plants.small[s]));
            }
            return root;
        }

        void Stand(GameObject root, Mesh mesh, Matrix4x4 m, MaterialPropertyBlock props)
        {
            var go = new GameObject("t");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            go.transform.localScale = m.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = plants.leaves;
            r.SetPropertyBlock(props);
        }
    }
}
