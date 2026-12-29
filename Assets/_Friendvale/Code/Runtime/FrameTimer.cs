using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Speed readout for test builds only (development builds and the editor).
    /// Line 1: average and slow (95th percentile) frame time and frames a second.
    /// Line 2: how long the phone's CPU and GPU really worked per frame. The frame rate is capped
    /// at 30, so line 1 stays at 33.3 ms; line 2 shows how much room is left under the cap.
    /// Buttons step through the four set times of day, the quality levels and the places, and start the speed test.
    /// Players never see it: in release builds it removes itself.
    /// </summary>
    public sealed class FrameTimer : MonoBehaviour
    {
        const int SampleCount = 120;

        readonly float[] samples = new float[SampleCount];
        readonly float[] sorted = new float[SampleCount];
        readonly FrameTiming[] timings = new FrameTiming[1];
        int next;
        int filled;
        float refreshTimer;
        double cpuSum, gpuSum;
        int timingCount;
        string text = "";
        string workText = "";
        GUIStyle style;
        GUIStyle buttonStyle;
        SkyMood mood;

        void Awake()
        {
            if (!Debug.isDebugBuild)
            {
                Destroy(this);
            }
        }

        void Update()
        {
            samples[next] = Time.unscaledDeltaTime * 1000f;
            next = (next + 1) % SampleCount;
            if (filled < SampleCount) filled++;

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                cpuSum += timings[0].cpuMainThreadFrameTime;
                gpuSum += timings[0].gpuFrameTime;
                timingCount++;
            }

            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer < 0.5f) return;
            refreshTimer = 0f;

            float sum = 0f;
            for (int i = 0; i < filled; i++)
            {
                sum += samples[i];
                sorted[i] = samples[i];
            }
            System.Array.Sort(sorted, 0, filled);
            float avg = sum / filled;
            float slow = sorted[Mathf.Clamp(Mathf.CeilToInt(filled * 0.95f) - 1, 0, filled - 1)];
            text = $"{avg:0.0} ms avg   {slow:0.0} ms slow   {1000f / avg:0} fps";

            if (timingCount > 0)
            {
                double gpu = gpuSum / timingCount;
                workText = $"CPU {cpuSum / timingCount:0.0} ms   GPU {(gpu > 0 ? gpu.ToString("0.0") + " ms" : "n/a")}   {QualitySettings.names[QualitySettings.GetQualityLevel()]}   app {Application.version}";
            }
            cpuSum = gpuSum = 0;
            timingCount = 0;
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(14, Screen.height / 40),
                    fontStyle = FontStyle.Bold
                };
                style.normal.textColor = Color.white;
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = style.fontSize };
                mood = FindFirstObjectByType<SkyMood>();
            }
            // Clear of the camera hole and the round corners.
            var safe = Screen.safeArea;
            float left = Mathf.Max(safe.xMin + 8f, Screen.height * 0.05f, Screens.TestLeft), top = Mathf.Max(Screen.height - safe.yMax + 8f, Screen.height * 0.035f);
            if (test == null) test = gameObject.AddComponent<SpeedTest>();
            if (test.Showing) { test.Draw(Mathf.Max(safe.xMin + 8f, Screen.height * 0.05f), top, style, buttonStyle); return; }
            if (!Screens.Walks) return;     // only while playing, never over a menu
            float line = style.fontSize * 1.5f;
            GUI.Label(new Rect(left, top, Screen.width, line), text, style);
            GUI.Label(new Rect(left, top + line, Screen.width, line), workText, style);

            float h = Mathf.Min(style.fontSize * 2.2f, (Screen.width - left - Screens.TestRight) / 16.9f);
            float y = top + 8f + line * 2f;

            // Step through the four set times of day.
            if (GUI.Button(new Rect(left, y, h * 4f, h), mood != null ? mood.time.ToString() : "Time", buttonStyle))
            {
                if (mood == null) mood = FindFirstObjectByType<SkyMood>();
                if (mood != null) { mood.followWorldClock = false; mood.SetTime((Friendvale.World.TimeOfDay)(((int)mood.time + 1) % 4)); }
            }

            // Jump to the places worth measuring: the square, the flyover, a wood, a village.
            if (GUI.Button(new Rect(left + h * 8.6f, y, h * 4f, h), "Place", buttonStyle))
            {
                var start = FindFirstObjectByType<WorldStart>();
                if (start != null && start.Ready) NextPlace(start);
            }

            // Walks round by itself and ends on one screen of numbers.
            if (GUI.Button(new Rect(left + h * 12.9f, y, h * 4f, h), "Speed test", buttonStyle)) test.Begin();

            // Step through the quality levels (Low, Medium, High).
            if (GUI.Button(new Rect(left + h * 4.3f, y, h * 4f, h), "Quality", buttonStyle))
            {
                int levels = QualitySettings.names.Length;
                QualitySettings.SetQualityLevel((QualitySettings.GetQualityLevel() + 1) % levels, true);
            }
        }

        int place;
        SpeedTest test;

        void NextPlace(WorldStart start)
        {
            var map = Friendvale.World.Map.MapLayout.Current;
            place = (place + 1) % 4;
            if (place == 0) { start.Go(start.spawnX, start.spawnZ, 0f); return; }
            if (place == 1)
                foreach (var r in map.roads)
                    if (r.built && r.kind == "flyover") { var top = r.points[r.points.Length / 2]; start.Go(top.x, top.z, top.h + 0.3f); return; }
            if (place == 2)
                foreach (var a in map.lands)
                    if (a.kind == "oakwood") { start.Go(a.x, a.z, 0f); return; }
            foreach (var v in map.villages)
                if (v.built) { start.Go(v.x - 16f, v.z - 13f, 0f); return; }
        }
    }
}
