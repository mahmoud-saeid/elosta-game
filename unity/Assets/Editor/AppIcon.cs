// The launcher icon «GTA مصري»: a Cairo skyline at sunset (pyramids, a minaret, Cairo Tower) under
// the name, drawn for this game (tools/icon.py). Set for every Android icon kind: the full picture
// for the legacy and round icons, and two layers (sky and city / the name, inside the safe middle)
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
        if (full == null) { Debug.LogWarning("[icon] Assets/Icons/icon_1024.png missing"); return; }
        var target = NamedBuildTarget.Android;
        int n = 0;
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
        {
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var icon in icons)
            {
                if (kind.ToString().Contains("Adaptive") && bg != null && fg != null) icon.SetTextures(bg, fg);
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
