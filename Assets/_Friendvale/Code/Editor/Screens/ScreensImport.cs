using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Import rules for the screens' pictures (Art/Screens): sharp letters, and as little memory as looks right.</summary>
    public sealed class ScreensImport : AssetPostprocessor
    {
        const string Folder = "Assets/_Friendvale/Art/Screens/Resources/Screens/";

        const string IconFolder = "Assets/_Friendvale/Art/Screens/Icon/";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(IconFolder))
            {
                var icon = (TextureImporter)assetImporter;
                icon.textureShape = TextureImporterShape.Texture2D;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.mipmapEnabled = false;
                icon.alphaIsTransparency = true;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (!assetPath.StartsWith(Folder)) return;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            bool sheet = file == "sheet", map = file == "map", clothes = file == "clothes";
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.textureType = sheet ? TextureImporterType.SingleChannel : TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = map ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.sRGBTexture = !sheet;
            importer.mipmapEnabled = map;           // the map is also shown small; the rest is made for one size
            importer.streamingMipmaps = false;
            importer.anisoLevel = 1;
            importer.isReadable = false;
            importer.alphaIsTransparency = clothes || file == "rims";
            importer.maxTextureSize = 4096;
            if (sheet)
            {
                var set = new TextureImporterSettings();
                importer.ReadTextureSettings(set);
                set.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
                importer.SetTextureSettings(set);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 4096,
                // The distances in the sheet stay exact, or letters get rough edges.
                // The start picture melts into the living film, so it must look the same, and it leaves memory right after.
                format = sheet ? TextureImporterFormat.R8 : file == "start" ? TextureImporterFormat.ASTC_4x4 : map ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
