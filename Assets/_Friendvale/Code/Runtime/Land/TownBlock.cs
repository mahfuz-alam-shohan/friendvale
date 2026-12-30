using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// 64 m of town in its cell's scene: the street and the plots on it, drawn one by one, each with its own near and
    /// far version. TownFar says when the block is far enough away to be one light mesh instead.
    /// </summary>
    public sealed class TownBlock : MonoBehaviour
    {
        public int number;
        public MeshRenderer[] close;

        void OnEnable()
        {
            foreach (var r in close) if (r != null && r.name.StartsWith("Street_")) r.sharedMaterial = Later(r.sharedMaterial);
            TownFar.Arrive(this);
        }

        void OnDisable() => TownFar.Leave(this);

        // Streets lie flat and hide nothing, but houses, cars and people hide a lot of them. Drawn after those, the phone never works
        // out the parts that nobody sees. The same material a moment later in the queue.
        static Material first, later;

        static Material Later(Material m)
        {
            if (m == null || m == later) return m;
            if (later == null || first != m)
            {
                first = m;
                later = new Material(m) { name = m.name + ", streets", renderQueue = m.renderQueue + 100, hideFlags = HideFlags.DontSave };
            }
            return later;
        }

        public void Show(bool on)
        {
            foreach (var r in close) if (r != null) r.forceRenderingOff = !on;
        }
    }
}
