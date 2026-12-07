using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // The sound of main.gd, clip for clip and level for level. Every number below is his:
    // Godot's volume_db is turned into a linear volume with 10^(db/20), his unit_size becomes the
    // source's minDistance and his max_distance its maxDistance, with the inverse-distance fall-off
    // he chose (ATTENUATION_INVERSE_DISTANCE is the same 1/distance curve as Unity's Logarithmic).
    // No ducking, no mixer: his build had none, so a loud clip is loud over a quiet one.
    //
    // The clips are held in an array on this object (filled when the scene is built), so they are
    // referenced by the scene and ship inside the APK.
    public class Sfx : MonoBehaviour
    {
        public AudioClip[] clips;
        public GameRoot root;

        static Sfx I;
        readonly Dictionary<string, AudioClip> byName = new Dictionary<string, AudioClip>();

        AudioSource street, calm, chase, crowd, engine, siren;
        float hornT = 6f;          // his horn_t
        float vendNext;            // his vend_next_ms, in seconds here
        int vendLast = -1;
        float copBarkAt = -100f;   // his cop_bark_ms
        int taxiLast = -1;
        readonly List<Car> traffic = new List<Car>();
        float sirenSeen = -100f;
        int sirenFrame = -1;
        readonly Dictionary<Npc, float> npcBark = new Dictionary<Npc, float>();

        public static bool MusicOn = true;
        // the till: purchases, wages, deliveries paid
        public static void Cash() { if (I != null && Camera.main != null) Shot("cash", Camera.main.transform.position, -6f, 50f); }
        public static float Lin(float db) { return db <= -79f ? 0f : Mathf.Pow(10f, db / 20f); }

        void Awake()
        {
            I = this;
            if (clips != null)
                foreach (var c in clips) if (c != null) byName[c.name] = c;
        }

        void OnDestroy() { if (I == this) I = null; }

        AudioClip Clip(string n)
        {
            if (n.StartsWith("voice/")) n = n.Substring(6);
            AudioClip c;
            return byName.TryGetValue(n, out c) ? c : null;
        }

        AudioSource Make(string name, string clip, bool loop, float db, bool spatial, float unit, float maxd, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = Clip(clip);
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = Lin(db);
            s.spatialBlend = spatial ? 1f : 0f;
            s.dopplerLevel = 0f;
            if (spatial)
            {
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = unit;
                s.maxDistance = maxd;
            }
            return s;
        }

        void Start()
        {
            if (root == null) root = FindObjectOfType<GameRoot>();
            // a camera made in code has no listener, and without one nothing is heard
            if (FindObjectsOfType<AudioListener>().Length == 0)
            {
                var cam = Camera.main;
                if (cam != null) cam.gameObject.AddComponent<AudioListener>();
            }
            AudioListener.volume = 1f;

            // _audio() in main.gd
            street = Make("street", "street", true, -24f, false, 0f, 0f, Vector3.zero);
            calm = Make("music_calm", "music_calm", true, -80f, false, 0f, 0f, Vector3.zero);
            chase = Make("music_chase", "music_chase", true, -80f, false, 0f, 0f, Vector3.zero);
            // the cafe is at Godot (7.6, 0, 30), lifted 1.2 m
            crowd = Make("crowd", "crowd", true, -16f, true, 4f, 16f, new Vector3(7.6f, 1.2f, -30f));
            engine = Make("engine", "engine", true, -12f, true, 5f, 30f, Vector3.zero);
            siren = Make("siren", "siren", true, -10f, true, 6f, 60f, Vector3.zero);
            if (street.clip != null) street.Play();
            if (calm.clip != null) { calm.volume = 0f; calm.Play(); }
            if (chase.clip != null) { chase.volume = 0f; chase.Play(); }
            if (crowd.clip != null) crowd.Play();
            vendNext = Time.time + 1f;
        }

        float calmDb = -80f, chaseDb = -80f;
        float duckDb;

        void Update()
        {
            float dt = Time.deltaTime;
            var pl = root != null ? root.player : null;

            // the two music loops, crossfaded by the wanted stars at 18 dB a second (main.gd 323-335)
            if (root != null && pl != null)
            {
                float calmT = -26f, chaseT = -80f;
                if (root.hud != null && root.hud.st.title_on) calmT = -22f;
                if (root.stars > 0) { calmT = -80f; chaseT = pl.mode == "car" ? -21f : -23f; }
                if (pl.dead || pl.arrested) { calmT = -34f; chaseT = -80f; }
                calmDb = Mathf.MoveTowards(calmDb, calmT, dt * 18f);
                chaseDb = Mathf.MoveTowards(chaseDb, chaseT, dt * 18f);
                // the music steps back 8 dB while the narrator speaks: down in a quarter second, back
                // up over a second, so the line is heard and the music does not pump
                duckDb = Narration.Speaking ? Mathf.MoveTowards(duckDb, -8f, dt * 32f) : Mathf.MoveTowards(duckDb, 0f, dt * 8f);
                float mus = MusicOn ? 1f : 0f;   // the menu's music switch
                calm.volume = Lin(calmDb + duckDb) * mus;
                chase.volume = Lin(chaseDb + duckDb) * mus;
            }

            // traffic horn: ONE street timer, 6 to 16 s, and the horn comes from one moving car.
            // In main.gd the timer is counted down inside the per-car loop, so six cars ran it six
            // times fast; that is a timer bug, not the intent, and is not copied.
            traffic.Clear();
            foreach (var c in Car.All)
                if (c != null && !c.parked && c.enabled) traffic.Add(c);
            if (traffic.Count > 0)
            {
                hornT -= dt;
                if (hornT <= 0f)
                {
                    hornT = Random.Range(6f, 16f);
                    var hc = traffic[Random.Range(0, traffic.Count)];
                    Shot("horn", hc.transform.position + new Vector3(0f, 0.9f, 0f), -11f, 48f);
                }
            }

            // the siren stops when no cop has called it for a moment, i.e. the pursuit is over
            if (siren != null && siren.isPlaying && Time.time - sirenSeen > 0.5f) siren.Stop();

            // the vendor: every 12 to 20 s, when the player is within 18 m of the stall at Godot
            // (6.4, 1.6, -14), a different one of four lines
            if (pl != null && Time.time > vendNext)
            {
                vendNext = Time.time + Random.Range(12f, 20f);
                var kv = new Vector3(6.4f, 1.6f, 14f);
                Vector2 dv = new Vector2(kv.x - pl.transform.position.x, kv.z - pl.transform.position.z);
                if (dv.magnitude < 18f && !pl.dead && !pl.arrested)
                {
                    int vi = Random.Range(0, 4), guard = 0;
                    while (vi == vendLast && guard++ < 8) vi = Random.Range(0, 4);
                    vendLast = vi;
                    Shot("voice/vend" + (vi + 1), kv, -15f, 18f);
                }
            }
        }

        // ---- calls from the game ----

        public static void Shot(string name, Vector3 pos, float db, float maxd, float pitch = 1f)
        {
            if (I == null) return;
            var c = I.Clip(name);
            if (c == null) return;
            var go = new GameObject("sfx_" + name);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = c;
            s.volume = Lin(db);
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = 7f;      // his unit_size default in _shot
            s.maxDistance = maxd;
            s.Play();
            Object.Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        public static void Voice2D(string name, float db)
        {
            if (I == null) return;
            var c = I.Clip(name);
            if (c == null) return;
            var go = new GameObject("voice_" + name);
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.volume = Lin(db); s.spatialBlend = 0f;
            s.Play();
            Object.Destroy(go, c.length + 0.2f);
        }

        // his step_t sound: step1 or step2 at random, 13 dB down, heard within 12 m. The small
        // random pitch is the one thing added, so it does not tick like a metronome.
        public static void Step(Vector3 pos)
        {
            Shot(Random.value < 0.5f ? "step1" : "step2", pos, -13f, 12f, Random.Range(0.94f, 1.06f));
        }

        // do_hit: punch or kick at the player's chest, -4 dB, 30 m
        public static void Hit(Vector3 pos, bool kick)
        {
            Shot(kick ? "kick" : "punch", pos + new Vector3(0f, 1.2f, 0f), -4f, 30f);
        }

        // a hit npc barks at most once every 4 s
        public static void NpcBark(Npc n)
        {
            if (I == null || n == null) return;
            float last;
            if (I.npcBark.TryGetValue(n, out last) && Time.time - last < 4f) return;
            I.npcBark[n] = Time.time;
            Shot(Random.value < 0.5f ? "voice/npc1" : "voice/npc2", n.transform.position + new Vector3(0f, 1.5f, 0f), -12f, 20f);
        }

        // a cop within 25 m of a wanted player barks, at most once every 6 s
        public static void CopBark(Vector3 pos)
        {
            if (I == null || Time.time - I.copBarkAt < 6f) return;
            I.copBarkAt = Time.time;
            Shot(Random.value < 0.5f ? "voice/cop1" : "voice/cop2", pos + new Vector3(0f, 1.6f, 0f), -12f, 30f);
        }

        // The siren rides on a chasing cop and stops when none is left. (main.gd starts it once and
        // never stops or moves it; that is not copied.) Every chasing cop calls this each frame, the
        // first call in a frame places it, and the siren stops half a second after the calls stop.
        public static void SirenFrom(Vector3 pos)
        {
            if (I == null || I.siren == null || I.siren.clip == null) return;
            I.sirenSeen = Time.time;
            if (I.sirenFrame != Time.frameCount)
            {
                I.sirenFrame = Time.frameCount;
                I.siren.transform.position = pos + new Vector3(0f, 1.7f, 0f);
            }
            if (!I.siren.isPlaying) I.siren.Play();
        }

        // the engine follows the driven car, pitch 0.65 at rest to 1.8 at 22 m/s
        public static void Engine(Vector3 pos, float speed)
        {
            if (I == null || I.engine == null || I.engine.clip == null) return;
            I.engine.transform.position = pos + new Vector3(0f, 0.4f, 0f);
            I.engine.pitch = 0.65f + Mathf.Clamp01(Mathf.Abs(speed) / 22f) * 1.15f;
            if (!I.engine.isPlaying) I.engine.Play();
        }

        public static void EngineOff() { if (I != null && I.engine != null) I.engine.Stop(); }

        public static void Adhan()
        {
            Voice2D("adhan", -6f);
        }

        // taxi voice line: one of four, never the same as the last (main.gd 2860, 3744-3751)
        public static void TaxiLine()
        {
            if (I == null) return;
            int ti = Random.Range(0, 4), guard = 0;
            while (ti == I.taxiLast && guard++ < 8) ti = Random.Range(0, 4);
            I.taxiLast = ti;
            Voice2D("voice/taxi" + (ti + 1), -12f);
        }

        // for a car explosion, when the port has one: two booms, the second 8 dB down and offset
        public static void Boom(Vector3 pos)
        {
            Shot("boom", pos, 2f, 90f);
            Shot("boom", pos + new Vector3(3f, 0f, 2f), -6f, 60f);
        }
    }
}
