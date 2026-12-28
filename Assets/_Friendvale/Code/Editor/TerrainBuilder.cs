using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Friendvale.EditorTools.BuildingKit;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The land itself, one Unity terrain per 128 m cell, made from the map data:
    /// - height from MapLayout.HeightAt (the same numbers the game uses),
    /// - ground painted from the land kinds (grass, dry grass, fallen leaves and needles, rock),
    ///   with rock showing where slopes are steep,
    /// - grass clumps and flowers near the player (instanced, thinned by quality level),
    /// - trees and rocks as each land kind asks, never on roads or in houses and fields.
    /// Four ground layers keep each terrain to one drawing pass on phones.
    /// </summary>
    public static class TerrainBuilder
    {
        const int HeightRes = 129;       // 1 m between height samples
        const int PaintRes = 128;        // 1 m ground paint
        const int DetailRes = 128;       // 1 m grass and flower cells
        const float MinY = -30f, HeightRange = 90f;

        static TerrainLayer[] layers;
        static Material terrainMat;
        static DetailPrototype[] details;
        static string[] detailColors;    // flower colour per detail layer (index 0 is grass)

        public static void Prepare(string dir)
        {
            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(dir).Replace('\\', '/'), System.IO.Path.GetFileName(dir));
            layers = new[]
            {
                Layer(dir, "Grass", "Ground", 5f, Color.white),
                Layer(dir, "DryGrass", "Ground", 5f, new Color(1.25f, 1.05f, 0.62f)),
                Layer(dir, "ForestFloor", "Leaves", 3f, new Color(0.85f, 0.85f, 0.85f)),
                Layer(dir, "Rock", "Rock", 6f, Color.white),
            };

            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            terrainMat = new Material(shader) { name = "TerrainLit", enableInstancing = true };
            terrainMat.EnableKeyword("_NORMALMAP");
            terrainMat.SetFloat("_EnableInstancedPerPixelNormal", 1f);
            terrainMat.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
            AssetDatabase.CreateAsset(terrainMat, dir + "/TerrainLit.mat");

            var list = new List<DetailPrototype> { Detail(TreeKit.GrassPrefab, 0.8f, 1.3f) };
            var colors = new List<string> { null };
            foreach (var c in MapLayout.FlowerColors)
            {
                if (!TreeKit.FlowerPrefabs.TryGetValue(c, out var prefab)) continue;
                list.Add(Detail(prefab, 0.8f, 1.2f));
                colors.Add(c);
            }
            details = list.ToArray();
            detailColors = colors.ToArray();
        }

        static TerrainLayer Layer(string dir, string name, string slot, float tile, Color tint)
        {
            string tex = $"{ProjectSetup.Root}/Art/Textures/{slot}";
            var layer = new TerrainLayer
            {
                name = name,
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "/albedo.jpg"),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "/normal.jpg"),
                tileSize = new Vector2(tile, tile),
                diffuseRemapMin = Vector4.zero,
                diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f),
                normalScale = 1f,
                metallic = 0f,
                smoothness = 0.05f,
            };
            if (layer.diffuseTexture == null) Debug.LogWarning($"[Friendvale] Ground texture missing for {name} ({slot}).");
            AssetDatabase.CreateAsset(layer, $"{dir}/{name}.terrainlayer");
            return layer;
        }

        static DetailPrototype Detail(GameObject prefab, float minSize, float maxSize)
        {
            return new DetailPrototype
            {
                prototype = prefab,
                usePrototypeMesh = true,
                useInstancing = true,
                renderMode = DetailRenderMode.VertexLit,
                minWidth = minSize, maxWidth = maxSize,
                minHeight = minSize, maxHeight = maxSize,
                noiseSpread = 0.3f,
                healthyColor = Color.white,
                dryColor = new Color(0.92f, 0.9f, 0.8f),
            };
        }

        /// The terrain for one cell, with its ground paint, grass and flowers. Returns the terrain's object.
        public static GameObject Cell(int cx, int cz, string dir)
        {
            var map = MapLayout.Current;
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;
            var kinds = map.landKinds;
            var w = new float[kinds.Length];

            var data = new TerrainData { heightmapResolution = HeightRes };
            data.size = new Vector3(MapLayout.CellSize, HeightRange, MapLayout.CellSize);
            var h = new float[HeightRes, HeightRes];
            float step = MapLayout.CellSize / (HeightRes - 1);
            for (int z = 0; z < HeightRes; z++)
            for (int x = 0; x < HeightRes; x++)
                h[z, x] = Mathf.Clamp01((MapLayout.HeightAt(ox + x * step, oz + z * step) - MinY) / HeightRange);
            data.SetHeights(0, 0, h);

            data.terrainLayers = layers;
            data.alphamapResolution = PaintRes;
            var paint = new float[PaintRes, PaintRes, 4];
            float ps = MapLayout.CellSize / PaintRes;
            for (int z = 0; z < PaintRes; z++)
            for (int x = 0; x < PaintRes; x++)
            {
                float wx = ox + (x + 0.5f) * ps, wz = oz + (z + 0.5f) * ps;
                MapLayout.LandAt(wx, wz, w);
                float g = 0f, d = 0f, f = 0f, r = 0f;
                for (int k = 0; k < kinds.Length; k++)
                {
                    if (w[k] <= 0f) continue;
                    var m = kinds[k].ground;
                    float sum = Mathf.Max(0.001f, m.grass + m.dry + m.forest + m.rock);
                    g += w[k] * m.grass / sum; d += w[k] * m.dry / sum; f += w[k] * m.forest / sum; r += w[k] * m.rock / sum;
                }
                // Natural unevenness, and rock on steep ground.
                float n = TreeKit.Noise(wx / 23f, wz / 23f, 1 << 16, 61);
                d *= 0.6f + 0.8f * n;
                g *= 1.2f - 0.4f * n;
                float slope = Slope(wx, wz);
                r += Mathf.Clamp01((slope - 0.45f) * 2.5f) * 2f;
                float total = g + d + f + r;
                paint[z, x, 0] = g / total; paint[z, x, 1] = d / total; paint[z, x, 2] = f / total; paint[z, x, 3] = r / total;
            }
            data.SetAlphamaps(0, 0, paint);

            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.SetDetailResolution(DetailRes, 16);
            data.detailPrototypes = details;
            var layersOut = new int[details.Length][,];
            for (int i = 0; i < details.Length; i++) layersOut[i] = new int[DetailRes, DetailRes];
            float ds = MapLayout.CellSize / DetailRes;
            for (int z = 0; z < DetailRes; z++)
            for (int x = 0; x < DetailRes; x++)
            {
                float wx = ox + (x + 0.5f) * ds, wz = oz + (z + 0.5f) * ds;
                if (Blocked(wx, wz, 0.6f)) continue;
                MapLayout.LandAt(wx, wz, w);
                int hash = Hash(cx * 1000003 + cz * 7919 + z * DetailRes + x, 71);
                float roll = (hash % 1000) / 1000f;
                float grass = 0f;
                for (int k = 0; k < kinds.Length; k++) grass += w[k] * kinds[k].grass;
                grass *= 0.65f * (0.5f + TreeKit.Noise(wx / 9f, wz / 9f, 1 << 16, 83));
                if (roll < grass) layersOut[0][z, x] = 1;
                float roll2 = ((hash / 1000) % 1000) / 1000f;
                for (int i = 1; i < details.Length; i++)
                {
                    float fl = 0f;
                    for (int k = 0; k < kinds.Length; k++)
                        foreach (var fg in kinds[k].flowers ?? System.Array.Empty<FlowerGrowth>())
                            if (fg.color == detailColors[i]) fl += w[k] * fg.density;
                    // Flowers grow in drifts, not evenly.
                    fl *= 0.35f * Mathf.Clamp01(TreeKit.Noise(wx / 14f + i * 7f, wz / 14f, 1 << 16, 90 + i) * 2.2f - 0.6f);
                    if (roll2 < fl) { layersOut[i][z, x] = 1; break; }
                }
            }
            for (int i = 0; i < details.Length; i++) data.SetDetailLayer(0, 0, i, layersOut[i]);

            AssetDatabase.CreateAsset(data, $"{dir}/Land_{cx:00}_{cz:00}.asset");

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = $"Land {cx},{cz}";
            go.transform.position = new Vector3(ox, MinY, oz);
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = terrainMat;
            t.drawInstanced = true;
            t.allowAutoConnect = true;
            t.groupingID = 0;
            t.heightmapPixelError = 6f;
            t.basemapDistance = 70f;
            t.detailObjectDistance = 40f;
            t.detailObjectDensity = 1f;
            t.shadowCastingMode = ShadowCastingMode.Off;
            t.drawTreesAndFoliage = true;
            go.AddComponent<Friendvale.TerrainQuality>();
            return go;
        }

        /// Trees and rocks for one cell, as its land kinds ask.
        public static void Grow(int cx, int cz, System.Action<GameObject> place)
        {
            var map = MapLayout.Current;
            var kinds = map.landKinds;
            var w = new float[kinds.Length];
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;

            const float treeStep = 4f; // one chance per 16 m²
            for (float z = oz + treeStep / 2f; z < oz + MapLayout.CellSize; z += treeStep)
            for (float x = ox + treeStep / 2f; x < ox + MapLayout.CellSize; x += treeStep)
            {
                int hash = Hash((int)x * 92821 + (int)z * 31, 7);
                float px = x + ((hash % 37) / 37f - 0.5f) * treeStep, pz = z + (((hash / 37) % 37) / 37f - 0.5f) * treeStep;
                MapLayout.LandAt(px, pz, w);
                float expected = 0f;
                for (int k = 0; k < kinds.Length; k++)
                    foreach (var tg in kinds[k].trees ?? System.Array.Empty<TreeGrowth>())
                        expected += w[k] * tg.perHectare;
                float chance = expected * treeStep * treeStep / 10000f;
                float roll = ((hash / 1369) % 10000) / 10000f;
                if (roll >= chance) continue;
                if (Blocked(px, pz, 3.5f) || NearSettlement(map, px, pz)) continue;

                // Which tree: pick by each kind's share at this spot.
                float pick = roll / chance * expected, run = 0f;
                string species = "oak";
                for (int k = 0; k < kinds.Length && run <= pick; k++)
                    foreach (var tg in kinds[k].trees ?? System.Array.Empty<TreeGrowth>())
                    {
                        run += w[k] * tg.perHectare;
                        if (run > pick) { species = tg.species; break; }
                    }
                float size = 0.8f + ((hash / 7) % 9) * 0.06f;
                place(MakeTree(species, new Vector3(px, 0f, pz), size, hash));
            }

            const float rockStep = 6f;
            for (float z = oz + rockStep / 2f; z < oz + MapLayout.CellSize; z += rockStep)
            for (float x = ox + rockStep / 2f; x < ox + MapLayout.CellSize; x += rockStep)
            {
                int hash = Hash((int)x * 6271 + (int)z * 17, 13);
                float px = x + ((hash % 29) / 29f - 0.5f) * rockStep, pz = z + (((hash / 29) % 29) / 29f - 0.5f) * rockStep;
                MapLayout.LandAt(px, pz, w);
                float perHa = 0f;
                for (int k = 0; k < kinds.Length; k++) perHa += w[k] * kinds[k].rocksPerHectare;
                perHa += Mathf.Clamp01((Slope(px, pz) - 0.45f) * 2.5f) * 30f;
                float chance = perHa * rockStep * rockStep / 10000f;
                if (((hash / 841) % 10000) / 10000f >= chance) continue;
                if (Blocked(px, pz, 1.5f) || NearSettlement(map, px, pz)) continue;
                float size = 0.5f + ((hash / 7) % 10) * 0.22f;
                place(Rock(new Vector3(px, 0f, pz), size, hash));
            }
        }

        static float Slope(float x, float z)
        {
            float hx = MapLayout.HeightAt(x + 1f, z) - MapLayout.HeightAt(x - 1f, z);
            float hz = MapLayout.HeightAt(x, z + 1f) - MapLayout.HeightAt(x, z - 1f);
            return Mathf.Sqrt(hx * hx + hz * hz) * 0.5f;
        }

        /// Roads, the plaza, houses and fields: nothing grows there.
        static bool Blocked(float x, float z, float margin)
        {
            var map = MapLayout.Current;
            foreach (var road in map.roads)
                if (road.built && MapLayout.DistanceToRoad(road, x, z) < road.width / 2f + margin) return true;
            if (map.town.built)
            {
                float half = map.town.plazaSize / 2f + margin;
                if (Mathf.Abs(x - map.town.x) < half && Mathf.Abs(z - map.town.z) < half) return true;
            }
            return IsClear(x, z, margin);
        }

        /// Wild trees and rocks keep out of the town and village centres (they plant their own).
        static bool NearSettlement(MapData map, float x, float z)
        {
            if (MapLayout.Distance(x, z, map.town.x, map.town.z) < map.town.radius + 10f) return true;
            foreach (var v in map.villages)
                if (v.built && MapLayout.Distance(x, z, v.x, v.z) < v.radius + 15f) return true;
            return false;
        }
    }
}
