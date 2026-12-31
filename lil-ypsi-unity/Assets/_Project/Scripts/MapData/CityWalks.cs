using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>One city's sidewalks and crosswalks, after they were moved clear of the roads.</summary>
    public class CityWalks : ScriptableObject
    {
        public string cityName;
        public Walk[] sidewalks = Array.Empty<Walk>();
        [Tooltip("Only the crosswalks that are painted in real life.")]
        public Walk[] crosswalks = Array.Empty<Walk>();

        [Serializable]
        public class Walk
        {
            [Tooltip("Metres.")]
            public float width;
            [Tooltip("Middle of the walk. x = east, y = north, in metres.")]
            public Vector2[] points;
        }
    }
}
