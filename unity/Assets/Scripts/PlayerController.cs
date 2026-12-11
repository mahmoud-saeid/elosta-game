using UnityEngine;

namespace Elosta
{
    // Port of the walking half of main.gd. Godot coordinates are kept inside this
    // class (gz = -z) so the constants from the original can be read side by side.
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 2.4f;
        public float runSpeed = 6.8f;
        // the stick alone tops out here; the run button is what unlocks his 6.8
        public float walkMax = 4.2f;
        public float gravity = 20f;
        public float halfLen = 72f;
        public Transform model;
        public CameraRig rig;
        public TouchPad pad;

        [System.NonSerialized] public bool runToggle;
        [System.NonSerialized] public bool dead;
        [System.NonSerialized] public bool arrested;
        [System.NonSerialized] public string mode = "foot";
        [System.NonSerialized] public string curAnim = "";
        [System.NonSerialized] public float health = 100f;
        [System.NonSerialized] public float attackT;
        // the pistol held out at the target: the right arm is laid along the facing after the
        // animation has posed it
        [System.NonSerialized] public float aimT;
        [System.NonSerialized] public bool sprinting;
        [System.NonSerialized] public float stamina = 1f;
        [System.NonSerialized] public float moveSpeed;
        [System.NonSerialized] public Vector2 moveStick;
        float runHeldT;
        float breathT;
        float downT;
        float downFor;
        Vector3 modelRest;
        bool restKnown;

        public void KnockDown(float seconds, Vector3 push)
        {
            if (mode != "foot" || dead || arrested) return;
            if (model != null && !restKnown) { modelRest = model.localPosition; restKnown = true; }
            mode = "down";
            downT = 0f;
            downFor = seconds;
            transform.position += new Vector3(push.x, 0f, push.z);
            Physics.SyncTransforms();
            if (model != null && push.sqrMagnitude > 0.01f)
                model.rotation = Quaternion.LookRotation(new Vector3(-push.x, 0f, -push.z), Vector3.up);
            if (animator != null) { Play("Idle"); }
        }
        Transform armR, foreR, handR;
        [System.NonSerialized] public string attackName = "";
        [System.NonSerialized] public int combo;
        [System.NonSerialized] public float comboT, hitT;
        float attackTotal;
        Transform lungeFoe;
        public GameRoot root;

        // read by the on-screen diagnostic in a device build
        public bool Grounded { get { return cc != null && cc.isGrounded; } }
        public float VertSpeed { get { return vy; } }
        // measured, not commanded: metres per second the player really covered across the ground
        public float HorizSpeed { get; private set; }
        // how far the model was lifted or dropped so the soles meet the ground (see FitFeet)
        public float FootShift { get; private set; }
        public string FootInfo { get; private set; }

        CharacterController cc;
        Animator animator;
        float vy;
        float stepT;
        Vector3 lastPos;
        float idleT;
        bool footDone;
        Transform[] soles;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (model != null) animator = model.GetComponent<Animator>();
            if (rig == null) rig = FindObjectOfType<CameraRig>();
            if (pad == null) pad = FindObjectOfType<TouchPad>();
            if (root == null) root = FindObjectOfType<GameRoot>();
            // the controller's skin keeps the capsule this far off the ground; at the default 0.08 m
            // the walker floats a hand's width above the street
            if (cc != null) { cc.skinWidth = 0.02f; cc.minMoveDistance = 0f; }
            lastPos = transform.position;
            FootInfo = "feet: waiting";
            if (model != null)
            {
                var l = new System.Collections.Generic.List<Transform>();
                foreach (var t in model.GetComponentsInChildren<Transform>())
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("toe") && !n.Contains("end")) l.Add(t);
                }
                if (l.Count == 0)
                    foreach (var t in model.GetComponentsInChildren<Transform>())
                        if (t.name.ToLowerInvariant().Contains("foot")) l.Add(t);
                soles = l.ToArray();
            }
        }

        // The model was dropped on the capsule by its bind-pose bounds. A walker in a pose is
        // lower or higher than that, so once he has stood idle for a moment the lowest toe is read
        // and the model is moved until it sits on the ground. Toe-base bones sit about 4 cm above the
        // sole. Once only, clamped to 40 cm, and the result is printed in the diagnostic.
        // how far to move "me" so it stands r away from "other", on the ground plane
        Vector3 Apart(Vector3 me, Vector3 other, float r)
        {
            Vector3 d = me - other; d.y = 0f;
            float m = d.magnitude;
            if (m >= r) return Vector3.zero;
            if (m < 0.001f) { d = -transform.forward; d.y = 0f; m = Mathf.Max(d.magnitude, 0.001f); if (m < 0.01f) { d = Vector3.right; m = 1f; } }
            return d / m * (r - m);
        }

        void FitFeet()
        {
            if (footDone || model == null || soles == null || soles.Length == 0) { if (soles != null && soles.Length == 0) FootInfo = "feet: no toe bones"; return; }
            if (curAnim != "Idle" || attackT > 0f || !cc.isGrounded) { idleT = 0f; return; }
            idleT += Time.deltaTime;
            if (idleT < 0.8f) return;
            float low = float.MaxValue;
            foreach (var t in soles) if (t != null) low = Mathf.Min(low, t.position.y);
            float sole = low - 0.04f;
            float shift = Mathf.Clamp(transform.position.y - sole, -0.4f, 0.4f);
            model.localPosition += new Vector3(0f, shift, 0f);
            FootShift = shift;
            footDone = true;
            FootInfo = "feet: toe y " + low.ToString("F3") + " ground y " + transform.position.y.ToString("F3") + " moved " + shift.ToString("F3");
        }

        // start_attack in main.gd: every third punch in a combo turns into a kick.
        public void Attack(string kind)
        {
            if (mode != "foot" || dead || arrested || attackT > 0f) return;
            if (kind == "Punch")
            {
                combo = comboT > 0f ? combo + 1 : 1;
                comboT = 1f;
                if (combo % 3 == 0) kind = "Kick";
            }
            attackName = kind;
            // His start_attack: the whole take at 1.6x, attack_t = min(length, 1.3) / 1.6, blended in
            // over 0.05 s. The port cut the punch at 0.42 s behind a 0.18 s blend, so what showed was
            // the wind-up: the right arm drawing back toward the camera, read as a punch thrown
            // backwards. Measured on A_Punch.glb the left jab peaks 0.56 s into the take (0.35 s at
            // 1.6x); on A_Kick.glb the right foot is out at 0.85-1.0 s (0.53-0.63 s). The hit lands
            // there, not before the fist or foot arrives.
            attackT = kind == "Kick" ? 1.3f / 1.6f : 1.03f / 1.6f;
            attackTotal = attackT;
            hitT = kind == "Punch" ? 0.35f : 0.55f;
            // Turn to the nearest person in reach, so the blow goes where the player meant it
            Transform foe = NearestFoe(2.6f);
            if (foe != null && model != null)
            {
                Vector3 to = foe.position - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) model.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
            }
            lungeFoe = foe;
            Play(kind, 1.6f, 0.05f);
        }

        // The closest standing person within reach: ahead of the model up to "reach", or anywhere
        // round him within 1.4 m (someone right at his shoulder).
        Transform NearestFoe(float reach)
        {
            if (root == null || model == null) return null;
            float my = model.eulerAngles.y * Mathf.Deg2Rad;
            Vector3 f = new Vector3(Mathf.Sin(my), 0f, Mathf.Cos(my));
            Transform best = null; float bd = reach;
            foreach (var n in root.npcs)
            {
                if (n == null || !n.isActiveAndEnabled || n.st == "down") continue;
                Vector3 d = n.transform.position - transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m >= bd) continue;
                if (m > 1.4f && Vector3.Dot(d / Mathf.Max(m, 0.001f), f) < 0.34f) continue;   // ~70 degrees either side
                bd = m; best = n.transform;
            }
            return best;
        }

        // do_hit in main.gd: one cone in front of the player, 2.1 m, 0.2 dot.
        void DoHit()
        {
            if (root == null) return;
            float dmg = attackName == "Kick" ? 1.6f : 1f;
            Vector3 fwd = model != null
                ? new Vector3(Mathf.Sin(model.eulerAngles.y * Mathf.Deg2Rad), 0f, Mathf.Cos(model.eulerAngles.y * Mathf.Deg2Rad))
                : transform.forward;
            root.PlayerHit(transform.position, fwd, dmg, attackName == "Kick");
        }

        public void Play(string n, float speed = 1f, float fade = 0.18f)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (curAnim != n)
            {
                curAnim = n;
                animator.CrossFade(n, fade);
            }
            animator.speed = speed;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 sv = pad != null ? pad.move : Vector2.zero;
            float yawDeg = rig != null ? rig.yaw * Mathf.Rad2Deg : 0f;

            // In a car the body rides with it (GameRoot.Drive writes the position every frame). The
            // capsule used to keep running here with gravity and the street clamps, and a
            // CharacterController keeps its own copy of the position, so its Move could drag the
            // player back to where he got in: cops, missions and the map would read the wrong spot.
            // It is switched off while driving and switched back on, at the door, when he gets out.
            // knocked flat (a car drove into him, or a heavy blow): on his back for a moment, then up
            if (mode == "down")
            {
                downT += dt;
                if (model != null)
                {
                    float k = Mathf.Clamp01(downT / 0.25f);
                    if (downT > downFor - 0.45f) k = Mathf.Clamp01((downFor - downT) / 0.45f);
                    model.localRotation = Quaternion.Euler(-85f * k, model.localEulerAngles.y, 0f);
                    model.localPosition = new Vector3(modelRest.x, modelRest.y + 0.28f * k, modelRest.z);
                }
                if (downT >= downFor)
                {
                    mode = "foot";
                    if (model != null) { model.localRotation = Quaternion.Euler(0f, model.localEulerAngles.y, 0f); model.localPosition = modelRest; }
                    curAnim = "";
                    Play("Idle");
                }
            }
            if (mode != "foot")
            {
                if (cc != null && cc.enabled) cc.enabled = false;
                vy = 0f;
                lastPos = transform.position;
                return;
            }
            if (cc != null && !cc.enabled) { cc.enabled = true; Physics.SyncTransforms(); }

            // Godot: move = Vector3(sv.x, 0, sv.y).rotated(UP, cam_yaw); forward is -z there.
            Vector3 move = Vector3.zero;
            // Godot space becomes Unity space by mirroring z, and mirroring z reverses the sense of
            // a rotation about Y: his rotated(UP, cam_yaw) is Euler(0, -yaw, 0) here. With +yaw the
            // stick was right only at yaw 0 and exactly reversed at 180 degrees.
            if (sv.magnitude > 0.15f && !dead && !arrested && mode == "foot")
                move = Quaternion.Euler(0f, -yawDeg, 0f) * new Vector3(sv.x, 0f, -sv.y);

            if (comboT > 0f) comboT -= dt;
            if (hitT > 0f)
            {
                hitT -= dt;
                if (hitT <= 0f) DoHit();
            }
            // his main.gd 3244-3260: while attack_t runs the walk block is skipped entirely, so no
            // walk clip is played and speed stays 0. Without this the movement block crossfaded the
            // punch away on the very next frame and the punch never showed.
            bool attacking = attackT > 0f;
            if (attacking)
            {
                attackT -= dt;
                if (attackT <= 0f) { attackName = ""; curAnim = ""; attacking = false; }
            }
            bool run = runToggle || Input.GetKey(KeyCode.LeftShift);
            // Hold the run a second and he sprints: 30 % faster, the stride quickened, for as long
            // as his breath lasts (six seconds from full); it comes back while he is not sprinting.
            bool movingNow = move.magnitude > 0.1f && !attacking;
            if (run && movingNow) runHeldT += dt; else runHeldT = 0f;
            sprinting = runHeldT > 1.0f && stamina > 0.02f;
            if (sprinting) { stamina = Mathf.Max(0f, stamina - dt / 6f); breathT = 0f; }
            else { breathT += dt; if (breathT > 0.8f) stamina = Mathf.Min(1f, stamina + dt * 0.22f); }
            if (stamina <= 0.02f) runHeldT = 0.5f;   // out of breath: back to the run until it returns
            float speed = 0f;
            if (!attacking)
            {
                if (move.magnitude > 0.1f)
                {
                    // Between his two numbers by how far the stick is pushed: his 90 px stick saturates
                    // at once on a phone, so a flat "run above 0.85" left no walk at all. The stick
                    // alone now tops out at walkMax; the run button is held for his 6.8.
                    float defl = Mathf.Clamp01((sv.magnitude - 0.4f) / 0.6f);
                    speed = run ? runSpeed * (sprinting ? 1.3f : 1f) : Mathf.Lerp(walkSpeed, walkMax, defl);
                    // His walk plays at 1.0 for 2.4 m/s. Up to walkMax the feet would skate at 1.0, so
                    // the clip speeds up with the walker: 1.0 at 2.4, 1.75 at 4.2. The run stays at 1.0.
                    float rate = run ? (sprinting ? 1.28f : 1f) : speed / walkSpeed;
                    Play(run ? "Run" : "Walk", Mathf.Clamp(rate, 0.8f, 1.8f));
                    if (model != null)
                    {
                        float target = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                        float y = Mathf.LerpAngle(model.eulerAngles.y, target, Mathf.Min(1f, dt * 12f));
                        model.rotation = Quaternion.Euler(0f, y, 0f);
                    }
                }
                else Play("Idle");
            }

            moveSpeed = speed;
            moveStick = sv;
            Vector3 dirm = move.magnitude > 0.01f ? move.normalized : Vector3.zero;
            // a short step into the blow while it lands (0.2 m), stopping short of whoever is hit
            if (attacking && model != null)
            {
                float el = attackTotal - attackT;
                bool kick = attackName == "Kick";
                if (el > (kick ? 0.30f : 0.12f) && el < (kick ? 0.52f : 0.32f))
                {
                    float my = model.eulerAngles.y * Mathf.Deg2Rad;
                    Vector3 f = new Vector3(Mathf.Sin(my), 0f, Mathf.Cos(my));
                    bool close = false;
                    if (lungeFoe != null) { Vector3 d = lungeFoe.position - transform.position; d.y = 0f; close = d.magnitude < 0.85f; }
                    if (!close) { dirm = f; speed = 0.95f; }
                }
            }
            vy -= gravity * dt;
            // a pull of 0.1 m/s is less than a frame of gravity can undo, so isGrounded flickered
            // and the walker never stood on anything; 2 m/s keeps the capsule pressed to the ground
            if (cc.isGrounded) vy = -2f;
            cc.Move(new Vector3(dirm.x * speed, vy, dirm.z * speed) * dt);

            FitFeet();

            // street clamps, written in Godot space
            Vector3 p = transform.position;
            float gx = p.x, gz = -p.z;
            // People are solid. Walkers and the mission giver have no colliders (they are moved by
            // hand, and a moving static collider would fight the CharacterController), so the
            // walker slid straight through them, and stood inside the giver to talk to him. Each body
            // is a 0.3 m circle against his 0.3 m one, pushed apart on the ground plane.
            if (mode == "foot" && root != null)
            {
                Vector3 push = Vector3.zero;
                foreach (var n in root.npcs)
                {
                    if (n == null || !n.isActiveAndEnabled || n.st == "down") continue;
                    push += Apart(p, n.transform.position, 0.6f);
                }
                if (root.missions != null && root.missions.giver != null)
                    push += Apart(p, root.missions.giver.position, 0.7f);
                if (push.sqrMagnitude > 0f) { gx += push.x; gz -= push.z; }
            }
            if (gz > -70f)
            {
                gx = Mathf.Clamp(gx, -8.6f, 8.6f);
                gz = Mathf.Clamp(gz, -70f, halfLen - 1f);
            }
            else
            {
                gx = Mathf.Clamp(gx, -228f, 228f);
                gz = Mathf.Clamp(gz, -288f, -70f);
            }
            // Only when a clamp actually bit. A CharacterController keeps its own copy of the position,
            // so a plain transform write is undone by its next Move unless the physics scene is synced.
            if (gx != p.x || -gz != p.z)
            {
                transform.position = new Vector3(gx, p.y, -gz);
                Physics.SyncTransforms();
            }
            if (dt > 0f)
            {
                Vector3 dp = transform.position - lastPos; dp.y = 0f;
                HorizSpeed = Mathf.Lerp(HorizSpeed, dp.magnitude / dt, Mathf.Min(1f, dt * 6f));
            }
            lastPos = transform.position;

            if (speed > 0.1f && cc.isGrounded)
            {
                stepT -= dt;
                if (stepT <= 0f) { stepT = run ? 0.3f : 0.46f; Sfx.Step(transform.position); }
            }
            else stepT = 0f;
        }
    
        void LateUpdate()
        {
            if (aimT <= 0f || model == null) return;
            aimT -= Time.deltaTime;
            if (armR == null)
            {
                armR = GameRoot.SkinBone(model, "RightArm");
                foreR = GameRoot.SkinBone(model, "RightForeArm");
                handR = GameRoot.SkinBone(model, "RightHand");
            }
            if (armR == null || foreR == null || handR == null) return;
            // a little down from level, along where he faces
            Vector3 dir = (model.forward + Vector3.down * 0.06f).normalized;
            armR.rotation = Quaternion.FromToRotation(foreR.position - armR.position, dir) * armR.rotation;
            foreR.rotation = Quaternion.FromToRotation(handR.position - foreR.position, dir) * foreR.rotation;
        }
    }
}
