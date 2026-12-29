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
        w.Write(town.blocks.Count * 2 + town.plots.Count);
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
        foreach (var b in town.blocks.Values) { Put(b.streets, b.origin, "streets"); Put(b.near, b.origin, "near"); near += (b.streets.tri.Count + b.near.tri.Count) / 3; far += (b.streets.tri.Count + b.far.tri.Count) / 3; }
        foreach (var p in town.plots) { Put(p.near, p.origin, "plot" + p.data.id); near += p.near.tri.Count / 3; far += p.far.tri.Count / 3; }
        w.Write(town.plants.Count);
        foreach (var p in town.plants) { w.Write(p.kind); w.Write(p.at.x); w.Write(p.at.y); w.Write(p.at.z); w.Write(p.yaw); w.Write(p.size); }
        Console.WriteLine($"{town.blocks.Count} blocks, {town.plots.Count} plots, {town.plants.Count} plants; triangles: all near {near}, all far {far}");
        Console.WriteLine($"street triangles {town.blocks.Values.Sum(b => b.streets.tri.Count) / 3}; biggest plot {town.plots.Max(p => p.near.tri.Count) / 3} near, {town.plots.Max(p => p.far.tri.Count) / 3} far");
    }
}
