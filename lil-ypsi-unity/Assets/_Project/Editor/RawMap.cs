using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// The downloaded map, turned into metres and tidied up the same way tools/prep_map.py does it.
    /// Origin: 29 E Cross St. x is east, y is north.
    /// </summary>
    class RawMap
    {
        const double OriginLatitude = 42.24607, OriginLongitude = -83.60992, MetresNorth = 111070;
        static readonly double MetresEast = 111320 * Math.Cos(OriginLatitude * Math.PI / 180);

        public class Building
        {
            public List<Vector2> outline;
            public float height, shops;
            public int floors, yearBuilt, useCode;
            public string address;
        }

        public class Road
        {
            public CityRoads.Road road;
            public bool ramp;
        }

        public class Walk
        {
            public List<Vector2> points;
            public string kind;
            public float width;
        }

        /// <summary>An area with an outline and maybe holes. Wood, water or park.</summary>
        public class Area
        {
            public string name, kind;
            public List<List<Vector2>> rings = new();
            public Rect Bounds => Around(rings.SelectMany(r => r));

            public bool Contains(Vector2 p) => rings.Aggregate(false, (inside, ring) => inside ^ Inside(ring, p));
        }

        public readonly List<Building> buildings = new();
        public readonly List<Road> roads = new();
        public readonly List<Walk> walks = new();
        public readonly List<Area> parks = new(), water = new(), woods = new(), towns = new();
        public readonly List<(List<Vector2> line, string name)> bridges = new();
        /// <summary>Every community in the download, not just the two towns the game covers.</summary>
        public readonly List<Area> communities = new();
        /// <summary>Airport runways and taxiways. Without a width in the map: 0.</summary>
        public readonly List<(List<Vector2> line, string name, bool runway, float width)> airstrips = new();
        public readonly List<Area> aprons = new();

        public static Vector2 Place(double longitude, double latitude) =>
            new((float)Math.Round((longitude - OriginLongitude) * MetresEast, 2), (float)Math.Round((latitude - OriginLatitude) * MetresNorth, 2));

        public static double Longitude(double x) => x / MetresEast + OriginLongitude;
        public static double Latitude(double y) => y / MetresNorth + OriginLatitude;

        public RawMap()
        {
            if (!File.Exists(MapDownload.Folder + "osm.json")) MapDownload.Download();
            foreach (JToken f in Features("bounds"))
            {
                var town = new Area { name = (string)f["properties"]["name"], rings = Rings(f).Select(r => Tidy(r, 1f)).ToList() };
                communities.Add(town);
                if (town.name.StartsWith("Ypsilanti")) towns.Add(town);
            }
            foreach (JToken f in Features("parks"))
                foreach (List<Vector2> ring in Outlines(f)) parks.Add(new Area { name = (string)f["properties"]["name"], rings = { Tidy(ring, 0.5f) } });
            foreach (JToken f in Features("walks"))
                foreach (List<Vector2> line in Lines(f))
                    walks.Add(new Walk { points = Tidy(line, 0.15f), kind = (string)f["properties"]["catetitle"], width = Number(f, "width") });
            ReadBuildings();
            ReadRoads();
            ReadOpenStreetMap();
        }

        void ReadBuildings()
        {
            foreach (JToken f in Features("buildings"))
            {
                if (f["properties"]["demolished"].Type != JTokenType.Null) continue;
                foreach (List<Vector2> ring in Outlines(f))
                {
                    if (ring.Count < 4) continue;
                    List<Vector2> p = TidyRing(ring, 0.35f);
                    float area = p.Count < 3 ? 0f : Polygon.ClockwiseArea(p);
                    if (Mathf.Abs(area) < 9f) continue;
                    if (area < 0f) p.Reverse();
                    buildings.Add(new Building
                    {
                        outline = p, height = Mathf.Round(Number(f, "median_hgt") * 3.048f) / 10f, shops = Number(f, "nonres_sqft"),
                        floors = (int)Number(f, "stories"), yearBuilt = (int)Number(f, "year_built"), useCode = (int)Number(f, "build_type"),
                        address = (string)f["properties"]["address"] ?? "",
                    });
                }
            }
        }

        void ReadRoads()
        {
            var lanes = new Dictionary<string, int>();
            foreach (JToken f in Features("pave")) lanes[(string)f["properties"]["pr"]] = (int)Number(f, "lanes");
            foreach (JToken f in Features("roads"))
            {
                bool ramp = Number(f, "ramp") > 0f || ((string)f["properties"]["road_name"] ?? "").EndsWith("Ramp");
                int count = lanes.GetValueOrDefault((string)f["properties"]["pr"] ?? "");
                foreach (List<Vector2> line in Lines(f))
                    roads.Add(new Road
                    {
                        ramp = ramp,
                        road = new CityRoads.Road
                        {
                            name = (string)f["properties"]["road_name"] ?? "", lanes = count > 0 ? count : ramp ? 1 : 2,
                            roadClass = (int)Number(f, "nfc"), points = Tidy(line, 0.25f).ToArray(),
                        },
                    });
            }
        }

        void ReadOpenStreetMap()
        {
            foreach (JToken e in JObject.Parse(File.ReadAllText(MapDownload.Folder + "osm.json"))["elements"])
            {
                JToken tags = e["tags"];
                string name = (string)tags["name"] ?? "";
                if (tags["bridge"] != null && tags["highway"] != null) { bridges.Add((Geometry(e["geometry"]), name)); continue; }
                if (tags["place"] != null) continue; // neighborhoods: see AreaNames
                if ((string)tags["aeroway"] is "runway" or "taxiway")
                {
                    float.TryParse((string)tags["width"] ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float wide);
                    airstrips.Add((Geometry(e["geometry"]), (string)tags["ref"] ?? name, (string)tags["aeroway"] == "runway", wide));
                    continue;
                }
                var area = new Area { name = name, kind = (string)tags["water"] ?? "" };
                if ((string)e["type"] == "way") area.rings.Add(Geometry(e["geometry"]));
                else
                    foreach (string role in new[] { "outer", "inner" })
                        area.rings.AddRange(Join(e["members"].Where(m => (string)m["type"] == "way" && (string)m["role"] == role).Select(m => Geometry(m["geometry"]))));
                area.rings.RemoveAll(r => r.Count < 4);
                if (area.rings.Count == 0) continue;
                ((string)tags["aeroway"] == "apron" ? aprons : (string)tags["natural"] == "water" ? water : woods).Add(area);
            }
        }

        // Large shapes come as several lines. Puts them end to end into closed rings.
        static IEnumerable<List<Vector2>> Join(IEnumerable<List<Vector2>> lines)
        {
            var left = lines.Where(l => l.Count > 1).Select(l => l.ToList()).ToList();
            while (left.Count > 0)
            {
                List<Vector2> ring = left[0];
                left.RemoveAt(0);
                while (Vector2.Distance(ring[0], ring[^1]) > 0.1f)
                {
                    int next = left.FindIndex(l => Vector2.Distance(l[0], ring[^1]) < 0.1f || Vector2.Distance(l[^1], ring[^1]) < 0.1f);
                    if (next < 0) break;
                    if (Vector2.Distance(left[next][0], ring[^1]) >= 0.1f) left[next].Reverse();
                    ring.AddRange(left[next].Skip(1));
                    left.RemoveAt(next);
                }
                yield return ring;
            }
        }

        static List<Vector2> Geometry(JToken points) => points.Where(p => p.HasValues).Select(p => Place((double)p["lon"], (double)p["lat"])).ToList();

        static IEnumerable<JToken> Features(string layer) =>
            MapDownload.Pages(layer).SelectMany(page => JObject.Parse(File.ReadAllText(page))["features"]).Where(f => f["geometry"].HasValues);

        static float Number(JToken feature, string field)
        {
            JToken value = feature["properties"][field];
            return value == null || value.Type == JTokenType.Null || !float.TryParse((string)value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) ? 0f : n;
        }

        static List<Vector2> Line(JToken points) => points.Select(p => Place((double)p[0], (double)p[1])).ToList();
        static IEnumerable<List<Vector2>> Lines(JToken f) => (string)f["geometry"]["type"] == "LineString" ? new[] { Line(f["geometry"]["coordinates"]) } : f["geometry"]["coordinates"].Select(Line);
        static IEnumerable<List<Vector2>> Outlines(JToken f) => (string)f["geometry"]["type"] == "Polygon" ? new[] { Line(f["geometry"]["coordinates"][0]) } : f["geometry"]["coordinates"].Select(p => Line(p[0]));
        static IEnumerable<List<Vector2>> Rings(JToken f) => ((string)f["geometry"]["type"] == "Polygon" ? new[] { f["geometry"]["coordinates"] } : f["geometry"]["coordinates"].AsEnumerable()).SelectMany(p => p.Select(Line));

        /// <summary>Leaves out points that hardly change the line.</summary>
        public static List<Vector2> Tidy(List<Vector2> p, float most)
        {
            if (p.Count < 3) return p;
            Vector2 a = p[0], b = p[^1];
            float length = Vector2.Distance(a, b), worst = 0f;
            int at = 0;
            for (int i = 1; i < p.Count - 1; i++)
            {
                float d = length > 1e-6f ? Mathf.Abs((b.x - a.x) * (a.y - p[i].y) - (a.x - p[i].x) * (b.y - a.y)) / length : Vector2.Distance(a, p[i]);
                if (d > worst) { worst = d; at = i; }
            }
            if (worst <= most) return new List<Vector2> { a, b };
            List<Vector2> start = Tidy(p.GetRange(0, at + 1), most);
            start.RemoveAt(start.Count - 1);
            start.AddRange(Tidy(p.GetRange(at, p.Count - at), most));
            return start;
        }

        static List<Vector2> TidyRing(List<Vector2> ring, float most)
        {
            List<Vector2> p = ring.GetRange(0, ring.Count - 1);
            int far = Enumerable.Range(0, p.Count).OrderByDescending(i => Vector2.Distance(p[0], p[i])).First();
            List<Vector2> first = Tidy(p.GetRange(0, far + 1), most), second = Tidy(p.GetRange(far, p.Count - far).Append(p[0]).ToList(), most);
            return first.Take(first.Count - 1).Concat(second.Take(second.Count - 1)).ToList();
        }

        public static Rect Around(IEnumerable<Vector2> points)
        {
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            foreach (Vector2 p in points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static bool Inside(List<Vector2> ring, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector2 a = ring[i], b = ring[j];
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
    }
}
