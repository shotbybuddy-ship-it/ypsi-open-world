using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Paint = LilYpsi.EditorTools.LandmarkSheet.Paint;
using Piece = LilYpsi.EditorTools.BusStopMaker.Piece;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Place The Crime Spots. Picks houses to rob, fences, cut-off places and a free lot for
    /// the YPD yard beside S Huron St, and builds the yard and the police car. It only reads the finished map.
    /// Houses are saved with a neighborhood and a difficulty only, never an address. After it, run Make The
    /// City Map (for the shield) and Build The Menus And Minimap.
    /// </summary>
    public static class CrimeMaker
    {
        public const string SpotsPath = MapFiles.Folder + "YpsiCrimeSpots.asset", YardPath = "Assets/_Project/Prefabs/YpsiJail.prefab", CarPath = "Assets/_Project/Prefabs/PoliceCar.prefab";
        const string YardMeshes = MapFiles.Folder + "YpsiJailMeshes.asset", CarMeshes = "Assets/_Project/Data/Cars/PoliceCarMeshes.asset", LightMeshes = "Assets/_Project/Data/CrimeLights.asset", Materials = "Assets/_Project/Materials/";

        // How hard each area is was made up for the game.
        static readonly (string area, Toughness how, Vector2 middle, float reach)[] Areas =
        {
            ("South Side", Toughness.Easy, new(-1000f, -1440f), 420f), ("West Willow", Toughness.Easy, new(3380f, -1640f), 600f), ("Gault Village", Toughness.Easy, new(1782f, -2140f), 500f), ("Eastlawn", Toughness.Easy, new(1806f, -1163f), 420f),
            ("Historic East Side", Toughness.Medium, new(348f, 48f), 330f), ("Prospect Park", Toughness.Medium, new(809f, 459f), 340f), ("Oakbrook", Toughness.Medium, new(1196f, 2391f), 420f), ("Westlawn", Toughness.Medium, new(-3757f, 59f), 420f),
            ("Normal Park", Toughness.Tough, new(-1720f, -300f), 450f), ("College Heights", Toughness.Tough, new(-2300f, 420f), 500f), ("Riverside", Toughness.Tough, new(-575f, 214f), 300f), ("Ford Lake", Toughness.Tough, new(3300f, -4600f), 1500f),
        };
        const int Each = 3;
        const float Apart = 120f;

        [MenuItem("Lil Ypsi/Place The Crime Spots")]
        public static void Make()
        {
            var map = new BusStopMaker.Chunks();
            var spots = ScriptableObject.CreateInstance<CrimeSpots>();
            spots.jail = FindLot(map, out float floor);
            var taken = new List<Vector2> { Flat(spots.jail.middle) };
            spots.houses = Areas.SelectMany(a => FindHouses(map, a, taken)).ToArray();
            spots.fences = new[] { FindStop(map, "Shady Fence", new(930f, -300f)), FindStop(map, "Shady Fence", new(-1650f, -700f)) };
            spots.cutOffs = new[] { FindStop(map, "Back-Alley Cut-Off", new(1450f, -1350f)), FindStop(map, "Back-Alley Cut-Off", new(-1950f, 750f)) };
            BuildYard(spots, floor);
            MapFiles.Save(spots, SpotsPath);
            MakeCar();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Crime] {spots.houses.Length} houses, jail at {spots.jail.middle} facing {spots.jail.facing:F0}");
        }

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        internal class Around
        {
            public readonly BusStopMaker.Chunks map;
            public readonly Piece[] roads, walks;
            public readonly CityBuildings.Building[] buildings;
            public readonly Vector2[] trees;

            public Around(BusStopMaker.Chunks map, Vector2 middle, int reach)
            {
                this.map = map;
                MapChunk[] all = map.Around(middle, reach).ToArray();
                roads = all.SelectMany(c => c.roads.Concat(c.runways)).SelectMany(BusStopMaker.Pieces).ToArray();
                walks = all.SelectMany(c => c.sidewalks).SelectMany(BusStopMaker.Pieces).ToArray();
                buildings = all.SelectMany(c => c.buildings).ToArray();
                trees = all.SelectMany(c => c.scenery).Select(s => new Vector2(s.position.x, s.position.z)).ToArray();
            }

            Around(Around all, Vector2 at, float within)
            {
                bool Close(Piece p) => BusStopMaker.Away(p, at) < within + p.width;
                map = all.map;
                roads = all.roads.Where(Close).ToArray();
                walks = all.walks.Where(Close).ToArray();
                buildings = all.buildings.Where(b => b.outline.Any(o => Vector2.Distance(o, at) < within + 40f)).ToArray();
                trees = all.trees.Where(t => Vector2.Distance(t, at) < within).ToArray();
            }

            /// <summary>Only what is close to a spot, to look at it often.</summary>
            public Around Only(Vector2 at, float within) => new(this, at, within);

            public string Street(Piece p) => map.manifest.streets[p.street];
            public bool OnRoad(Vector2 p, float room) => roads.Any(r => BusStopMaker.Away(r, p) < r.width / 2f + room);
            public bool NearTree(Vector2 p, float room) => trees.Any(t => Vector2.Distance(t, p) < room);
            public bool Special(Vector2 p) => DinerMaker.NeedsRoom(p) || LandmarkImporter.Landmarks.Any(l => Vector2.Distance(l.at, p) < l.room + 4f);
            public bool Dry(Vector2 p) => map.At(p) is MapChunk c && !c.WaterAt(p, out _) && !c.bridges.Any(b => b.IsNear(p, 3f));

            public bool NearWall(Vector2 p, float room) => buildings.Any(b =>
            {
                Vector2[] o = b.outline;
                if (Vector2.Distance(o[0], p) > 150f) return false;
                return BusStopMaker.Inside(o, p) || Enumerable.Range(0, o.Length).Any(i => BusStopMaker.Away(new Piece { a = o[i], b = o[(i + 1) % o.Length] }, p) < room);
            });
        }

        // ---- Houses ----

        static IEnumerable<CrimeSpots.House> FindHouses(BusStopMaker.Chunks map, (string area, Toughness how, Vector2 middle, float reach) a, List<Vector2> taken)
        {
            var around = new Around(map, a.middle, Mathf.CeilToInt(a.reach / MapChunk.Size));
            int found = 0;
            foreach (CityBuildings.Building b in around.buildings.Where(b => b.isHome).OrderBy(b => Noise.Random(Mathf.RoundToInt(b.outline[0].x * 2f), Mathf.RoundToInt(b.outline[0].y * 2f), 97)))
            {
                float size = Mathf.Abs(Polygon.ClockwiseArea(b.outline.ToList().ToArray()));
                if (size < 70f || size > 380f || b.frontWall < 0 || b.frontWall >= b.outline.Length) continue;
                Vector2 p = b.outline[b.frontWall], q = b.outline[(b.frontWall + 1) % b.outline.Length], along = (q - p).normalized, outward = new(-along.y, along.x), door = (p + q) / 2f + outward * 1.7f;
                if (Vector2.Distance(p, q) < 4f || Vector2.Distance(door, a.middle) > a.reach || taken.Any(t => Vector2.Distance(t, door) < Apart)) continue;
                if (around.OnRoad(door, 2f) || !around.OnRoad(door + outward * 6f, 12f) || around.NearTree(door, 1.6f) || around.NearTree(door + outward * 3f, 1.2f) || around.Special(door) || !around.Dry(door)) continue;
                if (around.NearWall(door, 1.2f) || around.NearWall(door + outward * 4f, 1.5f)) continue;
                taken.Add(door);
                yield return new CrimeSpots.House { area = a.area, toughness = a.how, door = new Vector3(door.x, map.At(door).Ground(door), door.y) };
                if (++found == Each) yield break;
            }
            throw new Exception($"Only {found} houses in {a.area}");
        }

        // ---- Fences and cut-off places: a quiet street with room for a table beside it ----

        static CrimeSpots.Stop FindStop(BusStopMaker.Chunks map, string name, Vector2 near)
        {
            var around = new Around(map, near, 2);
            (float score, CrimeSpots.Stop stop) best = (float.MaxValue, default);
            foreach (Piece road in around.roads)
            {
                string street = around.Street(road);
                float length = Vector2.Distance(road.a, road.b);
                if (street == "" || street.StartsWith("Ramp") || street.Contains("-") || road.bridge >= 0 || road.width is < 5.5f or > 10f || length < 1f) continue;
                for (float s = 0f; s < length; s += 5f)
                    foreach (int side in new[] { 1, -1 })
                    {
                        Vector2 along = (road.b - road.a) / length * side, right = new(along.y, -along.x), p = Vector2.Lerp(road.a, road.b, s / length), curb = p + right * (road.width / 2f + 3.2f), lane = p + right * (road.width / 4f);
                        float score = Vector2.Distance(p, near);
                        if (score >= best.score || around.roads.Any(r => r.street != road.street && BusStopMaker.Away(r, p) < r.width / 2f + 14f)) continue;
                        if (around.OnRoad(curb, 1.4f) || around.NearTree(curb, 2.6f) || around.NearWall(curb, 2.6f) || around.Special(curb) || !around.Dry(curb) || !around.Dry(lane)) continue;
                        if (around.walks.Any(w => BusStopMaker.Away(w, curb) < w.width / 2f + 1.3f)) continue;
                        float ground = map.At(curb).Ground(curb);
                        if (Mathf.Abs(ground - map.At(lane).Surface(lane)) > 0.4f) continue;
                        best = (score, new CrimeSpots.Stop { name = name, road = BusStopMaker.OnRoad(map, lane), curb = new Vector3(curb.x, ground, curb.y), facing = Mathf.Atan2(-right.x, -right.y) * Mathf.Rad2Deg });
                    }
            }
            if (best.score == float.MaxValue) throw new Exception("No room for " + name);
            Debug.Log($"[Crime] {name} at {best.stop.road}, {best.score:F0} m from the wish");
            return best.stop;
        }

        // ---- The YPD yard ----

        static CrimeSpots.Yard FindLot(BusStopMaker.Chunks map, out float floor)
        {
            const float w = JailManager.HalfWide, d = JailManager.HalfDeep;
            var wish = new Vector2(-260f, -640f);
            var around = new Around(map, new(-300f, -1200f), 4);
            (float score, CrimeSpots.Yard yard, float floor) best = (float.MaxValue, null, 0f);
            foreach (Piece road in around.roads.Where(r => around.Street(r) == "Huron St" && r.bridge < 0 && r.a.y < -570f && r.b.y < -570f && r.a.y > -2050f))
            {
                float length = Vector2.Distance(road.a, road.b);
                if (length < 0.5f) continue;
                for (float s = 0f; s < length; s += 4f)
                    foreach (int side in new[] { 1, -1 })
                    {
                        // Cars drive on the right, so along goes that way beside the lot.
                        Vector2 along = (road.b - road.a) / length * side, right = new(along.y, -along.x), p = Vector2.Lerp(road.a, road.b, s / length);
                        for (float back = 4f; back <= 16f; back += 3f)
                        {
                            float score = Vector2.Distance(p, wish) + back * 2f;
                            if (score >= best.score) break;
                            Vector2 middle = p + right * (road.width / 2f + back + d);
                            if (!Free(middle, along, right, p, out float low, out float high)) continue;
                            Vector2 lane = p + right * Mathf.Max(road.width / 2f - 1.3f, road.width / 4f);
                            best = (score, new CrimeSpots.Yard
                            {
                                middle = new Vector3(middle.x, high + 0.08f, middle.y), facing = Mathf.Atan2(-right.x, -right.y) * Mathf.Rad2Deg,
                                car = BusStopMaker.OnRoad(map, lane), carFacing = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg,
                            }, low);
                        }
                    }
            }
            if (best.yard == null) throw new Exception("No free lot on S Huron St");
            Debug.Log($"[Crime] Yard {best.yard.middle}, {best.score:F0} from the wish, floor {best.yard.middle.y - best.floor:F2} m over the lowest ground, car {best.yard.car}");
            floor = best.floor;
            return best.yard;

            bool Free(Vector2 middle, Vector2 along, Vector2 right, Vector2 p, out float low, out float high)
            {
                (low, high) = (float.MaxValue, float.MinValue);
                if (around.roads.Any(r => around.Street(r) != "Huron St" && BusStopMaker.Away(r, p) < r.width / 2f + 9f)) return false;
                // The lot, and a few metres behind it to land on.
                for (float z = -d; z <= d + 4f; z += 2.5f)
                    for (float x = -w; x <= w + 0.1f; x += 3f)
                    {
                        Vector2 q = middle + along * x + right * z;
                        if (z <= d && around.walks.Any(s => BusStopMaker.Away(s, q) < s.width / 2f + 1.6f)) return false;
                        if (around.OnRoad(q, 1f) || around.NearTree(q, 2.4f) || around.Special(q) || !around.Dry(q) || around.NearWall(q, 1.6f)) return false;
                        if (z > d) continue;
                        float g = map.At(q).Ground(q);
                        (low, high) = (Mathf.Min(low, g), Mathf.Max(high, g));
                    }
                return high - low < 1.3f;
            }
        }

        /// <summary>Only the looks of the yard and the tables. Everything stays exactly where it is, and so do the walls you can bump into.</summary>
        [MenuItem("Lil Ypsi/Rebuild The YPD Yard")]
        public static void RebuildYard()
        {
            var spots = AssetDatabase.LoadAssetAtPath<CrimeSpots>(SpotsPath);
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(YardPath).transform.Find("YPD yard").GetComponent<BoxCollider>(); // the first one is the floor
            BuildYard(spots, spots.jail.middle.y + 0.5f - old.size.y);
            AssetDatabase.SaveAssets();
            Debug.Log("[Crime] Yard rebuilt at " + spots.jail.middle);
        }

        static void BuildYard(CrimeSpots spots, float floor)
        {
            const float w = JailManager.HalfWide, d = JailManager.HalfDeep, front = d - JailManager.Building, high = 3.7f, low = 2.1f, gap = 1.6f;
            var root = new GameObject("YpsiJail") { isStatic = true, layer = ChunkStreamer.Layer };
            var lot = new GameObject("YPD yard") { isStatic = true, layer = ChunkStreamer.Layer };
            lot.transform.SetParent(root.transform);
            lot.transform.SetPositionAndRotation(spots.jail.middle, Quaternion.Euler(0f, spots.jail.facing, 0f));
            float deep = spots.jail.middle.y - floor + 0.5f;

            var shape = new SolidShape();
            Colour(Paint.Gray);
            Solid(new(0f, -deep / 2f, 0f), new(w * 2f, deep, d * 2f));
            // The building at the street. Steps lead down in front.
            Colour(Paint.Gray);
            Solid(new(0f, 1.9f, (front + d) / 2f - 0.2f), new(w * 2f, 3.8f, JailManager.Building - 0.4f));
            Colour(Paint.Navy);
            shape.Box(new(0f, 3.95f, (front + d) / 2f - 0.2f), new(w * 2f + 0.3f, 0.35f, JailManager.Building));
            shape.Box(new(0f, 1f, d - 0.38f), new(w * 2f + 0.02f, 0.3f, 0.08f));
            Colour(Paint.DarkGray);
            shape.Box(new(0f, 1.15f, d - 0.37f), new(2f, 2.3f, 0.1f)); // the door
            foreach (float x in new[] { -8.5f, -5f, 5f, 8.5f }) shape.Box(new(x, 2f, d - 0.37f), new(1.9f, 1.1f, 0.1f));
            shape.Box(new(-6f, 1.1f, front - 0.02f), new(1.3f, 2.2f, 0.08f)); // to the yard
            Dressing();
            Colour(Paint.White);
            SignLetters.Write(shape, "YPD HQ", new(0f, 3.05f, d - 0.36f), 0.85f, 0.14f, Quaternion.Euler(0f, 180f, 0f));
            Colour(Paint.Navy);
            SignLetters.Write(shape, "NO WAY OUT", new(3f, 2.9f, front - 0.04f), 0.45f, 0.07f, Quaternion.identity);

            // Fences: posts and wires to look at, and one solid wall each.
            Fence(new(-w, front), new(-w, -d), high);
            Fence(new(w, front), new(w, -d), high);
            Fence(new(-w, -d), new(JailManager.WayOut - gap, -d), high);
            Fence(new(JailManager.WayOut + gap, -d), new(w, -d), high);
            Fence(new(JailManager.WayOut - gap, -d), new(JailManager.WayOut + gap, -d), low); // somebody never fixed this bit
            Colour(Paint.Brown);
            Solid(new(JailManager.WayOut, 0.4f, -d + 2.75f), new(1.5f, 0.8f, 1.5f));
            Solid(new(JailManager.WayOut, 0.75f, -d + 1.15f), new(1.7f, 1.5f, 1.5f));
            Colour(Paint.DarkGray);
            foreach (float x in new[] { -9f, -5.5f })
            {
                Solid(new(x, 0.42f, -d + 1.2f), new(2.4f, 0.1f, 0.5f));
                foreach (float leg in new[] { -1f, 1f }) shape.Box(new(x + leg, 0.2f, -d + 1.2f), new(0.1f, 0.4f, 0.4f));
            }
            Colour(Paint.Yellow); // a court on the floor
            foreach (float z in new[] { -7.6f, 2.2f }) shape.Box(new(-2f, 0.012f, z), new(9f, 0.02f, 0.1f));
            foreach (float x in new[] { -6.5f, 2.5f }) shape.Box(new(x, 0.012f, -2.7f), new(0.1f, 0.02f, 9.8f));
            Mesh yard = shape.ToMesh("YPD yard");
            Look(lot.transform, yard);

            // A table with a sign for each fence and cut-off place.
            var meshes = new List<Mesh> { yard };
            foreach ((CrimeSpots.Stop[] stops, string words, Paint paint) in new[] { (spots.fences, "WE BUY", Paint.Green), (spots.cutOffs, "TOOLS", Paint.Red) })
            {
                shape = new SolidShape();
                Colour(Paint.Brown);
                shape.Box(new(0f, 0.8f, 0f), new(2f, 0.08f, 0.8f));
                shape.Box(new(1.5f, 0.35f, -0.2f), new(0.7f, 0.7f, 0.7f));
                Colour(Paint.DarkGray);
                foreach (float x in new[] { -0.9f, 0.9f }) shape.Box(new(x, 0.4f, 0f), new(0.08f, 0.8f, 0.7f));
                foreach (float x in new[] { -1.1f, 1.1f }) shape.Box(new(x, 1.1f, -0.6f), new(0.08f, 2.2f, 0.08f));
                Colour(paint);
                shape.Box(new(0f, 1.95f, -0.6f), new(2.3f, 0.6f, 0.08f));
                shape.Box(new(-0.4f, 0.94f, 0f), new(0.5f, 0.2f, 0.35f));
                Colour(Paint.White);
                SignLetters.Write(shape, words, new(0f, 1.95f, -0.55f), 0.34f, 0.06f, Quaternion.Euler(0f, 180f, 0f));
                Mesh table = shape.ToMesh(words);
                meshes.Add(table);
                foreach (CrimeSpots.Stop stop in stops)
                {
                    Transform at = Look(root.transform, table).transform;
                    at.SetPositionAndRotation(stop.curb, Quaternion.Euler(0f, stop.facing, 0f));
                    var box = at.gameObject.AddComponent<BoxCollider>();
                    (box.center, box.size) = (new(0f, 0.6f, -0.2f), new(2.3f, 1.2f, 1f));
                }
            }
            MapFiles.SaveMeshes(meshes, YardMeshes);
            PrefabUtility.SaveAsPrefabAsset(root, YardPath);
            Object.DestroyImmediate(root);

            // Brick along the bottom, window frames and bars, a sign board, lamps, and machines on the roof. Nothing here is solid.
            void Dressing()
            {
                float street = d - 0.4f, middle = (front + d) / 2f - 0.2f;
                Colour(Paint.FenceRed);
                foreach ((float from, float to) in new[] { (-w, -1.05f), (1.05f, w) }) shape.Box(new((from + to) / 2f, 0.42f, street), new(to - from, 0.84f, 0.09f));
                foreach (float side in new[] { -w, w }) shape.Box(new(side, 0.42f, middle), new(0.09f, 0.84f, JailManager.Building - 0.42f));
                Colour(Paint.Navy);
                shape.Box(new(0f, 3.05f, street), new(5.4f, 1.15f, 0.07f)); // behind the letters
                shape.Box(new(0f, 2.44f, d - 0.05f), new(2.6f, 0.12f, 0.75f)); // over the door
                Colour(Paint.Metal);
                foreach (float x in new[] { -8.5f, -5f, 5f, 8.5f })
                {
                    foreach (float y in new[] { 1.42f, 2.58f }) shape.Box(new(x, y, d - 0.34f), new(2.06f, 0.08f, 0.14f));
                    foreach (float bar in new[] { -0.98f, -0.6f, -0.2f, 0.2f, 0.6f, 0.98f }) shape.Box(new(x + bar, 2f, d - 0.30f), new(0.035f, 1.16f, 0.035f));
                }
                shape.Box(new(0.7f, 1.1f, d - 0.30f), new(0.05f, 0.3f, 0.06f)); // door handle
                foreach ((float x, float z) in new[] { (-6.5f, 0.5f), (4f, -0.4f) })
                {
                    shape.Box(new(x, 4.55f, middle + z), new(1.7f, 0.85f, 1.2f));
                    shape.Tube(new(x, 4.97f, middle + z), new(x, 5.06f, middle + z), 0.42f, 0.42f, 14);
                }
                shape.Tube(new(9f, 4.1f, middle), new(9f, 7.6f, middle), 0.04f, 0.02f, 6);
                Colour(Paint.WarmWhite);
                foreach (float x in new[] { -1.5f, 1.5f }) shape.Box(new(x, 2.1f, d - 0.31f), new(0.16f, 0.26f, 0.14f));
                foreach (float x in new[] { -8f, 8f }) shape.Box(new(x, 3.3f, front - 0.12f), new(0.5f, 0.14f, 0.2f)); // floodlights
                Colour(Paint.DarkGray); // joints between the slabs of the yard
                for (float x = -w + 4f; x < w - 1f; x += 4f) shape.Box(new(x, 0.004f, (front - d) / 2f), new(0.035f, 0.01f, front + d));
                for (float z = -d + 4f; z < front - 1f; z += 4f) shape.Box(new(0f, 0.004f, z), new(w * 2f, 0.01f, 0.035f));
                Colour(Paint.White); // places for two cruisers beside the building
                for (int i = 0; i < 4; i++) shape.Box(new(w - 0.8f - i * 2.7f, 0.013f, front - 1.6f), new(0.1f, 0.02f, 2.8f));
            }

            void Colour(Paint paint) => shape.colour = LandmarkSheet.At(paint);

            void Solid(Vector3 middle, Vector3 size)
            {
                shape.Box(middle, size);
                Wall(middle, size);
            }

            void Wall(Vector3 middle, Vector3 size)
            {
                var box = lot.AddComponent<BoxCollider>();
                (box.center, box.size) = (middle, size);
            }

            void Fence(Vector2 a, Vector2 b, float tall)
            {
                Vector2 way = (b - a).normalized;
                float length = Vector2.Distance(a, b);
                Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
                Colour(Paint.DarkGray);
                int posts = Mathf.Max(Mathf.RoundToInt(length / 2.4f), 1);
                for (int i = 0; i <= posts; i++) shape.Box(new Vector3(Mathf.Lerp(a.x, b.x, (float)i / posts), tall / 2f, Mathf.Lerp(a.y, b.y, (float)i / posts)), new(0.11f, tall, 0.11f));
                Colour(Paint.Metal);
                Vector3 middle = new((a.x + b.x) / 2f, 0f, (a.y + b.y) / 2f);
                // Chain-link: wires that cross at a slant, from edge to edge.
                const float link = 0.34f;
                foreach (int lean in new[] { -1, 1 })
                    for (float s = -tall + link / 2f; s < length; s += link)
                    {
                        float low = Mathf.Max(0f, -s), top = Mathf.Min(tall, length - s);
                        if (top - low < 0.1f) continue;
                        Vector3 p = Wire(s + low, low), q = Wire(s + top, top);
                        shape.Box((p + q) / 2f, new(0.014f, 0.014f, Vector3.Distance(p, q)), Quaternion.LookRotation(q - p));
                        Vector3 Wire(float along, float y) { float t = lean > 0 ? along : length - along; return new(a.x + way.x * t, y, a.y + way.y * t); }
                    }
                shape.Box(middle + Vector3.up * 0.06f, new(0.05f, 0.05f, length), turn);
                if (tall > 3f) // three rows of barbed wire that lean out
                {
                    Vector3 outward = Vector3.Cross(Vector3.up, new Vector3(way.x, 0f, way.y));
                    if (Vector3.Dot(outward, middle) < 0f) outward = -outward;
                    for (int i = 0; i <= posts; i++)
                    {
                        Vector3 foot = new(Mathf.Lerp(a.x, b.x, (float)i / posts), tall, Mathf.Lerp(a.y, b.y, (float)i / posts));
                        shape.Tube(foot, foot + outward * 0.34f + Vector3.up * 0.42f, 0.025f, 0.02f, 5, false);
                    }
                    for (int row = 1; row <= 3; row++)
                    {
                        Vector3 line = middle + Vector3.up * (tall + 0.14f * row) + outward * (0.113f * row);
                        shape.Box(line, new(0.014f, 0.014f, length), turn);
                        for (float s = 0.2f; s < length; s += 0.4f) shape.Box(line + new Vector3(way.x, 0f, way.y) * (s - length / 2f), new(0.07f, 0.012f, 0.012f), turn * Quaternion.Euler(0f, 0f, 45f));
                    }
                }
                shape.Box(middle + Vector3.up * tall, new(0.07f, 0.07f, length), turn);
                Wall(middle + Vector3.up * (tall / 2f), Mathf.Abs(way.x) > 0.5f ? new(length, tall, 0.12f) : new(0.12f, tall, length));
            }
        }

        static GameObject Look(Transform parent, Mesh mesh)
        {
            var part = new GameObject(mesh.name) { isStatic = true, layer = ChunkStreamer.Layer };
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = LandmarkSheet.Plain;
            return part;
        }

        // ---- The police car: the same car, painted and with a light bar ----

        /// <summary>Only the police car. The spots, the yard and the scene stay as they are.</summary>
        [MenuItem("Lil Ypsi/Rebuild The Police Car")]
        public static void RebuildCar()
        {
            MakeCar();
            AssetDatabase.SaveAssets();
            Debug.Log("[Crime] Police car rebuilt");
        }

        static void MakeCar()
        {
            GameObject car = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/TestCar.prefab");
            car.name = "PoliceCar";
            Object.DestroyImmediate(car.GetComponent<PlayerCarInput>());
            (Transform body, CarModel model) = SedanMaker.Dress(car, SedanMaker.Cruiser);

            // Our own lettering, laid on the doors.
            var shape = new SolidShape { colour = LandmarkSheet.At(Paint.Navy) };
            foreach (int side in new[] { -1, 1 }) SignLetters.Write(shape, "YPD", new(side, 0.115f, 0.06f), 0.23f, 0.044f, Quaternion.Euler(0f, side * -90f, 0f));
            Mesh marks = shape.ToMesh("Police marks");
            marks.vertices = marks.vertices.Select(v => new Vector3(Mathf.Sign(v.x) * (model.SideAt(v.x > 0f ? 1 : -1, v.y, v.z) + (Mathf.Abs(v.x) - 1f) * 0.3f), v.y, v.z)).ToArray();
            marks.RecalculateBounds();
            // The light bar of the model. Red is on the driver's side.
            Mesh bar = model.ToMesh("Light bar", "Bar0", "Bar1"), left = model.ToMesh("Red light", "Bar2"), right = model.ToMesh("Blue light", "Bar3");
            if (left.bounds.center.x > right.bounds.center.x) (left.name, right.name, left, right) = (right.name, left.name, right, left);
            MapFiles.SaveMeshes(new[] { marks, bar, left, right }, CarMeshes);
            SedanMaker.Part(body, marks, LandmarkSheet.Plain);
            SedanMaker.Part(body, bar, SedanMaker.Load("PoliceBar", new Color(0.05f, 0.05f, 0.055f), 0.5f));
            Material redOn = SedanMaker.Load("PoliceRedOn", new Color(1f, 0.1f, 0.08f), 0.8f, new Color(9f, 0.25f, 0.16f)), redOff = SedanMaker.Load("PoliceRedOff", new Color(0.13f, 0.006f, 0.006f), 0.85f);
            Material blueOn = SedanMaker.Load("PoliceBlueOn", new Color(0.15f, 0.3f, 1f), 0.8f, new Color(0.35f, 1.1f, 10f)), blueOff = SedanMaker.Load("PoliceBlueOff", new Color(0.006f, 0.014f, 0.13f), 0.85f);
            Renderer red = SedanMaker.Part(body, left, redOff), blue = SedanMaker.Part(body, right, blueOff);
            CityLight redBeam = SedanMaker.Light(body, "Red glow", new(-0.45f, 1.25f, -0.3f), Quaternion.identity, new Color(1f, 0.05f, 0.03f), 24f, 0f), blueBeam = SedanMaker.Light(body, "Blue glow", new(0.45f, 1.25f, -0.3f), Quaternion.identity, new Color(0.06f, 0.16f, 1f), 24f, 0f);

            AudioSource siren = car.AddComponent<AudioSource>();
            (siren.playOnAwake, siren.spatialBlend, siren.volume, siren.minDistance, siren.maxDistance, siren.rolloffMode, siren.dopplerLevel) = (false, 1f, 0.36f, 10f, SirenReach, AudioRolloffMode.Custom, 0.6f);
            siren.SetCustomCurve(AudioSourceCurveType.CustomRolloff, SirenFade());
            var engine = new SerializedObject(car.GetComponent<CarController>());
            // Its computer driver is tuned to these. PoliceCar.tunes changes the first three with the stars.
            foreach ((string field, float value) in new[] { ("topSpeed", 33f), ("acceleration", 8.5f), ("grip", 1.35f), ("reverseSpeed", 8f), ("reverseAcceleration", 7f), ("brakeStrength", 14f), ("handbrakeStrength", 13f), ("coastSlowdown", 1.5f), ("steerAngleSlow", 32f), ("steerSpeed", 8f), ("cornerLift", 0f) })
                engine.FindProperty(field).floatValue = value;
            engine.ApplyModifiedPropertiesWithoutUndo();
            var fields = new SerializedObject(car.AddComponent<PoliceCar>());
            foreach ((string field, Object value) in new (string, Object)[] { ("red", red), ("blue", blue), ("redOn", redOn), ("redOff", redOff), ("blueOn", blueOn), ("blueOff", blueOff), ("siren", siren), ("redBeam", redBeam), ("blueBeam", blueBeam) }) fields.FindProperty(field).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            PrefabUtility.UnloadPrefabContents(car);
        }

        /// <summary>A siren carries three to four blocks.</summary>
        public const float SirenReach = 340f;

        // Full beside the car, then down quickly and ever more slowly, like a real one, and down to nothing without a step at the
        // end. Unity works it out itself on the web too. 0 to 1 along the reach.
        internal static AnimationCurve SirenFade()
        {
            const float full = 10f, half = 62f;
            var keys = new List<Keyframe>();
            for (int i = 0; i <= 16; i++)
            {
                float part = i / 16f, metres = part * part * SirenReach, tail = 1f - Mathf.SmoothStep(0.45f, 1f, metres / SirenReach);
                keys.Add(new Keyframe(part * part, metres <= full ? 1f : tail / (1f + (metres - full) / half)));
            }
            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            return curve;
        }

        // ---- The scene ----

        /// <summary>Puts the managers, lights and the yard in the open scene. ScreenMaker connects the rest.</summary>
        internal static (CrimeManager crime, WantedManager wanted, PoliceDispatch dispatch, JailManager jail) AddToScene()
        {
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(YardPath));
            var root = new GameObject("Crime");
            Mesh door = Ring("Door light", 1.5f, 4.5f), stop = Ring("Stop light", CrimeManager.StopReach - 1f, 90f);
            MapFiles.SaveMeshes(new[] { door, stop }, LightMeshes);
            var alarm = new GameObject("House alarm").AddComponent<AudioSource>();
            alarm.transform.SetParent(root.transform);
            (alarm.playOnAwake, alarm.spatialBlend, alarm.volume, alarm.minDistance, alarm.maxDistance, alarm.rolloffMode) = (false, 1f, 0.25f, 6f, 130f, AudioRolloffMode.Linear);
            var crime = root.AddComponent<CrimeManager>();
            var wanted = root.AddComponent<WantedManager>();
            var dispatch = root.AddComponent<PoliceDispatch>();
            var jail = root.AddComponent<JailManager>();
            var visits = root.AddComponent<HouseVisits>();
            var spots = AssetDatabase.LoadAssetAtPath<CrimeSpots>(SpotsPath);
            Set(crime, ("city", spots), ("alarm", alarm), ("doorLight", Light(door)), ("stopLight", Light(stop)), ("wanted", wanted), ("dispatch", dispatch), ("jail", jail), ("visits", visits));
            Set(visits, ("crime", crime), ("wanted", wanted));
            var rooms = new SerializedObject(visits);
            HouseInside[] layouts = InteriorMaker.Load();
            SerializedProperty list = rooms.FindProperty("layouts");
            list.arraySize = layouts.Length;
            for (int i = 0; i < layouts.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = layouts[i];
            rooms.ApplyModifiedPropertiesWithoutUndo();
            Set(wanted, ("dispatch", dispatch), ("jail", jail));
            Set(dispatch, ("cruiser", AssetDatabase.LoadAssetAtPath<GameObject>(CarPath).GetComponent<PoliceCar>()), ("wanted", wanted), ("jail", jail));
            Set(jail, ("city", spots), ("crime", crime), ("wanted", wanted), ("dispatch", dispatch));
            return (crime, wanted, dispatch, jail);

            Renderer Light(Mesh mesh)
            {
                var light = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                light.transform.SetParent(root.transform);
                light.GetComponent<MeshFilter>().sharedMesh = mesh;
                var look = light.GetComponent<MeshRenderer>();
                look.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Materials + "YberBeacon.mat");
                (look.shadowCastingMode, look.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
                return look;
            }
        }

        static void Set(Object on, params (string field, Object value)[] links)
        {
            var fields = new SerializedObject(on);
            foreach ((string field, Object value) in links) fields.FindProperty(field).objectReferenceValue = value != null ? value : throw new Exception("Nothing for " + field);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // Like the Yber beacon: an open tube of light that starts a bit under the ground.
        internal static Mesh Ring(string name, float radius, float high)
        {
            const int sides = 32;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                foreach (float y in new[] { -0.8f, 0f, high })
                {
                    points.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                    uvs.Add(new Vector2((float)i / sides, Mathf.Max(y, 0f) / high));
                }
                if (i == 0) continue;
                int k = i * 3;
                for (int up = 0; up < 2; up++) faces.AddRange(new[] { k - 3 + up, k - 2 + up, k + up, k + up, k - 2 + up, k + 1 + up });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
