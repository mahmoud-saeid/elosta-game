using UnityEditor;
using UnityEngine;

// The car and city textures sit next to their models as files so they can be compressed the way a
// phone GPU wants. Two hard rules decide what is possible here:
//
//  * every one of these textures is a power of two, and a mip chain can only be generated for a
//    power-of-two texture, so the only usable ASTC block sizes are 4x4 and 8x8. A 6x6 block does
//    not divide 2048 (or 1024, or 64), and Unity answers an impossible block size by importing the
//    texture uncompressed with no warning at all - that is what put 470 MB of raw RGBA32 into the
//    first build that tried 6x6.
//  * normal maps carry geometry, not colour: at 8x8 the panel edges the cars are made of smear.
//    They take 4x4. Colour and metal/rough maps are smooth, so they take 8x8.
//
// Nothing is resized: the body maps stay at 2048 and the city maps at 1024.
public class ModelTextureImport : AssetPostprocessor
{
    const int CarMax = 2048;
    const int CityMax = 1024;

    public static bool IsOurs(string path)
    {
        return path.StartsWith("Assets/Game/v2/") || path.StartsWith("Assets/Game/tex/")
               || path.StartsWith("Assets/Game/kit/") || path.StartsWith("Assets/Game/trees/");
    }

    public static bool IsDataMap(string path)
    {
        string lower = path.ToLowerInvariant();
        return lower.Contains("normal") || lower.Contains("metallic") || lower.Contains("roughness")
               || lower.Contains("orm") || lower.EndsWith("_r.jpg");
    }

    public static int MaxFor(string path)
    {
        return path.StartsWith("Assets/Game/tex/") ? CityMax : CarMax;
    }

    public static TextureImporterFormat FormatFor(string path)
    {
        return IsDataMap(path) ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_8x8;
    }

    public static void Apply(TextureImporter ti, string path)
    {
        string lower = path.ToLowerInvariant();
        if (!lower.EndsWith(".jpg") && !lower.EndsWith(".jpeg") && !lower.EndsWith(".png")) return;

        bool data = IsDataMap(path);
        int max = MaxFor(path);

        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = max;
        ti.wrapMode = (path.StartsWith("Assets/Game/kit/") || path.StartsWith("Assets/Game/trees/"))
            ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.sRGBTexture = !data;
        // the fallen-leaf scatter is a cut-out: keep its coverage in the small mips, or the leaves
        // thin out and vanish a few metres away
        if (lower.Contains("leaves_scatter"))
        {
            ti.alphaIsTransparency = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.5f;
            ti.wrapMode = TextureWrapMode.Clamp;
        }

        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.format = FormatFor(path);
        android.maxTextureSize = max;
        android.compressionQuality = 100;
        ti.SetPlatformTextureSettings(android);

        Debug.Log("TEXFMT " + path + " fmt=" + android.format + " max=" + max + " data=" + data);
    }

    void OnPreprocessTexture()
    {
        if (!IsOurs(assetPath)) return;
        Apply((TextureImporter)assetImporter, assetPath);
    }
}
