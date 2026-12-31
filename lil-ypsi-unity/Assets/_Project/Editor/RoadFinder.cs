using System.Collections.Generic;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Quickly answers how far a spot is from the edge of the nearest road.</summary>
    class RoadFinder
    {
        const float Square = 40f, Reach = 45f;

        public struct Piece
        {
            public Vector2 from, to;
            public float halfWidth;
            public CityRoads.Road road;

            public Vector2 Nearest(Vector2 p)
            {
                Vector2 along = to - from;
                return from + along * Mathf.Clamp01(Vector2.Dot(p - from, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
            }
        }

        readonly Dictionary<(int, int), List<Piece>> squares = new();
        static readonly List<Piece> None = new();

        public RoadFinder(IEnumerable<CityRoads.Road> roads)
        {
            foreach (CityRoads.Road road in roads)
                for (int i = 1; i < road.points.Length; i++)
                {
                    var piece = new Piece { from = road.points[i - 1], to = road.points[i], halfWidth = road.width / 2f, road = road };
                    Vector2 low = Vector2.Min(piece.from, piece.to) - Vector2.one * Reach, high = Vector2.Max(piece.from, piece.to) + Vector2.one * Reach;
                    for (int x = Mathf.FloorToInt(low.x / Square); x <= Mathf.FloorToInt(high.x / Square); x++)
                        for (int y = Mathf.FloorToInt(low.y / Square); y <= Mathf.FloorToInt(high.y / Square); y++)
                        {
                            if (!squares.TryGetValue((x, y), out List<Piece> list)) squares[(x, y)] = list = new List<Piece>();
                            list.Add(piece);
                        }
                }
        }

        /// <summary>Road pieces within about 45 m.</summary>
        public List<Piece> Near(Vector2 p) =>
            squares.TryGetValue((Mathf.FloorToInt(p.x / Square), Mathf.FloorToInt(p.y / Square)), out List<Piece> list) ? list : None;

        /// <summary>Metres from the nearest road edge. Below zero is on the road.</summary>
        public float EdgeDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (Piece piece in Near(p)) best = Mathf.Min(best, Vector2.Distance(piece.Nearest(p), p) - piece.halfWidth);
            return best;
        }

        /// <summary>Moves a spot out until it is this far from every road edge. False if it is too far onto a road.</summary>
        public bool MoveClear(Vector2 p, float room, out Vector2 clear)
        {
            const float deepest = 2f;
            clear = p;
            if (EdgeDistance(p) < -deepest) return false;
            for (int tries = 0; tries < 4 && EdgeDistance(clear) < room - 0.01f; tries++)
                foreach (Piece piece in Near(clear))
                {
                    Vector2 away = clear - piece.Nearest(clear);
                    float missing = piece.halfWidth + room - away.magnitude;
                    if (missing > 0f && away != Vector2.zero) clear += away.normalized * missing;
                }
            return EdgeDistance(clear) >= room - 0.02f;
        }
    }
}
