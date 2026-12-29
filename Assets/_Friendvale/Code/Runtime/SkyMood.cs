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
            public Color grade;        // warmth of the picture; alpha is how brightly it is exposed
            public float saturation;
            public float night;        // 1 when windows and lamps are lit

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
                    grade = Color.Lerp(a.grade, b.grade, t),
                    saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                    night = Mathf.Lerp(a.night, b.night, t),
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

        static readonly int SkyId = Shader.PropertyToID("_FvSky"), HorizonId = Shader.PropertyToID("_FvHorizon"), GroundId = Shader.PropertyToID("_FvGround"),
            FogColorId = Shader.PropertyToID("_FvFogColor"), FogId = Shader.PropertyToID("_FvFog"), GradeId = Shader.PropertyToID("_FvGrade"), NightId = Shader.PropertyToID("_FvNight");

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
                case TimeOfDay.Morning: // soft gold, long light
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.86f, 0.66f), sunIntensity = 1.75f, sunAngles = new Vector3(24f, -70f, 0f),
                        skyLight = new Color(0.70f, 0.76f, 0.88f), horizonLight = new Color(0.68f, 0.62f, 0.58f), groundLight = new Color(0.42f, 0.40f, 0.34f),
                        ambientStrength = 1f, skyColor = new Color(0.80f, 0.85f, 0.97f), fogColor = new Color(0.90f, 0.86f, 0.82f), fogStart = 70f, fogEnd = 620f,
                        grade = new Color(1.02f, 1.00f, 0.95f, 0.64f), saturation = 1.0f, night = 0f,
                    };
                case TimeOfDay.Evening: // orange sun, violet shade, first windows lit
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.66f, 0.38f), sunIntensity = 1.65f, sunAngles = new Vector3(15f, 115f, 0f),
                        skyLight = new Color(0.60f, 0.58f, 0.76f), horizonLight = new Color(0.70f, 0.54f, 0.50f), groundLight = new Color(0.38f, 0.33f, 0.31f),
                        ambientStrength = 1f, skyColor = new Color(0.98f, 0.70f, 0.56f), fogColor = new Color(0.94f, 0.74f, 0.62f), fogStart = 70f, fogEnd = 600f,
                        grade = new Color(1.02f, 0.99f, 0.96f, 0.68f), saturation = 1.0f, night = 0.35f,
                    };
                case TimeOfDay.Night: // clear moonlight: blue, but every street and face can be read
                    return new Mood
                    {
                        sunColor = new Color(0.62f, 0.74f, 1.00f), sunIntensity = 0.75f, sunAngles = new Vector3(42f, 150f, 0f),
                        skyLight = new Color(0.42f, 0.50f, 0.72f), horizonLight = new Color(0.36f, 0.42f, 0.60f), groundLight = new Color(0.24f, 0.27f, 0.36f),
                        ambientStrength = 1f, skyColor = new Color(0.13f, 0.18f, 0.34f), fogColor = new Color(0.22f, 0.28f, 0.44f), fogStart = 60f, fogEnd = 560f,
                        grade = new Color(0.97f, 1.00f, 1.04f, 1.05f), saturation = 0.92f, night = 1f,
                    };
                default: // Noon: clear and bright
                    return new Mood
                    {
                        sunColor = new Color(1.00f, 0.95f, 0.86f), sunIntensity = 1.9f, sunAngles = new Vector3(52f, -35f, 0f),
                        skyLight = new Color(0.70f, 0.78f, 0.90f), horizonLight = new Color(0.64f, 0.67f, 0.66f), groundLight = new Color(0.44f, 0.45f, 0.38f),
                        ambientStrength = 1f, skyColor = new Color(0.62f, 0.80f, 1.00f), fogColor = new Color(0.78f, 0.87f, 0.96f), fogStart = 80f, fogEnd = 680f,
                        grade = new Color(1.01f, 1.00f, 0.97f, 0.62f), saturation = 1.0f, night = 0f,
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

            // The same numbers for Friendvale's own shaders (Art/Shaders/FriendvaleLook.hlsl), as linear light.
            Vector4 Linear(Color c) { var l = c.linear * m.ambientStrength; return new Vector4(l.r, l.g, l.b, 1f); }
            Shader.SetGlobalVector(SkyId, Linear(m.skyLight));
            Shader.SetGlobalVector(HorizonId, Linear(m.horizonLight));
            Shader.SetGlobalVector(GroundId, Linear(m.groundLight));
            Shader.SetGlobalVector(FogColorId, (Vector4)m.fogColor.linear);
            Shader.SetGlobalVector(FogId, new Vector4(m.fogStart, 1f / Mathf.Max(1f, m.fogEnd - m.fogStart), 1f, 0f));
            Shader.SetGlobalVector(GradeId, new Vector4(m.grade.r, m.grade.g, m.grade.b, m.grade.a));
            Shader.SetGlobalVector(NightId, new Vector4(m.night, m.saturation, 0f, 0f));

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
