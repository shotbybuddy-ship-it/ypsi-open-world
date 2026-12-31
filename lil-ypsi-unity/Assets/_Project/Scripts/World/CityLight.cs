using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.World
{
    /// <summary>
    /// A light on a car: headlights, brake lights or a police light. It shines the way the object points.
    /// NightLights hands the closest ones to the city shader, which costs far less than Unity's own lights.
    /// </summary>
    public class CityLight : MonoBehaviour
    {
        [SerializeField] Color colour = Color.white;
        [SerializeField] float strength = 1f, reach = 20f;
        [Tooltip("Width of the beam in degrees. 0 shines all around.")]
        [SerializeField] float beam;

        internal static readonly List<CityLight> all = new();

        public Color Colour { get => colour; set => colour = value; }
        /// <summary>0 is off.</summary>
        public float Strength { get => strength; set => strength = value; }
        public float Reach { get => reach; set => reach = value; }
        public float Beam { get => beam; set => beam = value; }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
