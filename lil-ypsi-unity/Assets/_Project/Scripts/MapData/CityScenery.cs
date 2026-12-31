using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>Where one city's trees and streetlights stand. They are made up, only the streets are real.</summary>
    public class CityScenery : ScriptableObject
    {
        public string cityName;
        public Spot[] spots = Array.Empty<Spot>();

        [Serializable]
        public struct Spot
        {
            [Tooltip("Which model, counted in the SceneryDrawer's list.")]
            public int kind;
            public Vector3 position;
            [Tooltip("Degrees. 0 faces north.")]
            public float turn;
            public float size;
        }
    }
}
