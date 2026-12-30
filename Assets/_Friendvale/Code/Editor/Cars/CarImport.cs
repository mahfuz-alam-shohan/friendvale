using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Import rules for the car sheets (Art/Cars/Resources/Cars): name_color, name_surface and the row of trees that paint mirrors.</summary>
    public sealed class CarImport : AssetPostprocessor
    {
        const string Folder = "Assets/_Friendvale/Art/Cars/Resources/Cars/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            bool surface = assetPath.Contains("_surface"), street = assetPath.Contains("street"), dust = assetPath.EndsWith("dust.png");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !surface && !dust;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.wrapModeU = street || dust ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.wrapModeV = dust ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = street ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.anisoLevel = street ? 1 : 2;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                // Bumps are mirrored by the paint, so they get the finer kind.
                format = surface ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
