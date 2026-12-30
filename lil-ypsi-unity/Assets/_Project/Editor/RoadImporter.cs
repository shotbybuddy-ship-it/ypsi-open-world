using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Roads. Reads the web game's data/world.json (never writes to it)
    /// and refreshes the road data and meshes. Scenes that use the meshes update by themselves.
    /// </summary>
    public static class RoadImporter
    {
        public const string DataPath = "Assets/_Project/Data/Ypsi/YpsiRoads.asset";
        public const string AsphaltPath = "Assets/_Project/Data/Ypsi/YpsiAsphalt.asset";
        public const string LinesPath = "Assets/_Project/Data/Ypsi/YpsiCentreLines.asset";
        const float AsphaltHeight = 0.05f, LineHeight = 0.08f; // above the grass

        [MenuItem("Lil Ypsi/Import Ypsi Roads")]
        public static void Import()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../data/world.json"));
            var city = ScriptableObject.CreateInstance<CityRoads>();
            city.cityName = "Ypsi";
            city.roads = JObject.Parse(File.ReadAllText(source))["roads"].Select(Read).Where(r => r.points.Length > 1).ToArray();

            Directory.CreateDirectory(Path.GetDirectoryName(DataPath));
            Save(city, DataPath);
            Save(RoadMeshBuilder.Asphalt(city, AsphaltHeight), AsphaltPath);
            Save(RoadMeshBuilder.CentreLines(city, LineHeight), LinesPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Roads] Imported {city.roads.Length} road pieces from {source}");
        }

        static CityRoads.Road Read(JToken json)
        {
            var points = new List<Vector2>();
            foreach (JToken p in json["p"])
            {
                // The web map's z points south. Unity's points north.
                var point = new Vector2((float)p[0], -(float)p[1]);
                if (points.Count == 0 || Vector2.Distance(points[^1], point) > 0.05f) points.Add(point);
            }
            return new CityRoads.Road
            {
                name = (string)json["n"] ?? "",
                width = (float)json["w"],
                lanes = (int)json["lanes"],
                roadClass = (int)json["nfc"],
                points = points.ToArray(),
            };
        }

        // Updating in place keeps the links from scenes.
        static void Save(Object fresh, string path)
        {
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing == null) { AssetDatabase.CreateAsset(fresh, path); return; }
            fresh.name = existing.name;
            EditorUtility.CopySerialized(fresh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(fresh);
        }
    }
}
