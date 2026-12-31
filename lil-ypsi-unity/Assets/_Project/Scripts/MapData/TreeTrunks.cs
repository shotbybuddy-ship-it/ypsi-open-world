using System.Collections;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Makes tree trunks solid. The trees themselves are only drawn, so each one gets an invisible post
    /// to bump into. Trees never give way. Streetlights are left out: they will break away later.
    /// </summary>
    public static class TreeTrunks
    {
        /// <summary>A layer of their own, so the camera does not jump forward each time one passes behind the car.</summary>
        public const int Layer = 9;
        const int PerStep = 40;
        const float UnderGround = 0.5f;

        /// <summary>Each step makes a few. They all sit on one object called "Trees", which goes away with its parent.</summary>
        public static IEnumerable Plant(CityScenery.Spot[] spots, SceneryCatalog catalog, Transform parent)
        {
            GameObject root = null;
            int count = 0;
            foreach (CityScenery.Spot spot in spots)
            {
                SceneryCatalog.Kind kind = catalog.kinds[spot.kind];
                if (kind.trunkRadius <= 0f) continue;
                if (root == null)
                {
                    root = new GameObject("Trees") { layer = Layer };
                    root.transform.SetParent(parent, false);
                }
                var trunk = root.AddComponent<CapsuleCollider>();
                float top = kind.trunkHeight * spot.size;
                trunk.radius = kind.trunkRadius * spot.size;
                trunk.height = top + UnderGround;
                trunk.center = spot.position + Vector3.up * ((top - UnderGround) / 2f);
                if (++count % PerStep == 0) yield return null;
            }
        }
    }
}
