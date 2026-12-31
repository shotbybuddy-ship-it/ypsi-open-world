using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>One city's building outlines and facts. Points are x = east, y = north, in metres.</summary>
    public class CityBuildings : ScriptableObject
    {
        public string cityName;
        public Building[] buildings = Array.Empty<Building>();

        [Serializable]
        public class Building
        {
            [Tooltip("Street address from public records, used to find landmarks.")]
            public string address;
            [Tooltip("Metres above groundHeight. Estimated from the floors when the map has no height.")]
            public float height;
            [Tooltip("Lowest ground at the outline.")]
            public float groundHeight;
            public int floors;
            [Tooltip("0 when unknown.")]
            public int yearBuilt;
            [Tooltip("SEMCOG building use code.")]
            public int useCode;
            public bool isHome;
            [Tooltip("Keeps the roof flat, because a pitched one would hang over a road.")]
            public bool flatRoof;
            [Tooltip("Ground floor level above groundHeight.")]
            public float floorHeight;
            [Tooltip("Which wall has the front door. Wall 0 runs from corner 0 to corner 1.")]
            public int frontWall;
            [Tooltip("Walls right beside a street.")]
            public int[] streetWalls = Array.Empty<int>();
            [Tooltip("Corners in clockwise order, seen from above.")]
            public Vector2[] outline;

            public bool Contains(Vector2 p)
            {
                bool inside = false;
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                {
                    Vector2 a = outline[i], b = outline[j];
                    if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                }
                return inside;
            }
        }
    }
}
