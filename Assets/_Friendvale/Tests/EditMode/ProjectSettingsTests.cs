using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Friendvale.Tests
{
    /// <summary>
    /// Guards the settings that keep Friendvale fast on 2 GB phones (docs/speed-budget.md).
    /// If one of these fails, a change broke the budget or the Android setup.
    /// </summary>
    public class ProjectSettingsTests
    {
        [Test]
        public void QualityLevels_AreLowMediumHigh()
        {
            CollectionAssert.AreEqual(new[] { "Low", "Medium", "High" }, QualitySettings.names);
        }

        [Test]
        public void EachQualityLevel_StaysInsideTheSpeedBudget()
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                var urp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                Assert.IsNotNull(urp, $"Quality level {i} has no URP asset");
                Assert.LessOrEqual(urp.renderScale, 1f, "Render size above 100%");
                Assert.GreaterOrEqual(urp.msaaSampleCount, 2, "Edges must be smooth (MSAA, nearly free on tile GPUs)");
                Assert.LessOrEqual(urp.msaaSampleCount, 4, "Smooth edges above 4x");
                Assert.AreEqual(1, urp.shadowCascadeCount, "More than one shadow cascade");
                Assert.IsFalse(urp.supportsHDR, "HDR costs memory and bandwidth on Mali");
                Assert.IsFalse(urp.supportsCameraDepthTexture, "Depth texture adds a full-screen pass");
                Assert.IsFalse(urp.supportsCameraOpaqueTexture, "Opaque texture adds a full-screen copy");
            }
        }

        [Test]
        public void LowQuality_HasNoSunShadows()
        {
            var low = QualitySettings.GetRenderPipelineAssetAt(0) as UniversalRenderPipelineAsset;
            Assert.IsNotNull(low);
            Assert.IsFalse(low.supportsMainLightShadows);
        }

        [Test]
        public void Android_IsSetUpForTheTargetPhones()
        {
            var android = NamedBuildTarget.Android;
            Assert.AreEqual("cc.softora.friendvale", PlayerSettings.GetApplicationIdentifier(android));
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
            var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            Assert.AreEqual(GraphicsDeviceType.Vulkan, apis[0]);
            CollectionAssert.Contains(apis, GraphicsDeviceType.OpenGLES3);
        }

        [Test]
        public void WorldScene_ComesFirstInTheBuild_ThenItsCells()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.IsNotEmpty(scenes);
            StringAssert.EndsWith("Scenes/World.unity", scenes[0].path);
            Assert.Greater(scenes.Length, 1, "No world cells in the build");
            for (int i = 1; i < scenes.Length; i++)
            {
                StringAssert.IsMatch(@"Scenes/Cells/Cell_\d\d_\d\d\.unity$", scenes[i].path);
                Assert.IsTrue(scenes[i].enabled, scenes[i].path);
            }
        }

        [Test]
        public void Materials_UseUnitysRealisticLitShader_WithInstancing()
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Friendvale/Art" });
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat.shader.name == "Skybox/Panoramic") continue; // the sky photos
                if (mat.shader.name.StartsWith("Universal Render Pipeline/Terrain")) continue; // the land
                Assert.AreEqual("Universal Render Pipeline/Lit", mat.shader.name, mat.name);
                Assert.IsTrue(mat.enableInstancing, mat.name + " should allow GPU instancing");
            }
        }

        [Test]
        public void Textures_ArePhoneReady()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Friendvale/Art/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden, path);
                StringAssert.StartsWith("ASTC", android.format.ToString(), path);
                Assert.LessOrEqual(android.maxTextureSize, 1024, path);
                Assert.IsTrue(importer.mipmapEnabled, path);
            }
        }

        [TestCase("Morning")]
        [TestCase("Noon")]
        [TestCase("Evening")]
        [TestCase("Night")]
        public void EveryTimeOfDay_HasASkyPhoto_ReadyForPhones(string time)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Friendvale/Art/World/Materials/Sky{time}.mat");
            Assert.IsNotNull(mat, "No sky material for " + time);
            var tex = mat.GetTexture("_MainTex");
            Assert.IsNotNull(tex, "Sky material has no photo");
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex));
            var android = importer.GetPlatformTextureSettings("Android");
            Assert.IsTrue(android.overridden);
            StringAssert.StartsWith("ASTC", android.format.ToString());
            Assert.LessOrEqual(android.maxTextureSize, 2048);
            Assert.IsFalse(importer.mipmapEnabled, "Sky photos have no mipmaps (they show a seam)");
        }

        [Test]
        public void Trees_ShareAFewShapesPerKind_WithANearAndFarVersion()
        {
            var meshes = AssetDatabase.FindAssets("Tree t:Mesh", new[] { "Assets/_Friendvale/Art/World/Meshes" });
            Assert.AreEqual(24, meshes.Length, "4 kinds x 3 shapes, near and far");
            foreach (var guid in meshes)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(2, mesh.subMeshCount, mesh.name + ": bark and leaves");
                Assert.Less(mesh.vertexCount, 1200, mesh.name + " is too heavy for phones");
            }
        }
    }
}
