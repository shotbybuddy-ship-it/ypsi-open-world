using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Shared by the map importers: reading the web game's map and saving Unity files.</summary>
    static class MapFiles
    {
        public const string Folder = "Assets/_Project/Data/Ypsi/";

        /// <summary>A file of the web game. Only ever read these, never write to them.</summary>
        public static string WebPath(string file) => Path.Combine(Application.dataPath, "../..", file);

        public static JObject ReadWorld() => JObject.Parse(File.ReadAllText(WebPath("data/world.json")));

        /// <summary>Reads points and drops repeats. The web map's z points south; ours points north.</summary>
        public static List<Vector2> Points(JToken json)
        {
            var points = new List<Vector2>();
            foreach (JToken p in json)
            {
                var point = new Vector2((float)p[0], -(float)p[1]);
                if (points.Count == 0 || Vector2.Distance(points[^1], point) > 0.05f) points.Add(point);
            }
            return points;
        }

        /// <summary>Replaces a file of generated meshes.</summary>
        public static void SaveMeshes(IEnumerable<Mesh> meshes, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            bool first = true;
            foreach (Mesh mesh in meshes)
            {
                if (first) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                first = false;
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Saves an asset. Updating in place keeps the links from scenes.</summary>
        public static void Save(Object fresh, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Object existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing == null) { AssetDatabase.CreateAsset(fresh, path); return; }
            fresh.name = existing.name;
            EditorUtility.CopySerialized(fresh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(fresh);
        }
    }
}
