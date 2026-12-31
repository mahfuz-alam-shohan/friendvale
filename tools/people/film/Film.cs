// Runs the game's own movement code through little scripts, measures it, and writes every frame for tools/people/film.py to draw.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Friendvale.People;

static class Film
{
    sealed class Hills : IGround
    {
        public string Kind = "flat";
        public float High => Kind.StartsWith("ledge") || Kind.StartsWith("cliff") ? float.Parse(Kind.Substring(5)) : 0f;
        public float At(float x, float z) => Kind.StartsWith("ledge") ? (z >= 2f ? High : 0f) : Kind.StartsWith("cliff") ? (z < 2f ? High : 0f) : Kind == "slope" ? Math.Max(0f, z - 2f) * 0.25f : Kind == "kerb" ? (z < 3f ? 0.15f : 0f) : Kind == "offslope" ? Math.Max(0f, 4f - z) * 0.25f : Kind == "hill" ? 2.4f * (1f - MathF.Cos(Math.Clamp(z - 2f, 0f, 24f) / 24f * MathF.PI * 2f)) * .5f : Kind == "steps" ? (float)Math.Clamp(Math.Floor((z - 2f) / 0.42f) + 1, 0, 12) * 0.16f : 0f;
        public bool Under(float x, float y, float z, out float h, out Vec up)
        {
            h = At(x, z); up = new Vec(0, 1, 0);
            if (Kind == "slope" && z > 2f) up = new Vec(0f, 1f, -0.25f).Unit;
            if (Kind == "offslope" && z < 4f) up = new Vec(0f, 1f, 0.25f).Unit;
            if (Kind == "hill") up = new Vec(0f, 1f, -(At(x, z + .05f) - At(x, z - .05f)) * 10f).Unit;
            return true;
        }
    }

    static Skeleton Load(string repo, string sex)
    {
        using var j = JsonDocument.Parse(File.ReadAllText(repo + "/Assets/_Friendvale/Art/People/Resources/People/people.json"));
        var parents = j.RootElement.GetProperty("bones").EnumerateArray().Select(b => b.GetProperty("parent").GetInt32()).ToArray();
        foreach (var r in j.RootElement.GetProperty("rest").EnumerateArray())
            if (r.GetProperty("sex").GetString() == sex)
            {
                var p = r.GetProperty("places").EnumerateArray().Select(v => v.GetSingle()).ToArray();
                return new Skeleton(parents, Enumerable.Range(0, parents.Length).Select(i => new Vec(p[i * 3], p[i * 3 + 1], p[i * 3 + 2])).ToArray());
            }
        throw new Exception("no body " + sex);
    }

    // time -> speed wanted, way wanted (degrees), and marks: J jump, S sit, U stand up
    sealed record Beat(float At, float Speed, float Way, string Mark = "");

    static readonly Dictionary<string, (string ground, float seconds, Beat[] beats)> Scripts = new()
    {
        ["idle"] = ("flat", 12f, new[] { new Beat(0, 0, 0) }),
        // Standing: everybody has to end up upright after all of these (tools/people/upright.py).
        ["stand"] = ("flat", 90f, new[] { new Beat(0, 0, 0) }),
        ["rest"] = ("flat", 36f, new[] { new Beat(0, 1.5f, 0), new Beat(2f, 1.5f, 90), new Beat(3.5f, 0, 90), new Beat(8f, 0, 180), new Beat(13f, 0, 130), new Beat(18f, 0, 130, "J"), new Beat(23f, 4.6f, 130), new Beat(25f, 0, 130), new Beat(30f, 0, 150) }),
        ["kerb"] = ("kerb", 9f, new[] { new Beat(0, 1.5f, 0), new Beat(2.2f, 0, 0) }),
        ["offslope"] = ("offslope", 9f, new[] { new Beat(0, 1.5f, 0), new Beat(3.2f, 0, 0) }),
        ["walk"] = ("flat", 6f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 1.5f, 0), new Beat(4.6f, 0, 0) }),
        ["far"] = ("flat", 7f, new[] { new Beat(0, 1.4f, 0), new Beat(5f, 0, 0) }),   // feet not fitted between 1.5 and 4 s, as for people far away
        ["run"] = ("flat", 6f, new[] { new Beat(0, 0, 0), new Beat(0.6f, 4.6f, 0), new Beat(4.2f, 0, 0) }),
        ["speeds"] = ("flat", 12f, new[] { new Beat(0, 0.6f, 0), new Beat(2, 1.2f, 0), new Beat(4, 2f, 0), new Beat(6, 3f, 0), new Beat(8, 4.6f, 0), new Beat(10, 1.4f, 0) }),
        ["turns"] = ("flat", 9f, new[] { new Beat(0, 0, 0), new Beat(0.6f, 1.6f, 0), new Beat(2f, 1.6f, 90), new Beat(3.4f, 1.6f, -90), new Beat(5f, 4.2f, 0), new Beat(6.2f, 4.2f, 120), new Beat(7.6f, 0, 120) }),
        ["spot"] = ("flat", 12f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 0, 90), new Beat(3.4f, 0, -90), new Beat(6.6f, 0, -60), new Beat(8f, 0, 60) }),
        ["jump"] = ("flat", 8f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 0, 0, "J"), new Beat(3f, 4.4f, 0), new Beat(4.2f, 4.4f, 0, "J"), new Beat(6.2f, 0, 0) }),
        ["sit"] = ("flat", 11f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 0, 0, "S"), new Beat(6.5f, 0, 0, "U"), new Beat(10f, 1.3f, 0) }),
        ["slope"] = ("slope", 6f, new[] { new Beat(0, 1.5f, 0), new Beat(3.6f, 0, 0), new Beat(4.4f, 3f, 0) }),
        ["hill"] = ("hill", 14f, new[] { new Beat(0, 1.5f, 0), new Beat(6f, 0f, 0), new Beat(7f, 1.5f, 0) }),
        ["hillrun"] = ("hill", 8f, new[] { new Beat(0, 3.6f, 0) }),
        ["steps"] = ("steps", 6f, new[] { new Beat(0, 1.4f, 0), new Beat(5f, 0, 0) }),
        ["stroll"] = ("flat", 11f, new[] { new Beat(0, 0, 0), new Beat(1f, 0.8f, 0), new Beat(3f, 1.4f, 0), new Beat(5.5f, 1.4f, 60), new Beat(7f, 1.9f, 0), new Beat(9.2f, 0, 0) }),
        ["dash"] = ("flat", 8f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 1.5f, 0), new Beat(2f, 3f, 0), new Beat(3.5f, 4.6f, 0), new Beat(6.2f, 0, 0) }),
        ["hop"] = ("flat", 9f, new[] { new Beat(0, 0, 0), new Beat(1f, 0, 0, "J"), new Beat(3.2f, 4.4f, 0), new Beat(4.4f, 4.4f, 0, "J"), new Beat(5.8f, 4.4f, 0, "J"), new Beat(7.2f, 0, 0) }),
        ["round"] = ("flat", 16f, new[] { new Beat(0, 0, 0), new Beat(0.8f, 0, 90), new Beat(2.6f, 0, -90), new Beat(4.8f, 0, 0), new Beat(6f, 1.5f, 0), new Beat(7.4f, 1.5f, 90), new Beat(8.8f, 1.5f, 180), new Beat(10.2f, 4.2f, 180), new Beat(11.6f, 4.2f, 270), new Beat(12.8f, 4.2f, 0), new Beat(14.4f, 0, 0) }),
        ["crouch"] = ("flat", 8f, new[] { new Beat(0, 1.4f, 0), new Beat(1.6f, 0.95f, 0, "C"), new Beat(4.4f, 0f, 0), new Beat(6f, 1.4f, 0, "c") }),
        ["beam"] = ("flat", 7f, new[] { new Beat(0, 1.4f, 0), new Beat(1.4f, 0.8f, 0, "B"), new Beat(5f, 1.4f, 0, "b") }),
        ["low"] = ("ledge0.5", 6f, new[] { new Beat(0, 1.5f, 0), new Beat(4.6f, 1.5f, 0) }),
        ["middle"] = ("ledge1.0", 6f, new[] { new Beat(0, 1.5f, 0) }),
        ["high"] = ("ledge1.8", 7f, new[] { new Beat(0, 1.5f, 0) }),
        ["dropsoft"] = ("cliff2.2", 5f, new[] { new Beat(0, 1.2f, 0) , new Beat(1.75f, 0f, 0) }),
        ["droproll"] = ("cliff2.6", 5f, new[] { new Beat(0, 4.2f, 0) }),
        ["ladder"] = ("ladder", 8f, new[] { new Beat(0, 0.45f, 0), new Beat(4.5f, 0f, 0), new Beat(5.3f, -0.6f, 0) }),
        ["story"] = ("flat", 8f, new[] { new Beat(0, 1.5f, 0), new Beat(1.6f, 0, 0), new Beat(2.2f, 0, 0, "P"), new Beat(6.4f, 1.5f, 0) }),
    };

    static void Main(string[] a)
    {
        string repo = a[0], outDir = a[1];
        if (a.Length > 2 && a[2] == "dress") { Dressing.Write(repo, outDir); return; }
        float fps = a.Length > 2 ? float.Parse(a[2]) : 60f;
        Directory.CreateDirectory(outDir);
        bool bad = false;
        foreach (string sex in new[] { "m", "f" })
        {
            var skeleton = Load(repo, sex);
            var motions = new MotionSet(File.ReadAllBytes(repo + $"/Assets/_Friendvale/Art/People/Resources/People/Motions/{sex}.bytes"));
            foreach (var (name, (ground, seconds, beats)) in Scripts) bad |= Run(skeleton, motions, sex, name, ground, seconds, beats, fps, outDir);
        }
        Speed(Load(repo, "m"), new MotionSet(File.ReadAllBytes(repo + "/Assets/_Friendvale/Art/People/Resources/People/Motions/m.bytes")));
        Environment.Exit(bad ? 1 : 0);
    }

    static bool Run(Skeleton s, MotionSet set, string sex, string name, string kind, float seconds, Beat[] beats, float fps, string outDir)
    {
        var hills = new Hills { Kind = kind };
        var m = new Mover(s, set, sex == "m" ? 7u : 23u) { Ground = hills };
        float dt = 1f / fps, x = 0, z = 0, y = 0, rise = 0, speed = 0, facing = 0, ready = -1f;
        float rung = 0f; if (kind == "ladder") z = 2f; bool sit = false, onGround = true, low = false, beam = false, climbs = kind.StartsWith("ledge");
        int beat = -1;
        using var w = new BinaryWriter(File.Create($"{outDir}/{sex}_{name}.film"));
        int frames = (int)(seconds * fps);
        w.Write(frames); w.Write(fps);
        var toes = new Vec[2]; var ankles = new Vec[2]; var wasDown = new bool[2];
        var lastAt = new Vec[Bone.Count]; var lastV = new Vec[Bone.Count];
        double slide = 0, worst = 0, shake = 0; int count = 0; string worstAt = "", shakeAt = ""; float sink = 0f, sinkAt = 0f, hover = 0f, hoverAt = 0f; double knees = 0; int legs = 0;
        for (int f = 0; f < frames; f++)
        {
            if (name == "far") m.Fine = f * dt < 1.5f || f * dt > 4f;
            float t = f * dt;
            while (beat + 1 < beats.Length && beats[beat + 1].At <= t)
            {
                beat++;
                if (beats[beat].Mark == "J") { ready = speed > 2f ? Mover.ReadyTimeRunning : Mover.ReadyTime; m.GetReady(ready); }
                if (beats[beat].Mark == "S") sit = true;
                if (beats[beat].Mark == "U") sit = false;
                if (beats[beat].Mark == "C") low = true;
                if (beats[beat].Mark == "c") low = false;
                if (beats[beat].Mark == "B") beam = true;
                if (beats[beat].Mark == "b") beam = false;
                if (beats[beat].Mark == "P") m.Play(new StoryMove { Motion = set["turn_left_180"], Place = new Vec(x, y, z), Turn = facing });
            }
            // A plain copy of what the player's controller does.
            var b = beats[beat];
            float wish = b.Way * MathF.PI / 180f;
            if (b.Speed > 0f || kind == "flat" && b.Speed == 0f && (name == "spot" || name == "round")) { float d = Bend.Wrap(wish - facing), most = (name == "spot" || name == "round" && speed == 0f ? 99f : 9f) * dt; facing = Bend.Wrap(facing + Math.Clamp(d, -most, most)); }
            speed += Math.Clamp(b.Speed - speed, -16f * dt, 11f * dt);
            if (ready >= 0f) { ready -= dt; if (ready < 0f) { rise = 3.4f; onGround = false; } }
            if (m.Carried(out float carried)) speed = carried;
            if (climbs && z > 1.62f && m.Story == null) { climbs = false; m.ClimbOnto(new Vec(x, 0f, 2f), 0f, hills.High, 0f); }
            if (climbs) { } 
            if (kind == "ladder") speed = 0f;
            x += MathF.Sin(facing) * speed * dt; z += MathF.Cos(facing) * speed * dt;
            float g = hills.At(x, z);
            if (onGround && kind.StartsWith("cliff") && y - g > .3f) { onGround = false; rise = 0f; }
            if (!onGround) { rise -= 12.5f * dt; y += rise * dt; if (y <= g) { y = g; onGround = true; } }
            else { rise = 0f; y = kind == "steps" ? Bend.Lerp(y, g, 1f - MathF.Exp(-dt * 14f)) : g; }
            bool story = m.Story != null;
            if (story && !m.Story.OnTheBody) { x = m.ShownPlace.X; z = m.ShownPlace.Z; y = m.ShownPlace.Y; facing = m.ShownTurn; speed = 0f; }
            m.Step(dt, new MoveInput { Place = new Vec(x, y, z), Turn = facing, OnGround = onGround, Rise = rise, Sitting = sit, Crouching = low, Balancing = beam, Ladder = kind == "ladder" ? rung = Math.Max(0f, rung + b.Speed * dt) : (float?)null });

            w.Write(m.ShownPlace.X); w.Write(m.ShownPlace.Y); w.Write(m.ShownPlace.Z);
            Vec[] face = { m.Face.Mouth(-1f), m.Face.Mouth(1f), m.Face.Brow };
            for (int i = 0; i < Bone.Drawn; i++)
            {
                int on = i < Bone.Count ? i : Bone.Head;
                var q = m.World[on]; var p = i < Bone.Count ? m.At[i] : m.At[on] + q * face[i - Bone.Count];
                w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W); w.Write(p.X); w.Write(p.Y); w.Write(p.Z);
            }

            for (int k = 0; k < 2; k++)
            {
                var toe = m.ShownPlace + m.At[k == 0 ? Bone.ToeL : Bone.ToeR]; var ankle = m.ShownPlace + m.At[k == 0 ? Bone.FootL : Bone.FootR];
                bool down = m.IsDown(k);
                if (f > 2 && down && wasDown[k])
                {
                    double v = Math.Min((toe - toes[k]).Flat, (ankle - ankles[k]).Flat) / dt; slide += v; count++;
                    if (v > worst) { worst = v; worstAt = $"{t:0.00}s {(k == 0 ? "left" : "right")}"; }
                }
                { float under = hills.At(toe.X, toe.Z) - toe.Y; if (under > sink) { sink = under; sinkAt = t; } }
                if (down && f > 20)
                {
                    float up = Math.Min(toe.Y - hills.At(toe.X, toe.Z) - s.Rest[Bone.ToeL].Y, ankle.Y - hills.At(ankle.X, ankle.Z) - s.Rest[Bone.FootL].Y);
                    if (up > hover) { hover = up; hoverAt = t; }
                    var hip = m.At[k == 0 ? Bone.ThighL : Bone.ThighR]; var end = m.At[k == 0 ? Bone.FootL : Bone.FootR];
                    if (Math.Abs(hip.X - end.X) + Math.Abs(hip.Z - end.Z) < 0.15f) { float d = (hip - end).Length, a = s.Thigh, b2 = s.Calf; knees += 180 - Math.Acos(Math.Clamp((a * a + b2 * b2 - d * d) / (2 * a * b2), -1, 1)) * 180 / Math.PI; legs++; }
                }
                toes[k] = toe; ankles[k] = ankle; wasDown[k] = down;
            }
            for (int i = 0; i < Bone.Count; i++)
            {
                if (i == Bone.LidL || i == Bone.LidR) continue;
                var p = m.ShownPlace + m.At[i]; var v = (p - lastAt[i]) * (1f / dt);
                if (f > 3) { double acc = (v - lastV[i]).Length / dt; if (acc > shake) { shake = acc; shakeAt = $"{t:0.00}s bone {i}"; } }
                lastAt[i] = p; lastV[i] = v;
            }
        }
        Console.WriteLine($"{sex} {name,-8} foot slide: mean {slide / Math.Max(1, count) * 100:0.0} cm/s, worst {worst * 100:0} cm/s at {worstAt,-12} | hardest jolt {shake:0} m/s2 at {shakeAt,-14} | toe under ground {sink * 100:0.0} cm at {sinkAt:0.00}s | hover {hover * 100:0.0} cm at {hoverAt:0.00}s | knee under the body {knees / Math.Max(1, legs):0} deg");
        return false;
    }

    static void Speed(Skeleton s, MotionSet set)
    {
        var m = new Mover(s, set, 3) { Ground = new Hills() };
        var clock = System.Diagnostics.Stopwatch.StartNew(); float z = 0;
        for (int i = 0; i < 40000; i++) { z += 1.7f / 30f; m.Step(1f / 30f, new MoveInput { Place = new Vec(0, 0, z), OnGround = true }); }
        Console.WriteLine($"one person, one frame: {clock.Elapsed.TotalMilliseconds / 40000 * 1000:0.0} microseconds on this computer");
    }
}
