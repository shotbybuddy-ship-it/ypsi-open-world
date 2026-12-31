using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Paint Landmark Surfaces. One picture with 16 squares of stone, siding, glass and so on,
    /// plus a square of plain colours. Two materials use it: an ordinary one and one that glows, for signs.
    /// </summary>
    public static class LandmarkSheet
    {
        const string Folder = "Assets/_Project/Materials/Landmarks/", PicturePath = Folder + "LandmarkSheet.png";
        const int Size = 1024, Square = 256;

        public enum Tile { CreamBlock, FieldStone, LongStone, Siding, Glass, Asphalt, Spare, Concrete, Steel, GlassBlock, Checker, Menu, Door, Colours, Gravel, OrderWindow }
        public enum Paint { White, Cream, Red, Yellow, Black, Navy, Pink, Orange, FadedYellow, Gray, DarkGray, FenceRed, Metal, WarmWhite, Green, Brown }

        static readonly string[] Paints =
        {
            "F1EFE8", "E4DBC2", "B3241F", "E9B820", "1B1B1D", "1C2C4C", "FF5C9A", "F08A24", "B79B45", "8B8D8E", "38393C", "7C2F2C", "A9ADB0", "FFF0C8", "4F6A38", "5B4634",
        };

        /// <summary>Where a square is on the picture.</summary>
        public static Rect At(Tile tile)
        {
            const float edge = 3f / Size; // keeps the neighbours from bleeding in
            return new Rect((int)tile % 4 / 4f + edge, (int)tile / 4 / 4f + edge, 0.25f - edge * 2f, 0.25f - edge * 2f);
        }

        public static Vector2 At(Paint paint)
        {
            int square = (int)Tile.Colours;
            return new Vector2(square % 4 / 4f + ((int)paint % 4 + 0.5f) / 16f, square / 4 / 4f + ((int)paint / 4 + 0.5f) / 16f);
        }

        public static Material Plain => AssetDatabase.LoadAssetAtPath<Material>(Folder + "LandmarkSheet.mat");
        public static Material Glowing => AssetDatabase.LoadAssetAtPath<Material>(Folder + "LandmarkNeon.mat");
        public static Material LotAsphalt => AssetDatabase.LoadAssetAtPath<Material>(Folder + "LotAsphalt.mat");
        public static Material LotConcrete => AssetDatabase.LoadAssetAtPath<Material>(Folder + "LotConcrete.mat");

        [MenuItem("Lil Ypsi/Paint Landmark Surfaces")]
        public static void Draw()
        {
            var picture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            foreach (Tile tile in Enum.GetValues(typeof(Tile)))
                for (int j = 0; j < Square; j++)
                    for (int i = 0; i < Square; i++)
                        picture.SetPixel((int)tile % 4 * Square + i, (int)tile / 4 * Square + j, Colour(tile, i, j));
            File.WriteAllBytes(PicturePath, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(PicturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
            importer.maxTextureSize = Size;
            importer.anisoLevel = 8;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            Repeating("LotAsphalt", Tile.Asphalt);
            Repeating("LotConcrete", Tile.Concrete);
            Save("LandmarkSheet", false);
            Save("LandmarkNeon", true);
            AssetDatabase.SaveAssets();
        }

        // Large flat areas get a picture of their own, so no seams show. It repeats every 4 m.
        static void Repeating(string name, Tile tile)
        {
            var picture = new Texture2D(Square, Square, TextureFormat.RGB24, false);
            for (int j = 0; j < Square; j++)
                for (int i = 0; i < Square; i++) picture.SetPixel(i, j, Colour(tile, i, j));
            File.WriteAllBytes(Folder + name + ".png", picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Folder + name + ".png");
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
            importer.anisoLevel = 8;
            importer.filterMode = FilterMode.Trilinear;
            importer.SaveAndReimport();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), Folder + name + ".mat");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png"));
            material.SetTextureScale("_BaseMap", Vector2.one / 4f);
            material.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(material);
        }

        static void Save(string name, bool glows)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath);
            material.SetTexture("_BaseMap", picture);
            material.SetFloat("_Smoothness", glows ? 0.6f : 0.12f);
            if (glows)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission;
                material.SetTexture("_EmissionMap", picture);
                material.SetColor("_EmissionColor", Color.white * 0.75f);
            }
            EditorUtility.SetDirty(material);
        }

        static Color Colour(Tile tile, int i, int j)
        {
            float x = (float)i / Square, y = (float)j / Square, grain = Noise.Random(i, j, 3) - 0.5f;
            float soft = Noise.Tiling(x, y, 4, 4, 61), streak = Noise.Tiling(x, 0.5f, 24, 3, 71);
            switch (tile)
            {
                case Tile.CreamBlock:
                {
                    int row = (int)(y * 8f);
                    float joint = Mathf.Min(Edge(y * 8f) / 8f, Edge(x * 4f + row % 2 * 0.5f) / 4f);
                    float dirt = Mathf.Clamp01((streak - 0.5f) * 1.6f) * 0.13f + Mathf.Clamp01((0.45f - soft) * 2f) * 0.18f;
                    return Hex("E3D8BC") * ((joint < 0.006f ? 0.86f : 1f) - dirt + grain * 0.03f);
                }
                case Tile.FieldStone:
                {
                    (float near, float second, float id) = Cell(x, y, 5, 7);
                    return second - near < 0.09f ? Hex("BDB6A6") * (0.95f + grain * 0.08f)
                        : Color.Lerp(Hex("A89B83"), Hex("D8CDB4"), id) * (0.86f + soft * 0.24f + grain * 0.05f);
                }
                case Tile.LongStone:
                {
                    int row = (int)(y * 16f);
                    float along = x * 3f + Noise.Random(row, 1, 5), stone = Noise.Random(row, Mathf.FloorToInt(along) % 3, 9);
                    float joint = Mathf.Min(Edge(y * 16f) / 16f, Edge(along) / 3f);
                    return joint < 0.007f ? Hex("6F5B42") : Color.Lerp(Hex("A07E52"), Hex("CDB183"), stone) * (0.86f + soft * 0.25f + grain * 0.05f);
                }
                case Tile.Siding:
                {
                    float lap = y * 8f % 1f, shade = lap < 0.09f ? 0.72f : 0.95f + lap * 0.05f;
                    float bare = Mathf.Clamp01((Noise.Tiling(x, y, 14, 3, 83) - 0.74f) * 12f) * 0.45f; // a little peeling
                    return Color.Lerp(Hex("ECE8DC"), Hex("9C907E"), bare) * (shade - Mathf.Clamp01((streak - 0.55f) * 1.4f) * 0.12f + grain * 0.02f);
                }
                case Tile.Glass:
                {
                    float shine = Mathf.Repeat(x + y * 0.6f, 1f);
                    Color c = Color.Lerp(Hex("2A3338"), Hex("4F626C"), y);
                    if (y < 0.34f) c = Color.Lerp(c, Hex("6B5A48"), 0.55f); // the counter inside
                    return shine is > 0.55f and < 0.68f or > 0.73f and < 0.77f ? c * 1.35f : c;
                }
                case Tile.Asphalt: return Worn(x, y, grain);
                case Tile.Spare: return Color.gray;
                case Tile.Concrete:
                {
                    float rubber = Mathf.Clamp01((Noise.Tiling(x, y, 3, 3, 97) - 0.52f) * 3f) * 0.2f;
                    return Hex("A8A69F") * (0.9f + soft * 0.2f - rubber + grain * 0.06f);
                }
                case Tile.Steel: return Hex("B4B9BC") * (0.9f + (Noise.Tiling(0.5f, y, 64, 2, 13) - 0.5f) * 0.25f + soft * 0.1f);
                case Tile.GlassBlock:
                {
                    float edge = Mathf.Min(Edge(x * 4f), Edge(y * 4f));
                    return edge < 0.07f ? Hex("C9C7BC") : Hex("A9C0BE") * (edge < 0.18f ? 0.82f : 1.02f + (soft - 0.5f) * 0.25f);
                }
                case Tile.Checker: return ((int)(x * 4f) + (int)(y * 2f)) % 2 == 0 ? Hex("1D1D1F") : Hex("EDEBE4") * (0.94f + soft * 0.1f);
                case Tile.Menu:
                {
                    if (Mathf.Min(x, y, 1f - x, 1f - y) < 0.035f) return Hex("4A4C4F");
                    if (y > 0.84f) return Hex("A8322C");
                    int line = (int)(y * 22f), column = (int)(x * 2f);
                    float place = x * 2f % 1f, length = 0.45f + 0.35f * Noise.Random(line, column, 19);
                    bool ink = y * 22f % 1f < 0.45f && y < 0.8f && (place > 0.12f && place < length && Noise.Random((int)(x * 60f), line, 23) > 0.2f || place is > 0.84f and < 0.94f);
                    return ink ? Hex("5C5A58") : Hex("F0ECE0");
                }
                case Tile.Door:
                    if (x is < 0.1f or > 0.9f || y is < 0.12f or > 0.94f) return Hex("9FA3A5");
                    if (x is > 0.78f and < 0.83f && y is > 0.4f and < 0.6f) return Hex("D8DADA");
                    return Hex("33404A") * (0.9f + y * 0.4f);
                case Tile.Colours: return Hex(Paints[(int)(y * 4f) * 4 + (int)(x * 4f)]);
                case Tile.Gravel: return Hex("55565A") * (0.86f + soft * 0.2f + grain * 0.22f);
                default: // order window: a warm room behind a sliding pane
                    if (Mathf.Min(x, 1f - x) < 0.05f || Mathf.Min(y, 1f - y) < 0.07f) return Hex("B3241F");
                    if (Mathf.Abs(x - 0.5f) < 0.02f) return Hex("C9CDCF");
                    return Color.Lerp(Hex("7A6242"), Hex("E8C98A"), y) * (x > 0.5f ? 0.8f : 1f);
            }
        }

        static Color Worn(float x, float y, float grain) =>
            new Color(0.285f, 0.285f, 0.29f) * (0.88f + Noise.Tiling(x, y, 4, 4, 41) * 0.24f + grain * 0.1f);

        // 0 on a line between two whole numbers, 0.5 halfway.
        static float Edge(float x) => Mathf.Min(Mathf.Repeat(x, 1f), 1f - Mathf.Repeat(x, 1f));

        // Closest and second closest of a scatter of points, and a random number for the closest.
        static (float, float, float) Cell(float x, float y, int count, int seed)
        {
            float near = 9f, second = 9f, id = 0f;
            int cx = (int)(x * count), cy = (int)(y * count);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cy - 1; j <= cy + 1; j++)
                {
                    int a = (i + count) % count, b = (j + count) % count;
                    float d = Vector2.Distance(new Vector2(x, y) * count, new Vector2(i + 0.15f + 0.7f * Noise.Random(a, b, seed), j + 0.15f + 0.7f * Noise.Random(a, b, seed + 1)));
                    if (d < near) { second = near; near = d; id = Noise.Random(a, b, seed + 2); }
                    else if (d < second) second = d;
                }
            return (near, second, id);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }
}
