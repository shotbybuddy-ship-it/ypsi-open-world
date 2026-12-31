using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Paint Grass And Asphalt. Draws two pictures that repeat without a seam and puts
    /// them on the Grass and Asphalt materials. The ground meshes use metres as picture positions.
    /// </summary>
    public static class SurfacePainter
    {
        const string Folder = "Assets/_Project/Materials/";
        const float GrassMetres = 14f, AsphaltMetres = 7f; // size of one repeat

        [MenuItem("Lil Ypsi/Paint Grass And Asphalt")]
        public static void Paint()
        {
            Color turf = new(0.345f, 0.385f, 0.255f), dry = new(0.43f, 0.415f, 0.29f), deep = new(0.275f, 0.325f, 0.205f);
            Save("Grass", 1024, GrassMetres, (x, y, i, j) =>
            {
                float patches = Noise.Tiling(x, y, 4, 4, 3), blades = Noise.Tiling(x, y, 128, 3, 9);
                Color c = Color.Lerp(turf, dry, Mathf.Clamp01((patches - 0.52f) * 2.2f));
                c = Color.Lerp(c, deep, Mathf.Clamp01((0.46f - patches) * 2.2f));
                return c * (0.80f + blades * 0.4f);
            });

            Color tar = new(0.235f, 0.235f, 0.24f);
            Save("Asphalt", 1024, AsphaltMetres, (x, y, i, j) =>
            {
                float wear = Noise.Tiling(x, y, 3, 4, 21), grain = Noise.Random(i, j, 5), stone = Noise.Tiling(x, y, 256, 1, 31);
                // Thin dark lines where two soft shapes meet look like old sealed cracks.
                float crack = Mathf.Abs(Noise.Tiling(x, y, 4, 5, 47) - 0.5f);
                float shade = 0.90f + wear * 0.2f + (grain - 0.5f) * 0.10f + (stone > 0.86f ? 0.12f : 0f);
                if (crack < 0.0045f && wear > 0.5f) shade *= 0.78f;
                return tar * shade;
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[Surfaces] Painted Grass.png and Asphalt.png");
        }

        static void Save(string name, int size, float metres, Func<float, float, int, int, Color> colour)
        {
            var pixels = new Color[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++) pixels[j * size + i] = colour((float)i / size, (float)j / size, i, j);
            var picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(Folder + name + ".png", picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);

            AssetDatabase.ImportAsset(Folder + name + ".png");
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png"));
            material.SetTextureScale("_BaseMap", Vector2.one / metres);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(material);
        }
    }
}
