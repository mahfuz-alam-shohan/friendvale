using System;
using System.IO;
using System.Threading.Tasks;
using Friendvale.World;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Pictures of the world with sun shadows. The build server can't draw sun shadows, so they are worked out here: the scene is
    /// drawn with the sun and without it, and the depth seen from the camera and from the sun tells which of the two a spot shows.
    /// Colours are judged on these: without its shadows the town looks flatter and whiter than on a phone.
    /// </summary>
    public static class SunPictures
    {
        static Camera cam, sunCam;
        static TreeField trees;
        static GrassField grass;
        static TownFar town;
        static Material read;

        public static void Begin(Camera main, TreeField t, GrassField g, TownFar far)
        {
            cam = main; trees = t; grass = g; town = far;
            read = new Material(Shader.Find("Hidden/Friendvale/ReadDepth"));
            sunCam = new GameObject("Sun's eye").AddComponent<Camera>();
            sunCam.enabled = false;
            sunCam.orthographic = true;
            sunCam.clearFlags = CameraClearFlags.SolidColor;
        }

        public static void End()
        {
            if (sunCam != null) UnityEngine.Object.DestroyImmediate(sunCam.gameObject);
        }

        /// <summary>What the camera sees now, saved as "sun-name.png".</summary>
        public static void Take(string name)
        {
            float aspect = cam.aspect;
            try
            {
                var tex = Draw(1280, 720, cam.transform.position);
                File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, "sun-" + name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            catch (Exception e) { Debug.LogError($"[Friendvale] Sun picture {name} failed: {e}"); }
            finally { cam.aspect = aspect; }
        }

        /// <summary>One picture, drawn at twice its size and made smaller at the end. The caller destroys it. Changes the camera's aspect. In a running game (living) trees, grass and houses draw themselves.</summary>
        public static Texture2D Draw(int w, int h, Vector3 focus, bool living = false)
        {
            // A film is drawn at one and a half times its size: sixty times as many pictures have to be ready within the hour.
            int W = living ? w * 3 / 2 : w * 2, H = living ? h * 3 / 2 : h * 2;
            var sun = RenderSettings.sun;
            if (!living) { town.LookAll(cam.transform.position); grass.Still(cam.transform.position, 1); }
            cam.aspect = w / (float)h;
            var still = living ? null : trees.Still(cam, 1);
            Color32[] lit, shaded;
            float[] depth;
            float power = sun.intensity;
            try
            {
                if (!living) Colour(W / 4, H / 4);        // the first drawing of anything new is not to be trusted
                lit = Colour(W, H);
                sun.intensity = 0f;
                shaded = Colour(W, H);
                sun.intensity = power;
                depth = Depth(cam, W, H);
            }
            finally { sun.intensity = power; if (still != null) UnityEngine.Object.DestroyImmediate(still); }

            // What the sun sees: everything within 60 m of the middle of the picture, also what stands behind the camera.
            float reach = living ? 26f : 48f;
            int N = living ? 2048 : 4096;
            var ahead = cam.transform.forward;
            ahead.y = 0f;
            var centre = focus + ahead.normalized * (living ? 12f : 22f);
            sunCam.orthographicSize = reach;
            sunCam.aspect = 1f;
            sunCam.nearClipPlane = 1f;
            sunCam.farClipPlane = 260f;
            sunCam.cullingMask = cam.cullingMask;
            sunCam.transform.SetPositionAndRotation(centre - sun.transform.forward * 130f, sun.transform.rotation);
            var all = living ? null : trees.Still(sunCam, 1);
            float[] seen;
            try { seen = Depth(sunCam, N, N); }
            finally { if (all != null) UnityEngine.Object.DestroyImmediate(all); }

            Matrix4x4 back = (GL.GetGPUProjectionMatrix(cam.projectionMatrix, false) * cam.worldToCameraMatrix).inverse;
            back = (cam.projectionMatrix * cam.worldToCameraMatrix).inverse;
            Matrix4x4 to = sunCam.projectionMatrix * sunCam.worldToCameraMatrix;
            bool turned = SystemInfo.usesReversedZBuffer;
            var eye = cam.transform.position;
            // The lower the sun, the further apart two neighbouring points of level ground stand in its view.
            float low = Mathf.Max(0.3f, -sun.transform.forward.y), bias = (0.08f + 0.10f * Mathf.Sqrt(1f - low * low) / low) / (sunCam.farClipPlane - sunCam.nearClipPlane);
            long dark = 0;
            Parallel.For(0, H, y =>
            {
                long mine = 0;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float d = turned ? 1f - depth[i] : depth[i];
                    if (d > 0.99999f) continue;
                    var p = back.MultiplyPoint(new Vector3((x + 0.5f) / W * 2f - 1f, (y + 0.5f) / H * 2f - 1f, d * 2f - 1f));
                    float far = Vector3.Distance(p, eye), fade = Mathf.Clamp01((50f - far) / 8f);     // as far as High draws them; the menu may do that on every phone
                    if (fade <= 0f) continue;
                    var s = to.MultiplyPoint(p);
                    float u = (s.x * 0.5f + 0.5f) * N - 0.5f, v = (s.y * 0.5f + 0.5f) * N - 0.5f, z = s.z * 0.5f + 0.5f - bias;
                    int a = (int)u, b = (int)v;
                    if (a < 3 || b < 3 || a > N - 5 || b > N - 5) continue;
                    // Weighed by where between the points it lies, as the phone's own smoothed reads do: no steps along an edge.
                    float hidden = 0f, fu = u - a, fv = v - b;
                    for (int q = -2; q <= 3; q++)
                        for (int r = -2; r <= 3; r++)
                        {
                            float n = seen[(b + q) * N + a + r];
                            if ((turned ? 1f - n : n) < z) hidden += (q == -2 ? 1f - fv : q == 3 ? fv : 1f) * (r == -2 ? 1f - fu : r == 3 ? fu : 1f);
                        }
                    if (hidden <= 0f) continue;
                    float t = hidden / 25f * fade;
                    lit[i] = Color32.Lerp(lit[i], shaded[i], t);
                    mine++;
                }
                System.Threading.Interlocked.Add(ref dark, mine);
            });

            var small = new Color32[w * h];
            if (living)
                Parallel.For(0, h, y =>
                {
                    // Three points become two: the nearer one of each pair counts whole, the shared middle one half.
                    int y0 = y / 2 * 3 + (y & 1) * 2, y1 = y / 2 * 3 + 1;
                    for (int x = 0; x < w; x++)
                    {
                        int x0 = x / 2 * 3 + (x & 1) * 2, x1 = x / 2 * 3 + 1;
                        Color32 a = lit[y0 * W + x0], b = lit[y0 * W + x1], c = lit[y1 * W + x0], e = lit[y1 * W + x1];
                        small[y * w + x] = new Color32((byte)((a.r * 4 + (b.r + c.r) * 2 + e.r + 4) / 9), (byte)((a.g * 4 + (b.g + c.g) * 2 + e.g + 4) / 9), (byte)((a.b * 4 + (b.b + c.b) * 2 + e.b + 4) / 9), 255);
                    }
                });
            else for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 a = lit[(y * 2) * W + x * 2], b = lit[(y * 2) * W + x * 2 + 1], c = lit[(y * 2 + 1) * W + x * 2], e = lit[(y * 2 + 1) * W + x * 2 + 1];
                    small[y * w + x] = new Color32((byte)((a.r + b.r + c.r + e.r + 2) / 4), (byte)((a.g + b.g + c.g + e.g + 2) / 4), (byte)((a.b + b.b + c.b + e.b + 2) / 4), 255);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels32(small);
            tex.Apply(false);
            if (!living) Debug.Log($"[Friendvale] Sun picture: {dark * 100f / (W * H):0} % in shadow");
            return tex;
        }

        static Color32[] Colour(int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return tex.GetPixels32();
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        static float[] Depth(Camera c, int w, int h)
        {
            var rt = new RenderTexture(w, h, 32, RenderTextureFormat.Depth) { filterMode = FilterMode.Point };
            var flat = new RenderTexture(w, h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point };
            var tex = new Texture2D(w, h, TextureFormat.RFloat, false, true);
            try
            {
                c.targetTexture = rt;
                c.Render();
                c.targetTexture = null;
                Graphics.Blit(rt, flat, read);
                RenderTexture.active = flat;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return tex.GetRawTextureData<float>().ToArray();
            }
            finally
            {
                c.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                flat.Release();
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
