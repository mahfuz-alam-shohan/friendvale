using Friendvale.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// The look of one of the four set times of day: sun, sky light from above, light bounced from
    /// the ground, sky color, fog. Sets the ambient light directly (no baking), so it looks the same
    /// in the editor, in GitHub's pictures and on phones. Every time has its own mood, and night is
    /// moonlit blue, never pitch dark.
    ///
    /// The shared clock decides the time; SetTime switches to it with a short fade. The fade only
    /// changes how things are drawn, never shared state, so frame time is fine here.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyMood : MonoBehaviour
    {
        [System.Serializable]
        public struct Mood
        {
            public Color sunColor;
            public float sunIntensity;
            public Vector3 sunAngles;
            public Color skyLight;
            public Color horizonLight;
            public Color groundLight;
            public float ambientStrength;
            public Color skyColor;
            public Color fogColor;
            public float fogStart;
            public float fogEnd;

            public static Mood Lerp(Mood a, Mood b, float t)
            {
                return new Mood
                {
                    sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                    sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                    sunAngles = new Vector3(
                        Mathf.LerpAngle(a.sunAngles.x, b.sunAngles.x, t),
                        Mathf.LerpAngle(a.sunAngles.y, b.sunAngles.y, t),
                        Mathf.LerpAngle(a.sunAngles.z, b.sunAngles.z, t)),
                    skyLight = Color.Lerp(a.skyLight, b.skyLight, t),
                    horizonLight = Color.Lerp(a.horizonLight, b.horizonLight, t),
                    groundLight = Color.Lerp(a.groundLight, b.groundLight, t),
                    ambientStrength = Mathf.Lerp(a.ambientStrength, b.ambientStrength, t),
                    skyColor = Color.Lerp(a.skyColor, b.skyColor, t),
                    fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                    fogStart = Mathf.Lerp(a.fogStart, b.fogStart, t),
                    fogEnd = Mathf.Lerp(a.fogEnd, b.fogEnd, t),
                };
            }
        }

        /// <summary>
        /// A sky photo for one time of day, and what the world builder read from it: where its sun is,
        /// its horizon colour (used for fog, so far land melts into the sky) and its sky colour.
        /// </summary>
        [System.Serializable]
        public struct Look
        {
            public Material skybox;
            public bool hasSun;
            public Vector3 sunAngles;
            public Color fogColor;
            public Color skyLight;
            public Color horizonLight;
        }

        public Light sun;
        public TimeOfDay time = TimeOfDay.Noon;
        [Tooltip("Sky photo for each time of day (Morning, Noon, Evening, Night). Empty means a plain sky colour.")]
        public Look[] looks = new Look[0];
        [Tooltip("Seconds to fade from one time's mood to the next.")]
        public float fadeSeconds = 4f;
        [Tooltip("While playing, follow the shared world clock. Test buttons turn this off.")]
        public bool followWorldClock = true;

        Mood current;
        Mood from;
        float fade = 1f;
        bool started;
        bool clockSeen;
        TimeOfDay fromTime;

        /// <summary>The set mood of each time of day.</summary>
        public static Mood MoodFor(TimeOfDay t)
        {
            switch (t)
            {
                case TimeOfDay.Morning:
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.88f, 0.74f), sunIntensity = 0.95f, sunAngles = new Vector3(22f, -70f, 0f),
                        skyLight = new Color(0.82f, 0.84f, 0.98f), horizonLight = new Color(0.88f, 0.78f, 0.72f), groundLight = new Color(0.46f, 0.46f, 0.40f),
                        ambientStrength = 1f, skyColor = new Color(0.80f, 0.85f, 0.97f), fogColor = new Color(0.94f, 0.88f, 0.86f), fogStart = 35f, fogEnd = 130f,
                    };
                case TimeOfDay.Evening:
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.68f, 0.42f), sunIntensity = 0.9f, sunAngles = new Vector3(14f, 115f, 0f),
                        skyLight = new Color(0.72f, 0.66f, 0.88f), horizonLight = new Color(0.92f, 0.66f, 0.52f), groundLight = new Color(0.44f, 0.37f, 0.33f),
                        ambientStrength = 1f, skyColor = new Color(0.98f, 0.70f, 0.56f), fogColor = new Color(0.98f, 0.76f, 0.64f), fogStart = 35f, fogEnd = 130f,
                    };
                case TimeOfDay.Night:
                    return new Mood
                    {
                        sunColor = new Color(0.66f, 0.76f, 1.00f), sunIntensity = 0.45f, sunAngles = new Vector3(42f, 150f, 0f),
                        skyLight = new Color(0.34f, 0.42f, 0.70f), horizonLight = new Color(0.27f, 0.32f, 0.52f), groundLight = new Color(0.16f, 0.18f, 0.24f),
                        ambientStrength = 1.25f, skyColor = new Color(0.13f, 0.18f, 0.34f), fogColor = new Color(0.17f, 0.22f, 0.38f), fogStart = 30f, fogEnd = 120f,
                    };
                default: // Noon
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.96f, 0.88f), sunIntensity = 1.05f, sunAngles = new Vector3(55f, -35f, 0f),
                        skyLight = new Color(0.78f, 0.86f, 1.00f), horizonLight = new Color(0.72f, 0.78f, 0.70f), groundLight = new Color(0.45f, 0.50f, 0.38f),
                        ambientStrength = 1f, skyColor = new Color(0.62f, 0.80f, 1.00f), fogColor = new Color(0.80f, 0.89f, 1.00f), fogStart = 40f, fogEnd = 140f,
                    };
            }
        }

        /// <summary>The mood of a time of day with its sky photo's sun, fog and sky colour, if it has one.</summary>
        public Mood MoodOf(TimeOfDay t)
        {
            var m = MoodFor(t);
            if (looks == null || (int)t >= looks.Length || looks[(int)t].skybox == null) return m;
            var k = looks[(int)t];
            if (k.hasSun) m.sunAngles = k.sunAngles;
            m.fogColor = k.fogColor;
            m.skyColor = k.fogColor;
            m.skyLight = k.skyLight;
            m.horizonLight = k.horizonLight;
            return m;
        }

        Material SkyboxOf(TimeOfDay t)
        {
            return looks != null && (int)t < looks.Length ? looks[(int)t].skybox : null;
        }

        void OnEnable()
        {
            fromTime = time;
            current = MoodOf(time);
            fade = 1f;
            started = true;
            Apply();
        }

        void OnValidate()
        {
            if (!started) return;
            fromTime = time;
            current = MoodOf(time);
            fade = 1f;
            Apply();
        }

        /// <summary>Switch to a set time, with the fade or at once.</summary>
        public void SetTime(TimeOfDay t, bool instant = false)
        {
            fromTime = time;
            time = t;
            if (instant || fadeSeconds <= 0f || !Application.isPlaying)
            {
                fromTime = t;
                current = MoodOf(t);
                fade = 1f;
                started = true;
                Apply();
                return;
            }
            from = current;
            fade = 0f;
        }

        void Update()
        {
            if (followWorldClock && Application.isPlaying)
            {
                var now = DayCycle.At(WorldTime.Now).Time;
                if (!clockSeen)
                {
                    clockSeen = true;
                    SetTime(now, instant: true);
                }
                else if (now != time)
                {
                    SetTime(now);
                }
            }

            if (fade >= 1f) return; // nothing to do while a time holds: no cost per frame
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / fadeSeconds);
            float s = fade * fade * (3f - 2f * fade);
            current = Mood.Lerp(from, MoodOf(time), s);
            Apply();
        }

        /// <summary>Push the current mood to the sun, ambient light, fog and camera.</summary>
        public void Apply()
        {
            if (!started)
            {
                fromTime = time;
                current = MoodOf(time);
                started = true;
            }
            var m = current;

            if (sun != null)
            {
                sun.color = m.sunColor;
                sun.intensity = m.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(m.sunAngles);
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = m.skyLight;
            RenderSettings.ambientEquatorColor = m.horizonLight;
            RenderSettings.ambientGroundColor = m.groundLight;

            // Build the ambient light probe ourselves so it never depends on baked data.
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(m.horizonLight * m.ambientStrength);
            probe.AddDirectionalLight(Vector3.up, (m.skyLight - m.horizonLight) * m.ambientStrength, 1f);
            probe.AddDirectionalLight(Vector3.down, (m.groundLight - m.horizonLight) * m.ambientStrength, 1f);
            RenderSettings.ambientProbe = probe;
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = m.fogColor;
            RenderSettings.fogStartDistance = m.fogStart;
            RenderSettings.fogEndDistance = m.fogEnd;

            // The sky photo swaps halfway through a fade, while the light and fog blend.
            var skybox = SkyboxOf(fade < 0.5f ? fromTime : time);
            RenderSettings.skybox = skybox;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = m.skyColor;
            }
        }
    }
}
