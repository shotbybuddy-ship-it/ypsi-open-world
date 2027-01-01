using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    public enum DinerKind { Bills, Squeeze, Bomber }

    /// <summary>One city's gas stations, diners and clothing shops, and its bus center. Lil Ypsi > Place The Gas And Diners finds the spots.</summary>
    public class CityPlaces : ScriptableObject
    {
        [Serializable]
        public class Station
        {
            [Tooltip("Where it is, as the player reads it.")]
            public string area;
            public string street = "";
            [Tooltip("The middle of the pump island.")]
            public Vector3 middle;
            [Tooltip("Which way the street is, in degrees.")]
            public float facing;
            [Tooltip("On the street in front, where the GPS goes.")]
            public Vector3 road;
            [Tooltip("Dollars for a whole tank.")]
            public int fullPrice = 25;

            public const float ZoneLong = 9.6f, ZoneNear = 1.1f, ZoneFar = 4.5f;

            /// <summary>In one of the two yellow boxes beside the pumps.</summary>
            public bool InZone(Vector3 at)
            {
                Vector3 p = Quaternion.Euler(0f, -facing, 0f) * (at - middle);
                return Mathf.Abs(p.y) < 3f && Mathf.Abs(p.x) < ZoneLong / 2f && Mathf.Abs(p.z) is > ZoneNear and < ZoneFar;
            }

            public bool IsNear(Vector3 at, float reach) => Close(at, middle, reach);
        }

        [Serializable]
        public class Diner
        {
            public string name;
            [Tooltip("One short line for the menu.")]
            public string about;
            public DinerKind kind;
            [Tooltip("The middle of the building's front, and which way the street is.")]
            public Vector3 middle;
            public float facing;
            [Tooltip("On the street in front, where the GPS goes.")]
            public Vector3 road;
            [Tooltip("Where you order on foot, and where a car pulls up.")]
            public Vector3[] windows = Array.Empty<Vector3>();
            public Vector3 bay;
            public float bayReach = 6f;
            [Tooltip("Where to stand to sit down on the bench behind, and which way to look.")]
            public Seat[] seats = Array.Empty<Seat>();

            public const float WalkReach = 3.6f;
            public bool IsAt(Vector3 at, bool walking) => walking ? Array.Exists(windows, w => Close(at, w, WalkReach)) : Close(at, bay, bayReach);
        }

        [Serializable]
        public struct Seat
        {
            [Tooltip("The feet. The middle of the bench is PersonBody.BenchBehind metres behind it.")]
            public Vector3 at;
            public float facing;
        }

        /// <summary>A clothing shop: a front on a building of the map.</summary>
        [Serializable]
        public class Shop
        {
            public string name;
            [Tooltip("Where it is, as the player reads it.")]
            public string area;
            [Tooltip("The middle of the front, and which way the street is.")]
            public Vector3 middle;
            public float facing;
            [Tooltip("On the street in front, where the GPS goes.")]
            public Vector3 road;
            [Tooltip("In front of the door.")]
            public Vector3 door;

            public const float Reach = 3.4f;
            public bool IsAt(Vector3 at) => Close(at, door, Reach);
        }

        public Station[] stations = Array.Empty<Station>();
        public Diner[] diners = Array.Empty<Diner>();
        public Shop[] shops = Array.Empty<Shop>();
        [Tooltip("The transit center: a bus stop of its own, where you can only get on.")]
        public CityHubs.Hub transit;

        static bool Close(Vector3 a, Vector3 b, float reach) => Mathf.Abs(a.y - b.y) < 3f && (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < reach * reach;
    }
}
