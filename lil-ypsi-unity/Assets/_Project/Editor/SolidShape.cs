using System.Collections.Generic;
using LilYpsi.MapData;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Builds models out of flat faces, boxes, tubes and round blobs. Faces are told which way is
    /// outside, so the order of their corners does not matter.
    /// </summary>
    class SolidShape
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();

        /// <summary>Applied to everything added from now on.</summary>
        public Matrix4x4 place = Matrix4x4.identity;

        /// <summary>Picture position for everything added from now on, unless a face brings its own.</summary>
        public Vector2 colour;

        public int Points => vertices.Count;

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outside)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outside) < 0f) { (b, c) = (c, b); normal = -normal; }
            int v = vertices.Count;
            Point(a, normal, colour);
            Point(b, normal, colour);
            Point(c, normal, colour);
            triangles.AddRange(new[] { v, v + 1, v + 2 });
        }

        /// <summary>Four corners in order round the edge. With a picture, a is its bottom left and c its top right.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outside, Rect? picture = null)
        {
            Vector3 normal = Vector3.Cross(c - a, d - b).normalized;
            bool flip = Vector3.Dot(normal, outside) < 0f;
            if (flip) normal = -normal;
            Rect r = picture ?? new Rect(colour, Vector2.zero);
            int v = vertices.Count;
            Point(a, normal, r.min);
            Point(b, normal, new Vector2(r.xMin, r.yMax));
            Point(c, normal, r.max);
            Point(d, normal, new Vector2(r.xMax, r.yMin));
            triangles.AddRange(flip ? new[] { v, v + 2, v + 1, v, v + 3, v + 2 } : new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
        }

        public void Box(Vector3 centre, Vector3 size, Quaternion? turn = null)
        {
            Quaternion q = turn ?? Quaternion.identity;
            Vector3 x = q * Vector3.right * (size.x / 2f), y = q * Vector3.up * (size.y / 2f), z = q * Vector3.forward * (size.z / 2f);
            foreach ((Vector3 n, Vector3 u, Vector3 v) in new[] { (x, z, y), (y, x, z), (z, x, y) })
                foreach (int side in new[] { -1, 1 })
                    Quad(centre + n * side - u - v, centre + n * side - u + v, centre + n * side + u + v, centre + n * side + u - v, n * side);
        }

        /// <summary>A round tube or cone, with closed ends.</summary>
        public void Tube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides, bool ends = true)
        {
            Vector3 along = (to - from).normalized, x = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(along, x);
            int v = vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 out1 = x * Mathf.Cos(angle) + y * Mathf.Sin(angle);
                Point(from + out1 * fromRadius, out1, colour);
                Point(to + out1 * toRadius, out1, colour);
                if (i == 0) continue;
                int k = v + i * 2;
                Face(k - 2, k - 1, k + 1, out1);
                Face(k - 2, k + 1, k, out1);
            }
            if (!ends) return;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Around(i), b = Around(i + 1);
                if (fromRadius > 0f) Triangle(from, from + a * fromRadius, from + b * fromRadius, -along);
                if (toRadius > 0f) Triangle(to, to + a * toRadius, to + b * toRadius, along);
            }
            Vector3 Around(int i) { float angle = i * Mathf.PI * 2f / sides; return x * Mathf.Cos(angle) + y * Mathf.Sin(angle); }
        }

        /// <summary>A smooth sheet through a grid of points: rows[i][j].</summary>
        public void Sheet(IReadOnlyList<Vector3[]> rows, System.Func<int, Vector3> outside)
        {
            int columns = rows[0].Length;
            var sum = new Vector3[rows.Count * columns];
            var faces = new List<int>();
            for (int i = 1; i < rows.Count; i++)
                for (int j = 1; j < columns; j++)
                {
                    int a = (i - 1) * columns + j - 1, b = a + 1, c = i * columns + j, d = c - 1;
                    Add(a, b, c, i);
                    Add(a, c, d, i);
                }
            int first = vertices.Count;
            for (int k = 0; k < sum.Length; k++) Point(rows[k / columns][k % columns], sum[k].normalized, colour);
            foreach (int f in faces) triangles.Add(first + f);

            void Add(int a, int b, int c, int row)
            {
                Vector3 n = Vector3.Cross(P(b) - P(a), P(c) - P(a));
                if (Vector3.Dot(n, outside(row)) < 0f) { (b, c) = (c, b); n = -n; }
                sum[a] += n; sum[b] += n; sum[c] += n;
                faces.AddRange(new[] { a, b, c });
            }
            Vector3 P(int k) => rows[k / columns][k % columns];
        }

        /// <summary>A flat outline, such as the side of a car. Corners can go either way round.</summary>
        public void Flat(List<Vector2> outline, System.Func<Vector2, Vector3> at, Vector3 outside)
        {
            if (Polygon.ClockwiseArea(outline) < 0f) outline.Reverse();
            var fill = new List<int>();
            Polygon.Fill(outline, fill);
            for (int i = 0; i < fill.Count; i += 3) Triangle(at(outline[fill[i]]), at(outline[fill[i + 1]]), at(outline[fill[i + 2]]), outside);
        }

        /// <summary>A lumpy ball. Colours run from <paramref name="low"/> at the bottom to <paramref name="high"/> at the top.</summary>
        public void Blob(Vector3 centre, Vector3 radius, int splits, float lumps, int seed, Vector2 low, Vector2 high, float lowest, float highest)
        {
            (List<Vector3> points, List<int> faces) = Ball(splits);
            int first = vertices.Count;
            foreach (Vector3 p in points)
            {
                float lump = 1f + (Noise.Random(Mathf.RoundToInt(p.x * 90f) + 200, Mathf.RoundToInt(p.y * 90f) * 7 + Mathf.RoundToInt(p.z * 90f), seed) - 0.5f) * lumps;
                Vector3 at = centre + Vector3.Scale(p, radius) * lump;
                Point(at, Vector3.Scale(p, new Vector3(1f / radius.x, 1f / radius.y, 1f / radius.z)).normalized, Vector2.Lerp(low, high, Mathf.InverseLerp(lowest, highest, at.y)));
            }
            foreach (int f in faces) triangles.Add(first + f);
        }

        static (List<Vector3>, List<int>) Ball(int splits)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var points = new List<Vector3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
            for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
            var faces = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int s = 0; s < splits; s++)
            {
                var middle = new Dictionary<(int, int), int>();
                var next = new List<int>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
                int Middle(int a, int b)
                {
                    var key = (Mathf.Min(a, b), Mathf.Max(a, b));
                    if (middle.TryGetValue(key, out int m)) return m;
                    points.Add(((points[a] + points[b]) / 2f).normalized);
                    return middle[key] = points.Count - 1;
                }
            }
            for (int i = 0; i < faces.Count; i += 3)
                if (Vector3.Dot(Vector3.Cross(points[faces[i + 1]] - points[faces[i]], points[faces[i + 2]] - points[faces[i]]), points[faces[i]]) < 0f)
                    (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);
            return (points, faces);
        }

        void Face(int a, int b, int c, Vector3 outside)
        {
            Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Vector3.Dot(n, place.MultiplyVector(outside)) < 0f) (b, c) = (c, b);
            triangles.AddRange(new[] { a, b, c });
        }

        void Point(Vector3 p, Vector3 normal, Vector2 uv)
        {
            vertices.Add(place.MultiplyPoint3x4(p));
            normals.Add(place.MultiplyVector(normal).normalized);
            uvs.Add(uv);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
