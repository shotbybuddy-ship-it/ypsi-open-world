using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The made-up inside of a house: rooms, furniture, lamps, and what there is to take. InteriorMaker builds a few of
    /// these and every house in the city uses one of them. The floor is at 0, the front door at the origin, and forward goes into the house.
    /// </summary>
    public class HouseInside : MonoBehaviour
    {
        [Serializable]
        public struct Spot
        {
            public LootKind kind;
            [Tooltip("Disappears when somebody takes it.")]
            public GameObject thing;
            [Tooltip("On the floor in front of it.")]
            public Vector3 at;
        }

        public Spot[] loot = Array.Empty<Spot>();
        [Tooltip("Where somebody stands who just came in.")]
        public Vector3 start;
        [Tooltip("The size of the whole floor.")]
        public Vector2 size;
        [Tooltip("A small light over each thing that can still be taken.")]
        public Transform[] marks = Array.Empty<Transform>();

        /// <summary>Somebody with their feet here is in this house.</summary>
        public bool Holds(Vector3 feet)
        {
            Vector3 p = transform.InverseTransformPoint(feet);
            return Mathf.Abs(p.x) < size.x / 2f + 0.5f && p.z > -0.5f && p.z < size.y + 0.5f && p.y > -1f && p.y < 4f;
        }

        void Update()
        {
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
                marks[i].localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(Time.time * 4f + i));
            }
        }
    }
}
