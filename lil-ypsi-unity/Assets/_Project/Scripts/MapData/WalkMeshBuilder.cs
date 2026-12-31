using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Turns sidewalks into raised strips with a curb on both sides, and crosswalks into painted bars.
    /// Sidewalks are joined into one mesh per chunk of the map, like the buildings.
    /// </summary>
    public class WalkMeshBuilder
    {
        const float CurbDepth = 0.35f; // how far the sides reach down into the ground
        const float SlabLength = 1.5f; // one concrete slab per repeat of the texture
        const float BarWidth = 0.45f, BarGap = 0.65f;

        readonly Shape shape = new();

        /// <param name="height">Height of the top of the sidewalk at a spot.</param>
        public void Sidewalk(Vector2[] points, float width, Func<Vector2, float> height)
        {
            float travelled = 0f;
            Vector3 lastLeft = default, lastRight = default;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 before = i > 0 ? (points[i] - points[i - 1]).normalized : Vector2.zero;
                Vector2 after = i < points.Length - 1 ? (points[i + 1] - points[i]).normalized : Vector2.zero;
                Vector2 along = (before + after).normalized;
                if (along == Vector2.zero) along = before == Vector2.zero ? after : before;
                float stretch = 1f / Mathf.Max(0.6f, Vector2.Dot(along, i > 0 ? before : after));
                Vector2 side = new Vector2(along.y, -along.x) * (width / 2f * stretch);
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

        /// <param name="height">Height of the paint at a spot.</param>
        public void Crosswalk(Vector2[] points, float width, Func<Vector2, float> height)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 from = points[i - 1], to = points[i], along = (to - from).normalized;
                Vector2 side = new Vector2(along.y, -along.x) * (width / 2f);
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

            Vector3 At(Vector2 p) => new(p.x, height(p), p.y);
        }

        /// <summary>Null when nothing was added.</summary>
        public Mesh ToMesh(string name) => shape.ToMesh(name);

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
                if (triangles.Count == 0) return null;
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
