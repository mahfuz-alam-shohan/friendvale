using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Every block of town and village once more as one light mesh and one draw, always there, so streets and houses
    /// stand in the distance also where their cell isn't loaded. Close by, the block itself takes over; from far out
    /// in the country, 256 m of town at a time is one even lighter mesh.
    /// </summary>
    public sealed class TownFar : MonoBehaviour
    {
        public MeshRenderer[] blocks = new MeshRenderer[0];
        public float half = 32f;
        /// <summary>The large pieces, and which of them each block is part of.</summary>
        public MeshRenderer[] districts = new MeshRenderer[0];
        public int[] districtOf = new int[0];
        public float districtHalf = 128f;

        /// <summary>Metres from a block's edge to where it becomes one mesh, on Low, Medium and High.</summary>
        static readonly float[] Reach = { 55f, 80f, 120f };
        const float Slack = 6f;         // walking along the edge doesn't flip it back and forth
        const float DistrictReach = 230f;
        const float Lift = 0.3f;        // over the simple land, which is less exact than the real one

        static TownFar one;
        TownBlock[] here = new TownBlock[0];
        Transform eye;
        int turn;
        float zoom = 1f;

        void OnEnable()
        {
            one = this;
            if (here.Length != blocks.Length) here = new TownBlock[blocks.Length];
        }

        void OnDisable()
        {
            if (one == this) one = null;
        }

        public static void Arrive(TownBlock b)
        {
            b.Show(false);
            if (one == null || b.number >= one.blocks.Length) { b.Show(true); return; }
            if (one.here.Length != one.blocks.Length) one.here = new TownBlock[one.blocks.Length];
            one.here[b.number] = b;
            if (one.eye != null) one.Look(b.number, one.eye.position, true);
            else b.Show(true);
        }

        public static void Leave(TownBlock b)
        {
            if (one == null || b.number >= one.here.Length || one.here[b.number] != b) return;
            one.here[b.number] = null;
            if (one.eye != null) one.Look(b.number, one.eye.position, true);
        }

        void LateUpdate()
        {
            if (eye == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                eye = cam.transform;
                LookAll(eye.position);
            }
            // An eighth of the blocks each frame.
            turn = (turn + 1) % 8;
            var from = eye.position;
            zoom = ViewZoom.Of(Camera.main);
            if (turn == 0) LookAtDistricts(from);
            for (int i = turn; i < blocks.Length; i += 8) Look(i, from, false);
        }

        /// <summary>Picks the version of every block for a viewer at this place.</summary>
        public void LookAll(Vector3 from)
        {
            if (here.Length != blocks.Length) here = new TownBlock[blocks.Length];
            LookAtDistricts(from);
            for (int i = 0; i < blocks.Length; i++) Look(i, from, true);
        }

        /// <summary>For the builder, which has all blocks open at once.</summary>
        public void Take(TownBlock[] all)
        {
            here = new TownBlock[blocks.Length];
            foreach (var b in all) here[b.number] = b;
        }

        void LookAtDistricts(Vector3 from)
        {
            for (int i = 0; i < districts.Length; i++)
            {
                float d = Away(from, districts[i].transform.position, districtHalf);
                bool was = !districts[i].forceRenderingOff, now = d > DistrictReach - (was ? Slack * 2f : 0f);
                if (now == was) continue;
                districts[i].forceRenderingOff = !now;
                // Its blocks follow in the same frame, so nothing is drawn twice or missed.
                for (int b = 0; b < blocks.Length; b++) if (districtOf[b] == i) Look(b, from, true);
            }
        }

        static float Away(Vector3 from, Vector3 at, float half)
        {
            float x = Mathf.Max(0f, Mathf.Abs(from.x - at.x) - half), z = Mathf.Max(0f, Mathf.Abs(from.z - at.z) - half), y = Mathf.Max(0f, from.y - at.y - 30f);
            return Mathf.Sqrt(x * x + y * y + z * z);
        }

        void Look(int i, Vector3 from, bool anyway)
        {
            var mesh = blocks[i];
            var t = mesh.transform;
            var at = t.position;
            bool shown = !mesh.forceRenderingOff, there = here[i] != null;
            float d = Away(from, at, half);
            float reach = Reach[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Reach.Length - 1)] * zoom + (shown ? -Slack : 0f);
            bool asDistrict = i < districtOf.Length && !districts[districtOf[i]].forceRenderingOff;
            bool asOne = !there || asDistrict || d > reach, show = asOne && !asDistrict;
            if (there && (anyway || shown != show)) here[i].Show(!asOne);
            mesh.forceRenderingOff = !show;
            float up = there ? 0f : Lift;
            if (!Mathf.Approximately(at.y, up)) t.position = new Vector3(at.x, up, at.z);
        }
    }
}
