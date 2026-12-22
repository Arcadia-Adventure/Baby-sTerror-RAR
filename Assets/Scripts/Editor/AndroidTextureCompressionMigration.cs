using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Moves the Android textures that ship in the build off Crunch and onto ASTC. Crunched textures
/// are decoded on the CPU every time a scene loads them, which made GamePlay slow to open; ASTC
/// goes to the GPU as-is and takes less memory. iOS and the default settings are left alone.
/// </summary>
public static class AndroidTextureCompressionMigration
{
    const string Android = "Android";

    // Low-detail data maps (AO, metallic/smoothness, roughness) hold up at the coarser block size.
    static readonly string[] MaskSuffixes = { "_ao", "_m", "_ambientocclusion", "_metallic", "_roughness" };

    [MenuItem("Baby's Terror/Optimize/Android Textures: Crunch → ASTC")]
    static void Migrate()
    {
        List<TextureImporter> importers = CrunchedAndroidTextures();
        var counts = new Dictionary<TextureImporterFormat, int>();

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (TextureImporter importer in importers)
            {
                TextureImporterFormat format = AstcFormatFor(importer);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(Android);
                if (!android.overridden)
                {
                    TextureImporterPlatformSettings defaults = importer.GetDefaultPlatformTextureSettings();
                    android.maxTextureSize = defaults.maxTextureSize;
                    android.resizeAlgorithm = defaults.resizeAlgorithm;
                    android.compressionQuality = defaults.compressionQuality;
                }

                android.overridden = true;
                android.format = format;
                android.crunchedCompression = false;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();

                counts.TryGetValue(format, out int count);
                counts[format] = count + 1;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        string summary = string.Join(", ", counts.Select(pair => $"{pair.Value} to {pair.Key}"));
        Debug.Log($"[AndroidTextureCompressionMigration] Moved {importers.Count} Android textures off Crunch: {summary}");
    }

    /// <summary>The textures in the build whose Android import is Crunch-compressed.</summary>
    public static List<TextureImporter> CrunchedAndroidTextures()
    {
        var result = new List<TextureImporter>();
        foreach (string path in AssetDatabase.GetDependencies(BuildRoots(), true))
        {
            if (!path.StartsWith("Assets/") || AssetImporter.GetAtPath(path) is not TextureImporter importer)
                continue;

            if (IsCrunched(importer))
                result.Add(importer);
        }

        return result;
    }

    // What ends up in the player: the enabled build scenes and everything in a Resources folder.
    static string[] BuildRoots()
    {
        IEnumerable<string> scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path);
        IEnumerable<string> resources = AssetDatabase.GetAllAssetPaths()
            .Where(path => path.StartsWith("Assets/") && path.Contains("/Resources/") && !AssetDatabase.IsValidFolder(path));
        return scenes.Concat(resources).ToArray();
    }

    static bool IsCrunched(TextureImporter importer)
    {
        TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(Android);
        TextureImporterPlatformSettings settings = android.overridden ? android : importer.GetDefaultPlatformTextureSettings();

        switch (settings.format)
        {
            case TextureImporterFormat.ETC_RGB4Crunched:
            case TextureImporterFormat.ETC2_RGBA8Crunched:
            case TextureImporterFormat.DXT1Crunched:
            case TextureImporterFormat.DXT5Crunched:
                return true;
            case TextureImporterFormat.Automatic:
                return settings.crunchedCompression && settings.textureCompression != TextureImporterCompression.Uncompressed;
            default:
                return false;
        }
    }

    static TextureImporterFormat AstcFormatFor(TextureImporter importer)
    {
        if (importer.textureType == TextureImporterType.Sprite)
            return TextureImporterFormat.ASTC_4x4;

        string name = Path.GetFileNameWithoutExtension(importer.assetPath).ToLowerInvariant();
        if (importer.textureType == TextureImporterType.Default && MaskSuffixes.Any(name.EndsWith))
            return TextureImporterFormat.ASTC_8x8;

        return TextureImporterFormat.ASTC_6x6;
    }
}
