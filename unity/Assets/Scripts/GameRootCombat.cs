using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // Weapons and the police on foot.
    //
    // Weapons lie about the street and the city: a wooden club, an iron pipe, a bat, and two
    // pistols in out-of-the-way places. Walk up and take one; it is carried in the right hand.
    // Clubs hit harder and a little further than a fist (two blows or one instead of three);
    // with the pistol the attack button fires at the nearest person or car in front.
    //
    // A police car that reaches him while he is on foot stops and lets two plain-clothes men out
    // (المباحث). They run him down and hit him; four blows that land, or his health falling low,
    // and he is arrested. He can outrun them, drive off, or knock them down (which raises the heat).
    public partial class GameRoot
    {
        // ---- weapons -----------------------------------------------------------------------
        class Pickup { public Vector3 pos; public string kind; public GameObject go, ring; public float back = -1f; }
        readonly List<Pickup> pickups = new List<Pickup>();
        [System.NonSerialized] public string weapon = "";
        [System.NonSerialized] public int ammo;
        GameObject held;
        float pickupSpin;

        static readonly object[][] PickupSpots = {
            new object[] { new Vector3(-7.6f, 0f, 30f), "club" },
            new object[] { new Vector3(7.8f, 0f, -44f), "pipe" },
            new object[] { new Vector3(-7.8f, 0f, -58f), "bat" },
            new object[] { new Vector3(7.6f, 0f, 52f), "club" },
            new object[] { new Vector3(-90f, 0f, 78f), "pipe" },
            new object[] { new Vector3(-122f, 0f, 219f), "bat" },
            new object[] { new Vector3(126f, 0f, 96f), "pistol" },
            new object[] { new Vector3(-168f, 0f, 77.5f), "pistol" },
        };

        public static string WeaponName(string k)
        {
            switch (k)
            {
                case "club": return "الشومة";
                case "pipe": return "الماسورة";
                case "bat": return "المضرب";
                case "pistol": return "المسدس";
            }
            return "";
        }

        float WeaponDamage()
        {
            switch (weapon) { case "club": return 1.6f; case "pipe": return 2.2f; case "bat": return 3f; }
            return 1f;
        }

        float WeaponReach() { return weapon == "club" || weapon == "pipe" || weapon == "bat" ? 0.5f : 0f; }

        static Material Mat(Color c, float gloss, float metal)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        // the objects themselves, built from primitives along local +y (the hand turns them)
        static GameObject MakeWeapon(string kind)
        {
            var root = new GameObject("weapon_" + kind);
            System.Action<PrimitiveType, Vector3, Vector3, Quaternion, Material> part = (pt, pos, scale, rot, mat) =>
            {
                var g = GameObject.CreatePrimitive(pt);
                if (Application.isPlaying) Object.Destroy(g.GetComponent<Collider>()); else Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                g.transform.localRotation = rot;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            };
            var id = Quaternion.identity;
            if (kind == "club")
            {
                var wood = Mat(new Color(0.42f, 0.27f, 0.14f), 0.15f, 0f);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(0.055f, 0.45f, 0.055f), id, wood);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.062f, 0.06f, 0.062f), id, Mat(new Color(0.15f, 0.12f, 0.1f), 0.2f, 0f));
            }
            else if (kind == "pipe")
            {
                var iron = Mat(new Color(0.42f, 0.43f, 0.45f), 0.45f, 0.8f);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(0.045f, 0.45f, 0.045f), id, iron);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.86f, 0f), new Vector3(0.065f, 0.035f, 0.065f), id, Mat(new Color(0.35f, 0.3f, 0.26f), 0.3f, 0.7f));
            }
            else if (kind == "bat")
            {
                var wood = Mat(new Color(0.78f, 0.6f, 0.36f), 0.35f, 0f);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.04f, 0.24f, 0.04f), id, wood);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), new Vector3(0.07f, 0.2f, 0.07f), id, wood);
                part(PrimitiveType.Sphere, new Vector3(0f, 0.82f, 0f), new Vector3(0.07f, 0.04f, 0.07f), id, wood);
                part(PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.05f, 0.015f, 0.05f), id, Mat(new Color(0.1f, 0.1f, 0.1f), 0.2f, 0f));
            }
            else
            {
                var black = Mat(new Color(0.06f, 0.06f, 0.07f), 0.55f, 0.6f);
                part(PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.03f, 0.11f, 0.045f), Quaternion.Euler(-14f, 0f, 0f), black);
                part(PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.06f), new Vector3(0.032f, 0.035f, 0.17f), id, black);
            }
            return root;
        }

        void SpawnPickups()
        {
            foreach (var s in PickupSpots)
            {
                var p = new Pickup { pos = (Vector3)s[0], kind = (string)s[1] };
                PlacePickup(p);
                pickups.Add(p);
            }
        }

        void PlacePickup(Pickup p)
        {
            var g = MakeWeapon(p.kind);
            g.transform.position = p.pos + new Vector3(0f, 0.08f, 0f);
            g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 90f);
            // a soft ring under it, so it can be found on the pavement
            var ring = GlowDisc("weaponRing", new Color(1f, 0.85f, 0.35f, 0.35f), new Color(1f, 0.7f, 0.15f));
            ring.transform.position = p.pos + new Vector3(0f, 0.03f, 0f);
            ring.transform.localScale = new Vector3(1.3f, 0.01f, 1.3f);
            p.go = g;
            p.ring = ring;
        }

        int NearPickup(Vector3 pp)
        {
            for (int i = 0; i < pickups.Count; i++)
                if (pickups[i].go != null && Flat(pickups[i].pos, pp) < 1.4f) return i;
            return -1;
        }

        void TakePickup(int i)
        {
            if (i < 0 || i >= pickups.Count || pickups[i].go == null) return;
            var p = pickups[i];
            Object.Destroy(p.go);
            if (p.ring != null) Object.Destroy(p.ring);
            p.go = null;
            p.ring = null;
            p.back = 90f;
            Equip(p.kind);
            Toast(p.kind == "pistol" ? "خدت المسدس، ١٢ طلقة. الضرب بقى ضرب نار" : "خدت " + WeaponName(p.kind));
        }

        void Equip(string kind)
        {
            DropWeapon();
            weapon = kind;
            ammo = kind == "pistol" ? 12 : 0;
            held = MakeWeapon(kind);
            Transform hand = HandBone();
            if (hand == null) { held.SetActive(false); return; }
            PutInHand(hand, held);
        }

        // in the right fist: the grip across the palm, the business end out past the thumb
        public static readonly Vector3 GripEuler = new Vector3(0f, 0f, -90f);
        public static readonly Vector3 GripOffset = new Vector3(0f, 0.08f, 0.02f);

        // The grip comes from the hand's own bones, not from a guessed axis (the guess had the
        // club pointing backwards out of the fist): a stick held in a fist runs along the line of
        // the knuckles, out past the index finger, tipped a little toward where the fingers point.
        public static void PutInHand(Transform hand, GameObject w)
        {
            Transform index = null, pinky = null, middle = null;
            foreach (var t in hand.GetComponentsInChildren<Transform>(true))
            {
                // mixamo names, and the 1.6 cast's Biped ones (Finger1 index, Finger2 middle, Finger4 little)
                if (index == null && (t.name.EndsWith("Index1") || t.name.EndsWith(" Finger1"))) index = t;
                else if (pinky == null && (t.name.EndsWith("Pinky1") || t.name.EndsWith(" Finger4"))) pinky = t;
                else if (middle == null && (t.name.EndsWith("Middle1") || t.name.EndsWith(" Finger2"))) middle = t;
            }
            w.transform.SetParent(hand, false);
            Vector3 ls = hand.lossyScale;
            w.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, ls.x), 1f / Mathf.Max(0.0001f, ls.y), 1f / Mathf.Max(0.0001f, ls.z));
            if (index == null || pinky == null || middle == null)
            {
                w.transform.localRotation = Quaternion.Euler(GripEuler);
                w.transform.position = hand.position + hand.rotation * GripOffset;
                return;
            }
            Vector3 fingers = (middle.position - hand.position).normalized;
            Vector3 knuckles = (index.position - pinky.position);
            knuckles = (knuckles - Vector3.Dot(knuckles, fingers) * fingers).normalized;
            bool gun = w.name == "weapon_pistol";
            // a pistol points along the fingers; a stick along the knuckles, tipped 30 degrees
            Vector3 along = gun ? fingers : (knuckles * Mathf.Cos(0.52f) + fingers * Mathf.Sin(0.52f)).normalized;
            // the pistol's barrel is its local z and its grip its local y; a stick is round, along y
            w.transform.rotation = gun ? Quaternion.LookRotation(fingers, knuckles) : Quaternion.FromToRotation(Vector3.up, along);
            // in the fist: halfway along the knuckles, a little in toward the palm and fingertips
            Vector3 grip = (index.position + pinky.position) * 0.5f + fingers * 0.03f;
            w.transform.position = gun ? grip - knuckles * 0.05f : grip - along * 0.1f;
        }

        // for the editor's frame of the hero holding each weapon
        public static GameObject WeaponForShot(Transform hand, string kind)
        {
            var w = MakeWeapon(kind);
            PutInHand(hand, w);
            return w;
        }

        public void DropWeapon()
        {
            weapon = "";
            ammo = 0;
            if (held != null) Object.Destroy(held);
            held = null;
        }

        Transform handBone;
        Transform HandBone()
        {
            if (handBone != null) return handBone;
            if (playerModel == null) return null;
            handBone = SkinBone(playerModel, "RightHand");
            return handBone;
        }

        // a bone the visible mesh is actually skinned to. The hero's file carries a second,
        // unanimated copy of the skeleton, and the first "RightHand" in the hierarchy belongs to
        // it: a club put there hung at his hip while his fists were up.
        static string BipedName(string mixamo)
        {
            bool left = mixamo.StartsWith("Left");
            bool right = mixamo.StartsWith("Right");
            if (!left && !right) return null;
            string part = mixamo.Substring(left ? 4 : 5);
            string side = left ? " L " : " R ";
            if (part == "Hand") return side + "Hand";
            if (part == "ForeArm") return side + "Forearm";
            if (part == "Arm") return side + "UpperArm";
            if (part == "Shoulder") return side + "Clavicle";
            return null;
        }

        public static Transform SkinBone(Transform model, string suffix)
        {
            Transform best = null;
            int most = -1;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.bones == null || smr.bones.Length <= most) continue;
                foreach (var b in smr.bones)
                    if (b != null && b.name.EndsWith(suffix)) { best = b; most = smr.bones.Length; break; }
            }
            if (best != null) return best;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(suffix)) return t;
            // 1.6: the realistic cast has Biped bone names (Bip01 R Hand and the like)
            string biped = BipedName(suffix);
            if (biped != null)
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith(biped)) return t;
            return null;
        }

        // the pistol: the nearest person in front, or else the nearest close by, or a car ahead
        void Shoot()
        {
            if (player == null || player.mode != "foot" || player.dead || player.arrested) return;
            if (shotCool > 0f) return;
            if (ammo <= 0) { DropWeapon(); Toast("الطلق خلص"); return; }
            shotCool = 0.42f;
            ammo--;
            Vector3 from = player.transform.position + new Vector3(0f, 1.35f, 0f);
            Vector3 fwd = playerModel != null ? playerModel.forward : player.transform.forward;
            fwd.y = 0f; fwd.Normalize();
            Npc target = null;
            float best = 26f;
            foreach (var n in npcs)
            {
                if (n == null || !n.isActiveAndEnabled || n.st == "down") continue;
                Vector3 d = n.transform.position - player.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m >= best) continue;
                if (m > 6f && Vector3.Dot(d / Mathf.Max(0.001f, m), fwd) < 0.55f) continue;
                best = m; target = n;
            }
            Vector3 aim = fwd;
            if (target != null)
            {
                aim = target.transform.position - player.transform.position; aim.y = 0f; aim.Normalize();
                if (playerModel != null) playerModel.rotation = Quaternion.LookRotation(aim, Vector3.up);
            }
            player.aimT = 0.8f;
            Vector3 muzzle = from + aim * 0.55f;
            Vector3 end = muzzle + aim * 30f;
            Sfx.Shot("gun", muzzle, 2f, 70f);
            if (rig != null) rig.Shake(0.07f, 0.08f);
            if (target != null)
            {
                end = target.transform.position + new Vector3(0f, 1.2f, 0f);
                if (Random.value < 0.88f)
                {
                    target.hp -= 2.2f;
                    target.transform.position += aim * 0.25f;
                    if (target.hp <= 0f) Ko(target); else target.OnHit();
                    if (target.officer) { heat += 1f * dHeat; }
                }
            }
            else
            {
                RaycastHit hit;
                if (Physics.Raycast(muzzle, aim, out hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var car = hit.collider.GetComponentInParent<Car>();
                    if (car != null && !car.blown) car.hp = Mathf.Max(0f, car.hp - 14f);
                }
            }
            Fx.Muzzle(muzzle, end);
            // gunfire is heard: everyone near runs, and the police take an interest
            ScareAround(player.transform.position, 30f, null);
            heat += 0.35f * dHeat;
            heatDecay = 0f;
            int ns = Mathf.Min(5, Mathf.CeilToInt(heat));
            if (ns != stars) { stars = ns; if (hud != null) hud.st.stars_flash_t = 0.4f; }
            if (ammo == 0) Toast("آخر طلقة");
        }
        float shotCool;

        // ---- the men on foot ------------------------------------------------------------------
        readonly List<Npc> officers = new List<Npc>();
        int officerHits;
        int grabHits;
        float grabClock;

        void OfficersOut(Cop c)
        {
            c.menOut = true;
            if (missions == null) return;
            Vector3 side = c.transform.right;
            for (int k = 0; k < 2; k++)
            {
                Vector3 at = c.transform.position + side * (k == 0 ? -1.6f : 1.6f) + c.transform.forward * 0.6f;
                at.y = 0.05f;
                // 1.6: uniformed police get out at one and two stars, the detectives from three
                var go = missions.Person(stars >= 3 ? "suit" : "police", at);
                if (go == null) continue;
                go.name = "officer_" + k;
                var n = go.GetComponent<Npc>();
                if (n == null) n = go.AddComponent<Npc>();
                n.root = this;
                n.player = player.transform;
                n.officer = true;
                n.brave = 1f;
                n.hp = 4f;
                n.punchDmg = 7f;
                n.st = "fight";
                n.ft = 9999f;
                if (n.animator == null) n.animator = go.GetComponentInChildren<Animator>();
                npcs.Add(n);
                officers.Add(n);
                c.men.Add(n);
                ArmOfficer(n, stars >= 3 ? "pistol" : "club");
                if (stars >= 3) n.shooter = true;
            }
            Toast(stars >= 3 ? "المباحث نزلت ومعاها سلاح!" : "الشرطة نزلت وراك بالعصيان!");
        }

        public void OfficerGrab(Npc n)
        {
            grabHits++;
            grabClock = 0f;
            if (player == null || player.arrested || player.dead) return;
            if (grabHits >= 4 || player.health < 28f)
            {
                grabHits = 0;
                BeginArrest();
            }
        }

        // the stick or the pistol in an officer's right hand
        void ArmOfficer(Npc n, string kind)
        {
            var hand = SkinBone(n.transform, "RightHand");
            if (hand == null) return;
            foreach (Transform ch in hand) if (ch.name.StartsWith("weapon_")) Object.Destroy(ch.gameObject);
            var w = MakeWeapon(kind);
            PutInHand(hand, w);
        }

        // he hit a policeman, or the stars reached three: every man on foot draws his pistol
        public void OfficersDraw()
        {
            foreach (var n in officers)
            {
                if (n == null || n.shooter || n.st == "down") continue;
                n.shooter = true;
                ArmOfficer(n, "pistol");
            }
        }

        public bool PoliceNear(float r)
        {
            if (player == null) return false;
            Vector3 pp = player.transform.position;
            foreach (var c in cops) if (c != null && Flat(c.transform.position, pp) < r) return true;
            foreach (var n in officers) if (n != null && n.st != "down" && Flat(n.transform.position, pp) < r) return true;
            return false;
        }

        // ---- a fight draws a crowd ----------------------------------------------------------
        // Hit somebody and the people round him may join in: up to three more, each taking a
        // place in a ring round the player, punching and kicking. The timid still run.
        void GangUp(Npc victim)
        {
            if (player == null) return;
            Vector3 pp = player.transform.position;
            int fighting = 0;
            foreach (var n in npcs) if (n != null && n.st == "fight" && !n.officer && Flat(n.transform.position, pp) < 14f) fighting++;
            var cands = new List<Npc>();
            foreach (var n in npcs)
            {
                if (n == null || n == victim || n.officer || n.persistent || n.st == "down" || n.st == "fight" || !n.isActiveAndEnabled) continue;
                if (Flat(n.transform.position, pp) > 14f) continue;
                cands.Add(n);
            }
            cands.Sort((a, b) => b.brave.CompareTo(a.brave));
            foreach (var n in cands)
            {
                if (fighting >= 4) break;
                if (n.brave < 0.3f || Random.value > 0.7f) continue;
                n.st = "fight";
                n.ft = 18f;
                fighting++;
            }
            // spread everyone fighting him round a ring
            int k = 0;
            float off = Random.Range(0f, Mathf.PI * 2f);
            var ring = new List<Npc>();
            foreach (var n in npcs) if (n != null && n.st == "fight" && !n.shooter && Flat(n.transform.position, pp) < 16f) ring.Add(n);
            foreach (var n in ring) { n.slot = off + k * Mathf.PI * 2f / Mathf.Max(1, ring.Count); k++; }
            if (fighting >= 3) Toast("اتلموا عليك!", "خناقة");
        }

        // ---- hitting a car with somebody in it -----------------------------------------------
        // The driver gets out and runs, gets out and comes at him, or puts his foot down and
        // drives into him, which knocks him flat and hurts.
        void PunchCar(Vector3 pos, Vector3 fwd, float dmg, bool kick)
        {
            Car best = null;
            float bd = 3.2f;
            foreach (var c in Car.All)
            {
                if (c == null || c.blown || c == driveCar || c.GetComponent<Cop>() != null) continue;
                Vector3 d = c.transform.position - pos; d.y = 0f;
                float m = d.magnitude;
                if (m > bd || Vector3.Dot(d.normalized, fwd) < 0.1f) continue;
                best = c; bd = m;
            }
            if (best == null) return;
            best.hp = Mathf.Max(0f, best.hp - (kick ? 4f : 2.5f) * dmg);
            if (rig != null) rig.Shake(0.1f, 0.12f);
            if (!HasDriver(best) || best.GetComponent<CarRam>() != null) return;
            float r = Random.value;
            Vector3 toPlayer = player.transform.position - best.transform.position;
            bool inFront = Vector3.Dot(toPlayer, best.transform.forward) > 0.5f;
            if (r < 0.34f && inFront && Flat(best.transform.position, player.transform.position) > 2.2f) Ram(best);
            else DriverOut(best, r < 0.67f ? "flee" : "fight");
        }

        static bool HasDriver(Car c)
        {
            foreach (Transform ch in c.transform) if (ch.name == "driver" && ch.gameObject.activeSelf) return true;
            return false;
        }

        // the car stops where it is and its driver steps out on his side
        public void DriverFlees(Car c) { DriverOut(c, "flee"); }

        void DriverOut(Car c, string how)
        {
            StopCar(c);
            ShowDrivers(c, false);
            if (missions == null) return;
            string[] who = { "Remy", "Alex", "casual_2", "worker", "Kate" };
            Vector3 at = c.transform.position - c.transform.right * 1.5f;
            at.y = Mathf.Abs(at.z) < 72f && Mathf.Abs(at.x) < 12f ? 0.05f : 0.05f;
            var go = missions.Person(who[Random.Range(0, who.Length)], at);
            if (go == null) return;
            go.name = "driver_out";
            var n = go.GetComponent<Npc>();
            if (n == null) n = go.AddComponent<Npc>();
            n.root = this;
            n.player = player.transform;
            if (n.animator == null) n.animator = go.GetComponentInChildren<Animator>();
            n.roam = true;
            n.roamA = at; n.roamB = at + c.transform.forward * 20f;
            n.brave = how == "fight" ? 1f : 0f;
            npcs.Add(n);
            if (how == "fight") { n.st = "fight"; n.ft = 18f; Toast("السواق نزل يضربك!", "خناقة"); }
            else { n.st = "flee"; n.ft = 9f; Toast("السواق نزل وجري!", "عربية"); }
        }

        void StopCar(Car c)
        {
            var rf = c.GetComponent<RoadFollower>();
            if (rf != null) Object.Destroy(rf);
            c.external = false;
            c.parked = true;
        }

        void Ram(Car c)
        {
            var rf = c.GetComponent<RoadFollower>();
            if (rf != null) Object.Destroy(rf);
            c.external = true;
            var r = c.gameObject.AddComponent<CarRam>();
            r.root = this;
            r.car = c;
            Toast("السواق داس عليك!", "عربية");
        }

        void OfficersLeave()
        {
            foreach (var n in officers)
            {
                if (n == null) continue;
                npcs.Remove(n);
                Object.Destroy(n.gameObject);
            }
            officers.Clear();
            foreach (var c in cops) if (c != null) { c.menOut = false; c.men.Clear(); }
            officerHits = 0;
            grabHits = 0;
        }

        // ---- per frame --------------------------------------------------------------------------
        void CombatUpdate(float dt)
        {
            if (pickups.Count == 0) { SpawnPickups(); BuildGunShop(); }
            SpawnOuter();
            pickupSpin += dt;
            foreach (var p in pickups)
            {
                if (p.go != null)
                {
                    p.go.transform.position = p.pos + new Vector3(0f, 0.08f + 0.04f * Mathf.Sin(pickupSpin * 2.2f + p.pos.x), 0f);
                    continue;
                }
                p.back -= dt;
                if (p.back <= 0f && (player == null || Flat(p.pos, player.transform.position) > 20f)) PlacePickup(p);
            }
            if (shotCool > 0f) shotCool -= dt;
            grabClock += dt;
            if (grabClock > 6f) grabHits = 0;
            for (int i = officers.Count - 1; i >= 0; i--)
                if (officers[i] == null) officers.RemoveAt(i);
            if (stars >= 3 && officers.Count > 0) OfficersDraw();
            // the weapon goes with him into a car and comes back out in his hand
            if (held != null) held.SetActive(player != null && player.mode != "car");
            if (hud != null)
            {
                hud.st.weapon = weapon == "" ? "" : (weapon == "pistol" ? "مسدس " + Hud.ArNum(ammo) : (weapon == "club" ? "شومة" : (weapon == "pipe" ? "ماسورة" : "مضرب")));
                hud.st.weapon_gun = weapon == "pistol";
            }
        }
    }

    // a driver who has had enough: he reverses a little, then drives at the player for two
    // seconds; reaching him knocks him down and hurts. After that the car stops and the driver
    // gets out and runs.
    public class CarRam : MonoBehaviour
    {
        public GameRoot root;
        public Car car;
        float t;
        float spd;
        bool hit;

        void Update()
        {
            if (car == null || root == null || root.player == null || car.blown) { Destroy(this); return; }
            float dt = Time.deltaTime;
            t += dt;
            Vector3 pp = root.player.transform.position;
            Vector3 d = pp - transform.position; d.y = 0f;
            if (t < 0.5f) { transform.position -= transform.forward * 2.5f * dt; return; }   // the engine roars, he backs up
            if (!hit && t < 3f)
            {
                spd = Mathf.MoveTowards(spd, 11f, 14f * dt);
                Vector3 dir = Vector3.RotateTowards(transform.forward, d.normalized, 1.6f * dt, 0f);
                transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up);
                transform.position += transform.forward * spd * dt;
                if (d.magnitude < 2.1f && root.player.mode == "foot")
                {
                    hit = true;
                    root.HurtPlayer(18f);
                    root.player.KnockDown(1.8f, transform.forward * 1.6f);
                    if (root.rig != null) root.rig.Shake(0.3f, 0.3f);
                    Sfx.Hit(pp, true);
                    root.Toast("العربية خبطتك!", "عربية");
                }
                return;
            }
            // brake to a stop, then the driver legs it
            spd = Mathf.MoveTowards(spd, 0f, 18f * dt);
            transform.position += transform.forward * spd * dt;
            if (spd <= 0.01f)
            {
                car.external = false;
                car.parked = true;
                root.DriverFlees(car);
                Destroy(this);
            }
        }
    }
}
