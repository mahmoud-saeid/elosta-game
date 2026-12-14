using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // The gun shop, the radar's blips, and the arrest / knocked-out screen.
    public partial class GameRoot
    {
        // ---- the gun shop: a green booth on the west pavement --------------------------------
        public static readonly Vector3 GunShopPos = new Vector3(-7.0f, 0f, -24f);
        GameObject gunShop;

        public static readonly string[] ShopKeys = { "club", "pipe", "bat", "pistol", "ammo" };
        public static readonly int[] ShopPrice = { 60, 90, 140, 450, 80 };

        void BuildGunShop()
        {
            if (gunShop != null) return;
            gunShop = new GameObject("GunShop");
            gunShop.transform.position = new Vector3(-8.25f, 0.16f, -24f);
            System.Action<Vector3, Vector3, Color, bool> box = (pos, size, col, solid) =>
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.transform.SetParent(gunShop.transform, false);
                g.transform.localPosition = pos;
                g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = Mat(col, 0.25f, 0f);
                if (!solid) Object.Destroy(g.GetComponent<Collider>());
                else g.name = "colGunShop";
            };
            box(new Vector3(0f, 1.2f, 0f), new Vector3(1.4f, 2.4f, 2.8f), new Color(0.16f, 0.28f, 0.2f), true);      // the booth
            box(new Vector3(0.75f, 0.55f, 0f), new Vector3(0.25f, 1.1f, 2.6f), new Color(0.35f, 0.24f, 0.14f), false); // counter
            box(new Vector3(0.62f, 2.72f, 0f), new Vector3(0.12f, 0.92f, 3.0f), new Color(0.16f, 0.04f, 0.03f), false); // sign board
            // the painted sign: «محل أسلحة» and a pistol, facing the street, faintly lit
            var signTex = Resources.Load<Texture2D>("Signs/gunshop");
            if (signTex != null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.name = "gunshop_sign";
                q.transform.SetParent(gunShop.transform, false);
                q.transform.localPosition = new Vector3(0.69f, 2.72f, 0f);
                q.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                q.transform.localScale = new Vector3(2.9f, 0.85f, 1f);
                var sm = new Material(Shader.Find("Standard"));
                sm.mainTexture = signTex;
                sm.SetFloat("_Glossiness", 0.25f);
                sm.EnableKeyword("_EMISSION");
                sm.SetTexture("_EmissionMap", signTex);
                sm.SetColor("_EmissionColor", new Color(0.45f, 0.45f, 0.45f));
                q.GetComponent<Renderer>().sharedMaterial = sm;
            }
            box(new Vector3(0.3f, 2.45f, 0f), new Vector3(1.9f, 0.08f, 3.1f), new Color(0.12f, 0.12f, 0.12f), false);  // awning
            // weapons on the back board
            foreach (var k in new[] { "club", "pipe", "bat" })
            {
                var w = MakeWeapon(k);
                w.transform.SetParent(gunShop.transform, false);
                float z = k == "club" ? -0.8f : (k == "pipe" ? 0f : 0.8f);
                w.transform.localPosition = new Vector3(0.71f, 1.2f, z);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            }
            var ring = GlowDisc("shopRing", new Color(0.95f, 0.3f, 0.25f, 0.35f), new Color(1f, 0.3f, 0.2f));
            ring.transform.position = GunShopPos + new Vector3(0f, 0.2f, 0f);
            ring.transform.localScale = new Vector3(1.8f, 0.01f, 1.8f);
            ring.transform.SetParent(gunShop.transform, true);
        }

        public void OpenShop()
        {
            if (hud == null) return;
            hud.st.shop_open = true;
            hud.st.shop_t = 0f;
            Time.timeScale = 0f;
            if (pad != null) pad.move = Vector2.zero;
            RefreshShop();
        }

        void RefreshShop()
        {
            var st = hud.st;
            st.shop_cash = (int)cash;
            st.shop_owned = weapon;
            st.shop_ammo = ammo;
        }

        public void ShopAction(string key)
        {
            if (hud == null || string.IsNullOrEmpty(key)) return;
            if (key == "close") { hud.st.shop_open = false; Time.timeScale = 1f; return; }
            int i = System.Array.IndexOf(ShopKeys, key);
            if (i < 0) return;
            int price = ShopPrice[i];
            if (key == "ammo" && weapon != "pistol") { ShopNote("لازم يكون معاك مسدس"); return; }
            if (key == weapon) { ShopNote("ده معاك بالفعل"); return; }
            if (cash < price) { ShopNote("مفيش فلوس كفاية"); return; }
            cash -= price;
            if (key == "ammo") { ammo += 12; ShopNote("خدت ١٢ طلقة"); }
            else
            {
                Equip(key);
                ShopNote("اشتريت " + WeaponName(key));
            }
            Sfx.Cash();
            SaveGame();
            RefreshShop();
        }

        void ShopNote(string n) { if (hud != null) { hud.st.shop_note = n; hud.st.shop_note_t = 2f; } }

        // ---- the radar's blips (Unity x, Unity z, kind) -----------------------------------------
        // where the route line on the radar leads: the mission's target, or the delivery
        public bool RouteGoal(out Vector3 goal)
        {
            goal = Vector3.zero;
            if (missions != null && missions.state == "active" && missions.hasTarget) { goal = missions.target; return true; }
            if (jobStage == 1) { goal = JobChain[jobI].pos; return true; }
            return false;
        }

        public void RadarBlips(List<Vector4> outList)
        {
            if (missions != null)
            {
                if (missions.state == "active" && missions.hasTarget) outList.Add(new Vector4(missions.target.x, missions.target.z, 0f, 0f));
                else if (missions.GiverActive() && missions.giver != null) outList.Add(new Vector4(missions.giver.position.x, missions.giver.position.z, 1f, 0f));
            }
            if (jobStage == 1) { var j = JobChain[jobI]; outList.Add(new Vector4(j.pos.x, j.pos.z, 2f, 0f)); }
            else outList.Add(new Vector4(JobGiver.x, JobGiver.z, 3f, 0f));
            outList.Add(new Vector4(PharmPos.x, PharmPos.z, 3f, 0f));
            outList.Add(new Vector4(FoodPos.x, FoodPos.z, 3f, 0f));
            outList.Add(new Vector4(MechPos.x, MechPos.z, 3f, 0f));
            outList.Add(new Vector4(CafeTable.x, CafeTable.z, 3f, 0f));
            outList.Add(new Vector4(GunShopPos.x, GunShopPos.z, 5f, 0f));
            foreach (var p in pickups) if (p.go != null) outList.Add(new Vector4(p.pos.x, p.pos.z, 4f, 0f));
            foreach (var c in cops) if (c != null) outList.Add(new Vector4(c.transform.position.x, c.transform.position.z, 6f, 0f));
            foreach (var n in npcs)
                if (n != null && n.st == "fight" && n.isActiveAndEnabled)
                    outList.Add(new Vector4(n.transform.position.x, n.transform.position.z, 7f, 0f));
        }

        // ---- arrested / knocked out ---------------------------------------------------------------
        // The world slows and drains of colour, the word comes up big, what it cost is shown, the
        // screen goes black and he comes to in front of the police station or the pharmacy.
        string overKind = "";
        float overT;
        bool overMoved;

        void StartOver(string kind)
        {
            overKind = kind;
            overT = 0f;
            overMoved = false;
            float lost = Mathf.Ceil(cash / 2f);
            var lines = new List<string>();
            lines.Add(kind == "busted" ? "دفعت غرامة " + Hud.ArNum((int)lost) + " ج" : "مصاريف العلاج " + Hud.ArNum((int)lost) + " ج");
            if (weapon != "") lines.Add(kind == "busted" ? "السلاح اتصادر" : "السلاح ضاع منك");
            if (hud != null)
            {
                hud.st.over_kind = kind;
                hud.st.over_t = 0f;
                hud.st.over_lines = lines.ToArray();
            }
            Time.timeScale = 0.35f;
        }

        void OverUpdate()
        {
            if (overKind == "") return;
            overT += Time.unscaledDeltaTime;
            if (hud != null) hud.st.over_t = overT;
            if (overT >= 4.2f && !overMoved)
            {
                overMoved = true;
                Time.timeScale = 1f;
                Respawn();
                if (player != null)
                {
                    Vector3 at = overKind == "busted" ? new Vector3(-7.0f, 0.05f, 60f) : new Vector3(-5.2f, 0.05f, -12.5f);
                    player.transform.position = at;
                    Physics.SyncTransforms();
                    if (playerModel != null) playerModel.rotation = Quaternion.Euler(0f, 90f, 0f);
                    if (rig != null) rig.yaw = -Mathf.PI * 0.5f;
                }
                Toast(overKind == "busted" ? "طلعت من القسم" : "فقت قدام الصيدلية");
            }
            if (overT >= 5.1f)
            {
                overKind = "";
                if (hud != null) hud.st.over_kind = "";
            }
        }
    }
}
