using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Import Ypsi Landmarks. Brings in the Water Tower and Signal Tower models from
    /// the web game's assets/landmarks.glb and rebuilds the YpsiLandmarks prefab.
    /// </summary>
    public static class LandmarkImporter
    {
        const string MeshPath = MapFiles.Folder + "YpsiLandmarkMeshes.asset";
        const string PrefabPath = "Assets/_Project/Prefabs/YpsiLandmarks.prefab";
        const string Materials = "Assets/_Project/Materials/Landmarks/";

        // Same spots as src/buildings.js, with z pointing north. Room is kept free of trees.
        public static readonly (string model, string name, Vector2 at, float room)[] Landmarks =
        {
            ("watertower", "Water Tower", new Vector2(-1206f, -57f), 14f),
            ("signaltower", "Signal Tower", new Vector2(89f, 9f), 6f),
        };

        [MenuItem("Lil Ypsi/Import Ypsi Landmarks")]
        public static void Import()
        {
            Dictionary<string, GlbReader.Model> models =
                GlbReader.Read(MapFiles.WebPath("assets/landmarks.glb"));
            MapFiles.SaveMeshes(models.Values.Select(m => m.mesh), MeshPath);

            var root = new GameObject("YpsiLandmarks") { isStatic = true };
            var ground = new GroundHeights();
            foreach ((string model, string name, Vector2 at, _) in Landmarks)
            {
                var landmark = new GameObject(name) { isStatic = true };
                landmark.transform.SetParent(root.transform);
                landmark.transform.position = new Vector3(at.x, ground.Ground(at), at.y);

                // The simple version takes over when the landmark looks small on screen.
                GlbReader.Model simple = models[model + "L"];
                var levels = landmark.AddComponent<LODGroup>();
                levels.SetLODs(new[]
                {
                    new LOD(0.25f, new[] { Part("Detailed", landmark, models[model]) }),
                    new LOD(0f, new[] { Part("Simple", landmark, simple) }),
                });
                levels.RecalculateBounds();
                landmark.AddComponent<MeshCollider>().sharedMesh = simple.mesh;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Landmarks] {string.Join(", ", models.Select(m => $"{m.Key} {m.Value.mesh.vertexCount} points, {m.Value.mesh.bounds.size.y:F1} m tall"))}");
        }

        static Renderer Part(string name, GameObject parent, GlbReader.Model model)
        {
            var part = new GameObject(name) { isStatic = true };
            part.transform.SetParent(parent.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = model.mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = model.materials.Select(m => AssetDatabase.LoadAssetAtPath<Material>($"{Materials}{m}.mat")).ToArray();
            return renderer;
        }
    }
}
