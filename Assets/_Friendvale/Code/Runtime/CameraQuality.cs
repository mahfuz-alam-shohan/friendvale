using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Friendvale
{
    /// <summary>
    /// Camera settings that follow the graphics quality level.
    /// Low skips the colour pass (filmic tone) to save a full-screen pass on the weakest phones.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraQuality : MonoBehaviour
    {
        int appliedLevel = -1;

        void OnEnable() => ApplyNow();

        void Update()
        {
            if (QualitySettings.GetQualityLevel() != appliedLevel) ApplyNow();
        }

        void ApplyNow()
        {
            appliedLevel = QualitySettings.GetQualityLevel();
            var data = GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = appliedLevel > 0;
            data.antialiasing = AntialiasingMode.None; // edges come from MSAA, which is cheap on tile GPUs
        }
    }
}
