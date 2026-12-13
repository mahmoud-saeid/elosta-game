using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // The roads a taxi can drive, as a small graph in Unity space (z = -Godot z), taken from the
    // road rectangles in CityMapData: the street down x 0, the cross road and the corniche along
    // z 84, the bridge to the island and its ring, the citadel approach, the desert road along
    // x -196 and the pyramids link along z 212. A route is the shortest way along it, drawn in
    // the right-hand lane, as the street traffic and the RoadFollower lanes drive.
    public static class TaxiNav
    {
        public static readonly Vector2[] N = {
            new Vector2(0f, -70f),    // 0 street, far end
            new Vector2(0f, -35f),    // 1
            new Vector2(0f, 0f),      // 2
            new Vector2(0f, 35f),     // 3
            new Vector2(0f, 70f),     // 4 street, near end
            new Vector2(0f, 84f),     // 5 the junction with the corniche
            new Vector2(-96f, 84f),   // 6 Bab Zuweila
            new Vector2(-196f, 84f),  // 7 corniche west end, desert road
            new Vector2(130f, 84f),   // 8 citadel turn
            new Vector2(196f, 84f),   // 9 corniche east end
            new Vector2(130f, 104f),  // 10 citadel approach end
            new Vector2(0f, 140f),    // 11 island, bridge end
            new Vector2(-46f, 140f),  // 12
            new Vector2(46f, 140f),   // 13
            new Vector2(-46f, 184f),  // 14
            new Vector2(46f, 184f),   // 15
            new Vector2(0f, 184f),    // 16
            new Vector2(-196f, 212f), // 17 desert road meets the pyramids link
            new Vector2(-196f, 248f), // 18 desert road end
            new Vector2(-150f, 212f), // 19 pyramids
            new Vector2(-104f, 212f), // 20 pyramids link east end
        };

        public static readonly int[,] E = {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 4 }, { 4, 5 },
            { 5, 6 }, { 6, 7 }, { 5, 8 }, { 8, 9 }, { 8, 10 },
            { 5, 11 }, { 11, 12 }, { 11, 13 }, { 12, 14 }, { 13, 15 }, { 14, 16 }, { 15, 16 },
            { 7, 17 }, { 17, 18 }, { 17, 19 }, { 19, 20 },
        };

        public const float Lane = 2.5f;

        static Vector2 Flat(Vector3 p) { return new Vector2(p.x, p.z); }

        // the nearest point on any road to p: which edge, how far along it, and the point
        public static void Project(Vector3 p, out int edge, out float t, out Vector2 at)
        {
            Vector2 q = Flat(p);
            float best = float.MaxValue;
            edge = 0; t = 0f; at = N[0];
            for (int e = 0; e < E.GetLength(0); e++)
            {
                Vector2 a = N[E[e, 0]], b = N[E[e, 1]];
                Vector2 ab = b - a;
                float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                Vector2 c = a + ab * tt;
                float d = (q - c).sqrMagnitude;
                if (d < best) { best = d; edge = e; t = tt; at = c; }
            }
        }

        public static float DistToRoad(Vector3 p)
        {
            int e; float t; Vector2 at;
            Project(p, out e, out t, out at);
            return (Flat(p) - at).magnitude;
        }

        // Dijkstra over the nodes plus two loose points: the start and the goal, each on its edge
        static List<Vector2> CentreRoute(Vector2 sA, int sE, Vector2 gA, int gE)
        {
            int n = N.Length;
            int S = n, G = n + 1;
            var pos = new Vector2[n + 2];
            for (int i = 0; i < n; i++) pos[i] = N[i];
            pos[S] = sA; pos[G] = gA;
            var adj = new List<int>[n + 2];
            for (int i = 0; i < n + 2; i++) adj[i] = new List<int>();
            for (int e = 0; e < E.GetLength(0); e++)
            {
                int a = E[e, 0], b = E[e, 1];
                bool split = e == sE || e == gE;
                if (!split) { adj[a].Add(b); adj[b].Add(a); continue; }
                // a loose point on this edge: link it to both ends instead of the edge itself
                var on = new List<int>();
                if (e == sE) on.Add(S);
                if (e == gE) on.Add(G);
                on.Sort((x, y) => (pos[x] - N[a]).sqrMagnitude.CompareTo((pos[y] - N[a]).sqrMagnitude));
                int prev = a;
                foreach (int k in on) { adj[prev].Add(k); adj[k].Add(prev); prev = k; }
                adj[prev].Add(b); adj[b].Add(prev);
            }
            var dist = new float[n + 2];
            var from = new int[n + 2];
            var done = new bool[n + 2];
            for (int i = 0; i < n + 2; i++) { dist[i] = float.MaxValue; from[i] = -1; }
            dist[S] = 0f;
            for (int it = 0; it < n + 2; it++)
            {
                int u = -1;
                for (int i = 0; i < n + 2; i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || dist[u] == float.MaxValue) break;
                done[u] = true;
                if (u == G) break;
                foreach (int v in adj[u])
                {
                    float nd = dist[u] + (pos[u] - pos[v]).magnitude;
                    if (nd < dist[v]) { dist[v] = nd; from[v] = u; }
                }
            }
            var path = new List<Vector2>();
            for (int k = G; k >= 0; k = from[k]) { path.Add(pos[k]); if (k == S) break; }
            path.Reverse();
            // drop doubles: a loose point that sits on a node
            for (int i = path.Count - 1; i > 0; i--) if ((path[i] - path[i - 1]).sqrMagnitude < 0.25f) path.RemoveAt(i);
            return path;
        }

        // the centre line moved into the right-hand lane: each point goes right of the way the
        // taxi is driving there, a corner by the mean of the two legs
        static List<Vector3> InLane(List<Vector2> c, float y)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < c.Count; i++)
            {
                Vector2 dIn = i > 0 ? (c[i] - c[i - 1]).normalized : Vector2.zero;
                Vector2 dOut = i < c.Count - 1 ? (c[i + 1] - c[i]).normalized : Vector2.zero;
                Vector2 rIn = new Vector2(dIn.y, -dIn.x);
                Vector2 rOut = new Vector2(dOut.y, -dOut.x);
                Vector2 r;
                if (i == 0) r = rOut;
                else if (i == c.Count - 1) r = rIn;
                else
                {
                    r = rIn + rOut;
                    float l = r.magnitude;
                    // a corner: the lane point sits where both offset lanes cross
                    r = l > 0.2f ? r / l / Mathf.Max(0.5f, Vector2.Dot(r / l, rIn)) : rIn;
                }
                Vector2 p = c[i] + r * Lane;
                o.Add(new Vector3(p.x, y, p.y));
            }
            return o;
        }

        public static List<Vector3> Route(Vector3 from, Vector3 to, float y)
        {
            int sE, gE; float sT, gT; Vector2 sA, gA;
            Project(from, out sE, out sT, out sA);
            Project(to, out gE, out gT, out gA);
            return InLane(CentreRoute(sA, sE, gA, gE), y);
        }

        public static float Length(List<Vector3> p)
        {
            float l = 0f;
            for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude;
            return l;
        }

        // where a called taxi starts: a road point about `want` metres of driving away from the
        // player, so it is seen coming down the road rather than appearing beside him
        public static Vector3 StartFor(Vector3 player, float want)
        {
            int pE; float pT; Vector2 pA;
            Project(player, out pE, out pT, out pA);
            Vector3 best = new Vector3(N[0].x, 0f, N[0].y);
            float bestErr = float.MaxValue;
            for (int i = 0; i < N.Length; i++)
            {
                var c = CentreRoute(N[i], EdgeOf(i), pA, pE);
                float l = 0f;
                for (int k = 1; k < c.Count; k++) l += (c[k] - c[k - 1]).magnitude;
                // a node right at the player is no good, one far past the wanted distance is slow
                float err = l < 25f ? 1000f + (25f - l) : Mathf.Abs(l - want);
                if (err < bestErr) { bestErr = err; best = new Vector3(N[i].x, 0f, N[i].y); }
            }
            return best;
        }

        static int EdgeOf(int node)
        {
            for (int e = 0; e < E.GetLength(0); e++) if (E[e, 0] == node || E[e, 1] == node) return e;
            return 0;
        }
    }
}
