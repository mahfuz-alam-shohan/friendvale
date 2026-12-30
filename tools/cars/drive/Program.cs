// Drives the game's own car (Code/Runtime/Cars/CarDrive.cs) without Unity and measures it. dotnet run [kinds.json] [test ...]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Friendvale.Cars;
using Friendvale.People;

sealed class World
{
    public Func<float, float, float> High = (x, z) => 0f;
    public Func<float, float, (float grip, float drag)> Kind = (x, z) => (1f, 0f);
}

/// <summary>One body moved as Unity moves it: 50 steps a second, speed first, then place.</summary>
sealed class Drive
{
    public const float Dt = 0.02f;
    public readonly CarDrive Car; public readonly World On;
    public Vec Place, Speed, Turning; public Turn Turned = Turn.None;    // Place: the middle of the weight
    public readonly Footing[] Under = new Footing[4];
    public float Time; public Vec Pull;      // last step's push on the driver, in g, car's own directions
    Vec before;

    public Drive(CarDrive car, World on, float x = 0, float z = 0, float speed = 0, float turn = 0)
    {
        Car = car; On = on; Turned = Turn.AboutUp(turn); Speed = Turned * new Vec(0, 0, speed); before = Speed;
        Place = new Vec(x, on.High(x, z), z) + Turned * car.Middle;
    }

    public Vec Origin => Place - Turned * Car.Middle;
    public Vec Ahead => Turned * new Vec(0, 0, 1);
    public float Heading => MathF.Atan2(Ahead.X, Ahead.Z) * 57.3f;
    public float Nod => MathF.Asin(-Ahead.Y) * 57.3f;      // nose down
    public float Lean => MathF.Asin((Turned * new Vec(1, 0, 0)).Y) * 57.3f;      // right side up

    void Feel()
    {
        var up = Turned * new Vec(0, 1, 0);
        for (int i = 0; i < 4; i++)
        {
            var hub = Origin + Turned * new Vec((i & 1) == 0 ? -Car.HalfTrack : Car.HalfTrack, Car.Radius, i < 2 ? Car.FrontZ : Car.RearZ);
            var way = Ahead; float best = -99f, r = Car.Radius;
            for (float q = -0.3f; q <= 0.301f; q += 0.02f) { float x = hub.X + way.X * q, z = hub.Z + way.Z * q; best = MathF.Max(best, On.High(x, z) + MathF.Sqrt(r * r - q * q) - r); }
            const float e = 0.12f; float hx = (On.High(hub.X + e, hub.Z) - On.High(hub.X - e, hub.Z)) / (2 * e), hz = (On.High(hub.X, hub.Z + e) - On.High(hub.X, hub.Z - e)) / (2 * e);
            var n = MathF.Abs(hx) + MathF.Abs(hz) > 0.6f ? new Vec(0, 1, 0) : new Vec(-hx, 1, -hz).Unit;
            float far = (hub.Y - best) / MathF.Max(0.2f, up.Y); var k = On.Kind(hub.X, hub.Z);
            Under[i] = new Footing { Hit = far < Car.Reach, Far = far, Up = n, Grip = k.grip, Drag = k.drag };
        }
    }

    public void Step()
    {
        Feel();
        Car.Step(Dt, Turned, Speed, Turning, Under, out var f, out var t);
        Speed += f * (Dt / Car.Setup.weight) + new Vec(0, -9.81f * Dt, 0);
        var own = Turned.Back * t; var spin = Turned.Back * Turning;
        spin += new Vec(own.X / Car.Spread.X, own.Y / Car.Spread.Y, own.Z / Car.Spread.Z) * Dt;
        Turning = Turned * spin * (1f - 0.05f * Dt);
        Place += Speed * Dt;
        float a = Turning.Length; if (a > 1e-7f) Turned = (Turn.About(Turning * (1f / a), a * Dt) * Turned).Unit;
        Pull = Turned.Back * ((Speed - before) * (1f / (Dt * 9.81f))); before = Speed; Time += Dt;
    }
}

static class Program
{
    static CarSetup setup = new CarSetup();
    static JsonElement[] kinds;

    static CarDrive Make(string id)
    {
        var k = kinds.First(x => x.GetProperty("id").GetString() == id);
        if (k.TryGetProperty("drive", out var d)) setup = JsonSerializer.Deserialize<CarSetup>(d.GetRawText(), new JsonSerializerOptions { IncludeFields = true });
        var b = File.ReadAllBytes(Path.Combine(dir, k.GetProperty("file").GetString() + ".bytes"));
        float N(int i) => BitConverter.ToSingle(b, 12 + 4 * i);
        return new CarDrive(setup, N(0), N(2), N(3), N(4), N(14) - N(11), k.GetProperty("topSpeed").GetSingle(), k.GetProperty("pull").GetSingle(), k.GetProperty("brake").GetSingle());
    }

    static string dir;
    static readonly Dictionary<string, Action<string>> tests = new()
    {
        ["rest"] = id =>
        {
            foreach (float slope in new[] { 0f, 0.12f, -0.2f })
            {
                var d = new Drive(Make(id), new World { High = (x, z) => z * slope });
                for (int i = 0; i < 150; i++) d.Step();
                var a = d.Place; float jolt = 0, turn = 0;
                for (int i = 0; i < 500; i++) { d.Step(); jolt = MathF.Max(jolt, d.Speed.Length); turn = MathF.Max(turn, d.Turning.Length); }
                Say($"rest, slope {slope * 100:0}%: creeps {(d.Place - a).Length * 1000:0.00} mm in 10 s, most speed {jolt * 1000:0.00} mm/s, most turning {turn * 1000:0.00} mrad/s, nod {d.Nod:0.00}");
            }
        },
        ["go"] = id =>
        {
            var d = new Drive(Make(id), new World()); d.Car.Gas = 1f; float t50 = 0, t100 = 0, squat = 0, most = 0, jerk = 0, was = 0;
            while (d.Time < 40f && t100 == 0) { d.Step(); if (t50 == 0 && d.Car.Speed > 13.89f) t50 = d.Time; if (d.Car.Speed > 27.78f) t100 = d.Time; squat = MathF.Min(squat, d.Nod); most = MathF.Max(most, d.Pull.Z); jerk = MathF.Max(jerk, MathF.Abs(d.Pull.Z - was)); was = d.Pull.Z; }
            Say($"go: 50 km/h in {t50:0.0} s, 100 in {t100:0.0} s, most {most:0.00} g, jerk a step {jerk:0.000} g, squats {-squat:0.0} degrees");
            d.Car.Gas = 0; d.Car.Brake = 1; float z = d.Place.Z, nod = 0, low = 0; jerk = 0; was = d.Pull.Z; float t0 = d.Time; bool ended = false; float endJerk = 0;
            while (d.Time < t0 + 12f && !ended) { d.Step(); nod = MathF.Max(nod, d.Nod); low = MathF.Min(low, d.Pull.Z); jerk = MathF.Max(jerk, MathF.Abs(d.Pull.Z - was)); if (d.Car.Speed < 1.5f) endJerk = MathF.Max(endJerk, MathF.Abs(d.Pull.Z - was)); was = d.Pull.Z; ended = d.Car.Speed < 0.03f; }
            Say($"stop: 100 to 0 in {d.Place.Z - z:0.0} m, {d.Time - t0:0.0} s, most {-low:0.00} g, jerk a step {jerk:0.000} g (last metres {endJerk:0.000}), nods {nod:0.0} degrees");
            d.Car.Brake = 0; for (int i = 0; i < 60; i++) d.Step(); d.Car.Brake = 1; t0 = d.Time; float back = 0; for (int i = 0; i < 150; i++) { d.Step(); if (back == 0 && d.Car.Speed < -1f) back = d.Time - t0; }
            Say($"backwards: 1 m/s after {back:0.0} s, after 3 s {d.Car.Speed:0.0} m/s");
        },
        ["corner"] = id =>
        {
            foreach (float v in new[] { 8f, 14f, 22f, 30f })
            {
                var d = new Drive(Make(id), new World(), speed: v); for (int i = 0; i < 50; i++) { Keep(d, v); d.Step(); }
                d.Car.Wheel = 1; float g = 0, lean = 0, first = 0, t0 = d.Time, over = 0, slip = 0, jerk = 0, was = 0;
                for (int i = 0; i < 250; i++) { Keep(d, v); d.Step(); g = MathF.Max(g, d.Pull.X); lean = MathF.Max(lean, d.Lean); jerk = MathF.Max(jerk, MathF.Abs(d.Pull.X - was)); was = d.Pull.X; float w = d.Turning.Y; over = MathF.Max(over, w); if (first == 0 && d.Pull.X > 0.5f) first = d.Time - t0; var o = d.Turned.Back * d.Speed; slip = MathF.Max(slip, MathF.Abs(MathF.Atan2(o.X, o.Z)) * 57.3f); }
                float end = d.Turning.Y; d.Car.Wheel = 0; float calm = 0; t0 = d.Time; for (int i = 0; i < 200; i++) { Keep(d, v); d.Step(); if (MathF.Abs(d.Turning.Y) > 0.03f) calm = d.Time - t0; }
                Say($"corner at {v * 3.6f:0} km/h, wheel full: {g:0.00} g, half a g after {first:0.00} s, radius {v / end:0} m, turns in {over / end:0.00} of its end rate, leans {lean:0.0}, jerk {jerk:0.000}, body slip {slip:0.0}; let go: straight after {calm:0.00} s");
            }
        },
        ["lane"] = id =>
        {
            foreach (float v in new[] { 14f, 22f, 30f })
            {
                var d = new Drive(Make(id), new World(), speed: v); float worst = 0, lean = 0, over = 0, t0 = 0, lost = 0;
                for (int i = 0; i < 400; i++)
                {
                    float goal = d.Time < 0.5f ? 0f : 3.5f, ahead = 4f + v * 0.85f, to = MathF.Atan2(goal - d.Origin.X, ahead) * 57.3f - d.Heading, b = d.Car.FrontZ - d.Car.RearZ;
                    d.Car.Wheel = Math.Clamp(MathF.Atan(2f * b * MathF.Sin(to / 57.3f) / ahead) * 57.3f / CarDrive.MostSteer(v, b), -1, 1);
                    Keep(d, v); d.Step(); worst = MathF.Max(worst, MathF.Abs(d.Pull.X)); lean = MathF.Max(lean, MathF.Abs(d.Lean)); over = MathF.Max(over, d.Origin.X - 3.5f); if (d.Time > 0.5f && MathF.Abs(d.Origin.X - 3.5f) > 0.2f) t0 = d.Time - 0.5f; var o = d.Turned.Back * d.Speed; lost = MathF.Max(lost, MathF.Abs(o.X / o.Z) * 57.3f);
                }
                Say($"lane change at {v * 3.6f:0} km/h: there after {t0:0.0} s, {over * 100:0} cm too far, {worst:0.00} g, leans {lean:0.0}, body slip {lost:0.0}");
            }
        },
        ["slalom"] = id =>
        {
            foreach (float v in new[] { 14f, 25f, 38f })
            {
                var d = new Drive(Make(id), new World(), speed: v); float lost = 0, lean = 0; int air = 0;
                for (int i = 0; i < 500; i++) { d.Car.Wheel = MathF.Sin(d.Time * 3.2f) > 0 ? 1 : -1; Keep(d, v); d.Step(); var o = d.Turned.Back * d.Speed; lost = MathF.Max(lost, MathF.Abs(MathF.Atan2(o.X, o.Z)) * 57.3f); lean = MathF.Max(lean, MathF.Abs(d.Lean)); if (d.Car.Touching < 4) air++; }
                Say($"wild left and right at {v * 3.6f:0} km/h: body slip {lost:0.0} degrees, leans {lean:0.0}, a wheel in the air {air / 5f:0}% of the time");
            }
        },
        ["kerb"] = id =>
        {
            foreach (float v in new[] { 1.5f, 5f, 14f })
                foreach (float angle in new[] { 0f, 0.5f })
                {
                    var d = new Drive(Make(id), new World { High = (x, z) => z > 8f ? 0.12f : 0f }, speed: v, turn: angle); float up = 0, tilt = 0, jolt = 0, air = 0;
                    for (int i = 0; i < 12f / v * 50 + 150; i++) { Keep(d, v); d.Step(); up = MathF.Max(up, d.Origin.Y); tilt = MathF.Max(tilt, MathF.Max(MathF.Abs(d.Nod), MathF.Abs(d.Lean))); jolt = MathF.Max(jolt, MathF.Abs(d.Pull.Y)); if (d.Car.Touching < 3) air += 0.02f; }
                    Say($"kerb of 12 cm at {v * 3.6f:0} km/h, {angle * 57.3f:0} degrees: rises {up * 100:0} cm, tilts {tilt:0.0}, jolt {jolt:0.0} g, in the air {air:0.00} s, ends at {d.Origin.Y * 100:0.0} cm, still {d.Car.Speed:0.0} m/s, off course {d.Heading - angle * 57.3f:0.0}");
                }
        },
        ["grass"] = id =>
        {
            var w = new World { Kind = (x, z) => x > 1.5f ? (0.6f, 0.09f) : (1f, 0f), High = (x, z) => x > 1.5f ? 0.006f * MathF.Sin(z * 5.1f) * MathF.Sin(x * 4.3f + z) : 0f };
            var d = new Drive(Make(id), w, speed: 20f, x: 0.9f); float lost = 0, jolt = 0; for (int i = 0; i < 300; i++) { Keep(d, 20f); d.Step(); var o = d.Turned.Back * d.Speed; lost = MathF.Max(lost, MathF.Abs(o.X / o.Z) * 57.3f); jolt = MathF.Max(jolt, MathF.Abs(d.Pull.Y)); }
            Say($"right wheels on grass at 72 km/h, hands still: off course {d.Heading:0.0} degrees after 6 s, body slip {lost:0.0}, jolt {jolt:0.00} g");
            d = new Drive(Make(id), new World { Kind = (x, z) => (0.6f, 0.09f), High = (x, z) => 0.006f * MathF.Sin(z * 5.1f) * MathF.Sin(x * 4.3f + z) }, speed: 14f); d.Car.Wheel = 1; float g = 0; lost = 0;
            for (int i = 0; i < 200; i++) { Keep(d, 14f); d.Step(); if (i >= 100) g += d.Turning.Y * d.Car.Speed / 981f; var o = d.Turned.Back * d.Speed; lost = MathF.Max(lost, MathF.Abs(MathF.Atan2(o.X, o.Z)) * 57.3f); }
            Say($"full wheel on grass at 50 km/h: {g:0.00} g, body slip {lost:0.0}");
            d.Car.Wheel = 0; d.Car.Gas = 1; for (int i = 0; i < 500; i++) d.Step(); Say($"grass, full gas for 10 s: {d.Car.Speed * 3.6f:0} km/h");
        },
        ["flyover"] = id =>
        {
            float H(float x, float z) { float t = Math.Clamp((z - 20f) / 60f, 0f, 1f), u = Math.Clamp((z - 140f) / 60f, 0f, 1f); return 5.8f * (t * t * (3 - 2 * t) - u * u * (3 - 2 * u)); }
            foreach (float v in new[] { 14f, 28f, 38f })
            {
                var d = new Drive(Make(id), new World { High = H }, speed: v); float air = 0, light = 9, heavy = 0, low = 9; while (d.Place.Z < 230f && d.Time < 40f) { Keep(d, v); d.Step(); if (d.Car.Touching == 0) air += 0.02f; float p = d.Pull.Y + 1f; light = MathF.Min(light, p); heavy = MathF.Max(heavy, p); low = MathF.Min(low, d.Origin.Y - H(d.Origin.X, d.Origin.Z)); }
                Say($"flyover at {v * 3.6f:0} km/h: weight between {light:0.00} and {heavy:0.00}, in the air {air:0.00} s, lowest {low * 100:0.0} cm beside the road");
            }
        },
        ["drop"] = id =>
        {
            var d = new Drive(Make(id), new World()); d.Place += new Vec(0, 1.0f, 0); float low = 9, high = 0; for (int i = 0; i < 300; i++) { d.Step(); low = MathF.Min(low, d.Origin.Y); if (d.Time > 0.7f) high = MathF.Max(high, d.Origin.Y); }
            Say($"dropped from a metre: sinks {-low * 100:0.0} cm, bounces back to {high * 100:0.0} cm, ends at {d.Origin.Y * 1000:0.0} mm");
            d = new Drive(Make(id), new World()); d.Turned = Turn.About(new Vec(0, 0, 1), 0.6f); d.Place += new Vec(0, 0.9f, 0); for (int i = 0; i < 300; i++) d.Step(); Say($"dropped tilted by 34 degrees: ends leaning {d.Lean:0.0}, {d.Origin.Y * 100:0.0} cm");
        },
    };

    static void Keep(Drive d, float v) { float gap = v - d.Car.Speed; d.Car.Gas = Math.Clamp(0.25f + gap * 0.6f, 0f, 1f); d.Car.Brake = Math.Clamp(-gap * 0.3f - 0.4f, 0f, 1f); if (d.Car.Gas <= 0.001f) d.Car.Gas = 0; }
    static void Say(string s) => Console.WriteLine("  " + s);

    static void Main(string[] a)
    {
        string path = a.Length > 0 ? a[0] : "../../../Assets/_Friendvale/Art/Cars/Resources/Cars/kinds.json"; dir = Path.GetDirectoryName(path);
        kinds = JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("kinds").EnumerateArray().ToArray();
        var which = a.Skip(1).Where(tests.ContainsKey).ToArray(); var cars = a.Skip(1).Where(x => !tests.ContainsKey(x)).ToArray();
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string id in cars.Length > 0 ? cars : new[] { "sedan" }) { Console.WriteLine(id); foreach (string t in which.Length > 0 ? which : tests.Keys.ToArray()) tests[t](id); }
    }
}
