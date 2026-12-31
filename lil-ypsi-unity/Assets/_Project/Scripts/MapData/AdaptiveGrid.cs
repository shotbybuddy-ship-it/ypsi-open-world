using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Covers a square grid of heights with as few triangles as possible: big ones where the ground is
    /// even, small ones where it changes. There are never gaps between them. (The "RTIN" method.)
    /// </summary>
    public class AdaptiveGrid
    {
        // Which points belong to each possible triangle, smallest triangles last. The same for every grid of this size.
        class Table
        {
            public int[] a, b, middle, left, right;
        }

        static readonly Dictionary<int, Table> tables = new();

        readonly int tile, size;
        readonly float[] heights, errors;

        /// <param name="tile">Squares along one side. Must be a power of two.</param>
        /// <param name="heights">(tile + 1) x (tile + 1) heights, row by row.</param>
        /// <param name="keep">Points that must stay corners of a triangle, such as along the edge of a chunk. Can be null.</param>
        public AdaptiveGrid(int tile, float[] heights, bool[] keep = null)
        {
            this.tile = tile;
            this.heights = heights;
            size = tile + 1;
            errors = new float[size * size];
            if (keep != null)
                for (int k = 0; k < keep.Length; k++) if (keep[k]) errors[k] = float.MaxValue;
            MeasureErrors();
        }

        /// <summary>Calls back with the corners of each triangle.</summary>
        public void Build(float largestError, int largestSide, Action<Vector2Int, Vector2Int, Vector2Int> triangle)
        {
            Split(new Vector2Int(0, 0), new Vector2Int(tile, tile), new Vector2Int(tile, 0));
            Split(new Vector2Int(tile, tile), new Vector2Int(0, 0), new Vector2Int(0, tile));

            void Split(Vector2Int a, Vector2Int b, Vector2Int c)
            {
                var middle = new Vector2Int((a.x + b.x) / 2, (a.y + b.y) / 2);
                int side = Mathf.Abs(a.x - c.x) + Mathf.Abs(a.y - c.y);
                if (side > 1 && (side > largestSide || errors[middle.y * size + middle.x] > largestError))
                {
                    Split(c, a, middle);
                    Split(b, c, middle);
                }
                else triangle(a, b, c);
            }
        }

        // For every possible triangle, smallest first: how wrong would it be to leave out its middle point?
        void MeasureErrors()
        {
            if (!tables.TryGetValue(tile, out Table t)) tables[tile] = t = MakeTable(tile);
            for (int i = t.middle.Length - 1; i >= 0; i--)
            {
                int middle = t.middle[i];
                float error = Math.Abs((heights[t.a[i]] + heights[t.b[i]]) * 0.5f - heights[middle]);
                if (i < t.left.Length)
                {
                    float left = errors[t.left[i]], right = errors[t.right[i]];
                    if (left > error) error = left;
                    if (right > error) error = right;
                }
                if (error > errors[middle]) errors[middle] = error;
            }
        }

        static Table MakeTable(int tile)
        {
            int size = tile + 1, triangles = tile * tile * 2 - 2, parents = triangles - tile * tile;
            var t = new Table { a = new int[triangles], b = new int[triangles], middle = new int[triangles], left = new int[parents], right = new int[parents] };
            for (int i = 0; i < triangles; i++)
            {
                int id = i + 2, ax = 0, ay = 0, bx = 0, by = 0, cx = 0, cy = 0;
                if ((id & 1) != 0) bx = by = cx = tile;
                else ax = ay = cy = tile;
                while ((id >>= 1) > 1)
                {
                    int x = (ax + bx) >> 1, y = (ay + by) >> 1;
                    if ((id & 1) != 0) { bx = ax; by = ay; ax = cx; ay = cy; }
                    else { ax = bx; ay = by; bx = cx; by = cy; }
                    cx = x;
                    cy = y;
                }
                t.a[i] = ay * size + ax;
                t.b[i] = by * size + bx;
                t.middle[i] = ((ay + by) >> 1) * size + ((ax + bx) >> 1);
                if (i >= parents) continue;
                t.left[i] = ((ay + cy) >> 1) * size + ((ax + cx) >> 1);
                t.right[i] = ((by + cy) >> 1) * size + ((bx + cx) >> 1);
            }
            return t;
        }
    }
}
