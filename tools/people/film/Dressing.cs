// Holds Dresser.cs against dressed.py: writes what the game's code makes, tools/people/same.py compares.
using System;
using System.IO;
using System.Text.Json;
using System.Runtime.InteropServices;
using Friendvale.People;

static class Dressing
{
    public static void Write(string repo, string outDir)
    {
        string dir = repo + "/Assets/_Friendvale/Art/People/Resources/People/";
        var c = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(dir + "people.json"), new JsonSerializerOptions { IncludeFields = true });
        Directory.CreateDirectory(outDir);
        foreach (var t in c.tops)
            foreach (var b in c.bottoms)
            {
                if (t.sex != b.sex) continue;
                foreach (var h in c.heads)
                {
                    if (h.sex != t.sex) continue;
                    var look = c.Fit(new Look(t.sex, h.id, t.id, b.id));
                    if (look.Head != h.id || look.Top != t.id || look.Bottom != b.id || h != First(c, t.sex)) continue;
                    Part[] hp = Part.Read(File.ReadAllBytes(dir + $"Models/{h.id}.bytes")), tp = Part.Read(File.ReadAllBytes(dir + $"Models/{t.id}_{t.sex}.bytes")), bp = Part.Read(File.ReadAllBytes(dir + $"Models/{b.id}_{b.sex}.bytes"));
                    for (int lod = 0; lod < hp.Length; lod++)
                    {
                        var m = Dresser.Dress(h, hp[lod], t, tp[lod], b, bp[lod]);
                        using var w = new BinaryWriter(File.Create($"{outDir}/{t.sex}.{h.id}.{t.id}.{b.id}.{lod}"));
                        w.Write(m.Places.Length); w.Write(m.Triangles.Length);
                        w.Write(MemoryMarshal.AsBytes<PlaceVertex>(m.Places)); w.Write(MemoryMarshal.AsBytes<PaintVertex>(m.Paints)); w.Write(MemoryMarshal.AsBytes<ushort>(m.Triangles));
                    }
                }
            }
    }
    static Catalog.Item First(Catalog c, string sex) { foreach (var h in c.heads) if (h.sex == sex) return h; return null; }
}
