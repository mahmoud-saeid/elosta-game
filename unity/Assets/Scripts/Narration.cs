using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // The narration hook: a moment in the game raises a named event together with the name of the
    // clip that belongs to it. The clip name lives in the mission data next to the event (see
    // MissionSystem.NARR), so the story can be re-voiced by editing data, not code.
    //
    // Nothing here requires an audio file to exist. A name with no clip behind it is looked up once,
    // remembered as missing, and skipped, so a build with no Narration folder runs exactly as it did
    // before this existed.
    public static class Narration
    {
        // every raised moment, for anything that wants to listen without playing audio
        public static event System.Action<string> Raised;

        static NarrationVoice voice;
        static readonly HashSet<string> missing = new HashSet<string>();

        public static void Raise(string ev, string clip)
        {
            if (!string.IsNullOrEmpty(ev) && Raised != null) Raised(ev);
            if (string.IsNullOrEmpty(clip) || missing.Contains(clip)) return;
            var c = Resources.Load<AudioClip>("Narration/" + clip);
            if (c == null) { missing.Add(clip); return; }
            if (voice == null)
            {
                var go = new GameObject("Narration");
                // the editor's frame shots start missions too, outside play mode, where this throws
                if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
                voice = go.AddComponent<NarrationVoice>();
            }
            voice.Play(c);
        }

        // true while a line is being spoken; Sfx lowers the music under it
        public static bool Speaking { get { return voice != null && voice.Playing; } }

        // true when a clip with this name is in the build, for anything that wants to ask first
        public static bool Has(string clip)
        {
            return !string.IsNullOrEmpty(clip) && Resources.Load<AudioClip>("Narration/" + clip) != null;
        }
    }

    // One AudioSource, one clip at a time: a new line cuts the previous one, as narration should.
    public class NarrationVoice : MonoBehaviour
    {
        AudioSource src;

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
        }

        public bool Playing { get { return src != null && src.isPlaying; } }

        public void Play(AudioClip c)
        {
            if (src == null || c == null) return;
            if (src.isPlaying) src.Stop();
            src.clip = c;
            src.Play();
        }
    }
}
