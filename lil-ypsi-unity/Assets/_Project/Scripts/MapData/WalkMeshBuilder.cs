using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Turns sidewalks into raised strips with a curb on both sides, and crosswalks into painted bars.
    /// Sidewalks are joined into one mesh per square of the map, like the buildings.
    /// </summary>
    public static class WalkMeshBuilder
    {
        const float SquareSize = 300f;
        const float CurbDepth = 0.35f; // how far the sides reach down into the ground
        const float SlabLength = 1.5f; // one concrete slab per repeat of the texture
        const float BarWidth = 0.45f, BarGap = 0.65f;

        /// <param name="height">Height of the top of the sidewalk at a spot.</param>
        public static List<Mesh> Sidewalks(CityWalks city, Func<Vector2, float> height)
        {
            var squares = new SortedDictionary<(int, int), Shape>();
            foreach (CityWalks.Walk walk in city.sidewalks)
            {
                Vector2 at = walk.points[0];
                var key = (Mathf.FloorToInt(at.x / SquareSize), Mathf.FloorToInt(at.y / SquareSize));
                if (!squares.TryGetValue(key, out Shape shape)) squares[key] = shape = new Shape();
                Strip(shape, walk, height);
            }
            var meshes = new List<Mesh>();
            foreach (KeyValuePair<(int x, int y), Shape> s in squares) meshes.Add(s.Value.ToMesh($"Sidewalks {s.Key.x},{s.Key.y}"));
            return meshes;
        }

        /// <param name="height">Height of the paint at a spot.</param>
        public static Mesh Crosswalks(CityWalks city, Func<Vector2, float> height)
        {
            var shape = new Shape();
            foreach (CityWalks.Walk walk in city.crosswalks)
                for (int i = 1; i < walk.points.Length; i++)
                {
                    Vector2 from = walk.points[i - 1], to = walk.points[i], along = (to - from).normalized;
                    Vector2 side = new Vector2(along.y, -along.x) * (walk.width / 2f);
                    float length = Vector2.Distance(from, to);
                    int bars = Mathf.FloorToInt((length + BarGap) / (BarWidth + BarGap));
                    float start = (length - bars * (BarWidth + BarGap) + BarGap) / 2f;
                    for (int b = 0; b < bars; b++)
                    {
                        Vector2 near = from + along * (start + b * (BarWidth + BarGap)), far = near + along * BarWidth;
                        // Two pieces across, so the bar follows the shape of the road.
                        for (int half = -1; half <= 0; half++)
                        {
                            Vector2 left = side * half, right = side * (half + 1);
                            shape.Quad(At(near + left), At(far + left), At(far + right), At(near + right), Vector3.up);
                        }
                    }
                }
            return shape.ToMesh("Crosswalks");

            Vector3 At(Vector2 p) => new(p.x, height(p), p.y);
        }

        static void Strip(Shape shape, CityWalks.Walk walk, Func<Vector2, float> height)
        {
            Vector2[] points = walk.points;
            float travelled = 0f;
            Vector3 lastLeft = default, lastRight = default;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 before = i > 0 ? (points[i] - points[i - 1]).normalized : Vector2.zero;
                Vector2 after = i < points.Length - 1 ? (points[i + 1] - points[i]).normalized : Vector2.zero;
                Vector2 along = (before + after).normalized;
                if (along == Vector2.zero) along = before == Vector2.zero ? after : before;
                float stretch = 1f / Mathf.Max(0.6f, Vector2.Dot(along, i > 0 ? before : after));
                Vector2 side = new Vector2(along.y, -along.x) * (walk.width / 2f * stretch);
                Vector2 l = points[i] - side, r = points[i] + side;
                Vector3 left = new(l.x, height(l), l.y), right = new(r.x, height(r), r.y);
                Vector3 outward = new Vector3(side.x, 0f, side.y).normalized, down = Vector3.down * CurbDepth;

                if (i == 0) shape.Quad(right + down, left + down, left, right, new Vector3(-along.x, 0f, -along.y));
                else
                {
                    float next = travelled + Vector2.Distance(points[i - 1], points[i]) / SlabLength;
                    shape.Quad(lastLeft, left, right, lastRight, Vector3.up, travelled, next);
                    shape.Quad(lastRight, right, right + down, lastRight + down, outward, travelled, next);
                    shape.Quad(left, lastLeft, lastLeft + down, left + down, -outward, next, travelled);
                    travelled = next;
                    if (i == points.Length - 1) shape.Quad(left + down, right + down, right, left, new Vector3(along.x, 0f, along.y));
                }
                lastLeft = left;
                lastRight = right;
            }
        }

        class Shape
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> triangles = new();

            // Corners clockwise, seen from the side that should show.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float vStart = 0.5f, float vEnd = 0.5f)
            {
                int v = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                normals.AddRange(new[] { normal, normal, normal, normal });
                uvs.AddRange(new[] { new Vector2(0f, vStart), new Vector2(0f, vEnd), new Vector2(1f, vEnd), new Vector2(1f, vStart) });
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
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
