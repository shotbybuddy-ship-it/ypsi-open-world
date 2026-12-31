using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Paint Grass And Asphalt. Draws the ground: weathered asphalt with cracks and patches,
    /// uneven grass, stained sidewalk slabs and worn road paint. Asphalt and slabs are made from real photos. Every picture repeats without a seam and has
    /// a relief beside it. Run Dress The Materials afterwards.
    /// </summary>
    public static class SurfacePainter
    {
        const string Folder = "Assets/_Project/Materials/";
        /// <summary>Metres that one picture covers.</summary>
        public const float GrassMetres = 14f, AsphaltMetres = 8f, PaintMetres = 3f;
        /// <summary>Slabs in one picture of the sidewalk.</summary>
        public const int Slabs = 2;

        struct Spot
        {
            public Color colour;
            public float height, smooth;
        }

        [MenuItem("Lil Ypsi/Paint Grass And Asphalt")]
        public static void Paint()
        {
            Color turf = new(0.300f, 0.325f, 0.205f), dry = new(0.420f, 0.390f, 0.265f), deep = new(0.205f, 0.250f, 0.150f), soil = new(0.300f, 0.255f, 0.200f);
            Draw("Grass", 1024, 2.2f, (x, y, i, j) =>
            {
                float patches = Noise.Tiling(x, y, 4, 4, 3), blades = Noise.Tiling(x, y, 200, 2, 9), clumps = Noise.Tiling(x, y, 48, 2, 15), bare = Noise.Tiling(x, y, 7, 4, 77);
                Color c = Color.Lerp(turf, dry, Mathf.Clamp01((patches - 0.50f) * 2.2f));
                c = Color.Lerp(c, deep, Mathf.Clamp01((0.50f - patches) * 1.8f));
                c = Color.Lerp(c, soil, Mathf.Clamp01((bare - 0.68f) * 7f) * 0.7f);
                return new Spot { colour = c * (0.62f + blades * 0.5f + clumps * 0.26f), height = blades * 0.7f + clumps * 0.6f, smooth = 0.04f + blades * 0.08f };
            });

            // Old Michigan asphalt: grey stones in worn tar, frost cracks, some of them sealed, and a few repairs.
            (float x, float y, float w, float h)[] repairs = { (0.09f, 0.58f, 0.21f, 0.31f), (0.61f, 0.12f, 0.30f, 0.16f), (0.44f, 0.71f, 0.10f, 0.22f) };
            Color tar = new(0.300f, 0.298f, 0.294f);
            Photo plain = new("Asphalt010", 2, 0.8f, 0.8f), cracked = new("Asphalt011", 2, 0.8f, 0.85f), stony = new("Asphalt012", 2, 0.8f, 0.9f);
            Draw("Asphalt", 1024, 1.9f, (x, y, i, j) =>
            {
                float wear = Noise.Tiling(x, y, 3, 5, 21), blotch = Noise.Tiling(x, y, 14, 3, 63);
                // Three photos melt into each other: smooth, full of frost cracks, and worn down to the stones.
                float cracks = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.47f, 0.56f, Noise.Tiling(x, y, 3, 4, 191))), stones = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.47f, 0.57f, Noise.Tiling(x, y, 4, 4, 193)));
                var a = plain.At(x * 2f, y * 2f);
                var b = cracked.At(y * 2f + 0.3f, 0.6f - x * 2f);
                var c = stony.At(x * 2f + 0.4f, y * 2f + 0.1f);
                Color photo = Color.Lerp(Color.Lerp(a.colour, c.colour, stones), b.colour, cracks);
                float light = photo.grayscale, height = Mathf.Lerp(Mathf.Lerp(a.height, c.height, stones), b.height, cracks) * 1.3f, smooth = Mathf.Clamp(Mathf.Lerp(Mathf.Lerp(a.smooth, c.smooth, stones), b.smooth, cracks) * 0.75f, 0.05f, 0.4f);
                float shade = (0.80f + wear * 0.26f + blotch * 0.14f) * Mathf.LerpUnclamped(1f, light, 1.25f);

                foreach ((float left, float low, float w, float h) in repairs)
                {
                    float rough = (Noise.Tiling(x, y, 60, 2, 7) - 0.5f) * 0.008f;
                    float inside = Mathf.Min(Mathf.Min(x - left, left + w - x), Mathf.Min(y - low, low + h - y)) + rough;
                    if (inside < -0.004f) continue;
                    if (inside < 0.0035f) { shade *= 0.45f; height -= 0.35f; smooth = 0.32f; }
                    else { shade = shade * 0.35f + 0.42f; height = height * 0.6f + 0.25f; smooth = 0.22f; }
                }

                // Cracks filled with tar. The lines where two soft shapes meet wander like real ones.
                float bend = (Noise.Tiling(x, y, 40, 3, 55) - 0.5f) * 0.05f;
                float sealedCrack = Mathf.Abs(Noise.Tiling(x, y, 2, 3, 83) - 0.53f + bend * 0.5f);
                float where = Noise.Tiling(x, y, 5, 2, 91);
                if (sealedCrack < 0.0050f && where < 0.56f) { shade = 0.30f; height = 0.65f; smooth = 0.42f; }

                float oil = Mathf.Clamp01((Noise.Tiling(x, y, 9, 3, 101) - 0.67f) * 5f);
                return new Spot { colour = tar * (Mathf.Max(shade, 0.12f) * (1f - oil * 0.35f)), height = height, smooth = smooth + oil * 0.16f };
            });

            // Slabs: across the walk, and 1.5 m along it each.
            Photo cement = new("Concrete042A", 1, 0.8f, 0.3f);
            Color slab = new(0.565f, 0.550f, 0.520f);
            Draw("SidewalkSlab", 1024, 2.0f, (x, along, i, j) =>
            {
                float y = Mathf.Repeat(along * Slabs, 1f);
                var real = cement.At(x, along);
                float stain = Noise.Tiling(x, along, 3, 5, 121), moss = Noise.Tiling(x, along, 24, 3, 129);
                float edge = Mathf.Min(y, 1f - y), side = Mathf.Min(x, 1f - x);
                float shade = 0.84f + stain * 0.24f, height = 0.4f + real.height * 0.9f, smooth = Mathf.Clamp(real.smooth * 0.5f, 0.06f, 0.24f);
                Color c = slab * Color.Lerp(Color.white, real.colour, 0.9f);
                if (edge < 0.012f) { shade *= 0.40f; height = 0f; }
                else if (edge < 0.05f || side < 0.05f) shade *= 0.90f;
                if (side < 0.022f + moss * 0.03f) c = Color.Lerp(c, new Color(0.33f, 0.34f, 0.24f), 0.55f);
                if (Noise.Random(i / 9, j / 9, 151) > 0.9965f && Vector2.Distance(new(i % 9, j % 9), new(4f, 4f)) < 3.4f) shade *= 0.55f; // old chewing gum
                return new Spot { colour = c * shade, height = height, smooth = smooth };
            });

            // White, so the yellow lines can use it too. Where it is worn off the asphalt shows.
            Draw("WornPaint", 512, 1.4f, (x, y, i, j) =>
            {
                float worn = Noise.Tiling(x, y, 5, 5, 161), chips = Noise.Tiling(x, y, 90, 2, 163), grain = Noise.Random(i, j, 165);
                float gone = Mathf.Clamp01((worn * 0.6f + chips * 0.4f - 0.565f) * 14f);
                float shade = Mathf.Lerp(0.80f + chips * 0.14f, 0.34f + grain * 0.08f, gone);
                return new Spot { colour = Color.white * shade, height = (1f - gone) * 0.5f + chips * 0.3f, smooth = Mathf.Lerp(0.30f, 0.12f, gone) };
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[Surfaces] Painted Grass, Asphalt, SidewalkSlab and WornPaint");
        }

        static void Draw(string name, int size, float bumps, Func<float, float, int, int, Spot> paint)
        {
            var pixels = new Color[size * size];
            var relief = new ReliefPicture(size, true);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    int k = j * size + i;
                    Spot spot = paint((float)i / size, (float)j / size, i, j);
                    (pixels[k], relief.height[k], relief.smooth[k]) = (spot.colour, spot.height, spot.smooth);
                }
            var picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(Folder + name + ".png", picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            ReliefPicture.Import(Folder + name + ".png", size, true, false);
            relief.Save(Folder + name + "Relief.png", bumps * 0.5f);
        }
    }
}
