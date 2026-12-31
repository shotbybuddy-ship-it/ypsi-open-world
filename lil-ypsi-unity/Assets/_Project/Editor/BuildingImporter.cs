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
            var city = ScriptableObject.CreateInstance<CityBuildings>();
            city.cityName = "Ypsi";
            city.buildings = MapFiles.ReadWorld()["buildings"].Select(b => Read(b, ground)).Where(b => b.outline.Length > 2).ToArray();
            int count = city.buildings.Length;

            List<Mesh> meshes = BuildingMeshBuilder.Build(city);
            MapFiles.SaveMeshes(meshes, MeshPath);
            MapFiles.Save(city, DataPath);
            AssetDatabase.SaveAssets();
            SavePrefab(meshes);
            Debug.Log($"[Buildings] Imported {count} buildings in {meshes.Count} squares, {meshes.Sum(m => m.vertexCount)} points");
        }

        static void SavePrefab(List<Mesh> meshes)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var root = new GameObject("YpsiBuildings") { isStatic = true };
            foreach (Mesh mesh in meshes)
            {
                var square = new GameObject(mesh.name) { isStatic = true };
                square.transform.SetParent(root.transform);
                square.AddComponent<MeshFilter>().sharedMesh = mesh;
                square.AddComponent<MeshRenderer>().sharedMaterial = material;
                square.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        static CityBuildings.Building Read(JToken json, GroundHeights ground)
        {
            List<Vector2> outline = MapFiles.Points(json["p"]);
            if (outline.Count > 1 && Vector2.Distance(outline[0], outline[^1]) < 0.05f) outline.RemoveAt(outline.Count - 1);
            if (Polygon.ClockwiseArea(outline) < 0f) outline.Reverse();

            int floors = Mathf.Max(1, (int?)json["st"] ?? 1);
            float height = (float?)json["h"] ?? 0f;
            if (height < LowestMeasured) height = floors * FloorHeight + RoofExtra;
            float lowest = outline.Min(ground.Ground), highest = outline.Max(ground.Ground);
            return new CityBuildings.Building
            {
                address = (string)json["a"] ?? "",
                groundHeight = lowest,
                // On a steep bank, keep the roof clear of the uphill side.
                height = Mathf.Max(height, highest - lowest + LeastAboveHill),
                floors = floors,
                yearBuilt = (int?)json["yr"] ?? 0,
                useCode = (int?)json["t"] ?? 0,
                isHome = ((float?)json["nr"] ?? 0f) <= 0f,
                outline = outline.ToArray(),
            };
        }
    }
}
