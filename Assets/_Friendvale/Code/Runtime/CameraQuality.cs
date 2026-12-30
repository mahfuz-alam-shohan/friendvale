using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Friendvale
{
    /// <summary>
    /// Camera settings that follow the graphics quality level.
    /// Colour grading happens inside Friendvale's own shaders (Art/Shaders/FriendvaleLook.hlsl), so no quality
    /// level pays for a full-screen colour pass.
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
            data.renderPostProcessing = false;
            // Near things first, so what they hide is never worked out. Unity leaves this out on some phones, trusting the chip to find
            // hidden dots by itself, which this one does only in part.
            GetComponent<Camera>().opaqueSortMode = UnityEngine.Rendering.OpaqueSortMode.FrontToBack;
            data.antialiasing = AntialiasingMode.None; // edges come from MSAA, which is cheap on tile GPUs
        }
    }
}
