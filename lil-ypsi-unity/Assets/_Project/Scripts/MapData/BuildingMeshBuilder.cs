using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Turns building outlines into solid blocks. Neighbours are joined into one mesh per square of the
    /// map, so the browser draws a few big pieces and can skip the ones out of view.
    /// All colours come from one tiny picture (BuildingColours.png), one pixel per colour.
    /// </summary>
    public static class BuildingMeshBuilder
    {
        public const float SquareSize = 200f;

        // Pixels in BuildingColours.png, left to right.
        const int ColourCount = 16;
        static readonly int[] ShopWalls = { 0, 1, 2, 3 };
        static readonly int[] HomeWalls = { 4, 5, 6, 7, 8, 9 };
        static readonly int[] FlatRoofs = { 10, 11, 12 };
        static readonly int[] HomeRoofs = { 13, 14, 15 };

        public static List<Mesh> Build(CityBuildings city)
        {
            var squares = new SortedDictionary<(int, int), Square>();
            foreach (CityBuildings.Building b in city.buildings)
            {
                Vector2 at = b.outline[0];
                var key = (Mathf.FloorToInt(at.x / SquareSize), Mathf.FloorToInt(at.y / SquareSize));
                if (!squares.TryGetValue(key, out Square square)) squares[key] = square = new Square();
                square.Add(b);
            }

            var meshes = new List<Mesh>();
            foreach (KeyValuePair<(int x, int y), Square> s in squares)
                meshes.Add(s.Value.ToMesh($"Buildings {s.Key.x},{s.Key.y}"));
            return meshes;
        }

        class Square
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> triangles = new();
            readonly List<int> roof = new();

            public void Add(CityBuildings.Building b)
            {
                Vector2[] outline = b.outline;
                float bottom = b.groundHeight - 1f, roofHeight = b.groundHeight + b.height;
                // The same building always gets the same colours.
                int pick = Mathf.Abs(Mathf.RoundToInt(outline[0].x * 7f) + Mathf.RoundToInt(outline[0].y * 13f));
                Vector2 wall = Colour(b.isHome ? HomeWalls : ShopWalls, pick);
                Vector2 top = Colour(b.isHome ? HomeRoofs : FlatRoofs, pick / 7);

                for (int i = 0; i < outline.Length; i++)
                {
                    Vector2 from = outline[i], to = outline[(i + 1) % outline.Length];
                    Vector2 along = (to - from).normalized;
                    var outward = new Vector3(-along.y, 0f, along.x);
                    int v = vertices.Count;
                    Point(to, bottom, outward, wall);
                    Point(to, roofHeight, outward, wall);
                    Point(from, roofHeight, outward, wall);
                    Point(from, bottom, outward, wall);
                    triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
                }

                int first = vertices.Count;
                foreach (Vector2 p in outline) Point(p, roofHeight, Vector3.up, top);
                roof.Clear();
                if (!Polygon.Fill(outline, roof)) Debug.LogWarning($"[Buildings] Odd outline near {outline[0]}, roof may be wrong");
                foreach (int i in roof) triangles.Add(first + i);
            }

            void Point(Vector2 p, float height, Vector3 normal, Vector2 uv)
            {
                vertices.Add(new Vector3(p.x, height, p.y));
                normals.Add(normal);
                uvs.Add(uv);
            }

            static Vector2 Colour(int[] choices, int pick) => new((choices[pick % choices.Length] + 0.5f) / ColourCount, 0.5f);

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
