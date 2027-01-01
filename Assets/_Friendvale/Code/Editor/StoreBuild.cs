using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The build for Google Play (docs/store/store-build.md): an app bundle (.aab) without test buttons, ARM only, for the Android
    /// version Google asks for. It leaves Unity without the owner's signature; the workflow signs it when his key is in GitHub's secrets.
    /// The check on GitHub makes an app from this very file and starts it on a pretend phone (.github/workflows/phone-check.yml).
    /// </summary>
    public static class StoreBuild
    {
        /// Android 16. Google Play takes nothing older from new apps since August 31, 2026.
        const int TargetApi = 36;

        /// Store builds count from 1001, above every test build, because Google never takes the same or a lower number again.
        const int FirstCode = 1000;

        public static void Build()
        {
            int run = int.TryParse(Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER"), out var n) ? n : 1;
            string version = $"0.1.{run}";

            string keepVersion = PlayerSettings.bundleVersion;
            int keepCode = PlayerSettings.Android.bundleVersionCode;
            var keepKinds = PlayerSettings.Android.targetArchitectures;
            var keepTarget = PlayerSettings.Android.targetSdkVersion;
            bool keepMinify = PlayerSettings.Android.minifyRelease;
            var keepCompiler = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Android);
            bool keepBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                PlayerSettings.bundleVersion = version;
                PlayerSettings.Android.bundleVersionCode = FirstCode + run;
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApi;
                PlayerSettings.Android.minifyRelease = true;    // Android's own part of the app without what is never used
                PlayerSettings.Android.useCustomKeystore = false;
                // The slowest and most thorough way to make the game's code: looked at as one whole, so it runs faster. For test builds it takes too long.
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Master);

                EditorUserBuildSettings.buildAppBundle = true;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                Make($"friendvale-store-{version}.aab");
            }
            finally
            {
                PlayerSettings.bundleVersion = keepVersion;
                PlayerSettings.Android.bundleVersionCode = keepCode;
                PlayerSettings.Android.targetArchitectures = keepKinds;
                PlayerSettings.Android.targetSdkVersion = keepTarget;
                PlayerSettings.Android.minifyRelease = keepMinify;
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, keepCompiler);
                EditorUserBuildSettings.buildAppBundle = keepBundle;
                AssetDatabase.SaveAssets();
            }
        }

        static void Make(string file)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
                locationPathName = Path.Combine(ProjectSetup.OutputDir, file),
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,    // not a development build: no test buttons, no frame timer
            });
            var sum = report.summary;
            Debug.Log($"[Friendvale] Store build {file}: {sum.result}, took {sum.totalTime.TotalMinutes:0.0} min");
            if (sum.result != BuildResult.Succeeded) throw new Exception("Store build failed: " + file);
        }
    }
}
