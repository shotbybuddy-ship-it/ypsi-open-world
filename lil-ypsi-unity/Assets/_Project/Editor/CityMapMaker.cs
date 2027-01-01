using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Wayfinding;
using LilYpsi.Streaming;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Make The City Map. Reads the finished chunks (and never changes them) and writes one
    /// small file for the GPS and the big map: roads joined at their junctions, water, and names.
    /// Run it again after slicing, before Place The Yber Stops, and after Place The Crime Spots and Place The Gas And Diners.
    /// </summary>
    public static class CityMapMaker
    {
        public const string Path = MapFiles.Folder + "YpsiCityMap.bytes";

        // Landmarks the owner asked for by name.
        static readonly CityMap.Place[] Landmarks =
        {
            At("Water Tower", new(-1218.5f, -58.25f)), At("Chick-Inn", new(613.7f, 853.6f)), At("Signal Tower", new(89f, 9f)),
            At("Willow Run Airport", new(7300f, -900f)),
        };

        // The game's own police yard on S Huron St, where the owner wants it. See CrimeMaker.
        static CityMap.Place Police
        {
            get
            {
                Vector3 at = AssetDatabase.LoadAssetAtPath<LilYpsi.Crime.CrimeSpots>(CrimeMaker.SpotsPath).jail.middle;
                return At("YPD HQ & Jail", new(at.x, at.z), CityMap.PlaceKind.Police);
            }
        }

        // Gas, food and the transit center. Each is on the street in front, so the GPS goes to the right side. See TownMaker.
        static IEnumerable<CityMap.Place> Town
        {
            get
            {
                var places = AssetDatabase.LoadAssetAtPath<CityPlaces>(TownMaker.PlacesPath);
                foreach (CityPlaces.Station s in places.stations) yield return At("Lil-Fill", new(s.road.x, s.road.z), CityMap.PlaceKind.Gas);
                foreach (CityPlaces.Diner d in places.diners) yield return At(d.name, new(d.road.x, d.road.z), CityMap.PlaceKind.Diner);
                foreach (CityPlaces.Shop s in places.shops) yield return At(s.name, new(s.road.x, s.road.z), CityMap.PlaceKind.Clothing);
                yield return At("Lil-YATA Transit Center", new(places.transit.bay.x, places.transit.bay.z), CityMap.PlaceKind.Transit);
            }
        }

        static CityMap.Place At(string name, Vector2 at, CityMap.PlaceKind kind = CityMap.PlaceKind.Landmark) => new() { name = name, at = at, kind = kind };

        class Node { public Vector2 at; public readonly List<Piece> pieces = new(); public int number = -1; public bool freeway; }
        class Piece { public Node a, b; public int street; public float width; public CityMap.Kind kind; public bool oneWay, used; public Node Other(Node n) => n == a ? b : a; }

        [MenuItem("Lil Ypsi/Make The City Map")]
        public static void Make()
        {
            var chunks = new BusStopMaker.Chunks();
            MapChunk[] all = chunks.manifest.Cells().Select(c => chunks.At(c)).ToArray();
            var map = new CityMap { streets = chunks.manifest.streets };
            Vector2 low = all.Select(c => c.Corner).Aggregate(Vector2.Min), high = all.Select(c => c.Corner).Aggregate(Vector2.Max) + Vector2.one * MapChunk.Size;
            map.bounds = new Rect(low, high - low);

            List<Piece> pieces = Join(all, map.streets, out List<Node> nodes);
            Contract(map, pieces, nodes);
            MarkIslands(map);
            map.places = AreaNames.Middles().Select(a => new CityMap.Place { name = a.name, at = a.at, size = a.size }).Concat(Landmarks).Append(Police).Concat(Town).ToArray();
            Water(map, chunks);
            map.land = Land(all);

            File.WriteAllBytes(Path, map.ToBytes());
            AssetDatabase.ImportAsset(Path);
            Debug.Log($"[CityMap] {map.roads.Length} roads, {map.junctions.Length} junctions, {map.roads.Count(r => r.island)} not joined, {map.roads.Count(r => r.oneWay)} one way, {map.waterWide} x {map.waterHigh} water, {new FileInfo(Path).Length / 1024} KB");
            foreach (var i in map.roads.Where(r => r.island).GroupBy(r => map.streets[r.street])) Debug.Log($"[CityMap] not joined: {i.Key} {i.Sum(r => Vector2.Distance(r.points[0], r.points[^1])):F0} m at {i.First().points[0]}");
        }

        public static CityMap Load() => CityMap.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(Path).bytes);

        static bool Freeway(string name) => name.StartsWith("I-") || name.StartsWith("US-23");
        static bool Highway(string name) => name.StartsWith("I-") || name.StartsWith("US-") || name.StartsWith("M-");

        static CityMap.Kind KindOf(string name, float width) =>
            Highway(name) ? CityMap.Kind.Highway : name.StartsWith("Ramp") ? CityMap.Kind.Ramp
            : name is "" or "American Center for Mobility" or "Eastern Michigan University" ? CityMap.Kind.Private
            : width >= 11.5f ? CityMap.Kind.Main : width < 6.5f ? CityMap.Kind.Small : CityMap.Kind.Street;

        // ---- Roads ----

        static List<Piece> Join(MapChunk[] all, string[] streets, out List<Node> nodes)
        {
            // Crossovers in the middle of the highway are only for the police.
            var strips = all.SelectMany(c => c.roads).Where(s => !streets[s.street].Contains("Crossover")).ToArray();
            static Vector2Int Key(Vector2 p) => new(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.y * 10f));
            bool Plain(string n) => !Highway(n) && !n.StartsWith("Ramp");
            // The public map gives an overpass and the freeway below it one shared point. They do not meet.
            var overpasses = new HashSet<Vector2Int>(strips.Where(s => Freeway(streets[s.street])).SelectMany(s => s.points).Select(Key));
            overpasses.IntersectWith(strips.Where(s => Plain(streets[s.street])).SelectMany(s => s.points).Select(Key));

            var found = new Dictionary<(Vector2Int, bool), Node>();
            var pieces = new List<Piece>();
            var seen = new HashSet<(Node, Node)>();
            foreach (MapChunk.Strip s in strips)
            {
                string name = streets[s.street];
                CityMap.Kind kind = KindOf(name, s.width);
                Node Get(Vector2 p)
                {
                    var key = (Key(p), overpasses.Contains(Key(p)) && !Plain(name));
                    return found.TryGetValue(key, out Node n) ? n : found[key] = new Node { at = p, freeway = Freeway(name) };
                }
                for (int i = 1; i < s.points.Length; i++)
                {
                    Node a = Get(s.points[i - 1]), b = Get(s.points[i]);
                    if (a == b || seen.Contains((b, a)) || !seen.Add((a, b))) continue;
                    // Highways and ramps are drawn in the direction of the traffic.
                    Add(pieces, new Piece { a = a, b = b, street = s.street, width = s.width, kind = kind, oneWay = kind is CityMap.Kind.Highway or CityMap.Kind.Ramp });
                }
            }

            // A road that stops a step before another one was meant to reach it.
            const float gap = 2.5f;
            int closed = 0;
            foreach (Node end in found.Values.Where(n => n.pieces.Count == 1 && !n.freeway).ToArray())
            {
                Piece near = null;
                (float away, float t) best = (gap, 0f);
                foreach (Piece p in pieces)
                {
                    if (p.a == end || p.b == end || p.kind == CityMap.Kind.Highway) continue;
                    if (Vector2.Min(p.a.at, p.b.at).x > end.at.x + gap || Vector2.Max(p.a.at, p.b.at).x < end.at.x - gap || Vector2.Min(p.a.at, p.b.at).y > end.at.y + gap || Vector2.Max(p.a.at, p.b.at).y < end.at.y - gap) continue;
                    if (p.a.pieces.Contains(end.pieces[0]) || p.b.pieces.Contains(end.pieces[0])) continue; // its own neighbour
                    Vector2 along = p.b.at - p.a.at;
                    float t = Mathf.Clamp01(Vector2.Dot(end.at - p.a.at, along) / along.sqrMagnitude), away = Vector2.Distance(p.a.at + along * t, end.at);
                    if (away < best.away) (best, near) = ((away, t), p);
                }
                if (near == null) continue;
                closed++;
                Piece Copy(Node a, Node b) => new() { a = a, b = b, street = near.street, width = near.width, kind = near.kind, oneWay = near.oneWay };
                Node from = near.a, to = near.b;
                pieces.Remove(near);
                from.pieces.Remove(near);
                to.pieces.Remove(near);
                Add(pieces, Copy(from, end));
                Add(pieces, Copy(end, to));
            }
            Debug.Log($"[CityMap] {pieces.Count} pieces, {closed} small gaps closed, {overpasses.Count} overpasses kept apart");
            nodes = found.Values.ToList();
            return pieces;
        }

        static void Add(List<Piece> pieces, Piece p)
        {
            pieces.Add(p);
            p.a.pieces.Add(p);
            p.b.pieces.Add(p);
        }

        // Everything between two junctions becomes one road.
        static void Contract(CityMap map, List<Piece> pieces, List<Node> nodes)
        {
            static bool Same(Piece p, Piece q, Node n) => p.street == q.street && p.kind == q.kind && Mathf.Abs(p.width - q.width) < 0.5f && p.oneWay == q.oneWay && (!p.oneWay || p.b == n != (q.b == n));
            var junctions = new List<Vector2>();
            var roads = new List<CityMap.Road>();
            foreach (Node n in nodes) if (n.pieces.Count != 2 || !Same(n.pieces[0], n.pieces[1], n)) Number(n);
            foreach (Node n in nodes.Where(n => n.number >= 0).ToArray()) foreach (Piece p in n.pieces) if (!p.used) Follow(n, p);
            foreach (Piece p in pieces) if (!p.used) { Number(p.a); Follow(p.a, p); } // a ring without a junction
            map.junctions = junctions.ToArray();
            map.roads = roads.ToArray();

            void Number(Node n) { n.number = junctions.Count; junctions.Add(n.at); }

            void Follow(Node from, Piece p)
            {
                var points = new List<Vector2> { from.at };
                bool forward = p.a == from;
                Piece first = p;
                Node at = from;
                while (true)
                {
                    p.used = true;
                    at = p.Other(at);
                    points.Add(at.at);
                    if (at.number >= 0) break;
                    p = at.pieces[0] == p ? at.pieces[1] : at.pieces[0];
                }
                (int a, int b) = (from.number, at.number);
                if (first.oneWay && !forward) { points.Reverse(); (a, b) = (b, a); }
                roads.Add(new CityMap.Road { from = a, to = b, street = first.street, width = first.width, kind = first.kind, oneWay = first.oneWay, points = points.ToArray() });
            }
        }

        static void MarkIslands(CityMap map)
        {
            int[] group = Enumerable.Range(0, map.junctions.Length).ToArray();
            int Find(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            foreach (CityMap.Road r in map.roads) group[Find(r.from)] = Find(r.to);
            int city = map.roads.GroupBy(r => Find(r.from)).OrderByDescending(g => g.Count()).First().Key;
            foreach (CityMap.Road r in map.roads) r.island = Find(r.from) != city;
        }

        // ---- Water and land ----

        // How deep it is every few metres. The map draws the shore where the ground is as high as the water.
        static void Water(CityMap map, BusStopMaker.Chunks chunks)
        {
            const float side = MapChunk.WaterSpacing, deepest = 0.4f;
            (map.waterWide, map.waterHigh) = (Mathf.RoundToInt(map.bounds.width / side), Mathf.RoundToInt(map.bounds.height / side));
            map.water = new byte[map.waterWide * map.waterHigh];
            for (int j = 0; j < map.waterHigh; j++)
                for (int i = 0; i < map.waterWide; i++)
                {
                    Vector2 p = map.bounds.min + new Vector2(i + 0.5f, j + 0.5f) * side; // the middle of a pixel
                    float depth = chunks.At(p) is MapChunk c && c.water != null && c.WaterAt(p, out float height) ? height - c.Ground(p) : -deepest;
                    map.water[j * map.waterWide + i] = (byte)Mathf.RoundToInt(Mathf.InverseLerp(-deepest, deepest, depth) * 255f);
                }
        }

        static Rect[] Land(MapChunk[] all)
        {
            var rows = new List<Rect>();
            foreach (var row in all.GroupBy(c => c.cell.y))
            {
                int[] xs = row.Select(c => c.cell.x).OrderBy(x => x).ToArray();
                for (int i = 0, start = 0; i < xs.Length; i++)
                    if (i == xs.Length - 1 || xs[i + 1] != xs[i] + 1)
                    {
                        rows.Add(new Rect(xs[start] * MapChunk.Size, row.Key * MapChunk.Size, (xs[i] - xs[start] + 1) * MapChunk.Size, MapChunk.Size));
                        start = i + 1;
                    }
            }
            return rows.ToArray();
        }
    }
}
