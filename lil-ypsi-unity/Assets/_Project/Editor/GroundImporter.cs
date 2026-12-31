using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Ground. Makes the grass, the Huron River and the road bridges,
    /// and rebuilds the YpsiGround prefab.
    /// </summary>
    public static class GroundImporter
    {
        const string MeshPath = MapFiles.Folder + "YpsiGroundMeshes.asset";
        const string PrefabPath = "Assets/_Project/Prefabs/YpsiGround.prefab";

        const int Squares = 1024;
        const float Spacing = 3f, Error = 0.04f;
        const int LargestTriangle = 32, PieceSize = 96; // in squares
        const float UnderRoad = 0.1f; // the grass dips below roads so it never shows through

        [MenuItem("Lil Ypsi/Import Ypsi Ground")]
        public static void Import()
        {
            var ground = new GroundHeights();
            CityRoads.Road[] roads = RoadImporter.ReadRoads();
            Rect area = AreaAround(roads);
            List<Mesh> grass = Grass(ground, roads, area.min);
            Mesh water = Water(ground);
            MapFiles.SaveMeshes(grass.Append(water), MeshPath);

            var root = new GameObject("YpsiGround") { isStatic = true };
            foreach (Mesh mesh in grass)
                Piece(mesh.name, root.transform, mesh, "Grass").AddComponent<MeshCollider>().sharedMesh = mesh;
            Piece("Huron River", root.transform, water, "River");
            var bridges = new GameObject("Bridges") { isStatic = true };
            bridges.transform.SetParent(root.transform);
            foreach (GroundHeights.Bridge b in ground.Bridges) BuildBridge(b, bridges.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Ground] {grass.Count} pieces, {grass.Sum(m => m.vertexCount)} points, {grass.Sum(m => m.triangles.Length / 3)} triangles, area {area}");
        }

        static Rect AreaAround(CityRoads.Road[] roads)
        {
            Vector2 min = roads.SelectMany(r => r.points).Aggregate(Vector2.Min), max = roads.SelectMany(r => r.points).Aggregate(Vector2.Max);
            Vector2 size = Vector2.one * (Squares * Spacing);
            return new Rect((min + max - size) / 2f, size);
        }

        static List<Mesh> Grass(GroundHeights ground, CityRoads.Road[] roads, Vector2 corner)
        {
            const int size = Squares + 1;
            var heights = new float[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                    heights[j * size + i] = ground.Ground(corner + new Vector2(i, j) * Spacing);
            float[] natural = (float[])heights.Clone();
            foreach (int k in PointsUnder(roads, corner, size)) heights[k] -= UnderRoad;

            var pieces = new SortedDictionary<(int, int), (List<Vector3> points, List<Vector3> normals, List<int> triangles, Dictionary<int, int> known)>();
            new AdaptiveGrid(Squares, heights).Build(Error, LargestTriangle, (a, b, c) =>
            {
                var key = ((a.x + b.x + c.x) / 3 / PieceSize, (a.y + b.y + c.y) / 3 / PieceSize);
                if (!pieces.TryGetValue(key, out var piece)) pieces[key] = piece = (new(), new(), new(), new());
                Vector2Int ab = b - a, ac = c - a;
                if (ab.x * ac.y - ab.y * ac.x > 0) (b, c) = (c, b); // face up
                foreach (Vector2Int p in new[] { a, b, c })
                {
                    int k = p.y * size + p.x;
                    if (!piece.known.TryGetValue(k, out int index))
                    {
                        piece.known[k] = index = piece.points.Count;
                        piece.points.Add(new Vector3(corner.x + p.x * Spacing, heights[k], corner.y + p.y * Spacing));
                        piece.normals.Add(Normal(p));
                    }
                    piece.triangles.Add(index);
                }
            });

            return pieces.Select(p =>
            {
                var mesh = new Mesh { name = $"Grass {p.Key.Item1},{p.Key.Item2}" };
                mesh.SetVertices(p.Value.points);
                mesh.SetNormals(p.Value.normals);
                mesh.SetUVs(0, p.Value.points.Select(v => new Vector2(v.x, v.z)).ToList()); // in metres
                mesh.SetTriangles(p.Value.triangles, 0);
                return mesh;
            }).ToList();

            Vector3 Normal(Vector2Int p)
            {
                float At(int x, int y) => natural[Mathf.Clamp(y, 0, Squares) * size + Mathf.Clamp(x, 0, Squares)];
                return new Vector3(At(p.x - 1, p.y) - At(p.x + 1, p.y), 2f * Spacing, At(p.x, p.y - 1) - At(p.x, p.y + 1)).normalized;
            }
        }

        static HashSet<int> PointsUnder(CityRoads.Road[] roads, Vector2 corner, int size)
        {
            var under = new HashSet<int>();
            foreach (CityRoads.Road road in roads)
                for (int s = 1; s < road.points.Length; s++)
                {
                    Vector2 a = (road.points[s - 1] - corner) / Spacing, along = (road.points[s] - corner) / Spacing - a;
                    float reach = road.width / 2f / Spacing + 1.5f;
                    Vector2 low = Vector2.Min(a, a + along) - Vector2.one * reach, high = Vector2.Max(a, a + along) + Vector2.one * reach;
                    for (int j = Mathf.Max(0, Mathf.CeilToInt(low.y)); j <= Mathf.Min(size - 1, high.y); j++)
                        for (int i = Mathf.Max(0, Mathf.CeilToInt(low.x)); i <= Mathf.Min(size - 1, high.x); i++)
                        {
                            var p = new Vector2(i, j);
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / along.sqrMagnitude);
                            if ((a + along * t - p).sqrMagnitude <= reach * reach) under.Add(j * size + i);
                        }
                }
            return under;
        }

        // A flat ribbon from bank to bank. It reaches a little under the land so there is no gap.
        static Mesh Water(GroundHeights ground)
        {
            const int steps = 300;
            Vector2[] west = Even(ground.WestBank, steps), east = Even(ground.EastBank, steps);
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                Vector2 across = (east[i] - west[i]) * 0.06f, w = west[i] - across, e = east[i] + across;
                points.Add(new Vector3(w.x, GroundHeights.WaterLevel, w.y));
                points.Add(new Vector3(e.x, GroundHeights.WaterLevel, e.y));
                if (i == 0) continue;
                int v = i * 2;
                // The banks run north to south, so this order faces up.
                triangles.AddRange(new[] { v - 2, v - 1, v, v - 1, v + 1, v });
            }
            var mesh = new Mesh { name = "Huron River" };
            mesh.SetVertices(points);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, points.Count).ToArray());
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        static Vector2[] Even(Vector2[] line, int steps)
        {
            var distance = new float[line.Length];
            for (int i = 1; i < line.Length; i++) distance[i] = distance[i - 1] + Vector2.Distance(line[i - 1], line[i]);
            var result = new Vector2[steps + 1];
            for (int s = 0, i = 1; s <= steps; s++)
            {
                float d = distance[^1] * s / steps;
                while (i < line.Length - 1 && distance[i] < d) i++;
                result[s] = Vector2.Lerp(line[i - 1], line[i], Mathf.InverseLerp(distance[i - 1], distance[i], d));
            }
            return result;
        }

        static void BuildBridge(GroundHeights.Bridge b, Transform parent)
        {
            const float thickness = 0.9f, wallHeight = 1.1f, wallWidth = 0.35f, pierGap = 16f;
            const float openEnd = 6f; // no wall here, so side streets can join
            Vector3 from = new(b.from.x, b.fromHeight, b.from.y), to = new(b.to.x, b.toHeight, b.to.y);
            var bridge = new GameObject(b.name + " Bridge") { isStatic = true };
            bridge.transform.SetParent(parent);
            bridge.transform.SetPositionAndRotation((from + to) / 2f, Quaternion.LookRotation(to - from));
            float length = Vector3.Distance(from, to);

            Block("Deck", new Vector3(0f, -thickness / 2f, 0f), new Vector3(b.width, thickness, length));
            foreach (int side in new[] { -1, 1 })
                Block("Wall", new Vector3(side * (b.width - wallWidth) / 2f, wallHeight / 2f, 0f), new Vector3(wallWidth, wallHeight, length - openEnd * 2f));
            for (float z = -length / 2f + pierGap; z < length / 2f - pierGap / 2f; z += pierGap)
                Block("Pier", new Vector3(0f, -thickness - 5f, z), new Vector3(b.width - 3f, 10f, 1.4f));

            void Block(string name, Vector3 at, Vector3 size)
            {
                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = name;
                block.isStatic = true;
                block.transform.SetParent(bridge.transform, false);
                block.transform.localPosition = at;
                block.transform.localScale = size;
                block.GetComponent<Renderer>().sharedMaterial = Load("Concrete");
            }
        }

        static GameObject Piece(string name, Transform parent, Mesh mesh, string material)
        {
            var piece = new GameObject(name) { isStatic = true };
            piece.transform.SetParent(parent);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Load(material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return piece;
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{name}.mat");
    }
}
