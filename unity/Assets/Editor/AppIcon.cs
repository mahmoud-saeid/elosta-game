// The launcher icon of «جاتا بالمصري»: the owner's own picture (a young man, a Cairo taxi, the
// Cairo Tower and the pyramids at sunset), made into icons by tools/user_icon.py. Set for every
// Android icon kind: the picture with see-through corners for the legacy icon, the picture cut to
// a circle for the round icon, and two layers (blurred back / the picture over the visible middle)
// for the adaptive icon newer launchers mask into their own shape.
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class AppIcon
{
    public static void Apply()
    {
        var full = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/icon_1024.png");
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/adaptive_bg.png");
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/adaptive_fg.png");
        var round = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/icon_round.png");
        if (full == null) { Debug.LogWarning("[icon] Assets/Icons/icon_1024.png missing"); return; }
        var target = NamedBuildTarget.Android;
        int n = 0;
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
        {
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var icon in icons)
            {
                if (kind.ToString().Contains("Adaptive") && bg != null && fg != null) icon.SetTextures(bg, fg);
                else if (kind.ToString().Contains("Round") && round != null) icon.SetTexture(round);
                else icon.SetTexture(full);
                n++;
            }
            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }
        // the default icon too, for anything that asks for it
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        Debug.Log("[icon] set " + n + " android icons");
    }
}
