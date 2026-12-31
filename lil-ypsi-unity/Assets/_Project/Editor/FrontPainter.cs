using System;
using System.IO;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Paint Building Fronts. Draws BuildingFronts.png: brick and siding walls with
    /// windows, doors and shop fronts in muted colours. Brick and concrete come from real photos. All invented, with no names.
    /// </summary>
    public static class FrontPainter
    {
        public const string Picture = "Assets/_Project/Materials/BuildingFronts.png";
        // Twice as fine as the numbers in FrontTiles. The Performance preset loads it at half size again.
        const int Fine = 2, W = FrontTiles.Width * Fine, H = FrontTiles.Height * Fine, Size = FrontTiles.Size * Fine;

        static readonly Color Cream = Hex("D8D2C2"), Glass = Hex("2C3A44"), GlassLight = Hex("7D93A0"), Dark = Hex("23262A"), Steel = Hex("7B7F80"), Stone = Hex("B9B1A0");
        static readonly Color[] ShopWalls = { Hex("78473B"), Hex("5B3A31"), Hex("8B7459"), Hex("8A8780") };
        static readonly Color[] HomeWalls = { Hex("BDB7A7"), Hex("9FA3A1"), Hex("7F8C94"), Hex("818970"), Hex("AB9A7B"), Hex("6A747B") };
        static readonly Color[] FlatRoofs = { Hex("4B4B4D"), Hex("414245"), Hex("565450") };
        static readonly Color[] ShingleColours = { Hex("44423F"), Hex("51453D"), Hex("3B4045") };
        static readonly Color[] ShopPaint = { Hex("2F4238"), Hex("2A2D33"), Hex("5A2F2B"), Hex("2C3B52") };
        static readonly Color[] DoorPaint = { Hex("6B2B2A"), Hex("2F4A5A"), Hex("3E4F3A"), Hex("7A5A36"), Hex("2B2E33"), Hex("8A7A55") };

        static Color[] pixels;
        static ReliefPicture relief;
        static Photo oldBrick, longBrick, cement;
        static Random random;
        static int left, bottom; // corner of the piece being drawn

        [MenuItem("Lil Ypsi/Paint Building Fronts")]
        public static void Paint()
        {
            pixels = new Color[Size * Size];
            random = new Random(11);
            relief = new ReliefPicture(Size, false);
            (oldBrick, longBrick, cement) = (new Photo("Bricks074", 2, 0.75f, 0.25f), new Photo("Bricks059", 4, 0.6f, 0.3f), new Photo("Concrete042A", 2, 0.6f, 0.5f));

            for (int i = 0; i < FrontTiles.ShopRows; i++) ShopRow(i, ShopWalls[i]);
            for (int i = 0; i < FrontTiles.HomeRows; i++) HomeRow(FrontTiles.ShopRows + i, HomeWalls[i], DoorPaint[i]);
            for (int i = 0; i < 3; i++)
            {
                Begin(FrontTiles.Shingles + i, FrontTiles.RoofRow);
                Shingles(ShingleColours[i]);
                Begin(FrontTiles.FlatRoof + i, FrontTiles.RoofRow);
                Speckle(FlatRoofs[i], 0.03f);
            }
            Begin(FrontTiles.Trim, FrontTiles.RoofRow);
            Speckle(Hex("BDB5A3"), 0.02f);
            Begin(FrontTiles.Foundation, FrontTiles.RoofRow);
            Speckle(Hex("8F8B82"), 0.05f);
            Begin(FrontTiles.Cap, FrontTiles.CapRow);
            Speckle(Hex("35363A"), 0.03f);

            var picture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(Picture, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            pixels = null;
            relief.Save(Picture.Replace(".png", "Relief.png"), 0.42f, Size / 2);
            relief = null;
            (oldBrick, longBrick, cement) = (null, null, null);

            ReliefPicture.Import(Picture, Size, false, false, true);
            Debug.Log("[Fronts] Painted " + Picture);
        }

        static void ShopRow(int row, Color wall)
        {
            Color paint = ShopPaint[row];
            for (int column = 0; column < FrontTiles.Columns; column++)
            {
                Begin(column, row);
                if (row == FrontTiles.ConcreteRow) Concrete(wall);
                else Brick(wall, row);
                Weather(column != FrontTiles.Wall);
                switch (column)
                {
                    case FrontTiles.Window:
                        Box(0.27f, 0.80f, 0.73f, 0.87f, Stone);
                        Box(0.28f, 0.19f, 0.72f, 0.235f, Stone);
                        Window(0.32f, 0.235f, 0.68f, 0.80f, Cream, 2, 2);
                        break;
                    case FrontTiles.ArchedWindow:
                        Arch(0.5f, 0.70f, 0.215f, 0.22f, wall * 0.72f);
                        Box(0.28f, 0.17f, 0.72f, 0.215f, Stone);
                        Window(0.32f, 0.215f, 0.68f, 0.72f, paint, 2, 1);
                        Arch(0.5f, 0.71f, 0.16f, 0.14f, Glass);
                        break;
                    case FrontTiles.ShopWindow:
                        ShopFrame(paint);
                        Window(0.04f, 0.15f, 0.96f, 0.62f, paint * 0.8f, 2, 1);
                        Window(0.04f, 0.645f, 0.96f, 0.74f, paint * 0.8f, 4, 1);
                        break;
                    case FrontTiles.ShopDoor:
                        ShopFrame(paint);
                        Window(0.04f, 0.15f, 0.30f, 0.62f, paint * 0.8f, 1, 1);
                        Window(0.70f, 0.15f, 0.96f, 0.62f, paint * 0.8f, 1, 1);
                        Box(0.32f, 0f, 0.68f, 0.64f, paint * 0.55f);
                        Box(0.35f, 0.01f, 0.65f, 0.62f, paint * 1.25f);
                        Window(0.39f, 0.14f, 0.61f, 0.58f, paint * 0.9f, 1, 1);
                        Box(0.60f, 0.28f, 0.625f, 0.36f, Hex("C9B26A"));
                        Window(0.04f, 0.645f, 0.96f, 0.74f, paint * 0.8f, 4, 1);
                        break;
                    case FrontTiles.SmallWindow:
                        Box(0.34f, 0.46f, 0.66f, 0.50f, Stone);
                        Window(0.37f, 0.50f, 0.63f, 0.76f, Steel, 2, 1);
                        break;
                    case FrontTiles.SteelDoor:
                        Box(0.31f, 0f, 0.69f, 0.68f, Dark);
                        Box(0.34f, 0f, 0.66f, 0.655f, Steel * 0.85f);
                        Box(0.60f, 0.29f, 0.63f, 0.33f, Dark);
                        break;
                    case FrontTiles.WideWindow:
                        Box(0.10f, 0.24f, 0.90f, 0.28f, Stone);
                        Window(0.13f, 0.28f, 0.87f, 0.78f, Hex("9FA3A2"), 4, 2);
                        break;
                }
            }
        }

        // The painted wood around a shop window, with an empty sign board on top.
        static void ShopFrame(Color paint)
        {
            Box(0f, 0f, 1f, 0.76f, paint);
            Box(0.03f, 0.02f, 0.97f, 0.13f, paint * 0.8f);
            Box(0f, 0.76f, 1f, 0.92f, paint * 1.2f);
            Box(0f, 0.92f, 1f, 0.955f, Stone);
            Box(0f, 0.745f, 1f, 0.76f, paint * 0.55f);
        }

        static void HomeRow(int row, Color wall, Color door)
        {
            for (int column = 0; column < FrontTiles.Columns; column++)
            {
                Begin(column, row);
                Siding(wall);
                Weather(column != FrontTiles.Wall);
                switch (column)
                {
                    case FrontTiles.HomeWindow: Framed(0.34f, 0.27f, 0.66f, 0.80f); break;
                    case FrontTiles.HomePair: Framed(0.18f, 0.27f, 0.49f, 0.80f); Framed(0.51f, 0.27f, 0.82f, 0.80f); break;
                    case FrontTiles.HomeSmall: Framed(0.38f, 0.48f, 0.62f, 0.80f); break;
                    case FrontTiles.HomeShutters:
                        Shutter(0.19f, 0.32f, door);
                        Shutter(0.68f, 0.81f, door);
                        Framed(0.34f, 0.27f, 0.66f, 0.80f);
                        break;
                    case FrontTiles.HomeDoor:
                        Box(0.30f, 0f, 0.70f, 0.76f, Cream);
                        Box(0.35f, 0f, 0.65f, 0.71f, door);
                        Box(0.39f, 0.06f, 0.49f, 0.30f, door * 0.8f);
                        Box(0.51f, 0.06f, 0.61f, 0.30f, door * 0.8f);
                        Window(0.39f, 0.40f, 0.61f, 0.66f, door * 0.8f, 2, 1);
                        Box(0.60f, 0.33f, 0.625f, 0.37f, Hex("C9B26A"));
                        Box(0.76f, 0.56f, 0.80f, 0.65f, Hex("F1E3B4"));
                        break;
                    case FrontTiles.HomeBackDoor:
                        Box(0.32f, 0f, 0.68f, 0.72f, Cream);
                        Box(0.36f, 0f, 0.64f, 0.68f, Hex("C4C1B8"));
                        Window(0.40f, 0.36f, 0.60f, 0.63f, Cream, 1, 1);
                        break;
                }
            }

            static void Framed(float x0, float y0, float x1, float y1)
            {
                Box(x0 - 0.02f, y0 - 0.055f, x1 + 0.02f, y0 - 0.045f, new Color(0f, 0f, 0f), 0.35f);
                Box(x0 - 0.02f, y0 - 0.045f, x1 + 0.02f, y1 + 0.03f, Cream);
                Window(x0 + 0.02f, y0, x1 - 0.02f, y1, Cream, 1, 2);
            }

            static void Shutter(float x0, float x1, Color colour)
            {
                Box(x0, 0.25f, x1, 0.82f, colour * 0.9f);
                for (float y = 0.28f; y < 0.79f; y += 0.035f) Box(x0 + 0.015f, y, x1 - 0.015f, y + 0.012f, colour * 0.6f);
            }
        }

        // ---------- drawing, in parts of a piece: 0 to 1 across and up ----------

        static void Begin(int column, int row)
        {
            left = column * W;
            bottom = row * H;
        }

        static void Box(float x0, float y0, float x1, float y1, Color colour, float strength = 1f)
        {
            Each(x0, y0, x1, y1, (x, y, old) => Color.Lerp(old, colour * (0.97f + 0.06f * (float)random.NextDouble()), strength));
            if (strength == 1f) Raise(x0, y0, x1, y1, 1.5f, 0.24f, 0f); // stands out from the wall
        }

        // How far a part sticks out, how smooth it is, and whether it is glass.
        static void Raise(float x0, float y0, float x1, float y1, float height, float smooth, float glass)
        {
            for (int y = Mathf.Max(0, Mathf.RoundToInt(y0 * H)); y < Mathf.Min(H, Mathf.RoundToInt(y1 * H)); y++)
                for (int x = Mathf.Max(0, Mathf.RoundToInt(x0 * W)); x < Mathf.Min(W, Mathf.RoundToInt(x1 * W)); x++) Relief(x, y, height, smooth, glass);
        }

        static void Relief(int x, int y, float height, float smooth, float glass)
        {
            int i = (bottom + y) * Size + left + x;
            (relief.height[i], relief.smooth[i], relief.glass[i]) = (height, smooth, glass);
        }

        // Soot and rain: long streaks down the wall, darker under a windowsill.
        static void Weather(bool window)
        {
            Each(0f, 0f, 1f, 1f, (x, y, old) =>
            {
                float streak = Noise.Tiling(x, 0.5f, 40, 3, 71) * 0.6f + Noise.Tiling(x, y, 6, 4, 73) * 0.4f;
                float dirt = Mathf.Clamp01((streak - 0.46f) * 2.4f) * 0.22f;
                if (window && x is > 0.26f and < 0.74f && y < 0.24f) dirt += Mathf.Clamp01((Noise.Tiling(x, 0.3f, 56, 2, 79) - 0.4f) * 2.5f) * 0.30f * y / 0.24f;
                return Color.Lerp(old, new Color(0.16f, 0.145f, 0.13f), dirt);
            });
        }

        static void Each(float x0, float y0, float x1, float y1, Func<float, float, Color, Color> paint)
        {
            for (int y = Mathf.Max(0, Mathf.RoundToInt(y0 * H)); y < Mathf.Min(H, Mathf.RoundToInt(y1 * H)); y++)
                for (int x = Mathf.Max(0, Mathf.RoundToInt(x0 * W)); x < Mathf.Min(W, Mathf.RoundToInt(x1 * W)); x++)
                {
                    int i = (bottom + y) * Size + left + x;
                    Color c = paint((float)x / W, (float)y / H, pixels[i]);
                    pixels[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b));
                }
        }

        static void Window(float x0, float y0, float x1, float y1, Color frame, int across, int up)
        {
            const float bar = 0.012f;
            Box(x0, y0, x1, y1, frame);
            float width = (x1 - x0 - bar) / across, height = (y1 - y0 - bar) / up;
            for (int i = 0; i < across; i++)
                for (int j = 0; j < up; j++)
                {
                    float a = x0 + bar + i * width, b = y0 + bar + j * height;
                    // Darker low down, lighter near the top, with a slanted streak of sky.
                    Each(a, b, a + width - bar, b + height - bar, (x, y, _) =>
                    {
                        float rise = (y - y0) / (y1 - y0), streak = Mathf.Repeat((x - x0) * 1.6f + (y - y0) * 0.9f, 0.55f) < 0.13f ? 0.16f : 0f;
                        return Color.Lerp(Glass, GlassLight, rise * 0.45f + streak) * 0.62f; // the sky in it comes from the shader
                    });
                    Raise(a, b, a + width - bar, b + height - bar, -1f, 0.9f, 1f);
                }
            // Shade from the wall above.
            Each(x0, y1 - 0.03f, x1, y1, (x, y, old) => old * 0.7f);
        }

        static void Arch(float x, float y, float halfWidth, float height, Color colour) =>
            Each(x - halfWidth, y, x + halfWidth, y + height, (px, py, old) =>
            {
                float dx = (px - x) / halfWidth, dy = (py - y) / height;
                return dx * dx + dy * dy < 1f ? colour : old;
            });

        // The first and the last wall of a row meet the next piece without a seam, because the photos repeat.
        static void Brick(Color colour, int row) =>
            Each(0f, 0f, 1f, 1f, (x, y, _) =>
            {
                var real = row == 2 ? longBrick.At(x * 2f, y * 2f) : oldBrick.At(x + row * 0.37f, y + row * 0.5f);
                Relief(Mathf.RoundToInt(x * W), Mathf.RoundToInt(y * H), real.height * 1.7f, Mathf.Clamp(real.smooth * 0.4f, 0.04f, 0.16f), 0f);
                Color c = real.colour;
                return new Color(colour.r * c.r, colour.g * Mathf.Min(c.g, c.r * 1.15f), colour.b * Mathf.Min(c.b, c.r * 1.2f)); // no blue left of old paint
            });

        // Poured panels with thin joints and small round marks from the moulds.
        static void Concrete(Color colour)
        {
            Each(0f, 0f, 1f, 1f, (x, y, _) =>
            {
                float cloudy = Noise.Tiling(x, y, 6, 4, 5);
                var real = cement.At(x, y);
                Relief(Mathf.RoundToInt(x * W), Mathf.RoundToInt(y * H), cloudy * 0.8f + real.height * 0.6f, Mathf.Clamp(real.smooth * 0.4f, 0.08f, 0.2f), 0f);
                return colour * real.colour.grayscale * (1f + (cloudy - 0.5f) * 0.26f);
            });
            Box(0f, 0.985f, 1f, 1f, colour * 0.68f);
            Box(0f, 0.49f, 1f, 0.5f, colour * 0.8f);
            Box(0.495f, 0f, 0.503f, 1f, colour * 0.8f);
            foreach (float x in new[] { 0.12f, 0.38f, 0.62f, 0.88f })
                foreach (float y in new[] { 0.12f, 0.38f, 0.62f, 0.88f }) Arch(x, y, 0.012f, 0.018f, colour * 0.72f);
        }

        static void Siding(Color colour)
        {
            const int board = 10 * Fine;
            Each(0f, 0f, 1f, 1f, (x, y, _) =>
            {
                int at = Mathf.RoundToInt(y * H) % board;
                float shade = at >= board - Fine ? 0.68f : at >= board - 2 * Fine ? 0.86f : 0.97f + 0.05f * at / board;
                float bare = Mathf.Clamp01((Noise.Tiling(x, y, 18, 4, 83) - 0.70f) * 9f); // peeling paint
                Relief(Mathf.RoundToInt(x * W), Mathf.RoundToInt(y * H), at >= board - Fine ? -0.4f : 1.1f - (float)at / board - bare * 0.3f, 0.16f - bare * 0.1f, 0f);
                return Color.Lerp(colour, new Color(0.40f, 0.36f, 0.31f), bare * 0.6f) * (shade + (float)(random.NextDouble() - 0.5) * 0.03f);
            });
        }

        static void Shingles(Color colour)
        {
            const int perRow = 16, course = 10 * Fine;
            var shade = new float[(H / course + 1) * perRow];
            for (int i = 0; i < shade.Length; i++) shade[i] = 0.84f + (float)random.NextDouble() * 0.28f;
            Each(0f, 0f, 1f, 1f, (x, y, _) =>
            {
                int py = Mathf.RoundToInt(y * H), row = py / course;
                float along = x * perRow + (row % 2) * 0.5f;
                bool joint = py % course < Fine || along - Mathf.Floor(along) < 0.06f;
                float one = shade[row * perRow + Mathf.FloorToInt(along) % perRow], rough = (float)random.NextDouble();
                Relief(Mathf.RoundToInt(x * W), py, joint ? 0f : 0.5f + 0.5f * (1f - (float)(py % course) / course) + rough * 0.3f, 0.09f, 0f);
                return colour * (one * (joint ? 0.60f : 0.90f + rough * 0.2f));
            });
        }

        static void Speckle(Color colour, float amount) =>
            Each(0f, 0f, 1f, 1f, (x, y, _) =>
            {
                float grain = (float)random.NextDouble() - 0.5f;
                Relief(Mathf.RoundToInt(x * W), Mathf.RoundToInt(y * H), grain * amount * 6f, 0.12f, 0f);
                return colour * (1f + grain * 2f * amount);
            });

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;
    }
}
