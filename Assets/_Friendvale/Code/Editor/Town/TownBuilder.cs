using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using Paints = Friendvale.EditorTools.ModelLibrary.Paints;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Builds the town from the map data: streets (StreetMesher), then every plot with its building, fence,
    /// path, driveway and garden pieces, then lamps, signs and benches along the streets, and the square.
    /// Small choices (which tree, where the bench) come from a hash of the plot's id, so a rebuild gives the
    /// same town. This class only makes faces and lists; TownAssembler puts them into the scenes.
    /// </summary>
    public sealed partial class TownBuilder
    {
        public const float BlockSize = 64f;

        /// <summary>A 64 m square of streets and street pieces: near and far version, and what one can stand on.</summary>
        public sealed class Block
        {
            public Vector3 origin;
            public readonly MeshBatch streets = new MeshBatch();
            public readonly MeshBatch near = new MeshBatch();
            public readonly MeshBatch far = new MeshBatch();
            /// <summary>Bins, signs, cones: what moves when it is hit. In one mesh too, but each piece can be taken out of it.</summary>
            public readonly MeshBatch loose = new MeshBatch();
            public readonly List<LooseThings.Item> items = new List<LooseThings.Item>();
        }

        /// <summary>One plot: everything on it in one near mesh and one far mesh.</summary>
        public sealed class Plot
        {
            public PlotData data;
            public Vector3 origin;
            public readonly MeshBatch near = new MeshBatch();
            public readonly MeshBatch far = new MeshBatch();
        }

        public struct Plant { public string kind; public Vector3 at; public float yaw, size; public int seed; }
        /// <summary>Places where wild grass and trees stay away. lawn: mown grass; otherwise bare.</summary>
        public struct Zone { public Vector3 centre; public Vector2 half; public float yaw; public bool lawn; }

        public readonly Dictionary<(int, int), Block> blocks = new Dictionary<(int, int), Block>();
        public readonly List<Plot> plots = new List<Plot>();
        public readonly List<Plant> plants = new List<Plant>();
        public readonly List<Zone> zones = new List<Zone>();
        /// <summary>Where a street lamp lights the ground at night, and how far.</summary>
        public struct Glow { public Vector3 at; public float radius; }
        public readonly List<Glow> glows = new List<Glow>();
        public readonly RoadNet net;
        /// <summary>The marks that all this leaves on open ground.</summary>
        public readonly Footings feet = new Footings();

        readonly MapData map;
        readonly ModelLibrary lib;
        readonly List<Vector3> gates = new List<Vector3>();   // where drives and paths meet the street

        static readonly Color32 Iron = new Color32(46, 52, 54, 255);
        static readonly Paints Street = new Paints { wall = new Color32(214, 178, 140, 255), roof = new Color32(176, 60, 48, 255), accent = Iron };

        public TownBuilder(MapData map, ModelLibrary lib)
        {
            this.map = map;
            this.lib = lib;
            net = RoadNet.Build(map);
        }

        public void Build()
        {
            var streets = new StreetMesher(net, p => BlockAt(p).streets) { aged = Lived, nearAt = p => BlockAt(p).near, farAt = p => BlockAt(p).far };
            foreach (var d in map.town.plots)
                if (DriveOf(d, out float along, out float half)) streets.driveways.Add(new StreetMesher.Driveway { at = World(d, along, 0f), half = half });
            streets.Build();
            foreach (var p in map.town.plots) BuildPlot(p);
            foreach (var v in map.villages)
                if (v.built) foreach (var p in VillagePlanner.Plots(map, v)) BuildPlot(p);
            if (map.town.square != null) Square(map.town.square);
            foreach (var e in net.edges) AlongStreet(e);
            foreach (var e in net.edges) if (e.Street && !e.Flyover && Lived(e.road)) LiveOn(e);
            foreach (var p in map.town.plots) if (Lived(p) && p.building != "playground") Unmown(p);
            foreach (var n in net.nodes) if (n.Junction) JunctionSigns(n);
            if (map.town.loose != null)
                foreach (var l in map.town.loose) Loosen(l.kind, new Vector3(l.x, Standing(l.x, l.z), l.z), l.yaw, LoosePaints(l));
            foreach (var b in blocks.Values) Rebase(b);
        }

        // ---------------------------------------------------------------- helpers

        public Block BlockAt(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / BlockSize), Mathf.FloorToInt(p.z / BlockSize));
            if (!blocks.TryGetValue(key, out var b))
                blocks[key] = b = new Block { origin = new Vector3((key.Item1 + 0.5f) * BlockSize, 0f, (key.Item2 + 0.5f) * BlockSize) };
            return b;
        }

        static void Rebase(Block b)
        {
            foreach (var m in new[] { b.streets, b.near, b.far, b.loose })
                for (int i = 0; i < m.pos.Count; i++) m.pos[i] -= b.origin;
            for (int i = 0; i < b.items.Count; i++) { var t = b.items[i]; t.at -= b.origin; b.items[i] = t; }
        }

        static float Ground(float x, float z) => MapLayout.HeightAt(x, z);

        static int Hash(int a, int salt)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + salt * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0x7fffffff);
            }
        }

        /// <summary>The same paint after years of sun on this very house: a little lighter or darker, warmer or cooler than next door's.</summary>
        static Color32 Faded(Color32 c, int id, int salt)
        {
            float light = 0.93f + 0.07f * Roll(id, salt), warm = 0.05f * (Roll(id, salt + 1) - 0.5f);
            byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
            return new Color32(B(c.r * light * (1f + warm)), B(c.g * light), B(c.b * light * (1f - warm)), c.a);
        }

        static float Roll(int a, int salt) => Hash(a, salt) % 10000 / 10000f;

        /// <summary>A piece that moves when it is hit, asleep where it stands.</summary>
        void Loosen(string model, Vector3 at, float yaw, Paints paints)
        {
            var b = BlockAt(at);
            int corner = b.loose.pos.Count, index = b.loose.tri.Count;
            lib.Append(b.loose, model, at, yaw, paints);
            b.items.Add(new LooseThings.Item { kind = model, at = at, yaw = yaw, corner = corner, corners = b.loose.pos.Count - corner, index = index, indices = b.loose.tri.Count - index });
        }

        /// <summary>The height something stands at: on a street, its pavement, or the ground.</summary>
        float Standing(float x, float z)
        {
            float h = Ground(x, z);
            foreach (var r in map.roads)
            {
                if (!r.built || r.kind != "street") continue;
                float half = r.width * 0.5f, d = MapLayout.NearestOnRoad(r, x, z, half + StreetMesher.WalkEnd, out _, out _);
                if (d < half) return h + RoadNet.Lift;
                if (d < half + StreetMesher.WalkEnd) h = Mathf.Max(h, Ground(x, z) + RoadNet.Lift + StreetMesher.WalkHeight);
            }
            return h;
        }

        static readonly string[] BallPaints = { "#24282C", "#B23A2E", "#2B5C94", "#2F6B45" };
        static Paints LoosePaints(LooseData l) => l.kind == "cone"
            ? new Paints { wall = ModelLibrary.Hex("#D9541E"), roof = MeshBatch.White, accent = Iron }
            : new Paints { wall = MeshBatch.White, roof = MeshBatch.White, accent = ModelLibrary.Hex(BallPaints[Hash((int)(l.x * 10f), 5) % BallPaints.Length]) };

        /// <summary>A street piece, near and far, in the block it stands in.</summary>
        void Piece(string model, Vector3 at, float yaw, Paints paints, bool farToo = true, float scale = 1f)
        {
            if (LooseKinds.Find(model) != null) { Loosen(model, at, yaw, paints); return; }
            var b = BlockAt(at);
            if (model == "lamp") glows.Add(new Glow { at = at, radius = 9f });
            if (model == "tall_lamp")
            {
                // Its arm reaches 2 m over the road, the way the lamp faces (-z of the model).
                float a = yaw * Mathf.PI / 180f;
                glows.Add(new Glow { at = at + new Vector3(-Mathf.Sin(a), -0.95f / 2f, -Mathf.Cos(a)) * 2f, radius = 12f });
            }
            lib.Append(b.near, model, at, yaw, paints, false, false, scale);
            if (farToo) lib.Append(b.far, model, at, yaw, paints, true, false, scale);
        }

        void Grow(string kind, Vector3 at, float size, int seed)
        {
            plants.Add(new Plant { kind = kind, at = new Vector3(at.x, Ground(at.x, at.z), at.z), yaw = Hash(seed, 91) % 360, size = size, seed = seed });
        }

        /// <summary>Yaw that turns a piece's front (-z) towards a direction.</summary>
        static float YawTo(Vector3 front) => Mathf.Atan2(-front.x, -front.z) * 180f / Mathf.PI;

        // ---------------------------------------------------------------- plots

        static readonly string[] Street3 = { "maple", "linden", "oak" };
        static readonly string[] GardenTrees = { "maple", "birch", "apple", "oak", "linden", "apple", "birch" };

        void BuildPlot(PlotData d)
        {
            float gy = Ground(d.x, d.z);
            var plot = new Plot { data = d, origin = new Vector3(d.x, gy, d.z) };
            plots.Add(plot);
            float hw = d.width * 0.5f;
            zones.Add(new Zone { centre = World(d, 0f, d.depth * 0.5f), half = new Vector2(hw, d.depth * 0.5f), yaw = d.yaw, lawn = true });

            var paints = new Paints { wall = Faded(ModelLibrary.Hex(d.wall), d.id, 31), roof = Faded(ModelLibrary.Hex(d.roof), d.id, 41), accent = Faded(ModelLibrary.Hex(d.accent), d.id, 51) };
            if (Lived(d)) paints = Years(paints, d);
            if (d.building == "green") { Green(d, plot); return; }
            if (d.building == "playground") Playground(d, plot);
            else Home(d, plot, paints);
            FenceIn(d, plot, paints);
        }

        /// <summary>A point of a plot in the world: along its front edge, and back from it.</summary>
        static Vector3 World(PlotData d, float along, float back, float up = 0f)
        {
            MapLayout.PlotPoint(d, along, back, out float x, out float z);
            return new Vector3(x, Ground(x, z) + up, z);
        }

        // Pieces on a plot are placed in the plot's own space, turned with it.
        static Vector3 Local(PlotData d, float along, float back, float up = 0f)
        {
            float a = d.yaw * Mathf.PI / 180f, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector3(along * c + back * s, up, -along * s + back * c);
        }

        void Put(Plot p, string model, float along, float back, float yaw, Paints paints, bool farToo = true, bool mirror = false, float up = 0f)
        {
            var at = Local(p.data, along, back, up);
            if (LooseKinds.Find(model) != null) { Loosen(model, p.origin + at, p.data.yaw + yaw, paints); return; }
            lib.Append(p.near, model, at, p.data.yaw + yaw, paints, false, mirror);
            if (farToo) lib.Append(p.far, model, at, p.data.yaw + yaw, paints, true, mirror);
            Foot(p, model, along, back, yaw, up, mirror);
        }

        /// <summary>What a piece does to the ground under it: worn earth and shade on a lawn, only shade on paving.</summary>
        void Foot(Plot p, string model, float along, float back, float yaw, float up, bool mirror)
        {
            LowPart(model, out var min, out var max);
            float hx = (max.x - min.x) * 0.5f, hz = (max.z - min.z) * 0.5f;
            var mid = Turned((max.x + min.x) * (mirror ? -0.5f : 0.5f), (max.z + min.z) * 0.5f, yaw);
            if (up > 0.02f)
            {
                if (model != "bench" && model != "planter" && model != "lamp" && model != "fountain") return;
                var on = p.data.id == 0 ? Surface.Cobble : Surface.Paving;
                if (model == "lamp") { hx = hz = 0.14f; mid = Vector3.zero; }
                Footings.Under(p.near, Local(p.data, along + mid.x, back + mid.z, p.data.id == 0 ? up : Forecourt), p.data.yaw + yaw, Vector3.zero, hx, hz, model == "fountain" ? 0.6f : 0.32f, on, model == "bench" ? 0.55f : 0.30f, 1f);
                return;
            }
            float soil, reach, shade, fall;
            switch (model)
            {
                case "bench": case "picnic": case "swings": case "slide": soil = 0.85f; reach = 0.55f; shade = 0.34f; fall = 0.35f; break;   // worn by feet
                case "fence_board": case "fence_board_old": hz = 0.05f; soil = 0.85f; reach = 0.30f; shade = 0.55f; fall = 0.34f; break;
                case "fence_wall": soil = 0.85f; reach = 0.28f; shade = 0.6f; fall = 0.4f; break;
                case "fence_picket": case "fence_picket_old": case "fence_iron": hz = 0.04f; soil = 0.7f; reach = 0.24f; shade = 0.32f; fall = 0.24f; break;
                case "hedge_low": soil = 0.9f; reach = 0.30f; shade = 0.72f; fall = 0.42f; break;
                case "crates": case "firewood": case "pots": case "timber": soil = 0.8f; reach = 0.3f; shade = 0.6f; fall = 0.3f; break;
                case "ladder": case "mailbox_old": soil = 0.6f; reach = 0.25f; shade = 0.3f; fall = 0.2f; break;
                case "washing": hx = 2.4f; hz = 0.3f; soil = 0.5f; reach = 0.7f; shade = 0f; fall = 0f; break;
                case "shed": case "gazebo": soil = 0.85f; reach = 0.32f; shade = 0.66f; fall = 0.6f; break;
                default: soil = 0.95f; reach = 0.52f; shade = 0.72f; fall = 0.7f; break;   // houses: the strip under the eaves
            }
            MapLayout.PlotPoint(p.data, along + mid.x, back + mid.z, out float x, out float z);
            feet.Box(x, z, hx, hz, p.data.yaw + yaw, soil, reach, shade, fall);
        }

        readonly Dictionary<string, (Vector3, Vector3)> lowParts = new Dictionary<string, (Vector3, Vector3)>();

        /// <summary>The room a model takes at its foot, without its eaves and arms higher up.</summary>
        void LowPart(string model, out Vector3 min, out Vector3 max)
        {
            if (!lowParts.TryGetValue(model, out var part))
            {
                var m = lib.Get(model);
                min = new Vector3(99f, 0f, 99f); max = -min;
                foreach (var p in m.pos)
                {
                    if (p.y > 0.3f) continue;
                    min = new Vector3(Mathf.Min(min.x, p.x), 0f, Mathf.Min(min.z, p.z)); max = new Vector3(Mathf.Max(max.x, p.x), 0f, Mathf.Max(max.z, p.z));
                }
                lowParts[model] = part = min.x < max.x ? (min, max) : (m.min, m.max);
            }
            (min, max) = part;
        }

        static Vector3 Turned(float x, float z, float yaw)
        {
            float a = yaw * Mathf.PI / 180f, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector3(x * c + z * s, 0f, -x * s + z * c);
        }

        /// <summary>The worn edge of a path or a bed on a lawn.</summary>
        void Edge(PlotData d, float x0, float x1, float z0, float z1)
        {
            MapLayout.PlotPoint(d, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f, out float x, out float z);
            feet.Box(x, z, (x1 - x0) * 0.5f, (z1 - z0) * 0.5f, d.yaw, 0.72f, 0.24f, 0.26f, 0.2f);
        }

        void Flat(Plot p, float x0, float x1, float z0, float z1, float up, Surface s, Color32 paint, float shade = 1f)
        {
            Vector3 a = Local(p.data, x0, z0, up), b = Local(p.data, x1, z0, up), c = Local(p.data, x1, z1, up), e = Local(p.data, x0, z1, up);
            foreach (var m in new[] { p.near, p.far }) m.Face(a, b, c, e, Vector3.up, s, paint, 0f, shade, shade, shade, shade);
            Edge(p.data, x0, x1, z0, z1);
        }

        const float Forecourt = StreetMesher.WalkHeight + 0.03f;   // height of the paving before a shop

        void Home(PlotData d, Plot p, Paints paints)
        {
            var model = lib.Get(d.building);
            float front = -model.min.z;                    // from the model's middle to its front
            float back = d.setback + front;                // where the model's middle goes
            float hw = d.width * 0.5f;
            bool shop = d.building.StartsWith("shop_") || d.building == "townhall" || d.building == "school";
            int id = d.id * 131;

            // Leave room for a driveway: shift the house a little to the other side.
            float driveSide = DriveSide(d);
            bool garage = d.building == "ranch";
            float hx = garage ? 0f : -driveSide * Mathf.Clamp(hw - (model.max.x - model.min.x) * 0.5f - 4.2f, 0f, 2.2f);
            Put(p, d.building, hx, back, 0f, paints, true, d.mirror);
            float mx = d.mirror ? -1f : 1f;
            Solid(d, hx + (model.min.x + model.max.x) * 0.5f * mx, back + (model.min.z + model.max.z) * 0.5f,
                (model.max.x - model.min.x) * 0.5f + 0.3f, (model.max.z - model.min.z) * 0.5f + 0.3f);

            // The path from the pavement to the front steps.
            float door = hx + DoorAt(d.building) * mx;
            float pathW = shop ? 3.2f : 1.5f;
            if (shop)
            {
                // Shops stand on a paved forecourt.
                Flat(p, -hw, hw, -0.10f, d.setback + 0.6f, Forecourt, Surface.Paving, MeshBatch.White);
                Solid(d, 0f, d.setback * 0.5f, hw, d.setback * 0.5f + 0.4f);
                if (d.building != "school")
                {
                    Put(p, "planter", hx - 3.4f, 1.1f, 0f, Street, true, false, 0.17f);
                    Put(p, "planter", hx + 3.4f, 1.1f, 0f, Street, true, false, 0.17f);
                    Put(p, "bench", hx + (d.id % 2 == 0 ? -7.6f : 7.6f), 1.6f, 0f, Street, true, false, 0.17f);
                    Put(p, "bin", hx + (d.id % 2 == 0 ? 6.6f : -6.6f), 1.2f, 0f, Street, false, false, 0.17f);
                }
                Grow("maple", World(d, hw - 2.6f, d.depth - 5f), 0.9f, id + 1);
                Grow("birch", World(d, -hw + 3f, d.depth - 4f), 1f, id + 2);
            }
            else
            {
                Flat(p, door - pathW * 0.5f, door + pathW * 0.5f, -0.05f, d.setback + 0.3f, 0.07f, Surface.Paving, MeshBatch.White);
                Solid(d, door, d.setback * 0.5f, pathW * 0.5f, d.setback * 0.5f);
                gates.Add(World(d, door, 0f));
            }

            if (driveSide != 0f)
            {
                DriveOf(d, out float dx, out float half);
                float end = garage ? d.setback + 1.4f : back + 1f;
                Flat(p, dx - half, dx + half, 0.55f, end, 0.05f, Surface.Paving, StreetMesher.DrivePaint);
                Solid(d, dx, end * 0.5f, half, end * 0.5f);
                Drive(d, dx, half);
                gates.Add(World(d, dx, 0f));
                if (!garage && Roll(id, 3) < 0.6f) Put(p, "shed", dx - driveSide * 0.2f, end + 3.2f, 0f, new Paints { wall = new Color32(226, 206, 182, 255), roof = paints.roof, accent = paints.accent });
            }
            if (shop) return;

            // Grass grown up along the foot of the walls, under the drip of the roof.
            float x0 = hx + Mathf.Min(model.min.x * mx, model.max.x * mx) + 0.3f, x1 = hx + Mathf.Max(model.min.x * mx, model.max.x * mx) - 0.3f;
            float z0 = back + model.min.z + 0.3f, z1 = back + model.max.z - 0.3f;
            Uncut(d, new Vector2(x0, z0), new Vector2(x0, z1), 0.5f, 0.14f, 6);
            Uncut(d, new Vector2(x1, z0), new Vector2(x1, z1), 0.5f, 0.14f, 6);
            Uncut(d, new Vector2(x0, z1), new Vector2(x1, z1), 0.5f, 0.14f, 8);

            if (Lived(d)) { Washing(p, x0, x1, z1); LeftAbout(p, x0, x1, z0, z1, driveSide, hx); }
            if (Lived(d)) Tread(d, door, x0, x1, z0, z1, driveSide, (driveSide != 0f ? -driveSide : 1f) * hw * 0.35f);

            // Garden: shrubs along the front wall, a letterbox, trees, something to sit on behind.
            Put(p, Lived(d) && Roll(id, 15) < 0.45f && lib.Has("mailbox_old") ? "mailbox_old" : "mailbox", door + 1.25f, 0.45f, Lived(d) ? (Roll(id, 16) - 0.5f) * 14f : 0f, paints, false);
            for (int i = 0; i < 6; i++)
            {
                float t = (i + 0.5f) / 6f * 2f - 1f;
                float sx = hx + t * (model.max.x - model.min.x) * 0.46f;
                if (Mathf.Abs(sx - door) < 1.6f) continue;
                Grow(Hash(id, 20 + i) % 3 == 0 ? "flowers" : "shrub", World(d, sx, d.setback + (model.max.z - model.min.z < 9f ? 0.6f : 0.2f) - 0.7f), 0.75f + Roll(id, 30 + i) * 0.4f, id + 20 + i);
            }
            float treeSide = driveSide != 0f ? -driveSide : 1f;
            Grow(GardenTrees[Hash(id, 5) % GardenTrees.Length], World(d, treeSide * (hw - 4.2f), 4.2f), 0.75f + Roll(id, 6) * 0.25f, id + 3);
            Grow(GardenTrees[Hash(id, 7) % GardenTrees.Length], World(d, -treeSide * (hw - 5f), d.depth - 4.6f), 0.9f + Roll(id, 8) * 0.3f, id + 4);
            if (d.depth - back > 12f) Grow(GardenTrees[Hash(id, 9) % GardenTrees.Length], World(d, treeSide * (hw - 5.5f), d.depth - 5f), 0.85f + Roll(id, 10) * 0.3f, id + 5);
            if (Roll(id, 11) < 0.55f) Put(p, Roll(id, 12) < 0.65f ? "picnic" : "swings", treeSide * (hw * 0.35f), d.depth - 5.2f, Roll(id, 13) * 40f - 20f, paints);
            // A vegetable bed or a flower bed on the lawn.
            if (Roll(id, 14) < 0.5f)
            {
                float bx = -treeSide * hw * 0.3f, bz = d.depth - 4.4f;
                Flat(p, bx - 2f, bx + 2f, bz - 1.2f, bz + 1.2f, 0.06f, Surface.Soil, MeshBatch.White, 0.9f);
                Solid(d, bx, bz, 2f, 1.2f);
                for (int i = 0; i < 6; i++) Grow("flowers", World(d, bx - 1.6f + i % 3 * 1.6f, bz - 0.6f + i / 3 * 1.2f), 0.8f, id + 60 + i);
            }
        }

        // Uncut grass where the mower doesn't reach: x, height over the ground, z, how tall (0 to 15).
        readonly List<Vector4> tufts = new List<Vector4>();

        internal void Tuft(float x, float z, float up, int tall) => tufts.Add(new Vector4(x, up, z, tall));

        /// <summary>Tufts along a line on a plot, a little to each side of it.</summary>
        void Uncut(PlotData d, Vector2 a, Vector2 b, float step, float aside, int tall)
        {
            float len = (b - a).magnitude;
            var dir = (b - a) / Mathf.Max(0.01f, len);
            for (float s = 0f; s < len; s += step)
            {
                int k = (int)(s * 97f + a.x * 311f + a.y * 173f);
                if (Roll(d.id * 53 + k, 71) < 0.18f) continue;
                var q = a + dir * (s + Roll(d.id * 59 + k, 72) * step) + new Vector2(-dir.y, dir.x) * ((Roll(d.id * 61 + k, 73) - 0.5f) * 2f * aside);
                MapLayout.PlotPoint(d, q.x, q.y, out float x, out float z);
                Tuft(x, z, 0f, tall);
            }
        }

        /// <summary>The uncut grass of one cell: place in the cell, height over the ground and how tall.</summary>
        public List<Vector4> TuftsIn(int cx, int cz)
        {
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;
            var found = new List<Vector4>();
            foreach (var t in tufts)
                if (t.x >= ox && t.z >= oz && t.x < ox + MapLayout.CellSize && t.z < oz + MapLayout.CellSize) found.Add(new Vector4(t.x - ox, t.y, t.z - oz, t.w));
            return found;
        }

        void Solid(PlotData d, float along, float back, float halfAlong, float halfBack)
        {
            zones.Add(new Zone { centre = World(d, along, back), half = new Vector2(halfAlong, halfBack), yaw = d.yaw });
        }

        /// <summary>Where the front door is on each model, from its middle.</summary>
        static float DoorAt(string model)
        {
            switch (model)
            {
                case "lhouse": return 0.9f;
                case "crossgable": return 3.6f;
                case "tcottage": return -2.3f;
                case "ranch": return -0.6f;
                case "monopitch": return 3.8f;
                case "flatmodern": return -2.4f;
                case "stonecottage": return -0.6f;
                case "gablefront": return 1.0f;
                default: return 0f;
            }
        }

        static float DriveSide(PlotData d) => d.building == "ranch" ? (d.mirror ? -1f : 1f) : d.drive == "left" ? -1f : d.drive == "right" ? 1f : 0f;

        /// <summary>Where a plot's driveway crosses its front edge, and half its width.</summary>
        static bool DriveOf(PlotData d, out float along, out float half)
        {
            float side = DriveSide(d);
            bool garage = d.building == "ranch";
            along = garage ? 5.8f * side : side * (d.width * 0.5f - 2.5f);
            half = garage ? 1.9f : 1.6f;
            return side != 0f;
        }

        /// <summary>From the pavement's back edge down onto the plot, wherever that edge runs.</summary>
        void Drive(PlotData d, float along, float half)
        {
            var at = World(d, along, 0f);
            var b = BlockAt(at).streets;
            Vector3 P(float x, float y) 
            {
                float gap = Mathf.Clamp(StreetMesher.FromPavement(net, World(d, along + x, 0f)), -1.5f, 1.5f);
                return World(d, along + x, -gap - 0.06f, y);
            }
            float w = StreetMesher.WalkHeight + RoadNet.Lift + 0.004f;
            b.Quad(P(-half, w), P(half, w), World(d, along + half, 0.6f, 0.05f), World(d, along - half, 0.6f, 0.05f), Vector3.up, Surface.Paving, StreetMesher.DrivePaint);
        }

        /// <summary>The middle of a village: an old tree, a shelter, benches and flower beds.</summary>
        void Green(PlotData d, Plot p)
        {
            var paint = new Paints { wall = ModelLibrary.Hex("#F2EEE6"), roof = ModelLibrary.Hex("#A9A29A"), accent = ModelLibrary.Hex("#2F5D50") };
            // The middle of the green is where the lanes may cross, so everything stands off to its corners.
            Put(p, "gazebo", 9f, 9f, 0f, paint);
            Solid(d, 9f, 9f, 2.6f, 2.6f);
            Grow("oak", World(d, -9.5f, 9.5f), 1.25f, 9100 + d.id);
            Grow("apple", World(d, 10f, -9f), 1.05f, 9200 + d.id);
            Put(p, "picnic", -9.5f, -8f, 25f, Street);
            Put(p, "bench", -5.2f, 9f, 90f, Street);
            Put(p, "bench", 5f, -9f, -90f, Street);
            for (int i = 0; i < 5; i++) Grow("flowers", World(d, 6.2f + i * 1.3f, 5.6f), 0.9f, 9300 + d.id + i);
        }

        void Playground(PlotData d, Plot p)
        {
            float mid = d.depth * 0.5f;
            Flat(p, -8f, 8f, mid - 6f, mid + 7f, 0.05f, Surface.Soil, new Color32(246, 226, 190, 255));
            Solid(d, 0f, mid + 0.5f, 8f, 6.5f);
            var a = new Paints { wall = new Color32(236, 178, 62, 255), roof = new Color32(196, 58, 48, 255), accent = new Color32(42, 110, 160, 255) };
            var b = new Paints { wall = new Color32(236, 178, 62, 255), roof = new Color32(58, 128, 74, 255), accent = new Color32(196, 70, 50, 255) };
            Put(p, "swings", -4.4f, mid + 3f, 0f, a);
            Put(p, "slide", 4f, mid + 0.4f, 20f, b);
            Put(p, "bench", -6f, mid - 7.2f, 180f, Street);
            Put(p, "bench", 6f, mid - 7.2f, 180f, Street);
            Put(p, "picnic", -11.5f, mid - 2f, 12f, Street);
            Put(p, "picnic", 12f, mid + 6f, -20f, Street);
            Flat(p, -0.9f, 0.9f, -0.05f, mid - 6f, 0.07f, Surface.Paving, MeshBatch.White);
            Solid(d, 0f, (mid - 6f) * 0.5f, 0.9f, (mid - 6f) * 0.5f);
            gates.Add(World(d, 0f, 0f));
            float hw = d.width * 0.5f;
            for (int i = 0; i < 5; i++) Grow(GardenTrees[i], World(d, -hw + 3f + i * (d.width - 6f) / 4f, d.depth - 3f), 1f + Roll(i, 17) * 0.3f, 7100 + i);
            Grow("maple", World(d, -hw + 3.5f, 5f), 1f, 7110);
            Grow("linden", World(d, hw - 3.5f, 5f), 1f, 7111);
        }

        // ---------------------------------------------------------------- fences

        void FenceIn(PlotData d, Plot p, Paints paints)
        {
            float hw = d.width * 0.5f - 0.25f;
            var wood = new Paints { wall = new Color32(226, 206, 182, 255), roof = paints.roof, accent = Iron };
            string front = FenceModel(d.fence);
            bool shop = d.building.StartsWith("shop_");
            // Back and sides: boards behind the house, the front fence's kind (or a hedge) beside the front garden.
            string sides = front ?? "hedge_low";
            float turn = Mathf.Min(d.setback + 4f, d.depth * 0.5f);
            Run(p, "fence_board", new Vector2(-hw, turn), new Vector2(-hw, d.depth - 0.25f), wood);
            Run(p, "fence_board", new Vector2(hw, turn), new Vector2(hw, d.depth - 0.25f), wood);
            Run(p, "fence_board", new Vector2(-hw, d.depth - 0.25f), new Vector2(hw, d.depth - 0.25f), wood);
            if (shop) return;
            Run(p, sides, new Vector2(-hw, 0.3f), new Vector2(-hw, turn), wood);
            Run(p, sides, new Vector2(hw, 0.3f), new Vector2(hw, turn), wood);
            // Neighbours' hedges grow into each other; fences end at their own posts.
            float reach = front == "hedge_low" ? hw + 0.3f : hw;
            if (front != null) Run(p, front, new Vector2(-reach, 0.3f), new Vector2(reach, 0.3f), wood);
        }

        static string FenceModel(string fence)
        {
            switch (fence)
            {
                case "picket": return "fence_picket";
                case "hedge": return "hedge_low";
                case "iron": return "fence_iron";
                case "wall": return "fence_wall";
                case "board": return "fence_board";
                default: return null;
            }
        }

        /// <summary>A line of 2 m panels between two points of a plot, leaving gaps at paths and driveways.</summary>
        void Run(Plot p, string model, Vector2 a, Vector2 b, Paints paints)
        {
            float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
            var dir = (b - a) / len;
            float yaw = Mathf.Atan2(-dir.y, dir.x) * 180f / Mathf.PI;
            for (int i = 0; i < n; i++)
            {
                var q = a + dir * (len * i / n);
                var mid = a + dir * (len * (i + 0.5f) / n);
                if (AtGate(World(p.data, mid.x, mid.y))) continue;
                if (Lived(p.data) && model != "hedge_low")
                {
                    // Put back by hand once or twice: no panel quite in line with the next, each with its own weather.
                    int k = p.data.id * 97 + i * 7 + (int)(a.x * 3f + b.y * 5f);
                    var worn = paints; worn.wall = Faded(paints.wall, k, 87); float grey = 0.80f + 0.20f * Roll(k, 88);
                    worn.wall = new Color32((byte)(worn.wall.r * grey), (byte)(worn.wall.g * grey), (byte)(worn.wall.b * grey), 255);
                    string old = model + "_old";
                    Put(p, Roll(k, 85) < 0.16f && lib.Has(old) ? old : model, q.x, q.y, yaw + (Roll(k, 89) - 0.5f) * 2.6f, worn, true, false, -0.05f * Roll(k, 90));
                }
                else Put(p, model, q.x, q.y, yaw, paints);
                if (Lived(p.data) && model == "hedge_low") Shoots(p.data, mid, i + (int)(a.x + b.y * 3f));
                Uncut(p.data, q, q + dir * (len / n), model == "fence_board" ? 0.45f : 0.6f, 0.16f, model == "fence_board" ? 11 : 7);
            }
        }

        bool AtGate(Vector3 w)
        {
            foreach (var g in gates)
            {
                float dx = g.x - w.x, dz = g.z - w.z;
                if (dx * dx + dz * dz < 1.75f * 1.75f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- the square

        void Square(SquareData s)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f;
            var c = new Vector3(s.x, Ground(s.x, s.z), s.z);
            zones.Add(new Zone { centre = c, half = new Vector2(hw, hd), lawn = true });
            var d = new PlotData { id = 0, x = s.x, z = s.z - hd, yaw = 0f, width = s.width, depth = s.depth, building = "townhall", fence = "none" };
            var p = new Plot { data = d, origin = new Vector3(d.x, c.y, d.z) };
            plots.Add(p);

            // Town hall at the north side looking down Main Street over the fountain.
            var hall = new Paints { wall = ModelLibrary.Hex("#EFE6D2"), roof = ModelLibrary.Hex("#AEB9C2"), accent = ModelLibrary.Hex("#2F5D50") };
            float hallBack = s.depth - 9f;
            Put(p, "townhall", 0f, hallBack, 0f, hall);
            Solid(d, 0f, hallBack - 1f, 13f, 8f);

            var stone = MeshBatch.White;
            const float h = 0.07f;
            float mid = s.depth * 0.42f;
            // A round-cornered court about the fountain, and paths to all four sides.
            Flat(p, -11f, 11f, mid - 8f, mid + 8f, h, Surface.Cobble, stone);
            Flat(p, -8f, 8f, mid - 11f, mid - 8f, h, Surface.Cobble, stone);
            Flat(p, -8f, 8f, mid + 8f, mid + 11f, h, Surface.Cobble, stone);
            Flat(p, -2.6f, 2.6f, -0.05f, mid - 11f, h, Surface.Paving, stone);
            Flat(p, -3.6f, 3.6f, mid + 11f, hallBack - 9f, h, Surface.Paving, stone);
            Flat(p, -hw, -11f, mid - 1.6f, mid + 1.6f, h, Surface.Paving, stone);
            Flat(p, 11f, hw, mid - 1.6f, mid + 1.6f, h, Surface.Paving, stone);
            Solid(d, 0f, mid, 11f, 11f);
            Solid(d, 0f, (mid - 11f) * 0.5f, 2.6f, (mid - 11f) * 0.5f);
            Solid(d, 0f, (mid + hallBack) * 0.5f, 3.6f, (hallBack - mid) * 0.5f);
            Solid(d, 0f, mid, hw, 1.6f);
            Put(p, "fountain", 0f, mid, 0f, Street, true, false, h);

            // Benches look at the fountain; lamps and planters between them.
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.PI / 180f;
                float x = Mathf.Sin(a) * 9.6f, z = Mathf.Cos(a) * 9.6f;
                Put(p, "bench", x, mid + z, YawTo(new Vector3(-x, 0f, -z)), Street, true, false, h);
                Put(p, "lamp", Mathf.Sign(x) * 10.2f, mid + Mathf.Sign(z) * 3.2f, 0f, Street, true, false, h);
                glows.Add(new Glow { at = World(d, Mathf.Sign(x) * 10.2f, mid + Mathf.Sign(z) * 3.2f), radius = 6.5f });
                Put(p, "planter", Mathf.Sign(x) * 4.6f, mid + Mathf.Sign(z) * 10.2f, 0f, Street, true, false, h);
            }
            Put(p, "bin", 9.4f, mid + 9.4f, 0f, Street, false, false, h);
            Put(p, "bin", -9.4f, mid - 9.4f, 0f, Street, false, false, h);
            Put(p, "gazebo", -hw + 11f, mid + 17f, 0f, new Paints { wall = stone, roof = ModelLibrary.Hex("#C99B7E"), accent = Iron });
            Solid(d, -hw + 11f, mid + 17f, 3.6f, 3.6f);
            for (int i = 0; i < 3; i++) Put(p, "picnic", hw - 9f - i * 5f, mid + 14f + i % 2 * 6f, i * 35f, Street);
            for (int i = -2; i <= 2; i++) if (i != 0) Put(p, "bollard", i * 1.1f, 0.7f, 0f, Street, false, false, h);

            // Trees round the lawn, none in the view up Main Street.
            string[] kinds = { "linden", "oak", "maple", "birch", "maple", "linden", "oak", "birch" };
            int k = 0;
            foreach (float x in new[] { -hw + 4.5f, -hw + 17f, -hw + 30f, hw - 30f, hw - 17f, hw - 4.5f })
            {
                Grow(kinds[k % kinds.Length], World(d, x, 5f), 1.05f + Roll(k, 41) * 0.35f, 8000 + k); k++;
                if (Mathf.Abs(x) > hw - 20f) { Grow(kinds[k % kinds.Length], World(d, x, s.depth - 6f), 1.1f + Roll(k, 41) * 0.3f, 8000 + k); k++; }
            }
            foreach (float z in new[] { mid - 13f, mid + 13f, mid + 30f })
            {
                Grow(kinds[k % kinds.Length], World(d, -hw + 5f, z), 1.1f + Roll(k, 41) * 0.3f, 8000 + k); k++;
                Grow(kinds[k % kinds.Length], World(d, hw - 5f, z), 1.1f + Roll(k, 41) * 0.3f, 8000 + k); k++;
            }
            // Flower beds along the main path and before the hall.
            foreach (float x in new[] { -4.4f, 4.4f })
            {
                Flat(p, x - 0.9f, x + 0.9f, 3f, mid - 13f, 0.05f, Surface.Soil, stone, 0.9f);
                Solid(d, x, (mid - 10f) * 0.5f, 0.9f, (mid - 16f) * 0.5f);
                for (float z = 4f; z < mid - 13.5f; z += 1.5f) Grow("flowers", World(d, x, z), 0.95f, 8200 + (int)(z * 10f) + (x > 0f ? 1 : 0));
                for (float z = -5f; z <= 5f; z += 1.6f) Grow("shrub", World(d, Mathf.Sign(x) * (8.2f + (z + 5f) * 0.4f), hallBack - 5.4f), 0.8f, 8300 + (int)(z * 10f) + (x > 0f ? 1 : 0));
            }
        }

        // ---------------------------------------------------------------- along the streets

        bool NearGate(Vector3 p, float r)
        {
            foreach (var g in gates)
            {
                float dx = g.x - p.x, dz = g.z - p.z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        void AlongStreet(RoadNet.Edge e)
        {
            var road = e.road;
            float a = e.trimFrom + 7f, b = e.Length - e.trimTo - 7f;
            Vector3 Side(float s, float side, float d, float y)
            {
                var dir = e.Dir(s);
                return e.At(s) + new Vector3(dir.z, 0f, -dir.x) * side * (e.Half + d) + Vector3.up * y;
            }
            float FaceRoad(float s, float side) { var dir = e.Dir(s); return YawTo(new Vector3(-dir.z, 0f, dir.x) * side); }

            if (e.Flyover)
            {
                int k = 0;
                for (float s = 10f; s < e.Length - 6f; s += 24f, k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    Piece("tall_lamp", Side(s, side, 1.87f, 0.95f), FaceRoad(s, side), Paints.None);
                }
                foreach (float s in StreetMesher.Piers(e)) zones.Add(new Zone { centre = e.At(s), half = new Vector2(1.5f, 6f), yaw = 0f });
                return;
            }
            if (e.Street)
            {
                float mid = StreetMesher.KerbTop + 0.78f;
                int k = 0;
                for (float s = a; s < b; s += 11f, k++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float t = s + (side > 0f ? 0f : 5.5f);
                        if (t > b) continue;
                        var p = Side(t, side, mid, StreetMesher.WalkHeight);
                        if (NearGate(p, 5.6f)) continue;
                        if (UnderDeck(p)) continue;
                        for (int i = 0; i < 6; i++)
                        {
                            float turn = i * 1.05f + t, out1 = 0.24f + Roll((int)(p.x * 5f + p.z * 9f) + i, 76) * 0.22f;
                            Tuft(p.x + Mathf.Cos(turn) * out1, p.z + Mathf.Sin(turn) * out1, p.y - Ground(p.x, p.z), 6);
                        }
                        bool lamp = (k + (side > 0f ? 0 : 1)) % 3 == 0;
                        Footings.Disc(BlockAt(p).near, p, Rise(e, t), lamp ? 0.2f : 0.56f, lamp ? 0.5f : 0.77f, lamp ? 1f : 1.9f, Surface.Lawn, lamp ? 0.42f : 0.22f, 0.9f, (int)(p.x * 7f + p.z * 3f));
                        if (lamp) Piece("lamp", p, 0f, Street);
                        else Grow(Street3[Hash(road.id, 3) % Street3.Length], p, 0.82f + Roll((int)(p.x * 7f + p.z * 13f), 19) * 0.22f, (int)(p.x * 31f + p.z * 17f));
                    }
                }
                // The strip between kerb and pavement: tufts lean over both its edges and stand round the trees and lamps.
                foreach (float side in new[] { -1f, 1f })
                    for (float s = e.trimFrom + 2f; s < e.Length - e.trimTo - 2f; s += 0.7f)
                    {
                        float roll = Roll((int)(s * 77f) + road.id * 91, side > 0f ? 74 : 75);
                        if (roll > 0.72f) continue;
                        bool inner = roll < 0.36f;
                        var p = Side(s + roll, side, inner ? StreetMesher.KerbTop + 0.05f : StreetMesher.VergeEnd - 0.05f, StreetMesher.WalkHeight - (inner ? 0.02f : 0f));
                        if (!NearGate(p, 3.4f)) Tuft(p.x, p.z, p.y - Ground(p.x, p.z), 1);
                    }
                // A speed sign and a bench now and then on the pavement.
                if (b - a > 40f)
                {
                    float s = (a + b) * 0.5f + 3f;
                    var p = Side(s, 1f, StreetMesher.VergeEnd + 1.6f, StreetMesher.WalkHeight);
                    if (!NearGate(p, 5f) && !UnderDeck(p))
                    {
                        Piece("bench", p, FaceRoad(s, 1f), Street);
                        LowPart("bench", out var min, out var max);
                        Footings.Under(BlockAt(p).near, p, FaceRoad(s, 1f), Rise(e, s), (max.x - min.x) * 0.5f, (max.z - min.z) * 0.5f, 0.32f, Surface.Paving, 0.55f, 1f);
                    }
                    p = Side(a - 2f, 1f, StreetMesher.KerbTop + 0.3f, StreetMesher.WalkHeight);
                    var dir = e.Dir(a);
                    Piece("sign_limit", p, YawTo(-dir), Paints.None);
                }
                return;
            }
            if (road.kind == "main")
            {
                // Country road: tall lights on one side near the town, trees now and then set back from it.
                int k = 0;
                for (float s = a + 6f; s < b; s += 13f, k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    var p = Side(s, side, 5.5f + Roll(k, road.id) * 3f, 0f);
                    if (Taken(p.x, p.z, 2.5f)) continue;
                    Grow(k % 3 == 0 ? "poplar" : k % 3 == 1 ? "oak" : "linden", p, 0.95f + Roll(k, road.id + 7) * 0.3f, road.id * 1000 + k);
                }
            }
        }

        /// <summary>The way a street runs at s; y is how much it climbs to a metre.</summary>
        static Vector3 Rise(RoadNet.Edge e, float s)
        {
            float a = Mathf.Max(0f, s - 0.7f), b = Mathf.Min(e.Length, s + 0.7f);
            var d = e.Dir(s);
            d.y = (e.At(b).y - e.At(a).y) / Mathf.Max(0.1f, b - a);
            return d;
        }

        bool UnderDeck(Vector3 p)
        {
            foreach (var e in net.edges)
            {
                if (!e.Flyover) continue;
                float d = MapLayout.NearestOnRoad(e.road, p.x, p.z, 9f, out _, out _);
                if (d < 8f) return true;
            }
            return false;
        }

        /// <summary>Is this spot on a plot, a road or anything built?</summary>
        public bool Taken(float x, float z, float margin)
        {
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                float w = r.width * 0.5f + margin + (r.kind == "street" ? StreetMesher.WalkEnd : r.kind == "flyover" ? 2.2f : 1.2f);
                if (MapLayout.NearestOnRoad(r, x, z, w, out _, out _) < w) return true;
            }
            foreach (var zn in zones) if (In(zn, x, z, margin)) return true;
            return false;
        }

        /// <summary>Bare ground only: roads, houses, paths and beds. Lawns are fine.</summary>
        public bool Bare(float x, float z, float margin)
        {
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                float w = r.width * 0.5f + margin + (r.kind == "street" ? StreetMesher.WalkEnd : r.kind == "flyover" ? 2.2f : 0.5f);
                if (MapLayout.NearestOnRoad(r, x, z, w, out _, out _) < w) return true;
            }
            foreach (var zn in zones) if (!zn.lawn && In(zn, x, z, margin)) return true;
            return false;
        }

        public bool Lawn(float x, float z, float margin)
        {
            foreach (var zn in zones) if (zn.lawn && In(zn, x, z, margin)) return true;
            return false;
        }

        static bool In(Zone zn, float x, float z, float margin)
        {
            float a = zn.yaw * Mathf.PI / 180f, s = Mathf.Sin(a), c = Mathf.Cos(a), dx = x - zn.centre.x, dz = z - zn.centre.z;
            return Mathf.Abs(dx * c - dz * s) < zn.half.x + margin && Mathf.Abs(dx * s + dz * c) < zn.half.y + margin;
        }

        static readonly Dictionary<string, string> NamePlates = new Dictionary<string, string>
        {
            { "Station Road", "street1" }, { "Main Street", "street2" }, { "Maple Street", "street3" }, { "Orchard Lane", "street4" },
            { "Garden Street", "street5" }, { "Hillside Lane", "street6" }, { "Willow Lane", "street7" }, { "Mill Lane", "street8" },
            { "Park Row", "street9" }, { "Bell Street", "street10" }, { "Meadow Lane", "street11" },
        };

        void JunctionSigns(RoadNet.Node n)
        {
            bool town = n.arms.Exists(a => a.edge.Street);
            if (!town) return;
            var done = new HashSet<string>();
            for (int i = 0; i < n.arms.Count; i++)
            {
                var a = n.arms[i];
                var d = new Vector3(a.dir.x, 0f, a.dir.y);
                // Standing on the right of traffic coming towards the junction (that is the arm's left, looking out).
                var side = new Vector3(-d.z, 0f, d.x);
                float s = a.atStart ? a.trim + 5.2f : a.edge.Length - a.trim - 5.2f;
                var at = a.edge.At(s) + side * (a.edge.Half + 0.5f) + Vector3.up * StreetMesher.WalkHeight;
                bool through = n.arms.Exists(b => b != a && Vector2.Dot(b.dir, a.dir) < -0.95f && b.edge.road.id == a.edge.road.id);
                if (a.edge.Street && !through) Piece("sign_stop", at, YawTo(d), Paints.None);
                else if (a.edge.Street && a.edge.road.id == 5) Piece("sign_crossing", at, YawTo(d), Paints.None);
                if (a.edge.road.name != null && done.Add(a.edge.road.name) && NamePlates.TryGetValue(a.edge.road.name, out var plate) && lib.Has(plate))
                {
                    var c = a.edge.At(a.atStart ? a.trim : a.edge.Length - a.trim) - side * (a.edge.Half + 1.2f) + Vector3.up * StreetMesher.WalkHeight;
                    Piece(plate, c, YawTo(side), new Paints { wall = MeshBatch.White, roof = MeshBatch.White, accent = Iron });
                }
            }
        }
    }
}
