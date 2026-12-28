using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Import rules for Friendvale textures, so every texture is phone-ready without hand setup:
    /// at most 1024 px, mipmaps with streaming, ASTC on Android (6x6 for colour, 5x5 for normals),
    /// normal maps and linear (non-colour) maps marked correctly.
    /// Files under Art/Textures/<slot>/ are named albedo, normal or ao.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        const string TextureRoot = "Assets/_Friendvale/Art/Textures/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureRoot)) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();

            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.anisoLevel = 2;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Compressed;

            var format = TextureImporterFormat.ASTC_6x6;
            if (file == "normal")
            {
                importer.textureType = TextureImporterType.NormalMap;
                format = TextureImporterFormat.ASTC_5x5;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = file == "albedo";
            }

            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 1024,
                format = format,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
