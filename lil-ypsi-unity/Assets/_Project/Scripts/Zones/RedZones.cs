using System;
using UnityEngine;

namespace LilYpsi.Zones
{
    /// <summary>
    /// Where the red zones are. The edges, the crews and everything that happens there are made up for the game and say
    /// nothing about the real neighborhoods. Made by the menu Lil Ypsi > Place The Red Zones. Spots on the map: x is east, y is north.
    /// </summary>
    public class RedZones : ScriptableObject
    {
        [Serializable]
        public class Zone
        {
            [Tooltip("For us, to find it again. Never shown on the screen.")]
            public string area;
            [Tooltip("The corners, all the way round. No dents, so it is easy to draw.")]
            public Vector2[] edge;
            [Tooltip("The crate the crew watches.")]
            public Vector3 stash;
            public float stashFacing;
            [Tooltip("Where each of the crew stands. At most 4, and as many as in CREWS in Server/world.js.")]
            public Vector3[] crew;
            [Tooltip("How many of them have a pistol, from the last one back.")]
            public int armed;
            [Tooltip("What is in the crate, in dollars.")]
            public int pay;

            public Vector2 Middle
            {
                get
                {
                    Vector2 sum = default;
                    foreach (Vector2 p in edge) sum += p;
                    return sum / edge.Length;
                }
            }
        }

        public Zone[] zones = { };

        /// <summary>The zone a spot is in, or -1.</summary>
        public int At(Vector2 spot) => Array.FindIndex(zones, z => ZoneEdge.Inside(z.edge, spot));
    }

    public static class ZoneEdge
    {
        public static bool Inside(Vector2[] edge, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = edge.Length - 1; i < edge.Length; j = i++)
                if (edge[i].y > p.y != edge[j].y > p.y && p.x < (edge[j].x - edge[i].x) * (p.y - edge[i].y) / (edge[j].y - edge[i].y) + edge[i].x) inside = !inside;
            return inside;
        }

        /// <summary>Metres to the line around it, from either side.</summary>
        public static float Away(Vector2[] edge, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = edge.Length - 1; i < edge.Length; j = i++)
            {
                Vector2 along = edge[i] - edge[j];
                best = Mathf.Min(best, Vector2.Distance(p, edge[j] + along * Mathf.Clamp01(Vector2.Dot(p - edge[j], along) / along.sqrMagnitude)));
            }
            return best;
        }
    }
}
