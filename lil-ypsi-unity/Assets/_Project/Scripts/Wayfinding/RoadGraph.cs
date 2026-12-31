using System.Collections.Generic;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Wayfinding
{
    /// <summary>
    /// Finds the way along the city's real roads with A*. It works on road pieces with a direction, not on
    /// junctions, so it can count turns, respect one-way highways and avoid turning around. It knows nothing
    /// about the scene, so it can be tested alone and used by police or taxis later.
    /// </summary>
    public class RoadGraph
    {
        /// <summary>A spot on a road.</summary>
        public struct OnRoad
        {
            public int road;
            /// <summary>Metres from the road's first point.</summary>
            public float at;
            public Vector2 spot;
            public float away;
        }

        const float Cell = 120f, WrongWay = 15f, TurnCost = 20f, SharpCost = 60f, TurnAround = 150f, Quickest = 0.6f;
        const float WrongSide = 14f; // metres a road that points the other way seems further off

        readonly CityMap map;
        readonly List<int>[] at; // the roads at each junction
        readonly Dictionary<Vector2Int, List<(int road, int piece)>> grid = new();
        // Used again for every search. A stamp says whether a number is from this search.
        readonly float[] cost;
        readonly int[] before, stamp;
        readonly bool[] done;
        readonly List<(float guess, int state)> heap = new();
        int search;

        public CityMap Map => map;
        /// <summary>How many road pieces the last search looked at.</summary>
        public int Looked { get; private set; }

        public RoadGraph(CityMap map)
        {
            this.map = map;
            at = new List<int>[map.junctions.Length];
            for (int i = 0; i < at.Length; i++) at[i] = new List<int>(4);
            for (int r = 0; r < map.roads.Length; r++)
            {
                CityMap.Road road = map.roads[r];
                if (road.island) continue;
                at[road.from].Add(r);
                if (road.to != road.from) at[road.to].Add(r);
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector2Int low = CellOf(Vector2.Min(road.points[i - 1], road.points[i])), high = CellOf(Vector2.Max(road.points[i - 1], road.points[i]));
                    for (int y = low.y; y <= high.y; y++)
                        for (int x = low.x; x <= high.x; x++)
                        {
                            var c = new Vector2Int(x, y);
                            if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<(int, int)>();
                            list.Add((r, i));
                        }
                }
            }
            int states = map.roads.Length * 2;
            (cost, before, stamp, done) = (new float[states], new int[states], new int[states], new bool[states]);
        }

        static Vector2Int CellOf(Vector2 p) => new(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));

        /// <summary>Time matters more than metres: wide roads are quicker, lots and test tracks are a last choice.</summary>
        static float Slowness(CityMap.Kind kind) => kind switch
        {
            CityMap.Kind.Highway => Quickest, CityMap.Kind.Main => 0.82f, CityMap.Kind.Ramp => 0.8f, CityMap.Kind.Small => 1.25f, CityMap.Kind.Private => 3f, _ => 1f,
        };

        // ---- The closest road ----

        /// <summary>The road under or beside a spot. With a heading, a road that goes that way wins from one that does not.</summary>
        public OnRoad Snap(Vector2 p, Vector2 heading = default)
        {
            var best = new OnRoad { road = -1, away = float.MaxValue };
            float bestScore = float.MaxValue;
            Vector2Int middle = CellOf(p);
            for (int ring = 0; ring < 80; ring++)
            {
                // Everything in this ring is at least this far away.
                if (bestScore < (ring - 1) * Cell) break;
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x += Mathf.Abs(y) == ring ? 1 : Mathf.Max(ring * 2, 1))
                    {
                        if (!grid.TryGetValue(middle + new Vector2Int(x, y), out var list)) continue;
                        foreach ((int r, int i) in list)
                        {
                            CityMap.Road road = map.roads[r];
                            Vector2 a = road.points[i - 1], way = road.points[i] - a;
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, way) / Mathf.Max(way.sqrMagnitude, 1e-6f)), away = Vector2.Distance(a + way * t, p), score = away;
                            if (heading != default)
                            {
                                float same = Vector2.Dot(way.normalized, heading);
                                score += WrongSide * (road.oneWay ? (1f - same) / 2f : 1f - Mathf.Abs(same));
                            }
                            if (score >= bestScore) continue;
                            bestScore = score;
                            best = new OnRoad { road = r, spot = a + way * t, away = away, at = t * way.magnitude };
                            for (int k = 1; k < i; k++) best.at += Vector2.Distance(road.points[k - 1], road.points[k]);
                        }
                    }
            }
            return best;
        }

        // ---- The search ----

        // A state is a road and a direction. Its cost is what it takes to get to the far end.
        static int State(int road, bool forward) => road * 2 + (forward ? 0 : 1);
        int EndOf(int state) => (state & 1) == 0 ? map.roads[state >> 1].to : map.roads[state >> 1].from;

        float Travel(CityMap.Road road, float metres, bool forward) => metres * (road.oneWay && !forward ? WrongWay : Slowness(road.kind));

        /// <summary>The best way between two spots, or null when there is no road at all.</summary>
        /// <param name="heading">Which way the car is moving, so the GPS does not start with turning around. Zero when standing still.</param>
        public Route Find(Vector2 from, Vector2 to, Vector2 heading = default)
        {
            OnRoad start = Snap(from, heading), end = Snap(to);
            Looked = 0;
            if (start.road < 0 || end.road < 0) return null;
            search++;
            heap.Clear();
            CityMap.Road first = map.roads[start.road], last = map.roads[end.road];
            float best = float.MaxValue;
            int bestState = -1;
            bool bestForward = true, direct = false;

            foreach (bool forward in new[] { true, false })
            {
                float penalty = 0f;
                if (heading != default && Vector2.Dot(WayAt(first, start.at) * (forward ? 1f : -1f), heading) < -0.3f) penalty = TurnAround;
                if (start.road == end.road && (forward ? end.at >= start.at : end.at <= start.at))
                {
                    float whole = penalty + Travel(first, Mathf.Abs(end.at - start.at), forward);
                    if (whole < best) (best, bestState, bestForward, direct) = (whole, -1, forward, true);
                }
                int state = State(start.road, forward);
                Offer(state, penalty + Travel(first, forward ? first.length - start.at : start.at, forward), -1);
            }

            while (heap.Count > 0)
            {
                (float guess, int state) = Pop();
                if (guess >= best) break;
                if (done[state]) continue;
                done[state] = true;
                Looked++;
                int here = EndOf(state);
                Vector2 arriving = Leaving(state, true);
                if (state >> 1 != end.road || state >> 1 == start.road)
                {
                    if (here == last.from) Finish(true);
                    if (here == last.to) Finish(false);
                }
                bool onlyWayBack = at[here].Count == 1;
                foreach (int next in at[here])
                {
                    CityMap.Road road = map.roads[next];
                    for (int side = 0; side < 2; side++)
                    {
                        bool forward = side == 0;
                        if ((forward ? road.from : road.to) != here) continue;
                        if (next == state >> 1 && !onlyWayBack && road.from != road.to) continue;
                        int to2 = State(next, forward);
                        Offer(to2, cost[state] + (next == state >> 1 ? TurnAround : Turning(arriving, Leaving(to2, false))) + Travel(road, road.length, forward), state);
                    }
                }

                void Finish(bool forward)
                {
                    if (state >> 1 == end.road && last.from != last.to) return; // it just drove past the goal
                    float whole = cost[state] + Turning(arriving, Leaving(State(end.road, forward), false)) + Travel(last, forward ? end.at : last.length - end.at, forward);
                    if (whole < best) (best, bestState, bestForward, direct) = (whole, state, forward, false);
                }
            }
            if (best == float.MaxValue) return null;

            var chain = new List<int>();
            for (int s = bestState; s >= 0; s = before[s]) chain.Add(s);
            chain.Reverse();
            return Draw(chain, start, end, bestForward, direct, to);

            void Offer(int state, float total, int previous)
            {
                if (stamp[state] == search && (done[state] || cost[state] <= total)) return;
                if (stamp[state] != search) (stamp[state], done[state]) = (search, false);
                (cost[state], before[state]) = (total, previous);
                Push((total + Vector2.Distance(map.junctions[EndOf(state)], end.spot) * Quickest, state));
            }
        }

        /// <summary>Metres to drive between two spots.</summary>
        public float Distance(Vector2 from, Vector2 to) => Find(from, to)?.Length ?? Vector2.Distance(from, to);

        static float Turning(Vector2 a, Vector2 b)
        {
            float angle = Vector2.Angle(a, b);
            return angle > 120f ? SharpCost : angle > 45f ? TurnCost : 0f;
        }

        void Push((float, int) item)
        {
            heap.Add(item);
            int i = heap.Count - 1;
            while (i > 0 && heap[(i - 1) / 2].guess > heap[i].guess)
            {
                (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
                i = (i - 1) / 2;
            }
        }

        (float, int) Pop()
        {
            (float, int) top = heap[0];
            heap[0] = heap[^1];
            heap.RemoveAt(heap.Count - 1);
            for (int i = 0; ;)
            {
                int small = i * 2 + 1;
                if (small >= heap.Count) break;
                if (small + 1 < heap.Count && heap[small + 1].guess < heap[small].guess) small++;
                if (heap[i].guess <= heap[small].guess) break;
                (heap[i], heap[small]) = (heap[small], heap[i]);
                i = small;
            }
            return top;
        }

        // ---- From roads to a line with turns ----

        /// <summary>Which way the road goes at a spot. On a one-way road that is the way of the traffic.</summary>
        public Vector2 WayOf(OnRoad on) => WayAt(map.roads[on.road], on.at);

        // Which way a road goes this many metres from its first point.
        static Vector2 WayAt(CityMap.Road road, float metres)
        {
            for (int i = 1; i < road.points.Length; i++)
            {
                float step = Vector2.Distance(road.points[i - 1], road.points[i]);
                if (metres <= step || i == road.points.Length - 1) return (road.points[i] - road.points[i - 1]).normalized;
                metres -= step;
            }
            return Vector2.up;
        }

        // The direction at the start or the end of a drive over a road, looking a few metres in, so a tiny bend at the corner does not count.
        Vector2 Leaving(int state, bool atEnd)
        {
            const float look = 14f;
            Vector2[] p = map.roads[state >> 1].points;
            bool fromLast = (state & 1) == 1 != atEnd; // which end of the list the junction is at
            Vector2 corner = fromLast ? p[^1] : p[0], inside = corner;
            for (int i = 1; i < p.Length && (inside - corner).sqrMagnitude < look * look; i++) inside = fromLast ? p[^(i + 1)] : p[i];
            return (atEnd ? corner - inside : inside - corner).normalized;
        }

        Route Draw(List<int> chain, OnRoad start, OnRoad end, bool lastForward, bool direct, Vector2 goal)
        {
            var route = new Route { goal = goal };
            route.Add(start.spot);
            if (direct)
            {
                Walk(map.roads[start.road], start.at, end.at);
                route.roads.Add((start.road, lastForward));
            }
            else
            {
                for (int i = 0; i < chain.Count; i++)
                {
                    int state = chain[i];
                    CityMap.Road road = map.roads[state >> 1];
                    bool forward = (state & 1) == 0;
                    Walk(road, i == 0 ? start.at : forward ? 0f : road.length, forward ? road.length : 0f);
                    route.roads.Add((state >> 1, forward));
                    AddTurn(route, state, i + 1 < chain.Count ? chain[i + 1] : State(end.road, lastForward));
                }
                CityMap.Road last = map.roads[end.road];
                Walk(last, lastForward ? 0f : last.length, end.at);
                route.roads.Add((end.road, lastForward));
            }
            route.turns.Add(new Turn { at = route.Length, kind = TurnKind.Arrive, onto = map.streets[map.roads[end.road].street] });
            return route;

            void Walk(CityMap.Road road, float a, float b)
            {
                float metres = 0f;
                var between = new List<Vector2>();
                for (int i = 0; i < road.points.Length; i++)
                {
                    if (i > 0) metres += Vector2.Distance(road.points[i - 1], road.points[i]);
                    if (metres > Mathf.Min(a, b) && metres < Mathf.Max(a, b)) between.Add(road.points[i]);
                }
                if (b < a) between.Reverse();
                foreach (Vector2 p in between) route.Add(p);
                route.Add(Along(road, b));
            }
        }

        static Vector2 Along(CityMap.Road road, float metres)
        {
            for (int i = 1; i < road.points.Length; i++)
            {
                float step = Vector2.Distance(road.points[i - 1], road.points[i]);
                if (metres <= step) return Vector2.Lerp(road.points[i - 1], road.points[i], step > 0f ? metres / step : 0f);
                metres -= step;
            }
            return road.points[^1];
        }

        void AddTurn(Route route, int from, int to)
        {
            CityMap.Road a = map.roads[from >> 1], b = map.roads[to >> 1];
            string onto = map.streets[b.street];
            if (from >> 1 == to >> 1 && a.from != a.to) { Say(TurnKind.UTurn); return; }
            if (at[EndOf(from)].Count < 3) return; // only a bend, there is nothing to choose
            float angle = -Vector2.SignedAngle(Leaving(from, true), Leaving(to, false)); // right is positive
            float size = Mathf.Abs(angle);
            bool right = angle > 0f;
            if (size > 125f) Say(right ? TurnKind.SharpRight : TurnKind.SharpLeft);
            else if (size > 38f) Say(right ? TurnKind.Right : TurnKind.Left);
            else if (size > 9f && a.street != b.street && (a.kind is CityMap.Kind.Highway or CityMap.Kind.Ramp || b.kind is CityMap.Kind.Highway or CityMap.Kind.Ramp || size > 18f)) Say(right ? TurnKind.KeepRight : TurnKind.KeepLeft);

            void Say(TurnKind kind) => route.turns.Add(new Turn { at = route.Length, kind = kind, onto = onto });
        }
    }
}
