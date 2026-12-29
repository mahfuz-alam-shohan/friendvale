using UnityEngine;

namespace Friendvale.People
{
    /// <summary>A plain round jump button at the lower right, in the style of the walking stick, until the real screens are made.</summary>
    public sealed class JumpButton : MonoBehaviour
    {
        public PlayerController player;

        Texture2D disc;
        float seen = 0.45f;

        void Awake()
        {
            useGUILayout = false;
            const int n = 96;
            disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var a = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x - 47.5f) / 46f, v = (y - 47.5f) / 46f, r = Mathf.Sqrt(u * u + v * v), edge = Mathf.Clamp01((1f - r) * 24f);
                // An arrow upwards on a soft disc.
                float roof = Mathf.Clamp01((0.075f - Mathf.Abs(v - 0.22f + Mathf.Abs(u))) * 24f) * Mathf.Clamp01((0.38f - Mathf.Abs(u)) * 24f);
                float stem = Mathf.Clamp01((0.055f - Mathf.Abs(u)) * 24f) * Mathf.Clamp01((0.38f - Mathf.Abs(v + 0.16f)) * 24f);
                a[y * n + x] = new Color32(255, 255, 255, (byte)(255f * edge * Mathf.Lerp(0.34f, 1f, Mathf.Max(roof, stem))));
            }
            disc.SetPixels32(a);
            disc.Apply(false, true);
        }

        void OnDestroy() => Destroy(disc);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || player == null || player.Led || !player.HasCamera) return;
            seen = Mathf.MoveTowards(seen, player.JumpHeld ? 0.9f : 0.5f, Time.unscaledDeltaTime * 5f);
            var r = PlayerController.JumpCircle;
            GUI.color = new Color(1f, 1f, 1f, seen);
            GUI.DrawTexture(new Rect(r.x - r.z, Screen.height - r.y - r.z, r.z * 2f, r.z * 2f), disc);
            GUI.color = Color.white;
        }
    }
}
