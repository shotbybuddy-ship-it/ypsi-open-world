using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// Where crime happens in one city. Made by Lil Ypsi > Place The Crime Spots. A house has only a
    /// neighborhood and a difficulty, never an address or a name: who lives there is made up.
    /// </summary>
    public class CrimeSpots : ScriptableObject
    {
        [Serializable]
        public struct House
        {
            public string area;
            public Toughness toughness;
            [Tooltip("On the ground in front of the door.")]
            public Vector3 door;
        }

        [Serializable]
        public struct Stop
        {
            public string name;
            [Tooltip("On the road, for cars.")]
            public Vector3 road;
            [Tooltip("Beside the road, where somebody waits.")]
            public Vector3 curb;
            public float facing;
        }

        [Serializable]
        public class Yard
        {
            [Tooltip("The middle of the whole lot, on its floor. Forward is to the street.")]
            public Vector3 middle;
            public float facing;
            [Tooltip("Where the player's car waits at the curb.")]
            public Vector3 car;
            public float carFacing;
        }

        public House[] houses = Array.Empty<House>();
        public Stop[] fences = Array.Empty<Stop>(), cutOffs = Array.Empty<Stop>();
        public Yard jail = new();
    }
}
