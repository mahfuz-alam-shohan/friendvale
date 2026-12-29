using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// 64 m of town: close by, its street and plots are drawn one by one, each with its own near and far version;
    /// from further away the whole block is one light mesh and one draw. Looks every few frames, never all at once.
    /// </summary>
    public sealed class TownBlock : MonoBehaviour
    {
        public MeshRenderer[] close;
        public MeshRenderer distant;
        public float half = 32f;

        /// <summary>Metres from the block's edge to where it becomes one mesh, on Low, Medium and High.</summary>
        static readonly float[] Reach = { 55f, 80f, 120f };
        const float Slack = 6f;   // walking along the edge doesn't flip it back and forth

        bool far;
        int turn;
        Transform eye;

        void OnEnable()
        {
            turn = Random.Range(0, 12);
            Show(false);
        }

        void Update()
        {
            if (++turn % 12 != 0) return;
            if (eye == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                eye = cam.transform;
            }
            Look(eye.position);
        }

        /// <summary>Picks the version for a viewer at this place.</summary>
        public void Look(Vector3 from)
        {
            var at = transform.position;
            float x = Mathf.Max(0f, Mathf.Abs(from.x - at.x) - half), z = Mathf.Max(0f, Mathf.Abs(from.z - at.z) - half), y = from.y - at.y;
            float reach = Reach[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Reach.Length - 1)] + (far ? -Slack : 0f);
            bool now = x * x + y * y + z * z > reach * reach;
            if (now != far) Show(now);
        }

        void Show(bool asOne)
        {
            far = asOne;
            foreach (var r in close) if (r != null) r.forceRenderingOff = asOne;
            if (distant != null) distant.forceRenderingOff = !asOne;
        }
    }
}
