// Builds the town exactly as the game does, without Unity, and writes it out for tools/art/town_preview.py.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Friendvale.EditorTools;
using Friendvale.World.Map;

static class Program
{
    static void Main(string[] args)
    {
        string root = args[0], outFile = args[1];
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(root + "/Assets/_Friendvale/Data/World/map.json"), new JsonSerializerOptions { IncludeFields = true });
        MapLayout.Use(map);
        foreach (var p in MapLayout.Validate(map)) Console.WriteLine("PROBLEM " + p);
        var lib = ModelLibrary.Load(File.ReadAllBytes(root + "/Assets/_Friendvale/Art/Building/models.bytes"));
        var town = new TownBuilder(map, lib);
        town.Build();
        using var w = new BinaryWriter(File.Create(outFile));
        w.Write(town.blocks.Count * 3 + town.plots.Count + 1);
        int near = 0, far = 0;
        void Put(MeshBatch b, UnityEngine.Vector3 o, string name)
        {
            w.Write(name); w.Write(o.x); w.Write(o.y); w.Write(o.z); w.Write(b.pos.Count); w.Write(b.tri.Count);
            foreach (var p in b.pos) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
            foreach (var p in b.nrm) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
            foreach (var p in b.uv) { w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(p.w); }
            foreach (var c in b.col) { w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(c.a); }
            foreach (var t in b.tri) w.Write(t);
        }
        float thin = args.Length > 3 ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 0f;   // draw the far versions without parts under this size
        MeshBatch Far(MeshBatch far, MeshBatch usual) { if (thin <= 0f) return usual; var m = new MeshBatch(); m.AddWithout(far, default, thin); return m; }
        foreach (var b in town.blocks.Values) { Put(b.streets, b.origin, "streets"); Put(Far(b.far, b.near), b.origin, "near"); Put(b.loose, b.origin, "loose"); near += (b.streets.tri.Count + b.near.tri.Count) / 3; far += (b.streets.tri.Count + b.far.tri.Count) / 3; }
        foreach (var p in town.plots) { Put(Far(p.far, p.near), p.origin, "plot" + p.data.id); near += p.near.tri.Count / 3; far += p.far.tri.Count / 3; }
        var hung = new MeshBatch();
        foreach (var l in town.wires)
            for (int i = 0; i < 10; i++)
            {
                UnityEngine.Vector3 At(float t) => UnityEngine.Vector3.Lerp(l.a, l.b, t) + UnityEngine.Vector3.up * (-4f * l.sag * t * (1f - t));
                UnityEngine.Vector3 p = At(i / 10f), q = At((i + 1) / 10f), up = UnityEngine.Vector3.up * 0.014f, x = UnityEngine.Vector3.Cross(q - p, UnityEngine.Vector3.up).normalized * 0.014f;
                var dark = new UnityEngine.Color32(40, 40, 44, 255);
                hung.Quad(p - up, q - up, q + up, p + up, x, Surface.Metal, dark); hung.Quad(p - x, q - x, q + x, p + x, UnityEngine.Vector3.up, Surface.Metal, dark);
            }
        Put(hung, default, "wires");
        foreach (float least in new[] { 0f, 0.2f, 0.5f, 1f, 2f, 4f })
        {
            int left = 0; foreach (var p in town.plots) { var m = new MeshBatch(); m.AddWithout(p.far, default, least); left += m.tri.Count / 3; }
            int st = 0; foreach (var b in town.blocks.Values) { var m = new MeshBatch(); m.AddWithout(b.far, default, least); st += m.tri.Count / 3; }
            Console.WriteLine($"without parts under {least} m2: plots {left}, street pieces {st}");
        }
        if (args.Length > 2) // what each piece holds, to weigh views without Unity
        {
            using var csv = new StreamWriter(args[2]);
            void Row(string name, UnityEngine.Vector3 o, params MeshBatch[] parts)
            {
                var all = parts.SelectMany(b => b.pos).ToArray();
                if (all.Length == 0) return;
                csv.WriteLine(string.Join(",", new object[] { name, all.Min(q => q.x) + o.x, all.Min(q => q.y) + o.y, all.Min(q => q.z) + o.z, all.Max(q => q.x) + o.x, all.Max(q => q.y) + o.y, all.Max(q => q.z) + o.z }
                    .Concat(parts.Select(b => (object)(b.tri.Count / 3))).Select(v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture))));
            }
            foreach (var b in town.blocks) Row($"block {b.Key.Item1} {b.Key.Item2}", b.Value.origin, b.Value.streets, b.Value.near, b.Value.far);
            foreach (var p in town.plots) Row("plot " + p.data.id + " " + p.data.building, p.origin, p.near, p.far);
        }
        // The ground's own maps as the town's lawns would have them, with the marks of all that stands there.
        foreach (var p in town.plants)
        {
            bool low = p.kind == "flowers" || p.kind == "fern", bush = low || p.kind == "shrub" || p.kind == "bush";
            if (bush) town.feet.Bush(p.at.x, p.at.z, (low ? 0.22f : 0.45f) * p.size, low);
            else town.feet.Tree(p.at.x, p.at.z, (p.kind == "oak" ? 0.34f : p.kind == "birch" || p.kind == "apple" ? 0.15f : 0.25f) * p.size);
        }
        if (args.Length > 4)
        {
            using var g = new BinaryWriter(File.Create(args[4]));
            int side = (int)MapLayout.CellSize; var lawn = new UnityEngine.Color32[side * side];
            for (int i = 0; i < lawn.Length; i++) lawn[i] = new UnityEngine.Color32(255, 0, 0, 128);
            for (int z = 6; z < 11; z++) for (int x = 5; x < 10; x++)
            {
                for (int i = 0; i < lawn.Length; i++)
                {
                    bool worn = town.Worn(x * side + i % side + 0.5f, z * side + i / side + 0.5f, out float rough, out float dry);
                    lawn[i] = new UnityEngine.Color32((byte)(255 * (1f - rough)), 0, 0, (byte)(128 + 127 * dry));
                }
                var m = town.feet.Stamp(lawn, side, x, z, out int across);
                g.Write(x); g.Write(z); g.Write(across);
                foreach (var c in m) { g.Write(c.r); g.Write(c.g); g.Write(c.b); g.Write(c.a); }
            }
        }
        w.Write(town.plants.Count);
        foreach (var p in town.plants) { w.Write(p.kind); w.Write(p.at.x); w.Write(p.at.y); w.Write(p.at.z); w.Write(p.yaw); w.Write(p.size); }
        Console.WriteLine($"{town.blocks.Count} blocks, {town.plots.Count} plots, {town.plants.Count} plants; triangles: all near {near}, all far {far}");
        Console.WriteLine($"street triangles {town.blocks.Values.Sum(b => b.streets.tri.Count) / 3}; biggest plot {town.plots.Max(p => p.near.tri.Count) / 3} near, {town.plots.Max(p => p.far.tri.Count) / 3} far");
    }
}
