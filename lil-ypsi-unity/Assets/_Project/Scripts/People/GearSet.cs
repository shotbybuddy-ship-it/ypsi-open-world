using System;
using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>The hats, shades, chains and bags everybody shares. GearMaker models them, in metres, for an average head and back.</summary>
    public class GearSet : ScriptableObject
    {
        [Serializable]
        public class Piece
        {
            public Mesh mesh;
            public Material[] materials;
        }

        [Header("In the order of the lists in Wardrobe. The first is always nothing")]
        public Piece[] hats;
        public Piece[] shades, bags;
        [Tooltip("Gold, silver")]
        public Material[] chains;
        public Material strap;

        static GearSet loaded;
        public static GearSet Get => loaded != null ? loaded : loaded = Resources.Load<GearSet>("Gear");
    }
}
