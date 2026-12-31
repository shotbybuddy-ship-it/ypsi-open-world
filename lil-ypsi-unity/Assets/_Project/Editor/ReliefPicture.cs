using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Saves the relief that goes with a painted picture, for the shader LilYpsi/City. Red and green are the
    /// slope sideways and up, blue is how smooth it is, alpha is above one half where there is window glass.
    /// </summary>
    class ReliefPicture
    {
        readonly int size;
        readonly bool repeats;
        public readonly float[] height, smooth, glass;

        public ReliefPicture(int size, bool repeats)
        {
            (this.size, this.repeats) = (size, repeats);
            (height, smooth, glass) = (new float[size * size], new float[size * size], new float[size * size]);
        }

        /// <param name="most">The most dots across in the game, when that is less than what was painted.</param>
        public void Save(string path, float strength, int most = 0)
        {
            var pixels = new Color32[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float across = (At(i + 1, j) - At(i - 1, j)) * strength, up = (At(i, j + 1) - At(i, j - 1)) * strength;
                    int k = j * size + i;
                    pixels[k] = new Color(Half(across), Half(up), Mathf.Clamp01(smooth[k]), 0.25f + 0.75f * glass[k]);
                }
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            picture.SetPixels32(pixels);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            Import(path, most > 0 ? most : size, repeats, true);

            static float Half(float slope) => Mathf.Clamp01(0.5f + 0.5f * slope);
        }

        float At(int i, int j)
        {
            i = repeats ? (i + size) % size : Mathf.Clamp(i, 0, size - 1);
            j = repeats ? (j + size) % size : Mathf.Clamp(j, 0, size - 1);
            return height[j * size + i];
        }

        /// <summary>The settings for every painted picture. Reliefs are half as sharp in the Performance preset, to save memory on phones. So is a colour picture that is very big.</summary>
        public static void Import(string path, int size, bool repeats, bool relief, bool big = false)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.wrapMode = repeats ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.sRGBTexture = !relief;
            importer.alphaSource = relief ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.ignoreMipmapLimit = !relief && !big;
            importer.SaveAndReimport();
        }
    }
}
