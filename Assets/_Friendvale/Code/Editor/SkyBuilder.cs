using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Friendvale.World;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Turns the four sky photos (Art/Sky/&lt;time&gt;/sky.hdr, fetched by tools/fetch_art.py) into
    /// sky materials, and reads each photo so the rest of the scene matches it: the sun comes from
    /// where the sun is in the photo, the fog is the colour of the photo's horizon, and the light
    /// from above takes the photo's sky colour. Brightness stays as tuned in SkyMood.
    /// </summary>
    public static class SkyBuilder
    {
        const string SkyDir = ProjectSetup.Root + "/Art/Sky";

        // How bright the horizon should look (linear), per time of day.
        static float HorizonTarget(TimeOfDay t)
        {
            switch (t)
            {
                case TimeOfDay.Morning: return 0.55f;
                case TimeOfDay.Evening: return 0.5f;
                case TimeOfDay.Night: return 0.05f;
                default: return 0.62f;
            }
        }

        public static SkyMood.Look[] MakeLooks(string materialDir)
        {
            var looks = new SkyMood.Look[4];
            var shader = Shader.Find("Skybox/Panoramic");
            if (shader == null)
            {
                Debug.LogWarning("[Friendvale] Skybox/Panoramic shader not found; plain sky colour used.");
                return looks;
            }

            foreach (TimeOfDay t in Enum.GetValues(typeof(TimeOfDay)))
            {
                string path = $"{SkyDir}/{t}/sky.hdr";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null || !File.Exists(path))
                {
                    Debug.LogWarning($"[Friendvale] Sky photo missing for {t}; plain sky colour used.");
                    continue;
                }

                SkyInfo info;
                try { info = Analyse(path); }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Friendvale] Could not read sky photo {path}: {e.Message}");
                    continue;
                }

                var mood = SkyMood.MoodFor(t);
                float exposure = Mathf.Clamp(HorizonTarget(t) / Mathf.Max(Lum(info.horizon), 1e-5f), 0.01f, 60f);

                var mat = new Material(shader) { name = "Sky" + t };
                mat.SetTexture("_MainTex", tex);
                mat.SetFloat("_Mapping", 1f);
                mat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
                mat.SetFloat("_ImageType", 0f);
                mat.SetFloat("_MirrorOnBack", 0f);
                mat.SetFloat("_Layout", 0f);
                mat.SetFloat("_Rotation", 0f);
                mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f)); // 0.5 is "unchanged" in this shader
                // _Exposure is marked as a gamma value, so Unity raises it to the power 2.2 in a linear project.
                float shown = PlayerSettings.colorSpace == ColorSpace.Linear ? Mathf.Pow(exposure, 1f / 2.2f) : exposure;
                mat.SetFloat("_Exposure", Mathf.Min(shown, 8f));
                AssetDatabase.CreateAsset(mat, $"{materialDir}/Sky{t}.mat");

                var look = new SkyMood.Look { skybox = mat };
                // Colours in SkyMood are written as seen (gamma), so convert from the photo's linear light.
                look.fogColor = Clamp01(info.horizon * exposure).gamma;
                look.skyLight = SameBrightness(Clamp01(info.upper * exposure).gamma, mood.skyLight);
                look.horizonLight = SameBrightness(look.fogColor, mood.horizonLight);
                if (t == TimeOfDay.Night && look.fogColor.grayscale < 0.14f)
                {
                    // Night is moonlit, never pitch black: lift the horizon (and the sky photo with it).
                    float lift = 0.14f / Mathf.Max(look.fogColor.grayscale, 0.01f);
                    look.fogColor = Clamp01(look.fogColor * lift);
                    mat.SetFloat("_Exposure", Mathf.Min(shown * Mathf.Pow(lift, 1f), 8f));
                }

                float minPeak = t == TimeOfDay.Night ? 40f : 8f;
                float minHeight = t == TimeOfDay.Night ? 15f : 3f;
                if (info.peakRatio >= minPeak && info.sunHeight >= minHeight)
                {
                    // Keep the sun high enough to light the town well; the direction stays the photo's.
                    float height = Mathf.Max(info.sunHeight, t == TimeOfDay.Night ? 25f : 14f);
                    var flat = new Vector3(info.sunDir.x, 0f, info.sunDir.z).normalized;
                    var dir = Quaternion.AngleAxis(height, Vector3.Cross(flat, Vector3.up)) * flat;
                    look.hasSun = true;
                    look.sunAngles = Quaternion.LookRotation(-dir).eulerAngles;
                }

                looks[(int)t] = look;
                Debug.Log($"[Friendvale] Sky {t}: horizon {info.horizon.r:0.00},{info.horizon.g:0.00},{info.horizon.b:0.00} exposure {exposure:0.00} " +
                          $"sun {(look.hasSun ? $"at {info.sunHeight:0}° high" : "not clear, kept the set angle")} (peak x{info.peakRatio:0}).");
            }
            return looks;
        }

        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static Color Clamp01(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

        static Color SameBrightness(Color hue, Color like)
        {
            float a = hue.grayscale, b = like.grayscale;
            if (a < 1e-4f) return like;
            var c = hue * (b / a);
            return Color.Lerp(like, new Color(c.r, c.g, c.b, 1f), 0.7f);
        }

        // ---------------------------------------------------------------- reading the photo

        struct SkyInfo
        {
            public Color upper;      // average sky colour from straight up to 30° above the horizon (linear)
            public Color horizon;    // average colour just above the horizon (linear)
            public Vector3 sunDir;   // towards the brightest spot above the horizon
            public float sunHeight;  // degrees above the horizon
            public float peakRatio;  // how much brighter that spot is than the sky's middle value
        }

        const int GridW = 256, GridH = 128;

        /// Reads a Radiance .hdr file into a small grid of average colours and measures it.
        static SkyInfo Analyse(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int pos = 0, width = 0, height = 0;
            while (true)
            {
                string line = ReadLine(data, ref pos);
                if (line == null) throw new Exception("no size line");
                if (line.StartsWith("-Y "))
                {
                    var parts = line.Split(' ');
                    height = int.Parse(parts[1]);
                    width = int.Parse(parts[3]);
                    break;
                }
            }

            var sum = new double[GridW * GridH * 3];
            var count = new int[GridW * GridH];
            var scan = new byte[width * 4];
            for (int y = 0; y < height; y++)
            {
                ReadScanline(data, ref pos, scan, width);
                int gy = y * GridH / height;
                for (int x = 0; x < width; x++)
                {
                    int e = scan[x * 4 + 3];
                    if (e == 0) continue;
                    double f = Math.Pow(2.0, e - 136);
                    int g = gy * GridW + x * GridW / width;
                    sum[g * 3] += (scan[x * 4] + 0.5) * f;
                    sum[g * 3 + 1] += (scan[x * 4 + 1] + 0.5) * f;
                    sum[g * 3 + 2] += (scan[x * 4 + 2] + 0.5) * f;
                    count[g]++;
                }
            }

            var info = new SkyInfo();
            double ur = 0, ug = 0, ub = 0, hr = 0, hg = 0, hb = 0;
            int un = 0, hn = 0;
            float best = -1f;
            int bestCell = 0;
            var skyLums = new System.Collections.Generic.List<float>();
            for (int gy = 0; gy < GridH; gy++)
            {
                float lat = (gy + 0.5f) / GridH * 180f; // 0 = straight up, 90 = horizon
                for (int gx = 0; gx < GridW; gx++)
                {
                    int g = gy * GridW + gx;
                    int n = Math.Max(count[g], 1);
                    float r = (float)(sum[g * 3] / n), gr = (float)(sum[g * 3 + 1] / n), b = (float)(sum[g * 3 + 2] / n);
                    float lum = 0.2126f * r + 0.7152f * gr + 0.0722f * b;
                    if (lat < 60f) { ur += r; ug += gr; ub += b; un++; }
                    if (lat >= 80f && lat < 89f) { hr += r; hg += gr; hb += b; hn++; }
                    if (lat < 88f)
                    {
                        skyLums.Add(lum);
                        if (lum > best) { best = lum; bestCell = g; }
                    }
                }
            }
            info.upper = new Color((float)(ur / un), (float)(ug / un), (float)(ub / un));
            info.horizon = new Color((float)(hr / hn), (float)(hg / hn), (float)(hb / hn));
            skyLums.Sort();
            float median = skyLums[skyLums.Count / 2];
            info.peakRatio = best / Mathf.Max(median, 1e-6f);

            int bx = bestCell % GridW, by = bestCell / GridW;
            float latR = (by + 0.5f) / GridH * Mathf.PI;
            float lonR = (0.5f - (bx + 0.5f) / GridW) * 2f * Mathf.PI; // as Unity's panoramic sky maps it
            info.sunDir = new Vector3(Mathf.Sin(latR) * Mathf.Cos(lonR), Mathf.Cos(latR), Mathf.Sin(latR) * Mathf.Sin(lonR));
            info.sunHeight = 90f - latR * Mathf.Rad2Deg;
            return info;
        }

        static string ReadLine(byte[] data, ref int pos)
        {
            if (pos >= data.Length) return null;
            int start = pos;
            while (pos < data.Length && data[pos] != (byte)'\n') pos++;
            string line = System.Text.Encoding.ASCII.GetString(data, start, pos - start).Trim();
            pos++;
            return line;
        }

        static void ReadScanline(byte[] data, ref int pos, byte[] scan, int width)
        {
            bool rle = width >= 8 && width < 0x8000 && pos + 4 <= data.Length &&
                       data[pos] == 2 && data[pos + 1] == 2 && (data[pos + 2] & 0x80) == 0 &&
                       ((data[pos + 2] << 8) | data[pos + 3]) == width;
            if (!rle)
            {
                Buffer.BlockCopy(data, pos, scan, 0, width * 4);
                pos += width * 4;
                return;
            }
            pos += 4;
            for (int ch = 0; ch < 4; ch++)
            {
                int x = 0;
                while (x < width)
                {
                    int n = data[pos++];
                    if (n > 128)
                    {
                        n -= 128;
                        byte v = data[pos++];
                        for (int i = 0; i < n && x < width; i++) scan[(x++) * 4 + ch] = v;
                    }
                    else
                    {
                        for (int i = 0; i < n && x < width; i++) scan[(x++) * 4 + ch] = data[pos++];
                    }
                }
            }
        }
    }
}
