using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.MapData
{
    /// <summary>Turns road centre lines and painted lines into one mesh that follows the ground.</summary>
    public class RoadMeshBuilder
    {
        const int CapSides = 16;
        const float LargestPiece = 3f; // short pieces hug the hills

        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();
        Func<Vector2, float> height;

        /// <param name="roundStart">A round end fills the notch where two roads meet at an angle.</param>
        /// <param name="height">Height of the surface at a spot.</param>
        public void Road(Vector2[] points, float width, bool roundStart, bool roundEnd, Func<Vector2, float> height)
        {
            this.height = height;
            Strip(points, width);
            if (roundStart) Disc(points[0], width / 2f);
            if (roundEnd) Disc(points[^1], width / 2f);
        }

        void Strip(Vector2[] corners, float width)
        {
            List<Vector2> points = Shorten(corners);
            int columns = Mathf.Max(1, Mathf.CeilToInt(width / LargestPiece));
            int first = vertices.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 before = i > 0 ? (points[i] - points[i - 1]).normalized : Vector2.zero;
                Vector2 after = i < points.Count - 1 ? (points[i + 1] - points[i]).normalized : Vector2.zero;
                Vector2 along = (before + after).normalized;
                if (along == Vector2.zero) along = after;
                // On a bend, reach out further so the road keeps its width. Capped for sharp corners.
                float stretch = 1f / Mathf.Max(0.5f, Vector2.Dot(along, i > 0 ? before : after));
                Vector2 right = new Vector2(along.y, -along.x) * (width / 2f * stretch);
                for (int c = 0; c <= columns; c++) Add(points[i] + right * (2f * c / columns - 1f));
                if (i == 0) continue;
                for (int c = 0; c < columns; c++)
                {
                    int v = first + i * (columns + 1) + c, back = v - columns - 1;
                    Triangle(back, v, back + 1);
                    Triangle(back + 1, v, v + 1);
                }
            }
        }

        static List<Vector2> Shorten(Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
            {
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(corners[i - 1], corners[i]) / LargestPiece));
                for (int k = 1; k <= pieces; k++) points.Add(Vector2.Lerp(corners[i - 1], corners[i], (float)k / pieces));
            }
            return points;
        }

        void Disc(Vector2 centre, float radius)
        {
            int first = vertices.Count;
            Add(centre);
            for (int i = 0; i < CapSides; i++)
            {
                float angle = i * Mathf.PI * 2f / CapSides;
                Add(centre + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius);
                Triangle(first, first + 1 + i, first + 1 + (i + 1) % CapSides);
            }
        }

        void Add(Vector2 p)
        {
            vertices.Add(new Vector3(p.x, height(p), p.y));
            normals.Add(new Vector3(height(p + Vector2.left) - height(p + Vector2.right), 2f, height(p + Vector2.down) - height(p + Vector2.up)).normalized);
            uvs.Add(p); // in metres
        }

        void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>Null when nothing was added.</summary>
        public Mesh ToMesh(string name)
        {
            if (triangles.Count == 0) return null;
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
