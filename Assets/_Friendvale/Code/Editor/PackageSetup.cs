using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Adds the Unity packages Friendvale needs, at the version Unity recommends for this editor.
    /// GitHub runs it only when a package is missing from Packages/manifest.json.
    /// </summary>
    public static class PackageSetup
    {
        static readonly string[] Wanted =
        {
            "com.unity.inputsystem",
        };

        static AddAndRemoveRequest request;
        static double started;

        // Called by .github/workflows/unity-check.yml (without -quit: this exits by itself when done).
        public static void EnsureFromCI()
        {
            Debug.Log("[Friendvale] Adding packages: " + string.Join(", ", Wanted));
            request = Client.AddAndRemove(Wanted, null);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (request == null) return;
            if (!request.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup - started > 600)
                {
                    Debug.LogError("[Friendvale] Adding packages took too long.");
                    EditorApplication.Exit(1);
                }
                return;
            }

            EditorApplication.update -= Poll;
            if (request.Status == StatusCode.Success)
            {
                foreach (var p in request.Result)
                {
                    if (System.Array.IndexOf(Wanted, p.name) >= 0)
                    {
                        Debug.Log($"[Friendvale] Package ready: {p.name} {p.version}");
                    }
                }
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[Friendvale] Adding packages failed: " + (request.Error != null ? request.Error.message : "unknown"));
                EditorApplication.Exit(1);
            }
        }
    }
}
