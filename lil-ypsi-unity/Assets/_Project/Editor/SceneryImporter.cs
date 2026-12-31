using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Plant Trees And Streetlights. Puts them beside the streets that have a sidewalk,
    /// clear of roads, sidewalks, crosswalks, buildings, front doors, bridges and the river, and rebuilds
    /// the YpsiScenery prefab. Run it after the roads, sidewalks and buildings.
    /// </summary>
    public static class SceneryImporter
    {
        const string DataPath = MapFiles.Folder + "YpsiScenery.asset", PrefabPath = "Assets/_Project/Prefabs/YpsiScenery.prefab";
        const float TreeGap = 13f, LampGap = 34f, FromRoad = 0.9f, Farthest = 7f, NearSidewalk = 5f;

        [MenuItem("Lil Ypsi/Plant Trees And Streetlights")]
        public static void Import()
        {
            var city = ScriptableObject.CreateInstance<CityScenery>();
            city.cityName = "Ypsi";
            city.spots = Places();
            int trees = city.spots.Count(s => s.kind < SceneryModels.Trees), count = city.spots.Length;
            MapFiles.Save(city, DataPath);
            AssetDatabase.SaveAssets();
            SavePrefab(AssetDatabase.LoadAssetAtPath<CityScenery>(DataPath), "YpsiScenery", PrefabPath);
            Debug.Log($"[Scenery] {trees} trees, {count - trees} streetlights");
        }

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

        static CityScenery.Spot[] Places()
        {
            var ground = new GroundHeights();
            CityRoads.Road[] roads = RoadImporter.ReadRoads();
            var walks = AssetDatabase.LoadAssetAtPath<CityWalks>(MapFiles.Folder + "YpsiWalks.asset");
            CityBuildings.Building[] buildings = AssetDatabase.LoadAssetAtPath<CityBuildings>(MapFiles.Folder + "YpsiBuildings.asset").buildings;
            var road = new RoadFinder(roads);
            var walk = new RoadFinder(walks.sidewalks.Select(w => new CityRoads.Road { points = w.points, width = w.width }));
            var crossing = new RoadFinder(walks.crosswalks.Select(w => new CityRoads.Road { points = w.points, width = w.width }));
            var owner = new Dictionary<CityRoads.Road, CityBuildings.Building>();
            foreach (CityBuildings.Building b in buildings) owner[new CityRoads.Road { points = b.outline.Append(b.outline[0]).ToArray() }] = b;
            var wall = new RoadFinder(owner.Keys);
            var door = new RoadFinder(buildings.Select(FrontPath));

            var spots = new List<CityScenery.Spot>();
            var taken = new Dictionary<(int, int), List<(Vector2 at, float room)>>();
            // Lamps first, trees fill in between.
            for (int r = 0; r < roads.Length; r++) Along(r, LampGap, true);
            for (int r = 0; r < roads.Length; r++) Along(r, TreeGap, false);
            return spots.ToArray();

            void Along(int index, float gap, bool lamps)
            {
                CityRoads.Road line = roads[index];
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
                            else PlaceTree(middle, outward, line.width / 2f, index * 977 + number * 2 + (side + 1) / 2);
                        }
                    travelled += length;
                }
            }

            void PlaceLamp(Vector2 middle, Vector2 outward, float half)
            {
                for (float d = half + FromRoad * 0.6f; d < half + 3.5f; d += 0.3f)
                {
                    Vector2 p = middle + outward * d;
                    if (!Clear(p, 0.45f, 0.25f, 0.5f, 1.5f)) continue;
                    bool shops = wall.Near(p).Any(w => !owner[w.road].isHome && Vector2.Distance(w.Nearest(p), p) < 22f);
                    Add(shops ? SceneryModels.TownLamp : SceneryModels.StreetLamp, p, Mathf.Atan2(-outward.x, -outward.y) * Mathf.Rad2Deg, 1f, 1.2f);
                    return;
                }
            }

            void PlaceTree(Vector2 middle, Vector2 outward, float half, int seed)
            {
                float roll = Noise.Random(seed, 1, 77);
                if (roll < 0.12f) return; // a few gaps look more natural
                for (float d = half + FromRoad; d < half + Farthest; d += 0.4f)
                {
                    Vector2 p = middle + outward * d;
                    // Big trees need room. Beside shops and in tight spots, a small one.
                    foreach (bool small in new[] { false, true })
                    {
                        if (!Clear(p, FromRoad, 0.35f, small ? 1.7f : 3.1f, 2.5f)) continue;
                        int kind = small ? SceneryModels.SmallTree : roll < 0.42f ? 0 : roll < 0.68f ? 1 : roll < 0.93f ? 2 : 4;
                        Add(kind, p, Noise.Random(seed, 2, 77) * 360f, 0.85f + 0.35f * Noise.Random(seed, 3, 77), small ? 3.5f : 5f);
                        return;
                    }
                }
            }

            bool Clear(Vector2 p, float fromRoad, float fromWalk, float fromWall, float fromDoor)
            {
                if (road.EdgeDistance(p) < fromRoad) return false;
                float path = walk.EdgeDistance(p);
                if (path < fromWalk || path > NearSidewalk) return false;
                if (crossing.EdgeDistance(p) < 1.5f || door.EdgeDistance(p) < fromDoor - 1f) return false;
                if (DinerMaker.NeedsRoom(p) || LandmarkImporter.Landmarks.Any(l => Vector2.Distance(l.at, p) < l.room)) return false;
                if (ground.Road(p) < GroundHeights.WaterLevel + 2f || ground.Bridges.Any(b => b.IsNear(p, 5f, out _))) return false;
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
