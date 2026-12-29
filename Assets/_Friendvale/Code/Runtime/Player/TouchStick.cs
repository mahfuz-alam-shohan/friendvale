using UnityEngine;
using UnityEngine.UI;

namespace Friendvale
{
    /// <summary>
    /// Shows where the walking thumb is: a soft ring where it went down and a knob that follows it.
    /// Before the first touch the ring waits in its corner, so one knows where to press. Drawn only, reads nothing.
    /// </summary>
    public sealed class TouchStick : MonoBehaviour
    {
        public PlayerController player;

        RectTransform ring, knob;
        Image ringImage, knobImage;
        float seen = 1f;

        void Start()
        {
            if (player == null) player = GetComponent<PlayerController>();
            var root = new GameObject("Touch stick", typeof(Canvas));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            ringImage = Circle(root.transform, true, out ring);
            knobImage = Circle(root.transform, false, out knob);
        }

        static Image Circle(Transform parent, bool hollow, out RectTransform rect)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Clamp };
            var a = new byte[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 62f;
                float edge = Mathf.Clamp01((1f - r) * 30f);
                float fill = hollow ? Mathf.Lerp(0.22f, 1f, Mathf.Clamp01((r - 0.93f) * 30f)) : 1f;
                a[y * n + x] = (byte)(255f * edge * fill);
            }
            tex.SetPixelData(a, 0);
            tex.Apply(false, true);
            var go = new GameObject(hollow ? "Ring" : "Knob", typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            image.raycastTarget = false;
            rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            return image;
        }

        void LateUpdate()
        {
            if (player == null || ring == null) return;
            float size = Screen.height * 0.24f;
            bool on = player.Walking;
            var home = new Vector2(Screen.height * 0.26f, Screen.height * 0.26f);
            ring.sizeDelta = new Vector2(size, size);
            knob.sizeDelta = new Vector2(size, size) * 0.42f;
            ring.anchoredPosition = on ? player.StickCentre : home;
            knob.anchoredPosition = ring.anchoredPosition + player.StickMove * size * 0.5f;
            seen = Mathf.MoveTowards(seen, on ? 1f : 0.45f, Time.unscaledDeltaTime * 3f);
            ringImage.color = new Color(1f, 1f, 1f, 0.38f * seen);
            knobImage.color = new Color(1f, 1f, 1f, 0.5f * seen);
        }
    }
}
