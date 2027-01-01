using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Paint = LilYpsi.EditorTools.LandmarkSheet.Paint;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Place The Bus Stops. Finds a clear spot beside a real street in each main
    /// neighborhood, saves the list (YpsiHubs) and builds the stops (YpsiBusStops prefab). It only reads the
    /// finished map chunks, so the map itself does not change. The stops and where they stand are made up.
    /// </summary>
    public static class BusStopMaker
    {
        public const string HubsPath = MapFiles.Folder + "YpsiHubs.asset", PrefabPath = "Assets/_Project/Prefabs/YpsiBusStops.prefab";
        const string MeshPath = MapFiles.Folder + "YpsiBusStopMeshes.asset";

        /// <summary>The order here is the order in the menus.</summary>
        static readonly (string name, string about, string street, Vector2 near)[] Places =
        {
            ("Downtown", "Michigan Ave, the middle of the city", "Michigan Ave", new(-400f, -590f)),
            ("Depot Town", "Cross St, close to the river", "Cross St", new(120f, -5f)),
            ("Water Tower / EMU", "Cross St, beside the campus", "Cross St", new(-1080f, -40f)),
            ("South Side", "Harriet St", "Harriet St", new(-1000f, -1440f)),
            ("West Willow", "Tyler Rd, the east side", "Tyler Rd", new(3440f, -1580f)),
            ("Sycamore Meadows", "MacArthur Blvd, up north", "MacArthur Blvd", new(2040f, 2560f)),
            ("Ford Lake", "Down by the water", "Bridge Rd", new(4306f, -4380f)),
            ("Carpenter & Washtenaw", "Washtenaw Ave, far out west", "Washtenaw Ave", new(-5700f, 850f)),
            ("Willow Run Airport", "Out by the hangars", "", new(7930f, -870f)),
        };

        const float Before = 26f, Ahead = 45f; // metres of clear, straight road before and after the stop
        const float Long = 4.2f, Deep = 2f, FromRoad = 1.6f, PadHeight = 0.16f, BayLong = 11f, BayWide = 2.6f, PaintHeight = 0.115f;
        const float FromStart = 60f; // the scene's own starting spot stays free
        static readonly Vector2 SceneStart = new(0f, -15.4f);

        [MenuItem("Lil Ypsi/Place The Bus Stops")]
        public static void Make()
        {
            var map = new Chunks();
            var hubs = ScriptableObject.CreateInstance<CityHubs>();
            hubs.cityName = "Ypsi";
            hubs.hubs = Places.Select(p => Find(map, p.name, p.about, p.street, p.near)).ToArray();

            var root = new GameObject("YpsiBusStops") { isStatic = true, layer = ChunkStreamer.Layer };
            Mesh solid = Solid(), sign = Sign();
            var meshes = new List<Mesh> { solid, sign };
            foreach (CityHubs.Hub hub in hubs.hubs)
            {
                var stop = new GameObject("Bus stop " + hub.name.Replace(" / ", " ")) { isStatic = true, layer = ChunkStreamer.Layer };
                stop.transform.SetParent(root.transform);
                stop.transform.SetPositionAndRotation(hub.stop, Quaternion.Euler(0f, hub.StopFacing, 0f));
                Part(stop.transform, "Shelter", solid).AddComponent<MeshCollider>().sharedMesh = solid;
                Part(stop.transform, "Bus sign", sign); // not solid, like the streetlights, until poles can be knocked down in Phase 5
                Mesh bay = Bay(map, hub);
                meshes.Add(bay);
                Part(stop.transform, "Bay", bay).transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            MapFiles.SaveMeshes(meshes, MeshPath);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            MapFiles.Save(hubs, HubsPath);
            AssetDatabase.SaveAssets();
        }

        internal static GameObject Part(Transform parent, string name, Mesh mesh)
        {
            var part = new GameObject(name) { isStatic = true, layer = ChunkStreamer.Layer };
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = LandmarkSheet.Plain;
            return part;
        }

        // ---- Finding a good spot ----

        internal class Chunks
        {
            readonly Dictionary<Vector2Int, MapChunk> read = new();
            public readonly MapManifest manifest = JsonUtility.FromJson<MapManifest>(File.ReadAllText(ChunkSlicer.Folder + "manifest.json"));

            public MapChunk At(Vector2Int cell)
            {
                if (read.TryGetValue(cell, out MapChunk c)) return c;
                string file = ChunkSlicer.Folder + MapChunk.FileName(cell);
                return read[cell] = File.Exists(file) ? MapChunk.Read(File.ReadAllBytes(file)) : null;
            }

            public MapChunk At(Vector2 p) => At(MapChunk.CellAt(p));

            public IEnumerable<MapChunk> Around(Vector2 p, int reach = 1)
            {
                for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                        if (At(MapChunk.CellAt(p) + new Vector2Int(x, y)) is MapChunk c) yield return c;
            }
        }

        internal struct Piece { public Vector2 a, b; public float width; public int street, bridge; }

        static CityHubs.Hub Find(Chunks map, string name, string about, string street, Vector2 near)
        {
            MapChunk[] around = map.Around(near, 2).ToArray();
            Piece[] roads = around.SelectMany(c => c.roads.Concat(c.runways)).SelectMany(Pieces).ToArray();
            Piece[] walks = around.SelectMany(c => c.sidewalks).SelectMany(Pieces).ToArray();
            Vector2[] crossings = around.SelectMany(c => c.crosswalks).SelectMany(s => s.points).ToArray();
            var buildings = around.SelectMany(c => c.buildings).Select(b => b.outline).ToArray();
            var scenery = around.SelectMany(c => c.scenery).Select(s => (at: new Vector2(s.position.x, s.position.z), room: s.kind < SceneryModels.Trees ? 3.3f : 2.8f)).ToArray();
            (float score, CityHubs.Hub hub, string street) best = (float.MaxValue, null, "");
            foreach (Piece road in roads)
            {
                string called = map.manifest.streets[road.street];
                bool wanted = street != "" ? called == street : called != "" && !called.StartsWith("Ramp") && !called.Contains("-") && !called.StartsWith("Runway") && !called.StartsWith("Taxiway");
                float length = Vector2.Distance(road.a, road.b);
                if (!wanted || road.bridge >= 0 || length < 0.5f) continue;
                for (float s = 0f; s < length; s += 3f)
                    foreach (int way in new[] { 1, -1 })
                    {
                        Vector2 along = (road.b - road.a) / length * way, right = new(along.y, -along.x), p = Vector2.Lerp(road.a, road.b, s / length);
                        float score = Vector2.Distance(p, near);
                        if (score >= best.score) continue;
                        Vector2 stop = p + right * (road.width / 2f + FromRoad), start = p - along * Before;
                        if (walks.Any(w => Away(w, stop) < w.width / 2f + 0.9f)) score += 20f; // better not on the sidewalk
                        if (score >= best.score || !Clear()) continue;
                        Vector2 lane = right * (road.width / 4f), bay = p + right * Mathf.Max(road.width / 2f - BayWide / 2f - 0.2f, road.width / 4f);
                        best = (score, new CityHubs.Hub
                        {
                            name = name, about = about, carFacing = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg,
                            car = OnRoad(map, start + lane), bay = OnRoad(map, bay), stop = new Vector3(stop.x, Corners().Max(q => map.At(q).Ground(q)) + PadHeight, stop.y),
                        }, called);

                        IEnumerable<Vector2> Corners() => new[] { Vector2.zero, new(1f, 1f), new(1f, -1f), new(-1f, 1f), new(-1f, -1f) }.Select(k => stop + along * (k.x * Long / 2f) + right * (k.y * Deep / 2f));

                        bool Clear()
                        {
                            if (Vector2.Distance(p, SceneStart) < FromStart || Vector2.Distance(start, SceneStart) < 12f) return false;
                            // The same street, straight, from where the car starts to well past the stop.
                            for (float d = -Before - 6f; d <= Ahead; d += 6f)
                                if (!roads.Any(r => r.street == road.street && r.bridge < 0 && Away(r, p + along * d) < 1.5f)) return false;
                            if (roads.Any(r => r.street != road.street && Away(r, p) < r.width / 2f + 14f)) return false;
                            if (Corners().Any(q => roads.Any(r => Away(r, q) < r.width / 2f + 0.4f))) return false;
                            if (crossings.Any(c => Vector2.Distance(c, p) < BayLong / 2f + 8f)) return false;
                            if (scenery.Any(t => Vector2.Distance(t.at, stop) < t.room)) return false;
                            if (buildings.Any(o => Inside(o, stop) || Enumerable.Range(0, o.Length).Any(i => Away(new Piece { a = o[i], b = o[(i + 1) % o.Length] }, stop) < 4f))) return false;
                            if (DinerMaker.NeedsRoom(stop) || LandmarkImporter.Landmarks.Any(l => Vector2.Distance(l.at, stop) < l.room + 4f)) return false;
                            if (Corners().Concat(new[] { start, p }).Any(q => map.At(q) == null || map.At(q).WaterAt(q, out _) || map.At(q).bridges.Any(b => b.IsNear(q, 3f)))) return false;
                            float[] heights = Corners().Select(q => map.At(q).Ground(q)).ToArray();
                            return heights.Max() - heights.Min() < 0.3f && Mathf.Abs(heights[0] - map.At(p).Surface(p)) < 0.35f;
                        }
                    }
            }
            if (best.hub == null) throw new Exception("No room for a bus stop in " + name);
            Debug.Log($"[Bus] {name}: {best.street}, stop at {best.hub.stop}, car at {best.hub.car} facing {best.hub.carFacing:F0}, {best.score:F0} from the middle");
            return best.hub;
        }

        internal static Vector3 OnRoad(Chunks map, Vector2 p) => new(p.x, map.At(p).Surface(p), p.y);

        internal static IEnumerable<Piece> Pieces(MapChunk.Strip s) => Enumerable.Range(1, s.points.Length - 1).Select(i => new Piece { a = s.points[i - 1], b = s.points[i], width = s.width, street = s.street, bridge = s.bridge });

        internal static float Away(Piece s, Vector2 p)
        {
            Vector2 along = s.b - s.a;
            return Vector2.Distance(p, s.a + along * Mathf.Clamp01(Vector2.Dot(p - s.a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f)));
        }

        internal static bool Inside(Vector2[] outline, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                if (outline[i].y > p.y != outline[j].y > p.y && p.x < (outline[j].x - outline[i].x) * (p.y - outline[i].y) / (outline[j].y - outline[i].y) + outline[i].x) inside = !inside;
            return inside;
        }

        // ---- The stop itself. The street is at +z, the floor is y 0. ----

        internal static Mesh Solid()
        {
            var shape = new SolidShape();
            Colour(Paint.Gray);
            shape.Box(new Vector3(0f, -0.4f, 0f), new Vector3(Long, 0.8f, Deep));
            Colour(Paint.DarkGray);
            foreach (float x in new[] { -1.55f, 1.55f })
                foreach (float z in new[] { -0.82f, 0.35f }) shape.Box(new Vector3(x, 1.2f, z), new Vector3(0.08f, 2.4f, 0.08f));
            shape.Box(new Vector3(0f, 0.3f, -0.82f), new Vector3(3.1f, 0.08f, 0.05f));
            shape.Box(new Vector3(0f, 2.2f, -0.82f), new Vector3(3.1f, 0.08f, 0.05f));
            Colour(Paint.Metal);
            shape.Box(new Vector3(0f, 1.25f, -0.82f), new Vector3(3.02f, 1.82f, 0.03f));
            Colour(Paint.Navy);
            shape.Box(new Vector3(0f, 2.46f, -0.2f), new Vector3(3.5f, 0.12f, 1.6f));
            shape.Box(new Vector3(0f, 2.44f, 0.6f), new Vector3(3.5f, 0.34f, 0.06f));
            Colour(Paint.White);
            SignLetters.Write(shape, "LIL-YATA", new Vector3(0f, 2.44f, 0.64f), 0.2f, 0.035f, Quaternion.Euler(0f, 180f, 0f));
            Colour(Paint.Brown);
            shape.Box(new Vector3(-0.2f, 0.46f, -0.52f), new Vector3(2.1f, 0.06f, 0.4f));
            shape.Box(new Vector3(-0.2f, 0.78f, -0.74f), new Vector3(2.1f, 0.3f, 0.05f));
            Colour(Paint.DarkGray);
            foreach (float x in new[] { -1.05f, 0.65f }) shape.Box(new Vector3(x, 0.22f, -0.52f), new Vector3(0.07f, 0.44f, 0.36f));
            return shape.ToMesh("Bus stop");

            void Colour(Paint paint) => shape.colour = LandmarkSheet.At(paint);
        }

        // A tall blue sign, read from both ways along the street.
        internal static Mesh Sign()
        {
            var shape = new SolidShape();
            var foot = new Vector3(-1.95f, 0f, 0.72f);
            shape.colour = LandmarkSheet.At(Paint.Metal);
            shape.Tube(foot, foot + Vector3.up * 3.75f, 0.045f, 0.045f, 8);
            shape.colour = LandmarkSheet.At(Paint.White);
            shape.Box(foot + new Vector3(0f, 3.2f, 0f), new Vector3(0.05f, 1.1f, 1.1f));
            shape.colour = LandmarkSheet.At(Paint.Navy);
            shape.Box(foot + new Vector3(0f, 3.2f, 0f), new Vector3(0.07f, 1f, 1f));
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 face = foot + new Vector3(side * 0.045f, 0f, 0f);
                Quaternion turn = Quaternion.Euler(0f, side * -90f, 0f);
                shape.colour = LandmarkSheet.At(Paint.Yellow);
                SignLetters.Write(shape, "LIL-YATA", face + Vector3.up * 3.47f, 0.15f, 0.028f, turn);
                shape.colour = LandmarkSheet.At(Paint.White);
                SignLetters.Write(shape, "BUS", face + Vector3.up * 3.05f, 0.4f, 0.075f, turn);
            }
            return shape.ToMesh("Bus sign");
        }

        // A yellow box on the road where cars pull up. It follows the road's height.
        internal static Mesh Bay(Chunks map, CityHubs.Hub hub)
        {
            var shape = new SolidShape { colour = LandmarkSheet.At(Paint.Yellow) };
            Vector2 middle = new(hub.bay.x, hub.bay.z), along = new(Mathf.Sin(hub.carFacing * Mathf.Deg2Rad), Mathf.Cos(hub.carFacing * Mathf.Deg2Rad)), right = new(along.y, -along.x);
            const float line = 0.14f, x = BayWide / 2f, z = BayLong / 2f;
            for (float s = -z; s < z - 0.01f; s += 1f)
                foreach (int side in new[] { -1, 1 }) Patch(side * x - line / 2f, side * x + line / 2f, s, s + 1f);
            foreach (int end in new[] { -1, 1 }) Patch(-x, x, end * z - line / 2f, end * z + line / 2f);
            for (float s = -z + 1f; s < z - 1.5f; s += 2f) // slanted lines
                shape.Quad(At(-x, s), At(-x, s + 0.2f), At(x, s + 1.7f), At(x, s + 1.5f), Vector3.up);
            return shape.ToMesh("Bay " + hub.name.Replace(" / ", " "));

            void Patch(float left, float rightEdge, float from, float to) => shape.Quad(At(left, from), At(left, to), At(rightEdge, to), At(rightEdge, from), Vector3.up);
            Vector3 At(float across, float forward)
            {
                Vector2 p = middle + right * across + along * forward;
                return new Vector3(p.x, map.At(p).Surface(p) + PaintHeight, p.y);
            }
        }
    }
}
