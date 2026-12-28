using System.Collections.Generic;
using System.IO;
using Friendvale.World.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static Friendvale.EditorTools.BuildingKit;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Builds the world from the map data (Data/World/map.json, see docs/map/README.md):
    /// one always-loaded World scene (sun, sky, player, camera, streamer) and one additive scene
    /// per 128 m cell with that cell's ground, roads, buildings, trees and props.
    /// Only what the data marks "built" is made; cells cover those parts plus a ring of open
    /// countryside. Everything comes from the data and whole-number hashing, so a rebuild gives
    /// the same world and the same ids.
    /// </summary>
    public static class WorldBuilder
    {
        const string Root = ProjectSetup.Root;
        public const string MapDataPath = Root + "/Data/World/map.json";
        public const string WorldScenePath = Root + "/Scenes/World.unity";
        const string CellsDir = Root + "/Scenes/Cells";

        static readonly Dictionary<long, Scene> cellScenes = new Dictionary<long, Scene>();
        static readonly HashSet<long> cells = new HashSet<long>();

        static long Key(int cx, int cz) => ((long)cx << 32) | (uint)cz;

        public static MapData LoadMap()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(MapDataPath);
            if (file == null) throw new System.Exception("Map data not found: " + MapDataPath);
            var map = JsonUtility.FromJson<MapData>(file.text);
            var problems = MapLayout.Validate(map);
            if (problems.Count > 0) throw new System.Exception("Map data has problems:\n- " + string.Join("\n- ", problems));
            return map;
        }

        public static void Build(bool takePictures)
        {
            var map = LoadMap();
            MapLayout.Use(map);
            Debug.Log("[Friendvale] Building the world from the map data.");
            cellScenes.Clear();
            cells.Clear();

            BuildingKit.Prepare();
            ProjectSetup.RemakeFolder(CellsDir);

            var world = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Unity won't open another new scene beside an unsaved one, so every scene gets its file at once.
            EditorSceneManager.SaveScene(world, WorldScenePath);
            var cam = BuildWorldScene();

            ChooseCells(map);
            foreach (var key in cells) BuildGround((int)(key >> 32), (int)(key & 0xffffffff));
            foreach (var road in map.roads) if (road.built) BuildRoad(road);

            SettlementBuilder.place = Place;
            if (map.town.built) SettlementBuilder.BuildTown(map.town);
            foreach (var v in map.villages) if (v.built) SettlementBuilder.BuildVillage(v);
            BuildCountryTrees(map);

            if (takePictures) TakePictures(cam);

            var buildScenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(WorldScenePath, true) };
            foreach (var scene in cellScenes.Values)
            {
                string path = $"{CellsDir}/{scene.name}.unity";
                EditorSceneManager.SaveScene(scene, path);
                buildScenes.Add(new EditorBuildSettingsScene(path, true));
            }
            foreach (var scene in cellScenes.Values) EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(world);
            EditorSceneManager.SaveScene(world, WorldScenePath);
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Friendvale] World built: {cellScenes.Count} cells.");
        }

        /// Cells that hold built things, plus one ring of countryside around them.
        static void ChooseCells(MapData map)
        {
            var core = new HashSet<long>();
            void Around(float x, float z, float radius)
            {
                MapLayout.CellOf(x - radius, z - radius, out int x0, out int z0);
                MapLayout.CellOf(x + radius, z + radius, out int x1, out int z1);
                for (int cz = z0; cz <= z1; cz++) for (int cx = x0; cx <= x1; cx++) core.Add(Key(cx, cz));
            }
            if (map.town.built) Around(map.town.x, map.town.z, map.town.radius + map.terrain.flattenBlend);
            foreach (var v in map.villages) if (v.built) Around(v.x, v.z, v.radius + map.terrain.flattenBlend);
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                for (int i = 0; i + 1 < r.points.Length; i++)
                for (float t = 0f; t <= 1f; t += 0.05f)
                    Around(Mathf.Lerp(r.points[i].x, r.points[i + 1].x, t), Mathf.Lerp(r.points[i].z, r.points[i + 1].z, t), 10f);
            }
            foreach (var key in core)
            {
                int cx = (int)(key >> 32), cz = (int)(key & 0xffffffff);
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x >= 0 && z >= 0 && x < MapLayout.CellsPerSide && z < MapLayout.CellsPerSide) cells.Add(Key(x, z));
                }
            }
        }

        // ---------------------------------------------------------------- world scene

        static Camera BuildWorldScene()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<Friendvale.CameraQuality>();
            camGo.AddComponent<Friendvale.FrameTimer>();

            var mood = new GameObject("SkyMood").AddComponent<Friendvale.SkyMood>();
            mood.sun = sun;
            mood.looks = SkyBuilder.MakeLooks(ProjectSetup.Root + "/Art/World/Materials");
            mood.Apply();
            ProjectSetup.CreateColorVolume();

            var player = new GameObject("Player");
            var body = player.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.35f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.slopeLimit = 50f;
            body.stepOffset = 0.45f;
            var look = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            look.name = "Body";
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(player.transform, false);
            look.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            look.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            look.GetComponent<Renderer>().sharedMaterial = Mat("Coat");
            var controller = player.AddComponent<Friendvale.PlayerController>();
            controller.cameraTransform = camGo.transform;

            var systems = new GameObject("World");
            var streamer = systems.AddComponent<Friendvale.CellStreamer>();
            var start = systems.AddComponent<Friendvale.WorldStart>();
            start.mapFile = AssetDatabase.LoadAssetAtPath<TextAsset>(MapDataPath);
            start.streamer = streamer;
            start.player = controller;
            var town = MapLayout.Current.town;
            start.spawnX = town.x;
            start.spawnZ = town.z - town.plazaSize * 0.4f;
            return cam;
        }

        // ---------------------------------------------------------------- cells

        static Scene CellScene(int cx, int cz)
        {
            long key = Key(cx, cz);
            if (!cellScenes.TryGetValue(key, out var scene))
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, $"{CellsDir}/{MapLayout.CellSceneName(cx, cz)}.unity");
                cellScenes[key] = scene;
            }
            return scene;
        }

        /// Moves a finished object into the cell its anchor point falls in.
        static void Place(GameObject go) => PlaceAt(go, go.transform.position);

        static void PlaceAt(GameObject go, Vector3 anchor)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            MapLayout.CellOf(anchor.x, anchor.z, out int cx, out int cz);
            if (!cells.Contains(Key(cx, cz)))
            {
                Debug.LogWarning($"[Friendvale] {go.name} is outside the built cells; left out.");
                Object.DestroyImmediate(go);
                return;
            }
            SceneManager.MoveGameObjectToScene(go, CellScene(cx, cz));
        }

        // ---------------------------------------------------------------- ground

        static void BuildGround(int cx, int cz)
        {
            const int n = 32;
            float step = MapLayout.CellSize / n;
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize;
            var v = new Vector3[(n + 1) * (n + 1)];
            var uv = new Vector2[v.Length];
            var nrm = new Vector3[v.Length];
            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                float wx = ox + x * step, wz = oz + z * step;
                int i = z * (n + 1) + x;
                v[i] = new Vector3(x * step, Ground(wx, wz), z * step);
                uv[i] = new Vector2(wx / 6f, wz / 6f);
                float hx = Ground(wx + 1f, wz) - Ground(wx - 1f, wz), hz = Ground(wx, wz + 1f) - Ground(wx, wz - 1f);
                nrm[i] = new Vector3(-hx, 2f, -hz).normalized;
            }
            var tris = new int[n * n * 6];
            int k = 0;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * (n + 1) + x;
                tris[k++] = i; tris[k++] = i + n + 1; tris[k++] = i + 1;
                tris[k++] = i + 1; tris[k++] = i + n + 1; tris[k++] = i + n + 2;
            }
            var mesh = new Mesh { vertices = v, uv = uv, normals = nrm, triangles = tris };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            SaveMesh(mesh, $"Ground_{cx:00}_{cz:00}");

            var go = new GameObject($"Ground {cx},{cz}");
            go.transform.position = new Vector3(ox, 0f, oz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat("Grass");
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            PlaceAt(go, new Vector3(ox + MapLayout.CellSize / 2f, 0f, oz + MapLayout.CellSize / 2f));
        }

        // ---------------------------------------------------------------- roads

        static void BuildRoad(RoadData road)
        {
            var mat = road.kind == "main" ? Mat("Asphalt") : road.kind == "lane" ? Mat("Dirt") : Mat("Cobble");
            var pts = new List<Vector2>();
            for (int i = 0; i + 1 < road.points.Length; i++)
            {
                var a = new Vector2(road.points[i].x, road.points[i].z);
                var b = new Vector2(road.points[i + 1].x, road.points[i + 1].z);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 4f));
                for (int s = 0; s < steps; s++) pts.Add(Vector2.Lerp(a, b, s / (float)steps));
            }
            var last = road.points[road.points.Length - 1];
            pts.Add(new Vector2(last.x, last.z));

            var alongAt = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) alongAt[i] = alongAt[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);

            // One mesh per cell the road crosses, so each cell owns its own piece.
            var byCell = new Dictionary<long, List<int>>();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var mid = (pts[i] + pts[i + 1]) * 0.5f;
                MapLayout.CellOf(mid.x, mid.y, out int cx, out int cz);
                long key = Key(cx, cz);
                if (!byCell.TryGetValue(key, out var list)) byCell[key] = list = new List<int>();
                list.Add(i);
            }

            float half = road.width / 2f;
            foreach (var pair in byCell)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                Vector3 origin = Vector3.zero;
                bool first = true;
                foreach (int i in pair.Value)
                {
                    for (int e = 0; e < 2; e++)
                    {
                        int j = i + e;
                        var dir = (pts[Mathf.Min(j + 1, pts.Count - 1)] - pts[Mathf.Max(j - 1, 0)]).normalized;
                        var side = new Vector2(dir.y, -dir.x) * half;
                        var l = pts[j] - side; var r = pts[j] + side;
                        var wl = new Vector3(l.x, Ground(l.x, l.y) + 0.12f, l.y);
                        var wr = new Vector3(r.x, Ground(r.x, r.y) + 0.12f, r.y);
                        if (first) { origin = wl; first = false; }
                        v.Add(wl - origin); v.Add(wr - origin);
                        float vc = alongAt[j] / 4f;
                        uv.Add(new Vector2(0f, vc)); uv.Add(new Vector2(road.width / 4f, vc));
                    }
                    int b = v.Count - 4;
                    t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
                }
                var mesh = new Mesh();
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                int cx = (int)(pair.Key >> 32), cz = (int)(pair.Key & 0xffffffff);
                SaveMesh(mesh, $"Road{road.id}_{cx:00}_{cz:00}");
                var go = new GameObject($"Road {road.id}");
                go.transform.position = origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var rend = go.AddComponent<MeshRenderer>();
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                PlaceAt(go, new Vector3((cx + 0.5f) * MapLayout.CellSize, 0f, (cz + 0.5f) * MapLayout.CellSize));
            }
        }

        // ---------------------------------------------------------------- countryside

        /// Scattered trees in the built cells, away from roads, the town and villages.
        /// Trees grow in groves and along field edges, with a few standing alone, never on roads or in settlements.
        static void BuildCountryTrees(MapData map)
        {
            const float step = 9f;
            foreach (var key in cells)
            {
                int cx = (int)(key >> 32), cz = (int)(key & 0xffffffff);
                for (float z = cz * 128f + step / 2f; z < (cz + 1) * 128f; z += step)
                for (float x = cx * 128f + step / 2f; x < (cx + 1) * 128f; x += step)
                {
                    int h = Hash((int)x * 7919 + (int)z, 5);
                    float grove = TreeKit.Noise(x / 95f, z / 95f, 1 << 16, 17);
                    float chance = 0.025f + 0.75f * Mathf.Clamp01((grove - 0.58f) * 3.2f);
                    if ((h % 1000) / 1000f > chance) continue;
                    float px = x + (h % 7) - 3f, pz = z + ((h / 7) % 7) - 3f;
                    if (MapLayout.Distance(px, pz, map.town.x, map.town.z) < map.town.radius + 10f) continue;
                    bool blocked = false;
                    foreach (var v in map.villages)
                        if (v.built && MapLayout.Distance(px, pz, v.x, v.z) < v.radius + 25f) blocked = true;
                    foreach (var road in map.roads)
                        if (road.built && MapLayout.DistanceToRoad(road, px, pz) < road.width / 2f + 6f) blocked = true;
                    if (blocked) continue;
                    Place(MakeTree(new Vector3(px, 0f, pz), 0.75f + (h % 7) * 0.08f, h));
                }
            }
        }

        // ---------------------------------------------------------------- pictures

        static void TakePictures(Camera cam)
        {
            var map = MapLayout.Current;
            var sun = RenderSettings.sun;
            var keepShadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None; // GitHub's software drawing can't do sun shadows
            float fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance;
            var t = cam.transform;
            try
            {
                var town = new Vector3(map.town.x, MapLayout.HeightAt(map.town.x, map.town.z), map.town.z);
                // One throwaway frame first, so lighting is fully set up before the first real picture.
                t.position = town + new Vector3(0f, 30f, 0f);
                t.rotation = Quaternion.Euler(30f, 0f, 0f);
                ProjectSetup.Render(cam, "warm-up.png");
                File.Delete(Path.Combine(ProjectSetup.OutputDir, "warm-up.png"));

                float p = map.town.plazaSize * 0.5f;
                t.position = town + new Vector3(-p * 0.45f, 1.7f, -p * 0.7f);
                t.LookAt(town + new Vector3(p * 0.2f, 3.5f, p * 0.5f));
                ProjectSetup.Render(cam, "world-plaza.png");

                // The same view at each time of day.
                var mood = Object.FindFirstObjectByType<Friendvale.SkyMood>();
                if (mood != null)
                {
                    foreach (Friendvale.World.TimeOfDay tod in System.Enum.GetValues(typeof(Friendvale.World.TimeOfDay)))
                    {
                        mood.SetTime(tod, instant: true);
                        ProjectSetup.Render(cam, $"world-plaza-{tod.ToString().ToLowerInvariant()}.png");
                    }
                    mood.SetTime(Friendvale.World.TimeOfDay.Noon, instant: true);
                }

                foreach (var v in map.villages)
                {
                    if (!v.built) continue;
                    var c = new Vector3(v.x, MapLayout.HeightAt(v.x, v.z), v.z);
                    t.position = c + new Vector3(-14f, 1.7f, -20f);
                    t.LookAt(c + new Vector3(20f, 3f, 30f));
                    ProjectSetup.Render(cam, $"world-village-{v.id}.png");
                }

                foreach (var r in map.roads)
                {
                    if (!r.built || r.kind != "main") continue;
                    var a = r.points[1]; var b = r.points[2];
                    t.position = new Vector3(a.x, MapLayout.HeightAt(a.x, a.z) + 2f, a.z);
                    t.LookAt(new Vector3(b.x, MapLayout.HeightAt(b.x, b.z) + 2f, b.z));
                    ProjectSetup.Render(cam, $"world-road-{r.id}.png");
                }

                RenderSettings.fogStartDistance = 400f;
                RenderSettings.fogEndDistance = 1600f;
                // From high above, between the town and Meadowbrook, looking down at both.
                var mid = Vector3.Lerp(town, new Vector3(map.villages[0].x, 0f, map.villages[0].z), 0.5f);
                foreach (var v in map.villages) if (v.built) { mid = Vector3.Lerp(town, new Vector3(v.x, 0f, v.z), 0.45f); break; }
                t.position = mid + new Vector3(160f, 260f, -200f);
                t.LookAt(mid);
                ProjectSetup.Render(cam, "world-above.png");
            }
            finally
            {
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
                if (sun != null) sun.shadows = keepShadows;
            }
        }
    }
}
