using System.Collections;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The speed test of test builds. It takes the player to fixed places, walks a slow turn at each with every
    /// quality level, and ends on one screen of numbers to photograph. The 30 frames cap is off meanwhile: under
    /// it the phone slows its graphics chip down, and the times read higher than the real need.
    /// At two places it also leaves out one part at a time, which shows what grass, trees, town and shadows cost.
    /// </summary>
    public sealed class SpeedTest : MonoBehaviour
    {
        struct Stop { public string name; public float x, z, up, face; public Friendvale.World.TimeOfDay time; public bool parts; }
        struct Result { public double cpu, gpu; public float slow, fps; }

        const float Settle = 1.2f, Measure = 3.5f;
        static readonly string[] PartNames = { "shadows", "grass", "trees", "town", "cars" };

        public bool Showing => running || table != null;
        bool running;
        float done;
        string now = "";
        string table;

        readonly FrameTiming[] timings = new FrameTiming[1];
        readonly List<float> frames = new List<float>(1024);

        public void Begin()
        {
            if (!running) StartCoroutine(Run());
        }

        static List<Stop> Stops(WorldStart start)
        {
            var map = MapLayout.Current;
            var list = new List<Stop>
            {
                new Stop { name = "Square, noon", x = start.spawnX, z = start.spawnZ, face = 0f, time = Friendvale.World.TimeOfDay.Noon, parts = true },
                new Stop { name = "Main Street, night", x = 1000f, z = 1080f, face = 280f, time = Friendvale.World.TimeOfDay.Night },
            };
            foreach (var r in map.roads)
                if (r.built && r.kind == "flyover")
                {
                    var top = r.points[r.points.Length / 2];
                    list.Add(new Stop { name = "Flyover, evening", x = top.x, z = top.z, up = top.h + 0.3f, face = 90f, time = Friendvale.World.TimeOfDay.Evening });
                    break;
                }
            foreach (var a in map.lands)
                if (a.kind == "oakwood") { list.Add(new Stop { name = "Oak wood, morning", x = a.x, z = a.z, face = 40f, time = Friendvale.World.TimeOfDay.Morning, parts = true }); break; }
            foreach (var v in map.villages)
                if (v.built) { list.Add(new Stop { name = "Village, noon", x = v.x - 16f, z = v.z - 13f, face = 35f, time = Friendvale.World.TimeOfDay.Noon }); break; }
            return list;
        }

        IEnumerator Run()
        {
            var start = FindFirstObjectByType<WorldStart>();
            var mood = FindFirstObjectByType<SkyMood>();
            if (start == null || mood == null || !start.Ready) yield break;
            running = true; table = null; done = 0f;
            int keepLevel = QualitySettings.GetQualityLevel(), keepRate = Application.targetFrameRate;
            var keepTime = mood.time; bool keepClock = mood.followWorldClock;
            mood.followWorldClock = false;
            Application.targetFrameRate = 120;
            var player = start.player;
            var stops = Stops(start);
            var results = new Result[stops.Count, 3];
            var parts = new List<string>();
            float all = 0f;
            foreach (var s in stops) all += 3f + (s.parts ? PartNames.Length + 1 : 0f);
            float each = 1f / all;

            for (int i = 0; i < stops.Count; i++)
            {
                var s = stops[i];
                now = s.name;
                player.Led = true; player.LedMove = Vector2.zero; player.LedLook = Vector2.zero;
                start.Go(s.x, s.z, s.up);
                yield return null;
                while (!start.Ready) yield return null;
                mood.SetTime(s.time, true);
                yield return new WaitForSecondsRealtime(1.5f);
                for (int q = 2; q >= 0; q--)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    yield return One(player, s, r => results[i, q] = r);
                    done += each;
                }
                if (!s.parts) continue;
                QualitySettings.SetQualityLevel(2, true);
                var whole = default(Result);
                yield return One(player, s, r => whole = r);
                done += each;
                string line = s.name.Split(',')[0] + ", High:";
                for (int p = 0; p < PartNames.Length; p++)
                {
                    var back = LeaveOut(p);
                    var without = default(Result);
                    yield return One(player, s, r => without = r);
                    back();
                    line += $"  {PartNames[p]} {Mathf.Max(0f, (float)(whole.gpu - without.gpu)):0.0}";
                    done += each;
                }
                parts.Add(line);
            }

            var text = new System.Text.StringBuilder();
            text.Append("Friendvale ").Append(Application.version).Append("   ").Append(SystemInfo.deviceModel).Append("   ").Append(SystemInfo.graphicsDeviceName)
                .Append("   ").Append(SystemInfo.graphicsDeviceType).Append("   ").Append(Screen.width).Append(" x ").Append(Screen.height).Append('\n');
            text.Append("Milliseconds of work per frame: GPU / CPU, slowest frame, frames a second without the cap\n");
            for (int i = 0; i < stops.Count; i++)
            {
                text.Append(stops[i].name).Append('\n');
                for (int q = 2; q >= 0; q--)
                {
                    var r = results[i, q];
                    text.Append("     ").Append(QualitySettings.names[q]).Append(' ').Append(r.gpu.ToString("0.0")).Append(" / ").Append(r.cpu.ToString("0.0"))
                        .Append(", ").Append(r.slow.ToString("0")).Append(", ").Append(r.fps.ToString("0"));
                }
                text.Append('\n');
            }
            text.Append("GPU milliseconds of each part\n");
            foreach (string p in parts) text.Append("     ").Append(p).Append('\n');
            table = text.ToString();
            Debug.Log("[Friendvale] Speed test\n" + table);

            player.Led = false;
            QualitySettings.SetQualityLevel(keepLevel, true);
            Application.targetFrameRate = keepRate;
            mood.SetTime(keepTime, true);
            mood.followWorldClock = keepClock;
            start.Go(start.spawnX, start.spawnZ, 0f);
            running = false;
        }

        /// <summary>Walks one slow turn from the stop and measures it.</summary>
        IEnumerator One(PlayerController player, Stop s, System.Action<Result> give)
        {
            // Back to the same spot and direction every time, so the numbers compare.
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position = new Vector3(s.x, MapLayout.HeightAt(s.x, s.z) + s.up + 0.1f, s.z);
            body.enabled = true;
            player.Face(s.face);
            player.LedMove = new Vector2(0f, 0.8f);
            player.LedLook = new Vector2(150f, 0f);
            yield return new WaitForSecondsRealtime(Settle);
            frames.Clear();
            double cpu = 0, gpu = 0; int n = 0;
            float until = Time.realtimeSinceStartup + Measure;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) == 0) continue;
                cpu += timings[0].cpuMainThreadFrameTime; gpu += timings[0].gpuFrameTime; n++;
            }
            player.LedMove = Vector2.zero; player.LedLook = Vector2.zero;
            float sum = 0f;
            foreach (float f in frames) sum += f;
            frames.Sort();
            give(new Result
            {
                cpu = n > 0 ? cpu / n : 0, gpu = n > 0 ? gpu / n : 0,
                slow = frames.Count > 0 ? frames[Mathf.Clamp(Mathf.CeilToInt(frames.Count * 0.98f) - 1, 0, frames.Count - 1)] : 0f,
                fps = sum > 0f ? frames.Count * 1000f / sum : 0f,
            });
        }

        /// <summary>Hides one part of the world; the answer brings it back.</summary>
        static System.Action LeaveOut(int part)
        {
            if (part == 0)
            {
                var sun = RenderSettings.sun; var keep = sun.shadows;
                sun.shadows = LightShadows.None;
                return () => sun.shadows = keep;
            }
            if (part == 1)
            {
                var grass = FindFirstObjectByType<GrassField>();
                grass.Hide(true);
                return () => grass.Hide(false);
            }
            if (part == 2)
            {
                var trees = FindFirstObjectByType<TreeField>();
                trees.enabled = false;
                return () => trees.enabled = true;
            }
            var hidden = new List<Renderer>();
            if (part == 4)
            {
                foreach (var c in FindObjectsByType<Cars.Car>(FindObjectsSortMode.None))
                    foreach (var r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                return () => { foreach (var r in hidden) if (r != null) r.enabled = true; };
            }
            foreach (var b in FindObjectsByType<TownBlock>(FindObjectsSortMode.None))
                foreach (var r in b.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            foreach (var r in FindFirstObjectByType<TownFar>().GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            return () => { foreach (var r in hidden) if (r != null) r.enabled = true; };
        }

        Texture2D dark;

        public void Draw(float left, float top, GUIStyle style, GUIStyle button)
        {
            if (running)
            {
                GUI.Label(new Rect(left, top, Screen.width, style.fontSize * 1.6f), $"Speed test: {now}   {Mathf.RoundToInt(done * 100f)}%   Please leave the phone alone.", style);
                return;
            }
            if (dark == null)
            {
                dark = new Texture2D(1, 1);
                dark.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.09f, 1f));
                dark.Apply();
            }
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dark);
            int keep = style.fontSize;
            style.fontSize = Mathf.Min(keep, Mathf.RoundToInt((Screen.height - top * 2f) / 21f));
            GUI.Label(new Rect(left, top, Screen.width - left * 2f, Screen.height - top * 2f), table, style);
            style.fontSize = keep;
            float h = button.fontSize * 2.2f;
            if (GUI.Button(new Rect(Screen.width - left - h * 4f, Screen.height - top - h, h * 4f, h), "Close", button)) table = null;
        }
    }
}
