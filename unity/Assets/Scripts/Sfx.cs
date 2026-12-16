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
        // the city around him (all synthesised or his own files): a far traffic bed, people
        // talking wherever a few of them are together, and the engines of the nearest cars
        AudioSource cityBed, crowdNear, engA, engB;
        float hornT = 6f;          // his horn_t
        float vendNext;            // his vend_next_ms, in seconds here
        int vendLast = -1;
        float copBarkAt = -100f;   // his cop_bark_ms
        int taxiLast = -1;
        readonly List<Car> traffic = new List<Car>();
        float sirenSeen = -100f;
        int sirenFrame = -1;
        float sirenD;
        readonly Dictionary<Npc, float> npcBark = new Dictionary<Npc, float>();

        public static bool MusicOn = true;
        // the till: purchases, wages, deliveries paid
        public static void Cash() { if (I != null && Camera.main != null) Shot("cash", Camera.main.transform.position, -6f, 50f); }
        public static void Horn(Vector3 pos) { Shot("horn", pos + new Vector3(0f, 0.9f, 0f), -6f, 60f, 1f); }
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
            siren = Make("siren", "siren", true, -3f, true, 10f, 140f, Vector3.zero);
            // 1.1: the player has to know he is being chased, so the siren is loud and partly
            // non-spatial: it never fades below a clear level while a cop is after him
            if (siren != null) siren.spatialBlend = 0.55f;
            if (street.clip != null) street.Play();
            if (calm.clip != null) { calm.volume = 0f; calm.Play(); }
            if (chase.clip != null) { chase.volume = 0f; chase.Play(); }
            if (crowd.clip != null) crowd.Play();
            cityBed = Make("city_bed", "city_bed", true, -20f, false, 0f, 0f, Vector3.zero);
            crowdNear = Make("crowd_near", "crowd", true, -18f, true, 3f, 22f, Vector3.zero);
            engA = Make("eng_a", "engine", true, -16f, true, 3f, 26f, Vector3.zero);
            engB = Make("eng_b", "engine", true, -16f, true, 3f, 26f, Vector3.zero);
            foreach (var a in new[] { cityBed, crowdNear, engA, engB })
                if (a != null && a.clip != null) { a.volume = 0f; a.time = Random.Range(0f, a.clip.length * 0.9f); a.Play(); }
            vendNext = Time.time + 1f;
        }

        float calmDb = -80f, chaseDb = -80f;
        float horn2T, horn2Pitch = 1f;
        Vector3 horn2Pos;
        float cityDb = -80f;
        float crowdNearDb = -80f;

        void CityUpdate(float dt, PlayerController pl)
        {
            if (pl == null || root == null) return;
            Vector3 p = pl.transform.position;
            bool menu = root.hud != null && root.hud.st.title_on;
            // the far traffic bed: everywhere, a little louder out in the open, softer at night
            float night = NightLights.I != null ? NightLights.I.night : 0f;
            bool outside = Mathf.Abs(p.z) > 72f || Mathf.Abs(p.x) > 12f;
            float cityT = (outside ? -17f : -20f) - 5f * night - (menu ? 6f : 0f);
            cityDb = Mathf.MoveTowards(cityDb, cityT, dt * 20f);
            if (cityBed != null) cityBed.volume = Lin(cityDb);
            // people talking: the middle of whoever stands within 16 m, louder the more of them
            Vector3 sum = Vector3.zero;
            int cnt = 0;
            foreach (var n in root.npcs)
            {
                if (n == null || !n.isActiveAndEnabled || n.st == "down") continue;
                Vector3 q = n.transform.position;
                if ((q - p).sqrMagnitude > 16f * 16f) continue;
                sum += q; cnt++;
            }
            float crowdT = cnt >= 2 ? Mathf.Lerp(-24f, -13f, Mathf.Clamp01((cnt - 2) / 5f)) : -80f;
            crowdNearDb = Mathf.MoveTowards(crowdNearDb, crowdT, dt * 18f);
            if (crowdNear != null)
            {
                if (cnt > 0) crowdNear.transform.position = Vector3.Lerp(crowdNear.transform.position, sum / cnt + Vector3.up * 1.5f, Mathf.Min(1f, dt * 2f));
                crowdNear.volume = Lin(crowdNearDb);
            }
            // the two nearest moving cars carry an engine each, pitched by how fast they go
            Car a = null;
            Car b = null;
            float da = 26f * 26f;
            float db = 26f * 26f;
            foreach (var c in traffic)
            {
                if (c == null || c == root.driveCar) continue;
                float d2 = (c.transform.position - p).sqrMagnitude;
                if (d2 < da) { b = a; db = da; a = c; da = d2; }
                else if (d2 < db) { b = c; db = d2; }
            }
            Engine(engA, a, dt);
            Engine(engB, b, dt);
        }

        void Engine(AudioSource src, Car c, float dt)
        {
            if (src == null) return;
            if (c == null) { src.volume = Mathf.MoveTowards(src.volume, 0f, dt * 2f); return; }
            src.transform.position = c.transform.position + Vector3.up * 0.6f;
            src.volume = Mathf.MoveTowards(src.volume, Lin(-15f), dt * 2f);
            src.pitch = Mathf.Lerp(src.pitch, c.parked && !c.external ? 0.7f : 0.95f, dt * 2f);
        }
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

            // Horns: one timer for the city, 3.5 to 9 s, from a moving car within 70 m of him
            // (street traffic and the road cars outside), each horn its own pitch, a third of them
            // a double toot. In main.gd the timer ran inside the per-car loop, six times too fast.
            traffic.Clear();
            Vector3 lp = pl != null ? pl.transform.position : Vector3.zero;
            foreach (var c in Car.All)
                if (c != null && c.enabled && !c.blown && (!c.parked || c.external) && (pl == null || (c.transform.position - lp).sqrMagnitude < 70f * 70f)) traffic.Add(c);
            if (traffic.Count > 0)
            {
                hornT -= dt;
                if (hornT <= 0f)
                {
                    hornT = Random.Range(3.5f, 9f);
                    var hc = traffic[Random.Range(0, traffic.Count)];
                    float hp = Random.Range(0.85f, 1.2f);
                    Shot("horn", hc.transform.position + new Vector3(0f, 0.9f, 0f), -11f, 55f, hp);
                    if (Random.value < 0.33f) { horn2T = 0.28f; horn2Pos = hc.transform.position; horn2Pitch = hp; }
                }
            }
            if (horn2T > 0f) { horn2T -= dt; if (horn2T <= 0f) Shot("horn", horn2Pos + new Vector3(0f, 0.9f, 0f), -12f, 55f, horn2Pitch); }
            CityUpdate(dt, pl);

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
            // the siren sits on the nearest chasing cop (the first call in a frame resets the pick)
            Vector3 ear = Camera.main != null ? Camera.main.transform.position : pos;
            float d = (pos - ear).sqrMagnitude;
            if (I.sirenFrame != Time.frameCount || d < I.sirenD)
            {
                I.sirenFrame = Time.frameCount;
                I.sirenD = d;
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
            Voice2D("adhan", -9f);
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
