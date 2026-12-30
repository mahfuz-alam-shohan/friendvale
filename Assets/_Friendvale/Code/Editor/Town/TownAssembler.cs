using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Puts what TownBuilder made into game objects: 64 m blocks of street and one object per plot, each with
    /// a near and a light far version and something solid to walk on or bump into. All share one material.
    /// </summary>
    public static class TownAssembler
    {
        const string Art = ProjectSetup.Root + "/Art/Building";
        public static Material Material { get; private set; }

        public static ModelLibrary Library() => ModelLibrary.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "/models.bytes").bytes);

        public static void Assemble(TownBuilder town, string dir, Action<GameObject> place, Friendvale.TownFar farTown)
        {
            ProjectSetup.RemakeFolder(dir);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "/buildings_albedo.jpg");
            var surface = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "/buildings_surface.jpg");
            if (albedo == null || surface == null) throw new Exception("Building surfaces are missing or not imported as an array: " + Art);
            Material = new Material(LandBuilder.Find("Friendvale/Building")) { name = "Building" };
            Material.SetTexture("_Albedo", albedo);
            Material.SetTexture("_Surface", surface);
            var wear = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/wear.png");
            if (wear == null) throw new Exception("The town's wear is missing: " + Art + "/wear.png (tools/art/wear.py)");
            Material.SetTexture("_Wear", wear);
            AssetDatabase.CreateAsset(Material, dir + "/Building.mat");

            // Everything goes by 64 m blocks: the block's street, the plots on it, and all of it once more in one
            // light mesh for when the block is far away (Friendvale.TownFar switches between them).
            var roots = new Dictionary<(int, int), (GameObject go, MeshBatch far)>();
            (GameObject go, MeshBatch far) Root((int, int) key)
            {
                if (roots.TryGetValue(key, out var r)) return r;
                var go = new GameObject($"Block_{key.Item1:00}_{key.Item2:00}");
                go.transform.position = new Vector3((key.Item1 + 0.5f) * TownBuilder.BlockSize, 0f, (key.Item2 + 0.5f) * TownBuilder.BlockSize);
                return roots[key] = (go, new MeshBatch());
            }
            const float least = 1f;   // square metres: smaller loose parts can't be seen from there
            foreach (var pair in town.blocks)
            {
                var b = pair.Value;
                if (b.streets.pos.Count + b.near.pos.Count == 0)
                {
                    if (b.items.Count > 0) throw new Exception($"Loose things stand in block {pair.Key}, where there is no street or path");
                    continue;
                }
                var root = Root(pair.Key);
                string name = $"Street_{pair.Key.Item1:00}_{pair.Key.Item2:00}";
                var go = Pair(name, b.origin, MeshPacker.Building(name, b.origin, b.streets, b.near), MeshPacker.Building(name + "_far", b.origin, b.streets, b.far), dir, 70f, 340f);
                if (b.items.Count > 0) Loose(go, name, b, dir);
                go.transform.SetParent(root.go.transform, true);
                var move = b.origin - root.go.transform.position;
                root.far.AddWithout(b.streets, move, 0f);
                root.far.AddWithout(b.far, move, least);
            }
            foreach (var p in town.plots)
            {
                if (p.near.pos.Count == 0) continue;
                string name = $"Plot_{p.data.id:0000}";
                Vector3 lo = p.near.pos[0], hi = lo;
                foreach (var v in p.near.pos) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                var middle = p.origin + (lo + hi) * 0.5f;
                var root = Root((Mathf.FloorToInt(middle.x / TownBuilder.BlockSize), Mathf.FloorToInt(middle.z / TownBuilder.BlockSize)));
                var go = Pair(name, p.origin, MeshPacker.Building(name, p.origin, p.near), MeshPacker.Building(name + "_far", p.origin, p.far), dir, 60f, 340f);
                go.transform.SetParent(root.go.transform, true);
                root.far.AddWithout(p.far, p.origin - root.go.transform.position, least);
            }
            var distant = new List<MeshRenderer>();
            var districts = new List<MeshRenderer>(); var districtOf = new List<int>();
            var districtKeys = new Dictionary<(int, int), (int number, Vector3 at, MeshBatch all)>();
            MeshRenderer One(string name, Vector3 at, MeshBatch batch)
            {
                var mesh = MeshPacker.Building(name, at, batch);
                MeshPacker.Save(mesh, $"{dir}/{name}.asset", false);
                var one = new GameObject(name);
                one.transform.position = at;
                one.transform.SetParent(farTown.transform, true);
                one.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = one.AddComponent<MeshRenderer>();
                LandBuilder.Quiet(r, Material);
                r.forceRenderingOff = true;
                return r;
            }
            foreach (var pair in roots)
            {
                var (go, far) = pair.Value;
                var block = go.AddComponent<Friendvale.TownBlock>();
                block.close = go.GetComponentsInChildren<MeshRenderer>();
                block.number = distant.Count;
                distant.Add(One(go.name + "_distant", go.transform.position, far));
                var key = (Mathf.FloorToInt(pair.Key.Item1 / 4f), Mathf.FloorToInt(pair.Key.Item2 / 4f));
                if (!districtKeys.TryGetValue(key, out var d))
                    districtKeys[key] = d = (districtKeys.Count, new Vector3((key.Item1 * 4 + 2) * TownBuilder.BlockSize, 0f, (key.Item2 * 4 + 2) * TownBuilder.BlockSize), new MeshBatch());
                d.all.AddWithout(far, go.transform.position - d.at, 4f);
                districtOf.Add(d.number);
                place(go);
            }
            foreach (var d in districtKeys.Values) districts.Add(One($"District_{d.number:00}", d.at + Vector3.up * 0.35f, d.all));
            farTown.districts = districts.ToArray();
            farTown.districtOf = districtOf.ToArray();
            farTown.districtHalf = TownBuilder.BlockSize * 2f;
            farTown.blocks = distant.ToArray();
            farTown.half = TownBuilder.BlockSize * 0.5f;
            Glows(town, dir, place);
            Wires(town, dir, place);
        }

        /// <summary>A block's loose things: one more mesh, shown near and far, whose pieces come out of it when they are hit.</summary>
        static void Loose(GameObject street, string name, TownBuilder.Block b, string dir)
        {
            var mesh = MeshPacker.Building(name + "_loose", b.origin, false, b.loose);
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", true);
            var go = new GameObject("Loose");
            go.transform.SetParent(street.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            LandBuilder.Quiet(r, Material);
            r.shadowCastingMode = ShadowCastingMode.On;
            go.AddComponent<LooseThings>().items = b.items.ToArray();
            var group = street.GetComponent<LODGroup>();
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
            {
                var with = new List<Renderer>(lods[i].renderers) { r };
                lods[i].renderers = with.ToArray();
            }
            group.SetLODs(lods);
        }

        /// <summary>The pools of light under the lamps, one mesh per cell.</summary>
        static void Glows(TownBuilder town, string dir, Action<GameObject> place)
        {
            var mat = new Material(LandBuilder.Find("Friendvale/LampLight")) { name = "LampLight" };
            AssetDatabase.CreateAsset(mat, dir + "/LampLight.mat");
            var byCell = new Dictionary<(int, int), List<TownBuilder.Glow>>();
            foreach (var g in town.glows)
            {
                MapLayout.CellOf(g.at.x, g.at.z, out int cx, out int cz);
                if (!byCell.TryGetValue((cx, cz), out var list)) byCell[(cx, cz)] = list = new List<TownBuilder.Glow>();
                list.Add(g);
            }
            foreach (var pair in byCell)
            {
                var origin = new Vector3((pair.Key.Item1 + 0.5f) * MapLayout.CellSize, 0f, (pair.Key.Item2 + 0.5f) * MapLayout.CellSize);
                var pos = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
                foreach (var g in pair.Value)
                {
                    int k = pos.Count;
                    for (int i = 0; i < 4; i++)
                    {
                        float u = i % 3 == 0 ? -1f : 1f, v = i < 2 ? -1f : 1f;
                        pos.Add(g.at - origin + new Vector3(u * g.radius, StreetMesher.WalkHeight + RoadNet.Lift + 0.03f, v * g.radius));
                        uv.Add(new Vector2(u, v));
                    }
                    tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                var mesh = new Mesh { name = $"LampLight_{pair.Key.Item1:00}_{pair.Key.Item2:00}" };
                mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
                var go = new GameObject(mesh.name);
                go.transform.position = origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                LandBuilder.Quiet(go.AddComponent<MeshRenderer>(), mat);
                place(go);
            }
        }

        /// <summary>The power lines, one mesh per cell: strips that their shader turns to the viewer.</summary>
        static void Wires(TownBuilder town, string dir, Action<GameObject> place)
        {
            if (town.wires.Count == 0) return;
            var mat = new Material(LandBuilder.Find("Friendvale/Wire")) { name = "Wire" };
            AssetDatabase.CreateAsset(mat, dir + "/Wire.mat");
            var byCell = new Dictionary<(int, int), List<TownBuilder.Wire>>();
            foreach (var w in town.wires)
            {
                var middle = (w.a + w.b) * 0.5f;
                MapLayout.CellOf(middle.x, middle.z, out int cx, out int cz);
                if (!byCell.TryGetValue((cx, cz), out var list)) byCell[(cx, cz)] = list = new List<TownBuilder.Wire>();
                list.Add(w);
            }
            foreach (var pair in byCell)
            {
                var origin = new Vector3((pair.Key.Item1 + 0.5f) * MapLayout.CellSize, 0f, (pair.Key.Item2 + 0.5f) * MapLayout.CellSize);
                var pos = new List<Vector3>(); var way = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
                foreach (var w in pair.Value)
                {
                    int n = Mathf.Clamp(Mathf.CeilToInt((w.b - w.a).magnitude / 1.8f), 6, 20);
                    for (int i = 0; i <= n; i++)
                    {
                        float t = i / (float)n;
                        var p = Vector3.Lerp(w.a, w.b, t) + Vector3.down * (4f * w.sag * t * (1f - t));
                        var d = (w.b - w.a + Vector3.down * (4f * w.sag * (1f - 2f * t))).normalized;
                        for (int e = -1; e <= 1; e += 2) { pos.Add(p - origin); way.Add(d); uv.Add(new Vector2(e, 0f)); }
                        if (i == 0) continue;
                        int k = pos.Count - 4;
                        tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    }
                }
                var mesh = new Mesh { name = $"Wires_{pair.Key.Item1:00}_{pair.Key.Item2:00}" };
                mesh.SetVertices(pos); mesh.SetNormals(way); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
                var go = new GameObject(mesh.name);
                go.transform.position = origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                LandBuilder.Quiet(r, mat);
                // Its shader has faded them out by then, so no phone draws what nobody sees.
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.1f, new Renderer[] { r }) });
                group.localReferencePoint = mesh.bounds.center;
                group.size = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                var lods = group.GetLODs();
                lods[0].screenRelativeTransitionHeight = Share(group.size, 190f);
                group.SetLODs(lods);
                place(go);
            }
        }

        /// <summary>LOD switches go by how much of the screen's height an object fills: size / (2 * distance * tan(half the view)). This is the share it fills so many metres from its edge, on Medium.</summary>
        static float Share(float size, float metres)
        {
            const float tan = 0.5543f, bias = 0.8f;   // 58 degree view; Medium's LOD bias
            return Mathf.Clamp(size / (2f * (metres + size * 0.35f) * tan) * bias, 0.012f, 0.95f);
        }

        /// <summary>nearTo, farTo: metres to which each version shows on Medium.</summary>
        static GameObject Pair(string name, Vector3 at, Mesh near, Mesh far, string dir, float nearTo, float farTo)
        {
            bool hasFar = far.vertexCount > 0;
            MeshPacker.Save(near, $"{dir}/{near.name}.asset", !hasFar);
            if (hasFar) MeshPacker.Save(far, $"{dir}/{far.name}.asset", true);
            var root = new GameObject(name);
            root.transform.position = at;
            Renderer Part(string n, Mesh m, ShadowCastingMode shadows)
            {
                var go = new GameObject(n);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                LandBuilder.Quiet(r, Material);
                r.shadowCastingMode = shadows;
                return r;
            }
            var a = Part("Near", near, ShadowCastingMode.On);
            var group = root.AddComponent<LODGroup>();
            if (hasFar)
            {
                var b = Part("Far", far, ShadowCastingMode.On);
                group.SetLODs(new[] { new LOD(0.5f, new[] { a }), new LOD(0.1f, new[] { b }) });
            }
            else group.SetLODs(new[] { new LOD(0.1f, new[] { a }) });
            // The size of the whole piece, from the meshes themselves.
            var whole = near.bounds;
            if (hasFar) whole.Encapsulate(far.bounds);
            group.localReferencePoint = whole.center;
            group.size = Mathf.Max(whole.size.x, whole.size.y, whole.size.z);
            if (hasFar)
            {
                var lods = group.GetLODs();
                lods[0].screenRelativeTransitionHeight = Share(group.size, nearTo);
                lods[1].screenRelativeTransitionHeight = Mathf.Min(Share(group.size, farTo), lods[0].screenRelativeTransitionHeight * 0.5f);
                group.SetLODs(lods);
            }
            var solid = root.AddComponent<MeshCollider>();
            solid.sharedMesh = hasFar ? far : near;
            return root;
        }
    }
}
