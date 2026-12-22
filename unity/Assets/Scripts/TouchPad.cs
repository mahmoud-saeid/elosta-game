using UnityEngine;

namespace Elosta
{
    // Touch controls from main.gd _input: title button first, then HUD buttons, then
    // a stick anywhere in the left 45% of the screen, then look-drag anywhere else.
    public class TouchPad : MonoBehaviour
    {
        public Vector2 move;
        public CameraRig rig;
        public Hud hud;
        public GameRoot root;

        // the run button keeps its own finger: with one shared button slot, a punch pressed while
        // running took the slot, and letting go of run no longer stopped the run
        int stickId = -1, lookId = -1, btnId = -1;
        int runId = -1;
        Vector2 stickOrigin, stickPos;

        void Awake()
        {
            if (rig == null) rig = FindObjectOfType<CameraRig>();
            if (hud == null) hud = FindObjectOfType<Hud>();
            if (root == null) root = FindObjectOfType<GameRoot>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float vpX = Screen.width, vpY = Screen.height;

            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    Vector2 p = t.position;
                    if (t.phase == TouchPhase.Began)
                    {
                        if (hud != null && hud.st.title_on)
                        {
                            if (root != null) root.MenuAction(hud.MenuTap(p));
                            continue;
                        }
                        if (hud != null && hud.st.shop_open)
                        {
                            if (root != null) root.ShopAction(hud.ShopTap(p));
                            continue;
                        }
                        if (hud != null && !string.IsNullOrEmpty(hud.st.over_kind)) continue;
                        // his tap(): the mission choice and fail buttons take a direct tap
                        if (root != null && root.missions != null && hud != null && root.missions.Tap(hud.ToCanvas(p)))
                            continue;
                        // the phone takes the tap while it is open, as his tap() does
                        if (hud != null && hud.st.phone_open)
                        {
                            string pk = hud.PhoneTap(hud.ToCanvas(p));
                            if (!string.IsNullOrEmpty(pk)) { if (root != null) root.PhoneTap(pk); continue; }
                        }
                        string b = hud != null ? hud.ButtonAt(p) : "";
                        if (!string.IsNullOrEmpty(b))
                        {
                            if (b == "run") runId = t.fingerId; else btnId = t.fingerId;
                            if (root != null) root.Button(b);
                            continue;
                        }
                        if (p.x < vpX * 0.45f && stickId == -1)
                        {
                            stickId = t.fingerId; stickOrigin = p; stickPos = p; move = Vector2.zero;
                            if (hud != null) { hud.st.stick_on = true; hud.st.stick_origin = hud.ToCanvas(stickOrigin); hud.st.stick_pos = hud.st.stick_origin; }
                        }
                        else if (lookId == -1) lookId = t.fingerId;
                    }
                    else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    {
                        if (t.fingerId == stickId)
                        {
                            stickPos = p;
                            // 1.4: full push at the drawn ring's edge on any screen (it was 90 px, a few mm on a sharp phone)
                            float reach = Mathf.Max(90f, 80f * (hud != null ? hud.UiScale : 1f));
                            Vector2 v = (stickPos - stickOrigin) / reach;
                            // main.gd reads Godot touch positions, y down; Unity's are y up. Every
                            // consumer of pad.move is written for the Godot sign, so flip it here.
                            v.y = -v.y;
                            move = Vector2.ClampMagnitude(v, 1f);
                            if (hud != null) hud.st.stick_pos = hud.ToCanvas(stickPos);
                        }
                        else if (t.fingerId == lookId && rig != null)
                        {
                            rig.yaw -= t.deltaPosition.x * 0.006f;
                            rig.manualT = Time.time;
                            rig.pitch = Mathf.Clamp(rig.pitch - t.deltaPosition.y * 0.004f, 0.08f, 0.9f);
                        }
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        if (t.fingerId == stickId) { stickId = -1; move = Vector2.zero; if (hud != null) hud.st.stick_on = false; }
                        if (t.fingerId == lookId) lookId = -1;
                        if (t.fingerId == btnId) btnId = -1;
                        if (t.fingerId == runId)
                        {
                            runId = -1;
                            // the run button is held: letting go of it is what stops the run
                            if (root != null && root.player != null) root.player.runToggle = false;
                        }
                    }
                }
            }
            else
            {
                runId = -1;
                float kx = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                float ky = (Input.GetKey(KeyCode.S) ? 1f : 0f) - (Input.GetKey(KeyCode.W) ? 1f : 0f);
                move = new Vector2(kx, ky);
                if (rig != null)
                {
                    if (Input.GetKey(KeyCode.Q)) rig.yaw += dt * 1.8f;
                    if (Input.GetKey(KeyCode.E)) rig.yaw -= dt * 1.8f;
                }
                if (Input.GetKeyDown(KeyCode.J) && root != null) root.Button("punch");
                if (Input.GetKeyDown(KeyCode.K) && root != null) root.Button("kick");
                if (Input.GetKeyDown(KeyCode.H) && root != null) root.Button("horn");
                if (root != null && root.player != null) root.player.runToggle = Input.GetKey(KeyCode.R);
                if (Input.GetKeyDown(KeyCode.Space) && hud != null && hud.st.title_on && root != null) root.MenuAction("continue");
                if (Input.GetKeyDown(KeyCode.Escape) && root != null) root.OpenMenu();
                if (hud != null && hud.st.title_on && Input.GetMouseButtonDown(0) && root != null) root.MenuAction(hud.MenuTap(Input.mousePosition));
                if (hud != null && hud.st.shop_open && Input.GetMouseButtonDown(0) && root != null) root.ShopAction(hud.ShopTap(Input.mousePosition));
            }
        }
    }
}
