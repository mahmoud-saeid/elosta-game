using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // Life outside the street. His Godot game only ever had people and traffic in the avenue; the
    // corniche, the bridge, the island, the pyramids and the citadel were empty. Cars now run the
    // outer roads (RoadFollower), people walk the corniche promenade, the bridge, the island and
    // the citadel approach, and tourists stand about at the pyramids and Bab Zuweila.
    public partial class GameRoot
    {
        bool outerSpawned;

        static readonly Color[] OuterPaint = {
            new Color(0.82f, 0.82f, 0.80f), new Color(0.12f, 0.12f, 0.13f), new Color(0.55f, 0.08f, 0.07f),
            new Color(0.16f, 0.24f, 0.42f), new Color(0.62f, 0.64f, 0.66f), new Color(0.85f, 0.78f, 0.55f) };

        // who walks where: model, start, end (Unity space); a zero-length stretch stands still
        static readonly object[][] OuterPeople = {
            // the Nile promenade along the sea wall, west and east of the bridge
            new object[] { "Remy", new Vector3(-130f, 0.05f, 89.4f), new Vector3(-20f, 0.05f, 89.4f) },
            new object[] { "Kate", new Vector3(-40f, 0.05f, 89.2f), new Vector3(-120f, 0.05f, 89.2f) },
            new object[] { "casual_2", new Vector3(-100f, 0.05f, 89.6f), new Vector3(-16f, 0.05f, 89.6f) },
            new object[] { "worker", new Vector3(16f, 0.05f, 89.4f), new Vector3(56f, 0.05f, 89.4f) },
            new object[] { "Megan", new Vector3(54f, 0.05f, 89.2f), new Vector3(14f, 0.05f, 89.2f) },
            // under the buildings on the corniche's north side
            new object[] { "punk", new Vector3(-190f, 0.05f, 77.8f), new Vector3(-110f, 0.05f, 77.8f) },
            new object[] { "Alex", new Vector3(60f, 0.05f, 77.8f), new Vector3(180f, 0.05f, 77.8f) },
            new object[] { "casual_hoodie", new Vector3(170f, 0.05f, 77.6f), new Vector3(70f, 0.05f, 77.6f) },
            new object[] { "suit", new Vector3(-60f, 0.05f, 77.6f), new Vector3(-24f, 0.05f, 77.6f) },
            // over the bridge and on the island
            new object[] { "Remy", new Vector3(6.2f, 0.4f, 94f), new Vector3(6.2f, 0.4f, 134f) },
            new object[] { "Kate", new Vector3(-6.2f, 0.4f, 132f), new Vector3(-6.2f, 0.4f, 94f) },
            new object[] { "worker", new Vector3(-36f, 0.1f, 150f), new Vector3(36f, 0.1f, 150f) },
            new object[] { "casual_2", new Vector3(30f, 0.1f, 176f), new Vector3(-30f, 0.1f, 176f) },
            new object[] { "Megan", new Vector3(-8f, 0.1f, 156f), new Vector3(-8f, 0.1f, 156f) },
            // Bab Zuweila
            new object[] { "Alex", new Vector3(-104f, 0.05f, 79f), new Vector3(-88f, 0.05f, 79f) },
            new object[] { "suit", new Vector3(-99f, 0.05f, 80.5f), new Vector3(-99f, 0.05f, 80.5f) },
            new object[] { "casual_hoodie", new Vector3(-93f, 0.05f, 80.2f), new Vector3(-93f, 0.05f, 80.2f) },
            // the citadel approach
            new object[] { "punk", new Vector3(126f, 0.05f, 82f), new Vector3(126f, 0.05f, 102f) },
            new object[] { "Kate", new Vector3(134f, 0.05f, 100f), new Vector3(134f, 0.05f, 84f) },
            // tourists at the pyramids, and a guide walking them along
            new object[] { "Kate", new Vector3(-128f, 0.05f, 224f), new Vector3(-128f, 0.05f, 224f) },
            new object[] { "Megan", new Vector3(-131f, 0.05f, 225.5f), new Vector3(-131f, 0.05f, 225.5f) },
            new object[] { "suit", new Vector3(-125f, 0.05f, 226f), new Vector3(-125f, 0.05f, 226f) },
            new object[] { "Remy", new Vector3(-112f, 0.05f, 222f), new Vector3(-112f, 0.05f, 222f) },
            new object[] { "worker", new Vector3(-170f, 0.05f, 216f), new Vector3(-108f, 0.05f, 216f) },
            new object[] { "casual_2", new Vector3(-176f, 0.05f, 220f), new Vector3(-176f, 0.05f, 220f) },
            // walking the desert road's verge
            new object[] { "Alex", new Vector3(-189.5f, 0.05f, 110f), new Vector3(-189.5f, 0.05f, 200f) },
        };

        // The citadel's gate at the head of its stairs stood open onto a courtyard with nothing in
        // it, and past the walls the world ran out. The gate is shut now: two studded wooden leaves
        // and a bar, solid to walk into and to the camera.
        void CitadelGate()
        {
            var g = new GameObject("CitadelGate");
            g.transform.position = new Vector3(130f, 0f, 99.0f);
            System.Action<Vector3, Vector3, Color, string> part = (pos, size, col, nm) =>
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = nm;
                b.transform.SetParent(g.transform, false);
                b.transform.localPosition = pos;
                b.transform.localScale = size;
                b.GetComponent<Renderer>().sharedMaterial = Mat(col, 0.2f, nm == "stud" ? 0.7f : 0f);
                if (nm == "stud" || nm == "bar") Object.Destroy(b.GetComponent<Collider>());
            };
            var wood = new Color(0.28f, 0.17f, 0.09f);
            part(new Vector3(-2.55f, 9.0f, 0f), new Vector3(5.0f, 6.4f, 0.35f), wood, "colGateL");
            part(new Vector3(2.55f, 9.0f, 0f), new Vector3(5.0f, 6.4f, 0.35f), wood, "colGateR");
            part(new Vector3(0f, 9.2f, -0.25f), new Vector3(10.4f, 0.3f, 0.2f), new Color(0.12f, 0.12f, 0.12f), "bar");
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 6; k++)
                    part(new Vector3(-4.4f + k * 1.76f, 6.6f + i * 1.5f, -0.2f), new Vector3(0.12f, 0.12f, 0.08f), new Color(0.15f, 0.14f, 0.13f), "stud");
            // and an invisible wall the width of the stairs at their head, so nobody slips past
            var w = new GameObject("colCitadelHead");
            w.transform.SetParent(g.transform, false);
            w.transform.localPosition = new Vector3(0f, 9f, -0.4f);
            w.AddComponent<BoxCollider>().size = new Vector3(14f, 8f, 0.6f);
        }

        void SpawnOuter()
        {
            if (outerSpawned || missions == null || player == null) return;
            outerSpawned = true;
            var rnd = new System.Random(17);

            // ---- cars: two on each corniche lane, one on each of the others ----
            var tpls = new List<GameObject>();
            if (sedanTemplate != null) tpls.Add(sedanTemplate);
            if (missions.hatchTemplate != null) tpls.Add(missions.hatchTemplate);
            if (missions.microbusTemplate != null) tpls.Add(missions.microbusTemplate);
            int nCars = 0;
            if (tpls.Count > 0)
            {
                for (int li = 0; li < RoadFollower.Lanes.Length; li++)
                {
                    int per = li < 2 ? 3 : 1;
                    for (int k = 0; k < per; k++)
                    {
                        var tpl = tpls[(li + k) % tpls.Count];
                        var go = Object.Instantiate(tpl);
                        go.name = "road_car_" + li + "_" + k;
                        go.SetActive(true);
                        var a = RoadFollower.Lanes[li][0];
                        var b = RoadFollower.Lanes[li][1];
                        float f = (k + 0.15f + (float)rnd.NextDouble() * 0.2f) / per;
                        Vector3 p = Vector3.Lerp(a, b, f);
                        p.y = tpl.transform.position.y + 60f;   // the templates wait 60 m under the map
                        go.transform.position = p;
                        Vector3 d = b - a; d.y = 0f;
                        go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                        if (tpl != missions.microbusTemplate)
                            MissionSystem.PaintBody(go, OuterPaint[rnd.Next(OuterPaint.Length)]);
                        var car = go.AddComponent<Car>();
                        car.external = true;
                        var rf = go.AddComponent<RoadFollower>();
                        rf.a = a; rf.b = b;
                        rf.speed = 8f + (float)rnd.NextDouble() * 3f;
                        nCars++;
                    }
                }
            }

            // ---- people ----
            int nPeople = 0;
            foreach (var row in OuterPeople)
            {
                string who = (string)row[0];
                Vector3 a = (Vector3)row[1], b = (Vector3)row[2];
                var go = missions.Person(who, a);
                if (go == null) continue;
                go.name = "outer_" + who + "_" + nPeople;
                var n = go.GetComponent<Npc>();
                if (n == null) n = go.AddComponent<Npc>();
                n.root = this;
                n.player = player.transform;
                if (n.animator == null) n.animator = go.GetComponentInChildren<Animator>();
                if (n.animator != null) n.animator.cullingMode = AnimatorCullingMode.CullCompletely;
                n.roam = true;
                n.roamA = a; n.roamB = b;
                n.speed = 1.1f + (float)rnd.NextDouble() * 0.4f;
                if ((b - a).sqrMagnitude < 0.01f)
                {
                    n.st = "stand";
                    go.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                }
                else n.st = "walk";
                npcs.Add(n);
                nPeople++;
            }
            Debug.Log("OUTER cars=" + nCars + " people=" + nPeople);
            CitadelGate();
        }
    }
}
