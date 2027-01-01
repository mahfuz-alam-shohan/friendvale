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
        const string BuildingRoot = "Assets/_Friendvale/Art/Building/";
        const string EffectRoot = "Assets/_Friendvale/Art/Effects/Resources/Effects/";
        const string NatureRoot = "Assets/_Friendvale/Art/Nature/";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(SkyRoot)) { SkyTexture(); return; }
            if (assetPath == BuildingRoot + "wear.png") { Wear(); return; }
            if (assetPath == "Assets/_Friendvale/Art/Effects/Water/water.png") { Wear(); return; }   // plain numbers too
            if (assetPath.StartsWith(BuildingRoot)) { Sheet(4, 6, 8192, assetPath.Contains("albedo")); return; }
            if (assetPath == EffectRoot + "puffs.png") { Puffs(); return; }
            if (assetPath == EffectRoot + "mayo.png") { Puffs(TextureImporterFormat.ASTC_4x4); return; }
            if (assetPath == NatureRoot + "land.jpg") { Sheet(2, 2, 2048, true); return; }
            if (assetPath.StartsWith(NatureRoot)) { CutOut(assetPath.EndsWith("fartrees.png") ? 1024 : 2048); return; }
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

        /// <summary>The town's wear (tools/art/wear.py) and the fountain's water (tools/effects/water.py): four plain numbers in one picture, no colours.</summary>
        void Wear()
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 2;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 1024,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }

        /// <summary>Smoke, fire and water: colours ready-mixed with their cover, squared in the shader. The mayonnaise's sheet too: four plain numbers that have little to do with each other.</summary>
        void Puffs(TextureImporterFormat phone = TextureImporterFormat.ASTC_5x5)
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            Android(importer, 1024, phone);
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

        /// <summary>A sheet of surfaces cut into the layers of one texture array: left to right, top to bottom.</summary>
        void Sheet(int columns, int rows, int size, bool color)
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2DArray;
            var set = new TextureImporterSettings();
            importer.ReadTextureSettings(set);
            set.flipbookColumns = columns;
            set.flipbookRows = rows;
            set.npotScale = TextureImporterNPOTScale.None;
            set.mipmapEnabled = true;
            set.sRGBTexture = color;
            set.wrapMode = TextureWrapMode.Repeat;
            set.filterMode = FilterMode.Trilinear;   // or a line where the copies change size walks along with the viewer
            set.aniso = 3;
            importer.SetTextureSettings(set);
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.Compressed;
            Android(importer, size, TextureImporterFormat.ASTC_6x6);
        }

        /// <summary>Leaves, grass, flowers and far trees, cut out by alpha. Small copies keep as much leaf as the big one.</summary>
        void CutOut(int size)
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;    // the sheets already carry leaf colour past their edges
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.4f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 2;
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.Compressed;
            Android(importer, size, TextureImporterFormat.ASTC_6x6);
        }

        static void Android(TextureImporter importer, int size, TextureImporterFormat format)
        {
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = size,
                format = format,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
