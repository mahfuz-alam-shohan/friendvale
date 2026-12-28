using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// One look for one time of day: sun, sky light from above, light bounced from the ground, fog.
    /// Sets the ambient light directly (no baking), so it looks the same in the editor, in
    /// GitHub's picture and on phones. Later the four time-of-day moods will each be one of these.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyMood : MonoBehaviour
    {
        public Light sun;
        public Color sunColor = new Color(1.0f, 0.96f, 0.88f);
        public float sunIntensity = 1.25f;
        public Vector3 sunAngles = new Vector3(48f, -35f, 0f);

        public Color skyLight = new Color(0.78f, 0.86f, 1.0f);
        public Color horizonLight = new Color(0.72f, 0.78f, 0.70f);
        public Color groundLight = new Color(0.45f, 0.50f, 0.38f);
        [Range(0f, 2f)] public float ambientStrength = 1f;

        public Color skyColor = new Color(0.62f, 0.80f, 1.0f);
        public Color fogColor = new Color(0.80f, 0.89f, 1.0f);
        public float fogStart = 40f;
        public float fogEnd = 140f;

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (sun != null)
            {
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.transform.rotation = Quaternion.Euler(sunAngles);
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyLight;
            RenderSettings.ambientEquatorColor = horizonLight;
            RenderSettings.ambientGroundColor = groundLight;

            // Build the ambient light probe ourselves so it never depends on baked data.
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(horizonLight * ambientStrength);
            probe.AddDirectionalLight(Vector3.up, (skyLight - horizonLight) * ambientStrength, 1f);
            probe.AddDirectionalLight(Vector3.down, (groundLight - horizonLight) * ambientStrength, 1f);
            RenderSettings.ambientProbe = probe;
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = skyColor;
            }
        }
    }
}
