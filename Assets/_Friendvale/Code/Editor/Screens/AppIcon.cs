using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Gives the app its icon, and lets it open straight into Friendvale's own first picture.</summary>
    public static class AppIcon
    {
        const string Folder = ProjectSetup.Root + "/Art/Screens/Icon/";

        public static void Use()
        {
            PlayerSettings.SplashScreen.show = false;
            Texture2D whole = Picture("whole"), back = Picture("back"), front = Picture("front");
            if (whole == null || back == null || front == null) { Debug.LogWarning("[Friendvale] The app icon's pictures are missing."); return; }
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                {
                    // Adaptive icons have two layers, the back one first.
                    if (icon.minLayerCount >= 2) { icon.SetTexture(back, 0); icon.SetTexture(front, 1); }
                    else icon.SetTexture(whole, 0);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
    }
}
