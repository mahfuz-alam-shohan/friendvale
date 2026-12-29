using System.Collections.Generic;
using System.IO;
using System.Linq;
using Friendvale.World.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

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
        const string ArtDir = Root + "/Art/World";
        const string MaterialDir = ArtDir + "/Materials", LandDir = ArtDir + "/Land", TownDir = ArtDir + "/Town", PlantDir = ArtDir + "/Plants";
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

            ProjectSetup.RemakeFolder(ArtDir);
            ProjectSetup.RemakeFolder(MaterialDir);
            ProjectSetup.RemakeFolder(CellsDir);

            // The town first, so the land knows where streets, houses and lawns are.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var town = new TownBuilder(map, TownAssembler.Library());
            town.Build();
            LandBuilder.Prepare(LandDir, town);
            var plants = PlantBuilder.Make(PlantDir, town);
            LandBuilder.FarPicture();
            Debug.Log($"[Friendvale] Town, plants and far picture planned in {clock.Elapsed.TotalSeconds:0} s.");

            var world = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Unity won't open another new scene beside an unsaved one, so every scene gets its file at once.
            EditorSceneManager.SaveScene(world, WorldScenePath);
            ChooseCells(map);
            var cam = BuildWorldScene(plants);

            TownAssembler.Assemble(town, TownDir, Place, new GameObject("Far town").AddComponent<Friendvale.TownFar>());
            foreach (var key in cells)
            {
                int cx = (int)(key >> 32), cz = (int)(key & 0xffffffff);
                var middle = new Vector3((cx + 0.5f) * MapLayout.CellSize, 0f, (cz + 0.5f) * MapLayout.CellSize);
                PlaceAt(LandBuilder.Cell(cx, cz), middle);
                var trunks = PlantBuilder.Trunks(cx, cz);
                if (trunks != null) PlaceAt(trunks, middle);
            }
            Debug.Log($"[Friendvale] {cells.Count} cells filled after {clock.Elapsed.TotalSeconds:0} s.");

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

        static Camera BuildWorldScene(Friendvale.PlantSet plants)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 720f; // past the haze
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false; // colours are graded in the shaders
            camGo.AddComponent<Friendvale.CameraQuality>();
            camGo.AddComponent<Friendvale.FrameTimer>();

            var mood = new GameObject("SkyMood").AddComponent<Friendvale.SkyMood>();
            mood.sun = sun;
            mood.looks = SkyBuilder.MakeLooks(MaterialDir);
            mood.Apply();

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
            look.GetComponent<Renderer>().sharedMaterial = ProjectSetup.MakeLitMaterial(MaterialDir + "/Coat.mat", "Coat", new Color(0.24f, 0.36f, 0.52f), null, Vector2.one, 0.2f);
            var controller = player.AddComponent<Friendvale.PlayerController>();
            controller.cameraTransform = camGo.transform;
            player.AddComponent<Friendvale.TouchStick>().player = controller;

            var systems = new GameObject("World");
            var streamer = systems.AddComponent<Friendvale.CellStreamer>();
            var start = systems.AddComponent<Friendvale.WorldStart>();
            start.mapFile = AssetDatabase.LoadAssetAtPath<TextAsset>(MapDataPath);
            start.streamer = streamer;
            start.player = controller;
            var square = MapLayout.Current.town.square;
            start.spawnX = square.x;
            start.spawnZ = square.z - square.depth * 0.5f + 9f; // on the square's path, looking at the fountain and the town hall

            systems.AddComponent<Friendvale.TreeField>().plants = plants;
            var grass = new GameObject("Grass field").AddComponent<Friendvale.GrassField>();
            grass.material = PlantBuilder.LeafMaterial(MaterialDir + "/Grass.mat", "Friendvale/Grass", Root + "/Art/Nature/groundcover.png", false);

            // The distance: simple land everywhere, flat trees everywhere. Cells without a scene can still be walked on.
            var far = new GameObject("Far world").AddComponent<Friendvale.FarWorld>();
            var flatMat = PlantBuilder.LeafMaterial(MaterialDir + "/FarTrees.mat", "Friendvale/FarTrees", Root + "/Art/Nature/fartrees.png", false);
            // Large pieces keep the number of draws low: 512 m of land, 256 m of trees.
            for (int cz = 0; cz < MapLayout.CellsPerSide; cz += 4)
            for (int cx = 0; cx < MapLayout.CellsPerSide; cx += 4)
                LandBuilder.FarPiece(cx, cz, 4).transform.SetParent(far.transform, true);
            for (int cz = 0; cz < MapLayout.CellsPerSide; cz += 2)
            for (int cx = 0; cx < MapLayout.CellsPerSide; cx += 2)
            {
                var flat = PlantBuilder.Flat(cx, cz, 2, PlantDir, flatMat);
                if (flat != null) flat.transform.SetParent(far.transform, true);
            }
            for (int cz = 0; cz < MapLayout.CellsPerSide; cz++)
            for (int cx = 0; cx < MapLayout.CellsPerSide; cx++)
                if (!cells.Contains(Key(cx, cz))) LandBuilder.FarFloor(cx, cz).transform.SetParent(far.transform, true);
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
            MapLayout.CellOf(anchor.x, anchor.z, out int cx, out int cz);
            if (!cells.Contains(Key(cx, cz)))
            {
                Debug.LogWarning($"[Friendvale] {go.name} is outside the built cells; left out.");
                Object.DestroyImmediate(go);
                return;
            }
            SceneManager.MoveGameObjectToScene(go, CellScene(cx, cz));
        }

        // ---------------------------------------------------------------- pictures and what they cost

        /// <summary>One still picture: from where (x, metres above the ground, z), to where, and which times of day.</summary>
        struct View
        {
            public string name;
            public Vector3 eye, target;
            public bool allTimes;
        }

        static IEnumerable<View> Views(MapData map)
        {
            View V(string name, float x, float y, float z, float tx, float ty, float tz, bool all = false) =>
                new View { name = name, eye = new Vector3(x, y, z), target = new Vector3(tx, ty, tz), allTimes = all };
            yield return V("town-street", 1000f, 1.7f, 1080f, 930f, 2.2f, 1092f, true);
            yield return V("town-homes", 890f, 1.7f, 1155f, 1000f, 2f, 1166f);
            yield return V("town-square", 1024f, 1.7f, 982f, 1024f, 4f, 1040f, true);
            yield return V("town-shops", 965f, 1.8f, 975f, 948f, 2.5f, 1030f);
            yield return V("town-flyover", 975f, 9.5f, 858f, 1034f, 3.2f, 893f);
            yield return V("town-on-the-flyover", 1010f, 8.3f, 884f, 1050f, 6.8f, 886f);
            yield return V("town-under-the-flyover", 1027f, 1.7f, 846f, 1022f, 4f, 905f);
            yield return V("town-look-out", 1024f, 9f, 884f, 1000f, 9f, 700f);
            yield return V("town-above", 1130f, 120f, 770f, 1010f, 0f, 1000f);
            yield return V("town-junction", 1010f, 9f, 950f, 1040f, 0f, 985f);
            foreach (var v in map.villages)
                if (v.built)
                {
                    yield return V($"village-{v.id}", v.x - 16f, 1.7f, v.z - 13f, v.x + 14f, 2.5f, v.z + 26f);
                    yield return V($"village-{v.id}-above", v.x - 60f, 38f, v.z - 75f, v.x, 0f, v.z);
                }
            foreach (var r in map.roads)
                if (r.built && r.kind == "main")
                {
                    var a = r.points[1]; var b = r.points[2];
                    yield return V($"road-{r.id}", a.x, 1.9f, a.z, b.x, 2.5f, b.z);
                }
            foreach (var a in map.lands)
            {
                if (a.id > 9 || !cells.Contains(CellKey(a.x, a.z))) continue;
                float dx = map.town.x - a.x, dz = map.town.z - a.z, d = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dz * dz)), r = a.radius * 0.75f;
                yield return V($"land-{a.id}", a.x + dx / d * r, 1.7f, a.z + dz / d * r, a.x, 3f, a.z);
            }
        }

        /// <summary>Every kind of tree from close by: the one that stands freest of its kind. The oak also from under it and from far.</summary>
        static IEnumerable<View> TreeViews(Friendvale.PlantSet set)
        {
            foreach (string kind in new[] { "oak", "maple", "linden", "birch", "apple", "poplar", "spruce", "wildbush" })
            {
                int best = -1; float free = 0f;
                for (int c = 0; c + 1 < set.cellStart.Length; c++)
                for (int i = set.cellStart[c]; i < set.cellStart[c + 1]; i++)
                {
                    if (!set.shapeNames[set.shape[i]].StartsWith(kind) || !cells.Contains(CellKey(set.at[i].x, set.at[i].z))) continue;
                    float near = 400f;
                    for (int j = set.cellStart[c]; j < set.cellStart[c + 1]; j++)
                        if (j != i) near = Mathf.Min(near, (set.at[j] - set.at[i]).sqrMagnitude);
                    if (near > free) { free = near; best = i; }
                }
                if (best < 0) continue;
                var p = set.at[best];
                float h = set.height[set.shape[best]] * set.size[best], back = kind == "wildbush" ? 4f : 10f;
                View From(string name, float d, float look) => new View { name = name, eye = new Vector3(p.x + d * 0.6f, 1.7f, p.z - d * 0.8f), target = new Vector3(p.x, look, p.z) };
                yield return From("tree-" + kind, back, h * 0.42f);
                if (kind != "oak") continue;
                yield return From("tree-oak-under", 3.2f, h * 0.55f);
                yield return From("tree-oak-far", 40f, h * 0.4f);
            }
        }

        static long CellKey(float x, float z)
        {
            MapLayout.CellOf(x, z, out int cx, out int cz);
            return Key(cx, cz);
        }

        static void TakePictures(Camera cam)
        {
            var map = MapLayout.Current;
            var sun = RenderSettings.sun;
            var keepShadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None; // GitHub's software drawing can't do sun shadows
            var mood = Object.FindFirstObjectByType<Friendvale.SkyMood>();
            var trees = Object.FindFirstObjectByType<Friendvale.TreeField>();
            var grass = Object.FindFirstObjectByType<Friendvale.GrassField>();
            Object.FindFirstObjectByType<Friendvale.FarWorld>().Refresh();
            var farTown = Object.FindFirstObjectByType<Friendvale.TownFar>();
            farTown.Take(Object.FindObjectsByType<Friendvale.TownBlock>(FindObjectsSortMode.None));
            const int level = 1; // as on a Medium phone
            QualitySettings.SetQualityLevel(level, true);
            bool first = true;
            try
            {
                foreach (var v in Views(map).Concat(TreeViews(trees.plants)))
                {
                    var t = cam.transform;
                    t.position = v.eye + Vector3.up * MapLayout.HeightAt(v.eye.x, v.eye.z);
                    t.LookAt(v.target + Vector3.up * MapLayout.HeightAt(v.target.x, v.target.z));
                    var still = trees.Still(cam, level);
                    grass.Still(t.position, level);
                    farTown.LookAll(t.position);
                    if (first)
                    {
                        // One throwaway frame, so lighting is fully set up before the first real picture.
                        mood.SetTime(Friendvale.World.TimeOfDay.Noon, instant: true);
                        ProjectSetup.Render(cam, "warm-up.png");
                        File.Delete(Path.Combine(ProjectSetup.OutputDir, "warm-up.png"));
                        first = false;
                    }
                    if (v.allTimes)
                        foreach (Friendvale.World.TimeOfDay tod in System.Enum.GetValues(typeof(Friendvale.World.TimeOfDay)))
                        {
                            mood.SetTime(tod, instant: true);
                            ProjectSetup.Render(cam, $"{v.name}-{tod.ToString().ToLowerInvariant()}.png");
                        }
                    mood.SetTime(Friendvale.World.TimeOfDay.Noon, instant: true);
                    if (!v.allTimes) ProjectSetup.Render(cam, v.name + ".png");
                    Cost(cam, v.name, still, grass.transform);
                    Object.DestroyImmediate(still);
                }
            }
            finally
            {
                grass.EndStill();
                if (sun != null) sun.shadows = keepShadows;
            }
        }

        /// <summary>
        /// What a view costs: triangles and draws in sight, with the versions Medium would show. Trees are counted
        /// one draw per shape, as TreeField draws them. Shadows are not in it.
        /// </summary>
        static void Cost(Camera cam, string name, GameObject still, Transform grass)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var hidden = new HashSet<Renderer>();
            foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                float share = g.size / (2f * Vector3.Distance(cam.transform.position, g.transform.TransformPoint(g.localReferencePoint)) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
                var lods = g.GetLODs();
                int show = 0;
                while (show < lods.Length && share < lods[show].screenRelativeTransitionHeight) show++;
                for (int i = 0; i < lods.Length; i++) if (i != show) foreach (var r in lods[i].renderers) hidden.Add(r);
            }
            long town = 0, land = 0, trees = 0, blades = 0;
            int draws = 0;
            var shapes = new HashSet<Mesh>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.forceRenderingOff || hidden.Contains(r) || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                long n = 0;
                for (int i = 0; i < Mathf.Min(mesh.subMeshCount, r.sharedMaterials.Length); i++) n += mesh.GetIndexCount(i) / 3;
                if (r.transform.IsChildOf(still.transform)) { trees += n; if (shapes.Add(mesh)) draws++; continue; }
                draws++;
                if (r.transform.IsChildOf(grass)) blades += n;
                else if (r.sharedMaterial == TownAssembler.Material) town += n;
                else land += n;
            }
            Debug.Log($"[Friendvale] Cost {name}: {(town + land + trees + blades) / 1000f:0}k triangles (town {town / 1000f:0}k, trees {trees / 1000f:0}k, grass {blades / 1000f:0}k, land and far trees {land / 1000f:0}k), {draws} draws.");
        }
    }
}
