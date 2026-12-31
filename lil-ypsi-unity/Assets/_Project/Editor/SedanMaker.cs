using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Vehicles;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Rebuild The Sedan. Draws the cars: body, glass, chrome, lamps and wheels. There are two
    /// bodies: the player's old boxy Midwest beater, and the rounder one of the police. Both are our own
    /// design, not a real model. Only looks: the wheel positions, springs, weight and collision box stay as they are.
    /// </summary>
    public static class SedanMaker
    {
        const string PrefabPath = "Assets/_Project/Prefabs/TestCar.prefab", MeshFolder = "Assets/_Project/Data/Cars/";
        const string Materials = "Assets/_Project/Materials/";

        const float HalfWidth = 0.88f, Bottom = -0.30f;
        const float WheelZ = 1.35f, WheelY = -0.2f, Arch = 0.41f;

        /// <summary>The shape of one car. All corners are x = forward, y = up, seen from the side.</summary>
        internal class Style
        {
            public string name;
            /// <summary>From the front bumper, over the top, to the back bumper.</summary>
            public Vector2[] side;
            /// <summary>Windshield, roof and rear window, front to back.</summary>
            public Vector2[] top;
            public Vector2[] frontWindow, backWindow;
            /// <summary>Height of the crease along the side, and how far the side bulges there.</summary>
            public float crease, bulge;
            /// <summary>How round the front and back are, seen from above.</summary>
            public float round;
            public bool chromeBumpers;
        }

        internal static readonly Style Beater = new()
        {
            name = "Sedan", crease = 0.13f, bulge = 0.026f, round = 0.045f, chromeBumpers = true,
            side = new Vector2[]
            {
                new(1.90f, Bottom), new(1.965f, -0.24f), new(1.985f, -0.05f), new(1.985f, 0.12f), new(1.955f, 0.215f), new(1.86f, 0.255f), new(1.55f, 0.285f), new(1.20f, 0.31f), new(0.90f, 0.33f),
                new(0f, 0.35f), new(-0.90f, 0.36f), new(-1.30f, 0.375f), new(-1.70f, 0.375f), new(-1.92f, 0.36f), new(-1.995f, 0.31f), new(-2.005f, 0.10f), new(-2.00f, -0.08f), new(-1.97f, -0.24f), new(-1.90f, Bottom),
            },
            top = new Vector2[] { new(0.88f, 0.345f), new(0.34f, 0.80f), new(0.10f, 0.855f), new(-0.62f, 0.865f), new(-0.90f, 0.835f), new(-1.24f, 0.385f) },
            frontWindow = new Vector2[] { new(0.70f, 0.415f), new(0.30f, 0.765f), new(-0.21f, 0.80f), new(-0.21f, 0.415f) },
            backWindow = new Vector2[] { new(-0.30f, 0.415f), new(-0.30f, 0.80f), new(-0.80f, 0.785f), new(-1.05f, 0.43f) },
        };

        internal static readonly Style Cruiser = new()
        {
            name = "Cruiser", crease = 0.20f, bulge = 0.034f, round = 0.075f,
            side = new Vector2[]
            {
                new(1.90f, Bottom), new(1.98f, -0.22f), new(2.00f, -0.02f), new(1.97f, 0.12f), new(1.86f, 0.20f), new(1.55f, 0.26f), new(1.15f, 0.30f), new(0.80f, 0.33f),
                new(0f, 0.35f), new(-0.80f, 0.36f), new(-1.45f, 0.38f), new(-1.85f, 0.38f), new(-1.99f, 0.33f), new(-2.02f, 0.20f), new(-2.02f, -0.05f), new(-1.97f, -0.24f), new(-1.90f, Bottom),
            },
            top = new Vector2[] { new(0.92f, 0.36f), new(0.22f, 0.80f), new(-0.05f, 0.855f), new(-0.60f, 0.86f), new(-0.85f, 0.82f), new(-1.50f, 0.42f) },
            frontWindow = new Vector2[] { new(0.70f, 0.425f), new(0.23f, 0.76f), new(-0.24f, 0.80f), new(-0.24f, 0.425f) },
            backWindow = new Vector2[] { new(-0.33f, 0.425f), new(-0.33f, 0.80f), new(-0.82f, 0.775f), new(-1.24f, 0.47f) },
        };

        static Style s; // the car being drawn

        [MenuItem("Lil Ypsi/Rebuild The Sedan")]
        public static void Rebuild()
        {
            GameObject car = PrefabUtility.LoadPrefabContents(PrefabPath);
            Dress(car, Beater, Load("CarPaint", new Color(0.105f, 0.015f, 0.013f), 0.42f, coat: 0.42f), Load("CarRim", new Color(0.52f, 0.53f, 0.54f), 0.66f, metal: 0.8f)); // dark red, dulled by the sun
            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
            PrefabUtility.UnloadPrefabContents(car);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Gives a car a new body, lamps and wheels.</summary>
        internal static Transform Dress(GameObject car, Style style, Material paintLook, Material rimLook)
        {
            s = style;
            bool beater = style == Beater;
            Mesh paint = Paint(), door = SpareDoor(), rust = Rust(), glass = Glass(), trim = Trim(), chrome = Chrome(), heads = Lamps(true), tails = Lamps(false), glow = Glow(false), headGlow = Glow(true), tyre = Tyre(), rim = Rim(), shade = Shade();
            var all = new List<Mesh> { paint, glass, trim, chrome, heads, tails, glow, headGlow, tyre, rim, shade };
            if (beater) all.AddRange(new[] { door, rust });
            MapFiles.SaveMeshes(all, MeshFolder + style.name + "Meshes.asset");

            foreach (string old in new[] { "Body", "Cabin", "Sedan" })
                if (car.transform.Find(old) is Transform t) Object.DestroyImmediate(t.gameObject);
            var sedan = new GameObject("Sedan").transform;
            sedan.SetParent(car.transform, false);
            Part(sedan, paint, paintLook);
            if (beater)
            {
                Part(sedan, door, Load("CarPrimer", new Color(0.21f, 0.215f, 0.22f), 0.16f));
                Part(sedan, rust, Load("CarRust", new Color(0.165f, 0.070f, 0.032f), 0.03f));
            }
            Part(sedan, glass, Load("CarGlass", new Color(0.012f, 0.015f, 0.018f), 0.95f));
            Part(sedan, trim, Load("CarTrim", new Color(0.022f, 0.022f, 0.024f), 0.38f));
            Part(sedan, chrome, Load("CarChrome", new Color(0.60f, 0.61f, 0.62f), 0.80f, metal: 0.95f));
            Material headOff = Load("CarHeadlight", new Color(0.62f, 0.64f, 0.66f), 0.9f, new Color(0.10f, 0.10f, 0.10f)), headOn = Load("CarHeadlightOn", new Color(1f, 0.96f, 0.88f), 0.9f, new Color(4.6f, 4.2f, 3.5f));
            Material dim = Load("CarTailDim", new Color(0.30f, 0.012f, 0.012f), 0.75f, new Color(0.05f, 0.002f, 0.002f)), running = Load("CarTailOn", new Color(0.55f, 0.02f, 0.02f), 0.75f, new Color(0.95f, 0.035f, 0.025f)), bright = Load("CarTailBright", new Color(1f, 0.08f, 0.05f), 0.75f, new Color(5.2f, 0.24f, 0.12f));
            Renderer head = Part(sedan, heads, headOff), tail = Part(sedan, tails, dim);
            Renderer shine = Part(sedan, glow, GlowMaterial("BrakeGlow", new Color(0.75f, 0.05f, 0.03f))), headShine = Part(sedan, headGlow, GlowMaterial("HeadGlow", new Color(0.42f, 0.38f, 0.30f)));
            shine.shadowCastingMode = headShine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Renderer under = Part(sedan, shade, ShadeMaterial());
            (under.shadowCastingMode, under.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
            under.gameObject.AddComponent<ContactShade>();

            CityLight beam = Light(sedan, "Headlight beam", new(0f, 0.22f, 1.75f), Quaternion.Euler(3.5f, 0f, 0f), new Color(1f, 0.93f, 0.80f), 42f, 66f);
            CityLight back = Light(sedan, "Taillight glow", new(0f, 0.05f, -2.9f), Quaternion.Euler(0f, 180f, 0f), new Color(1f, 0.05f, 0.03f), 8f, 0f);

            Material rubber = Load("Rubber", new Color(0.018f, 0.018f, 0.019f), 0.22f);
            foreach (string wheel in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" })
            {
                Transform hub = car.transform.Find(wheel);
                foreach (Transform child in hub.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                var inset = new Vector3(hub.localPosition.x > 0f ? -0.07f : 0.07f, 0f, 0f); // tucked under the body
                Part(hub, tyre, rubber).transform.localPosition = inset;
                Part(hub, rim, rimLook).transform.localPosition = inset;
            }

            CarLights lights = car.TryGetComponent(out CarLights found) ? found : car.AddComponent<CarLights>();
            var fields = new SerializedObject(lights);
            foreach ((string field, Object value) in new (string, Object)[] { ("tailLights", tail), ("dim", dim), ("running", running), ("bright", bright), ("glow", shine.gameObject), ("headLights", head), ("headOff", headOff), ("headOn", headOn), ("headGlow", headShine.gameObject), ("beam", beam), ("tail", back) })
                fields.FindProperty(field).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
            shine.gameObject.SetActive(false);
            headShine.gameObject.SetActive(false);
            Debug.Log($"[Car] {style.name} with {all.Except(new[] { tyre, rim }).Sum(m => m.vertexCount)} points, wheels {tyre.vertexCount + rim.vertexCount} each");
            return sedan;
        }

        internal static CityLight Light(Transform parent, string name, Vector3 at, Quaternion way, Color colour, float reach, float beam)
        {
            var light = new GameObject(name).AddComponent<CityLight>();
            light.transform.SetParent(parent, false);
            light.transform.SetLocalPositionAndRotation(at, way);
            (light.Colour, light.Strength, light.Reach, light.Beam) = (colour, 0f, reach, beam);
            return light;
        }

        // ---- The shape of the body ----

        // Lowest and highest point of the side, this far forward.
        static (float low, float high) Span(float z)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < s.side.Length; i++)
            {
                Vector2 a = s.side[i], b = s.side[(i + 1) % s.side.Length];
                if (Mathf.Min(a.x, b.x) - 0.0001f > z || Mathf.Max(a.x, b.x) + 0.0001f < z) continue;
                foreach (float y in Mathf.Abs(a.x - b.x) < 0.0002f ? new[] { a.y, b.y } : new[] { Mathf.Lerp(a.y, b.y, (z - a.x) / (b.x - a.x)) }) (low, high) = (Mathf.Min(low, y), Mathf.Max(high, y));
            }
            return (low, high);
        }

        // Narrower towards both ends.
        static float Plan(float z) => 1f - s.round * Mathf.Pow(Mathf.Clamp01((Mathf.Abs(z) - 1.35f) / 0.65f), 2f);

        // How far out the side of the body is. It swells to the crease and is a bit wider round the wheels.
        static float SideX(float z, float y)
        {
            float high = Span(z).high, t = y > s.crease ? Mathf.InverseLerp(high, s.crease, y) : Mathf.InverseLerp(Bottom - 0.05f, s.crease, y);
            float swell = s.bulge * Mathf.Sin(t * Mathf.PI / 2f), arch = 0f;
            foreach (float wheel in new[] { -WheelZ, WheelZ })
                arch = Mathf.Max(arch, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Arch + 0.16f, Arch + 0.01f, Vector2.Distance(new(z, y), new(wheel, WheelY)))));
            return HalfWidth * Plan(z) + Mathf.Lerp(swell, Mathf.Max(swell, 0.028f), arch * Mathf.InverseLerp(high, high - 0.06f, y));
        }

        // A piece of sheet lying on the side of the body, from z0 back to z1.
        internal static void Patch(SolidShape shape, int side, float z0, float z1, Func<float, float> low, Func<float, float> high, float lift, int along = 6, int up = 5)
        {
            var rows = new List<Vector3[]>();
            for (int i = 0; i <= along; i++)
            {
                float z = Mathf.Lerp(z0, z1, (float)i / along);
                rows.Add(Enumerable.Range(0, up + 1).Select(j =>
                {
                    float y = Mathf.Lerp(low(z), high(z), (float)j / up);
                    return new Vector3(side * (SideX(z, y) + lift), y, z);
                }).ToArray());
            }
            shape.Sheet(rows, _ => Vector3.right * side);
        }

        static float ArchTop(float z)
        {
            float low = Span(z).low;
            foreach (float wheel in new[] { -WheelZ, WheelZ })
                if (Mathf.Abs(z - wheel) < Arch) low = Mathf.Max(low, WheelY + Mathf.Sqrt(Arch * Arch - (z - wheel) * (z - wheel)));
            return low;
        }

        static Mesh Paint()
        {
            var shape = new SolidShape();
            // Hood, trunk and both ends: a sheet over the whole side line, a little fuller in the middle.
            float[] across = { -1f, -0.96f, -0.84f, -0.55f, -0.28f, 0f, 0.28f, 0.55f, 0.84f, 0.96f, 1f }, fuller = { 0f, 0.016f, 0.028f, 0.040f, 0.047f, 0.050f, 0.047f, 0.040f, 0.028f, 0.016f, 0f }, ends = { 0f, 0.005f, 0.011f, 0.016f, 0.018f, 0.020f, 0.018f, 0.016f, 0.011f, 0.005f, 0f };
            var rows = new List<Vector3[]>();
            for (int i = 0; i < s.side.Length; i++)
            {
                Vector2 before = s.side[Mathf.Max(0, i - 1)], after = s.side[Mathf.Min(s.side.Length - 1, i + 1)], along = (after - before).normalized;
                var outward = new Vector2(along.y, -along.x);
                float end = Mathf.Sign(s.side[i].x) * Mathf.Clamp01((Mathf.Abs(s.side[i].x) - 1.6f) / 0.3f);
                rows.Add(Enumerable.Range(0, across.Length).Select(c =>
                {
                    var p = new Vector2(s.side[i].x + end * ends[c], s.side[i].y + outward.y * fuller[c]); // flat enough at the ends for grille and lamps
                    // Two soft folds along the hood.
                    if (s.side[i].x is > 0.95f and < 1.80f && Mathf.Abs(across[c]) is > 0.5f and < 0.6f) p.y += 0.010f;
                    return new Vector3(across[c] * HalfWidth * Plan(s.side[i].x), p.y, p.x);
                }).ToArray());
            }
            shape.Sheet(rows, row => Middle(s.side[row - 1], s.side[row]));

            // The sides: one curved sheet with round openings for the wheels.
            var places = new List<float>(s.side.Select(p => p.x));
            for (float z = -1.95f; z < 1.96f; z += 0.13f) places.Add(z);
            foreach (float wheel in new[] { -WheelZ, WheelZ })
            {
                for (int i = 0; i <= 16; i++) places.Add(wheel + Mathf.Cos(i / 16f * Mathf.PI) * (Arch - 0.0002f));
                places.Add(wheel - Arch - 0.0002f);
                places.Add(wheel + Arch + 0.0002f);
            }
            places.Sort();
            float[] steps = places.Where((z, i) => i == 0 || z - places[i - 1] > 0.0001f).ToArray();
            foreach (int side in new[] { -1, 1 })
            {
                const int up = 9;
                shape.Sheet(steps.Select(z =>
                {
                    float low = ArchTop(z), high = Span(z).high;
                    return Enumerable.Range(0, up + 1).Select(j =>
                    {
                        float y = Mathf.Lerp(low, high, (float)j / up);
                        return new Vector3(side * (j == up ? HalfWidth * Plan(z) : SideX(z, y)), y, z);
                    }).ToArray();
                }).ToArray(), _ => Vector3.right * side);
                // Roof pillars, behind the side windows.
                shape.Flat(new List<Vector2>(s.top), p => new Vector3(side * CabinWidth(p.y), p.y, p.x), new Vector3(side, 0.3f, 0f));
                // Mirrors on a short arm.
                shape.Box(new Vector3(side * 0.955f, 0.455f, 0.64f), new Vector3(0.17f, 0.115f, 0.075f), Quaternion.Euler(0f, side * 12f, 0f));
                shape.Box(new Vector3(side * 0.85f, 0.415f, 0.64f), new Vector3(0.12f, 0.035f, 0.05f));
            }
            RoofSheet(shape, 0, s.top.Length - 1, 0f);
            return shape.ToMesh("Paint");
        }

        /// <summary>The roof with the frames of the front and rear glass, or only a part of it.</summary>
        internal static void RoofSheet(SolidShape shape, int from, int to, float lift, Style style = null)
        {
            Vector2[] top = (style ?? s).top;
            float[] across = { -1f, -0.94f, -0.78f, -0.4f, 0f, 0.4f, 0.78f, 0.94f, 1f }, fuller = { 0f, 0.012f, 0.022f, 0.032f, 0.035f, 0.032f, 0.022f, 0.012f, 0f };
            shape.Sheet(top.Skip(from).Take(to - from + 1).Select(p => across.Select((x, c) => new Vector3(x * CabinWidth(p.y), p.y + fuller[c] + lift, p.x)).ToArray()).ToArray(),
                        row => Middle(top[from + row - 1], top[from + row]) + Vector3.up);
        }

        // The front door on the driver's side came from another car and was never painted.
        static Mesh SpareDoor()
        {
            var shape = new SolidShape();
            Patch(shape, -1, 0.708f, -0.268f, _ => -0.205f, _ => 0.325f, 0.003f, 8, 9);
            return shape.ToMesh("Spare door");
        }

        // Uneven rust along the bottom of the doors and over the back wheels.
        static Mesh Rust()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                const int steps = 26;
                for (int i = 0; i < steps; i++)
                {
                    float a = Mathf.Lerp(0.90f, -0.90f, (float)i / steps), b = Mathf.Lerp(0.90f, -0.90f, (i + 1f) / steps), ya = Top(i), yb = Top(i + 1);
                    Patch(shape, side, a, b, _ => -0.225f, z => Mathf.Lerp(ya, yb, (z - a) / (b - a)), 0.006f, 1, 2);
                }
                for (int i = 0; i < 9; i++)
                {
                    Vector2 a = Way(i), b = Way(i + 1);
                    float from = Arch + 0.034f;
                    shape.Quad(On(a, from), On(a, from + Wide(i)), On(b, from + Wide(i + 1)), On(b, from), Vector3.right * side);
                }

                float Top(int i) => -0.215f + Mathf.Pow(Noise.Random(i, side + 5, 17), 2f) * 0.13f;
                float Wide(int i) => i is 0 or 9 ? 0f : 0.012f + Noise.Random(i, side + 5, 23) * 0.055f;
                Vector2 Way(int i) { float angle = Mathf.Lerp(0.5f, 1.9f, i / 9f); return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); }
                Vector3 On(Vector2 way, float radius)
                {
                    float y = WheelY + way.y * radius, z = -WheelZ + way.x * radius;
                    return new(side * (SideX(z, y) + 0.005f), y, z);
                }
            }
            return shape.ToMesh("Rust");
        }

        static float CabinWidth(float y) => Mathf.LerpUnclamped(0.76f, 0.58f, (y - 0.36f) / 0.5f);

        // Away from the middle of the car.
        static Vector3 Middle(Vector2 a, Vector2 b) => new(0f, (a.y + b.y) / 2f + 0.1f + (Mathf.Abs(a.x) < 1.8f ? 2f : 0f), (a.x + b.x) / 2f);

        static Mesh Glass()
        {
            var shape = new SolidShape();
            const float lift = 0.012f;
            Pane(s.top[0], s.top[1], 0.08f, 0.94f, new Vector3(0f, 0.7f, 1f));
            Pane(s.top[^1], s.top[^2], 0.10f, 0.93f, new Vector3(0f, 0.8f, -1f));
            foreach (int side in new[] { -1, 1 })
            {
                foreach (Vector2[] window in new[] { s.frontWindow, s.backWindow })
                    shape.Flat(window.ToList(), p => new Vector3(side * (CabinWidth(p.y) + lift * 0.6f), p.y, p.x), new Vector3(side, 0.3f, 0f));
                // The glass of the mirrors.
                shape.Box(new Vector3(side * 0.958f, 0.455f, 0.602f), new Vector3(0.14f, 0.088f, 0.008f), Quaternion.Euler(0f, side * 12f, 0f));
            }
            return shape.ToMesh("Glass");

            void Pane(Vector2 low, Vector2 high, float from, float to, Vector3 outside)
            {
                var rows = new List<Vector3[]>();
                foreach (float t in new[] { from, 0.5f, to })
                {
                    Vector2 p = Vector2.Lerp(low, high, t);
                    rows.Add(new[] { -0.91f, -0.78f, -0.4f, 0f, 0.4f, 0.78f, 0.91f }.Select((x, c) => new Vector3(x * CabinWidth(p.y), p.y + lift + new[] { 0.013f, 0.022f, 0.032f, 0.035f, 0.032f, 0.022f, 0.013f }[c], p.x + lift * Mathf.Sign(outside.z))).ToArray());
                }
                shape.Sheet(rows, _ => outside);
            }
        }

        // Everything black: gaps, arches, grille, sills, wipers, the underside.
        static Mesh Trim()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Patch(shape, side, 0.92f, -0.92f, _ => Bottom - 0.012f, _ => -0.225f, 0.004f, 6, 1); // sill
                foreach (float z in new[] { 0.72f, -0.28f, -0.92f }) Patch(shape, side, z + 0.007f, z - 0.007f, _ => z < -0.5f ? 0.10f : -0.21f, at => Span(at).high - 0.006f, 0.0055f, 1, 9); // door gaps
                Patch(shape, side, 0.72f, -0.92f, z => Span(z).high - 0.012f, z => Span(z).high - 0.003f, 0.006f, 8, 1); // under the windows
                foreach (float wheel in new[] { -WheelZ, WheelZ }) Opening(wheel);

                void Opening(float wheel)
                {
                    const int steps = 18;
                    const float lip = 0.030f, deep = 0.36f;
                    float start = Mathf.Asin((Bottom - WheelY) / Arch), inner = side * (HalfWidth - deep);
                    for (int i = 0; i < steps; i++)
                    {
                        Vector2 a = Round(i), b = Round(i + 1);
                        shape.Quad(Lip(a, Arch - 0.006f), Lip(a, Arch + lip), Lip(b, Arch + lip), Lip(b, Arch - 0.006f), Vector3.right * side);
                        shape.Quad(Lip(a, Arch - 0.006f), Lip(b, Arch - 0.006f), On(b, Arch, inner), On(a, Arch, inner), new Vector3(0f, -a.y, -a.x));
                        shape.Triangle(On(a, Arch, inner), On(b, Arch, inner), new Vector3(inner, WheelY, wheel), Vector3.right * side);
                    }
                    Vector2 Round(int i) { float angle = Mathf.Lerp(Mathf.PI - start, start, (float)i / steps); return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); }
                    Vector3 On(Vector2 way, float radius, float x) => new(x, WheelY + way.y * radius, wheel + way.x * radius);
                    Vector3 Lip(Vector2 way, float radius) { Vector3 p = On(way, radius, 0f); p.x = side * (SideX(p.z, Mathf.Max(p.y, Span(p.z).low)) + 0.006f); return p; }
                }
            }
            if (s.chromeBumpers)
            {
                shape.Box(new Vector3(0f, 0.115f, 2.015f), new Vector3(0.84f, 0.135f, 0.05f)); // behind the grille
                foreach (int side in new[] { -1, 1 })
                {
                    shape.Box(new Vector3(side * 0.62f, 0.115f, 2.0f), new Vector3(0.40f, 0.150f, 0.05f), Quaternion.Euler(0f, side * 4f, 0f)); // round the headlights
                    shape.Box(new Vector3(side * 0.60f, 0.15f, -2.03f), new Vector3(0.50f, 0.185f, 0.05f));
                }
                shape.Box(new Vector3(0f, -0.215f, 1.985f), new Vector3(1.45f, 0.13f, 0.07f));
                shape.Box(new Vector3(0f, -0.215f, -1.985f), new Vector3(1.50f, 0.13f, 0.07f));
            }
            else
            {
                shape.Box(new Vector3(0f, 0.03f, 2.055f), new Vector3(0.78f, 0.135f, 0.05f));
                shape.Box(new Vector3(0f, -0.185f, 2.03f), new Vector3(1.20f, 0.12f, 0.07f));
                shape.Box(new Vector3(0f, -0.21f, -2.02f), new Vector3(1.50f, 0.12f, 0.10f));
                shape.Box(new Vector3(0f, 0.19f, -2.075f), new Vector3(0.84f, 0.06f, 0.04f)); // between the tail lights
            }
            // Wipers, lying on the bottom of the windshield.
            Vector2 low = s.top[0], glass = (s.top[1] - s.top[0]).normalized;
            foreach (float x in new[] { -0.36f, 0.12f })
                shape.Box(new Vector3(x, low.y + glass.y * 0.10f + 0.052f, low.x + glass.x * 0.10f + 0.016f), new Vector3(0.44f, 0.012f, 0.014f), Quaternion.Euler(0f, 0f, 5f));
            shape.Quad(new Vector3(-0.86f, Bottom, -1.9f), new Vector3(-0.86f, Bottom, 1.9f), new Vector3(0.86f, Bottom, 1.9f), new Vector3(0.86f, Bottom, -1.9f), Vector3.down);
            return shape.ToMesh("Trim");
        }

        static Mesh Chrome()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float z in new[] { -0.13f, -0.77f }) shape.Box(new Vector3(side * (SideX(z, 0.245f) + 0.012f), 0.245f, z), new Vector3(0.022f, 0.024f, 0.15f)); // handles
                shape.Tube(new Vector3(side * 0.52f, -0.285f, -1.7f), new Vector3(side * 0.52f, -0.275f, -2.07f), 0.034f, 0.034f, 10, false); // exhaust
                if (s.chromeBumpers) Patch(shape, side, 0.70f, -0.90f, _ => 0.035f, _ => 0.058f, 0.009f, 8, 1);
            }
            shape.Box(new Vector3(0f, -0.055f, -2.105f), new Vector3(0.30f, 0.145f, 0.012f)); // an empty licence plate
            if (s.chromeBumpers)
            {
                Bumper(1f);
                Bumper(-1f);
                for (int i = 0; i < 5; i++) shape.Box(new Vector3(0f, 0.062f + i * 0.026f, 2.043f), new Vector3(0.82f, 0.008f, 0.02f)); // grille
                foreach (float x in new[] { -0.415f, 0f, 0.415f }) shape.Box(new Vector3(x, 0.115f, 2.045f), new Vector3(0.016f, 0.14f, 0.026f));
                shape.Box(new Vector3(0f, 0.187f, 2.036f), new Vector3(0.86f, 0.014f, 0.03f));
            }
            else
            {
                for (int i = 0; i < 4; i++) shape.Box(new Vector3(0f, -0.015f + i * 0.030f, 2.082f), new Vector3(0.74f, 0.007f, 0.012f));
                shape.Box(new Vector3(0f, 0.102f, 2.075f), new Vector3(0.80f, 0.013f, 0.03f));
            }
            return shape.ToMesh("Chrome");

            // A thick bar that bends round both corners.
            void Bumper(float end)
            {
                Vector2[] section = { new(-0.05f, -0.170f), new(0.055f, -0.160f), new(0.082f, -0.115f), new(0.072f, -0.055f), new(0.050f, -0.015f), new(-0.05f, -0.005f) };
                var bend = new[] { (-0.905f, -0.36f), (-0.905f, -0.12f), (-0.86f, -0.03f), (-0.70f, 0.005f), (-0.35f, 0.02f), (0f, 0.025f), (0.35f, 0.02f), (0.70f, 0.005f), (0.86f, -0.03f), (0.905f, -0.12f), (0.905f, -0.36f) };
                shape.Sheet(bend.Select(b =>
                {
                    float turned = Mathf.Clamp01((Mathf.Abs(b.Item1) - 0.7f) / 0.2f);
                    return section.Select(p => new Vector3(b.Item1 + Mathf.Sign(b.Item1) * turned * p.x * 0.35f, p.y, end * (1.985f + b.Item2 + p.x * (1f - turned * 0.6f)))).ToArray();
                }).ToArray(), row => new Vector3((bend[row - 1].Item1 + bend[row].Item1) * 0.6f, 0f, end));
            }
        }

        static Mesh Lamps(bool front)
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
                if (s.chromeBumpers)
                {
                    if (front) foreach (float x in new[] { 0.535f, 0.710f }) shape.Box(new Vector3(side * x, 0.118f, 2.022f - (x - 0.5f) * 0.07f), new Vector3(0.155f, 0.105f, 0.03f), Quaternion.Euler(0f, side * 4f, 0f));
                    else foreach (float x in new[] { 0.455f, 0.605f, 0.755f }) shape.Box(new Vector3(side * x, 0.15f, -2.052f), new Vector3(0.138f, 0.15f, 0.025f));
                }
                else if (front) shape.Box(new Vector3(side * 0.615f, 0.055f, 2.035f), new Vector3(0.36f, 0.095f, 0.08f), Quaternion.Euler(0f, side * 11f, side * 4f));
                else shape.Box(new Vector3(side * 0.61f, 0.19f, -2.05f), new Vector3(0.40f, 0.120f, 0.08f), Quaternion.Euler(0f, side * -8f, 0f));
            return shape.ToMesh(front ? "Headlights" : "Taillights");
        }

        static Mesh Glow(bool front)
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 centre = new(side * 0.62f, front ? 0.09f : 0.17f, front ? 2.13f : -2.14f), x = Vector3.right * 0.52f, y = Vector3.up * 0.34f;
                shape.Quad(centre - x - y, centre - x + y, centre + x + y, centre + x - y, front ? Vector3.forward : Vector3.back, new Rect(0f, 0f, 1f, 1f));
            }
            return shape.ToMesh(front ? "Headlight glow" : "Brake glow");
        }

        static Mesh Shade()
        {
            var shape = new SolidShape();
            const float x = 1.32f, z = 2.62f;
            shape.Quad(new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z), Vector3.up, new Rect(0f, 0f, 1f, 1f));
            return shape.ToMesh("Contact shade");
        }

        // ---- Wheels ----

        static Mesh Tyre()
        {
            var shape = new SolidShape();
            const float half = 0.10f, radius = 0.344f;
            const int sides = 28;
            shape.Tube(new Vector3(-half * 0.72f, 0f, 0f), new Vector3(half * 0.72f, 0f, 0f), radius, radius, sides, false);
            for (int i = 0; i < sides; i++) // tread
                foreach (int side in new[] { -1, 1 })
                {
                    Quaternion turn = Quaternion.Euler((i + (side > 0 ? 0.5f : 0f)) * 360f / sides, 0f, 0f);
                    shape.Box(turn * new Vector3(side * 0.041f, radius + 0.002f, 0f), new Vector3(0.062f, 0.012f, 0.046f), turn);
                }
            foreach (int side in new[] { -1, 1 })
            {
                shape.Tube(new Vector3(side * half * 0.72f, 0f, 0f), new Vector3(side * half, 0f, 0f), radius, radius - 0.035f, sides, false);
                Ring(shape, side, side * half, radius - 0.035f, side * (half - 0.006f), 0.246f, sides);
            }
            return shape.ToMesh("Tyre");
        }

        // A dish with an edge, spokes, a cap and five nuts. The hollow turns with the wheel, so it is easy to see it spin.
        static Mesh Rim()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Ring(shape, side, side * 0.095f, 0.252f, side * 0.100f, 0.228f, 28);
                shape.Tube(new Vector3(side * 0.100f, 0f, 0f), new Vector3(side * 0.045f, 0f, 0f), 0.228f, 0.215f, 28, false);
                Ring(shape, side, side * 0.045f, 0.215f, side * 0.045f, 0f, 20);
                shape.Tube(new Vector3(side * 0.045f, 0f, 0f), new Vector3(side * 0.092f, 0f, 0f), 0.074f, 0.056f, 14, false);
                Ring(shape, side, side * 0.092f, 0.056f, side * 0.096f, 0f, 14);
                int spokes = s == Beater ? 10 : 5;
                for (int i = 0; i < spokes; i++)
                {
                    Quaternion turn = Quaternion.Euler(i * 360f / spokes, 0f, 0f);
                    shape.Box(turn * new Vector3(side * 0.068f, 0.142f, 0f), new Vector3(0.034f, 0.165f, s == Beater ? 0.030f : 0.072f), turn);
                }
                for (int i = 0; i < 5; i++)
                {
                    Vector3 at = Quaternion.Euler(i * 72f + 36f, 0f, 0f) * new Vector3(0f, 0.064f, 0f);
                    shape.Tube(at + Vector3.right * (side * 0.06f), at + Vector3.right * (side * 0.094f), 0.010f, 0.010f, 6);
                }
            }
            return shape.ToMesh("Rim");
        }

        // A flat or sloping ring. An inner radius of 0 makes it a disc.
        static void Ring(SolidShape shape, int side, float outerX, float outer, float innerX, float inner, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = Way(i), b = Way(i + 1);
                Vector3 far = Vector3.right * outerX, near = Vector3.right * innerX;
                if (inner > 0f) shape.Quad(near + a * inner, far + a * outer, far + b * outer, near + b * inner, Vector3.right * side);
                else shape.Triangle(near, far + a * outer, far + b * outer, Vector3.right * side);
            }
            Vector3 Way(int i) { float angle = i * Mathf.PI * 2f / steps; return new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)); }
        }

        // ---- Putting it together ----

        internal static Renderer Part(Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        internal static Material Load(string name, Color colour, float smoothness, Color? light = null, float metal = 0f, float coat = 0f)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find(CityLook.ShaderName)), path);
            // As numbers of light, not as numbers of a paint program, so what is written here is what it reflects.
            material.SetColor("_BaseColor", colour.gamma);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Coat", coat);
            material.SetColor("_EmissionColor", light ?? Color.black);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GlowMaterial(string name, Color colour)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("LilYpsi/Glow")), path);
            material.SetColor("_Color", colour);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material ShadeMaterial()
        {
            const string path = Materials + "CarShade.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("LilYpsi/Shade")), path);
            return material;
        }
    }
}
