using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>One city's street corners where Yber passengers get in and out.</summary>
    public class CityRideSpots : ScriptableObject
    {
        [Serializable]
        public class Spot
        {
            [Tooltip("The neighborhood, as the player reads it.")]
            public string area;
            [Tooltip("The street it is on.")]
            public string street = "";
            [Tooltip("In the lane beside the curb: the middle of the beacon.")]
            public Vector3 road;
            [Tooltip("Where the passenger stands.")]
            public Vector3 curb;
        }

        public Spot[] spots = Array.Empty<Spot>();
    }
}
