using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Covers a square grid of heights with as few triangles as possible: big ones where the ground is
    /// even, small ones where it changes. There are never gaps between them. (The "RTIN" method.)
    /// </summary>
    public class AdaptiveGrid
    {
        readonly int tile, size;
        readonly float[] heights, errors;

        /// <param name="tile">Squares along one side. Must be a power of two.</param>
        /// <param name="heights">(tile + 1) x (tile + 1) heights, row by row.</param>
        public AdaptiveGrid(int tile, float[] heights)
        {
            this.tile = tile;
            this.heights = heights;
            size = tile + 1;
            errors = new float[size * size];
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
            int triangles = tile * tile * 2 - 2, parents = triangles - tile * tile;
            for (int i = triangles - 1; i >= 0; i--)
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

                int middle = ((ay + by) >> 1) * size + ((ax + bx) >> 1);
                float error = Mathf.Abs((heights[ay * size + ax] + heights[by * size + bx]) / 2f - heights[middle]);
                if (i < parents)
                {
                    int left = ((ay + cy) >> 1) * size + ((ax + cx) >> 1), right = ((by + cy) >> 1) * size + ((bx + cx) >> 1);
                    error = Mathf.Max(error, errors[left], errors[right]);
                }
                errors[middle] = Mathf.Max(errors[middle], error);
            }
        }
    }
}
