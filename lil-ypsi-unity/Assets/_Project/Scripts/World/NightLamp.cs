using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.World
{
    /// <summary>A lamp that hangs somewhere for good, such as under the roof of a gas station. NightLights treats it like a streetlight.</summary>
    public class NightLamp : MonoBehaviour
    {
        [SerializeField] float reach = 14f;

        internal static readonly List<NightLamp> all = new();
        public float Reach { get => reach; set => reach = value; }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
