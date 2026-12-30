using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>One city's streets. Each city gets its own file, so Lil Detroit can reuse the same code.</summary>
    public class CityRoads : ScriptableObject
    {
        public string cityName;
        public Road[] roads = Array.Empty<Road>();

        [Serializable]
        public class Road
        {
            public string name;
            [Tooltip("Metres, curb to curb.")]
            public float width;
            public int lanes;
            [Tooltip("SEMCOG road class: 3 and 4 are main roads, 7 is a local street.")]
            public int roadClass;
            [Tooltip("Middle of the road. x = east, y = north, in metres.")]
            public Vector2[] points;
        }

        /// <summary>Finds the closest spot on any road that passes the filter.</summary>
        public bool TryFindNearest(Vector2 from, Predicate<Road> filter, out Road road, out Vector2 spot, out Vector2 direction)
        {
            road = null;
            spot = direction = default;
            float best = float.MaxValue;
            foreach (Road r in roads)
            {
                if (filter != null && !filter(r)) continue;
                for (int i = 1; i < r.points.Length; i++)
                {
                    Vector2 a = r.points[i - 1], along = r.points[i] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(from - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
                    float distance = (a + along * t - from).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    road = r;
                    spot = a + along * t;
                    direction = along.normalized;
                }
            }
            return road != null;
        }
    }
}
