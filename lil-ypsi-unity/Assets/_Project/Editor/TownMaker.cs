using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Paint = LilYpsi.EditorTools.LandmarkSheet.Paint;
using Piece = LilYpsi.EditorTools.BusStopMaker.Piece;
using Tile = LilYpsi.EditorTools.LandmarkSheet.Tile;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Place The Gas And Diners. Finds free lots for the five Lil-Fill stations and Lil-Bill's,
    /// shop fronts for Lil-Bomber and the two clothing shops and room for the transit center, all beside real streets, and builds them in one
    /// prefab. It only reads the finished map. Nothing stands on a road, a building, a tree or somebody else's
    /// spot. All buildings, names and signs are our own. After it, run Make The City Map and Build The Menus And
    /// Minimap, or all three with Rebuild Gas, Diners And Screens.
    /// </summary>
    public static class TownMaker
    {
        public const string PlacesPath = MapFiles.Folder + "YpsiPlaces.asset", PrefabPath = "Assets/_Project/Prefabs/YpsiTown.prefab";
        const string MeshPath = MapFiles.Folder + "YpsiTownMeshes.asset";

        // Four corners and the middle. Each wish is a real address from the public building data.
        static readonly (string area, string[] streets, Vector2 near, int price)[] Stations =
        {
            ("Washtenaw Corridor", new[] { "Washtenaw" }, new(-3063f, 290f), 32),
            ("Clark Rd", new[] { "Clark" }, new(599f, 1622f), 24),
            ("Ecorse & E Michigan", new[] { "Ecorse" }, new(2204f, -1240f), 20),
            ("S Grove Rd", new[] { "Grove" }, new(3872f, -3409f), 28),
            ("Downtown", new[] { "Huron", "Michigan", "Pearl" }, new(-240f, -588f), 36),
        };

        /// <summary>The clothing shops: made-up fronts on ordinary buildings of the map. The blade sign is read by people who come along the street.</summary>
        static readonly (string name, string area, string street, Vector2 near, string blade, Paint front, Paint board, Paint ink, Paint trim)[] Shops =
        {
            ("Lil-Drip", "Downtown", "Michigan", new(-330f, -600f), "DRIP", Paint.Black, Paint.Black, Paint.Yellow, Paint.Pink),
            ("Lil-Threads", "Depot Town", "Cross", new(60f, 0f), "FITS", Paint.Navy, Paint.Navy, Paint.WarmWhite, Paint.Orange),
        };

        static readonly Quaternion South = Quaternion.identity, North = Quaternion.Euler(0f, 180f, 0f), West = Quaternion.Euler(0f, 90f, 0f), East = Quaternion.Euler(0f, -90f, 0f);

        static List<Mesh> meshes;
        static GameObject root;

        [MenuItem("Lil Ypsi/Rebuild Gas, Diners And Screens")]
        public static void RunAll()
        {
            Make();
            CityMapMaker.Make();
            ScreenMaker.Build();
        }

        /// <summary>The first time after the new names: the bus stops and the signs of the burger place too.</summary>
        public static void RunAllWithSigns()
        {
            BusStopMaker.Make();
            DinerMaker.RepaintSigns();
            RunAll();
        }

        [MenuItem("Lil Ypsi/Place The Gas And Diners")]
        public static void Make()
        {
            var map = new BusStopMaker.Chunks();
            meshes = new List<Mesh>();
            root = new GameObject("YpsiTown") { isStatic = true, layer = ChunkStreamer.Layer };
            var taken = new List<(Vector2 at, float room)>();
            foreach (CityHubs.Hub h in AssetDatabase.LoadAssetAtPath<CityHubs>(BusStopMaker.HubsPath).hubs) foreach (Vector3 p in new[] { h.stop, h.bay, h.car }) taken.Add((Flat(p), 9f));
            foreach (CityRideSpots.Spot s in AssetDatabase.LoadAssetAtPath<CityRideSpots>(YberMaker.SpotsPath).spots) taken.Add((Flat(s.curb), 3f));
            var crime = AssetDatabase.LoadAssetAtPath<CrimeSpots>(CrimeMaker.SpotsPath);
            taken.Add((Flat(crime.jail.middle), 24f));
            foreach (CrimeSpots.House h in crime.houses) taken.Add((Flat(h.door), 5f));
            foreach (CrimeSpots.Stop s in crime.fences.Concat(crime.cutOffs)) { taken.Add((Flat(s.curb), 6f)); taken.Add((Flat(s.road), 6f)); }

            var places = ScriptableObject.CreateInstance<CityPlaces>();
            places.stations = Stations.Select(s =>
            {
                Site site = Find(map, "Lil-Fill " + s.area, s.near, s.streets, StationHalf, StationFront, StationBack, 1f, 9f, false, true, taken);
                return BuildStation(map, site, s.area, s.price);
            }).ToArray();
            Site bills = Find(map, "Lil-Bill's", new(1976f, -170f), new[] { "Michigan" }, 8f, 6f, 5.5f, 1f, 9f, false, false, taken);
            places.diners = new[] { BuildBills(map, bills), Squeeze(map), BuildBomber(map) };
            places.transit = BuildTransit(map, taken);
            places.shops = Shops.Select(s => BuildShop(map, s, taken, places)).ToArray();

            MapFiles.SaveMeshes(meshes, MeshPath);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            MapFiles.Save(places, PlacesPath);
            AssetDatabase.SaveAssets();
        }

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        // ---- Finding a free lot beside a street ----

        // On its own plan the street is at -z and the middle is 0, as in DinerMaker.
        class Site
        {
            public Vector2 middle, back, side, lane, along;
            public float facing, gap, width, floor;
            public string street;
            public Vector2 At(float x, float z) => middle + side * x + back * z;
            public Quaternion Turn => Quaternion.Euler(0f, facing + 180f, 0f);
        }

        static Site Beside(Piece road, Vector2 p, int way, float gap, float front)
        {
            // Cars drive on the right, so along goes that way beside the lot.
            Vector2 along = (road.b - road.a).normalized * way, right = new(along.y, -along.x);
            return new Site
            {
                middle = p + right * (road.width / 2f + gap + front), back = right, side = -along, along = along, gap = gap, width = road.width,
                lane = p + right * Mathf.Max(road.width / 2f - 1.5f, road.width / 4f), facing = Mathf.Atan2(-right.x, -right.y) * Mathf.Rad2Deg,
            };
        }

        static Site Find(BusStopMaker.Chunks map, string name, Vector2 near, string[] streets, float half, float front, float back, float least, float most, bool onWalks, bool corner, List<(Vector2 at, float room)> taken)
        {
            var around = new CrimeMaker.Around(map, near, 3);
            var tries = new List<(float score, Site site)>();
            foreach (Piece road in around.roads)
            {
                string street = around.Street(road);
                float length = Vector2.Distance(road.a, road.b);
                if (length < 0.5f || road.bridge >= 0 || !streets.Any(street.Contains) || street.StartsWith("Ramp")) continue;
                for (float s = 0f; s < length; s += 3f)
                {
                    Vector2 p = Vector2.Lerp(road.a, road.b, s / length);
                    if (Vector2.Distance(p, near) > 700f) continue;
                    float cross = corner ? around.roads.Where(r => r.street != road.street && around.Street(r) != "").Min(r => BusStopMaker.Away(r, p)) : 0f;
                    foreach (int way in new[] { 1, -1 })
                        for (float gap = least; gap <= most; gap += 2f)
                        {
                            Site site = Beside(road, p, way, gap, front);
                            site.street = street;
                            tries.Add((Vector2.Distance(site.middle, near) + gap * 1.5f + Mathf.Max(0f, cross - 45f) * 0.6f, site));
                        }
                }
            }
            foreach ((float score, Site site) in tries.OrderBy(t => t.score))
            {
                if (!Free(site)) continue;
                taken.Add((site.middle, half + 14f));
                Debug.Log($"[Town] {name}: {site.street}, {site.middle}, {Vector2.Distance(site.middle, near):F0} m from the address, {site.gap:F0} m off the road, facing {site.facing:F0}");
                return site;
            }
            throw new Exception($"No free lot for {name}, {tries.Count} tried");

            bool Free(Site site)
            {
                if (taken.Any(t => Vector2.Distance(t.at, site.middle) < t.room + half)) return false;
                if (around.NearWall(site.middle, 2f) || around.OnRoad(site.middle, 2f)) return false;
                CrimeMaker.Around close = around.Only(site.middle, half + front + back + 20f);
                (float low, float high) = (float.MaxValue, float.MinValue);
                for (float z = -front; z <= back + 0.1f; z += 1.25f)
                    for (float x = -half; x <= half + 0.1f; x += 1.25f)
                    {
                        Vector2 q = site.At(x, z);
                        if (close.OnRoad(q, 0.5f) || close.NearTree(q, 1.9f) || close.NearWall(q, 1f) || close.Special(q) || !close.Dry(q)) return false;
                        if (!onWalks && close.walks.Any(w => BusStopMaker.Away(w, q) < w.width / 2f + 0.15f)) return false;
                        float g = map.At(q).Ground(q);
                        (low, high) = (Mathf.Min(low, g), Mathf.Max(high, g));
                    }
                // The way in from the street.
                for (float z = -front - site.gap; z < -front; z += 1f)
                    for (float x = -half + 1f; x <= half; x += 1f)
                        if (close.NearTree(site.At(x, z), 1f) || close.NearWall(site.At(x, z), 0.5f) || !close.Dry(site.At(x, z))) return false;
                if (!close.Dry(site.lane) || high - low > 1.1f || Mathf.Abs(map.At(site.lane).Surface(site.lane) - map.At(site.At(0f, -front)).Ground(site.At(0f, -front))) > 0.9f) return false;
                // The same street in front of the whole lot, and no other one.
                return !close.roads.Any(r => r.street != close.roads.OrderBy(o => BusStopMaker.Away(o, site.lane)).First().street && BusStopMaker.Away(r, site.lane) < r.width / 2f + half);
            }
        }

        // ---- Parts ----

        static GameObject Stand(string name, Vector3 at, Quaternion turn)
        {
            var thing = new GameObject(name) { isStatic = true, layer = ChunkStreamer.Layer };
            thing.transform.SetParent(root.transform);
            thing.transform.SetPositionAndRotation(at, turn);
            return thing;
        }

        static GameObject Look(GameObject on, string name, SolidShape shape, Material material, bool inWorld = false)
        {
            Mesh mesh = shape.ToMesh($"{on.name} {name}");
            meshes.Add(mesh);
            var part = new GameObject(name) { isStatic = true, layer = ChunkStreamer.Layer };
            part.transform.SetParent(on.transform, false);
            if (inWorld) part.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        static void Lamp(GameObject on, Vector3 at, float reach)
        {
            var lamp = new GameObject("Lamp");
            lamp.transform.SetParent(on.transform, false);
            lamp.transform.localPosition = at;
            lamp.AddComponent<NightLamp>().Reach = reach;
        }

        static void Wall(GameObject on, Vector3 middle, Vector3 size)
        {
            var box = on.AddComponent<BoxCollider>();
            (box.center, box.size) = (middle, size);
        }

        /// <summary>A board like those of the diners, with letters that always fit on it.</summary>
        static void Sign(SolidShape signs, Vector3 centre, float width, float height, Paint board, string text, float letters, float thick, Paint ink, Paint? tubes, Quaternion turn)
        {
            float fit = Mathf.Min(1f, (width - (tubes == null ? 0.16f : 0.36f)) / (SignLetters.Long(text, letters) + thick));
            DinerMaker.Sign(signs, centre, width, height, board, text, letters * fit, thick * fit, ink, tubes, turn);
        }

        static void Colour(SolidShape shape, Paint paint) => shape.colour = LandmarkSheet.At(paint);

        /// <summary>A flat piece that lies on the real ground, in strips of a metre. Only to look at: cars roll on the ground itself.</summary>
        static void Carpet(BusStopMaker.Chunks map, SolidShape shape, Site site, float x0, float x1, float z0, float z1, float lift)
        {
            int wide = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 1.2f)), deep = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 1.2f));
            for (int i = 0; i < wide; i++)
                for (int j = 0; j < deep; j++)
                    shape.Quad(On(i, j), On(i, j + 1), On(i + 1, j + 1), On(i + 1, j), Vector3.up);

            Vector3 On(int i, int j)
            {
                Vector2 p = site.At(Mathf.Lerp(x0, x1, (float)i / wide), Mathf.Lerp(z0, z1, (float)j / deep));
                MapChunk c = map.At(p);
                return new Vector3(p.x, Mathf.Max(c.Ground(p), c.Surface(p)) + lift, p.y);
            }
        }

        static void YellowBox(BusStopMaker.Chunks map, SolidShape paint, Site site, float x0, float x1, float z0, float z1)
        {
            const float line = 0.14f, lift = 0.085f;
            Colour(paint, Paint.Yellow);
            Carpet(map, paint, site, x0, x1, z0, z0 + line, lift);
            Carpet(map, paint, site, x0, x1, z1 - line, z1, lift);
            Carpet(map, paint, site, x0, x0 + line, z0, z1, lift);
            Carpet(map, paint, site, x1 - line, x1, z0, z1, lift);
        }

        /// <summary>The highest ground under a part of the lot.</summary>
        static float Highest(BusStopMaker.Chunks map, Site site, float half, float front, float back)
        {
            float high = float.MinValue;
            for (float x = -half; x <= half + 0.01f; x += half / 4f)
                for (float z = front; z <= back + 0.01f; z += (back - front) / 4f) high = Mathf.Max(high, map.At(site.At(x, z)).Ground(site.At(x, z)));
            return high;
        }

        static void Driveways(BusStopMaker.Chunks map, SolidShape lot, Site site, float half, float front)
        {
            Colour(lot, Paint.DarkGray);
            foreach (int side in new[] { -1, 1 }) Carpet(map, lot, site, side < 0 ? -half : half - 5f, side < 0 ? -half + 5f : half, -front - site.gap - 0.4f, -front, 0.14f);
        }

        static Vector3 OnGround(BusStopMaker.Chunks map, Vector2 p) => new(p.x, map.At(p).Ground(p), p.y);

        // ---- Lil-Fill ----

        const float StationHalf = 8f, StationFront = 5.2f, StationBack = 8f;

        static CityPlaces.Station BuildStation(BusStopMaker.Chunks map, Site site, string area, int price)
        {
            float floor = Highest(map, site, 4.4f, -0.8f, 0.8f);
            GameObject station = Stand("Lil-Fill " + area, new Vector3(site.middle.x, floor, site.middle.y), site.Turn);

            SolidShape lot = new(), body = new(), signs = new();
            Colour(lot, Paint.DarkGray);
            Carpet(map, lot, site, -StationHalf, StationHalf, -StationFront, 5f, 0.05f);
            Driveways(map, lot, site, StationHalf, StationFront);
            const float zone = CityPlaces.Station.ZoneLong / 2f;
            YellowBox(map, lot, site, -zone, zone, 1.25f, 4.4f);
            YellowBox(map, lot, site, -zone, zone, -4.4f, -1.25f);

            // The island with two double pumps, and the posts of the roof.
            Colour(body, Paint.Gray);
            body.Box(new(0f, -0.35f, 0f), new(8.6f, 1.02f, 1.5f));
            Wall(station, new(0f, -0.35f, 0f), new(8.6f, 1.02f, 1.5f));
            Colour(body, Paint.Yellow);
            foreach (int end in new[] { -1, 1 })
            {
                body.Tube(new(end * 4f, 0.1f, 0f), new(end * 4f, 1.1f, 0f), 0.1f, 0.1f, 8); // keeps cars off the pumps
                Wall(station, new(end * 4f, 0.6f, 0f), new(0.2f, 1f, 0.2f));
            }
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                Colour(body, Paint.Red);
                body.Box(new(x, 0.62f, 0f), new(1f, 0.9f, 0.62f));
                Colour(body, Paint.White);
                body.Box(new(x, 1.42f, 0f), new(1f, 0.72f, 0.56f));
                Colour(body, Paint.DarkGray);
                body.Box(new(x, 1.82f, 0f), new(1.1f, 0.1f, 0.7f));
                foreach (int side in new[] { -1, 1 })
                {
                    Colour(body, Paint.Black);
                    body.Box(new(x, 1.5f, side * 0.29f), new(0.7f, 0.36f, 0.04f));
                    body.Box(new(x + 0.58f, 1.0f, side * 0.16f), new(0.14f, 0.42f, 0.12f)); // the handle
                    body.Tube(new(x + 0.6f, 0.85f, side * 0.16f), new(x + 0.72f, 0.3f, side * 0.3f), 0.025f, 0.025f, 5, false);
                    body.Tube(new(x + 0.72f, 0.3f, side * 0.3f), new(x + 0.5f, 0.45f, side * 0.33f), 0.025f, 0.025f, 5, false);
                    Colour(signs, Paint.Yellow);
                    signs.Box(new(x, 1.52f, side * 0.315f), new(0.5f, 0.08f, 0.02f)); // the numbers, from far away
                    signs.Box(new(x, 1.4f, side * 0.315f), new(0.34f, 0.06f, 0.02f));
                }
                Wall(station, new(x, 0.95f, 0f), new(1.1f, 1.9f, 0.7f));
            }
            const float under = 4.6f;
            foreach (float x in new[] { -3.2f, 3.2f })
            {
                Colour(body, Paint.White);
                body.Box(new(x, under / 2f, 0f), new(0.34f, under, 0.34f));
                Colour(body, Paint.Red);
                body.Box(new(x, 0.75f, 0f), new(0.38f, 1.1f, 0.38f));
                Wall(station, new(x, under / 2f, 0f), new(0.36f, under, 0.36f));
            }

            // The roof: white underneath with bright panels, a red band that glows, our name on all four sides.
            const float long2 = 6.2f, wide2 = 4.6f, thick = 0.8f;
            Colour(body, Paint.White);
            body.Box(new(0f, under + thick / 2f, 0f), new(long2 * 2f, thick, wide2 * 2f));
            Colour(signs, Paint.Red);
            foreach (int side in new[] { -1, 1 })
            {
                signs.Box(new(0f, under + 0.42f, side * (wide2 + 0.03f)), new(long2 * 2f + 0.12f, 0.62f, 0.06f));
                signs.Box(new(side * (long2 + 0.03f), under + 0.42f, 0f), new(0.06f, 0.62f, wide2 * 2f));
            }
            Colour(signs, Paint.Yellow);
            foreach (int side in new[] { -1, 1 })
            {
                signs.Box(new(0f, under + 0.06f, side * (wide2 + 0.04f)), new(long2 * 2f + 0.14f, 0.09f, 0.07f));
                signs.Box(new(side * (long2 + 0.04f), under + 0.06f, 0f), new(0.07f, 0.09f, wide2 * 2f));
            }
            Colour(signs, Paint.WarmWhite);
            foreach (float x in new[] { -4.2f, 0f, 4.2f }) foreach (float z in new[] { -2.7f, 2.7f }) signs.Box(new(x, under - 0.02f, z), new(1.7f, 0.06f, 0.7f));
            SignLetters.Write(signs, "LIL-FILL", new(0f, under + 0.43f, -wide2 - 0.1f), 0.42f, 0.06f, South);
            SignLetters.Write(signs, "LIL-FILL", new(0f, under + 0.43f, wide2 + 0.1f), 0.42f, 0.06f, North);
            SignLetters.Write(signs, "LIL-FILL", new(-long2 - 0.1f, under + 0.43f, 0f), 0.42f, 0.06f, West);
            SignLetters.Write(signs, "LIL-FILL", new(long2 + 0.1f, under + 0.43f, 0f), 0.42f, 0.06f, East);

            // The kiosk behind it.
            var kiosk = DinerMaker.Box(-3f, 5.5f, 3f, 7.8f);
            DinerMaker.Slab(body, kiosk, -1.3f, 0.1f, null, Paint.Gray);
            DinerMaker.Wall(body, kiosk.Append(kiosk[0]).ToList(), 0.1f, 2.9f, Tile.CreamBlock, 2f, new(0f, 6.6f));
            DinerMaker.Slab(body, DinerMaker.Box(-3.25f, 5f, 3.25f, 8f), 2.9f, 3.3f, null, Paint.Red, Paint.White, Tile.Gravel);
            DinerMaker.Panel(body, new(-0.2f, 0.95f, 5.47f), 2.6f, 1.45f, Tile.Glass, South);
            DinerMaker.Panel(body, new(2f, 0.1f, 5.47f), 1.05f, 2.2f, Tile.Door, South);
            Sign(signs, new(-2.25f, 1.95f, 5.4f), 1.1f, 0.5f, Paint.Navy, "OPEN", 0.24f, 0.04f, Paint.Pink, null, South);
            Wall(station, new(0f, 1.2f, 6.65f), new(6f, 3.6f, 2.3f));

            // The tall sign at the corner of the lot, read from both ways along the street.
            const float px = -7.3f, pz = -4.4f;
            Colour(body, Paint.Metal);
            body.Tube(new(px, -1f, pz), new(px, 5.2f, pz), 0.13f, 0.13f, 8);
            Wall(station, new(px, 2f, pz), new(0.3f, 6f, 0.3f));
            foreach (Quaternion way in new[] { West, East })
            {
                Vector3 o = way * Vector3.back * 0.1f + new Vector3(px, 0f, pz);
                Sign(signs, o + Vector3.up * 5.6f, 2.5f, 1f, Paint.Red, "LIL-FILL", 0.42f, 0.06f, Paint.WarmWhite, Paint.Yellow, way);
                Sign(signs, o + Vector3.up * 4.7f, 2.5f, 0.7f, Paint.White, "GAS " + (price / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "0", 0.34f, 0.06f, Paint.Navy, null, way);
            }

            Look(station, "Ground", lot, LandmarkSheet.Plain, true);
            Look(station, "Station", body, LandmarkSheet.Plain);
            Look(station, "Signs", signs, LandmarkSheet.Glowing);
            foreach (float x in new[] { -4.2f, 4.2f }) foreach (float z in new[] { -2.7f, 2.7f }) Lamp(station, new(x, under - 0.3f, z), 15f);
            return new CityPlaces.Station { area = area, street = site.street, middle = station.transform.position, facing = site.facing, road = BusStopMaker.OnRoad(map, site.lane), fullPrice = price };
        }

        // ---- Lil-Bill's: a little orange drive-in ----

        static CityPlaces.Diner BuildBills(BusStopMaker.Chunks map, Site site)
        {
            float floor = Highest(map, site, 4.6f, -0.6f, 4.8f) + 0.02f;
            GameObject stand = Stand("Lil-Bills", new Vector3(site.middle.x, floor, site.middle.y), site.Turn);
            SolidShape lot = new(), body = new(), signs = new();
            Colour(lot, Paint.DarkGray);
            Carpet(map, lot, site, -8f, 8f, -6f, -0.6f, 0.05f);
            Driveways(map, lot, site, 8f, 6f);
            YellowBox(map, lot, site, -5.5f, 5.5f, -5f, -1.9f);

            var house = DinerMaker.Box(-4f, 1f, 4f, 4.8f);
            var centre = new Vector2(0f, 2.9f);
            DinerMaker.Slab(body, DinerMaker.Box(-4.6f, -0.5f, 4.6f, 5.1f), -1.3f, 0.1f, Tile.Concrete, Paint.Gray);
            DinerMaker.Wall(body, house.Append(house[0]).ToList(), 0.1f, 0.95f, Tile.Checker, 1f, centre);
            DinerMaker.Wall(body, house.Append(house[0]).ToList(), 0.95f, 3f, Tile.Siding, 2f, centre);
            DinerMaker.Panel(body, new(-1.6f, 1.05f, 0.97f), 2.2f, 1.25f, Tile.OrderWindow, South);
            DinerMaker.Panel(body, new(1.5f, 1.05f, 0.97f), 2.2f, 1.25f, Tile.OrderWindow, South);
            DinerMaker.Panel(body, new(3.4f, 0.95f, 0.97f), 0.9f, 1.5f, Tile.Menu, South);
            DinerMaker.Block(body, new(-0.05f, 1.02f, 0.74f), new(5.6f, 0.06f, 0.5f), Tile.Steel);
            DinerMaker.Panel(body, new(2.6f, 0.1f, 4.83f), 1f, 2.1f, Tile.Door, North);
            // A roof that reaches out over the window, striped like an old root beer stand.
            DinerMaker.Slab(body, DinerMaker.Box(-4.7f, -1.6f, 4.7f, 5.2f), 3f, 3.35f, null, Paint.Orange, Paint.White, Tile.Gravel);
            Colour(body, Paint.Brown);
            foreach (int side in new[] { -1, 1 })
            {
                body.Tube(new(side * 4.3f, 0f, -0.3f), new(side * 4.3f, 3f, -1.2f), 0.07f, 0.07f, 8);
                Wall(stand, new(side * 4.3f, 1.5f, -0.5f), new(0.25f, 3f, 0.5f));
            }
            for (int i = 0; i < 9; i++)
            {
                Colour(body, i % 2 == 0 ? Paint.Orange : Paint.White);
                body.Box(new(-4.18f + i * 1.045f, 2.9f, -1.5f), new(1.04f, 0.3f, 0.08f));
            }
            Sign(signs, new(0f, 4.15f, -1.1f), 6.6f, 1.3f, Paint.Brown, "LIL-BILL'S", 0.8f, 0.12f, Paint.Orange, Paint.Yellow, South);
            Colour(body, Paint.DarkGray);
            foreach (float x in new[] { -2.6f, 2.6f }) body.Box(new(x, 3.6f, -0.9f), new(0.1f, 0.7f, 0.1f));
            Sign(signs, new(-1.6f, 2.58f, 0.85f), 2.3f, 0.36f, Paint.Yellow, "CASH ONLY", 0.22f, 0.04f, Paint.Black, null, South);
            Sign(signs, new(1.5f, 2.58f, 0.85f), 2.3f, 0.36f, Paint.White, "CONEYS", 0.22f, 0.04f, Paint.Red, null, South);
            // A big mug on the roof, our own.
            Colour(body, Paint.Brown);
            body.Tube(new(3.1f, 3.35f, 2.4f), new(3.1f, 5.2f, 2.4f), 0.75f, 0.82f, 16);
            Colour(body, Paint.Cream);
            body.Tube(new(3.1f, 5.2f, 2.4f), new(3.1f, 5.55f, 2.4f), 0.86f, 0.7f, 16);
            Colour(body, Paint.Brown);
            foreach ((Vector3 a, Vector3 b) in new[] { (new Vector3(3.8f, 3.8f, 2.4f), new Vector3(4.35f, 3.95f, 2.4f)), (new Vector3(4.35f, 3.95f, 2.4f), new Vector3(4.35f, 4.7f, 2.4f)), (new Vector3(4.35f, 4.7f, 2.4f), new Vector3(3.85f, 4.85f, 2.4f)) }) body.Tube(a, b, 0.1f, 0.1f, 8);

            CityPlaces.Seat seat = Bench(stand, body, new(-3.45f, 0.1f, 0.66f), 1f, South, 1)[0];

            const float px = 7.3f, pz = -5.2f;
            Colour(body, Paint.Brown);
            body.Tube(new(px, -1f, pz), new(px, 4.9f, pz), 0.12f, 0.12f, 8);
            Wall(stand, new(px, 2f, pz), new(0.3f, 6f, 0.3f));
            foreach (Quaternion way in new[] { West, East })
            {
                Vector3 o = way * Vector3.back * 0.1f + new Vector3(px, 0f, pz);
                Sign(signs, o + Vector3.up * 5.3f, 2.7f, 1f, Paint.Brown, "LIL-BILL'S", 0.36f, 0.065f, Paint.Orange, Paint.Yellow, way);
                Sign(signs, o + Vector3.up * 4.5f, 2.7f, 0.56f, Paint.Yellow, "CASH ONLY", 0.27f, 0.05f, Paint.Black, null, way);
            }
            Wall(stand, new(0f, 1.4f, 2.9f), new(8f, 3.6f, 3.8f));
            Wall(stand, new(0f, -0.6f, 2.3f), new(9.2f, 1.4f, 5.6f));
            Look(stand, "Ground", lot, LandmarkSheet.Plain, true);
            Look(stand, "Stand", body, LandmarkSheet.Plain);
            Look(stand, "Signs", signs, LandmarkSheet.Glowing);
            Lamp(stand, new(-2f, 2.85f, -0.8f), 11f);
            Lamp(stand, new(2f, 2.85f, -0.8f), 11f);
            return new CityPlaces.Diner
            {
                name = "Lil-Bill's", about = "Classic drive-in since forever. CASH ONLY, kid.", kind = DinerKind.Bills, middle = stand.transform.position, facing = site.facing, road = BusStopMaker.OnRoad(map, site.lane),
                windows = new[] { stand.transform.TransformPoint(new(-1.6f, 0.1f, 0f)), stand.transform.TransformPoint(new(1.5f, 0.1f, 0f)) }, bay = OnGround(map, site.At(0f, -3.4f)), bayReach = 5.6f, seats = new[] { seat },
            };
        }

        // ---- Lil-Squeeze: the burger place that already stands there ----

        static CityPlaces.Diner Squeeze(BusStopMaker.Chunks map)
        {
            var around = new CrimeMaker.Around(map, DinerMaker.AtSqueeze(0f, 0f), 1);
            Vector2 front = DinerMaker.AtSqueeze(0f, -12f);
            Piece road = around.roads.Where(r => around.Street(r).Contains("Michigan") && r.bridge < 0).OrderBy(r => BusStopMaker.Away(r, front)).First();
            Vector2 on = road.a + (road.b - road.a) * Mathf.Clamp01(Vector2.Dot(front - road.a, road.b - road.a) / (road.b - road.a).sqrMagnitude), lane = on + (front - on).normalized * (road.width / 2f - 1.5f);
            GameObject place = Stand("Lil-Squeeze", new Vector3(DinerMaker.AtSqueeze(0f, 0f).x, Ground(0f, 0f), DinerMaker.AtSqueeze(0f, 0f).y), Quaternion.Euler(0f, -DinerMaker.SqueezeTurn, 0f));
            Lamp(place, new(-5.6f, 2.9f, 3f), 10f);
            Lamp(place, new(5.6f, 2.9f, 2.4f), 10f);
            // Benches along the side walls, on the concrete around the building.
            SolidShape benches = new();
            float floor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/YpsiDiners.prefab").transform.Find("Roys Squeeze Inn").position.y + 0.12f - place.transform.position.y;
            CityPlaces.Seat[] seats = Bench(place, benches, new(4.9f, floor, 4.5f), 1.5f, East, 2).Concat(Bench(place, benches, new(-4.9f, floor, 5.05f), 0.8f, West, 1)).ToArray();
            Look(place, "Benches", benches, LandmarkSheet.Plain);
            return new CityPlaces.Diner
            {
                name = "Lil-Squeeze", about = "Squeeze in, burger out. Drive-in since way back.", kind = DinerKind.Squeeze, middle = place.transform.position, facing = 180f - DinerMaker.SqueezeTurn, road = BusStopMaker.OnRoad(map, lane),
                windows = new[] { Spot(-5.9f, 3.5f), Spot(5.9f, 2.4f), Spot(-5.9f, 0.85f) }, bay = Spot(4f, -6f), bayReach = 17f, seats = seats,
            };

            float Ground(float x, float z) { Vector2 p = DinerMaker.AtSqueeze(x, z); return map.At(p).Ground(p); }
            Vector3 Spot(float x, float z) { Vector2 p = DinerMaker.AtSqueeze(x, z); return new Vector3(p.x, Ground(x, z) + 0.2f, p.y); }
        }

        // ---- Lil-Bomber: a shop front on a real block downtown ----

        static CityPlaces.Diner BuildBomber(BusStopMaker.Chunks map)
        {
            var wish = new Vector2(394f, -582f); // 306 E Michigan, between 300 and 328
            var around = new CrimeMaker.Around(map, wish, 1);
            (float score, Vector2 middle, Vector2 outward, float length, Vector2 lane, string address) best = (float.MaxValue, default, default, 0f, default, "");
            foreach (CityBuildings.Building b in around.buildings.Where(b => Vector2.Distance(b.outline[0], wish) < 120f && b.height > 3.9f))
                for (int i = 0; i < b.outline.Length; i++)
                {
                    Vector2 p = b.outline[i], q = b.outline[(i + 1) % b.outline.Length], along = (q - p).normalized, outward = new(-along.y, along.x), middle = (p + q) / 2f;
                    float length = Vector2.Distance(p, q), score = Vector2.Distance(middle, wish);
                    if (score >= best.score || length < 6.5f || around.buildings.Any(o => BusStopMaker.Inside(o.outline, middle + outward * 1.5f))) continue;
                    Piece road = around.roads.Where(r => around.Street(r).Contains("Michigan") && r.bridge < 0).OrderBy(r => BusStopMaker.Away(r, middle)).First();
                    Vector2 on = road.a + (road.b - road.a) * Mathf.Clamp01(Vector2.Dot(middle - road.a, road.b - road.a) / (road.b - road.a).sqrMagnitude), way = on - middle;
                    if (way.magnitude - road.width / 2f is < 1.9f or > 14f || Vector2.Angle(way, outward) > 12f) continue;
                    if (new[] { -3f, 0f, 3f }.Any(x => around.NearTree(middle + along * x + outward * 1.2f, 0.9f) || around.OnRoad(middle + along * x + outward * 1.4f, 0.2f))) continue;
                    best = (score, middle, outward, length, on - way.normalized * (road.width / 2f - 1.5f), b.address);
                }
            if (best.score == float.MaxValue) throw new Exception("No shop front for Lil-Bomber");
            float facing = Mathf.Atan2(best.outward.x, best.outward.y) * Mathf.Rad2Deg, half = Mathf.Min(9f, best.length - 0.5f) / 2f;
            var site = new Site { middle = best.middle, back = -best.outward, side = new(best.outward.y * -1f, best.outward.x), facing = facing };
            float floor = Mathf.Max(map.At(site.At(-half, -0.6f)).Ground(site.At(-half, -0.6f)), map.At(site.At(half, -0.6f)).Ground(site.At(half, -0.6f)));
            Debug.Log($"[Town] Lil-Bomber: front of {best.address} at {best.middle}, {best.score:F0} m from the address, {best.length:F0} m wide, facing {facing:F0}");

            GameObject front = Stand("Lil-Bomber", new Vector3(best.middle.x, floor, best.middle.y), site.Turn);
            SolidShape body = new(), signs = new();
            Colour(body, Paint.FenceRed);
            body.Box(new(0f, 1.55f, -0.1f), new(half * 2f, 4.3f, 0.2f));
            DinerMaker.Wall(body, new List<Vector2> { new(-half, -0.22f), new(half, -0.22f) }, 0.05f, 0.75f, Tile.Checker, 0.7f, new(0f, 1f));
            float pane = half - 0.95f;
            foreach (int side in new[] { -1, 1 })
            {
                DinerMaker.Panel(body, new(side * (0.75f + pane / 2f), 0.8f, -0.23f), pane, 1.65f, Tile.Glass, South);
                Colour(body, Paint.Metal);
                foreach (float y in new[] { 0.8f, 2.45f }) body.Box(new(side * (0.75f + pane / 2f), y, -0.24f), new(pane + 0.08f, 0.07f, 0.08f));
            }
            DinerMaker.Panel(body, new(0f, 0.05f, -0.23f), 1.1f, 2.35f, Tile.Door, South);
            // Striped awning over the windows, high enough to walk under.
            int stripes = Mathf.RoundToInt(half * 2f / 0.6f);
            for (int i = 0; i < stripes; i++)
            {
                Colour(body, i % 2 == 0 ? Paint.Navy : Paint.Cream);
                body.Box(new(-half + (i + 0.5f) * half * 2f / stripes, 2.62f, -0.62f), new(half * 2f / stripes, 0.05f, 1.05f), Quaternion.Euler(-20f, 0f, 0f));
            }
            Sign(signs, new(0f, 3.3f, -0.34f), half * 2f - 0.5f, 0.95f, Paint.Navy, "LIL-BOMBER", 0.56f, 0.09f, Paint.Yellow, Paint.Red, South);
            Sign(signs, new(-pane / 2f - 0.75f, 1.05f, -0.3f), Mathf.Min(pane - 0.2f, 2f), 0.36f, Paint.Yellow, "BREAKFAST", 0.2f, 0.035f, Paint.Black, null, South);
            foreach (Quaternion way in new[] { West, East }) // sticks out over the sidewalk, for people who come along the street
                Sign(signs, new Vector3(half - 0.2f, 3.35f, -1.15f) + way * Vector3.back * 0.08f, 1.3f, 0.8f, Paint.Red, "EATS", 0.36f, 0.06f, Paint.WarmWhite, Paint.Yellow, way);
            CityPlaces.Seat[] seats = Bench(front, body, new(0.75f + pane / 2f, 0f, -0.52f), Mathf.Min(pane, 1.6f), South, 2);
            Look(front, "Front", body, LandmarkSheet.Plain);
            Look(front, "Signs", signs, LandmarkSheet.Glowing);
            Lamp(front, new(0f, 2.4f, -1.1f), 10f);

            Vector3 bay = BusStopMaker.OnRoad(map, best.lane);
            return new CityPlaces.Diner
            {
                name = "Lil-Bomber", about = "The biggest breakfast in town. Come hungry.", kind = DinerKind.Bomber, middle = front.transform.position, facing = facing, road = bay,
                windows = new[] { OnGround(map, site.At(0f, -1.3f)), OnGround(map, site.At(-half / 2f, -1.3f)), OnGround(map, site.At(half / 2f, -1.3f)) }, bay = bay, bayReach = 5.5f, seats = seats,
            };
        }

        /// <summary>A bench to eat on, with its back to a wall. Gives back the spots for the feet, see PersonBody.BenchBehind.</summary>
        /// <param name="at">The middle of the bench, on the floor.</param>
        static CityPlaces.Seat[] Bench(GameObject on, SolidShape body, Vector3 at, float length, Quaternion way, int people)
        {
            const float deep = 0.34f, high = LilYpsi.People.PersonBody.BenchHigh;
            Colour(body, Paint.Brown);
            body.Box(at + Vector3.up * (high - 0.03f), new(length, 0.06f, deep), way);
            Colour(body, Paint.DarkGray);
            foreach (float end in new[] { -1f, 1f }) body.Box(at + way * new Vector3(end * (length / 2f - 0.12f), (high - 0.06f) / 2f, 0f), new(0.06f, high - 0.06f, deep - 0.06f), way);
            bool across = Mathf.Abs((way * Vector3.right).x) < 0.5f;
            Wall(on, at + Vector3.up * high / 2f, across ? new(deep, high, length) : new(length, high, deep));
            return Enumerable.Range(0, people).Select(i =>
            {
                float side = ((i + 0.5f) / people - 0.5f) * length;
                Transform place = on.transform;
                return new CityPlaces.Seat { at = place.TransformPoint(at + way * new Vector3(side, 0.02f, -LilYpsi.People.PersonBody.BenchBehind)), facing = Mathf.Repeat((place.rotation * way).eulerAngles.y + 180f, 360f) };
            }).ToArray();
        }

        // ---- The clothing shops: new fronts on real buildings ----

        static CityPlaces.Shop BuildShop(BusStopMaker.Chunks map, (string name, string area, string street, Vector2 near, string blade, Paint front, Paint board, Paint ink, Paint trim) s, List<(Vector2 at, float room)> taken, CityPlaces places)
        {
            var around = new CrimeMaker.Around(map, s.near, 2);
            (float score, Vector2 middle, Vector2 outward, float length, Vector2 lane) best = (float.MaxValue, default, default, 0f, default);
            foreach (CityBuildings.Building b in around.buildings.Where(b => !b.isHome && b.height > 3.9f && Vector2.Distance(b.outline[0], s.near) < 260f))
                for (int i = 0; i < b.outline.Length; i++)
                {
                    Vector2 p = b.outline[i], q = b.outline[(i + 1) % b.outline.Length], along = (q - p).normalized, outward = new(-along.y, along.x), middle = (p + q) / 2f;
                    float length = Vector2.Distance(p, q), score = Vector2.Distance(middle, s.near);
                    if (score >= best.score || length is < 6.5f or > 40f || around.buildings.Any(o => BusStopMaker.Inside(o.outline, middle + outward * 1.5f))) continue;
                    if (taken.Any(t => Vector2.Distance(t.at, middle) < 9f) || places.diners.Any(d => Vector2.Distance(Flat(d.middle), middle) < 25f) || around.Special(middle)) continue;
                    Piece road = around.roads.Where(r => around.Street(r).Contains(s.street) && r.bridge < 0).OrderBy(r => BusStopMaker.Away(r, middle)).First();
                    Vector2 on = road.a + (road.b - road.a) * Mathf.Clamp01(Vector2.Dot(middle - road.a, road.b - road.a) / (road.b - road.a).sqrMagnitude), way = on - middle;
                    if (way.magnitude - road.width / 2f is < 2f or > 14f || Vector2.Angle(way, outward) > 15f) continue;
                    float half0 = Mathf.Min(8f, length - 0.5f) / 2f;
                    if (new[] { -half0, 0f, half0 }.Any(x => around.NearTree(middle + along * x + outward * 1.2f, 1.1f) || around.OnRoad(middle + along * x + outward * 1.5f, 0.3f))) continue;
                    // The sidewalk in front must be about level, or the door hangs in the air.
                    if (Mathf.Abs(Height(middle + along * half0 + outward * 0.6f) - Height(middle - along * half0 + outward * 0.6f)) > 0.35f) continue;
                    best = (score, middle, outward, length, on - way.normalized * (road.width / 2f - 1.5f));
                }
            if (best.score == float.MaxValue) throw new Exception("No shop front for " + s.name);
            float Height(Vector2 p) => map.At(p).Ground(p);

            float facing = Mathf.Atan2(best.outward.x, best.outward.y) * Mathf.Rad2Deg, half = Mathf.Min(8f, best.length - 0.5f) / 2f;
            var site = new Site { middle = best.middle, back = -best.outward, side = new(best.outward.y * -1f, best.outward.x), facing = facing };
            float floor = Mathf.Max(Height(site.At(-half, -0.6f)), Height(site.At(half, -0.6f)));
            Debug.Log($"[Town] {s.name}: front at {best.middle}, {best.score:F0} m from the wish, {best.length:F0} m wide, facing {facing:F0}");
            GameObject front = Stand(s.name, new Vector3(best.middle.x, floor, best.middle.y), site.Turn);
            SolidShape body = new(), signs = new();
            Colour(body, s.front);
            body.Box(new(0f, 1.55f, -0.1f), new(half * 2f, 4.3f, 0.2f));
            DinerMaker.Wall(body, new List<Vector2> { new(-half, -0.22f), new(half, -0.22f) }, 0.05f, 0.6f, Tile.Concrete, 1.4f, new(0f, 1f));
            float pane = half - 0.95f;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (0.75f + pane / 2f);
                DinerMaker.Panel(body, new(x, 0.65f, -0.23f), pane, 1.85f, Tile.Glass, South);
                Colour(body, Paint.Metal);
                foreach (float y in new[] { 0.65f, 2.5f }) body.Box(new(x, y, -0.24f), new(pane + 0.08f, 0.07f, 0.08f));
                // A rail with hangers in the window, so it is clear what is sold here.
                body.Box(new(x, 2.1f, -0.27f), new(pane * 0.8f, 0.04f, 0.04f));
                Paint[] clothes = { Paint.Navy, Paint.FenceRed, Paint.Gray, Paint.Cream, Paint.Green };
                for (int i = 0; i < 3; i++)
                {
                    float at = x + (i - 1) * pane * 0.27f;
                    Colour(body, clothes[(i + (side > 0 ? 2 : 0)) % clothes.Length]);
                    body.Box(new(at, 1.62f, -0.27f), new(pane * 0.15f, 0.72f, 0.05f));
                    foreach (int arm in new[] { -1, 1 }) body.Box(new(at + arm * pane * 0.095f, 1.84f, -0.27f), new(pane * 0.05f, 0.3f, 0.045f), Quaternion.Euler(0f, 0f, arm * 16f));
                }
            }
            DinerMaker.Panel(body, new(0f, 0.05f, -0.23f), 1.1f, 2.35f, Tile.Door, South);
            Colour(body, s.trim);
            body.Box(new(0f, 2.66f, -0.6f), new(half * 2f, 0.08f, 0.9f)); // a flat awning, high enough to walk under
            Sign(signs, new(0f, 3.35f, -0.34f), half * 2f - 0.5f, 1f, s.board, s.name.ToUpperInvariant(), 0.6f, 0.095f, s.ink, s.trim, South);
            Sign(signs, new(-pane / 2f - 0.75f, 0.9f, -0.3f), Mathf.Min(pane - 0.2f, 2.2f), 0.34f, Paint.WarmWhite, "CLOTHING", 0.2f, 0.035f, Paint.Black, null, South);
            foreach (Quaternion way in new[] { West, East })
                Sign(signs, new Vector3(half - 0.2f, 3.4f, -1.15f) + way * Vector3.back * 0.08f, 1.4f, 0.8f, s.board, s.blade, 0.36f, 0.06f, s.ink, s.trim, way);
            Look(front, "Front", body, LandmarkSheet.Plain);
            Look(front, "Signs", signs, LandmarkSheet.Glowing);
            Lamp(front, new(0f, 2.45f, -1.1f), 10f);
            return new CityPlaces.Shop { name = s.name, area = s.area, middle = front.transform.position, facing = facing, road = BusStopMaker.OnRoad(map, best.lane), door = OnGround(map, site.At(0f, -1.3f)) };
        }

        // ---- The transit center at 220 Pearl St ----

        static readonly (string number, string name)[] Routes = { ("4", "WASHTENAW"), ("42", "FOREST-MACARTHUR"), ("43", "E MICHIGAN"), ("44", "ECORSE-TYLER"), ("45", "GROVE"), ("47", "HARRIET-W MICHIGAN") };

        static CityHubs.Hub BuildTransit(BusStopMaker.Chunks map, List<(Vector2, float)> taken)
        {
            const float half = 4.6f, deep = 1.3f;
            Site site;
            var near = new Vector2(-482f, -408f);
            try { site = Find(map, "Transit Center", near, new[] { "Pearl" }, half + 0.2f, deep, deep, 0.6f, 6.6f, false, false, taken); }
            catch (Exception) { site = Find(map, "Transit Center (on the sidewalk)", near, new[] { "Pearl" }, half + 0.2f, deep, deep, 0.6f, 6.6f, true, false, taken); }
            float floor = Highest(map, site, half, -deep, deep) + 0.15f;
            GameObject center = Stand("Lil-YATA Transit Center", new Vector3(site.middle.x, floor, site.middle.y), site.Turn);
            SolidShape body = new(), signs = new();
            Solid(Paint.Gray, new(0f, -0.5f, 0f), new(half * 2f, 1f, deep * 2f));
            foreach (float x in new[] { -4.3f, 0f, 4.3f }) Solid(Paint.DarkGray, new(x, 1.35f, 1.05f), new(0.1f, 2.7f, 0.1f));
            foreach (float x in new[] { -4.3f, 4.3f }) Solid(Paint.DarkGray, new(x, 1.35f, -0.85f), new(0.1f, 2.7f, 0.1f));
            Solid(Paint.Metal, new(0f, 1.4f, 1.05f), new(8.5f, 2.1f, 0.05f));
            Colour(body, Paint.Navy);
            body.Box(new(0f, 2.78f, -0.05f), new(9.3f, 0.16f, 2.7f));
            Colour(signs, Paint.WarmWhite);
            foreach (float x in new[] { -2.4f, 2.4f }) signs.Box(new(x, 2.68f, 0f), new(2.6f, 0.05f, 0.3f));
            Sign(signs, new(0f, 2.98f, -1.36f), 9.3f, 0.66f, Paint.Navy, "LIL-YATA TRANSIT CENTER", 0.36f, 0.06f, Paint.WarmWhite, Paint.Yellow, South);

            // The routes, on the back wall for everybody who waits.
            for (int i = 0; i < Routes.Length; i++)
            {
                float x = i < 3 ? -2.13f : 2.13f, y = 2.12f - i % 3 * 0.42f;
                Colour(body, Paint.White);
                body.Box(new(x, y, 0.99f), new(4.1f, 0.38f, 0.06f));
                Colour(body, Paint.Navy);
                body.Box(new(x - 1.68f, y, 0.97f), new(0.66f, 0.34f, 0.06f));
                Colour(signs, Paint.Yellow);
                SignLetters.Write(signs, Routes[i].number, new(x - 1.68f, y, 0.93f), 0.24f, 0.042f, South);
                Colour(body, Paint.Black);
                SignLetters.Write(body, Routes[i].name, new(x + 0.35f, y, 0.95f), 0.17f, 0.028f, South);
            }
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                Solid(Paint.Brown, new(x, 0.46f, 0.72f), new(3.2f, 0.07f, 0.42f));
                Colour(body, Paint.DarkGray);
                foreach (float leg in new[] { -1.3f, 1.3f }) body.Box(new(x + leg, 0.22f, 0.72f), new(0.07f, 0.44f, 0.36f));
            }
            var pole = new Vector3(4.45f, 0f, -1.05f);
            Colour(body, Paint.Metal);
            body.Tube(pole, pole + Vector3.up * 4.9f, 0.06f, 0.06f, 8);
            foreach (Quaternion way in new[] { West, East }) Sign(signs, pole + Vector3.up * 4.3f + way * Vector3.back * 0.08f, 1.9f, 0.8f, Paint.Navy, "LIL-YATA", 0.32f, 0.055f, Paint.WarmWhite, Paint.Yellow, way);
            Look(center, "Shelter", body, LandmarkSheet.Plain);
            Look(center, "Signs", signs, LandmarkSheet.Glowing);
            Lamp(center, new(0f, 2.55f, -0.3f), 11f);

            Vector3 bay = BusStopMaker.OnRoad(map, site.lane);
            var hub = new CityHubs.Hub { name = "Lil-YATA Transit Center", about = "220 Pearl St, all routes", car = bay, bay = bay, carFacing = Mathf.Atan2(site.along.x, site.along.y) * Mathf.Rad2Deg, stop = center.transform.position };
            Mesh yellow = BusStopMaker.Bay(map, hub);
            meshes.Add(yellow);
            BusStopMaker.Part(center.transform, "Bay", yellow).transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return hub;

            void Solid(Paint paint, Vector3 middle, Vector3 size)
            {
                Colour(body, paint);
                body.Box(middle, size);
                Wall(center, middle, size);
            }
        }
    }
}
