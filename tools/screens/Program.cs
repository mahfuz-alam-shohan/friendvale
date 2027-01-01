// Draws the game's own screens as pictures without Unity: the same code, the same sheet, colours mixed by light as on the phone.
// usage: dotnet run -- <repo> <folder with raw pictures> <out folder>      (tools/screens/draw.py does all of it)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Friendvale;
using Friendvale.EditorTools;
using Friendvale.World.Map;
using UnityEngine;

static class Program
{
    sealed class Picture
    {
        public int W, H; public float[] R, G, B, A;
        public static Picture Raw(string file, int channels)
        {
            var d = File.ReadAllBytes(file); int w = BitConverter.ToInt32(d, 0), h = BitConverter.ToInt32(d, 4);
            var p = new Picture { W = w, H = h, R = new float[w * h], G = new float[w * h], B = new float[w * h], A = new float[w * h] };
            for (int i = 0; i < w * h; i++) { p.R[i] = Lin(d[8 + i * channels]); p.G[i] = Lin(d[9 + i * channels]); p.B[i] = Lin(d[10 + i * channels]); p.A[i] = channels == 4 ? d[11 + i * channels] / 255f : 1f; }
            return p;
        }
        public void Sample(float u, float v, float[] o)
        {
            float x = Math.Clamp(u * W - .5f, 0, W - 1.001f), y = Math.Clamp((1 - v) * H - .5f, 0, H - 1.001f); int i = (int)x, j = (int)y; float fx = x - i, fy = y - j; int a = j * W + i;
            float M(float[] t) => (t[a] * (1 - fx) + t[a + 1] * fx) * (1 - fy) + (t[a + W] * (1 - fx) + t[a + W + 1] * fx) * fy;
            o[0] = M(R); o[1] = M(G); o[2] = M(B); o[3] = M(A);
        }
    }
    static float Lin(byte b) { float c = b / 255f; return c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f); }
    static byte Back(float c) { c = Math.Clamp(c, 0, 1); return (byte)(255 * (c <= .0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - .055f) + .5f); }

    sealed class Fake : IGame, ITogether, IWorkshop
    {
        public float Loaded { get; set; } = .62f; public void Go(View v) { LastView = v; } public View LastView; public bool ViewReady => true; public void MakeRoom(float s) { }
        public string PlayerName { get; set; } = "Mahfuz"; public void AskName() { }
        public int[] Picked = { 2, 3, 5 };
        public int Choices(int k) => Things[k].Length; public int Chosen(int k) => Picked[k]; public void Choose(int k, int w) => Picked[k] = w;
        public string[][] Things; public Dictionary<string, float[]> Spots;
        public bool ClothesPicture(int k, int w, out float a, out float b, out float c, out float d) { a = b = c = d = 0; if (!Spots.TryGetValue(Things[k][w], out var s)) return false; a = s[0]; b = s[1]; c = s[2]; d = s[3]; return true; }
        public int Tongue { get => Language.Now; set => Language.Now = value; } public int Quality { get; set; } = 1; public int Frames { get; set; } = 30; public float LookSpeed { get; set; } = .5f; public float Loudness { get; set; } = .8f; public float MusicLoudness { get; set; } = .65f;
        public float Health { get; set; } = 1f; public float SinceHurt { get; set; } = 1000f; public float Faint { get; set; }
        public MapData Map { get; set; } public Vector3 Player { get; set; } = new Vector3(1024, 987, 0);
        public float CameraFar { get; set; } = .5f; public bool Walking { get; set; } = true; public Vector2 StickCentre => new Vector2(430, 280); public Vector2 StickMove { get; set; } = new Vector2(.1f, .85f); public bool HitHeld => false; public bool JumpHeld { get; set; } public bool Crouching { get; set; }
        public IWorkshop Workshop => this; public string Name => "Aldren"; public float[] Bad = { .8f, .62f, .5f, .3f, .55f }; public float Hurt(int i) => Bad[i]; public float Work { get; set; } = 1f; public void Repair() { }
        public string[] Paints = "#7A1218 #C4391C #E0A21B #2E5A3C #1E6470 #1A2D4E #2F6DB5 #7E9DB4 #54101B #5B3A29 #B79C78 #E6E4DD #B9BDC0 #6E7479 #44494E #131416 #6B5B8C #D98A9A #8FA35A #F2EFE6".Split(' '); public int Colours => Paints.Length; public Color32 Colour(int i) { var c = Convert.ToInt32(Paints[i].Substring(1), 16); return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255); }
        public int ColourNow { get; set; } public int FinishNow { get; set; } public int Rims => 6; public int RimNow { get; set; }
        public ITogether Together => this; public bool Open { get; set; } public Company State { get; set; } = Company.Alone; public string Why { get; set; } = ""; public string News { get; set; } = ""; public bool Away(int i) => i == Gone; public int Gone = -1; public string Code => "KR7M4D"; public bool Owner { get; set; } = true; public bool Locked { get; set; }
        public (string, Vector3, Vector2)[] Friends = { ("Amina", new Vector3(1025.7f, 1.8f, 990.2f), new Vector2(1460, 1080 - 480)), ("Daniel", new Vector3(1022.4f, 1.9f, 991.5f), new Vector2(1000, 1080 - 468)), ("Lucy", new Vector3(1025.3f, 1.8f, 994.5f), new Vector2(1328, 1080 - 493)), ("Omar", new Vector3(612, 1.8f, 712), new Vector2(-9, -9)) };
        public int Count => Friends.Length; public string NameOf(int i) => Friends[i].Item1; public Vector3 HeadOf(int i) => Friends[i].Item2; public void Make() { } public void Again() { } public bool Join(string c) { Joined = c; return true; } public string Joined; public void Leave() { } public void Lock(bool on) => Locked = on; public void Remove(int i) { } public int Blocked { get; set; } public void Block(int i) => Blocked++; public void Unblock() => Blocked = 0; public void Delete() { }
        public bool OnScreen(Vector3 p, out Vector2 at) { at = Friends.First(f => f.Item2.x == p.x).Item3; return at.x > 0; } public void Send(string t) { } public string Page = ""; public void OpenPage(string p) => Page = p;
    }

    static Pen now; static int nowW, nowH;
    static float[] shapes; static int sw, sh;
    static float Shape(float u, float v) { float x = Math.Clamp(u * sw - .5f, 0, sw - 1.001f), y = Math.Clamp((1 - v) * sh - .5f, 0, sh - 1.001f); int i = (int)x, j = (int)y; float fx = x - i, fy = y - j; int a = j * sw + i; return (shapes[a] * (1 - fx) + shapes[a + 1] * fx) * (1 - fy) + (shapes[a + sw] * (1 - fx) + shapes[a + sw + 1] * fx) * fy; }

    static void Print(Pen pen, Picture under, int W, int H, Dictionary<Ink, Picture> inks, string file)
    {
        var f = new float[W * H * 3]; var o = new float[4];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { under.Sample((x + .5f) / W, 1 - (y + .5f) / H, o); int i = (y * W + x) * 3; f[i] = o[0]; f[i + 1] = o[1]; f[i + 2] = o[2]; }
        double painted = 0;
        for (int p = 0; p < pen.PartCount; p++)
        {
            var part = pen.Parts[p];
            for (int t = part.From; t < part.From + part.Count; t += 3)
            {
                int ia = pen.Triangles[t], ib = pen.Triangles[t + 1], ic = pen.Triangles[t + 2]; Vector3 a = pen.Places[ia], b = pen.Places[ib], c = pen.Places[ic]; float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (area < 0) { (ib, ic) = (ic, ib); (b, c) = (c, b); area = -area; }
                // A pixel on a shared edge belongs to one of the two, as on a real graphics chip.
                bool Mine(Vector3 p, Vector3 q) => q.y < p.y || q.y == p.y && q.x < p.x; bool ma = Mine(b, c), mb = Mine(c, a), mc = Mine(a, b); if (Math.Abs(area) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.x, Math.Min(b.x, c.x)) - .5f)), x1 = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(a.x, Math.Max(b.x, c.x)))), y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.y, Math.Min(b.y, c.y)) - .5f)), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(a.y, Math.Max(b.y, c.y))));
                Vector4 sa = pen.Spots[ia], sb = pen.Spots[ib], sc = pen.Spots[ic]; Color32 ca = pen.Colours[ia], cb = pen.Colours[ib], cc = pen.Colours[ic];
                float ux = ((sb.x - sa.x) * (c.y - a.y) - (sc.x - sa.x) * (b.y - a.y)) / area, uy = ((sc.x - sa.x) * (b.x - a.x) - (sb.x - sa.x) * (c.x - a.x)) / area, vx = ((sb.y - sa.y) * (c.y - a.y) - (sc.y - sa.y) * (b.y - a.y)) / area, vy = ((sc.y - sa.y) * (b.x - a.x) - (sb.y - sa.y) * (c.x - a.x)) / area;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, py = y + .5f, w1 = ((px - a.x) * (c.y - a.y) - (py - a.y) * (c.x - a.x)) / area, w2 = ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x)) / area, w0 = 1 - w1 - w2; if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f || w0 < 1e-5f && !ma || w1 < 1e-5f && !mb || w2 < 1e-5f && !mc) continue;
                    painted++;
                    float al = (ca.a * w0 + cb.a * w1 + cc.a * w2) / 255f, r = Lin(ca.r) * w0 + Lin(cb.r) * w1 + Lin(cc.r) * w2, g = Lin(ca.g) * w0 + Lin(cb.g) * w1 + Lin(cc.g) * w2, bl = Lin(ca.b) * w0 + Lin(cb.b) * w1 + Lin(cc.b) * w2, u = sa.x * w0 + sb.x * w1 + sc.x * w2, v = sa.y * w0 + sb.y * w1 + sc.y * w2;
                    if (part.Ink == Ink.Shapes) { float d = Shape(u, v), e = Math.Max(1e-4f, Math.Abs(Shape(u + ux, v + vx) - d) + Math.Abs(Shape(u + uy, v + vy) - d)); al *= Math.Clamp((d - .5f + sa.z) / e + .5f, 0, 1); }
                    else { inks[part.Ink].Sample(u, v, o); r *= o[0]; g *= o[1]; bl *= o[2]; al *= o[3]; }
                    int i = ((H - 1 - y) * W + x) * 3; f[i] += (r - f[i]) * al; f[i + 1] += (g - f[i + 1]) * al; f[i + 2] += (bl - f[i + 2]) * al;
                }
            }
        }
        using var s = new BinaryWriter(File.Create(file)); s.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {W} {H} 255\n")); var bytes = new byte[W * H * 3]; for (int i = 0; i < f.Length; i++) bytes[i] = Back(f[i]); s.Write(bytes);
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(file),-14} drawings {pen.PartCount}  corners {pen.Corners}  triangles {pen.Indices / 3}  covers {painted / (W * H):0.00} of the screen");
    }

    static void Main(string[] a)
    {
        string repo = a[0], raw = a[1], outDir = a[2]; Directory.CreateDirectory(outDir); var how = new JsonSerializerOptions { IncludeFields = true };
        var art = repo + "/Assets/_Friendvale/Art/Screens/Resources/Screens/";
        var sheet = JsonSerializer.Deserialize<Sheet>(File.ReadAllText(art + "sheet.json"), how); var bytes = File.ReadAllBytes(raw + "/sheet.raw"); sw = sheet.w; sh = sheet.h; shapes = bytes.Select(b => b / 255f).ToArray();
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(repo + "/Assets/_Friendvale/Data/World/map.json"), how); MapLayout.Use(map);
        var clock = System.Diagnostics.Stopwatch.StartNew(); var plots = map.villages.Where(v => v.built).SelectMany(v => VillagePlanner.Plots(map, v)).ToList(); var painted = MapPainter.Make(map, plots, 4096); Console.WriteLine($"map picture {clock.ElapsedMilliseconds} ms");
        string mapFile = Path.GetTempFileName(); using (var s = new BinaryWriter(File.Create(mapFile))) { s.Write(4096); s.Write(4096); s.Write(painted); }
        var inks = new Dictionary<Ink, Picture> { [Ink.Map] = Picture.Raw(mapFile, 3), [Ink.Start] = Picture.Raw(raw + "/start.raw", 3), [Ink.Clothes] = Picture.Raw(raw + "/clothes.raw", 4), [Ink.Rims] = File.Exists(raw + "/rims.raw") ? Picture.Raw(raw + "/rims.raw", 4) : null };
        var clothes = JsonDocument.Parse(File.ReadAllText(art + "clothes.json")).RootElement; var spots = clothes.GetProperty("pictures").EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString(), e => new[] { e.GetProperty("u0").GetSingle(), e.GetProperty("v0").GetSingle(), e.GetProperty("u1").GetSingle(), e.GetProperty("v1").GetSingle() });
        var game = new Fake { Map = map, Spots = spots, Things = new[] { new[] { "m01", "m02", "m03", "m04", "f01", "f02", "f03", "f04" }, "denim_jacket_m cream_sweater_m blue_shirt_m track_jacket_m red_henley_m hoodie_m blazer_m striped_polo_m".Split(' '), "light_jeans_m brown_trousers_m dark_trousers_m blue_jeans_m indigo_jeans_m khaki_shorts_m chinos_m".Split(' ') } };
        var credits = File.ReadAllLines(art + "credits.txt");
        var only = a.Skip(3).ToHashSet();
        // "bn" among the names: the same screens in Bangla, as <name>-bn.
        Language.Learn(File.ReadAllText(art + "words_bn.txt")); string ending = ""; if (only.Remove("bn")) { Language.Now = Language.Bangla; ending = "-bn"; }
        void Shot(string name, string under, Action<Show, Hand> set, int W = 1604, int H = 720)     // the test phone (NIC-LX2)
        {
            if (only.Count > 0 && !only.Contains(name)) return;
            var pen = now = new Pen(sheet); nowW = W; nowH = H; var hand = new Hand(); var show = new Show(pen, hand, game) { CreditLines = credits }; pen.Begin(W, H); set(show, hand); hand.Begin(.03f); pen.Begin(W, H); show.Draw(.03f); Print(pen, Picture.Raw(raw + "/" + under + ".raw", 3), W, H, inks, outDir + "/" + name + ending + ".ppm");
        }
        void Finger(Hand h, float x, float y, bool began, bool ended) { h.Count = 1; h.Fingers[0] = new Hand.Finger { Id = 1, At = new Vector2(x, y), From = new Vector2(x, y), Began = began, Ended = ended, Owner = began ? 0 : h.Fingers[0].Owner }; }
        void Step(Show s, float t) { now.Begin(nowW, nowH); s.Draw(t); }
        Shot("start", "start", (s, h) => { s.Jump(Show.Page.Start); for (int i = 0; i < 60; i++) Step(s, .02f); });
        Shot("menu", "menu", (s, h) => s.Jump(Show.Page.Menu)); Shot("menu-noon", "noon", (s, h) => s.Jump(Show.Page.Menu)); Shot("menu-night", "night", (s, h) => s.Jump(Show.Page.Menu)); Shot("menu-wide16-9", "menu", (s, h) => s.Jump(Show.Page.Menu), 1920, 1080); Shot("menu-tablet", "menu", (s, h) => s.Jump(Show.Page.Menu), 2048, 1536);
        game.Open = true; Shot("play", "play", (s, h) => s.Jump(Show.Page.Play)); game.Health = .3f; game.SinceHurt = .4f; Shot("play-hurt", "play", (s, h) => { s.Jump(Show.Page.Play); game.Health = .62f; Step(s, .02f); game.Health = .3f; Step(s, .3f); }); game.Health = 1f; game.SinceHurt = 99f; game.Open = false; Shot("play-alone", "play", (s, h) => s.Jump(Show.Page.Play));
        game.Open = true; Shot("map", "play", (s, h) => { s.Jump(Show.Page.Play); Press(s, h, 300, 170); }); game.Player = new Vector3(850, 905, 0); Shot("map-whole", "play", (s, h) => { s.Jump(Show.Page.Play); Press(s, h, 300, 170); }); game.Player = new Vector3(1024, 987, 0);
        void Press(Show s, Hand h, float x, float y) { h.Begin(.03f); Finger(h, x, y, true, false); Step(s, .03f); Finger(h, x, y, false, true); Step(s, .03f); h.Count = 0; for (int i = 0; i < 40; i++) { h.Begin(.03f); Step(s, .03f); } }
        Shot("join-open", "join", (s, h) => { s.Jump(Show.Page.Menu, Show.Paper.Join); foreach (int k in new[] { 7, 13, 25, 9 }) Press(s, h, 176 + k % 7 * 150 + 68, 560 + k / 7 * 128); });
        game.Open = false; Shot("join", "join", (s, h) => { s.Jump(Show.Page.Menu, Show.Paper.Join); foreach (int k in new[] { 7, 13 }) Press(s, h, 176 + k % 7 * 150 + 68, 560 + k / 7 * 128); }); Shot("friends", "play", (s, h) => s.Jump(Show.Page.Play, Show.Paper.Friends));
        game.Open = true; game.State = Company.Here; Shot("friends-open", "play", (s, h) => s.Jump(Show.Page.Play, Show.Paper.Friends));
        Shot("friends-choices", "play", (s, h) => { s.Jump(Show.Page.Play, Show.Paper.Friends); game.Blocked = 2; Press(s, h, 300, 630); Press(s, h, 300, 970); }); game.Owner = false; Shot("friends-guest", "play", (s, h) => { s.Jump(Show.Page.Play, Show.Paper.Friends); Press(s, h, 300, 630); }); game.Owner = true; game.Blocked = 0;
        game.State = Company.Alone; Shot("friends-alone", "play", (s, h) => s.Jump(Show.Page.Play, Show.Paper.Friends)); game.Open = false;
        game.Open = true; game.Gone = 2;
        foreach (var (name, news) in new[] { ("online-came", "Amina is here"), ("online-dropped", "The internet dropped. Coming back...") })
        { game.News = Language.Say(news); Shot(name, "play", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 20; i++) Step(s, .03f); }); }
        game.News = ""; game.Open = true; game.State = Company.Here; Shot("online-friend-away", "play", (s, h) => s.Jump(Show.Page.Play, Show.Paper.Friends)); game.Gone = -1;
        foreach (var (name, why) in new[] { ("online-no-internet", "Your phone has no internet"), ("online-slow", "Slow internet. Still trying...") })
        {
            Shot(name, "join", (s, h) => { game.State = Company.Alone; game.Why = Language.Say(why); s.Jump(Show.Page.Menu, Show.Paper.Join); foreach (int k in new[] { 7, 13, 25, 9, 3, 12 }) Press(s, h, 176 + k % 7 * 150 + 68, 560 + k / 7 * 128); game.State = why[0] == 'Y' ? Company.CantReach : Company.Joining; Step(s, .03f); });
        }
        game.Why = ""; game.State = Company.Alone; game.Open = false;
        Shot("clothes", "clothesbg", (s, h) => s.Jump(Show.Page.Menu, Show.Paper.Clothes)); Shot("faces", "clothesbg", (s, h) => { s.Jump(Show.Page.Menu, Show.Paper.Clothes); Press(s, h, 220, 250); }); Shot("trousers", "clothesbg", (s, h) => { s.Jump(Show.Page.Menu, Show.Paper.Clothes); Press(s, h, 620, 250); });
        for (int k = 0; k < 4; k++) { int t = k; Shot("garage-" + t, "garage" + (t == 3 ? "-hurt" : ""), (s, h) => { s.Jump(Show.Page.Garage); Press(s, h, 176 + new[] { 60, 260, 440, 640 }[t], 250); }); }
        Shot("settings", "join", (s, h) => s.Jump(Show.Page.Menu, Show.Paper.Settings)); Shot("credits", "join", (s, h) => s.Jump(Show.Page.Menu, Show.Paper.Credits));
        Wheel.Driving = true; Wheel.HasHorn = true; Wheel.CanGetOut = true; Wheel.Speed = 11.7f; Deed.Fuel = .62f; Shot("drive", "drive", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 20; i++) Step(s, .03f); }); 
        Deed.Fuel = .08f; Deed.Offer("pump", "Fill it up"); Shot("drive-fill", "drive", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 20; i++) Step(s, .03f); }); Deed.Fuel = .55f; Deed.Offer("wash", "Washing", .4f); Shot("drive-wash", "drive", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 20; i++) Step(s, .03f); }); Deed.Nothing(); Deed.Fuel = -1f;
        // Coming to the places for cars: what to do next, and where they are.
        var was = game.Player;
        foreach (var (name, icon, hint, at) in new[] { ("drive-hint-petrol", "pump", "Park in the bay beside a pump", new Vector3(905, 862, 90)), ("drive-hint-wash", "wash", "Line up with the door at the side", new Vector3(1120, 868, 90)), ("drive-hint-garage", "wrench", "Drive onto the lift", new Vector3(1165, 905, 0)) })
        { Deed.Fuel = .4f; Deed.Tell(icon, hint); game.Player = at; Shot(name, "drive", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 40; i++) Step(s, .03f); }); }
        Deed.Nothing(); Deed.Fuel = -1f; Wheel.Driving = false; game.Player = new Vector3(1070, 905, 30); Shot("map-places", "play", (s, h) => { s.Jump(Show.Page.Play); Press(s, h, 300, 170); }); game.Player = was;
        Wheel.Driving = false; Deed.Offer("hose", "Take the washer"); Shot("play-deed", "play", (s, h) => s.Jump(Show.Page.Play)); Deed.Nothing(); Wheel.CanGetIn = true; Shot("beside-car", "play", (s, h) => s.Jump(Show.Page.Play)); Wheel.CanRide = true; Shot("beside-car-friends", "play", (s, h) => s.Jump(Show.Page.Play)); Wheel.CanGetIn = Wheel.CanRide = false;
        Wheel.Driving = Wheel.Passenger = Wheel.CanGetOut = true; Wheel.Speed = 0f; Shot("ride-along", "drive", (s, h) => { s.Jump(Show.Page.Play); for (int i = 0; i < 20; i++) Step(s, .03f); }); Wheel.Driving = Wheel.Passenger = false;
        Wheel.CanGetIn = false; Shot("buttons-walking", "menu", (s, h) => s.Jump(Show.Page.Buttons)); Shot("buttons-driving", "menu", (s, h) => { s.Jump(Show.Page.Buttons); now.Begin(nowW, nowH); Step(s, .03f); Press(s, h, 760, 75); });
        Captions.Add("Amazing! I walk past it every single day.", false); Shot("captions-en", "play", (s, h) => s.Jump(Show.Page.Play)); Captions.Clear();
        Captions.Add("সাতটা অ্যালার্ম বন্ধ করতে করতে এত টায়ার্ড হয়ে গেলাম... যে আবার ঘুমিয়ে পড়লাম।", true); Shot("captions-bn", "play", (s, h) => s.Jump(Show.Page.Play)); Captions.Clear();
        // The words of a film (rows "seconds;0 or 1;words") as the game writes them, over black and over white, to be laid over its pictures.
        if (only.Contains("words"))
            foreach (var row in File.ReadAllLines(raw + "/words.txt"))
            {
                var p = row.Split(new[] { ';' }, 3); var pen = now = new Pen(sheet); var show = new Show(pen, new Hand(), game);
                Captions.Clear(); Captions.Add(p[2], p[1] == "1"); pen.Begin(1280, 720); show.DrawCaptions();
                foreach (var under in new[] { "black", "white" }) Print(pen, Picture.Raw(raw + "/" + under + ".raw", 3), 1280, 720, inks, $"{outDir}/words-{p[0]}-{under}.ppm");
            }
        Captions.Clear();
        // The way from the start picture to the menu, over the film's single pictures (raw/film/0000.raw ... from EveningPictures.Film), 30 a second.
        if (only.Contains("glide"))
        {
            var pen = now = new Pen(sheet); var hand = new Hand(); game.Loaded = 1f; var show = new Show(pen, hand, game) { CreditLines = credits }; Directory.CreateDirectory(outDir + "/glide");
            var frames = Directory.GetFiles(raw + "/film", "*.raw").OrderBy(f => f).ToArray(); int k = 0, n = 0;
            while (k < frames.Length)
            {
                var under = Picture.Raw(frames[k], 3); nowW = under.W; nowH = under.H; Step(show, 1f / 30f); if (show.On != Show.Page.Start) k++;
                Print(pen, under, nowW, nowH, inks, $"{outDir}/glide/{n++:0000}.ppm");
            }
        }
        Shot("wipe", "menu", (s, h) => { s.Jump(Show.Page.Menu); h.Begin(.03f); Finger(h, 300, 950, true, false); Step(s, .03f); Finger(h, 300, 950, false, true); Step(s, .03f); h.Count = 0; for (int i = 0; i < 4; i++) Step(s, .03f); });
    }
}

namespace UnityEngine { static class PlayerPrefs { public static string GetString(string k, string d) => d; public static void SetString(string k, string v) { } public static void Save() { } } }
