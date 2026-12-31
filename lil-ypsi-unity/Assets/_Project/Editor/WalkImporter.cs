using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Reads the real sidewalks and painted crosswalks. Road widths are estimates, so a sidewalk that would
    /// touch the road is moved out to its edge, and pieces that cross a road are left out.
    /// </summary>
    class WalkImporter
    {
        const float Piece = 2f, Narrowest = 1.2f, UnknownWidth = 3f;
        const float RoadGap = 0.05f, BesideBridge = 4f, HeadRoom = 3f;

        public class Walk
        {
            public CityWalks.Walk walk;
            public BigMap.Bridge bridge;
            /// <summary>From the web game's map.</summary>
            public bool old;
        }

        readonly BigMap map;
        public readonly List<Walk> sidewalks = new(), crosswalks = new();

        public WalkImporter(BigMap map)
        {
            this.map = map;
            // The web game's sidewalks come first, in the same order as always.
            foreach (Newtonsoft.Json.Linq.JToken json in MapFiles.ReadWorld()["walks"]) Add(MapFiles.Points(json["p"]), (string)json["t"], (float)json["w"], true);
            foreach (RawMap.Walk walk in map.raw.walks)
                if (!map.IsOld(walk)) Add(walk.points, walk.kind, walk.width, false);
            foreach (BigMap.Bridge b in map.bridges)
                if (b.walks) sidewalks.AddRange(OnBridge(b));
        }

        void Add(List<Vector2> points, string kind, float realWidth, bool old)
        {
            if (points.Count < 2) return;
            float width = Mathf.Max(realWidth, Narrowest);
            if (kind == "sidewalk") sidewalks.AddRange(ClearOfRoads(Shorten(points), width).Select(w => new Walk { walk = w, old = old }));
            if (kind == "crosswalk_painted") crosswalks.AddRange(OnRoad(Shorten(points, 0.5f), realWidth < Narrowest ? UnknownWidth : width).Select(w => new Walk { walk = w, old = old, bridge = Under(w) }));
        }

        BigMap.Bridge Under(CityWalks.Walk walk) => map.bridges.FirstOrDefault(b => !b.nothingBelow && b.IsNear(walk.points[0], 0f) && b.IsNear(walk.points[^1], 0f) && b.HeightAt(walk.points[0]) - map.ground.Ground(walk.points[0]) < HeadRoom);

        bool BridgeInTheWay(Vector2 p) => map.bridges.Any(b => b.IsNear(p, BesideBridge) && (b.nothingBelow || b.HeightAt(p) - map.ground.Ground(p) < HeadRoom));

        // Splits one sidewalk into the runs that are off the road, each moved clear of it.
        IEnumerable<CityWalks.Walk> ClearOfRoads(List<Vector2> points, float width)
        {
            var run = new List<Vector2>();
            foreach (Vector2 p in points)
            {
                bool usable = map.finder.MoveClear(p, width / 2f + RoadGap, out Vector2 clear) && !map.ground.InWater(clear) && !BridgeInTheWay(clear)
                              && (GroundHeights.Away(clear) > 0f || map.Surface(clear) > GroundHeights.WaterLevel + 0.5f) && (GroundHeights.OldMap.Contains(p) || !DinerMaker.NeedsRoom(clear));
                // A big sideways jump means it was moved around a corner. Start a new run there.
                bool joins = usable && (run.Count == 0 || Vector2.Distance(run[^1], clear) < Piece * 1.8f);
                if (!joins)
                {
                    if (run.Count > 1) yield return new CityWalks.Walk { width = width, points = Simplify(run, width) };
                    run.Clear();
                }
                if (usable && (run.Count == 0 || Vector2.Distance(run[^1], clear) > 0.1f)) run.Add(clear);
            }
            if (run.Count > 1) yield return new CityWalks.Walk { width = width, points = Simplify(run, width) };
        }

        // Bridges get their own sidewalks along the railings. A bridge can sit at a slight angle to its
        // road, so this picks the widest walk that stays off the road for most of the way.
        IEnumerable<Walk> OnBridge(BigMap.Bridge b)
        {
            const float railing = 0.35f, gap = 0.1f, narrowest = 0.8f, mostOfTheWay = 0.8f;
            Vector2 along = (b.to - b.from).normalized, right = new(along.y, -along.x);
            float length = Vector2.Distance(b.from, b.to);
            foreach (int side in new[] { -1, 1 })
            {
                if (!(side < 0 ? b.leftWall : b.rightWall)) continue;
                for (float width = (b.width - b.roadWidth) / 2f - railing; width >= narrowest; width -= 0.1f)
                {
                    Vector2 middle = right * (side * (b.width / 2f - railing - gap - width / 2f));
                    List<Vector2> clear = Shorten(new List<Vector2> { b.from + middle, b.to + middle })
                        .Where(p => EdgeOnDeck(b, p) > width / 2f + RoadGap).ToList();
                    if (clear.Count < 2 || Vector2.Distance(clear[0], clear[^1]) < length * mostOfTheWay) continue;
                    yield return new Walk { walk = new CityWalks.Walk { width = width, points = clear.ToArray() }, bridge = b.nothingBelow ? null : b, old = b.old };
                    break;
                }
            }
        }

        // Roads that pass underneath do not count.
        float EdgeOnDeck(BigMap.Bridge b, Vector2 p) => b.nothingBelow ? map.finder.EdgeDistance(p)
            : map.finder.Near(p).Where(piece => piece.road == b.road || b.HeightAt(p) - map.ground.Ground(p) < HeadRoom)
                .Select(piece => Vector2.Distance(piece.Nearest(p), p) - piece.halfWidth).DefaultIfEmpty(float.MaxValue).Min();

        // Leaves out points that hardly change the line or its height.
        Vector2[] Simplify(List<Vector2> run, float width)
        {
            const float longest = 12f, flat = 0.03f;
            var keep = new List<Vector2> { run[0] };
            for (int start = 0, end = 1; end < run.Count; end++)
            {
                if (end < run.Count - 1 && Straight(start, end + 1)) continue;
                keep.Add(run[end]);
                start = end;
            }
            return keep.ToArray();

            bool Straight(int from, int to)
            {
                Vector2 a = run[from], b = run[to];
                float length = Vector2.Distance(a, b);
                if (length > longest || length < 0.1f) return false;
                for (int i = from + 1; i < to; i++)
                {
                    float t = Vector2.Dot(run[i] - a, b - a) / (length * length);
                    if (Vector2.Distance(Vector2.Lerp(a, b, t), run[i]) > flat) return false;
                    foreach (int edge in new[] { -1, 0, 1 })
                    {
                        Vector2 side = new Vector2(b.y - a.y, a.x - b.x) * (edge * width / 2f / length);
                        if (Mathf.Abs(Mathf.Lerp(map.Surface(a + side), map.Surface(b + side), t) - map.Surface(run[i] + side)) > flat) return false;
                    }
                }
                return true;
            }
        }

        IEnumerable<CityWalks.Walk> OnRoad(List<Vector2> points, float width)
        {
            var on = points.Where(p => map.finder.EdgeDistance(p) < -0.3f).ToList();
            if (on.Count > 1 && Vector2.Distance(on[0], on[^1]) > 2f)
                yield return new CityWalks.Walk { width = width, points = new[] { on[0], on[^1] } };
        }

        static List<Vector2> Shorten(List<Vector2> corners, float piece = Piece)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Count; i++)
            {
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(corners[i - 1], corners[i]) / piece));
                for (int k = 1; k <= pieces; k++) points.Add(Vector2.Lerp(corners[i - 1], corners[i], (float)k / pieces));
            }
            return points;
        }
    }
}
