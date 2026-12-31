using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Streaming
{
    /// <summary>The small list the game reads first: which chunks exist and where the jump buttons go.</summary>
    [Serializable]
    public class MapManifest
    {
        [Serializable]
        public class Spot
        {
            public string name;
            public float x, y, z;
            [Tooltip("Degrees. 0 faces north, 90 east.")]
            public float facing;
        }

        public string cityName;
        [Tooltip("Changes with every new slice, so browsers never mix old and new files.")]
        public string version;
        public float chunkSize;
        [Tooltip("What x 0, z 0 is in the real world.")]
        public string origin;
        public double originLatitude, originLongitude;
        public string credits;
        [Tooltip("Street and area names. The chunks only hold numbers. Number 0 is empty.")]
        public string[] streets = Array.Empty<string>(), zones = Array.Empty<string>();
        public Spot[] spots = Array.Empty<Spot>();
        [Tooltip("x, y, x, y and so on.")]
        public int[] cells = Array.Empty<int>();

        public HashSet<Vector2Int> Cells()
        {
            var set = new HashSet<Vector2Int>();
            for (int i = 0; i + 1 < cells.Length; i += 2) set.Add(new Vector2Int(cells[i], cells[i + 1]));
            return set;
        }
    }
}
