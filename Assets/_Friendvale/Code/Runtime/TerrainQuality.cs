using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Land settings that follow the graphics quality level: how far grass and flowers reach and how
    /// thick they are, how far the full ground textures go before a cheap baked version takes over,
    /// and how finely far hills are drawn. Grass is the costliest part on phones, so it scales most.
    /// </summary>
    [RequireComponent(typeof(Terrain))]
    public sealed class TerrainQuality : MonoBehaviour
    {
        //                                      Low    Medium  High
        static readonly float[] GrassDistance = { 14f, 24f, 34f };
        static readonly float[] GrassDensity = { 0.35f, 0.6f, 0.85f };
        static readonly float[] FullGroundDistance = { 35f, 55f, 75f };
        static readonly float[] HillError = { 10f, 7f, 5f };

        int appliedLevel = -1;

        void OnEnable() => ApplyNow();

        void Update()
        {
            if (QualitySettings.GetQualityLevel() != appliedLevel) ApplyNow();
        }

        void ApplyNow()
        {
            appliedLevel = QualitySettings.GetQualityLevel();
            int i = Mathf.Clamp(appliedLevel, 0, 2);
            var t = GetComponent<Terrain>();
            t.detailObjectDistance = GrassDistance[i];
            t.detailObjectDensity = GrassDensity[i];
            t.basemapDistance = FullGroundDistance[i];
            t.heightmapPixelError = HillError[i];
        }
    }
}
