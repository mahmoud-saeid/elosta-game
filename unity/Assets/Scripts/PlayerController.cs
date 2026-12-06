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
        [System.NonSerialized] public string attackName = "";
        [System.NonSerialized] public int combo;
        [System.NonSerialized] public float comboT, hitT;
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
            attackT = kind == "Kick" ? 0.55f : 0.42f;
            hitT = kind == "Punch" ? 0.28f : 0.35f;
            Play(kind, 1.6f);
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

        public void Play(string n, float speed = 1f)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (curAnim != n)
            {
                curAnim = n;
                animator.CrossFade(n, 0.18f);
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
            float speed = 0f;
            if (!attacking)
            {
                if (move.magnitude > 0.1f)
                {
                    // Between his two numbers by how far the stick is pushed: his 90 px stick saturates
                    // at once on a phone, so a flat "run above 0.85" left no walk at all. The stick
                    // alone now tops out at walkMax; the run button is held for his 6.8.
                    float defl = Mathf.Clamp01((sv.magnitude - 0.4f) / 0.6f);
                    speed = run ? runSpeed : Mathf.Lerp(walkSpeed, walkMax, defl);
                    // His walk plays at 1.0 for 2.4 m/s. Up to walkMax the feet would skate at 1.0, so
                    // the clip speeds up with the walker: 1.0 at 2.4, 1.75 at 4.2. The run stays at 1.0.
                    float rate = run ? speed / runSpeed : speed / walkSpeed;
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

            Vector3 dirm = move.magnitude > 0.01f ? move.normalized : Vector3.zero;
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
    }
}
