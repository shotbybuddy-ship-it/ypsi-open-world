using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.Zones;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Paint = LilYpsi.EditorTools.LandmarkSheet.Paint;
using Piece = LilYpsi.EditorTools.BusStopMaker.Piece;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Place The Red Zones. Saves the edges of the red zones, finds open ground for the crate and its crew
    /// in each, and builds the signs and red lines where roads cross the edge. It only reads the finished map. After it, run
    /// Build The Menus And Minimap. The edges, pay and crews are made up for the game.
    /// </summary>
    public static class RedZoneMaker
    {
        public const string ZonesPath = MapFiles.Folder + "YpsiRedZones.asset", PrefabPath = "Assets/_Project/Prefabs/YpsiRedZones.prefab";
        const string MeshPath = MapFiles.Folder + "YpsiRedZoneMeshes.asset", LightPath = "Assets/_Project/Data/RedZoneLight.asset";

        // The same order as CREWS in Server/world.js. Part of the South Side, part of West Willow, and Sycamore Meadows.
        static readonly (string area, int crew, int armed, int pay, Vector2[] edge)[] Plans =
        {
            ("Sycamore Meadows", 4, 2, 650, new Vector2[] { new(1720f, 2700f), new(1900f, 2880f), new(2300f, 2860f), new(2500f, 2640f), new(2480f, 2320f), new(2240f, 2120f), new(1900f, 2140f), new(1710f, 2380f) }),
            ("South Side", 3, 1, 450, new Vector2[] { new(-1280f, -1560f), new(-1000f, -1520f), new(-700f, -1540f), new(-660f, -1760f), new(-760f, -1980f), new(-1060f, -2040f), new(-1300f, -1900f) }),
            ("West Willow", 3, 1, 450, new Vector2[] { new(3530f, -1380f), new(3800f, -1300f), new(3960f, -1480f), new(3940f, -1800f), new(3720f, -1960f), new(3500f, -1860f), new(3510f, -1600f) }),
        };
        const float FromStop = 160f, FromHouse = 70f, FromEdge = 70f, CrewAway = 4.6f, PaintHeight = 0.115f, SignBack = 1.9f;

        [MenuItem("Lil Ypsi/Place The Red Zones")]
        public static void Make()
        {
            var map = new BusStopMaker.Chunks();
            CityHubs.Hub[] stops = AssetDatabase.LoadAssetAtPath<CityHubs>(BusStopMaker.HubsPath).hubs;
            CrimeSpots crime = AssetDatabase.LoadAssetAtPath<CrimeSpots>(CrimeMaker.SpotsPath);
            var zones = ScriptableObject.CreateInstance<RedZones>();
            var root = new GameObject("YpsiRedZones") { isStatic = true, layer = ChunkStreamer.Layer };
            Mesh sign = Sign(), crate = Crate(), goods = Goods();
            var meshes = new List<Mesh> { sign, crate, goods };
            var made = new List<RedZones.Zone>();
            foreach (var plan in Plans)
            {
                var zone = new RedZones.Zone { area = plan.area, edge = plan.edge, armed = plan.armed, pay = plan.pay };
                var around = new CrimeMaker.Around(map, zone.Middle, 4);
                FindStash(map, around, zone, plan.crew, stops, crime);
                int number = made.Count;
                made.Add(zone);

                Transform box = BusStopMaker.Part(root.transform, "Crate " + number, crate).transform;
                box.SetPositionAndRotation(zone.stash, Quaternion.Euler(0f, zone.stashFacing, 0f));
                var wall = box.gameObject.AddComponent<BoxCollider>();
                (wall.center, wall.size) = (new(0f, 0.45f, 0f), new(1.5f, 0.9f, 1f));
                GameObject full = BusStopMaker.Part(box, "Goods " + number, goods); // gone when somebody took it
                full.isStatic = false;

                int crossings = 0, signs = 0;
                foreach ((Piece road, Vector2 at) in Crossings(zone.edge, around))
                {
                    Vector2 way = (road.b - road.a).normalized;
                    if (!ZoneEdge.Inside(zone.edge, at + way * 4f)) way = -way; // into the zone
                    Mesh line = Line(map, road, at, way, $"Line {number} {crossings}");
                    meshes.Add(line);
                    BusStopMaker.Part(root.transform, line.name, line);
                    crossings++;
                    if (SignSpot(map, around, road, at, way) is not Vector3 foot) continue;
                    BusStopMaker.Part(root.transform, $"Sign {number} {signs++}", sign).transform.SetPositionAndRotation(foot, Quaternion.LookRotation(new Vector3(-way.x, 0f, -way.y)));
                }
                int homes = around.buildings.Count(b => ZoneEdge.Inside(zone.edge, b.outline[0]));
                Debug.Log($"[Zones] {plan.area}: stash {zone.stash}, {crossings} roads cross the edge, {signs} signs, {homes} buildings inside");
                if (crossings == 0 || homes < 10) throw new Exception(plan.area + " is not where the houses are");
            }
            zones.zones = made.ToArray();
            MapFiles.SaveMeshes(meshes, MeshPath);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            MapFiles.Save(zones, ZonesPath);
            AssetDatabase.SaveAssets();
        }

        // ---- Finding a good spot ----

        // Open ground as close to the middle as there is: off the road but not far from one, away from homes, trees, bus stops and houses to rob.
        static void FindStash(BusStopMaker.Chunks map, CrimeMaker.Around all, RedZones.Zone zone, int crew, CityHubs.Hub[] stops, CrimeSpots crime)
        {
            Vector2 middle = zone.Middle;
            for (float ring = 0f; ring < 450f; ring += 8f)
                for (int i = 0, count = Mathf.Max(1, Mathf.RoundToInt(ring * Mathf.PI * 2f / 8f)); i < count; i++)
                {
                    Vector2 p = middle + Turned(i * 360f / count) * ring;
                    if (!ZoneEdge.Inside(zone.edge, p) || ZoneEdge.Away(zone.edge, p) < FromEdge) continue;
                    if (stops.Any(s => Vector2.Distance(Flat(s.stop), p) < FromStop) || crime.houses.Any(h => Vector2.Distance(Flat(h.door), p) < FromHouse)) continue;
                    CrimeMaker.Around near = all.Only(p, 45f);
                    if (!Open(near, p, 3f, 9f) || !near.OnRoad(p, 32f)) continue;
                    float turn = Enumerable.Range(0, 12).Select(k => k * 30f).Cast<float?>().FirstOrDefault(t => Enumerable.Range(0, crew).All(k => Open(near, Place(p, t.Value, k, crew), 1.5f, 4f))) ?? -1f;
                    if (turn < 0f) continue;
                    Vector2[] stand = Enumerable.Range(0, crew).Select(k => Place(p, turn, k, crew)).ToArray();
                    float[] heights = stand.Append(p).Select(q => map.At(q).Ground(q)).ToArray();
                    if (heights.Max() - heights.Min() > 0.7f) continue;
                    zone.stash = Up(map, p);
                    Piece street = near.roads.OrderBy(r => BusStopMaker.Away(r, p)).First();
                    Vector2 along = (street.b - street.a).normalized;
                    zone.stashFacing = Mathf.Atan2(-along.y, along.x) * Mathf.Rad2Deg;
                    zone.crew = stand.Select(q => Up(map, q)).ToArray();
                    return;
                }
            throw new Exception("No open ground in " + zone.area);

            bool Open(CrimeMaker.Around near, Vector2 p, float road, float wall) => near.Dry(p) && !near.OnRoad(p, road) && !near.NearTree(p, 2.2f) && !near.NearWall(p, wall) && !near.Special(p) && !near.walks.Any(w => BusStopMaker.Away(w, p) < w.width / 2f + 1.3f);
        }

        static Vector2 Place(Vector2 p, float turn, int k, int crew) => p + Turned(turn + k * 360f / crew) * CrewAway;
        static Vector2 Turned(float degrees) => new(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));
        static Vector2 Flat(Vector3 p) => new(p.x, p.z);
        static Vector3 Up(BusStopMaker.Chunks map, Vector2 p) => new(p.x, map.At(p).Ground(p), p.y);

        // Where the edge goes over a road.
        static IEnumerable<(Piece road, Vector2 at)> Crossings(Vector2[] edge, CrimeMaker.Around around)
        {
            var found = new List<Vector2>();
            foreach (Piece road in around.roads)
            {
                string street = around.Street(road);
                if (road.bridge >= 0 || street.Contains("-") || street.StartsWith("Ramp") || street.StartsWith("Runway") || street.StartsWith("Taxiway") || (road.b - road.a).sqrMagnitude < 0.01f) continue;
                for (int i = 0, j = edge.Length - 1; i < edge.Length; j = i++)
                {
                    Vector2 r = road.b - road.a, s = edge[i] - edge[j], q = edge[j] - road.a;
                    float cross = r.x * s.y - r.y * s.x;
                    if (Mathf.Abs(cross) < 1e-4f) continue;
                    float t = (q.x * s.y - q.y * s.x) / cross, u = (q.x * r.y - q.y * r.x) / cross;
                    Vector2 at = road.a + r * t;
                    if (t is < 0f or > 1f || u is < 0f or > 1f || found.Any(f => Vector2.Distance(f, at) < 3f)) continue;
                    found.Add(at);
                    yield return (road, at);
                }
            }
        }

        // On the right when driving in, a bit before or after the line when a tree is in the way.
        static Vector3? SignSpot(BusStopMaker.Chunks map, CrimeMaker.Around all, Piece road, Vector2 at, Vector2 way)
        {
            var right = new Vector2(way.y, -way.x);
            CrimeMaker.Around near = all.Only(at, 40f);
            foreach (int side in new[] { 1, -1 })
                foreach (float along in new[] { 0f, -3f, 3f, -6f, 6f, -10f, 10f })
                {
                    Vector2 p = at + way * along + right * (side * (road.width / 2f + SignBack));
                    if (near.Dry(p) && !near.OnRoad(p, 0.9f) && !near.NearTree(p, 1.6f) && !near.NearWall(p, 1.5f) && !near.Special(p) && !near.walks.Any(w => BusStopMaker.Away(w, p) < w.width / 2f + 0.3f)) return Up(map, p);
                }
            return null;
        }

        // ---- The models ----

        // A red and white line over the whole road. It follows the road's height.
        static Mesh Line(BusStopMaker.Chunks map, Piece road, Vector2 at, Vector2 way, string name)
        {
            var shape = new SolidShape();
            var right = new Vector2(way.y, -way.x);
            float half = road.width / 2f - 0.15f;
            int parts = Mathf.Max(4, Mathf.RoundToInt(half * 2f));
            for (int i = 0; i < parts; i++)
                foreach (int row in new[] { 0, 1 })
                {
                    shape.colour = LandmarkSheet.At((i + row) % 2 == 0 ? Paint.Red : Paint.White);
                    float a = Mathf.Lerp(-half, half, (float)i / parts), b = Mathf.Lerp(-half, half, (i + 1f) / parts), from = row * 0.45f - 0.45f, to = from + 0.45f;
                    shape.Quad(On(a, from), On(a, to), On(b, to), On(b, from), Vector3.up);
                }
            return shape.ToMesh(name);

            Vector3 On(float across, float forward)
            {
                Vector2 p = at + right * across + way * forward;
                return new Vector3(p.x, map.At(p).Surface(p) + PaintHeight, p.y);
            }
        }

        // Read from both ways. Who drives in sees RED ZONE. +z is out of the zone.
        static Mesh Sign()
        {
            var shape = new SolidShape();
            Colour(Paint.Metal);
            foreach (float x in new[] { -0.62f, 0.62f }) shape.Tube(new(x, -0.3f, 0f), new(x, 3f, 0f), 0.04f, 0.04f, 8);
            Colour(Paint.White);
            shape.Box(new(0f, 2.42f, 0f), new(1.72f, 1.16f, 0.05f));
            Colour(Paint.Red);
            shape.Box(new(0f, 2.42f, 0.01f), new(1.62f, 1.06f, 0.06f));
            Colour(Paint.DarkGray);
            shape.Box(new(0f, 2.42f, -0.012f), new(1.62f, 1.06f, 0.06f));
            Colour(Paint.White);
            SignLetters.Write(shape, "RED ZONE", new(0f, 2.64f, 0.05f), 0.3f, 0.055f, Quaternion.Euler(0f, 180f, 0f));
            Colour(Paint.Yellow);
            SignLetters.Write(shape, "HIGH RISK HIGH PAY", new(0f, 2.16f, 0.05f), 0.115f, 0.02f, Quaternion.Euler(0f, 180f, 0f));
            Colour(Paint.White);
            SignLetters.Write(shape, "ZONE ENDS", new(0f, 2.42f, -0.052f), 0.26f, 0.045f, Quaternion.identity);
            return shape.ToMesh("Red zone sign");

            void Colour(Paint paint) => shape.colour = LandmarkSheet.At(paint);
        }

        static Mesh Crate()
        {
            var shape = new SolidShape { colour = LandmarkSheet.At(Paint.Brown) };
            foreach (float z in new[] { -0.4f, 0f, 0.4f }) shape.Box(new(0f, 0.02f, z), new(1.6f, 0.24f, 0.12f));
            shape.Box(new(0f, 0.17f, 0f), new(1.6f, 0.06f, 1.1f));
            // Open at the top: four walls and a floor.
            foreach (int side in new[] { -1, 1 })
            {
                shape.colour = LandmarkSheet.At(Paint.Brown);
                shape.Box(new(0f, 0.53f, side * 0.45f), new(1.4f, 0.66f, 0.06f));
                shape.Box(new(side * 0.67f, 0.53f, 0f), new(0.06f, 0.66f, 0.84f));
                shape.colour = LandmarkSheet.At(Paint.DarkGray);
                foreach (float x in new[] { -0.66f, 0.66f }) shape.Box(new(x, 0.53f, side * 0.485f), new(0.1f, 0.68f, 0.02f));
                shape.Box(new(0f, 0.53f, side * 0.485f), new(1.4f, 0.09f, 0.02f));
            }
            shape.colour = LandmarkSheet.At(Paint.Brown);
            shape.Box(new(0.95f, 0.4f, -0.1f), new(0.05f, 0.9f, 0.8f), Quaternion.Euler(0f, 0f, 18f)); // the lid leans on it
            return shape.ToMesh("Stash crate");
        }

        static Mesh Goods()
        {
            var shape = new SolidShape { colour = LandmarkSheet.At(Paint.Navy) };
            shape.Tube(new(-0.5f, 0.74f, 0.12f), new(0.2f, 0.74f, 0.12f), 0.2f, 0.2f, 12);
            shape.colour = LandmarkSheet.At(Paint.DarkGray);
            foreach (float x in new[] { -0.35f, 0.05f }) shape.Tube(new(x, 0.74f, 0.12f), new(x + 0.05f, 0.74f, 0.12f), 0.21f, 0.21f, 12);
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = new(-0.42f + i % 4 * 0.2f, 0.62f + i / 4 * 0.09f, -0.24f);
                shape.colour = LandmarkSheet.At(Paint.Green);
                shape.Box(at, new(0.17f, 0.08f, 0.3f));
                shape.colour = LandmarkSheet.At(Paint.Cream);
                shape.Box(at, new(0.175f, 0.085f, 0.06f));
            }
            shape.colour = LandmarkSheet.At(Paint.Yellow);
            shape.Box(new(0.43f, 0.66f, 0f), new(0.3f, 0.26f, 0.5f));
            return shape.ToMesh("Stash goods");
        }

        // ---- The scene ----

        /// <summary>Puts the signs and the manager in the open scene. ScreenMaker connects the rest.</summary>
        internal static RedZoneManager AddToScene()
        {
            var place = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            var map = AssetDatabase.LoadAssetAtPath<RedZones>(ZonesPath);
            var zones = new GameObject("Red zones").AddComponent<RedZoneManager>();
            Mesh ring = CrimeMaker.Ring("Crate light", 2.3f, 60f);
            MapFiles.SaveMeshes(new[] { ring }, LightPath);
            var light = new GameObject(ring.name, typeof(MeshFilter), typeof(MeshRenderer));
            light.transform.SetParent(zones.transform);
            light.GetComponent<MeshFilter>().sharedMesh = ring;
            var look = light.GetComponent<MeshRenderer>();
            look.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/YberBeacon.mat");
            (look.shadowCastingMode, look.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
            var fields = new SerializedObject(zones);
            fields.FindProperty("map").objectReferenceValue = map;
            fields.FindProperty("crateLight").objectReferenceValue = look;
            SerializedProperty goods = fields.FindProperty("goods");
            goods.arraySize = map.zones.Length;
            for (int i = 0; i < map.zones.Length; i++) goods.GetArrayElementAtIndex(i).objectReferenceValue = place.transform.Find($"Crate {i}/Goods {i}").gameObject;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return zones;
        }
    }
}
