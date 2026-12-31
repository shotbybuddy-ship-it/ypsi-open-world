using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Works out which wall of a building faces the street, preferring the street in its address.</summary>
    static class FrontFinder
    {
        const float Farthest = 40f, StreetWall = 14f, ShortestFront = 2.5f;

        public static (int front, int[] street) Find(List<Vector2> outline, string address, RoadFinder roads)
        {
            string wanted = Words(address);
            int front = -1, longest = 0;
            float best = float.MaxValue, longestLength = 0f;
            var street = new List<int>();
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count], along = (b - a).normalized, middle = (a + b) / 2f;
                var outward = new Vector2(-along.y, along.x);
                float length = Vector2.Distance(a, b);
                if (length > longestLength) { longestLength = length; longest = i; }
                if (length < ShortestFront) continue;

                float nearest = float.MaxValue;
                foreach (RoadFinder.Piece piece in roads.Near(middle))
                {
                    Vector2 toRoad = piece.Nearest(middle) - middle;
                    float distance = toRoad.magnitude - piece.halfWidth;
                    if (distance > Farthest || Vector2.Dot(toRoad.normalized, outward) < 0.7f) continue;
                    nearest = Mathf.Min(nearest, distance);
                    float score = distance - Mathf.Min(length, 12f) * 0.6f - (wanted != "" && Words(piece.road.name) == wanted ? 20f : 0f);
                    if (score < best) { best = score; front = i; }
                }
                if (nearest < StreetWall) street.Add(i);
            }
            return (front >= 0 ? front : longest, street.ToArray());
        }

        // "104 W MICHIGAN AVE" and "Michigan Ave W" both become "AVE MICHIGAN W".
        static string Words(string name) =>
            string.Join(" ", name.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.All(char.IsLetter)).OrderBy(w => w, StringComparer.Ordinal));
    }
}
