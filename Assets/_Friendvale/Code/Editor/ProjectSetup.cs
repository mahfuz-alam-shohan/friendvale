using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Sets up the Friendvale project from scratch in batch mode (GitHub runs it; nobody needs a PC).
    /// Safe to run again: it rebuilds what it made.
    ///
    /// Steps: player settings for Android, three light URP quality levels (Low, Medium, High),
    /// the TestPlot scene, a picture of the test plot, and (if asked) a test APK.
    /// </summary>
    public static class ProjectSetup
    {
        internal const string Root = "Assets/_Friendvale";
        const string QualityDir = Root + "/Settings/Quality";   // URP assets per quality level (made by this script)
        const string ArtDir = Root + "/Art/TestPlot";           // test plot materials and meshes (made by this script)
        const string ScenePath = Root + "/Scenes/TestPlot.unity";
        internal const string OutputDir = "Builds";

        // Called by .github/workflows/unity-check.yml
        public static void RunFromCI()
        {
            try
            {
                Run();
                Debug.Log("[Friendvale] Setup finished.");
            }
            catch (Exception e)
            {
                Debug.LogError("[Friendvale] Setup failed: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Run()
        {
            Directory.CreateDirectory(OutputDir);

            // The project is set up once. Later checks keep its files (and their ids) as they are,
            // unless a rebuild is asked for.
            bool rebuild = !File.Exists(ScenePath) || Environment.GetEnvironmentVariable("FRIENDVALE_REBUILD") == "1";
            SetPlayerSettings();
            if (rebuild)
            {
                Debug.Log("[Friendvale] Building project files from scratch.");
                var assets = CreateRenderAssets();
                SetQualityLevels(assets);
                CreateTestPlotScene();
            }
            else
            {
                Debug.Log("[Friendvale] Keeping existing project files.");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            AssetDatabase.SaveAssets();

            // The real map: its world scene and 128 m cells are made from the map data. They aren't kept
            // in the repo, so a fresh checkout always builds them; pictures only when asked for.
            bool askedForWorld = Environment.GetEnvironmentVariable("FRIENDVALE_REBUILD_WORLD") == "1"
                || Environment.GetEnvironmentVariable("FRIENDVALE_REBUILD") == "1";
            bool buildWorld = !File.Exists(WorldBuilder.WorldScenePath) || askedForWorld;
            if (buildWorld)
            {
                WorldBuilder.Build(takePictures: askedForWorld && Environment.GetEnvironmentVariable("FRIENDVALE_SKIP_PICTURE") != "1");
            }
            else
            {
                Debug.Log("[Friendvale] Keeping existing world cells.");
            }
            AssetDatabase.SaveAssets();
            ScreensBuilder.PaintMap(always: buildWorld);
            AppIcon.Use();

            if (Environment.GetEnvironmentVariable("FRIENDVALE_BUILD_APK") == "1")
            {
                BuildTestApk();
            }
            if (Environment.GetEnvironmentVariable("FRIENDVALE_BUILD_STORE") == "1")
            {
                StoreBuild.Build();
            }
        }

        // ---------------------------------------------------------------- player settings

        static void SetPlayerSettings()
        {
            var android = NamedBuildTarget.Android;

            PlayerSettings.companyName = "Softora";
            PlayerSettings.productName = "Friendvale";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(android, "cc.softora.friendvale");
            PlayerSettings.Android.bundleVersionCode = 1;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.Android.forceInternetPermission = true;     // playing with friends

            // Vulkan first, OpenGL ES 3 as the fallback for phones with weak Vulkan drivers.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            EditorSettings.serializationMode = SerializationMode.ForceText;
            PlayerSettings.enableFrameTimingStats = true; // lets test builds show real CPU and GPU time

            // Unity organization the project belongs to (his Unity Cloud organization).
            // A Unity Cloud project id is linked later, when online services are added.
            var playerSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (playerSettings != null && playerSettings.Length > 0)
            {
                var pso = new SerializedObject(playerSettings[0]);
                var org = pso.FindProperty("organizationId");
                if (org != null) org.stringValue = UnityOrganizationId;
                else Debug.LogWarning("[Friendvale] Setting not found: organizationId");
                // Draw straight to the screen where the phone allows it (2 = Auto). Unity's own choice (0 = Always) draws
                // beside it and then copies every pixel over.
                SetInt(pso, "androidBlitType", 2);
                // The game sends nothing about the phone to Unity (docs/store/pages/2-privacy.md).
                SetBool(pso, "submitAnalytics", false);
                pso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        const string UnityOrganizationId = "18968580629734";

        // ---------------------------------------------------------------- render pipeline

        struct Tier
        {
            public string Name;
            public float RenderScale;
            public bool Shadows;
            public int ShadowResolution;
            public float ShadowDistance;
            public bool SoftShadows;
            public int Msaa;
        }

        static readonly Tier[] Tiers =
        {
            new Tier { Name = "Low",    RenderScale = 0.75f, Shadows = true,  ShadowResolution = 1024, ShadowDistance = 26f, SoftShadows = false, Msaa = 4 },
            new Tier { Name = "Medium", RenderScale = 0.85f, Shadows = true,  ShadowResolution = 1024, ShadowDistance = 35f, SoftShadows = false, Msaa = 4 },
            new Tier { Name = "High",   RenderScale = 1.0f,  Shadows = true,  ShadowResolution = 2048, ShadowDistance = 50f, SoftShadows = true,  Msaa = 4 },
        };

        static UniversalRenderPipelineAsset[] CreateRenderAssets()
        {
            RemakeFolder(QualityDir);

            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, QualityDir + "/Renderer.asset");
            var rso = new SerializedObject(renderer);
            SetInt(rso, "m_RenderingMode", 0);    // Forward: cheapest on Mali GPUs
            SetInt(rso, "m_DepthPrimingMode", 0); // off
            rso.ApplyModifiedPropertiesWithoutUndo();
            EnsurePostProcessData(renderer);

            var result = new UniversalRenderPipelineAsset[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                var t = Tiers[i];
                var asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, $"{QualityDir}/URP-{t.Name}.asset");

                var so = new SerializedObject(asset);
                SetFloat(so, "m_RenderScale", t.RenderScale);
                SetInt(so, "m_MSAA", t.Msaa);
                SetBool(so, "m_SupportsHDR", false);
                SetBool(so, "m_RequireDepthTexture", false);
                SetBool(so, "m_RequireOpaqueTexture", false);
                SetBool(so, "m_UseSRPBatcher", true);
                SetInt(so, "m_MainLightRenderingMode", 1); // per pixel
                SetBool(so, "m_MainLightShadowsSupported", t.Shadows);
                SetInt(so, "m_MainLightShadowmapResolution", t.ShadowResolution);
                SetFloat(so, "m_ShadowDistance", t.ShadowDistance);
                SetInt(so, "m_ShadowCascadeCount", 1);
                SetBool(so, "m_SoftShadowsSupported", t.SoftShadows);
                SetInt(so, "m_AdditionalLightsRenderingMode", i == 0 ? 0 : 2); // off on Low, per vertex otherwise
                SetBool(so, "m_AdditionalLightShadowsSupported", false);
                SetBool(so, "m_SupportsTerrainHoles", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                result[i] = asset;
            }

            AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = result[1];
            return result;
        }

        static void SetQualityLevels(UniversalRenderPipelineAsset[] assets)
        {
            var qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAsset == null || qualityAsset.Length == 0)
            {
                throw new Exception("QualitySettings.asset not found");
            }

            var so = new SerializedObject(qualityAsset[0]);
            var levels = so.FindProperty("m_QualitySettings");
            levels.arraySize = Tiers.Length;
            for (int i = 0; i < Tiers.Length; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                SetRel(level, "name", p => p.stringValue = Tiers[i].Name);
                SetRel(level, "customRenderPipeline", p => p.objectReferenceValue = assets[i]);
                SetRel(level, "vSyncCount", p => p.intValue = 0);
                SetRel(level, "antiAliasing", p => p.intValue = 0); // URP asset owns MSAA
                SetRel(level, "pixelLightCount", p => p.intValue = i == 0 ? 0 : 1);
                SetRel(level, "softParticles", p => p.boolValue = false);
                SetRel(level, "realtimeReflectionProbes", p => p.boolValue = false);
                SetRel(level, "anisotropicTextures", p => p.intValue = i == 2 ? 1 : 0);
                SetRel(level, "skinWeights", p => p.intValue = i == 0 ? 1 : 2);
                SetRel(level, "lodBias", p => p.floatValue = i == 0 ? 0.6f : (i == 1 ? 0.8f : 1.0f));
                SetRel(level, "globalTextureMipmapLimit", p => p.intValue = 0); // the same art on every level
            }

            var defaults = so.FindProperty("m_PerPlatformDefaultQuality");
            if (defaults != null && defaults.isArray)
            {
                for (int i = 0; i < defaults.arraySize; i++)
                {
                    SetRel(defaults.GetArrayElementAtIndex(i), "second", p => p.intValue = 1); // Medium
                }
            }
            SetInt(so, "m_CurrentQuality", 1);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            QualitySettings.SetQualityLevel(1, true);
            QualitySettings.renderPipeline = assets[1];
        }

        // ---------------------------------------------------------------- test scene

        static void CreateTestPlotScene()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            RemakeFolder(ArtDir);
            AssetDatabase.CreateFolder(ArtDir, "Materials");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            // Realistic look: Unity's PBR Lit shader with CC0 photo textures (tools/fetch_art.py).
            var grass = Mat("Grass", Color.white, "Ground", new Vector2(40f, 40f), 0.12f);
            var path = Mat("Path", Color.white, "Path", new Vector2(1f, 12f), 0.15f);
            var wallCream = Mat("WallCream", new Color(1.0f, 0.95f, 0.86f), "Wall", new Vector2(2f, 1.5f), 0.2f);
            var wallWhite = Mat("WallWhite", Color.white, "Wall", new Vector2(2f, 1.5f), 0.2f);
            var roofRed = Mat("RoofRed", Color.white, "Roof", Vector2.one, 0.3f);
            var roofBlue = Mat("RoofBlue", new Color(0.62f, 0.74f, 1.0f), "Roof", Vector2.one, 0.3f);
            var door = Mat("Door", new Color(0.85f, 0.7f, 0.55f), "Wood", Vector2.one, 0.25f);
            var window = Mat("Window", new Color(0.16f, 0.24f, 0.30f), null, Vector2.one, 0.85f);
            var trunk = Mat("Trunk", Color.white, "Bark", new Vector2(1f, 2f), 0.1f);
            var leaves = Mat("Leaves", new Color(0.22f, 0.42f, 0.16f), null, Vector2.one, 0.1f);
            var leavesLight = Mat("LeavesLight", new Color(0.33f, 0.52f, 0.20f), null, Vector2.one, 0.1f);
            var water = Mat("Water", new Color(0.14f, 0.30f, 0.38f), null, Vector2.one, 0.9f);

            var roofMesh = CreateRoofMesh();

            var root = new GameObject("TestPlot");
            var ground = Prim(PrimitiveType.Plane, "Ground", root, grass,
                Vector3.zero, Vector3.zero, new Vector3(20f, 1f, 20f));
            ground.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            Prim(PrimitiveType.Cube, "Path", root, path,
                new Vector3(0f, 0.01f, -6f), Vector3.zero, new Vector3(2.2f, 0.02f, 30f))
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            House(root, "HouseA", new Vector3(-5f, 0f, 2f), 12f, wallCream, roofRed, door, window, roofMesh);
            House(root, "HouseB", new Vector3(5.5f, 0f, 4f), -18f, wallWhite, roofBlue, door, window, roofMesh);

            Vector3[] treeSpots =
            {
                new Vector3(-10f, 0f, 8f), new Vector3(-12f, 0f, -2f), new Vector3(11f, 0f, -3f),
                new Vector3(12f, 0f, 10f), new Vector3(-3f, 0f, 12f), new Vector3(3f, 0f, 14f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                MakeTree(root, "Tree" + i, treeSpots[i], 0.9f + 0.1f * (i % 3), trunk, i % 2 == 0 ? leaves : leavesLight);
            }

            var pond = Prim(PrimitiveType.Cylinder, "Pond", root, water,
                new Vector3(-8f, 0.02f, -9f), Vector3.zero, new Vector3(6f, 0.02f, 4f));
            pond.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                t.gameObject.isStatic = true;
            }

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.80f, 1.0f);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 150f;
            camGo.transform.position = new Vector3(0f, 7.5f, -17f);
            camGo.transform.LookAt(new Vector3(0f, 1.5f, 3f));
            camGo.AddComponent<Friendvale.FrameTimer>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<Friendvale.CameraQuality>();
            CreateColorVolume();

            // Bright, clear daytime look (day means day). Ambient light is set directly, no baking.
            var mood = new GameObject("SkyMood").AddComponent<Friendvale.SkyMood>();
            mood.sun = sun;
            mood.Apply();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        const string TextureDir = Root + "/Art/Textures";

        static Material Mat(string name, Color tint, string textureSlot, Vector2 tiling, float smoothness)
            => MakeLitMaterial($"{ArtDir}/Materials/{name}.mat", name, tint, textureSlot, tiling, smoothness);

        internal static Material MakeLitMaterial(string assetPath, string name, Color tint, string textureSlot, Vector2 tiling, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("URP Lit shader not found");
            var m = new Material(shader) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            // No reflection probes in this world yet: use the sky light for reflections (cheaper).
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            if (textureSlot != null)
            {
                string dir = $"{TextureDir}/{textureSlot}";
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/albedo.jpg");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/normal.jpg");
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/ao.jpg");
                if (albedo == null) Debug.LogWarning($"[Friendvale] Texture missing for {textureSlot}, using plain colour.");
                if (albedo != null)
                {
                    m.SetTexture("_BaseMap", albedo);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                if (normal != null)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (ao != null)
                {
                    m.SetTexture("_OcclusionMap", ao);
                    m.SetFloat("_OcclusionStrength", 1f);
                    m.EnableKeyword("_OCCLUSIONMAP");
                }
            }

            AssetDatabase.CreateAsset(m, assetPath);
            return m;
        }

        /// Filmic colour (tone mapping) for every camera on Medium and High; Low skips it (CameraQuality).
        internal static void CreateColorVolume()
        {
            string path = Root + "/Settings/ColorProfile.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null && Environment.GetEnvironmentVariable("FRIENDVALE_REBUILD") != "1")
            {
                var keep = new GameObject("Color").AddComponent<Volume>();
                keep.isGlobal = true;
                keep.sharedProfile = existing;
                return;
            }
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.35f);
            color.contrast.Override(6f);
            color.saturation.Override(8f);
            foreach (var component in profile.components)
            {
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Color");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        /// The renderer needs Unity's post-processing data for tone mapping; fill it in if empty.
        static void EnsurePostProcessData(UniversalRendererData renderer)
        {
            if (renderer.postProcessData != null) return;
            var method = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (method != null) renderer.postProcessData = method.Invoke(null, null) as PostProcessData;
            if (renderer.postProcessData == null)
            {
                var guids = AssetDatabase.FindAssets("t:PostProcessData");
                if (guids.Length > 0) renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            Debug.Log("[Friendvale] Post-processing data: " + (renderer.postProcessData != null ? renderer.postProcessData.name : "missing"));
            EditorUtility.SetDirty(renderer);
        }

        internal static GameObject Prim(PrimitiveType type, string name, GameObject parent, Material mat,
            Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void House(GameObject parent, string name, Vector3 pos, float yaw,
            Material wall, Material roof, Material door, Material window, Mesh roofMesh)
        {
            var house = new GameObject(name);
            house.transform.SetParent(parent.transform, false);
            house.transform.localPosition = pos;
            house.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            Prim(PrimitiveType.Cube, "Walls", house, wall, new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(5f, 3f, 4f));

            var roofGo = new GameObject("Roof");
            roofGo.transform.SetParent(house.transform, false);
            roofGo.transform.localPosition = new Vector3(0f, 3f, 0f);
            roofGo.transform.localScale = new Vector3(5.6f, 1.8f, 4.6f);
            roofGo.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            roofGo.AddComponent<MeshRenderer>().sharedMaterial = roof;

            Prim(PrimitiveType.Cube, "Door", house, door, new Vector3(0f, 0.95f, -2.01f), Vector3.zero, new Vector3(0.9f, 1.9f, 0.05f));
            Prim(PrimitiveType.Cube, "WindowL", house, window, new Vector3(-1.6f, 1.7f, -2.01f), Vector3.zero, new Vector3(0.8f, 0.8f, 0.05f));
            Prim(PrimitiveType.Cube, "WindowR", house, window, new Vector3(1.6f, 1.7f, -2.01f), Vector3.zero, new Vector3(0.8f, 0.8f, 0.05f));
        }

        static void MakeTree(GameObject parent, string name, Vector3 pos, float size, Material trunk, Material leaves)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent.transform, false);
            tree.transform.localPosition = pos;
            tree.transform.localScale = Vector3.one * size;
            Prim(PrimitiveType.Cylinder, "Trunk", tree, trunk, new Vector3(0f, 1f, 0f), Vector3.zero, new Vector3(0.35f, 1f, 0.35f));
            Prim(PrimitiveType.Sphere, "Crown", tree, leaves, new Vector3(0f, 2.8f, 0f), Vector3.zero, new Vector3(2.4f, 2.2f, 2.4f));
        }

        /// Gable roof: unit size, base at y = 0, ridge along x at y = 1, eaves at z = -0.5 and 0.5.
        static Mesh CreateRoofMesh() => CreateRoofMesh(ArtDir + "/GableRoof.asset");

        internal static Mesh CreateRoofMesh(string assetPath)
        {
            Vector3 a = new Vector3(-0.5f, 0f, -0.5f), b = new Vector3(0.5f, 0f, -0.5f);
            Vector3 c = new Vector3(0.5f, 0f, 0.5f), d = new Vector3(-0.5f, 0f, 0.5f);
            Vector3 r0 = new Vector3(-0.5f, 1f, 0f), r1 = new Vector3(0.5f, 1f, 0f);

            var verts = new[]
            {
                a, r0, r1, b,   // front slope
                c, r1, r0, d,   // back slope
                d, r0, a,       // left gable
                b, r1, c,       // right gable
                a, b, c, d      // underside
            };
            var tris = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7,
                8, 9, 10,
                11, 12, 13,
                14, 15, 16, 14, 16, 17
            };
            // UVs in metres / 2 (roof is scaled 5.6 x 1.8 x 4.6), so textures keep their real size.
            const float sx = 5.6f / 2f, sy = 1.8f / 2f, sz = 4.6f / 2f, slope = 2.92f / 2f;
            var uvs = new[]
            {
                new Vector2(a.x * sx, 0f), new Vector2(r0.x * sx, slope), new Vector2(r1.x * sx, slope), new Vector2(b.x * sx, 0f),
                new Vector2(c.x * sx, 0f), new Vector2(r1.x * sx, slope), new Vector2(r0.x * sx, slope), new Vector2(d.x * sx, 0f),
                new Vector2(d.z * sz, 0f), new Vector2(r0.z * sz, sy), new Vector2(a.z * sz, 0f),
                new Vector2(b.z * sz, 0f), new Vector2(r1.z * sz, sy), new Vector2(c.z * sz, 0f),
                new Vector2(a.x * sx, a.z * sz), new Vector2(b.x * sx, b.z * sz), new Vector2(c.x * sx, c.z * sz), new Vector2(d.x * sx, d.z * sz),
            };
            var mesh = new Mesh { name = "GableRoof", vertices = verts, triangles = tris, uv = uvs };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        // ---------------------------------------------------------------- picture and build

        static void TakePicture()
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Friendvale] No camera for picture."); return; }
            var mood = UnityEngine.Object.FindFirstObjectByType<Friendvale.SkyMood>();
            if (mood != null) mood.Apply();

            Render(cam, "test-plot.png");

            // Second picture without sun shadows, to tell a shadow problem from a light problem.
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                var keep = sun.shadows;
                sun.shadows = LightShadows.None;
                Render(cam, "test-plot-no-shadows.png");
                sun.shadows = keep;
            }
            Debug.Log($"[Friendvale] Ambient probe brightness: {RenderSettings.ambientProbe[0, 0]:0.000}");

            if (mood != null) RenderTimesOfDay(cam, mood);
        }

        /// One picture with the four set times of day side by side (sun shadows off, see above).
        static void RenderTimesOfDay(Camera cam, Friendvale.SkyMood mood)
        {
            const int w = 640, h = 360;
            var sun = RenderSettings.sun;
            var keepShadows = sun != null ? sun.shadows : LightShadows.None;
            var keepTime = mood.time;
            if (sun != null) sun.shadows = LightShadows.None;

            var sheet = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            try
            {
                var times = new[]
                {
                    Friendvale.World.TimeOfDay.Morning, Friendvale.World.TimeOfDay.Noon,
                    Friendvale.World.TimeOfDay.Evening, Friendvale.World.TimeOfDay.Night,
                };
                for (int i = 0; i < times.Length; i++)
                {
                    mood.SetTime(times[i], instant: true);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    // Morning top-left, Noon top-right, Evening bottom-left, Night bottom-right.
                    int x = (i % 2) * w;
                    int y = (i < 2 ? 1 : 0) * h;
                    sheet.ReadPixels(new Rect(0, 0, w, h), x, y);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, "times-of-day.png"), sheet.EncodeToPNG());
                Debug.Log("[Friendvale] Picture times-of-day.png saved.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Friendvale] Times of day picture failed: " + e.Message);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(sheet);
                if (sun != null) sun.shadows = keepShadows;
                mood.SetTime(keepTime, instant: true);
            }
        }

        internal static void Render(Camera cam, string fileName)
        {
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                // Average brightness of the lower half (ground, houses, trees), 0 = black, 1 = white.
                var px = tex.GetPixels(0, 0, w, h / 2);
                float sum = 0f;
                for (int i = 0; i < px.Length; i += 7) sum += px[i].grayscale;
                Debug.Log($"[Friendvale] Picture {fileName}: lower-half brightness {sum / (px.Length / 7f):0.00}");
                File.WriteAllBytes(Path.Combine(OutputDir, fileName), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Friendvale] Picture failed: " + e.Message);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
            }
        }

        /// <summary>A small picture as colours, to compare with the next one.</summary>
        internal static Color32[] Look(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return tex.GetPixels32();
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        static void BuildTestApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            // Each GitHub run gets its own version number, so a phone always installs the newer build.
            string keepVersion = PlayerSettings.bundleVersion;
            int keepCode = PlayerSettings.Android.bundleVersionCode;
            int code = int.TryParse(Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER"), out var n) ? n : 1;
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.bundleVersion = $"0.1.{code}";

            // Phones use the ARM code. The x86 code lets the check start this very app on a pretend phone; it is taken out before
            // the app is handed to anybody.
            var keepKinds = PlayerSettings.Android.targetArchitectures;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;

            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes, sc => sc.enabled), sc => sc.path),
                    locationPathName = Path.Combine(OutputDir, $"friendvale-test-0.1.{code}.apk"),
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.Development
                };
                var report = BuildPipeline.BuildPlayer(options);
                var sum = report.summary;
                Debug.Log($"[Friendvale] APK build: {sum.result}, {sum.totalSize / (1024f * 1024f):0.0} MB, took {sum.totalTime.TotalMinutes:0.0} min");
                if (sum.result != BuildResult.Succeeded)
                {
                    throw new Exception("APK build failed");
                }
            }
            finally
            {
                // Keep the saved project settings unchanged.
                PlayerSettings.bundleVersion = keepVersion;
                PlayerSettings.Android.bundleVersionCode = keepCode;
                PlayerSettings.Android.targetArchitectures = keepKinds;
                AssetDatabase.SaveAssets();
            }
        }

        // ---------------------------------------------------------------- helpers

        /// Deletes and recreates a folder this script owns (only on a rebuild).
        internal static void RemakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) AssetDatabase.DeleteAsset(path);
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }

        static void SetRel(SerializedProperty parent, string name, Action<SerializedProperty> set)
        {
            var p = parent.FindPropertyRelative(name);
            if (p == null) { Debug.LogWarning("[Friendvale] Setting not found: " + name); return; }
            set(p);
        }

        static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[Friendvale] Setting not found: " + name); return; }
            p.intValue = v;
        }

        static void SetFloat(SerializedObject so, string name, float v)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[Friendvale] Setting not found: " + name); return; }
            p.floatValue = v;
        }

        static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[Friendvale] Setting not found: " + name); return; }
            p.boolValue = v;
        }
    }
}
