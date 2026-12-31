using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>Draws lines for the maps as bands with soft edges, so they look smooth without extra work for the graphics card.</summary>
    static class MapBands
    {
        /// <summary>A screen part can hold 65,000 points. Stay below it.</summary>
        public const int MostPoints = 60000;

        /// <param name="half">Half of the width.</param>
        /// <param name="soft">How wide the soft edge is.</param>
        /// <param name="skip">Bends closer together than this are left out.</param>
        /// <returns>How many pieces were drawn.</returns>
        public static int Line(VertexHelper shape, IReadOnlyList<Vector2> points, Vector2 origin, float half, float soft, Color32 colour, Rect box, float skip = 0f)
        {
            int pieces = 0, last = points.Count - 1;
            Vector2 a = points.Count > 0 ? points[0] : default;
            for (int i = 1; i <= last; i++)
            {
                Vector2 b = points[i];
                if (skip > 0f && i < last && (b - a).sqrMagnitude < skip * skip) continue;
                if (Piece(shape, a - origin, b - origin, half, soft, colour, new Rect(box.position - origin, box.size))) pieces++;
                a = b;
            }
            return pieces;
        }

        static bool Piece(VertexHelper shape, Vector2 a, Vector2 b, float half, float soft, Color32 colour, Rect box)
        {
            Vector2 along = b - a, low = Vector2.Min(a, b), high = Vector2.Max(a, b);
            float length = along.magnitude;
            if (length < 0.01f || high.x < box.xMin || high.y < box.yMin || low.x > box.xMax || low.y > box.yMax || shape.currentVertCount > MostPoints) return false;
            along /= length;
            Color32 clear = colour;
            clear.a = 0;
            Vector2 side = new(along.y, -along.x), more = along * (half * 0.4f); // a little longer, to fill the gaps in bends
            bool thin = half < soft * 0.75f; // one bright line in the middle is enough
            int v = shape.currentVertCount, across = thin ? 3 : 4;
            foreach (Vector2 end in new[] { a - more, b + more })
            {
                Point(shape, end - side * (half + soft), clear);
                Point(shape, thin ? end : end - side * half, colour);
                if (!thin) Point(shape, end + side * half, colour);
                Point(shape, end + side * (half + soft), clear);
            }
            for (int k = 0; k < across - 1; k++)
            {
                shape.AddTriangle(v + k, v + k + across, v + k + across + 1);
                shape.AddTriangle(v + k, v + k + across + 1, v + k + 1);
            }
            return true;
        }

        public static void Box(VertexHelper shape, Vector2 low, Vector2 high, Color32 colour)
        {
            int v = shape.currentVertCount;
            Point(shape, low, colour);
            Point(shape, new Vector2(low.x, high.y), colour);
            Point(shape, high, colour);
            Point(shape, new Vector2(high.x, low.y), colour);
            shape.AddTriangle(v, v + 1, v + 2);
            shape.AddTriangle(v, v + 2, v + 3);
        }

        /// <summary>A round spot, to finish a line.</summary>
        public static void Dot(VertexHelper shape, Vector2 at, float radius, Color32 colour)
        {
            const int sides = 14;
            int v = shape.currentVertCount;
            Point(shape, at, colour);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Point(shape, at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, colour);
                shape.AddTriangle(v, v + 1 + i, v + 1 + (i + 1) % sides);
            }
        }

        static void Point(VertexHelper shape, Vector2 at, Color32 colour) => shape.AddVert(at, colour, Vector2.zero);
    }
}
