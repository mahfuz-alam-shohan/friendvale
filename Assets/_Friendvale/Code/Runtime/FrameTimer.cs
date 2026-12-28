using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Small speed readout for test builds only (development builds and the editor).
    /// Shows the average and the slow (95th percentile) frame time over the last few seconds,
    /// so every change can be checked against docs/speed-budget.md.
    /// Players never see it: in release builds it removes itself.
    /// </summary>
    public sealed class FrameTimer : MonoBehaviour
    {
        const int SampleCount = 120;

        readonly float[] samples = new float[SampleCount];
        readonly float[] sorted = new float[SampleCount];
        int next;
        int filled;
        float refreshTimer;
        string text = "";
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
            GUI.Label(new Rect(12, 8, Screen.width, 60), text, style);

            // Test builds only: step through the four set times of day.
            float h = style.fontSize * 2.2f;
            if (GUI.Button(new Rect(12, 12 + h, h * 4f, h), mood != null ? mood.time.ToString() : "Time", buttonStyle))
            {
                if (mood == null) mood = FindFirstObjectByType<SkyMood>();
                if (mood != null) mood.SetTime((Friendvale.World.TimeOfDay)(((int)mood.time + 1) % 4));
            }
        }
    }
}
