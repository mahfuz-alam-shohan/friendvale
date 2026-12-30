using System.Collections;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Friendvale
{
    /// <summary>
    /// The speed test of test builds: about eight minutes, one screen of numbers to photograph.
    ///
    /// A phone slows its graphics chip down until a frame just fits between two pictures of the screen, and the screen shows a
    /// picture only every 16.7 ms. So a plain reading jumps in steps and says little about the work itself. Here every reading is taken
    /// with heavy extra work on top (Ballast): the chip has more to do than any step allows and runs at full speed. What the
    /// extra work costs alone is measured at every place too and taken off. The rest is what the picture needs at full speed. When
    /// the extra work itself gets slower during the test, the phone is hot; readings are set right by that, and it is shown.
    ///
    /// What a part costs is measured in turns with the whole picture, there and back, so that a slow drift falls out.
    /// </summary>
    public sealed class SpeedTest : MonoBehaviour
    {
        struct Stop { public string name; public float x, z, up, face; public Friendvale.World.TimeOfDay time; public bool parts; }
        struct Result { public double cpu, ms; public float slow, fps; }

        const float Settle = 0.7f, Measure = 3f;
        const float Heavy = 60f;     // the extra work alone, in milliseconds
        static readonly string[] PartNames =
            { "shadows", "grass", "trees", "town", "ground", "sky", "people", "smooth edges", "half the dots", "cars", "loose things", "town of 0.1.100" };

        public bool Showing => running || table != null;
        bool running;
        float done, share;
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
            // The dearest spots of the places for cars: under the station's lamps, and inside the garage among its machines.
            foreach (var p in ServicePlaces.All(map))
            {
                bool petrol = p.building == ServicePlaces.Petrol;
                if (!petrol && p.building != ServicePlaces.Garage) continue;
                var spot = petrol ? new ServicePlaces.Spot(-8.5f, 6.8f, 40f) : new ServicePlaces.Spot(ServicePlaces.GarageHouse.Along + 2f, ServicePlaces.GarageHouse.Back - 4f, -25f);
                ServicePlaces.At(p, spot, out float x, out float z, out float turn);
                list.Add(new Stop { name = petrol ? "Petrol station, night" : "Garage, inside", x = x, z = z, up = 0.1f, face = turn, time = petrol ? Friendvale.World.TimeOfDay.Night : Friendvale.World.TimeOfDay.Noon });
            }
            foreach (var r in map.roads)
                if (r.built && r.kind == "flyover")
                {
                    var top = r.points[r.points.Length / 2];
                    list.Add(new Stop { name = "Flyover, evening", x = top.x, z = top.z, up = top.h + 0.3f, face = 90f, time = Friendvale.World.TimeOfDay.Evening });
                    break;
                }
            foreach (var a in map.lands)
                if (a.kind == "drymeadow") { list.Add(new Stop { name = "Meadow, morning", x = a.x, z = a.z, face = 40f, time = Friendvale.World.TimeOfDay.Morning, parts = true }); break; }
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
            var player = start.player;
            var stops = Stops(start);
            stops.Add(new Stop { name = stops[0].name + " again", x = stops[0].x, z = stops[0].z, up = stops[0].up, face = stops[0].face, time = stops[0].time });
            int all = 3;
            foreach (var s in stops) all += 1 + 3 + 1 + (s.parts ? PartNames.Length * 2 + 3 : 0);
            share = 1f / all;
            string warmBefore = Phone.Warmth();

            var lines = new System.Text.StringBuilder(); var partLines = new System.Text.StringBuilder();
            int loops = 0;
            double perLoop = 0, firstPerLoop = 0;       // the extra work's milliseconds a loop on High, now and at the start
            double halfPerLoop = 0;                     // the same with half the dots, against the whole
            double empty = 0;                           // what a picture with nothing in it costs, before any extra work
            for (int i = 0; i < stops.Count; i++)
            {
                var s = stops[i];
                now = s.name;
                player.Led = true; player.LedMove = Vector2.zero; player.LedLook = Vector2.zero;
                start.Go(s.x, s.z, s.up);
                yield return null;
                while (!start.Ready) yield return null;
                mood.SetTime(s.time, true);
                yield return new WaitForSecondsRealtime(1f);
                var r = default(Result);
                Application.targetFrameRate = 120;
                QualitySettings.SetQualityLevel(2, true);

                // The extra work alone: how much of it fills the time, and how fast the chip is right now.
                using (new Blank())
                {
                    if (loops == 0)
                    {
                        Ballast(120);
                        yield return One(player, s, x => r = x);
                        loops = Mathf.Clamp(Mathf.RoundToInt(120f * Heavy / Mathf.Max(3f, (float)r.ms)), 60, 2000);
                    }
                    Ballast(loops);
                    yield return One(player, s, x => r = x);
                    if (firstPerLoop == 0)
                    {
                        // Half of it takes more than half the time: the difference is the empty picture's own.
                        double full = r.ms;
                        Ballast(loops / 2);
                        yield return One(player, s, x => r = x);
                        double half = r.ms;
                        firstPerLoop = (full - half) / (loops - loops / 2);
                        empty = full - loops * firstPerLoop;
                        Ballast(loops);
                        var back = LeaveOut(8);
                        yield return One(player, s, x => r = x);
                        back();
                        halfPerLoop = (r.ms - empty) / loops / firstPerLoop;
                        perLoop = firstPerLoop;
                    }
                    else perLoop = (r.ms - empty) / loops;
                }
                double hot = perLoop / firstPerLoop;       // 1.1: the chip runs a tenth slower than at the start

                // What the picture needs, on every quality level. The extra work grows as the picture gets smaller.
                line = s.name + ": ";
                for (int q = 2; q >= 0; q--)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    float size = ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).renderScale;
                    int more = Mathf.RoundToInt(loops / (size * size));
                    Ballast(more);
                    yield return One(player, s, x => r = x);
                    string gap = q > 0 ? " / " : "";
                    line += $"{(r.ms - more * size * size * perLoop) / hot:0.0}{gap}";
                }
                // And as it is played: High, no extra work, the usual 30 frames a second.
                Ballast(0);
                QualitySettings.SetQualityLevel(2, true);
                Application.targetFrameRate = 30;
                yield return One(player, s, x => r = x);
                Application.targetFrameRate = 120;
                lines.Append("     ").Append(line).Append($"     played: {r.fps:0} fps, slowest {r.slow:0} ms, processor {r.cpu:0.0} ms     chip speed {100 / hot:0}%\n");
                if (!s.parts) continue;

                // The parts, there and back again, with the whole picture before, between and after.
                Ballast(loops);
                var sum = new double[PartNames.Length];
                double whole = 0, before = 0;
                yield return One(player, s, x => r = x);
                before = r.ms;
                var without = new double[PartNames.Length];
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int k = 0; k < PartNames.Length; k++)
                    {
                        int p = pass == 0 ? k : PartNames.Length - 1 - k;
                        var back = LeaveOut(p);
                        yield return One(player, s, x => r = x);
                        back();
                        // With half the dots the extra work is smaller too.
                        without[p] = r.ms + (p == 8 ? loops * perLoop * (1 - halfPerLoop) : 0);
                    }
                    yield return One(player, s, x => r = x);
                    double after = r.ms;
                    // The whole picture's reading drifts evenly from one end of the pass to the other.
                    for (int k = 0; k < PartNames.Length; k++)
                        sum[pass == 0 ? k : PartNames.Length - 1 - k] += (before + (after - before) * (k + 1) / (PartNames.Length + 1) - without[pass == 0 ? k : PartNames.Length - 1 - k]) * 0.5;
                    whole += (before + after) * 0.25;
                    before = after;
                }
                partLines.Append("     ").Append(s.name.Split(',')[0]).Append($" ({whole - loops * perLoop:0.0}): ");
                for (int p = 0; p < PartNames.Length; p++) partLines.Append(p > 0 ? ", " : "").Append(PartNames[p]).Append(' ').Append((p == PartNames.Length - 1 ? -sum[p] : sum[p]).ToString("0.0"));
                partLines.Append('\n');
            }
            Ballast(0);

            var text = new System.Text.StringBuilder();
            text.Append("Friendvale ").Append(Application.version).Append("   ").Append(SystemInfo.deviceModel).Append("   ").Append(SystemInfo.graphicsDeviceName)
                .Append("   ").Append(SystemInfo.graphicsDeviceType).Append("   ").Append(Screen.width).Append(" x ").Append(Screen.height).Append('\n');
            text.Append($"Warmth: {warmBefore} at the start, {Phone.Warmth()} at the end.   Extra work {loops}, {firstPerLoop * loops:0} ms.   An empty picture: {empty:0.0} ms.   {Phone.ChipSpeed()}\n");
            text.Append("What the picture needs from the graphics chip at full speed, ms: High / Medium / Low\n").Append(lines);
            text.Append("What each part of it costs on High, ms (the last: how much more the town of 0.1.100 needs)\n").Append(partLines);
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

        string line;

        /// <summary>While it lives the camera sees nothing but the extra work.</summary>
        sealed class Blank : System.IDisposable
        {
            readonly Camera cam = Camera.main;
            readonly int mask;
            readonly CameraClearFlags flags;

            public Blank()
            {
                mask = cam.cullingMask; flags = cam.clearFlags;
                cam.cullingMask = 1 << BallastLayer; cam.clearFlags = CameraClearFlags.SolidColor;
            }

            public void Dispose() { cam.cullingMask = mask; cam.clearFlags = flags; }
        }

        /// <summary>What the phone tells about itself; an empty answer where it keeps quiet.</summary>
        static class Phone
        {
            public static string Warmth()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED");
                    using var battery = activity.Call<AndroidJavaObject>("registerReceiver", null, filter);
                    float degrees = battery.Call<int>("getIntExtra", "temperature", 0) / 10f;
                    string warm = $"battery {degrees:0.0} C";
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    if (version.GetStatic<int>("SDK_INT") < 29) return warm;
                    using var power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                    return warm + ", heat level " + power.Call<int>("getCurrentThermalStatus");
                }
                catch (System.Exception e) { return "not told (" + e.GetType().Name + ")"; }
#else
                return "no phone";
#endif
            }

            static readonly string[] Places = { "/sys/class/misc/mali0/device/clock", "/sys/kernel/ged/hal/current_freqency", "/sys/kernel/gpu/gpu_clock", "/proc/gpufreqv2/gpufreq_status", "/proc/gpufreq/gpufreq_var_dump" };

            /// <summary>The graphics chip's clock, where the phone lets an app read it.</summary>
            public static string ChipSpeed()
            {
                foreach (string p in Places)
                    try
                    {
                        string t = System.IO.File.ReadAllText(p).Trim().Replace('\n', ' ');
                        if (t.Length > 0) return "Clock: " + (t.Length > 60 ? t.Substring(0, 60) : t);
                    }
                    catch (System.Exception) { }
                return "";
            }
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
            double cpu = 0; int n = 0;
            float until = Time.realtimeSinceStartup + Measure;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) == 0) continue;
                cpu += timings[0].cpuMainThreadFrameTime; n++;
            }
            player.LedMove = Vector2.zero; player.LedLook = Vector2.zero;
            done += share;
            float sum = 0f;
            foreach (float f in frames) sum += f;
            frames.Sort();
            // Under the extra work the chip is never done early, so the time from picture to picture is its work. Its own clock
            // (gpuFrameTime) is no use here: it also counts waiting for the picture before.
            give(new Result
            {
                cpu = n > 0 ? cpu / n : 0, ms = frames.Count > 0 ? sum / frames.Count : 0,
                slow = frames.Count > 0 ? frames[Mathf.Clamp(Mathf.CeilToInt(frames.Count * 0.98f) - 1, 0, frames.Count - 1)] : 0f,
                fps = sum > 0f ? frames.Count * 1000f / sum : 0f,
            });
        }

        GameObject ballast;
        const int BallastLayer = 31;

        /// <summary>Extra work for the graphics chip over the whole picture, which changes nothing in it. 0 takes it away.</summary>
        void Ballast(int loops)
        {
            if (ballast == null)
            {
                ballast = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ballast.name = "Speed test ballast";
                ballast.layer = BallastLayer;
                if (Camera.main != null) Camera.main.cullingMask |= 1 << BallastLayer;
                Destroy(ballast.GetComponent<Collider>());
                ballast.GetComponent<MeshFilter>().mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                var r = ballast.GetComponent<MeshRenderer>();
                r.sharedMaterial = new Material(Resources.Load<Shader>("SpeedTest/Ballast"));
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            ballast.GetComponent<MeshRenderer>().sharedMaterial.SetInt("_BallastLoops", loops);
            ballast.SetActive(loops > 0);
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
            if (part == 5)
            {
                var cam = Camera.main; var keep = cam.clearFlags;
                cam.clearFlags = CameraClearFlags.SolidColor;
                return () => cam.clearFlags = keep;
            }
            if (part == 7 || part == 8)
            {
                var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                int edges = urp.msaaSampleCount; float size = urp.renderScale;
                if (part == 7) urp.msaaSampleCount = 1; else urp.renderScale = size * 0.7071f;    // half as many pixels
                return () => { urp.msaaSampleCount = edges; urp.renderScale = size; };
            }
            if (part == 11)
            {
                // The same town, drawn by the shader of app 0.1.100.
                var old = Resources.Load<Shader>("SpeedTest/TownOf0100");
                var town = new HashSet<Material>();
                foreach (var b in FindObjectsByType<TownBlock>(FindObjectsSortMode.None))
                    foreach (var r in b.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Friendvale/Building") town.Add(r.sharedMaterial);
                if (old == null || town.Count == 0) return () => { };
                Shader keep = null;
                foreach (var m in town) { keep = m.shader; int queue = m.renderQueue; m.shader = old; m.renderQueue = queue; }
                return () => { foreach (var m in town) { int queue = m.renderQueue; m.shader = keep; m.renderQueue = queue; } };
            }
            var hidden = new List<Renderer>();
            void Away<T>() where T : Component
            {
                foreach (var c in FindObjectsByType<T>(FindObjectsSortMode.None))
                    foreach (var r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            }
            if (part == 4)
            {
                foreach (var c in FindObjectsByType<LandCell>(FindObjectsSortMode.None)) if (c.TryGetComponent<Renderer>(out var r) && r.enabled) { r.enabled = false; hidden.Add(r); }
                Away<FarWorld>();
            }
            else if (part == 6) Away<People.Person>();
            else if (part == 9) Away<Cars.Car>();
            else if (part == 10) Away<LooseThings>();
            else foreach (var b in FindObjectsByType<TownBlock>(FindObjectsSortMode.None))
                foreach (var r in b.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            if (part == 3) foreach (var r in FindFirstObjectByType<TownFar>().GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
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
            style.fontSize = Mathf.Min(keep, Mathf.RoundToInt((Screen.height - top * 2f) / 30f));
            GUI.Label(new Rect(left, top, Screen.width - left * 2f, Screen.height - top * 2f), table, style);
            style.fontSize = keep;
            float h = button.fontSize * 2.2f;
            if (GUI.Button(new Rect(Screen.width - left - h * 4f, Screen.height - top - h, h * 4f, h), "Close", button)) table = null;
        }
    }
}
