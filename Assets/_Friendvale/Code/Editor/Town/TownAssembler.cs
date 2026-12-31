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
                bool open = p.shut != null;
                var go = Pair(name, p.origin, MeshPacker.Building(name, p.origin, p.near), MeshPacker.Building(name + "_far", p.origin, p.far), dir, 60f, 340f, open);
                if (open) Shut(go, name, p, dir);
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
            Fountains.Assemble(town.fountains, dir, place);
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

        /// <summary>The doors and windows that stand in for a house's inside until it is loaded (Runtime/Places). They show with the near version only; the far one has its own.</summary>
        static void Shut(GameObject plot, string name, TownBuilder.Plot p, string dir)
        {
            var mesh = MeshPacker.Building(name + "_shut", p.origin, p.shut);
            MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
            var go = new GameObject("Shut");
            go.transform.SetParent(plot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            LandBuilder.Quiet(r, Material);
            var group = plot.GetComponent<LODGroup>();
            var lods = group.GetLODs();
            lods[0].renderers = new List<Renderer>(lods[0].renderers) { r }.ToArray();
            group.SetLODs(lods);
            var shell = plot.AddComponent<Friendvale.Places.PlaceShell>();
            shell.plot = p.data.id;
            shell.shut = r;
        }

        /// <summary>The pools of light under the lamps, one mesh per cell.</summary>
        static void Glows(TownBuilder town, string dir, Action<GameObject> place)
        {
            // Petrol station, garage and car wash have brighter, whiter lamps than a street. Both kinds lie in one mesh a cell, so both are one draw:
            // the corner's third number says which kind it is (LampLight.shader).
            var all = new List<TownBuilder.Gleam>(town.gleams);
            foreach (var g in town.glows)
            {
                Vector3 P(float u, float v) => g.at + new Vector3(u * g.radius, StreetMesher.WalkHeight + RoadNet.Lift + 0.03f, v * g.radius);
                all.Add(new TownBuilder.Gleam
                {
                    // The picture holds no more than plain white, so one layer can only double the ground. One strong layer lit nothing but its own red rim.
                    street = true, layers = 3,
                    a = P(-1f, -1f), b = P(1f, -1f), c = P(1f, 1f), d = P(-1f, 1f),
                    ua = new Vector2(-1f, -1f), ub = new Vector2(1f, -1f), uc = new Vector2(1f, 1f), ud = new Vector2(-1f, 1f),
                });
            }
            const string name = "LampLight";
            var mat = new Material(LandBuilder.Find("Friendvale/LampLight")) { name = name };
            AssetDatabase.CreateAsset(mat, $"{dir}/{name}.mat");
            var byCell = new Dictionary<(int, int), List<TownBuilder.Gleam>>();
            foreach (var g in all)
            {
                var at = (g.a + g.c) * 0.5f;
                MapLayout.CellOf(at.x, at.z, out int cx, out int cz);
                if (!byCell.TryGetValue((cx, cz), out var list)) byCell[(cx, cz)] = list = new List<TownBuilder.Gleam>();
                list.Add(g);
            }
            foreach (var pair in byCell)
            {
                var origin = new Vector3((pair.Key.Item1 + 0.5f) * MapLayout.CellSize, 0f, (pair.Key.Item2 + 0.5f) * MapLayout.CellSize);
                var pos = new List<Vector3>(); var uv = new List<Vector3>(); var tris = new List<int>(); var spots = new List<Vector2>();
                foreach (var g in pair.Value)
                {
                    int k = pos.Count;
                    pos.Add(g.a - origin); pos.Add(g.b - origin); pos.Add(g.c - origin); pos.Add(g.d - origin);
                    float kind = g.street ? 0f : 1f;
                    if (g.street) { var middle = (g.a + g.c) * 0.5f; spots.Add(new Vector2(middle.x - origin.x, middle.z - origin.z)); }
                    foreach (var u in new[] { g.ua, g.ub, g.uc, g.ud }) uv.Add(new Vector3(u.x, u.y, kind));
                    for (int l = Mathf.Max(1, g.layers); l > 0; l--) tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                var mesh = new Mesh { name = $"{name}_{pair.Key.Item1:00}_{pair.Key.Item2:00}" };
                mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                MeshPacker.Save(mesh, $"{dir}/{mesh.name}.asset", false);
                var go = new GameObject(mesh.name);
                go.transform.position = origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                LandBuilder.Quiet(go.AddComponent<MeshRenderer>(), mat);
                if (spots.Count > 0) go.AddComponent<Friendvale.StreetLamps>().spots = spots.ToArray();
                place(go);
            }
        }

        /// <summary>nearTo, farTo: metres to which each version shows on Medium.</summary>
        static GameObject Pair(string name, Vector3 at, Mesh near, Mesh far, string dir, float nearTo, float farTo, bool open = false)
        {
            bool hasFar = far.vertexCount > 0;
            MeshPacker.Save(near, $"{dir}/{near.name}.asset", !hasFar || open);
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
            // LOD switches go by how much of the screen's height an object fills: size / (2 * distance * tan(half the view)).
            const float tan = 0.5543f, bias = 0.8f;   // 58 degree view; Medium's LOD bias
            float Share(float metres) => Mathf.Clamp(group.size / (2f * (metres + group.size * 0.35f) * tan) * bias, 0.012f, 0.95f);
            if (hasFar)
            {
                var lods = group.GetLODs();
                lods[0].screenRelativeTransitionHeight = Share(nearTo);
                lods[1].screenRelativeTransitionHeight = Mathf.Min(Share(farTo), lods[0].screenRelativeTransitionHeight * 0.5f);
                group.SetLODs(lods);
            }
            var solid = root.AddComponent<MeshCollider>();
            solid.sharedMesh = hasFar && !open ? far : near;       // one walks through the openings of an open house
            return root;
        }
    }
}
