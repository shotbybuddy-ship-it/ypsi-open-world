using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>One city's main neighborhoods: where a new player starts, and where the bus stops.</summary>
    public class CityHubs : ScriptableObject
    {
        [Serializable]
        public class Hub
        {
            public string name;
            [Tooltip("One short line for the menus.")]
            public string about;
            [Tooltip("On the road, a little before the bus stop.")]
            public Vector3 car;
            [Tooltip("Degrees. 0 faces north, 90 east.")]
            public float carFacing;
            [Tooltip("The middle of the bus stop, where people stand.")]
            public Vector3 stop;
            [Tooltip("Where a car pulls up, in the lane beside the stop.")]
            public Vector3 bay;

            /// <summary>Which way someone at the stop looks to see the street, in degrees.</summary>
            public float StopFacing => Mathf.Atan2(bay.x - stop.x, bay.z - stop.z) * Mathf.Rad2Deg;
        }

        public string cityName;
        public Hub[] hubs = Array.Empty<Hub>();
    }
}
