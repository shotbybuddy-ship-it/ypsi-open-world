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
        const float LowestMeasured = 2.5f, FloorHeight = 3.2f, RoofExtra = 0.8f;

        [MenuItem("Lil Ypsi/Import Ypsi Buildings")]
        public static void Import()
        {
            var city = ScriptableObject.CreateInstance<CityBuildings>();
            city.cityName = "Ypsi";
            city.buildings = MapFiles.ReadWorld()["buildings"].Select(Read).Where(b => b.outline.Length > 2).ToArray();
            int count = city.buildings.Length;

            List<Mesh> meshes = BuildingMeshBuilder.Build(city);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(meshes[0], MeshPath);
            foreach (Mesh mesh in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(mesh, MeshPath);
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

        static CityBuildings.Building Read(JToken json)
        {
            List<Vector2> outline = MapFiles.Points(json["p"]);
            if (outline.Count > 1 && Vector2.Distance(outline[0], outline[^1]) < 0.05f) outline.RemoveAt(outline.Count - 1);
            if (Polygon.ClockwiseArea(outline) < 0f) outline.Reverse();

            int floors = Mathf.Max(1, (int?)json["st"] ?? 1);
            float height = (float?)json["h"] ?? 0f;
            return new CityBuildings.Building
            {
                address = (string)json["a"] ?? "",
                height = height >= LowestMeasured ? height : floors * FloorHeight + RoofExtra,
                floors = floors,
                yearBuilt = (int?)json["yr"] ?? 0,
                useCode = (int?)json["t"] ?? 0,
                isHome = ((float?)json["nr"] ?? 0f) <= 0f,
                outline = outline.ToArray(),
            };
        }
    }
}
