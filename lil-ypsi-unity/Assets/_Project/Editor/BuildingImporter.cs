using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Works out the facts the game needs to draw a building: height, floors, front door, roof kind.
    /// Outlines and heights are real. Fronts and roof shapes are made up.
    /// </summary>
    static class BuildingImporter
    {
        const float LeastAboveHill = 2.5f;
        const float LowestMeasured = 2.5f, FloorHeight = 3.2f, RoofExtra = 0.8f;

        // Factories, schools and so on, for when the map does not say how much shop or office space there is.
        static readonly HashSet<int> NeverHomes = new() { 11, 13, 14, 21, 23, 31, 32, 33, 41, 42, 51, 52, 53, 61, 63, 65, 71, 92, 93, 95 };

        /// <summary>The web game's buildings.</summary>
        public static CityBuildings.Building[] ReadOld(BigMap map) => MapFiles.ReadWorld()["buildings"].Select(json =>
        {
            List<Vector2> outline = MapFiles.Points(json["p"]);
            if (outline.Count > 1 && Vector2.Distance(outline[0], outline[^1]) < 0.05f) outline.RemoveAt(outline.Count - 1);
            if (Polygon.ClockwiseArea(outline) < 0f) outline.Reverse();
            return Make(map, outline, (float?)json["h"] ?? 0f, (int?)json["st"] ?? 1, ((float?)json["nr"] ?? 0f) <= 0f, (string)json["a"] ?? "", (int?)json["yr"] ?? 0, (int?)json["t"] ?? 0);
        }).Where(b => b.outline.Length > 2).ToArray();

        public static CityBuildings.Building Read(BigMap map, RawMap.Building b) =>
            Make(map, b.outline, b.height, b.floors, b.shops <= 0f && !NeverHomes.Contains(b.useCode), b.address, b.yearBuilt, b.useCode);

        static CityBuildings.Building Make(BigMap map, List<Vector2> outline, float height, int floors, bool isHome, string address, int yearBuilt, int useCode)
        {
            GroundHeights ground = map.ground;
            RoadFinder roads = map.finder;
            floors = Mathf.Max(1, floors);
            if (height < LowestMeasured) height = floors * FloorHeight + RoofExtra;
            float lowest = outline.Min(ground.Ground), highest = outline.Max(ground.Ground);
            (int front, int[] street) = FrontFinder.Find(outline, address, roads);
            var building = new CityBuildings.Building
            {
                address = address,
                groundHeight = lowest,
                // On a steep bank, keep the roof clear of the uphill side.
                height = Mathf.Max(height, highest - lowest + LeastAboveHill),
                floors = floors,
                yearBuilt = yearBuilt,
                useCode = useCode,
                isHome = isHome,
                // Homes sit up a little. On a slope the ground floor starts at the high side.
                floorHeight = Mathf.Min(highest - lowest, 1.5f) + (isHome ? 0.35f : 0.05f),
                frontWall = front,
                streetWalls = street,
                outline = outline.ToArray(),
            };
            building.flatRoof = RoofOverRoad(new RoofPlan(building), roads);
            return building;
        }

        static bool RoofOverRoad(RoofPlan roof, RoadFinder roads)
        {
            if (!roof.pitched) return false;
            Vector2 across = new(roof.ridge.y, -roof.ridge.x);
            float length = roof.halfLength + BuildingMeshBuilder.Overhang, span = roof.halfSpan + BuildingMeshBuilder.Overhang;
            int steps = Mathf.CeilToInt(length * 2f), rows = Mathf.CeilToInt(span * 2f);
            for (int i = 0; i <= steps; i++)
                for (int j = 0; j <= rows; j++)
                    if (roads.EdgeDistance(roof.centre + roof.ridge * Mathf.Lerp(-length, length, (float)i / steps) + across * Mathf.Lerp(-span, span, (float)j / rows)) < 0f) return true;
            return false;
        }
    }
}
