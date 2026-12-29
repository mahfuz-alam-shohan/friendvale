using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Shows where the walking thumb is: a soft ring where it went down and a knob that follows it.
    /// Before the first touch the ring waits in its corner, so one knows where to press. Drawn only, reads nothing.
    /// </summary>
    public sealed class TouchStick : MonoBehaviour
    {
        public PlayerController player;

        Texture2D ring, knob;
        float seen = 1f;

        void Awake()
        {
            useGUILayout = false;   // only draws, so the layout pass can be skipped
            if (player == null) player = GetComponent<PlayerController>();
            ring = Circle(true);
            knob = Circle(false);
        }

        void OnDestroy()
        {
            Destroy(ring);
            Destroy(knob);
        }

        static Texture2D Circle(bool hollow)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var a = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 62f;
                float edge = Mathf.Clamp01((1f - r) * 30f);
                float fill = hollow ? Mathf.Lerp(0.22f, 1f, Mathf.Clamp01((r - 0.93f) * 30f)) : 1f;
                a[y * n + x] = new Color32(255, 255, 255, (byte)(255f * edge * fill));
            }
            tex.SetPixels32(a);
            tex.Apply(false, true);
            return tex;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Screens.Up || player == null || player.Led || !player.HasCamera) return;
            float size = Screen.height * 0.24f;
            bool on = player.Walking;
            seen = Mathf.MoveTowards(seen, on ? 1f : 0.45f, Time.unscaledDeltaTime * 3f);
            var centre = on ? player.StickCentre : new Vector2(Screen.safeArea.xMin + Screen.height * 0.26f, Screen.safeArea.yMin + Screen.height * 0.26f);
            Draw(ring, centre, size, 0.38f * seen);
            Draw(knob, centre + player.StickMove * size * 0.5f, size * 0.42f, 0.5f * seen);
        }

        static void Draw(Texture2D tex, Vector2 at, float size, float alpha)
        {
            // Touches count from the bottom of the screen, drawing from the top.
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, Screen.height - at.y - size * 0.5f, size, size), tex);
            GUI.color = Color.white;
        }
    }
}
