using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The whole world in simple shapes, always there: low hills, tiny houses and flat trees out to the haze.
    /// Where a real cell is loaded, its simple land steps aside.
    /// </summary>
    public sealed class FarWorld : MonoBehaviour
    {
        /// <summary>Simple land of each cell (cz * 16 + cx).</summary>
        public GameObject[] land;
        int seen = -1;

        void LateUpdate()
        {
            if (seen == LandCell.Version) return;
            seen = LandCell.Version;
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < land.Length; i++)
            {
                if (land[i] == null) continue;
                bool show = LandCell.At(i % MapLayout.CellsPerSide, i / MapLayout.CellsPerSide) == null;
                if (land[i].activeSelf != show) land[i].SetActive(show);
            }
        }
    }
}
