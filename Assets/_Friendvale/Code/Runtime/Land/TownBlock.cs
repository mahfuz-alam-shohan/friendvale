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

        void OnEnable() => TownFar.Arrive(this);
        void OnDisable() => TownFar.Leave(this);

        public void Show(bool on)
        {
            foreach (var r in close) if (r != null) r.forceRenderingOff = !on;
        }
    }
}
