using UnityEngine;

namespace Elosta
{
    // Short vibrations for hits. Handheld.Vibrate is one long buzz (about half a second) and
    // cannot be shortened, so on Android the system vibrator is asked for a number of
    // milliseconds directly. The menu's settings can switch it off (elosta_vibrate).
    public static class Haptics
    {
        public static bool On = true;
        static AndroidJavaObject vib;
        static bool tried;

        public static void Pulse(int ms)
        {
            if (!On || ms <= 0) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!tried)
                {
                    tried = true;
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    {
                        var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                        vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                }
                if (vib != null) vib.Call("vibrate", (long)ms);
            }
            catch (System.Exception) { vib = null; }
#endif
        }

        // never called: it is here so the build asks for the VIBRATE permission
        static void PermissionHook() { Handheld.Vibrate(); }
    }
}
