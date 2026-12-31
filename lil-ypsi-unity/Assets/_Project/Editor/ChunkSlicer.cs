using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Big Map > 2 Slice The Map Into Chunks. Cuts the City of Ypsilanti and Ypsilanti
    /// Charter Township into small files in StreamingAssets/Chunks, plus manifest.json. The game loads only
    /// the ones around the player. Never edit those files by hand; change the code and slice again.
    /// </summary>
    public static class ChunkSlicer
    {
        public const string Folder = "Assets/StreamingAssets/Chunks/";
        const string Credits = "Roads, sidewalks, buildings, parks: SEMCOG. Water, bridges, woods: © OpenStreetMap contributors (ODbL). Ground heights: U.S. Geological Survey.";
        const float UnderRoad = 1.5f * MapChunk.Spacing;

        [MenuItem("Lil Ypsi/Big Map/2 Slice The Map Into Chunks", priority = 1)]
        public static void Slice()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            BigMap.Forget();
            BigMap map = BigMap.Load();
            Log("read the map");
            var walks = new WalkImporter(map);
            foreach (WalkImporter.Walk w in walks.sidewalks) if (w.bridge == null) map.KeepDry(w.walk.points, w.walk.width / 2f);
            Log($"{walks.sidewalks.Count} sidewalk pieces, {walks.crosswalks.Count} crosswalks");

            HashSet<Vector2Int> cells = Cells(map);
            CityBuildings.Building[] old = BuildingImporter.ReadOld(map);
            RawMap.Building[] around = map.raw.buildings.Where(b => !map.IsOld(b) && cells.Contains(MapChunk.CellAt(b.outline[0])) && !b.outline.Any(DinerMaker.NeedsRoom)).ToArray();
            var fresh = new CityBuildings.Building[around.Length];
            Parallel.For(0, around.Length, i => fresh[i] = BuildingImporter.Read(map, around[i]));
            CityBuildings.Building[] buildings = old.Concat(fresh).ToArray();
            Log($"{buildings.Length} buildings");
            List<CityScenery.Spot> scenery = SceneryImporter.Places(map, walks, buildings, cells);
            Log($"{scenery.Count(s => s.kind < SceneryModels.Trees)} trees, {scenery.Count(s => s.kind >= SceneryModels.Trees)} streetlights");

            var names = new AreaNames(map.raw);
            Dictionary<Vector2Int, Draft> drafts = cells.ToDictionary(c => c, c => new Draft(c));
            foreach (BigMap.Bridge b in map.bridges)
            {
                if (drafts.TryGetValue(MapChunk.CellAt((b.from + b.to) / 2f), out Draft owner)) owner.Index(b, true);
                // Neighbours must know about it too, because roads on the ground can join it.
                foreach (Draft d in Touching(drafts, new[] { b.from, b.to }, b.width)) d.Index(b, false);
            }
            foreach (BigMap.Part part in map.parts)
            {
                foreach ((Vector2Int cell, Vector2[] points, bool start, bool end) in Cut(part.points))
                    if (drafts.TryGetValue(cell, out Draft d))
                        d.roads.Add(new MapChunk.Strip { width = part.road.width, points = points, roundStart = start && part.start, roundEnd = end && part.end, bridge = d.Index(part.bridge), street = names.Street(part.road.name) });
                foreach (Draft d in Touching(drafts, part.points, part.road.width / 2f + UnderRoad)) DipUnder(d.chunk, part.points, part.road.width / 2f + UnderRoad);
            }
            foreach (Draft d in drafts.Values) names.Fill(d.chunk);
            foreach (Airfield.Line line in map.airfield.asphalt)
            {
                foreach ((Vector2Int cell, Vector2[] points, bool start, bool end) in Cut(line.points))
                    if (drafts.TryGetValue(cell, out Draft d)) d.runways.Add(new MapChunk.Strip { width = line.width, points = points, roundStart = start && line.name.StartsWith("Taxiway"), roundEnd = end && line.name.StartsWith("Taxiway"), bridge = -1, street = names.Street(line.name) });
                foreach (Draft d in Touching(drafts, line.points, line.width / 2f + UnderRoad)) DipUnder(d.chunk, line.points, line.width / 2f + UnderRoad);
            }
            foreach ((List<Airfield.Line> lines, bool white) in new[] { (map.airfield.white, true), (map.airfield.yellow, false) })
                foreach (Airfield.Line line in lines)
                    foreach ((Vector2Int cell, Vector2[] points, _, _) in Cut(line.points))
                        if (drafts.TryGetValue(cell, out Draft d)) (white ? d.whiteLines : d.yellowLines).Add(new MapChunk.Strip { width = line.width, points = points, bridge = -1 });
            Parallel.ForEach(drafts.Values.Where(d => Airfield.Area.Overlaps(new Rect(d.chunk.Corner, Vector2.one * MapChunk.Size))), d => AddConcrete(d, map.airfield));
            foreach ((WalkImporter.Walk walk, bool painted) in walks.sidewalks.Select(w => (w, false)).Concat(walks.crosswalks.Select(w => (w, true))))
                foreach ((Vector2Int cell, Vector2[] points, _, _) in painted ? new[] { (MapChunk.CellAt(walk.walk.points[0]), walk.walk.points, true, true) } : Cut(walk.walk.points))
                    if (drafts.TryGetValue(cell, out Draft d))
                        (painted ? d.crosswalks : d.sidewalks).Add(new MapChunk.Strip { width = walk.walk.width, points = points, bridge = d.Index(walk.bridge) });
            foreach ((Vector2 from, Vector2 to, bool white, CityRoads.Road road) in RoadImporter.Dashes(map))
            {
                Vector2 middle = (from + to) / 2f;
                if (!drafts.TryGetValue(MapChunk.CellAt(middle), out Draft d)) continue;
                BigMap.Bridge under = map.bridges.FirstOrDefault(b => b.road == road && b.IsNear(middle, 0f));
                d.dashes.Add(new MapChunk.Dash { from = from, to = to, white = white, bridge = d.Index(under) });
            }
            foreach (CityBuildings.Building b in buildings)
                if (drafts.TryGetValue(MapChunk.CellAt(b.outline[0]), out Draft d)) d.buildings.Add(b);
            foreach (CityScenery.Spot s in scenery)
                if (drafts.TryGetValue(MapChunk.CellAt(new Vector2(s.position.x, s.position.z)), out Draft d)) d.scenery.Add(s);
            Log("sorted into chunks");

            Directory.CreateDirectory(Folder);
            foreach (string file in Directory.GetFiles(Folder, "c_*.bin")) if (!cells.Any(c => file.EndsWith("/" + MapChunk.FileName(c)))) { File.Delete(file); File.Delete(file + ".meta"); }
            var sizes = new System.Collections.Concurrent.ConcurrentBag<int>();
            Parallel.ForEach(drafts.Values, d =>
            {
                map.ground.Fill(d.chunk);
                MarkParks(d.chunk, map.raw.parks);
                byte[] file = d.Finish().ToBytes();
                sizes.Add(file.Length);
                File.WriteAllBytes(Folder + MapChunk.FileName(d.chunk.cell), file);
            });
            WriteManifest(map, cells, names);
            SaveOldMap(map, walks, old, scenery);
            AssetDatabase.Refresh();
            foreach (string p in map.Problems(p => cells.Contains(MapChunk.CellAt(p))).Where(p => !p.StartsWith("step"))) Debug.Log("[Slice] check: " + p);
            Log($"{cells.Count} chunks, {sizes.Sum(s => (long)s) / 1048576f:F1} MB, biggest {sizes.Max() / 1024} KB, {map.bridges.Count} bridge pieces");

            void Log(string words) => Debug.Log($"[Slice] {clock.Elapsed.TotalSeconds:F0} s: {words}");
        }

        /// <summary>A chunk while it is being filled.</summary>
        class Draft
        {
            public readonly MapChunk chunk;
            public readonly List<MapChunk.Strip> roads = new(), sidewalks = new(), crosswalks = new(), runways = new(), whiteLines = new(), yellowLines = new();
            public readonly List<Vector2> concrete = new();
            public readonly List<MapChunk.Dash> dashes = new();
            public readonly List<CityBuildings.Building> buildings = new();
            public readonly List<CityScenery.Spot> scenery = new();
            readonly List<BigMap.Bridge> bridges = new();
            BigMap.Bridge mine;
            readonly HashSet<BigMap.Bridge> owned = new();

            public Draft(Vector2Int cell) => chunk = new MapChunk { cell = cell };

            public int Index(BigMap.Bridge b, bool own = false)
            {
                if (b == null) return -1;
                if (own) owned.Add(b);
                int i = bridges.IndexOf(b);
                if (i >= 0) return i;
                bridges.Add(b);
                return bridges.Count - 1;
            }

            public MapChunk Finish()
            {
                chunk.roads = roads.ToArray();
                chunk.sidewalks = sidewalks.ToArray();
                chunk.crosswalks = crosswalks.ToArray();
                chunk.runways = runways.ToArray();
                chunk.whiteLines = whiteLines.ToArray();
                chunk.yellowLines = yellowLines.ToArray();
                chunk.concrete = concrete.ToArray();
                chunk.dashes = dashes.ToArray();
                chunk.buildings = buildings.ToArray();
                chunk.scenery = scenery.ToArray();
                chunk.bridges = bridges.Select(b => new MapChunk.Bridge
                {
                    from = b.from, to = b.to, fromHeight = b.fromHeight, toHeight = b.toHeight, width = b.width, leftWall = b.leftWall, rightWall = b.rightWall,
                    openFrom = b.openFrom, openTo = b.openTo, nothingBelow = b.nothingBelow, mine = owned.Contains(b), piers = b.piers,
                }).ToArray();
                return chunk;
            }
        }

        // Outside the city and the township. Just north, in Superior Township: MacArthur Blvd, Stamford Rd, Clark Rd, Sycamore Meadows, Danbury Park.
        static readonly Rect MacArthur = Rect.MinMaxRect(600f, 1500f, 3000f, 3060f);
        // West, in Pittsfield Township: Washtenaw Ave as far as Carpenter Rd and the freeway behind it.
        static readonly Rect Carpenter = Rect.MinMaxRect(-6090f, 150f, -3700f, 1330f);
        static readonly Rect[] Extra = { MacArthur, Carpenter, Airfield.Area };

        // The city, the township, everywhere the old map reached, and one more row so the edge looks real.
        static HashSet<Vector2Int> Cells(BigMap map)
        {
            var inside = new HashSet<Vector2Int>();
            Rect box = RawMap.Around(map.raw.towns.SelectMany(t => t.rings).SelectMany(r => r).Concat(Extra.SelectMany(r => new[] { r.min, r.max })));
            Vector2Int low = MapChunk.CellAt(box.min), high = MapChunk.CellAt(box.max);
            for (int y = low.y; y <= high.y; y++)
                for (int x = low.x; x <= high.x; x++)
                {
                    var cell = new Vector2Int(x, y);
                    for (int k = 0; k < 25; k++)
                    {
                        Vector2 p = (cell + new Vector2((k % 5 + 0.5f) / 5f, (k / 5 + 0.5f) / 5f)) * MapChunk.Size;
                        if (GroundHeights.OldMap.Contains(p) || Extra.Any(r => r.Contains(p)) || map.raw.towns.Any(t => t.Contains(p))) { inside.Add(cell); break; }
                    }
                }
            foreach (CityRoads.Road r in map.roads.Take(map.oldRoads)) foreach (var s in BigMap.Along(r.points, 50f)) inside.Add(MapChunk.CellAt(s.at));

            Vector2 southWest = RawMap.Place(MapDownload.West, MapDownload.South), northEast = RawMap.Place(MapDownload.East, MapDownload.North);
            var all = new HashSet<Vector2Int>(inside);
            foreach (Vector2Int c in inside)
                for (int k = 0; k < 9; k++)
                {
                    Vector2Int next = c + new Vector2Int(k % 3 - 1, k / 3 - 1);
                    Vector2 corner = (Vector2)next * MapChunk.Size;
                    if (corner.x >= southWest.x && corner.y >= southWest.y && corner.x + MapChunk.Size <= northEast.x && corner.y + MapChunk.Size <= northEast.y) all.Add(next);
                }
            return all;
        }

        static IEnumerable<Draft> Touching(Dictionary<Vector2Int, Draft> drafts, Vector2[] points, float reach)
        {
            var found = new HashSet<Vector2Int>();
            foreach (var s in BigMap.Along(points, 100f))
                for (int k = 0; k < 9; k++) found.Add(MapChunk.CellAt(s.at) + new Vector2Int(k % 3 - 1, k / 3 - 1));
            Rect box = RawMap.Around(points);
            foreach (Vector2Int c in found)
            {
                Vector2 corner = (Vector2)c * MapChunk.Size;
                if (corner.x > box.xMax + reach || corner.y > box.yMax + reach || corner.x + MapChunk.Size < box.xMin - reach || corner.y + MapChunk.Size < box.yMin - reach) continue;
                if (drafts.TryGetValue(c, out Draft d)) yield return d;
            }
        }

        static void DipUnder(MapChunk chunk, Vector2[] points, float reach)
        {
            float wide = reach / MapChunk.Spacing;
            for (int s = 1; s < points.Length; s++)
            {
                Vector2 a = (points[s - 1] - chunk.Corner) / MapChunk.Spacing, along = (points[s] - chunk.Corner) / MapChunk.Spacing - a;
                Vector2 low = Vector2.Min(a, a + along) - Vector2.one * wide, high = Vector2.Max(a, a + along) + Vector2.one * wide;
                for (int j = Mathf.Max(0, Mathf.CeilToInt(low.y)); j <= Mathf.Min(MapChunk.Squares, high.y); j++)
                    for (int i = Mathf.Max(0, Mathf.CeilToInt(low.x)); i <= Mathf.Min(MapChunk.Squares, high.x); i++)
                    {
                        Vector2 p = new Vector2(i, j) - a;
                        if ((p - along * Mathf.Clamp01(Vector2.Dot(p, along) / Mathf.Max(along.sqrMagnitude, 1e-6f))).sqrMagnitude <= wide * wide) chunk.underRoad[j * MapChunk.Points + i] = true;
                    }
            }
        }

        // Each triangle is cut to fit its chunk, so every chunk can stand alone.
        static void AddConcrete(Draft draft, Airfield airfield)
        {
            var box = new Rect(draft.chunk.Corner, Vector2.one * MapChunk.Size);
            foreach (Vector2[] triangle in airfield.concrete)
            {
                if (!RawMap.Around(triangle).Overlaps(box)) continue;
                List<Vector2> piece = Polygon.Clip(triangle, box);
                for (int i = 2; i < piece.Count; i++) draft.concrete.AddRange(new[] { piece[0], piece[i - 1], piece[i] });
            }
            foreach (RawMap.Area apron in airfield.aprons)
            {
                if (!apron.Bounds.Overlaps(box)) continue;
                DipUnder(draft.chunk, apron.rings[0].ToArray(), UnderRoad);
                for (int j = 0; j < MapChunk.Points; j++)
                    for (int i = 0; i < MapChunk.Points; i++)
                        if (apron.Contains(draft.chunk.Corner + new Vector2(i, j) * MapChunk.Spacing)) draft.chunk.underRoad[j * MapChunk.Points + i] = true;
            }
        }

        static void MarkParks(MapChunk chunk, List<RawMap.Area> parks)
        {
            var box = new Rect(chunk.Corner, Vector2.one * MapChunk.Size);
            foreach (RawMap.Area park in parks)
            {
                if (!park.Bounds.Overlaps(box)) continue;
                for (int j = 0; j < MapChunk.Squares; j++)
                    for (int i = 0; i < MapChunk.Squares; i++)
                        if (park.Contains(chunk.Corner + new Vector2(i + 0.5f, j + 0.5f) * MapChunk.Spacing)) chunk.park[j * MapChunk.Squares + i] = true;
            }
        }

        /// <summary>Cuts a line wherever it crosses from one chunk into the next.</summary>
        static IEnumerable<(Vector2Int cell, Vector2[] points, bool start, bool end)> Cut(Vector2[] line)
        {
            var run = new List<Vector2> { line[0] };
            bool start = true;
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                var cuts = new List<float>();
                foreach (int axis in new[] { 0, 1 })
                {
                    float low = Mathf.Min(a[axis], b[axis]) / MapChunk.Size, high = Mathf.Max(a[axis], b[axis]) / MapChunk.Size;
                    for (int n = Mathf.FloorToInt(low) + 1; n < high; n++) cuts.Add((n * MapChunk.Size - a[axis]) / (b[axis] - a[axis]));
                }
                foreach (float t in cuts.OrderBy(t => t))
                {
                    Vector2 p = Vector2.Lerp(a, b, t);
                    if (Vector2.Distance(run[^1], p) < 0.02f) { if (run.Count == 1) continue; run.RemoveAt(run.Count - 1); }
                    run.Add(p);
                    if (run.Count > 1) yield return (CellOf(run), run.ToArray(), start, false);
                    run.Clear();
                    run.Add(p);
                    start = false;
                }
                if (Vector2.Distance(run[^1], b) > 0.02f) run.Add(b);
            }
            if (run.Count > 1) yield return (CellOf(run), run.ToArray(), start, true);
        }

        static Vector2Int CellOf(List<Vector2> run)
        {
            int i = run.Count / 2;
            return MapChunk.CellAt((run[i - 1] + run[i]) / 2f);
        }

        // ---- The list the game reads first ----

        static void WriteManifest(BigMap map, HashSet<Vector2Int> cells, AreaNames names)
        {
            var manifest = new MapManifest
            {
                cityName = "Ypsi", version = DateTime.UtcNow.ToString("yyyyMMddHHmm"), chunkSize = MapChunk.Size, credits = Credits, streets = names.Streets, zones = names.Zones,
                origin = "29 E Cross St, Ypsilanti", originLatitude = 42.24607, originLongitude = -83.60992,
                cells = cells.OrderBy(c => c.y).ThenBy(c => c.x).SelectMany(c => new[] { c.x, c.y }).ToArray(),
                spots = new[]
                {
                    OnRoad("Water Tower", "Cross St", new Vector2(-1105f, -60f), Vector2.left),
                    new MapManifest.Spot { name = "Depot Town", x = Start.x, z = Start.y, facing = 89.7f },
                    OnRoad("Washtenaw Ave", "Washtenaw Ave", new Vector2(-3300f, 700f), Vector2.right),
                    OnRoad("Ecorse Rd", "Ecorse Rd", new Vector2(1900f, -1190f), Vector2.right),
                    BesideLake(),
                    OnRoad("South Huron St", "Huron St S", new Vector2(-600f, -2500f), Vector2.up),
                    OnRoad("South Side", "Harriet", new Vector2(-1000f, -1440f), Vector2.right),
                    OnRoad("West Willow", "Tyler", new Vector2(3440f, -1580f), Vector2.right),
                    OnRoad("Sycamore Meadows", "Macarthur", new Vector2(2040f, 2560f), Vector2.right),
                    OnRunway(),
                    OnRoad("Carpenter & Washtenaw", "Washtenaw Ave", new Vector2(-5700f, 850f), Vector2.left),
                },
            };
            foreach (MapManifest.Spot s in manifest.spots) s.y = map.Surface(new Vector2(s.x, s.z));
            File.WriteAllText(Folder + "manifest.json", JsonUtility.ToJson(manifest));
            foreach (MapManifest.Spot s in manifest.spots) Debug.Log($"[Slice] {s.name}: {s.x:F0}, {s.z:F0} facing {s.facing:F0}, chunk {MapChunk.CellAt(new Vector2(s.x, s.z))}");

            MapManifest.Spot OnRoad(string name, string road, Vector2 near, Vector2 heading)
            {
                new RoadList(map.roads).TryFindNearest(near, r => r.name.StartsWith(road), out CityRoads.Road found, out Vector2 spot, out Vector2 along);
                if (found == null) throw new Exception("No road called " + road);
                if (Vector2.Dot(along, heading) < 0f) along = -along;
                spot += new Vector2(along.y, -along.x) * (found.width / 4f); // the right-hand lane
                return new MapManifest.Spot { name = name, x = spot.x, z = spot.y, facing = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg };
            }

            // On the long runway, a little way in, facing the other end.
            MapManifest.Spot OnRunway()
            {
                Airfield.Line runway = map.airfield.flat.OrderByDescending(l => Vector2.Distance(l.points[0], l.points[^1])).First();
                Vector2 from = runway.points[0], along = (runway.points[^1] - from).normalized, at = from + along * 700f + new Vector2(along.y, -along.x) * 6f;
                return new MapManifest.Spot { name = "Willow Run Airport", x = at.x, z = at.y, facing = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg };
            }

            // The spot on a road by the shore with the most open water beside it.
            MapManifest.Spot BesideLake()
            {
                RawMap.Area lake = map.raw.water.First(w => w.name == "Ford Lake");
                (float score, Vector2 at, string road) best = (0f, default, "");
                foreach (CityRoads.Road r in map.roads.Where(r => lake.Bounds.Overlaps(RawMap.Around(r.points)) && r.roadClass is >= 3 and <= 7 && r.name != ""))
                    foreach (var s in BigMap.Along(r.points, 25f))
                    {
                        if (map.bridges.Any(b => b.IsNear(s.at, 60f))) continue;
                        int open = Enumerable.Range(0, 48).Count(k => map.ground.InWater(s.at + (Vector2)(Quaternion.Euler(0f, 0f, k * 45f) * Vector2.right) * (25f + k / 8 * 35f)));
                        if (open > best.score) best = (open, s.at, r.name);
                    }
                Vector2 toLake = (Vector2)Enumerable.Range(0, 16).Select(k => (Vector2)(Quaternion.Euler(0f, 0f, k * 22.5f) * Vector2.right)).OrderByDescending(d => Enumerable.Range(1, 8).Count(n => map.ground.InWater(best.at + d * n * 30f))).First();
                Debug.Log($"[Slice] Ford Lake spot is on {best.road}");
                return OnRoad("Ford Lake", best.road, best.at, toLake);
            }
        }

        /// <summary>Where the car starts in the scene.</summary>
        static readonly Vector2 Start = new(0.018f, -15.437f);

        class RoadList
        {
            readonly CityRoads city;
            public RoadList(CityRoads.Road[] roads) { city = ScriptableObject.CreateInstance<CityRoads>(); city.roads = roads; }
            public bool TryFindNearest(Vector2 from, Predicate<CityRoads.Road> filter, out CityRoads.Road road, out Vector2 spot, out Vector2 direction) => city.TryFindNearest(from, filter, out road, out spot, out direction);
        }

        // The middle of the map as plain data files. The tests check the chunks against these.
        static void SaveOldMap(BigMap map, WalkImporter walks, CityBuildings.Building[] buildings, List<CityScenery.Spot> scenery)
        {
            var roadFile = ScriptableObject.CreateInstance<CityRoads>();
            roadFile.roads = map.roads.Take(map.oldRoads).ToArray();
            roadFile.cityName = "Ypsi";
            MapFiles.Save(roadFile, MapFiles.Folder + "YpsiRoads.asset");
            var buildingFile = ScriptableObject.CreateInstance<CityBuildings>();
            buildingFile.buildings = buildings;
            buildingFile.cityName = "Ypsi";
            MapFiles.Save(buildingFile, MapFiles.Folder + "YpsiBuildings.asset");
            var walkFile = ScriptableObject.CreateInstance<CityWalks>();
            walkFile.sidewalks = walks.sidewalks.Where(w => w.old).Select(w => w.walk).ToArray();
            walkFile.crosswalks = walks.crosswalks.Where(w => w.old).Select(w => w.walk).ToArray();
            walkFile.cityName = "Ypsi";
            MapFiles.Save(walkFile, MapFiles.Folder + "YpsiWalks.asset");
            var sceneryFile = ScriptableObject.CreateInstance<CityScenery>();
            sceneryFile.spots = scenery.Where(s => GroundHeights.Away(new Vector2(s.position.x, s.position.z)) < 60f).ToArray();
            sceneryFile.cityName = "Ypsi";
            MapFiles.Save(sceneryFile, MapFiles.Folder + "YpsiScenery.asset");
            AssetDatabase.SaveAssets();
        }
    }
}
