using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Reads the web game's roads and works out where the painted lines go.</summary>
    static class RoadImporter
    {
        const float DashLength = 3f, DashGap = 9f, NarrowestPaintedRoad = 7.5f, LaneWidth = 3.7f;

        /// <summary>The roads of the web game's map.</summary>
        public static CityRoads.Road[] ReadRoads() =>
            MapFiles.ReadWorld()["roads"].Select(Read).Where(r => r.points.Length > 1).ToArray();

        static CityRoads.Road Read(JToken json) => new()
        {
            name = (string)json["n"] ?? "",
            width = (float)json["w"],
            lanes = (int)json["lanes"],
            roadClass = (int)json["nfc"],
            points = MapFiles.Points(json["p"]).ToArray(),
        };

        /// <summary>
        /// Dashed yellow centre lines on two-way streets, left out at intersections. Freeways get white
        /// lines between their lanes. The lines are made up; only the roads are real.
        /// </summary>
        public static List<(Vector2 from, Vector2 to, bool white, CityRoads.Road road)> Dashes(BigMap map)
        {
            var dashes = new List<(Vector2, Vector2, bool, CityRoads.Road)>();
            Dictionary<Vector2Int, float> junctions = Junctions(map.roads);
            foreach (CityRoads.Road road in map.roads)
            {
                if (map.IsRamp(road) || road.lanes < 2 || road.roadClass == 0 || road.width < NarrowestPaintedRoad) continue;
                bool freeway = map.IsFreeway(road);
                float length = Length(road.points);
                float start = freeway ? DashGap / 2f : Clearance(junctions, road.points[0]);
                float end = length - (freeway ? DashGap / 2f : Clearance(junctions, road.points[^1]));
                int lines = freeway ? road.lanes - 1 : 1;
                for (float s = start; s + DashLength <= end; s += DashLength + DashGap)
                {
                    Vector2 a = At(road.points, s), b = At(road.points, s + DashLength), along = (b - a).normalized;
                    for (int n = 0; n < lines; n++)
                    {
                        Vector2 side = new Vector2(along.y, -along.x) * ((n - (lines - 1) / 2f) * LaneWidth);
                        dashes.Add((a + side, b + side, freeway, road));
                    }
                }
            }
            return dashes;
        }

        // Spots where three or more road ends meet, with the widest road there.
        static Dictionary<Vector2Int, float> Junctions(CityRoads.Road[] roads)
        {
            var count = new Dictionary<Vector2Int, int>();
            var widest = new Dictionary<Vector2Int, float>();
            foreach (CityRoads.Road road in roads)
                foreach (Vector2 end in new[] { road.points[0], road.points[^1] })
                {
                    Vector2Int key = Key(end);
                    count[key] = count.GetValueOrDefault(key) + 1;
                    widest[key] = Mathf.Max(widest.GetValueOrDefault(key), road.width);
                }
            foreach (KeyValuePair<Vector2Int, int> c in count)
                if (c.Value < 3) widest.Remove(c.Key);
            return widest;
        }

        static float Clearance(Dictionary<Vector2Int, float> junctions, Vector2 end) =>
            junctions.TryGetValue(Key(end), out float width) ? width / 2f + 4f : DashGap / 2f;

        static Vector2Int Key(Vector2 p) => Vector2Int.RoundToInt(p);

        static float Length(Vector2[] points)
        {
            float length = 0f;
            for (int i = 1; i < points.Length; i++) length += Vector2.Distance(points[i - 1], points[i]);
            return length;
        }

        static Vector2 At(Vector2[] points, float distance)
        {
            for (int i = 1; i < points.Length; i++)
            {
                float piece = Vector2.Distance(points[i - 1], points[i]);
                if (distance <= piece) return Vector2.Lerp(points[i - 1], points[i], distance / piece);
                distance -= piece;
            }
            return points[^1];
        }
    }
}
