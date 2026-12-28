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
        const string SkyRoot = "Assets/_Friendvale/Art/Sky/";
        internal const string MadeRoot = "Assets/_Friendvale/Art/World/Textures/";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(SkyRoot)) { SkyTexture(); return; }
            if (assetPath.StartsWith(MadeRoot)) { MadeTexture(); return; }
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

        /// <summary>Sky photos (HDR, wrapped round the world): 2048 wide, no mipmaps (they leave a seam), HDR ASTC on Android.</summary>
        void SkyTexture()
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.mipmapEnabled = false;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var format = System.Enum.TryParse("ASTC_HDR_6x6", out TextureImporterFormat hdr) ? hdr : TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = format,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }

        /// <summary>Textures the world builder draws itself: leaves, needles, grass and flowers (cut out by alpha), birch bark.</summary>
        void MadeTexture()
        {
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            bool cutout = file == "leaves" || file == "needles" || file == "grass" || file == "flowers";
            importer.wrapMode = cutout ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.sRGBTexture = file != "patches";
            if (cutout)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true; // leaves stay full at a distance
                importer.alphaTestReferenceValue = 0.5f;
            }
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 512,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
