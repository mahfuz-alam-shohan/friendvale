using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Import rules for the sheets people wear (Art/People/Resources/People/Sheets): name_color, name_surface and name_hair,
    /// 1024 px, ASTC on the phone. Colour, surface and hair of one person are copied into texture arrays when they get dressed.
    /// </summary>
    public sealed class PeopleImport : AssetPostprocessor
    {
        const string Sheets = "Assets/_Friendvale/Art/People/Resources/People/Sheets/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Sheets)) return;
            var importer = (TextureImporter)assetImporter;
            bool surface = assetPath.Contains("_surface"), hair = assetPath.Contains("_hair");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !surface;
            importer.alphaSource = hair ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;    // the sheets already carry hair colour past its edges
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.mipMapsPreserveCoverage = hair; // hair keeps its fullness far away
            importer.alphaTestReferenceValue = 0.45f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.isReadable = false;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 1024,
                // Colour and hair share one array, so they share one format.
                format = surface ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
