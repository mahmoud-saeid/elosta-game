using UnityEditor;
using UnityEngine;

// The car textures now sit next to their models as files, so they can be compressed the way a
// phone GPU wants them: ASTC 6x6 at full size, with the colour space glTF asks for. Textures
// that arrive inside a .glb never pass through an importer, which is why they were going into
// the APK uncompressed.
public class ModelTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        bool city = assetPath.StartsWith("Assets/Game/tex/");
        if (!assetPath.StartsWith("Assets/Game/v2/") && !city) return;
        string lower = assetPath.ToLowerInvariant();
        if (!lower.EndsWith(".jpg") && !lower.EndsWith(".jpeg") && !lower.EndsWith(".png")) return;

        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = 2048;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        if (city) ti.maxTextureSize = 1024;
        // normal, metallic and roughness maps carry data, not colour
        bool data = lower.Contains("normal") || lower.Contains("metallic") || lower.Contains("roughness") || lower.Contains("orm")
                    || lower.EndsWith("_r.jpg");
        ti.sRGBTexture = !data;

        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.maxTextureSize = city ? 1024 : 2048;
        android.compressionQuality = 100;
        ti.SetPlatformTextureSettings(android);
    }
}
