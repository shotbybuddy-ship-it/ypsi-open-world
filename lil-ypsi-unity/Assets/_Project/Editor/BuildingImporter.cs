using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Buildings. Rebuilds the building data, the meshes and the
    /// YpsiBuildings prefab from the web game's map. Scenes that use the prefab update by themselves.
    /// </summary>
    public static class BuildingImporter
    {
        const string DataPath = MapFiles.Folder + "YpsiBuildings.asset";
        const string MeshPath = MapFiles.Folder + "YpsiBuildingMeshes.asset";
        const string PrefabPath = "Assets/_Project/Prefabs/YpsiBuildings.prefab";
        const string MaterialPath = "Assets/_Project/Materials/Buildings.mat";
        const float LeastAboveHill = 2.5f;
        const float LowestMeasured = 2.5f, FloorHeight = 3.2f, RoofExtra = 0.8f;

        [MenuItem("Lil Ypsi/Import Ypsi Buildings")]
        public static void Import()
        {
            var ground = new GroundHeights();
            var roads = new RoadFinder(RoadImporter.ReadRoads());
            var city = ScriptableObject.CreateInstance<CityBuildings>();
            city.cityName = "Ypsi";
            city.buildings = MapFiles.ReadWorld()["buildings"].Select(b => Read(b, ground, roads)).Where(b => b.outline.Length > 2).ToArray();
            int count = city.buildings.Length;

            List<BuildingMeshBuilder.Square> squares = BuildingMeshBuilder.Build(city);
            MapFiles.SaveMeshes(squares.SelectMany(s => new[] { s.visible, s.solid }), MeshPath);
            int pitched = city.buildings.Count(b => new RoofPlan(b).pitched), homes = city.buildings.Count(b => b.isHome);
            MapFiles.Save(city, DataPath);
            AssetDatabase.SaveAssets();
            SavePrefab(squares);
            Debug.Log($"[Buildings] Imported {count} buildings in {squares.Count} squares, {squares.Sum(s => s.visible.vertexCount)} points, {pitched} of {homes} homes with a pitched roof");
        }

        static void SavePrefab(List<BuildingMeshBuilder.Square> squares)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var root = new GameObject("YpsiBuildings") { isStatic = true };
            foreach (BuildingMeshBuilder.Square s in squares)
            {
                var square = new GameObject(s.visible.name) { isStatic = true };
                square.transform.SetParent(root.transform);
                square.AddComponent<MeshFilter>().sharedMesh = s.visible;
                square.AddComponent<MeshRenderer>().sharedMaterial = material;
                square.AddComponent<MeshCollider>().sharedMesh = s.solid;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        static CityBuildings.Building Read(JToken json, GroundHeights ground, RoadFinder roads)
        {
            List<Vector2> outline = MapFiles.Points(json["p"]);
            if (outline.Count > 1 && Vector2.Distance(outline[0], outline[^1]) < 0.05f) outline.RemoveAt(outline.Count - 1);
            if (Polygon.ClockwiseArea(outline) < 0f) outline.Reverse();

            int floors = Mathf.Max(1, (int?)json["st"] ?? 1);
            float height = (float?)json["h"] ?? 0f;
            if (height < LowestMeasured) height = floors * FloorHeight + RoofExtra;
            float lowest = outline.Min(ground.Ground), highest = outline.Max(ground.Ground);
            bool isHome = ((float?)json["nr"] ?? 0f) <= 0f;
            string address = (string)json["a"] ?? "";
            (int front, int[] street) = FrontFinder.Find(outline, address, roads);
            var building = new CityBuildings.Building
            {
                address = address,
                groundHeight = lowest,
                // On a steep bank, keep the roof clear of the uphill side.
                height = Mathf.Max(height, highest - lowest + LeastAboveHill),
                floors = floors,
                yearBuilt = (int?)json["yr"] ?? 0,
                useCode = (int?)json["t"] ?? 0,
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
