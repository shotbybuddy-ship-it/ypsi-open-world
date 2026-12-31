using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Sidewalks. Reads the real sidewalks and painted crosswalks and
    /// rebuilds the YpsiWalks prefab. Road widths are estimates, so a sidewalk that would touch the
    /// road is moved out to its edge, and pieces that cross a road are left out.
    /// </summary>
    public static class WalkImporter
    {
        const string DataPath = MapFiles.Folder + "YpsiWalks.asset";
        const string MeshPath = MapFiles.Folder + "YpsiWalkMeshes.asset";
        const string PrefabPath = "Assets/_Project/Prefabs/YpsiWalks.prefab";
        const float SidewalkHeight = 0.13f, PaintHeight = 0.11f; // above the ground
        const float Piece = 2f, Narrowest = 1.2f, UnknownWidth = 3f;
        const float RoadGap = 0.05f, BesideBridge = 4f;

        [MenuItem("Lil Ypsi/Import Ypsi Sidewalks")]
        public static void Import()
        {
            var ground = new GroundHeights();
            var roads = new RoadFinder(RoadImporter.ReadRoads());
            var sidewalks = new List<CityWalks.Walk>();
            var crosswalks = new List<CityWalks.Walk>();
            foreach (JToken json in MapFiles.ReadWorld()["walks"])
            {
                List<Vector2> points = MapFiles.Points(json["p"]);
                if (points.Count < 2) continue;
                float width = Mathf.Max((float)json["w"], Narrowest);
                switch ((string)json["t"])
                {
                    case "sidewalk": sidewalks.AddRange(ClearOfRoads(Shorten(points), width, roads, ground)); break;
                    case "crosswalk_painted":
                        crosswalks.AddRange(OnRoad(Shorten(points, 0.5f), (float)json["w"] < Narrowest ? UnknownWidth : width, roads)); break;
                }
            }

            foreach (GroundHeights.Bridge b in ground.Bridges) sidewalks.AddRange(OnBridge(b, roads));

            var city = ScriptableObject.CreateInstance<CityWalks>();
            city.cityName = "Ypsi";
            city.sidewalks = sidewalks.ToArray();
            city.crosswalks = crosswalks.ToArray();
            List<Mesh> meshes = WalkMeshBuilder.Sidewalks(city, p => ground.Road(p) + SidewalkHeight);
            Mesh paint = WalkMeshBuilder.Crosswalks(city, p => ground.Road(p) + PaintHeight);
            MapFiles.Save(city, DataPath);
            MapFiles.SaveMeshes(meshes.Append(paint), MeshPath);

            var root = new GameObject("YpsiWalks") { isStatic = true };
            foreach (Mesh mesh in meshes) Add(mesh, "Sidewalk").AddComponent<MeshCollider>().sharedMesh = mesh;
            Add(paint, "CrosswalkPaint");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Walks] {sidewalks.Count} sidewalk pieces, {sidewalks.Sum(Length) / 1000f:F1} km, {crosswalks.Count} painted crosswalks, " +
                      $"{meshes.Count} squares, {meshes.Sum(m => m.vertexCount)} points");

            GameObject Add(Mesh mesh, string material)
            {
                var part = new GameObject(mesh.name) { isStatic = true };
                part.transform.SetParent(root.transform);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{material}.mat");
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return part;
            }
        }

        static float Length(CityWalks.Walk walk) => walk.points.Zip(walk.points.Skip(1), Vector2.Distance).Sum();

        // Splits one sidewalk into the runs that are off the road, each moved clear of it.
        static IEnumerable<CityWalks.Walk> ClearOfRoads(List<Vector2> points, float width, RoadFinder roads, GroundHeights ground)
        {
            var run = new List<Vector2>();
            foreach (Vector2 p in points)
            {
                bool usable = roads.MoveClear(p, width / 2f + RoadGap, out Vector2 clear) && ground.Road(clear) > GroundHeights.WaterLevel + 0.5f
                              && !ground.Bridges.Any(b => b.IsNear(clear, BesideBridge, out _));
                // A big sideways jump means it was moved around a corner. Start a new run there.
                bool joins = usable && (run.Count == 0 || Vector2.Distance(run[^1], clear) < Piece * 1.8f);
                if (!joins)
                {
                    if (run.Count > 1) yield return new CityWalks.Walk { width = width, points = Simplify(run, width, ground) };
                    run.Clear();
                }
                if (usable && (run.Count == 0 || Vector2.Distance(run[^1], clear) > 0.1f)) run.Add(clear);
            }
            if (run.Count > 1) yield return new CityWalks.Walk { width = width, points = Simplify(run, width, ground) };
        }

        // Bridges get their own sidewalks along the railings. A bridge can sit at a slight angle to its
        // road, so this picks the widest walk that stays off the road for most of the way.
        static IEnumerable<CityWalks.Walk> OnBridge(GroundHeights.Bridge b, RoadFinder roads)
        {
            const float railing = 0.35f, gap = 0.1f, narrowest = 0.8f, mostOfTheWay = 0.8f;
            Vector2 along = (b.to - b.from).normalized, right = new(along.y, -along.x);
            float length = Vector2.Distance(b.from, b.to);
            foreach (int side in new[] { -1, 1 })
                for (float width = (b.width - b.roadWidth) / 2f - railing; width >= narrowest; width -= 0.1f)
                {
                    Vector2 middle = right * (side * (b.width / 2f - railing - gap - width / 2f));
                    List<Vector2> clear = Shorten(new List<Vector2> { b.from + middle, b.to + middle })
                        .Where(p => roads.EdgeDistance(p) > width / 2f + RoadGap).ToList();
                    if (clear.Count < 2 || Vector2.Distance(clear[0], clear[^1]) < length * mostOfTheWay) continue;
                    yield return new CityWalks.Walk { width = width, points = clear.ToArray() };
                    break;
                }
        }

        // Leaves out points that hardly change the line or its height.
        static Vector2[] Simplify(List<Vector2> run, float width, GroundHeights ground)
        {
            const float longest = 12f, flat = 0.03f;
            var keep = new List<Vector2> { run[0] };
            for (int start = 0, end = 1; end < run.Count; end++)
            {
                if (end < run.Count - 1 && Straight(start, end + 1)) continue;
                keep.Add(run[end]);
                start = end;
            }
            return keep.ToArray();

            bool Straight(int from, int to)
            {
                Vector2 a = run[from], b = run[to];
                float length = Vector2.Distance(a, b);
                if (length > longest || length < 0.1f) return false;
                for (int i = from + 1; i < to; i++)
                {
                    float t = Vector2.Dot(run[i] - a, b - a) / (length * length);
                    if (Vector2.Distance(Vector2.Lerp(a, b, t), run[i]) > flat) return false;
                    foreach (int edge in new[] { -1, 0, 1 })
                    {
                        Vector2 side = new Vector2(b.y - a.y, a.x - b.x) * (edge * width / 2f / length);
                        if (Mathf.Abs(Mathf.Lerp(ground.Road(a + side), ground.Road(b + side), t) - ground.Road(run[i] + side)) > flat) return false;
                    }
                }
                return true;
            }
        }

        static IEnumerable<CityWalks.Walk> OnRoad(List<Vector2> points, float width, RoadFinder roads)
        {
            var on = points.Where(p => roads.EdgeDistance(p) < -0.3f).ToList();
            if (on.Count > 1 && Vector2.Distance(on[0], on[^1]) > 2f)
                yield return new CityWalks.Walk { width = width, points = new[] { on[0], on[^1] } };
        }

        static List<Vector2> Shorten(List<Vector2> corners, float piece = Piece)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Count; i++)
            {
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(corners[i - 1], corners[i]) / piece));
                for (int k = 1; k <= pieces; k++) points.Add(Vector2.Lerp(corners[i - 1], corners[i], (float)k / pieces));
            }
            return points;
        }
    }
}
