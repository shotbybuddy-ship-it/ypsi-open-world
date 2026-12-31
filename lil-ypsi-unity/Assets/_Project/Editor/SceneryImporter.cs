using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Plants trees and streetlights beside the streets, clear of roads, sidewalks, crosswalks, buildings,
    /// front doors, bridges and water. Outside the web game's map there are also trees in woods, parks and
    /// back yards. Woods and parks are real places; where each tree stands is made up.
    /// </summary>
    public static class SceneryImporter
    {
        const float TreeGap = 13f, LampGap = 34f, Farthest = 7f, NearSidewalk = 5f;
        // Metres from the curb to the middle of the trunk or pole.
        const float TreeFromRoad = 1.8f, LampFromRoad = 0.9f;

        public static void SavePrefab(CityScenery scenery, string name, string path)
        {
            var root = new GameObject(name);
            var fields = new SerializedObject(root.AddComponent<SceneryDrawer>());
            fields.FindProperty("scenery").objectReferenceValue = scenery;
            fields.FindProperty("catalog").objectReferenceValue = SceneryModels.Make();
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        internal static List<CityScenery.Spot> Places(BigMap map, WalkImporter walks, CityBuildings.Building[] buildings, HashSet<Vector2Int> cells)
        {
            GroundHeights ground = map.ground;
            CityRoads.Road[] roads = map.roads;
            RoadFinder road = map.finder;
            var walk = new RoadFinder(walks.sidewalks.Select(w => new CityRoads.Road { points = w.walk.points, width = w.walk.width }));
            var crossing = new RoadFinder(walks.crosswalks.Select(w => new CityRoads.Road { points = w.walk.points, width = w.walk.width }));
            var owner = new Dictionary<CityRoads.Road, CityBuildings.Building>();
            foreach (CityBuildings.Building b in buildings) owner[new CityRoads.Road { points = b.outline.Append(b.outline[0]).ToArray() }] = b;
            var wall = new RoadFinder(owner.Keys);
            var door = new RoadFinder(buildings.Select(FrontPath));

            var spots = new List<CityScenery.Spot>();
            var taken = new Dictionary<(int, int), List<(Vector2 at, float room)>>();
            // Lamps first, trees fill in between.
            for (int r = 0; r < roads.Length; r++) Along(r, LampGap, true);
            for (int r = 0; r < roads.Length; r++) Along(r, TreeGap, false);
            Woods();
            Parks();
            Yards();
            return spots;

            void Along(int index, float gap, bool lamps)
            {
                CityRoads.Road line = roads[index];
                if (map.IsFreeway(line)) return;
                bool old = index < map.oldRoads;
                float next = gap * 0.4f, travelled = 0f;
                int number = 0;
                for (int i = 1; i < line.points.Length; i++)
                {
                    Vector2 a = line.points[i - 1], b = line.points[i], along = (b - a).normalized;
                    float length = Vector2.Distance(a, b);
                    for (; next < travelled + length; next += gap, number++)
                        foreach (int side in new[] { -1, 1 })
                        {
                            // Lamps swap sides as they go down the street.
                            if (lamps && (number % 2 == 0) != (side < 0)) continue;
                            float shift = lamps ? 0f : (Noise.Random(index, number, side + 5) - 0.5f) * 4f;
                            Vector2 middle = a + along * (next - travelled + shift), outward = new Vector2(along.y, -along.x) * side;
                            if (lamps) PlaceLamp(middle, outward, line.width / 2f);
                            else PlaceTree(middle, outward, line.width / 2f, index * 977 + number * 2 + (side + 1) / 2, old);
                        }
                    travelled += length;
                }
            }

            void PlaceLamp(Vector2 middle, Vector2 outward, float half)
            {
                for (float d = half + LampFromRoad; d < half + 4.5f; d += 0.3f)
                {
                    Vector2 p = middle + outward * d;
                    if (!Clear(p, LampFromRoad - 0.01f, 0.25f, 0.5f, 1.5f)) continue;
                    bool shops = wall.Near(p).Any(w => !owner[w.road].isHome && Vector2.Distance(w.Nearest(p), p) < 22f);
                    Add(shops ? SceneryModels.TownLamp : SceneryModels.StreetLamp, p, Mathf.Atan2(-outward.x, -outward.y) * Mathf.Rad2Deg, 1f, 1.2f);
                    return;
                }
            }

            void PlaceTree(Vector2 middle, Vector2 outward, float half, int seed, bool old)
            {
                float roll = Noise.Random(seed, 1, 77);
                if (roll < 0.12f) return; // a few gaps look more natural
                // Out in the township many streets have no sidewalk. Trees stand further back there, and fewer.
                Vector2 nearby = middle + outward * (half + 4f);
                if (!old && walk.EdgeDistance(nearby) > NearSidewalk)
                {
                    if (roll > 0.5f) return;
                    Vector2 back = middle + outward * (half + 5f + 6f * Noise.Random(seed, 4, 77));
                    if (Clear(back, 3f, 0.35f, 3.1f, 2.5f, false)) Tree(back, seed, 5f);
                    return;
                }
                for (float d = half + TreeFromRoad; d < half + Farthest; d += 0.4f)
                {
                    Vector2 p = middle + outward * d;
                    // Big trees need room. Beside shops and in tight spots, a small one.
                    foreach (bool small in new[] { false, true })
                    {
                        if (!Clear(p, TreeFromRoad - 0.01f, 0.35f, small ? 1.7f : 3.1f, 2.5f)) continue;
                        int kind = small ? SceneryModels.SmallTree : roll < 0.42f ? 0 : roll < 0.68f ? 1 : roll < 0.93f ? 2 : 4;
                        Add(kind, p, Noise.Random(seed, 2, 77) * 360f, 0.85f + 0.35f * Noise.Random(seed, 3, 77), small ? 3.5f : 5f);
                        return;
                    }
                }
            }

            void Tree(Vector2 p, int seed, float room)
            {
                float roll = Noise.Random(seed, 5, 77);
                Add(roll < 0.35f ? 0 : roll < 0.62f ? 1 : roll < 0.9f ? 2 : 4, p, Noise.Random(seed, 2, 77) * 360f, 0.85f + 0.4f * Noise.Random(seed, 3, 77), room);
            }

            void Scatter(RawMap.Area area, float gap, float share)
            {
                Rect box = area.Bounds;
                for (int x = Mathf.CeilToInt(box.xMin / gap); x <= box.xMax / gap; x++)
                    for (int y = Mathf.CeilToInt(box.yMin / gap); y <= box.yMax / gap; y++)
                    {
                        if (Noise.Random(x, y, 31) > share) continue;
                        Vector2 p = new Vector2(x + Noise.Random(x, y, 32) * 0.8f - 0.4f, y + Noise.Random(x, y, 33) * 0.8f - 0.4f) * gap;
                        if (GroundHeights.Away(p) < 60f || !cells.Contains(LilYpsi.Streaming.MapChunk.CellAt(p)) || !area.Contains(p) || !Clear(p, 3f, 1.2f, 3.1f, 2.5f, false)) continue;
                        Tree(p, x * 7919 + y, 6f);
                    }
            }

            void Woods()
            {
                foreach (RawMap.Area wood in map.raw.woods) Scatter(wood, 14f, 0.92f);
            }

            void Parks()
            {
                foreach (RawMap.Area park in map.raw.parks) Scatter(park, 27f, 0.45f);
            }

            // Some homes have a tree behind them.
            void Yards()
            {
                foreach (CityBuildings.Building b in buildings)
                {
                    int seed = Mathf.RoundToInt(b.outline[0].x * 3f) * 131 + Mathf.RoundToInt(b.outline[0].y * 5f);
                    if (!b.isHome || GroundHeights.Away(b.outline[0]) < 60f || Noise.Random(seed, 6, 77) > 0.5f) continue;
                    Vector2 a = b.outline[b.frontWall], c = b.outline[(b.frontWall + 1) % b.outline.Length], along = (c - a).normalized, inward = new(along.y, -along.x);
                    Vector2 p = (a + c) / 2f + inward * (17f + 8f * Noise.Random(seed, 7, 77)) + along * (12f * (Noise.Random(seed, 8, 77) - 0.5f));
                    if (Clear(p, 4f, 1f, 3.1f, 2.5f, false)) Tree(p, seed, 5f);
                }
            }

            bool Clear(Vector2 p, float fromRoad, float fromWalk, float fromWall, float fromDoor, bool besideWalk = true)
            {
                if (road.EdgeDistance(p) < fromRoad) return false;
                if (map.airfield.IsNear(p, 12f)) return false;
                float path = walk.EdgeDistance(p);
                if (path < fromWalk || besideWalk && path > NearSidewalk) return false;
                if (crossing.EdgeDistance(p) < 1.5f || door.EdgeDistance(p) < fromDoor - 1f) return false;
                if (DinerMaker.NeedsRoom(p) || LandmarkImporter.Landmarks.Any(l => Vector2.Distance(l.at, p) < l.room)) return false;
                if (map.bridges.Any(b => b.IsNear(p, 5f)) || ground.InWater(p)) return false;
                if (GroundHeights.Away(p) <= 0f ? ground.Ground(p) < GroundHeights.WaterLevel + 2f : ground.NearWater(p)) return false;
                foreach (RoadFinder.Piece w in wall.Near(p))
                {
                    CityBuildings.Building b = owner[w.road];
                    if (Vector2.Distance(w.Nearest(p), p) < fromWall || b.Contains(p) || UnderRoof(b, p)) return false;
                }
                return true;
            }

            void Add(int kind, Vector2 p, float turn, float size, float room)
            {
                var square = (Mathf.FloorToInt(p.x / 10f), Mathf.FloorToInt(p.y / 10f));
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        if (taken.TryGetValue((square.Item1 + x, square.Item2 + y), out var near))
                            foreach ((Vector2 at, float other) in near)
                                if (Vector2.Distance(at, p) < Mathf.Max(1.5f, (room + other) / 2f)) return;
                if (!taken.TryGetValue(square, out var list)) taken[square] = list = new();
                list.Add((p, room));
                spots.Add(new CityScenery.Spot { kind = kind, position = new Vector3(p.x, ground.Ground(p), p.y), turn = turn, size = size });
            }
        }

        // A pitched roof can reach out past the walls.
        static bool UnderRoof(CityBuildings.Building b, Vector2 p)
        {
            const float gap = 0.5f + BuildingMeshBuilder.Overhang;
            var roof = new RoofPlan(b);
            Vector2 from = p - roof.centre, across = new(roof.ridge.y, -roof.ridge.x);
            return roof.pitched && Mathf.Abs(Vector2.Dot(from, roof.ridge)) < roof.halfLength + gap && Mathf.Abs(Vector2.Dot(from, across)) < roof.halfSpan + gap;
        }

        // From the front door straight out, so nothing stands in the way.
        static CityRoads.Road FrontPath(CityBuildings.Building b)
        {
            Vector2 a = b.outline[b.frontWall], c = b.outline[(b.frontWall + 1) % b.outline.Length], along = (c - a).normalized, middle = (a + c) / 2f;
            return new CityRoads.Road { points = new[] { middle, middle + new Vector2(-along.y, along.x) * 8f }, width = 2f };
        }
    }
}
