// Crashes a car without Unity, with the game's own sums, and writes the bent car for tools/cars/hurt/see.py to draw.
// usage: hurt <folder of cars> <car> <out file> <crash>...      a crash: x,y,z,dx,dy,dz,speed,wide,luck
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Friendvale.Cars;
using UnityEngine;

static class Program
{
    static void Main(string[] a)
    {
        var d = File.ReadAllBytes($"{a[0]}/{a[1]}.bytes");
        var marks = File.ReadAllBytes($"{a[0]}/{a[1]}_sheets.bytes");
        float N(int i) => BitConverter.ToSingle(d, 12 + i * 4);
        var axles = new Vector4(N(0), N(1), N(2), N(3));
        Vector3 lo = new Vector3(N(9), N(10), N(11)), hi = new Vector3(N(12), N(13), N(14));
        var hurt = new CarHurt();
        foreach (var c in a.Skip(3))
        {
            var v = c.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            var off = hurt.Take(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]), v[6], v[7], (hi - lo) * 0.5f, axles, v[8]);
            Console.WriteLine($"crash at {v[6]} m/s: off {string.Join(",", off)}, engine {hurt.engine:0.00}, deep {hurt.dents.Max(q => q.deep):0.00}, body {hurt.Part(0):0.00} glass {hurt.Part(1):0.00} tyres {hurt.Part(2):0.00} lights {hurt.Part(4):0.00}");
        }
        var file = new CarFile(a[1], d, marks, File.ReadAllBytes($"{a[0]}/bay.bytes"), axles, lo, hi);
        using var f = new BinaryWriter(File.Create(a[2]));
        for (int l = 0; l < file.Levels; l++)
        {
            var clock = Stopwatch.StartNew();
            var m = file.Bent(hurt, l);
            var bytes = CarDents.Write(m, out var tri, out int n);
            Console.WriteLine($"version {l}: {tri.Length / 3} triangles, {n} points, {clock.ElapsedMilliseconds} ms");
            f.Write(n); f.Write(m.Solid.Length); f.Write(m.Glass.Length); f.Write(bytes); foreach (var t in tri) f.Write(t);
        }
        f.Write(hurt.wheels); f.Write(hurt.webFront.x);
    }
}
