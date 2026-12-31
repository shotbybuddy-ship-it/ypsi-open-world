using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// The whole City of Ypsilanti and Ypsilanti Charter Township, worked out from the web game's map (the
    /// middle, kept as it is) and the downloaded map (everything around it). The importers share this.
    /// </summary>
    class BigMap
    {
        static BigMap loaded;

        /// <summary>Takes about 20 seconds the first time.</summary>
        public static BigMap Load() => loaded ??= new BigMap();
        public static void Forget() => loaded = null;

        // Same rules as tools/prep_map.py: what counts as part of the web game's map.
        static readonly Rect RoadsFrom = new(GroundHeights.OldMap.min - Vector2.one * 60f, GroundHeights.OldMap.size + Vector2.one * 120f);

        public readonly RawMap raw;
        public readonly GroundHeights ground;
        /// <summary>The web game's roads come first, in the same order as always.</summary>
        public readonly CityRoads.Road[] roads;
        public readonly int oldRoads;
        public readonly RoadFinder finder;
        public readonly List<Bridge> bridges = new();
        /// <summary>Roads cut where a bridge starts or ends.</summary>
        public readonly List<Part> parts = new();
        public readonly Airfield airfield;
        readonly HashSet<CityRoads.Road> ramps = new();

        public class Bridge : MapChunk.Bridge
        {
            public string name;
            public float roadWidth;
            /// <summary>From the web game's map.</summary>
            public bool old;
            public bool walks;
            public CityRoads.Road road;
        }

        public class Part
        {
            public CityRoads.Road road;
            public Vector2[] points;
            public Bridge bridge;
            public bool start, end;
        }

        BigMap()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            raw = new RawMap();
            Debug.Log($"[Slice] files read after {clock.Elapsed.TotalSeconds:F0} s");
            ground = new GroundHeights(raw);
            Debug.Log($"[Slice] ground after {clock.Elapsed.TotalSeconds:F0} s");
            List<CityRoads.Road> all = RoadImporter.ReadRoads().ToList();
            oldRoads = all.Count;
            var sidewalks = new RoadFinder(raw.walks.Where(w => w.kind == "sidewalk").Select(w => new CityRoads.Road { points = w.points.ToArray() }));
            foreach (RawMap.Road r in raw.roads)
            {
                if (r.road.points.Length < 2 || r.road.points.Any(RoadsFrom.Contains)) continue;
                r.road.width = Width(r, sidewalks);
                if (r.ramp) ramps.Add(r.road);
                all.Add(r.road);
            }
            JoinOnBridges(all);
            roads = all.ToArray();
            finder = new RoadFinder(roads);
            Debug.Log($"[Slice] roads after {clock.Elapsed.TotalSeconds:F0} s");
            ReadOldBridges();
            // Roads that start or end on another bridge go last, so they can take its height.
            foreach (CityRoads.Road road in roads.Where(r => !StartsOnBridge(r))) FindBridges(road);
            List<CityRoads.Road> later = roads.Where(StartsOnBridge).ToList();
            while (later.Count > 0)
            {
                // First any road whose neighbour is known by now, otherwise the longest.
                CityRoads.Road next = later.FirstOrDefault(r => bridges.Any(b => b.IsNear(r.points[0], 1f) || b.IsNear(r.points[^1], 1f))) ?? later.OrderByDescending(r => RawMap.Around(r.points).size.magnitude).First();
                later.Remove(next);
                FindBridges(next);
            }
            Debug.Log($"[Slice] bridges after {clock.Elapsed.TotalSeconds:F0} s");
            JoinDecks();
            MeetAtTheSameHeight();
            foreach (Bridge b in bridges)
            {
                AddPiers(b);
                if (b.old) continue;
                b.nothingBelow = !SomethingBelow(b);
                AddWalls(b);
                KeepGroundBelow(b);
            }
            RoomUnderBridges();
            foreach (Bridge b in bridges) if (!b.old) LevelTheEnds(b);
            foreach (Part part in parts.Where(p => p.bridge == null)) KeepDry(part.points, part.road.width / 2f);
            airfield = new Airfield(this);
        }

        /// <summary>Lifts a road or sidewalk on the ground a little where it would touch the water beside it. Decks are left alone.</summary>
        public void KeepDry(Vector2[] line, float half) => ground.KeepDry(line, half + MapChunk.Spacing, 0.25f, p => bridges.Any(b => b.IsNear(p, 1f)));

        public bool IsOld(RawMap.Building b) => b.outline.Any(p => GroundHeights.OldMap.Contains(p));
        public bool IsOld(RawMap.Walk w) => GroundHeights.OldMap.Contains(w.points[0]);

        /// <summary>Interstates and other roads with one direction on each side, and their ramps.</summary>
        public bool IsFreeway(CityRoads.Road road) => road.roadClass is 1 or 2 || ramps.Contains(road);
        public bool IsRamp(CityRoads.Road road) => ramps.Contains(road);

        /// <summary>The ground, or the deck of a bridge from the web game's map.</summary>
        public float Surface(Vector2 p)
        {
            foreach (Bridge b in bridges)
                if (b.IsNear(p, 0f) && (b.nothingBelow || Mathf.Abs(b.HeightAt(p) - ground.Ground(p)) < MapChunk.SameLevel)) return b.HeightAt(p);
            return ground.Ground(p);
        }

        // Same rule as tools/prep_map.py: by lanes, but no wider than the sidewalks leave room for.
        static float Width(RawMap.Road r, RoadFinder sidewalks)
        {
            float width = r.road.lanes switch { 1 => 5f, 2 => 8.6f, 3 => 12.2f, 4 => 15.6f, 5 => 18.5f, _ => r.road.lanes > 5 ? 18.5f : 8.6f };
            if (r.road.roadClass == 0) width = 6f;
            float[] away = Along(r.road.points, 6f).Select(s => sidewalks.EdgeDistance(s.at)).OrderBy(d => d).ToArray();
            float middle = away[away.Length / 2];
            if (middle < 16f) width = Mathf.Min(width, Mathf.Max(5f, 2f * (middle - 1.15f)));
            return Mathf.Round(width * 10f) / 10f;
        }

        /// <summary>Evenly spaced spots on a line, with the direction there and how far along it is.</summary>
        public static List<(Vector2 at, Vector2 direction, float distance)> Along(IReadOnlyList<Vector2> points, float gap)
        {
            var spots = new List<(Vector2, Vector2, float)>();
            float before = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float length = Vector2.Distance(a, b);
                int pieces = Mathf.Max(1, Mathf.CeilToInt(length / gap));
                for (int k = i == 1 ? 0 : 1; k <= pieces; k++) spots.Add((Vector2.Lerp(a, b, (float)k / pieces), (b - a).normalized, before + length * k / pieces));
                before += length;
            }
            return spots;
        }

        // ---- Bridges ----

        // ground.json holds the web game's corrected bridge ends. Some bridges have a flat part, then a slope.
        void ReadOldBridges()
        {
            JObject world = MapFiles.ReadWorld(), file = JObject.Parse(System.IO.File.ReadAllText(MapFiles.WebPath("data/ground.json")));
            foreach (JToken entry in file["fix"]["bridges"])
            {
                JToken original = world["bridges"][(int)entry[0]], fix = entry[1];
                if ((string)original["k"] != "road") continue; // the railroad is not in the game yet
                var bridge = new Bridge
                {
                    name = (string)original["n"], old = true, nothingBelow = true, walks = true, leftWall = true, rightWall = true, openFrom = true, openTo = true,
                    from = Point(fix["a"]), to = Point(fix["b"]), width = (float)fix["w"], roadWidth = (float)fix["road"], fromHeight = (float)fix["ya"], toHeight = (float)fix["yb"],
                };
                if (fix["mid"] is JArray mid)
                {
                    Bridge first = Copy(bridge);
                    first.to = bridge.from = Point(mid);
                    first.toHeight = bridge.fromHeight = (float)mid[2];
                    bridges.Add(first);
                }
                bridges.Add(bridge);
            }

            static Vector2 Point(JToken p) => new((float)p[0], -(float)p[1]);
        }

        static Bridge Copy(Bridge b) => new()
        {
            name = b.name, old = b.old, nothingBelow = b.nothingBelow, walks = b.walks, leftWall = b.leftWall, rightWall = b.rightWall, openFrom = b.openFrom, openTo = b.openTo,
            from = b.from, to = b.to, width = b.width, roadWidth = b.roadWidth, fromHeight = b.fromHeight, toHeight = b.toHeight, road = b.road,
        };

        // Follows a road and finds where it is on a bridge or crosses water. Cuts the road there.
        void FindBridges(CityRoads.Road road, float deckAtStart = 0f, float deckAtEnd = 0f)
        {
            const float gap = 2f;
            List<(Vector2 at, Vector2 direction, float distance)> spots = Along(road.points, gap);
            var on = spots.Select(s => GroundHeights.Away(s.at) > 0f && !bridges.Any(b => b.old && b.IsNear(s.at, 2f)) && (OnRealBridge(s.at, s.direction, road.width) || ground.InWater(s.at))).ToArray();
            for (int i = 0; i < on.Length; i++)
                if (spots[i].distance < deckAtStart || spots[^1].distance - spots[i].distance < deckAtEnd) on[i] = true;
            var runs = new List<(int from, int to)>();
            for (int i = 0; i < on.Length; i++)
            {
                if (!on[i]) continue;
                int end = i;
                while (end + 1 < on.Length && (on[end + 1] || spots.Skip(end + 1).TakeWhile(s => s.distance < spots[end].distance + 14f).Where((_, n) => on[end + 1 + n]).Any())) end++;
                while (!on[end]) end--;
                if (spots[end].distance - spots[i].distance >= 5f) runs.Add(Reach(road, spots, i, end));
                i = end + 1;
            }
            // Two that now touch become one.
            for (int i = runs.Count - 1; i > 0; i--)
                if (spots[runs[i].from].distance - spots[runs[i - 1].to].distance < 10f) { runs[i - 1] = (runs[i - 1].from, runs[i].to); runs.RemoveAt(i); }

            int last = 0;
            foreach ((int from, int to) in runs)
            {
                if (from > last) AddPart(road, spots, last, from, null);
                AddBridge(road, spots, from, to);
                last = to;
            }
            if (last < spots.Count - 1) AddPart(road, spots, last, spots.Count - 1, null);
        }

        bool Junction(Vector2 p, CityRoads.Road road) => finder.Near(p).Any(piece => piece.road != road && Vector2.Distance(piece.Nearest(p), p) < piece.halfWidth);

        // Some roads are cut in two in the middle of a bridge. Joins those, so the bridge is one piece.
        // Also just before a bridge, because its ends reach out to the high ground there.
        void JoinOnBridges(List<CityRoads.Road> all)
        {
            var ends = new Dictionary<Vector2Int, List<CityRoads.Road>>();
            Vector2Int Key(Vector2 p) => Vector2Int.RoundToInt(p * 5f);
            foreach (CityRoads.Road r in all.Skip(oldRoads))
                foreach (Vector2 p in new[] { r.points[0], r.points[^1] })
                {
                    if (!ends.TryGetValue(Key(p), out List<CityRoads.Road> list)) ends[Key(p)] = list = new List<CityRoads.Road>();
                    list.Add(r);
                }
            foreach (Vector2Int key in ends.Keys.ToArray())
            {
                Vector2 Away(CityRoads.Road r) => Key(r.points[0]) == key ? (r.points[1] - r.points[0]).normalized : (r.points[^2] - r.points[^1]).normalized;
                foreach (CityRoads.Road a in ends[key].ToArray())
                {
                    // Where more than two meet, such as at a crossing, take the one that goes straight on.
                    CityRoads.Road b = ends[key].Where(r => r != a && r.name == a.name && ramps.Contains(r) == ramps.Contains(a)).OrderBy(r => Vector2.Dot(Away(a), Away(r))).FirstOrDefault();
                    if (b == null || !ends[key].Contains(a)) continue;
                    Vector2[] first = Key(a.points[^1]) == key ? a.points : a.points.Reverse().ToArray(), second = Key(b.points[0]) == key ? b.points : b.points.Reverse().ToArray();
                    Vector2 along = (first[^1] - first[^2]).normalized;
                    if (Vector2.Dot(along, (second[1] - second[0]).normalized) < 0.8f) continue;
                    if (!BridgeWithin(first.Reverse().ToArray(), a.width) && !BridgeWithin(second, a.width)) continue;
                    // b becomes part of a. Freeway lines must keep their direction.
                    bool turn = first != a.points;
                    Vector2[] joined = first.Concat(second.Skip(1)).ToArray();
                    a.points = turn ? joined.Reverse().ToArray() : joined;
                    if (b.points.Length > 0) a.width = Mathf.Min(a.width, b.width);
                    all.Remove(b);
                    ends[key].Remove(a);
                    ends[key].Remove(b);
                    Vector2Int other = Key(second[^1]);
                    if (ends.TryGetValue(other, out List<CityRoads.Road> there) && there.Remove(b)) there.Add(a);
                }
            }
        }

        bool BridgeWithin(Vector2[] line, float width)
        {
            const float reach = 28f;
            return Along(line, 4f).TakeWhile(s => s.distance < reach).Any(s => GroundHeights.Away(s.at) > 0f && (OnRealBridge(s.at, s.direction, width) || ground.InWater(s.at)));
        }

        // Does another road go under this bridge? The railroad is not in the game yet, so it does not count.
        bool SomethingBelow(Bridge b)
        {
            Vector2 along = (b.to - b.from).normalized, right = new(along.y, -along.x);
            foreach (var s in Along(new[] { b.from, b.to }, 2f))
                foreach (float side in new[] { -0.45f, 0f, 0.45f })
                {
                    Vector2 p = s.at + right * (side * b.width);
                    if (b.HeightAt(p) - ground.Ground(p) > 3f && finder.Near(p).Any(piece => piece.road != b.road && Vector2.Distance(piece.Nearest(p), p) < piece.halfWidth && !OnABridge(p, piece.road))) return true;
                }
            return false;
        }

        bool OnABridge(Vector2 p, CityRoads.Road road) => bridges.Any(b => b.road == road && b.IsNear(p, 0f));

        /// <summary>Looks along every road for grass on it, a bridge in its way, or a step where two pieces meet.</summary>
        public List<string> Problems(Func<Vector2, bool> onTheMap)
        {
            var found = new List<string>();
            var ends = new Dictionary<Vector2Int, List<(float height, string name)>>();
            foreach (Part part in parts)
            {
                if (part.road.points.All(GroundHeights.OldMap.Contains) || !part.points.Any(onTheMap)) continue;
                float HeightAt(Vector2 p) => part.bridge?.HeightAt(p) ?? Surface(p);
                foreach (Vector2 p in new[] { part.points[0], part.points[^1] })
                {
                    Vector2Int key = Vector2Int.RoundToInt(p * 5f);
                    if (!ends.TryGetValue(key, out var list)) ends[key] = list = new();
                    list.Add((HeightAt(p), part.road.name));
                }
                Bridge[] close = bridges.Where(b => b != part.bridge && RawMap.Around(part.points).Overlaps(Rect.MinMaxRect(Mathf.Min(b.from.x, b.to.x) - 12f, Mathf.Min(b.from.y, b.to.y) - 12f, Mathf.Max(b.from.x, b.to.x) + 12f, Mathf.Max(b.from.y, b.to.y) + 12f))).ToArray();
                if (part.bridge == null && close.Length == 0) continue;
                string worst = null;
                int count = 0;
                foreach (var s in Along(part.points, 3f))
                    foreach (float across in new[] { -0.42f, 0f, 0.42f })
                    {
                        Vector2 p = s.at + new Vector2(s.direction.y, -s.direction.x) * (part.road.width * across);
                        float h = HeightAt(p);
                        string bad = part.bridge != null && ground.Ground(p) > h + 0.12f ? $"grass {ground.Ground(p) - h:F2} m over the deck" : null;
                        foreach (Bridge b in close)
                            if (b.IsNear(p, 0f) && b.HeightAt(p) - h is > 0.06f and < 3.9f) bad = $"{b.name} deck {b.HeightAt(p) - h:F1} m above";
                        if (bad == null) continue;
                        count++;
                        worst ??= $"{bad} at {p}";
                    }
                if (count > 0) found.Add($"{part.road.name}{(part.bridge != null ? " bridge" : "")}: {worst} ({count} spots)");
            }
            foreach (var end in ends)
            {
                // Roads that cross over each other can share a corner on the map. Then each level has a way in and a way out.
                float low = end.Value.Min(e => e.height), high = end.Value.Max(e => e.height);
                if (high - low < 0.12f || high - low > 4f && end.Value.All(e => end.Value.Count(o => Mathf.Abs(o.height - e.height) < 0.12f) > 1)) continue;
                found.Add($"step {high - low:F2} m at {(Vector2)end.Key / 5f}: {string.Join(", ", end.Value.Select(e => $"{e.name} {e.height:F1}"))}");
            }
            return found;
        }

        // The ends of a bridge must stand on the high ground, not halfway down the slope.
        (int, int) Reach(CityRoads.Road road, List<(Vector2 at, Vector2 direction, float distance)> spots, int from, int to)
        {
            return (End(from, -1), End(to, 1));

            int End(int start, int step)
            {
                const float farthest = 26f, close = 0.2f;
                float top = float.MinValue;
                int i = start;
                for (; i >= 0 && i < spots.Count && Mathf.Abs(spots[i].distance - spots[start].distance) <= farthest; i += step) top = Mathf.Max(top, ground.Ground(spots[i].at));
                for (i = start; i > 0 && i < spots.Count - 1 && ground.Ground(spots[i].at) < top - close && !Junction(spots[i + step].at, road); i += step) { }
                return i;
            }
        }

        bool OnRealBridge(Vector2 p, Vector2 direction, float width)
        {
            foreach ((List<Vector2> line, _) in raw.bridges)
            {
                if (Vector2.Distance(line[0], p) > 700f) continue;
                for (int i = 1; i < line.Count; i++)
                {
                    Vector2 a = line[i - 1], along = line[i] - a;
                    float length = along.magnitude, t = Vector2.Dot(p - a, along) / (length * length);
                    if (t * length < -0.5f || t * length > length + 0.5f || Mathf.Abs(Vector2.Dot(along / length, direction)) < 0.9f) continue;
                    if (Vector2.Distance(a + along * t, p) < width / 2f + 3f) return true;
                }
            }
            return false;
        }

        void AddPart(CityRoads.Road road, List<(Vector2 at, Vector2 direction, float distance)> spots, int from, int to, Bridge bridge)
        {
            // Keeps the road's own corners, plus the two cuts.
            var points = new List<Vector2> { spots[from].at };
            float travelled = 0f;
            for (int i = 1; i < road.points.Length; i++)
            {
                travelled += Vector2.Distance(road.points[i - 1], road.points[i]);
                if (travelled > spots[from].distance && travelled < spots[to].distance) points.Add(road.points[i]);
            }
            points.Add(spots[to].at);
            points = points.Where((p, i) => i == 0 || Vector2.Distance(points[i - 1], p) > 0.05f).ToList();
            if (points.Count < 2) return;
            parts.Add(new Part { road = road, points = points.ToArray(), bridge = bridge, start = from == 0, end = to == spots.Count - 1 });
        }

        // A bent bridge becomes a few straight ones.
        void AddBridge(CityRoads.Road road, List<(Vector2 at, Vector2 direction, float distance)> spots, int from, int to)
        {
            float start = EndHeight(from), end = EndHeight(to), length = spots[to].distance - spots[from].distance;
            bool walks = !IsFreeway(road) && spots.GetRange(from, to - from + 1).Count(s => raw.walks.Any(w => w.kind == "sidewalk" && w.points.Any(q => Vector2.Distance(q, s.at) < road.width / 2f + 7f))) * 3 > to - from;
            List<Vector2> corners = RawMap.Tidy(spots.GetRange(from, to - from + 1).Select(s => s.at).ToList(), 0.5f);
            int last = from;
            for (int c = 1; c < corners.Count; c++)
            {
                int next = spots.FindIndex(last + 1, s => s.at == corners[c]);
                var bridge = new Bridge
                {
                    name = road.name, road = road, roadWidth = road.width, width = road.width + (walks ? 5.4f : 2.4f), walks = walks, leftWall = true, rightWall = true,
                    from = corners[c - 1], to = corners[c], fromHeight = Height(last), toHeight = Height(next), openFrom = c == 1, openTo = c == corners.Count - 1,
                };
                bridges.Add(bridge);
                parts.Add(new Part { road = road, points = new[] { corners[c - 1], corners[c] }, bridge = bridge, start = last == 0, end = next == spots.Count - 1 });
                last = next;
            }

            // An end in the middle of another bridge joins its deck. Any other end stands on the ground.
            float EndHeight(int i, bool ask = true)
            {
                if (i != 0 && i != spots.Count - 1) return ground.Ground(spots[i].at);
                if (bridges.FirstOrDefault(b => b.road != road && b.IsNear(spots[i].at, 1f)) is Bridge other) return other.HeightAt(spots[i].at);
                // The road is cut in two up here. The rest of it comes later, so stay level for now.
                if (ask && OnRealBridge(spots[i].at, spots[i].direction, road.width)) return EndHeight(i == from ? to : from, false);
                return ground.Ground(spots[i].at);
            }

            float Height(int i) => Mathf.Lerp(start, end, (spots[i].distance - spots[from].distance) / length);
        }

        // No wall where another road joins or runs right beside this one at the same height.
        void AddWalls(Bridge b)
        {
            Vector2 along = (b.to - b.from).normalized, right = new(along.y, -along.x);
            b.leftWall = Free(-1);
            b.rightWall = Free(1);

            bool Free(int side) => !Along(new[] { b.from, b.to }, 3f).Any(s =>
            {
                Vector2 p = s.at + right * (side * (b.width / 2f - 0.2f));
                return finder.Near(p).Any(piece => piece.road != b.road && Vector2.Distance(piece.Nearest(p), p) < piece.halfWidth + 0.4f
                                                   && Mathf.Abs(Vector2.Dot((piece.to - piece.from).normalized, along)) > 0.75f && Mathf.Abs(ground.Ground(p) - b.HeightAt(p)) < 3f
                                                   || piece.road != b.road && Vector2.Distance(piece.Nearest(p), p) < piece.halfWidth && Mathf.Abs(ground.Ground(p) - b.HeightAt(p)) < 1.5f);
            });
        }

        // A support every 16 m, but never in the middle of a road that passes underneath.
        void AddPiers(Bridge b)
        {
            const float gap = 16f, thick = 1.4f;
            float length = Vector2.Distance(b.from, b.to);
            Vector2 along = (b.to - b.from) / length, right = new(along.y, -along.x);
            var piers = new List<float>();
            for (float at = gap; at < length - gap / 2f; at += gap)
                foreach (float shift in new[] { 0f, 3f, -3f, 6f, -6f })
                {
                    Vector2 middle = b.from + along * (at + shift);
                    if (!b.old && Along(new[] { middle - right * (b.width / 2f), middle + right * (b.width / 2f) }, 1f).Any(s => finder.Near(s.at).Any(p => p.road != b.road && Vector2.Distance(p.Nearest(s.at), s.at) < p.halfWidth + thick))) continue;
                    piers.Add(at + shift);
                    break;
                }
            b.piers = piers.ToArray();
        }

        // Where a bridge ends at the side of another one, a small difference would be a step.
        void MeetAtTheSameHeight()
        {
            foreach (Bridge b in bridges)
                foreach (bool first in new[] { true, false })
                {
                    if (b.old || !(first ? b.openFrom : b.openTo)) continue;
                    Vector2 end = first ? b.from : b.to;
                    float height = first ? b.fromHeight : b.toHeight;
                    Bridge other = bridges.FirstOrDefault(o => o.road != b.road && !o.old && o.IsNear(end, 3f) && Mathf.Abs(o.HeightAt(end) - height) < 0.6f && Vector2.Distance(o.from, o.to) > Vector2.Distance(b.from, b.to));
                    if (other == null) continue;
                    if (first) b.fromHeight = other.HeightAt(end);
                    else b.toHeight = other.HeightAt(end);
                }

            // Two decks that start side by side at a corner. The lower one comes up to the other.
            foreach (Bridge b in bridges.Where(b => !b.old))
                foreach (bool first in new[] { true, false })
                {
                    if (!(first ? b.openFrom : b.openTo)) continue;
                    Vector2 end = first ? b.from : b.to, inward = ((first ? b.to : b.from) - end).normalized, right = new(inward.y, -inward.x);
                    float lip = 0f;
                    foreach (int along in Enumerable.Range(0, 13))
                        foreach (float side in new[] { -0.42f, 0f, 0.42f })
                        {
                            Vector2 p = end + inward * along + right * (side * b.roadWidth);
                            foreach (Bridge o in bridges) if (o.road != b.road && !o.old && o.IsNear(p, 0f) && o.HeightAt(p) - b.HeightAt(p) is > 0.05f and < 0.4f) lip = Mathf.Max(lip, o.HeightAt(p) - b.HeightAt(p));
                        }
                    if (first) b.fromHeight += lip * 0.8f;
                    else b.toHeight += lip * 0.8f;
                }
        }

        // A road that ends on the deck of another one, but was not on a bridge itself, came in too low.
        // It gets a short deck of its own. A road that only passes underneath goes on at the other side.
        void JoinDecks()
        {
            foreach (CityRoads.Road road in roads.Skip(oldRoads).ToArray())
            {
                bool start = Joins(road.points[0], road.points[1]), end = Joins(road.points[^1], road.points[^2]);
                if (!start && !end) continue;
                Debug.Log($"[Slice] {road.name} joins a deck near {(start ? road.points[0] : road.points[^1])}");
                parts.RemoveAll(p => p.road == road);
                bridges.RemoveAll(b => b.road == road);
                FindBridges(road, start ? Reaches(road.points) : 0f, end ? Reaches(road.points.Reverse().ToArray()) : 0f);

                // How far back until the ground is as high as the deck.
                float Reaches(Vector2[] line)
                {
                    float height = bridges.Where(b => b.IsNear(line[0], 0f)).Max(b => b.HeightAt(line[0]));
                    return Along(line, 2f).TakeWhile(s => s.distance < 40f && height - ground.Ground(s.at) > 0.35f).Last().distance + 1f;
                }

                bool Joins(Vector2 p, Vector2 next)
                {
                    if (GroundHeights.Away(p) <= 0f || parts.Any(x => x.road == road && x.bridge != null && x.bridge.IsNear(p, 0.5f))) return false;
                    if (!bridges.Any(b => b.road != road && !b.old && b.IsNear(p, 0f) && b.HeightAt(p) - ground.Ground(p) is > 0.3f and < 4f)) return false;
                    return !roads.Any(r => r != road && !bridges.Any(b => b.road == r && b.IsNear(p, 0.5f)) &&
                                           (Vector2.Distance(r.points[0], p) < 0.5f && Vector2.Dot((r.points[1] - r.points[0]).normalized, (next - p).normalized) < -0.5f ||
                                            Vector2.Distance(r.points[^1], p) < 0.5f && Vector2.Dot((r.points[^2] - r.points[^1]).normalized, (next - p).normalized) < -0.5f));
                }
            }
        }

        // The measured ground has a hump under some bridges. Digs it away where a road passes through.
        void RoomUnderBridges()
        {
            const float room = 4.6f, slope = 0.15f, bank = 0.7f, reach = 20f;
            foreach (Part part in parts.Where(p => p.bridge == null).ToArray())
            {
                Rect box = RawMap.Around(part.points);
                Bridge[] over = bridges.Where(b => !b.old && b.name != part.road.name && box.Overlaps(new Rect(Vector2.Min(b.from, b.to) - Vector2.one * b.width, new Vector2(Mathf.Abs(b.to.x - b.from.x), Mathf.Abs(b.to.y - b.from.y)) + Vector2.one * (b.width * 2f)))).ToArray();
                if (over.Length == 0) continue;
                foreach (var s in Along(part.points, 2f))
                    foreach (Bridge b in over)
                    {
                        if (!b.IsNear(s.at, 1f) || b.HeightAt(s.at) - ground.Ground(s.at) is < 2.5f or > room) continue;
                        float most = b.HeightAt(s.at) - room, flat = part.road.width / 2f + 2f;
                        ground.KeepBelow(new Rect(s.at - Vector2.one * reach, Vector2.one * (reach * 2f)), p =>
                        {
                            Vector2 off = p - s.at;
                            float along = Mathf.Abs(Vector2.Dot(off, s.direction)), across = Mathf.Abs(off.x * s.direction.y - off.y * s.direction.x);
                            return most + along * slope + Mathf.Max(0f, across - flat) * bank;
                        });
                    }
            }
        }

        bool StartsOnBridge(CityRoads.Road road) =>
            GroundHeights.Away(road.points[0]) > 0f && OnRealBridge(road.points[0], (road.points[1] - road.points[0]).normalized, road.width) ||
            GroundHeights.Away(road.points[^1]) > 0f && OnRealBridge(road.points[^1], (road.points[^1] - road.points[^2]).normalized, road.width);

        // The ground meets the deck at the same height across the whole road, then eases back to normal.
        void LevelTheEnds(Bridge b)
        {
            const float ease = 18f, inside = 4f, edge = 1.5f, side = 4f, most = 2.5f;
            foreach (bool first in new[] { true, false })
            {
                if (!(first ? b.openFrom : b.openTo)) continue;
                Vector2 end = first ? b.from : b.to, outward = (first ? b.from - b.to : b.to - b.from).normalized;
                float reach = b.width / 2f + ease + side, height = first ? b.fromHeight : b.toHeight;
                if (bridges.Any(o => o != b && o.road != b.road && !o.nothingBelow && o.IsNear(end, 0f) && Mathf.Abs(o.HeightAt(end) - height) < 1f)) continue;
                ground.Shape(new Rect(end - Vector2.one * reach, Vector2.one * (reach * 2f)), (p, natural) =>
                {
                    float along = Vector2.Dot(p - end, outward), across = Mathf.Abs((p.x - end.x) * outward.y - (p.y - end.y) * outward.x) - b.width / 2f - edge;
                    if (along < -inside || along > ease || across > side) return natural;
                    float target = along < 0f ? b.HeightAt(p) - 0.04f : height;
                    if (Mathf.Abs(target - natural) > most) return natural;
                    // Two metres fully level, because the ground grid is that coarse.
                    float share = (1f - Mathf.SmoothStep(0f, 1f, (along - 2.4f) / (ease - 2.4f))) * (1f - Mathf.SmoothStep(0f, 1f, across / side));
                    return Mathf.Lerp(natural, target, share);
                });
            }
        }

        void KeepGroundBelow(Bridge b)
        {
            Vector2 along = b.to - b.from;
            float length = along.magnitude;
            Vector2 low = Vector2.Min(b.from, b.to) - Vector2.one * b.width, high = Vector2.Max(b.from, b.to) + Vector2.one * b.width;
            ground.KeepBelow(Rect.MinMaxRect(low.x, low.y, high.x, high.y), p =>
            {
                if (!b.IsNear(p, 1f)) return float.MaxValue;
                float at = Vector2.Dot(p - b.from, along) / length;
                float inside = Mathf.Min(b.openFrom ? at : float.MaxValue, b.openTo ? length - at : float.MaxValue);
                if (inside < 0f) return float.MaxValue;
                return b.HeightAt(p) - Mathf.Clamp((inside - 4f) * 0.15f + 0.05f, 0f, 0.5f);
            });
        }
    }
}
