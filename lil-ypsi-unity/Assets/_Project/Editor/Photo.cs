using System.IO;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// A photographed surface from Assets/Textures/Real (ambientCG, CC0): colour, height and roughness, 1024 dots
    /// wide. The painters mix these into our own pictures, so the game loads no more pictures than before.
    /// </summary>
    class Photo
    {
        readonly int size;
        readonly Color[] colour; // 1 = as bright as the middle of the photo, so any wall colour can be put on it
        readonly float[] height, rough;

        /// <param name="shrink">How many dots of the photo go into one, so it stays calm when it is drawn small.</param>
        /// <param name="even">How much of the big stains to take out. They would show how often the picture repeats.</param>
        /// <param name="grey">Takes this much of the photo's own colour away.</param>
        public Photo(string name, int shrink, float even, float grey = 0f)
        {
            string folder = "Assets/Textures/Real/" + name + "/";
            Color[] raw = Read(folder + "Color.jpg", shrink, out size), h = Read(folder + "Displacement.jpg", shrink, out _), r = Read(folder + "Roughness.jpg", shrink, out _);
            (colour, height, rough) = (new Color[raw.Length], new float[raw.Length], new float[raw.Length]);
            Color mean = Mean(raw);
            float low = 1f, high = 0f;
            foreach (Color c in h) (low, high) = (Mathf.Min(low, c.r), Mathf.Max(high, c.r));
            float[] around = Blurred(raw, size, size / 7);
            float middle = Grey(mean);
            for (int k = 0; k < raw.Length; k++)
            {
                float own = Grey(raw[k]) / middle, calm = Mathf.Lerp(1f, middle / Mathf.Max(around[k], 0.01f), even);
                var c = new Color(raw[k].r / mean.r, raw[k].g / mean.g, raw[k].b / mean.b);
                colour[k] = Color.Lerp(c, new Color(own, own, own), grey) * calm;
                (height[k], rough[k]) = (Mathf.InverseLerp(low, high, h[k].r), r[k].r);
            }
        }

        /// <summary>Repeats in both directions.</summary>
        public (Color colour, float height, float smooth) At(float u, float v)
        {
            float x = Mathf.Repeat(u, 1f) * size, y = Mathf.Repeat(v, 1f) * size;
            int i = (int)x % size, j = (int)y % size, i2 = (i + 1) % size, j2 = (j + 1) % size;
            float s = x - (int)x, t = y - (int)y;
            int a = j * size + i, b = j * size + i2, c = j2 * size + i, d = j2 * size + i2;
            return (Color.Lerp(Color.Lerp(colour[a], colour[b], s), Color.Lerp(colour[c], colour[d], s), t),
                    Mathf.Lerp(Mathf.Lerp(height[a], height[b], s), Mathf.Lerp(height[c], height[d], s), t),
                    1f - Mathf.Lerp(Mathf.Lerp(rough[a], rough[b], s), Mathf.Lerp(rough[c], rough[d], s), t));
        }

        static float Grey(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        static Color Mean(Color[] all)
        {
            Color sum = Color.clear;
            foreach (Color c in all) sum += c;
            return sum / all.Length;
        }

        static Color[] Read(string path, int shrink, out int size)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            picture.LoadImage(File.ReadAllBytes(path));
            Color[] all = picture.GetPixels();
            int wide = picture.width;
            Object.DestroyImmediate(picture);
            size = wide / shrink;
            var small = new Color[size * size];
            for (int j = 0; j < size * shrink; j++)
                for (int i = 0; i < size * shrink; i++) small[j / shrink * size + i / shrink] += all[j * wide + i] / (shrink * shrink);
            return small;
        }

        // How bright it is around each dot. Goes round the edges, because the photo repeats.
        static float[] Blurred(Color[] from, int size, int reach)
        {
            var now = new float[from.Length];
            for (int k = 0; k < now.Length; k++) now[k] = Grey(from[k]);
            foreach (int step in new[] { 1, size, 1, size })
            {
                var next = new float[now.Length];
                for (int line = 0; line < size; line++)
                {
                    int start = step == 1 ? line * size : line;
                    float sum = 0f;
                    for (int i = -reach; i <= reach; i++) sum += now[start + (i + size) % size * step];
                    for (int i = 0; i < size; i++)
                    {
                        next[start + i * step] = sum / (reach * 2 + 1);
                        sum += now[start + (i + reach + 1) % size * step] - now[start + (i - reach + size) % size * step];
                    }
                }
                now = next;
            }
            return now;
        }
    }
}
