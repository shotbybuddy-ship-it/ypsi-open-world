using System.Linq;
using LilYpsi.MapData;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Roads. Refreshes the road data and meshes from the web game's map.
    /// Scenes that use the meshes update by themselves.
    /// </summary>
    public static class RoadImporter
    {
        const string DataPath = MapFiles.Folder + "YpsiRoads.asset";
        const string AsphaltPath = MapFiles.Folder + "YpsiAsphalt.asset";
        const string LinesPath = MapFiles.Folder + "YpsiCentreLines.asset";
        const float AsphaltHeight = 0.05f, LineHeight = 0.09f; // above the ground

        [MenuItem("Lil Ypsi/Import Ypsi Roads")]
        public static void Import()
        {
            var city = ScriptableObject.CreateInstance<CityRoads>();
            city.cityName = "Ypsi";
            city.roads = ReadRoads();
            int count = city.roads.Length;
            var ground = new GroundHeights();

            MapFiles.Save(RoadMeshBuilder.Asphalt(city, p => ground.Road(p) + AsphaltHeight), AsphaltPath);
            MapFiles.Save(RoadMeshBuilder.CentreLines(city, p => ground.Road(p) + LineHeight), LinesPath);
            MapFiles.Save(city, DataPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Roads] Imported {count} road pieces");
        }

        public static CityRoads.Road[] ReadRoads() =>
            MapFiles.ReadWorld()["roads"].Select(Read).Where(r => r.points.Length > 1).ToArray();

        static CityRoads.Road Read(JToken json) => new()
        {
            name = (string)json["n"] ?? "",
            width = (float)json["w"],
            lanes = (int)json["lanes"],
            roadClass = (int)json["nfc"],
            points = MapFiles.Points(json["p"]).ToArray(),
        };
    }
}
