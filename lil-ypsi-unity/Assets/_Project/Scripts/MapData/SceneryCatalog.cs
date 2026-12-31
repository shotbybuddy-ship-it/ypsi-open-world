using System;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>The tree and streetlight models, shared by every city.</summary>
    public class SceneryCatalog : ScriptableObject
    {
        public Material material;
        public Kind[] kinds = Array.Empty<Kind>();

        [Serializable]
        public class Kind
        {
            public string name;
            public Mesh near, far;
            [Tooltip("Metres. Not drawn past this.")]
            public float farthest = 700f;
            [Tooltip("Hidden while the camera is inside it, so leaves never fill the screen. 0 = never.")]
            public float hideRadius;
            [Tooltip("Height of the middle of the leaves.")]
            public float hideHeight;
            [Tooltip("Metres. The solid part of a tree. 0 = nothing to bump into.")]
            public float trunkRadius, trunkHeight;
            [Tooltip("Where the light bulb is, and how many metres it shines. 0 = not a lamp.")]
            public Vector3 lamp;
            public float lampReach;
        }
    }
}
