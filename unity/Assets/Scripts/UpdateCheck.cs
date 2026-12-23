using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace Elosta
{
    // Asks the game's website which version is the newest (version.json there) once per launch, and
    // when it is newer than this one puts the notice up on the front menu (HudUpdate.cs). It never
    // interrupts play and never blocks it: with no internet, or an answer that makes no sense,
    // nothing is shown. Nothing about the player or the phone is sent.
    public class UpdateCheck : MonoBehaviour
    {
        const string VersionUrl = "https://gata-bel-masry.vercel.app/version.json";
        public const string PageUrl = "https://gata-bel-masry.vercel.app/#download";

        [System.Serializable] class Answer { public string version; }

        public Hud hud;

        IEnumerator Start()
        {
            using (var rq = UnityWebRequest.Get(VersionUrl))
            {
                rq.timeout = 10;
                yield return rq.SendWebRequest();
                if (rq.result != UnityWebRequest.Result.Success) { Debug.Log("UPDATE no answer: " + rq.error); yield break; }
                string newest = Parse(rq.downloadHandler.text);
                Debug.Log("UPDATE newest=" + newest + " here=" + Application.version);
                if (hud != null && Newer(newest, Application.version)) hud.ShowUpdate(newest, Application.version);
            }
        }

        public static string Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 4000) return "";
            Answer ans = null;
            try { ans = JsonUtility.FromJson<Answer>(text); } catch (System.Exception) { ans = null; }
            return ans != null && ans.version != null ? ans.version.Trim() : "";
        }

        // "1.10" is newer than "1.9"; anything that is not numbers and dots is not newer
        public static bool Newer(string newest, string here)
        {
            int[] n = Parts(newest), h = Parts(here);
            if (n == null || h == null) return false;
            for (int i = 0; i < 3; i++) if (n[i] != h[i]) return n[i] > h[i];
            return false;
        }

        static int[] Parts(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 11) return null;
            var bits = s.Split('.');
            if (bits.Length > 3) return null;
            var res = new int[3];
            for (int i = 0; i < bits.Length; i++) if (!int.TryParse(bits[i], out res[i]) || res[i] < 0) return null;
            return res;
        }
    }
}
