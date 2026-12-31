using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Willow Run Airport: runways, taxiways and aprons where OpenStreetMap has them. The painted lines are
    /// made up, and so is the width of the taxiways.
    /// </summary>
    class Airfield
    {
        /// <summary>The whole airport, with its hangars on every side.</summary>
        public static readonly Rect Area = Rect.MinMaxRect(5020f, -2630f, 8712f, 150f);

        // Runways are cut into strips this wide, so each one stays close to the chunk that owns it.
        const float Strip = 6f;
        const float TaxiwayWidth = 20f;

        public class Line
        {
            public Vector2[] points;
            public float width;
            public string name;
        }

        public readonly List<Line> asphalt = new(), white = new(), yellow = new(), flat = new();
        /// <summary>Concrete, cut into triangles.</summary>
        public readonly List<Vector2[]> concrete = new();
        public readonly List<RawMap.Area> aprons;
        readonly RoadFinder strips;

        public Airfield(BigMap map)
        {
            aprons = map.raw.aprons.Where(a => Area.Overlaps(a.Bounds)).ToList();
            foreach ((List<Vector2> line, string name, bool runway, float width) in map.raw.airstrips.Where(s => s.line.All(Area.Contains)))
            {
                if (runway) Runway(line[0], line[^1], width > 0f ? width : 45f, name);
                else
                {
                    Vector2[] points = RawMap.Tidy(line, 0.3f).ToArray();
                    if (points.Length < 2) continue;
                    asphalt.Add(new Line { points = points, width = width > 0f ? width : TaxiwayWidth, name = name == "" ? "Taxiway" : "Taxiway " + name });
                    flat.Add(asphalt[^1]);
                    yellow.Add(new Line { points = points, width = 0.35f });
                }
            }
            strips = new RoadFinder(asphalt.Select(a => new CityRoads.Road { points = a.points, width = a.width }));
            foreach (RawMap.Area apron in aprons)
            {
                List<Vector2> ring = RawMap.Tidy(apron.rings[0], 0.3f);
                if (Vector2.Distance(ring[0], ring[^1]) < 0.1f) ring.RemoveAt(ring.Count - 1);
                if (ring.Count < 3) continue;
                if (Polygon.ClockwiseArea(ring) < 0f) ring.Reverse();
                var corners = new List<int>();
                Polygon.Fill(ring, corners);
                for (int i = 0; i < corners.Count; i += 3) concrete.Add(new[] { ring[corners[i]], ring[corners[i + 1]], ring[corners[i + 2]] });
            }
            foreach (Line a in flat.OrderBy(a => a.width)) Flatten(map.ground, a);
        }

        /// <summary>On the airfield's pavement or this close to it.</summary>
        public bool IsNear(Vector2 p, float room) =>
            Area.Contains(p) && (strips.EdgeDistance(p) < room || aprons.Any(a => a.Contains(p) || room > 0f && Enumerable.Range(0, 8).Any(k => a.Contains(p + (Vector2)(Quaternion.Euler(0f, 0f, k * 45f) * Vector2.right) * room))));

        void Runway(Vector2 a, Vector2 b, float width, string name)
        {
            float length = Vector2.Distance(a, b);
            Vector2 along = (b - a) / length, right = new(along.y, -along.x);
            string title = "Runway " + string.Join("/", name.Split('/').Select(n => n.TrimStart('0')));
            flat.Add(new Line { points = new[] { a, b }, width = width, name = title });
            int strips = Mathf.CeilToInt(width / Strip);
            for (int i = 0; i < strips; i++)
            {
                Vector2 side = right * (((i + 0.5f) / strips - 0.5f) * width);
                asphalt.Add(new Line { points = new[] { a + side, b + side }, width = width / strips, name = title });
            }
            void Paint(float from, float to, float side, float wide) => white.Add(new Line { points = new[] { a + along * from + right * side, a + along * to + right * side }, width = wide });

            const float start = 12f, bars = 45f;
            foreach (int side in new[] { -1, 1 }) Paint(start, length - start, side * (width / 2f - 1f), 0.9f);
            for (float s = start + bars + 40f; s + 36f < length - start - bars - 40f; s += 60f) Paint(s, s + 36f, 0f, 0.9f);
            int each = Mathf.FloorToInt((width / 2f - 4f) / 3.5f);
            foreach (bool far in new[] { false, true })
                foreach (int side in new[] { -1, 1 })
                {
                    for (int i = 0; i < each; i++) Bar(start, bars, side * (2.6f + i * 3.5f), 1.75f);
                    if (length > 1200f) Bar(310f, 45f, side * width * 0.2f, width * 0.13f);

                    void Bar(float at, float size, float across, float wide) => Paint(far ? length - at - size : at, far ? length - at : at + size, across, wide);
                }
        }

        // A runway is level from side to side and has no bumps. The grass beside it eases back to the real ground.
        static void Flatten(GroundHeights ground, Line line)
        {
            const float gap = 5f, ease = 25f;
            const int smooth = 8;
            var spots = BigMap.Along(line.points, gap);
            float[] natural = spots.Select(s => ground.Ground(s.at)).ToArray();
            float[] level = natural.Select((_, i) => Enumerable.Range(-smooth, smooth * 2 + 1).Average(k => natural[Mathf.Clamp(i + k, 0, natural.Length - 1)])).ToArray();
            float half = line.width / 2f + 2f;
            var target = new Dictionary<Vector2Int, (float height, float away)>();
            for (int i = 1; i < spots.Count; i++)
            {
                Vector2 a = spots[i - 1].at, b = spots[i].at, along = b - a;
                var box = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half - ease, Mathf.Min(a.y, b.y) - half - ease, Mathf.Max(a.x, b.x) + half + ease, Mathf.Max(a.y, b.y) + half + ease);
                float from = level[i - 1], to = level[i];
                ground.Shape(box, (p, height) =>
                {
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f)), away = Vector2.Distance(a + along * t, p);
                    if (away > half + ease) return height;
                    Vector2Int key = Vector2Int.RoundToInt(p * 10f);
                    if (!target.TryGetValue(key, out var best) || away < best.away) target[key] = (Mathf.Lerp(from, to, t), away);
                    return height;
                });
            }
            Rect all = RawMap.Around(line.points);
            ground.Shape(new Rect(all.min - Vector2.one * (half + ease), all.size + Vector2.one * ((half + ease) * 2f)), (p, height) =>
                target.TryGetValue(Vector2Int.RoundToInt(p * 10f), out var t) ? Mathf.Lerp(t.height, height, Mathf.SmoothStep(0f, 1f, (t.away - half) / ease)) : height);
        }
    }
}
