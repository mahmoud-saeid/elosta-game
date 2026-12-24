using UnityEditor;
using UnityEngine;

namespace Elosta
{
    // 1.6: import settings for the realistic cast (Microsoft Rocketbox avatars, MIT, Assets/Game/rb).
    // The models come in as Generic rigs: RbCast builds each one's humanoid avatar itself from a
    // T-posed copy of the skeleton, because the files rest in an A-pose. Normal maps are marked as
    // normal maps, the hair cards keep their alpha, and nothing is shrunk below 2048.
    public class RbImport : AssetPostprocessor
    {
        static bool Ours(string p) { return p.StartsWith("Assets/Game/rb/"); }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            mi.importBlendShapes = false;
            mi.importAnimation = assetPath.Contains("/_anim/");
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.isReadable = false;
        }

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 2048;
            if (assetPath.Contains("_normal")) ti.textureType = TextureImporterType.NormalMap;
            if (assetPath.Contains("_opacity")) ti.alphaIsTransparency = true;
        }
    }
}
