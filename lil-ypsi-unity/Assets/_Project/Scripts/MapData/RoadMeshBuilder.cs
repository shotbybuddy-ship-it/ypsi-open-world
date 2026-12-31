using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.MapData
{
    /// <summary>Turns road centre lines into meshes that follow the ground: one for the asphalt, one for the painted lines.</summary>
    public static class RoadMeshBuilder
    {
        const int CapSides = 16;
        const float DashLength = 3f, DashGap = 9f, LineWidth = 0.15f;
        const float NarrowestPaintedRoad = 7.5f;
        const float LargestPiece = 4f; // short pieces hug the hills

        public static Mesh Asphalt(CityRoads city, Func<Vector2, float> height)
        {
            var shape = new Shape(height);
            foreach (CityRoads.Road road in city.roads)
            {
                Strip(shape, road.points, road.width);
                // Round ends fill the notch where two pieces of road meet at an angle.
                Disc(shape, road.points[0], road.width / 2f);
                Disc(shape, road.points[^1], road.width / 2f);
            }
            return shape.ToMesh(city.cityName + " Asphalt");
        }

        /// <summary>Dashed yellow centre lines on two-way streets, left out at intersections.</summary>
        public static Mesh CentreLines(CityRoads city, Func<Vector2, float> height)
        {
            var shape = new Shape(height);
            Dictionary<Vector2Int, float> junctions = Junctions(city);
            foreach (CityRoads.Road road in city.roads)
            {
                if (road.lanes < 2 || road.roadClass == 0 || road.width < NarrowestPaintedRoad) continue;

                float length = Length(road.points);
                float start = Clearance(junctions, road.points[0]);
                float end = length - Clearance(junctions, road.points[^1]);
                for (float s = start; s + DashLength <= end; s += DashLength + DashGap)
                    Strip(shape, new[] { At(road.points, s), At(road.points, s + DashLength) }, LineWidth);
            }
            return shape.ToMesh(city.cityName + " Centre Lines");
        }

        // Spots where three or more road ends meet, with the widest road there.
        static Dictionary<Vector2Int, float> Junctions(CityRoads city)
        {
            var count = new Dictionary<Vector2Int, int>();
            var widest = new Dictionary<Vector2Int, float>();
            foreach (CityRoads.Road road in city.roads)
                foreach (Vector2 end in new[] { road.points[0], road.points[^1] })
                {
                    Vector2Int key = Key(end);
                    count[key] = count.GetValueOrDefault(key) + 1;
                    widest[key] = Mathf.Max(widest.GetValueOrDefault(key), road.width);
                }
            foreach (KeyValuePair<Vector2Int, int> c in count)
                if (c.Value < 3) widest.Remove(c.Key);
            return widest;
        }

        static float Clearance(Dictionary<Vector2Int, float> junctions, Vector2 end) =>
            junctions.TryGetValue(Key(end), out float width) ? width / 2f + 4f : DashGap / 2f;

        static Vector2Int Key(Vector2 p) => Vector2Int.RoundToInt(p);

        static float Length(Vector2[] points)
        {
            float length = 0f;
            for (int i = 1; i < points.Length; i++) length += Vector2.Distance(points[i - 1], points[i]);
            return length;
        }

        static Vector2 At(Vector2[] points, float distance)
        {
            for (int i = 1; i < points.Length; i++)
            {
                float piece = Vector2.Distance(points[i - 1], points[i]);
                if (distance <= piece) return Vector2.Lerp(points[i - 1], points[i], distance / piece);
                distance -= piece;
            }
            return points[^1];
        }

        static void Strip(Shape shape, Vector2[] corners, float width)
        {
            List<Vector2> points = Shorten(corners);
            int columns = Mathf.Max(1, Mathf.CeilToInt(width / LargestPiece));
            int first = shape.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 before = i > 0 ? (points[i] - points[i - 1]).normalized : Vector2.zero;
                Vector2 after = i < points.Count - 1 ? (points[i + 1] - points[i]).normalized : Vector2.zero;
                Vector2 along = (before + after).normalized;
                if (along == Vector2.zero) along = after;
                // On a bend, reach out further so the road keeps its width. Capped for sharp corners.
                float stretch = 1f / Mathf.Max(0.5f, Vector2.Dot(along, i > 0 ? before : after));
                Vector2 right = new Vector2(along.y, -along.x) * (width / 2f * stretch);
                for (int c = 0; c <= columns; c++) shape.Add(points[i] + right * (2f * c / columns - 1f));
                if (i == 0) continue;
                for (int c = 0; c < columns; c++)
                {
                    int v = first + i * (columns + 1) + c, back = v - columns - 1;
                    shape.Triangle(back, v, back + 1);
                    shape.Triangle(back + 1, v, v + 1);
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

        static void Disc(Shape shape, Vector2 centre, float radius)
        {
            int first = shape.Count;
            shape.Add(centre);
            for (int i = 0; i < CapSides; i++)
            {
                float angle = i * Mathf.PI * 2f / CapSides;
                shape.Add(centre + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius);
                shape.Triangle(first, first + 1 + i, first + 1 + (i + 1) % CapSides);
            }
        }

        class Shape
        {
            readonly Func<Vector2, float> height;
            readonly List<Vector3> vertices = new();
            readonly List<Vector3> normals = new();
            readonly List<int> triangles = new();

            public Shape(Func<Vector2, float> height) => this.height = height;
            public int Count => vertices.Count;
            public void Add(Vector2 p)
            {
                vertices.Add(new Vector3(p.x, height(p), p.y));
                normals.Add(new Vector3(height(p + Vector2.left) - height(p + Vector2.right), 2f,
                                        height(p + Vector2.down) - height(p + Vector2.up)).normalized);
            }

            public void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(v.x, v.z))); // in metres
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
