using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Wayfinding
{
    public enum TurnKind { Straight, KeepLeft, KeepRight, Left, Right, SharpLeft, SharpRight, UTurn, Arrive }

    /// <summary>Something the driver has to do on the way.</summary>
    public struct Turn
    {
        /// <summary>Metres from the start of the route.</summary>
        public float at;
        public TurnKind kind;
        /// <summary>The street it goes into. Can be empty.</summary>
        public string onto;
    }

    /// <summary>A way along real roads, as one line with the turns on it.</summary>
    public class Route
    {
        public readonly List<Vector2> points = new();
        /// <summary>Metres from the start to each point.</summary>
        public readonly List<float> along = new();
        public readonly List<Turn> turns = new();
        /// <summary>The roads it uses, in order: the number in CityMap.roads, and whether it goes from first to last point.</summary>
        public readonly List<(int road, bool forward)> roads = new();
        /// <summary>Where the driver really wants to be. The line ends on the road beside it.</summary>
        public Vector2 goal;

        public float Length => along.Count > 0 ? along[^1] : 0f;

        internal void Add(Vector2 p)
        {
            float step = points.Count > 0 ? Vector2.Distance(points[^1], p) : 0f;
            if (points.Count > 0 && step < 0.05f) return;
            along.Add(points.Count > 0 ? along[^1] + step : 0f);
            points.Add(p);
        }

        /// <summary>The closest spot on the line between two distances: how far along it is, and how far away.</summary>
        public (float at, float away) Closest(Vector2 p, float from = 0f, float to = float.MaxValue)
        {
            (float at, float away) best = (from, float.MaxValue);
            for (int i = 1; i < points.Count; i++)
            {
                if (along[i] < from || along[i - 1] > to) continue;
                Vector2 a = points[i - 1], way = points[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, way) / Mathf.Max(way.sqrMagnitude, 1e-6f)), away = Vector2.Distance(a + way * t, p);
                if (away < best.away) best = (Mathf.Lerp(along[i - 1], along[i], t), away);
            }
            if (points.Count == 1) best = (0f, Vector2.Distance(points[0], p));
            return best;
        }

        /// <summary>The spot this many metres along the line.</summary>
        public Vector2 PointAt(float at)
        {
            if (points.Count == 0) return goal;
            for (int i = 1; i < points.Count; i++)
                if (along[i] >= at) return Vector2.Lerp(points[i - 1], points[i], Mathf.InverseLerp(along[i - 1], along[i], at));
            return points[^1];
        }

        /// <summary>The first turn after a distance. The last one is always Arrive.</summary>
        public Turn NextTurn(float at)
        {
            foreach (Turn turn in turns) if (turn.at > at) return turn;
            return turns.Count > 0 ? turns[^1] : new Turn { kind = TurnKind.Arrive, at = Length, onto = "" };
        }
    }
}
