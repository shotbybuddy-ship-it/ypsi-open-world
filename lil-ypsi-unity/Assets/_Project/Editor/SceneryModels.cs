using System.Collections.Generic;
using System.IO;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Models of the trees and streetlights. They share one material, whose small picture has one
    /// colour per column, fading from shade at the bottom to light at the top.
    /// </summary>
    static class SceneryModels
    {
        const string Folder = "Assets/_Project/Data/Scenery/", MeshPath = Folder + "SceneryMeshes.asset", CatalogPath = Folder + "SceneryCatalog.asset", PicturePath = Folder + "SceneryColours.png", MaterialPath = Folder + "Scenery.mat";

        public const int Trees = 5; // the first kinds are trees
        public const int SmallTree = 3, StreetLamp = 5, TownLamp = 6;

        enum Colour { Bark, Maple, Oak, Linden, Crab, Spruce, Metal, Lamp, Iron }
        static readonly (string low, string high)[] Colours =
        {
            ("2C241D", "4A3D32"), ("2B3519", "6B7A3A"), ("263019", "586A38"), ("333D20", "77824A"), ("423C24", "80774A"), ("1E2A21", "445845"), ("56595B", "777B7D"), ("D8D3BF", "F4EFDC"), ("1F2422", "343A37"),
        };

        /// <summary>For the shader: which part of the picture is a lamp (x to y) and which part is leaves (z to w).</summary>
        public static Vector4 LampAndLeaves => new((float)Colour.Lamp / Colours.Length, ((int)Colour.Lamp + 1f) / Colours.Length, (float)Colour.Maple / Colours.Length, ((int)Colour.Spruce + 1f) / Colours.Length);

        /// <summary>Only the models. Where trees and lamps stand, and how thick a trunk is to bump into, stays the same.</summary>
        [MenuItem("Lil Ypsi/Rebuild Trees And Streetlights")]
        public static void Rebuild() => Make();

        public static SceneryCatalog Make()
        {
            var catalog = ScriptableObject.CreateInstance<SceneryCatalog>();
            catalog.material = Paint();
            SceneryCatalog.Kind[] kinds = catalog.kinds = new[]
            {
                Tree("Maple", Colour.Maple, 2.5f, 7.6f, 2.5f, 5, 11),
                Tree("Oak", Colour.Oak, 2.7f, 8.4f, 2.9f, 6, 23),
                Tree("Linden", Colour.Linden, 2.4f, 8.2f, 2.0f, 4, 37),
                Tree("Crabapple", Colour.Crab, 2.1f, 4.9f, 1.55f, 4, 51),
                Spruce(),
                StreetLight(),
                TownLight(),
            };
            var meshes = new List<Mesh>();
            foreach (SceneryCatalog.Kind k in kinds) { meshes.Add(k.near); meshes.Add(k.far); }
            MapFiles.SaveMeshes(meshes, MeshPath);
            MapFiles.Save(catalog, CatalogPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<SceneryCatalog>(CatalogPath);
        }

        static Vector2 At(Colour colour, float light) => new(((int)colour + 0.5f) / Colours.Length, Mathf.Lerp(0.03f, 0.97f, light));

        // A trunk with a crown of overlapping lumpy balls.
        static SceneryCatalog.Kind Tree(string name, Colour leaves, float crownBottom, float height, float radius, int blobs, int seed)
        {
            var near = new SolidShape { colour = At(Colour.Bark, 0.5f) };
            float crown = height - crownBottom, middle = crownBottom + crown * 0.5f;
            near.Tube(Vector3.down * 0.3f, new Vector3(0f, crownBottom + crown * 0.35f, 0f), 0.055f * radius + 0.07f, 0.05f * radius, 7, false);
            near.Blob(new Vector3(0f, middle + crown * 0.12f, 0f), new Vector3(radius * 0.72f, crown * 0.40f, radius * 0.72f), 1, 0.22f, seed, At(leaves, 0f), At(leaves, 1f), crownBottom, height);
            // Three storeys of leaves, narrower towards the top, each lower one on a branch.
            foreach ((int count, float low, float wide, float ball) in new[] { (blobs, 0.27f, 0.58f, 0.44f), (blobs - 1, 0.55f, 0.46f, 0.38f), (2, 0.82f, 0.20f, 0.33f) })
                for (int i = 0; i < count; i++)
                {
                    int id = i + (int)(low * 100f);
                    float angle = (i + Noise.Random(id, 1, seed) * 0.6f + low * 2f) * Mathf.PI * 2f / count, up = low + 0.12f * (Noise.Random(id, 2, seed) - 0.5f), size = ball + 0.12f * Noise.Random(id, 3, seed);
                    var at = new Vector3(Mathf.Cos(angle) * radius * wide, crownBottom + crown * up, Mathf.Sin(angle) * radius * wide);
                    near.Blob(at, new Vector3(radius * size, crown * size * 0.50f, radius * size), 1, 0.34f, seed + id * 5, At(leaves, 0f), At(leaves, 1f), crownBottom, height);
                    if (low < 0.3f) near.Tube(new Vector3(0f, crownBottom * 0.86f, 0f), at, 0.03f * radius + 0.02f, 0.02f, 4, false);
                }
            var far = new SolidShape { colour = At(Colour.Bark, 0.4f) };
            far.Tube(Vector3.zero, new Vector3(0f, crownBottom + 0.4f, 0f), 0.2f, 0.15f, 3, false);
            far.Blob(new Vector3(0f, middle, 0f), new Vector3(radius * 0.95f, crown * 0.5f, radius * 0.95f), 1, 0.3f, seed, At(leaves, 0f), At(leaves, 1f), crownBottom, height);
            return new SceneryCatalog.Kind { name = name, near = near.ToMesh(name), far = far.ToMesh(name + " far"), farthest = 900f, hideRadius = radius * 1.15f, hideHeight = middle, trunkRadius = 0.055f * radius + 0.07f, trunkHeight = crownBottom + crown * 0.35f };
        }

        static SceneryCatalog.Kind Spruce()
        {
            SolidShape near = Cones(9, 5), far = Cones(5, 2);
            return new SceneryCatalog.Kind { name = "Spruce", near = near.ToMesh("Spruce"), far = far.ToMesh("Spruce far"), farthest = 900f, hideRadius = 1.7f, hideHeight = 3.5f, trunkRadius = 0.17f, trunkHeight = 3.5f };

            static SolidShape Cones(int sides, int layers)
            {
                var shape = new SolidShape { colour = At(Colour.Bark, 0.4f) };
                shape.Tube(Vector3.down * 0.3f, Vector3.up * 1.6f, 0.17f, 0.14f, 5, false);
                for (int i = 0; i < layers; i++)
                {
                    float t = (float)i / layers, low = 1.1f + t * 5.6f, radius = Mathf.Lerp(1.75f, 0.5f, t);
                    shape.colour = At(Colour.Spruce, 0.25f + t * 0.6f);
                    shape.Tube(new Vector3(0f, low, 0f), new Vector3(0f, low + 7.4f / layers + 0.5f, 0f), radius, 0.03f, sides);
                }
                return shape;
            }
        }

        // A tall pole with an arm over the road. The arm points forward.
        static SceneryCatalog.Kind StreetLight()
        {
            var near = new SolidShape { colour = At(Colour.Metal, 0.6f) };
            near.Tube(Vector3.down * 0.3f, Vector3.up * 0.35f, 0.16f, 0.14f, 8);
            near.Tube(Vector3.up * 0.3f, Vector3.up * 7.4f, 0.095f, 0.06f, 8, false);
            near.Tube(new Vector3(0f, 7.35f, 0f), new Vector3(0f, 7.75f, 1.0f), 0.05f, 0.045f, 6, false);
            near.Tube(new Vector3(0f, 7.75f, 1.0f), new Vector3(0f, 7.8f, 1.9f), 0.045f, 0.04f, 6, false);
            near.Box(new Vector3(0f, 7.81f, 2.15f), new Vector3(0.26f, 0.09f, 0.62f));
            near.colour = At(Colour.Lamp, 0.8f);
            near.Box(new Vector3(0f, 7.755f, 2.2f), new Vector3(0.19f, 0.03f, 0.40f));
            var far = new SolidShape { colour = At(Colour.Metal, 0.6f) };
            far.Tube(Vector3.zero, Vector3.up * 7.6f, 0.1f, 0.07f, 3, false);
            far.Box(new Vector3(0f, 7.8f, 1.2f), new Vector3(0.12f, 0.08f, 2.4f));
            return new SceneryCatalog.Kind { name = "Street lamp", near = near.ToMesh("Street lamp"), far = far.ToMesh("Street lamp far"), farthest = 420f, lamp = new Vector3(0f, 7.7f, 2.2f), lampReach = 25f };
        }

        // An old-style iron post with a round lamp, for streets with shops.
        static SceneryCatalog.Kind TownLight()
        {
            var near = new SolidShape { colour = At(Colour.Iron, 0.6f) };
            near.Tube(Vector3.down * 0.3f, Vector3.up * 0.18f, 0.21f, 0.21f, 8);
            near.Tube(Vector3.up * 0.18f, Vector3.up * 0.75f, 0.15f, 0.09f, 8);
            near.Tube(Vector3.up * 0.7f, Vector3.up * 3.3f, 0.065f, 0.05f, 8, false);
            near.Tube(Vector3.up * 3.25f, Vector3.up * 3.45f, 0.06f, 0.16f, 8);
            near.Tube(Vector3.up * 4.02f, Vector3.up * 4.18f, 0.17f, 0.02f, 8);
            near.Blob(new Vector3(0f, 3.75f, 0f), new Vector3(0.21f, 0.33f, 0.21f), 1, 0f, 1, At(Colour.Lamp, 0.2f), At(Colour.Lamp, 1f), 3.4f, 4.0f);
            var far = new SolidShape { colour = At(Colour.Iron, 0.6f) };
            far.Tube(Vector3.zero, Vector3.up * 3.45f, 0.09f, 0.06f, 3, false);
            far.colour = At(Colour.Lamp, 0.7f);
            far.Tube(Vector3.up * 3.42f, Vector3.up * 4.1f, 0.2f, 0.12f, 4);
            return new SceneryCatalog.Kind { name = "Town lamp", near = near.ToMesh("Town lamp"), far = far.ToMesh("Town lamp far"), farthest = 320f, lamp = new Vector3(0f, 3.75f, 0f), lampReach = 15f };
        }

        static Material Paint()
        {
            const int wide = 8, high = 32; // points per colour
            Directory.CreateDirectory(Folder);
            var picture = new Texture2D(Colours.Length * wide, high, TextureFormat.RGB24, false);
            for (int c = 0; c < Colours.Length; c++)
            {
                ColorUtility.TryParseHtmlString("#" + Colours[c].low, out Color low);
                ColorUtility.TryParseHtmlString("#" + Colours[c].high, out Color top);
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < wide; x++) picture.SetPixel(c * wide + x, y, Color.Lerp(low, top, y / (high - 1f)));
            }
            File.WriteAllBytes(PicturePath, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(PicturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find(CityLook.ShaderName)), MaterialPath);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath));
            material.SetFloat("_Smoothness", 0.05f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
