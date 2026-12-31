using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.MapData
{
    /// <summary>Turns flat shapes, such as an airport apron, into a mesh that follows the ground.</summary>
    public class PavementMeshBuilder
    {
        readonly float square;
        readonly Func<Vector2, float> height;
        readonly Dictionary<Vector2Int, int> known = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();

        /// <param name="square">The shapes are cut along a grid with squares this big.</param>
        public PavementMeshBuilder(float square, Func<Vector2, float> height)
        {
            this.square = square;
            this.height = height;
        }

        /// <summary>The corners must run clockwise, seen from above.</summary>
        public void Triangle(Vector2 a, Vector2 b, Vector2 c)
        {
            var corners = new[] { a, b, c };
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c)) / square, high = Vector2.Max(a, Vector2.Max(b, c)) / square;
            for (int y = Mathf.FloorToInt(low.y); y < high.y; y++)
                for (int x = Mathf.FloorToInt(low.x); x < high.x; x++)
                {
                    List<Vector2> piece = Polygon.Clip(corners, new Rect(x * square, y * square, square, square));
                    for (int i = 2; i < piece.Count; i++)
                    {
                        int p = Point(piece[0]), q = Point(piece[i - 1]), r = Point(piece[i]);
                        if (p == q || q == r || p == r) continue;
                        triangles.Add(p);
                        triangles.Add(q);
                        triangles.Add(r);
                    }
                }
        }

        int Point(Vector2 p)
        {
            Vector2Int key = Vector2Int.RoundToInt(p * 100f);
            if (known.TryGetValue(key, out int index)) return index;
            vertices.Add(new Vector3(p.x, height(p), p.y));
            uvs.Add(p); // in metres
            return known[key] = vertices.Count - 1;
        }

        /// <summary>Null when nothing was added.</summary>
        public Mesh ToMesh(string name)
        {
            if (triangles.Count == 0) return null;
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
