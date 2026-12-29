using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The whole world in simple shapes, always there: low hills, tiny houses and flat trees out to the haze,
    /// in a few large pieces. Where a real cell is loaded, its simple land folds away (FarLand shader); this
    /// tells the shader which cells those are.
    /// </summary>
    [ExecuteAlways]
    public sealed class FarWorld : MonoBehaviour
    {
        static readonly int LoadedId = Shader.PropertyToID("_FvLoaded");
        readonly float[] rows = new float[MapLayout.CellsPerSide];
        int seen = -1;

        void OnEnable() => seen = -1;

        void LateUpdate()
        {
            if (seen != LandCell.Version) Refresh();
        }

        public void Refresh()
        {
            seen = LandCell.Version;
            for (int z = 0; z < rows.Length; z++)
            {
                int bits = 0;
                for (int x = 0; x < MapLayout.CellsPerSide; x++) if (LandCell.At(x, z) != null) bits |= 1 << x;
                rows[z] = bits;
            }
            Shader.SetGlobalFloatArray(LoadedId, rows);
        }
    }
}
