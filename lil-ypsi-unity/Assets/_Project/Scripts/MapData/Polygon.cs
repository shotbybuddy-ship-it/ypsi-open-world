using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>Small helpers for flat outlines.</summary>
    public static class Polygon
    {
        /// <summary>Positive when the corners run clockwise, seen from above.</summary>
        public static float ClockwiseArea(IReadOnlyList<Vector2> p)
        {
            float sum = 0f;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) sum += p[j].y * p[i].x - p[j].x * p[i].y;
            return sum / 2f;
        }

        /// <summary>
        /// Fills a clockwise outline with triangles by cutting off one corner at a time.
        /// Returns false if the outline crosses itself; the triangles are then a best effort.
        /// </summary>
        public static bool Fill(IReadOnlyList<Vector2> p, List<int> triangles)
        {
            var left = new List<int>();
            for (int i = 0; i < p.Count; i++) left.Add(i);
            bool clean = true;

            while (left.Count > 3)
            {
                int corner = FindCorner(p, left);
                if (corner < 0) { clean = false; corner = 0; }
                AddTriangle(left, corner, triangles);
                left.RemoveAt(corner);
            }
            AddTriangle(left, 1, triangles);
            return clean;
        }

        static void AddTriangle(List<int> left, int corner, List<int> triangles)
        {
            triangles.Add(left[(corner + left.Count - 1) % left.Count]);
            triangles.Add(left[corner]);
            triangles.Add(left[(corner + 1) % left.Count]);
        }

        // A corner can be cut off when it points outward and no other corner is inside the piece.
        static int FindCorner(IReadOnlyList<Vector2> p, List<int> left)
        {
            for (int i = 0; i < left.Count; i++)
            {
                int ia = left[(i + left.Count - 1) % left.Count], ib = left[i], ic = left[(i + 1) % left.Count];
                Vector2 a = p[ia], b = p[ib], c = p[ic];
                float turn = Cross(b - a, c - b);
                if (turn > 0f) continue;

                bool clear = true;
                foreach (int k in left)
                {
                    if (k == ia || k == ib || k == ic) continue;
                    Vector2 q = p[k];
                    if (q == a || q == b || q == c) continue;
                    if (Cross(b - a, q - a) <= 0f && Cross(c - b, q - b) <= 0f && Cross(a - c, q - c) <= 0f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return i;
            }
            return -1;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
