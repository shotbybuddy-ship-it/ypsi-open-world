using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Dress The Practice Scene. Gives the TestDrive blocks the same fronts as the city and
    /// adds curbs, trees and streetlights. The blocks' own collision boxes stay exactly as they are.
    /// </summary>
    public static class PracticeScene
    {
        const string Folder = "Assets/_Project/Data/TestDrive/", ScenePath = "Assets/_Project/Scenes/TestDrive.unity";
        const float RoadEdge = 6f, Length = 200f;

        [MenuItem("Lil Ypsi/Dress The Practice Scene")]
        public static void Dress()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Transform world = GameObject.Find("World").transform;
            if (world.Find("Dressing") is Transform old) Object.DestroyImmediate(old.gameObject);
            var dressing = new GameObject("Dressing") { isStatic = true }.transform;
            dressing.SetParent(world, false);

            var town = ScriptableObject.CreateInstance<CityBuildings>();
            town.cityName = "TestDrive";
            BoxCollider[] blocks = Object.FindObjectsByType<BoxCollider>().Where(b => b.name.StartsWith("Block_")).OrderBy(b => b.name).ToArray();
            town.buildings = blocks.Select(AsBuilding).ToArray();
            List<BuildingMeshBuilder.Square> squares = BuildingMeshBuilder.Build(town);
            var walks = ScriptableObject.CreateInstance<CityWalks>();
            walks.sidewalks = new[] { -1, 1 }.Select(side => new CityWalks.Walk { width = 1.9f, points = new[] { new Vector2(side * (RoadEdge + 1.05f), -Length), new Vector2(side * (RoadEdge + 1.05f), Length) } }).ToArray();
            List<Mesh> paths = WalkMeshBuilder.Sidewalks(walks, _ => 0.08f);
            Mesh grass = Sheet("Practice grass", 200f, 200f), road = Sheet("Practice road", RoadEdge, Length);
            MapFiles.SaveMeshes(squares.Select(s => s.visible).Concat(paths).Append(grass).Append(road), Folder + "TestDriveMeshes.asset");

            foreach (BoxCollider block in blocks) block.GetComponent<Renderer>().enabled = false;
            foreach (BuildingMeshBuilder.Square s in squares) Add(s.visible, "Buildings");
            foreach (Mesh path in paths) Add(path, "Sidewalk").AddComponent<MeshCollider>().sharedMesh = path;
            // The flat boxes keep their collision. Only what you see changes, so the pictures are the right size.
            Cover("Grass", grass, -0.05f);
            Cover("Road", road, 0f);

            var scenery = ScriptableObject.CreateInstance<CityScenery>();
            scenery.cityName = "TestDrive";
            scenery.spots = Beside(blocks).ToArray();
            MapFiles.Save(scenery, Folder + "TestDriveScenery.asset");
            AssetDatabase.SaveAssets();
            const string prefab = "Assets/_Project/Prefabs/TestDriveScenery.prefab";
            SceneryImporter.SavePrefab(AssetDatabase.LoadAssetAtPath<CityScenery>(Folder + "TestDriveScenery.asset"), "TestDriveScenery", prefab);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), dressing);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Scenery] Practice scene: {blocks.Length} blocks dressed");

            GameObject Add(Mesh mesh, string material)
            {
                var part = new GameObject(mesh.name) { isStatic = true };
                part.transform.SetParent(dressing, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{material}.mat");
                return part;
            }

            void Cover(string name, Mesh mesh, float height)
            {
                world.Find(name).GetComponent<Renderer>().enabled = false;
                GameObject cover = Add(mesh, name == "Road" ? "Asphalt" : "Grass");
                cover.transform.localPosition = Vector3.up * height;
                cover.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static CityBuildings.Building AsBuilding(BoxCollider block)
        {
            Bounds b = block.bounds;
            float left = b.min.x, right = b.max.x, back = b.min.z, front = b.max.z;
            var outline = new[] { new Vector2(left, back), new Vector2(left, front), new Vector2(right, front), new Vector2(right, back) };
            int street = b.center.x < 0f ? 2 : 0; // the wall that faces the road
            return new CityBuildings.Building
            {
                address = "", height = b.max.y, groundHeight = 0f, floors = Mathf.Max(1, Mathf.RoundToInt(b.max.y / 3.3f)), useCode = 21,
                floorHeight = 0.05f, frontWall = street, streetWalls = new[] { street }, outline = outline,
            };
        }

        static IEnumerable<CityScenery.Spot> Beside(BoxCollider[] blocks)
        {
            int number = 0;
            for (float z = -190f; z <= 190f; z += 13f, number++)
                foreach (int side in new[] { -1, 1 })
                {
                    bool lamp = number % 3 == 0;
                    if (lamp && (number / 3 % 2 == 0) != (side < 0)) continue;
                    var p = new Vector3(side * (RoadEdge + (lamp ? 2.4f : 3.6f)), -0.05f, z);
                    float room = blocks.Min(b => Vector3.Distance(b.bounds.ClosestPoint(p), p));
                    if (room < 0.4f) continue;
                    int kind = lamp ? (room < 15f ? SceneryModels.TownLamp : SceneryModels.StreetLamp) : room < 3.2f ? SceneryModels.SmallTree : number % 3;
                    if (!lamp && room < 1.6f) continue;
                    yield return new CityScenery.Spot { kind = kind, position = p, turn = lamp ? -90f * side : number * 47f, size = lamp ? 1f : 0.9f + 0.25f * Noise.Random(number, side + 3, 5) };
                }
        }

        static Mesh Sheet(string name, float halfWidth, float halfLength)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-halfWidth, 0f, -halfLength), new Vector3(-halfWidth, 0f, halfLength), new Vector3(halfWidth, 0f, halfLength), new Vector3(halfWidth, 0f, -halfLength) };
            mesh.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
            mesh.uv = mesh.vertices.Select(v => new Vector2(v.x, v.z)).ToArray();
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
