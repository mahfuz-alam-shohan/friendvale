using UnityEngine;

namespace Friendvale.People
{
    /// <summary>Plain round buttons at the lower right to jump and to crouch, in the style of the walking stick, until the real screens are made.</summary>
    public sealed class JumpButton : MonoBehaviour
    {
        public PlayerController player;

        Texture2D jump, crouch;
        float seen = 0.45f, low = 0.45f;

        void Awake()
        {
            useGUILayout = false;
            jump = Disc(true);
            crouch = Disc(false);
        }

        /// <summary>An arrow, upwards or downwards, on a soft disc.</summary>
        static Texture2D Disc(bool up)
        {
            const int n = 96;
            var disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var a = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x - 47.5f) / 46f, v = (y - 47.5f) / 46f * (up ? 1f : -1f), r = Mathf.Sqrt(u * u + v * v), edge = Mathf.Clamp01((1f - r) * 24f);
                float roof = Mathf.Clamp01((0.075f - Mathf.Abs(v - 0.22f + Mathf.Abs(u))) * 24f) * Mathf.Clamp01((0.38f - Mathf.Abs(u)) * 24f);
                float stem = Mathf.Clamp01((0.055f - Mathf.Abs(u)) * 24f) * Mathf.Clamp01((0.38f - Mathf.Abs(v + 0.16f)) * 24f);
                a[y * n + x] = new Color32(255, 255, 255, (byte)(255f * edge * Mathf.Lerp(0.34f, 1f, Mathf.Max(roof, stem))));
            }
            disc.SetPixels32(a);
            disc.Apply(false, true);
            return disc;
        }

        void OnDestroy() { Destroy(jump); Destroy(crouch); }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Screens.Up || player == null || player.Led || !player.HasCamera) return;
            seen = Mathf.MoveTowards(seen, player.JumpHeld ? 0.9f : 0.5f, Time.unscaledDeltaTime * 5f);
            low = Mathf.MoveTowards(low, player.Crouching ? 0.9f : 0.5f, Time.unscaledDeltaTime * 5f);
            Draw(PlayerController.JumpCircle, jump, seen);
            Draw(PlayerController.CrouchCircle, crouch, low);
            GUI.color = Color.white;
        }

        static void Draw(Vector3 r, Texture2D disc, float seen)
        {
            GUI.color = new Color(1f, 1f, 1f, seen);
            GUI.DrawTexture(new Rect(r.x - r.z, Screen.height - r.y - r.z, r.z * 2f, r.z * 2f), disc);
        }
    }
}
