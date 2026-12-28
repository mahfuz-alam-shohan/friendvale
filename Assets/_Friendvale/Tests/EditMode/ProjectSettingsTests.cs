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
                Assert.LessOrEqual(urp.msaaSampleCount, 2, "Smooth edges above 2x");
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
        public void TestPlotScene_IsInTheBuild()
        {
            Assert.IsNotEmpty(EditorBuildSettings.scenes);
            StringAssert.EndsWith("TestPlot.unity", EditorBuildSettings.scenes[0].path);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
        }

        [Test]
        public void ToonShader_IsUsedByTheTestPlotMaterials()
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Friendvale/Art" });
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual("Friendvale/Toon", mat.shader.name, mat.name);
                Assert.IsTrue(mat.enableInstancing, mat.name + " should allow GPU instancing");
            }
        }
    }
}
