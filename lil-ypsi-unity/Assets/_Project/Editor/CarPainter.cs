using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Repaints the picture of a car model. It knows which spot of the picture lies where on the car, so rust can
    /// sit along the sills and dust on the bottom. Shine and bumps go into a relief picture, as for the city.
    /// </summary>
    static class CarPainter
    {
        const string To = "Assets/_Project/Materials/";
        const int Size = 1024;

        internal struct Dab { public Color colour; public float smooth; }

        /// <summary>One spot: what the model had there, where it is on the car, which way it faces, and its finish.</summary>
        internal delegate Dab Brush(Color old, bool paint, Vector3 at, Vector3 facing, float smooth);

        internal static void Paint(CarModel model, CarModel.Source source, string name, Brush brush)
        {
            var (at, facing, known) = (new Vector3[Size * Size], new Vector3[Size * Size], new bool[Size * Size]);
            foreach (var part in model.parts)
                if (part.name is "Paint" or "Inside" or "Chrome" or "Headlights" or "Taillights")
                    for (int i = 0; i < part.triangles.Count; i += 3) Fill(part, part.triangles[i], part.triangles[i + 1], part.triangles[i + 2]);
            // A little past every edge, so no seam shows from further away.
            for (int round = 0; round < 5; round++)
            {
                var before = (bool[])known.Clone();
                for (int k = Size + 1; k < known.Length - Size - 1; k++)
                    if (!before[k])
                        foreach (int by in new[] { -1, 1, -Size, Size })
                            if (before[k + by]) { (at[k], facing[k], known[k]) = (at[k + by], facing[k + by], true); break; }
            }

            Texture2D colours = CarModel.Read(source.file + "_body_basecolor"), finish = CarModel.Read(source.file + "_body_metallic"), bumps = CarModel.Read(source.file + "_body_normal");
            var (painted, relief) = (new Color[Size * Size], new Color[Size * Size]);
            for (int k = 0; k < painted.Length; k++)
            {
                float u = (k % Size + 0.5f) / Size, v = (k / Size + 0.5f) / Size;
                Color old = colours.GetPixelBilinear(u, v), bump = bumps.GetPixelBilinear(u, v);
                Dab dab = brush(old, source.isPaint(old), at[k], facing[k], 1f - finish.GetPixelBilinear(u, v).g);
                painted[k] = dab.colour;
                relief[k] = new Color(1f - bump.r, 1f - bump.g, Mathf.Clamp01(dab.smooth), 0.25f);
            }
            Save(name, painted, false);
            Save(name + "Relief", relief, true);
            foreach (Texture2D t in new[] { colours, finish, bumps }) Object.DestroyImmediate(t);

            void Fill((string name, System.Collections.Generic.List<Vector3> at, System.Collections.Generic.List<Vector3> normal, System.Collections.Generic.List<Vector2> uv, System.Collections.Generic.List<int> triangles) part, int a, int b, int c)
            {
                Vector2 p = part.uv[a] * Size, q = part.uv[b] * Size, r = part.uv[c] * Size;
                float area = (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
                if (Mathf.Abs(area) < 1e-6f) return;
                for (int y = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, q.y, r.y))); y <= Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.y, q.y, r.y))); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, q.x, r.x))); x <= Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.x, q.x, r.x))); x++)
                    {
                        float s = ((x + 0.5f - p.x) * (r.y - p.y) - (y + 0.5f - p.y) * (r.x - p.x)) / area, t = ((q.x - p.x) * (y + 0.5f - p.y) - (q.y - p.y) * (x + 0.5f - p.x)) / area;
                        if (s < 0f || t < 0f || s + t > 1f) continue;
                        int k = y * Size + x;
                        at[k] = part.at[a] * (1f - s - t) + part.at[b] * s + part.at[c] * t;
                        facing[k] = part.normal[a] * (1f - s - t) + part.normal[b] * s + part.normal[c] * t;
                        known[k] = true;
                    }
            }
        }

        static void Save(string name, Color[] pixels, bool relief)
        {
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(To + name + ".png", picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            ReliefPicture.Import(To + name + ".png", Size, true, relief);
        }

        /// <summary>Blotches in the size of the car, 0 to 1.</summary>
        static float Blotch(Vector3 p, float metres, int seed) =>
            (Noise.Tiling(p.z / 8f + 0.5f, (p.y + p.x * 0.37f) / 8f + 0.5f, Mathf.RoundToInt(8f / metres), 3, seed) + Noise.Tiling(p.x / 8f + 0.5f, (p.z + p.y * 0.41f) / 8f + 0.5f, Mathf.RoundToInt(8f / metres), 3, seed + 5)) / 2f;

        static float Grey(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        // Road dust from below, on every car.
        static Dab Dusty(Dab dab, Vector3 at, float much)
        {
            float dust = much * Mathf.Clamp01(Mathf.InverseLerp(0.12f, -0.32f, at.y) * 0.75f + (Blotch(at, 0.5f, 71) - 0.5f) * 0.9f);
            dab.colour = Color.Lerp(dab.colour, new Color(0.31f, 0.275f, 0.235f), dust * 0.75f);
            dab.smooth *= 1f - dust * 0.8f;
            return dab;
        }

        // Rubber, plastic and seats: darker and dirtier than the clean toy colours of the model.
        static Dab Plain(Color old, float smooth, Vector3 at) =>
            Dusty(new Dab { colour = Color.Lerp(old, Color.white * Grey(old), 0.35f) * (Grey(old) < 0.4f ? 0.55f : 0.62f), smooth = smooth * 0.55f }, at, 0.8f);

        /// <summary>Dark red once, dulled by thirty summers. A door from another car, bare spots, and rust.</summary>
        internal static Dab Beater(Color old, bool paint, Vector3 at, Vector3 facing, float smooth)
        {
            if (!paint) return Plain(old, smooth, at);
            float shade = Mathf.Clamp(Grey(old) / 0.74f, 0.6f, 1.06f), up = Mathf.Clamp01(facing.y), grain = Blotch(at, 0.06f, 9);
            // The sun took the colour from the top first.
            float faded = Mathf.Clamp01(up * 0.75f + (Blotch(at, 0.9f, 3) - 0.5f) * 1.1f);
            var dab = new Dab { colour = Color.Lerp(new Color(0.262f, 0.068f, 0.062f), new Color(0.375f, 0.185f, 0.165f), faded * 0.8f), smooth = Mathf.Lerp(0.62f, 0.36f, faded) };
            // The front door on the driver's side was never painted.
            if (at.x < -0.6f && at.z is > -0.235f and < 0.80f && at.y < 0.36f && Mathf.Abs(facing.x) > 0.3f) dab = new Dab { colour = Color.Lerp(new Color(0.33f, 0.345f, 0.365f), new Color(0.26f, 0.27f, 0.285f), Blotch(at, 0.3f, 13)), smooth = 0.2f };
            // Clear coat peeled off hood, roof and trunk.
            float peeled = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 0.635f, Blotch(at, 0.35f, 21) + (grain - 0.5f) * 0.2f)) * up;
            dab.colour = Color.Lerp(dab.colour, new Color(0.46f, 0.35f, 0.32f), peeled * 0.5f);
            dab.smooth *= 1f - peeled * 0.6f;
            // Rust grows up from the sills and round the wheels.
            float wheel = Mathf.Min(Vector2.Distance(new(at.z, at.y), new(1.35f, -0.2f)), Vector2.Distance(new(at.z, at.y), new(-1.35f, -0.2f)));
            float from = Mathf.Max(Mathf.InverseLerp(0.02f, -0.30f, at.y), at.z < 0f ? Mathf.InverseLerp(0.54f, 0.40f, wheel) : Mathf.InverseLerp(0.47f, 0.40f, wheel) * 0.7f);
            float rust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.75f, from * 0.62f + Blotch(at, 0.22f, 33) * 0.62f + (grain - 0.5f) * 0.18f));
            dab.colour = Color.Lerp(dab.colour, Color.Lerp(new Color(0.36f, 0.20f, 0.12f), new Color(0.25f, 0.135f, 0.09f), grain), rust);
            dab.smooth = Mathf.Lerp(dab.smooth, 0.04f, rust);
            dab.colour *= shade;
            return Dusty(dab, at, 0.75f);
        }

        /// <summary>Black with white doors and a white roof, washed now and then.</summary>
        internal static Dab Cruiser(Color old, bool paint, Vector3 at, Vector3 facing, float smooth)
        {
            if (!paint) return Plain(old, smooth, at);
            // Soft edges, or the dots of the picture show as steps.
            float door = Mathf.Abs(at.x) > 0.6f ? Mathf.Min(Edge(at.z + 0.93f), Edge(0.73f - at.z), Edge(0.40f - at.y)) : 0f, white = Mathf.Max(door, Edge(at.y - 0.74f));
            Color colour = Color.Lerp(new Color(0.040f, 0.042f, 0.048f), new Color(0.80f, 0.80f, 0.785f) * Mathf.Clamp(Grey(old) / 0.93f, 0.7f, 1.04f), white);
            colour = Color.Lerp(colour, new Color(0.07f, 0.10f, 0.22f), Mathf.Min(door, Edge(at.y + 0.125f), Edge(-0.08f - at.y)));
            return Dusty(new Dab { colour = colour, smooth = 0.70f + (Blotch(at, 0.5f, 5) - 0.5f) * 0.15f }, at, 0.36f);

            static float Edge(float inside) => Mathf.Clamp01(0.5f + inside / 0.008f);
        }
    }
}
