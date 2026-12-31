using System.Collections.Generic;
using System.Linq;
using LilYpsi.Vehicles;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Rebuild The Sedan. Draws the car's body, glass, lights and wheels and puts them on
    /// the TestCar prefab. It is the starter car, so it looks like an old beater. Only looks: the wheel positions, springs, weight and collision box stay as they are.
    /// </summary>
    public static class SedanMaker
    {
        const string PrefabPath = "Assets/_Project/Prefabs/TestCar.prefab", MeshPath = "Assets/_Project/Data/Cars/SedanMeshes.asset";
        const string Materials = "Assets/_Project/Materials/";

        const float HalfWidth = 0.88f, Bottom = -0.30f;
        const float WheelZ = 1.35f, WheelY = -0.2f, Arch = 0.41f;

        // The side of the body from the front bumper, over the top, to the back bumper. x = forward, y = up.
        static readonly Vector2[] Side =
        {
            new(1.90f, Bottom), new(1.98f, -0.22f), new(2.00f, -0.02f), new(1.97f, 0.12f), new(1.86f, 0.20f), new(1.55f, 0.26f), new(1.15f, 0.30f), new(0.80f, 0.33f),
            new(0f, 0.35f), new(-0.80f, 0.36f), new(-1.45f, 0.38f), new(-1.85f, 0.38f), new(-1.99f, 0.33f), new(-2.02f, 0.20f), new(-2.02f, -0.05f), new(-1.97f, -0.24f), new(-1.90f, Bottom),
        };

        // Windshield, roof and rear window, front to back.
        static readonly Vector2[] Top = { new(0.92f, 0.36f), new(0.22f, 0.80f), new(-0.05f, 0.855f), new(-0.60f, 0.86f), new(-0.85f, 0.82f), new(-1.50f, 0.42f) };

        [MenuItem("Lil Ypsi/Rebuild The Sedan")]
        public static void Rebuild()
        {
            Mesh paint = Paint(), door = SpareDoor(), rust = Rust(), glass = Glass(), trim = Trim(), heads = Lamps(true), tails = Lamps(false), glow = Glow(), tyre = Tyre(), rim = Rim();
            MapFiles.SaveMeshes(new[] { paint, door, rust, glass, trim, heads, tails, glow, tyre, rim }, MeshPath);

            GameObject car = PrefabUtility.LoadPrefabContents(PrefabPath);
            foreach (string old in new[] { "Body", "Cabin", "Sedan" })
                if (car.transform.Find(old) is Transform t) Object.DestroyImmediate(t.gameObject);
            var sedan = new GameObject("Sedan").transform;
            sedan.SetParent(car.transform, false);
            Part(sedan, paint, Load("CarPaint", new Color(0.40f, 0.135f, 0.115f), 0.42f)); // faded by the sun
            Part(sedan, door, Load("CarPrimer", new Color(0.36f, 0.37f, 0.38f), 0.12f));
            Part(sedan, rust, Load("CarRust", new Color(0.27f, 0.125f, 0.06f), 0.03f));
            Part(sedan, glass, Load("CarGlass", new Color(0.06f, 0.08f, 0.10f), 0.92f));
            Part(sedan, trim, Load("CarTrim", new Color(0.05f, 0.05f, 0.055f), 0.35f));
            Part(sedan, heads, Load("CarHeadlight", new Color(0.85f, 0.88f, 0.9f), 0.8f, new Color(0.75f, 0.78f, 0.8f)));
            Material dim = Load("CarTailDim", new Color(0.55f, 0.03f, 0.03f), 0.7f, new Color(0.22f, 0.01f, 0.01f));
            Material bright = Load("CarTailBright", new Color(1f, 0.08f, 0.05f), 0.7f, new Color(2.6f, 0.16f, 0.08f));
            Renderer tail = Part(sedan, tails, dim);
            Renderer shine = Part(sedan, glow, GlowMaterial());
            shine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Material rubber = Load("Rubber", new Color(0.055f, 0.055f, 0.06f), 0.15f), metal = Load("CarRim", new Color(0.62f, 0.64f, 0.66f), 0.7f);
            foreach (string wheel in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" })
            {
                Transform hub = car.transform.Find(wheel);
                foreach (Transform child in hub.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                var inset = new Vector3(hub.localPosition.x > 0f ? -0.07f : 0.07f, 0f, 0f); // tucked under the body
                Part(hub, tyre, rubber).transform.localPosition = inset;
                Part(hub, rim, metal).transform.localPosition = inset;
            }

            CarLights lights = car.TryGetComponent(out CarLights found) ? found : car.AddComponent<CarLights>();
            var fields = new SerializedObject(lights);
            fields.FindProperty("tailLights").objectReferenceValue = tail;
            fields.FindProperty("dim").objectReferenceValue = dim;
            fields.FindProperty("bright").objectReferenceValue = bright;
            fields.FindProperty("glow").objectReferenceValue = shine.gameObject;
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
            PrefabUtility.UnloadPrefabContents(car);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Car] Sedan with {new[] { paint, glass, trim, heads, tails }.Sum(m => m.vertexCount)} points, wheels {tyre.vertexCount + rim.vertexCount} each");
        }

        static Mesh Paint()
        {
            var shape = new SolidShape();
            // Hood, trunk and bumpers: a sheet over the whole side line, a little fuller in the middle.
            var rows = new List<Vector3[]>();
            float[] across = { -1f, -0.89f, -0.45f, 0f, 0.45f, 0.89f, 1f }, fuller = { 0f, 0.04f, 0.05f, 0.055f, 0.05f, 0.04f, 0f }, ends = { 0f, 0.02f, 0.045f, 0.05f, 0.045f, 0.02f, 0f };
            for (int i = 0; i < Side.Length; i++)
            {
                Vector2 before = Side[Mathf.Max(0, i - 1)], after = Side[Mathf.Min(Side.Length - 1, i + 1)], along = (after - before).normalized;
                var outward = new Vector2(-along.y, along.x) * -1f;
                float end = Mathf.Sign(Side[i].x) * Mathf.Clamp01((Mathf.Abs(Side[i].x) - 1.6f) / 0.3f);
                rows.Add(Enumerable.Range(0, across.Length).Select(c =>
                {
                    Vector2 p = Side[i] + outward * fuller[c] + new Vector2(end * ends[c], 0f);
                    return new Vector3(across[c] * HalfWidth, p.y, p.x);
                }).ToArray());
            }
            shape.Sheet(rows, row => Middle(Side[row - 1], Side[row]));

            // The sides, with round openings for the wheels.
            var outline = new List<Vector2>(Side);
            foreach (float wheel in new[] { -WheelZ, WheelZ })
            {
                float start = Mathf.Asin((Bottom - WheelY) / Arch);
                for (int i = 0; i <= 14; i++)
                {
                    float angle = Mathf.Lerp(Mathf.PI - start, start, i / 14f);
                    outline.Add(new Vector2(wheel + Mathf.Cos(angle) * Arch, WheelY + Mathf.Sin(angle) * Arch));
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                shape.Flat(new List<Vector2>(outline), p => new Vector3(side * HalfWidth, p.y, p.x), Vector3.right * side);
                // Roof pillars, behind the side windows.
                shape.Flat(new List<Vector2>(Top), p => new Vector3(side * CabinWidth(p.y), p.y, p.x), new Vector3(side, 0.3f, 0f));
                shape.Box(new Vector3(side * 0.93f, 0.45f, 0.66f), new Vector3(0.17f, 0.11f, 0.09f), Quaternion.Euler(0f, side * 12f, 0f));
            }

            // Roof, and a painted frame round the front and rear glass.
            shape.Sheet(Top.Select(p => new[] { -1f, -0.8f, 0f, 0.8f, 1f }.Select((x, c) => new Vector3(x * CabinWidth(p.y), p.y + (c is 0 or 4 ? 0f : c == 2 ? 0.035f : 0.02f), p.x)).ToArray()).ToArray(),
                        row => Middle(Top[row - 1], Top[row]) + Vector3.up);
            return shape.ToMesh("Paint");
        }

        // The front door on the driver's side came from another car and was never painted.
        static Mesh SpareDoor()
        {
            var shape = new SolidShape();
            const float x = -HalfWidth - 0.008f;
            shape.Quad(new Vector3(x, -0.205f, -0.268f), new Vector3(x, 0.325f, -0.268f), new Vector3(x, 0.325f, 0.708f), new Vector3(x, -0.205f, 0.708f), Vector3.left);
            return shape.ToMesh("Spare door");
        }

        // Uneven rust along the bottom of the doors and over the back wheels.
        static Mesh Rust()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (HalfWidth + 0.012f);
                const int steps = 22;
                for (int i = 0; i < steps; i++)
                {
                    float a = Mathf.Lerp(0.90f, -0.90f, (float)i / steps), b = Mathf.Lerp(0.90f, -0.90f, (i + 1f) / steps);
                    shape.Quad(new Vector3(x, -0.225f, a), new Vector3(x, Top(i), a), new Vector3(x, Top(i + 1), b), new Vector3(x, -0.225f, b), Vector3.right * side);
                }
                for (int i = 0; i < 9; i++)
                {
                    Vector2 a = Way(i), b = Way(i + 1);
                    float from = Arch + 0.034f;
                    shape.Quad(On(a, from), On(a, from + Wide(i)), On(b, from + Wide(i + 1)), On(b, from), Vector3.right * side);
                }

                float Top(int i) => -0.215f + Mathf.Pow(Noise.Random(i, side + 5, 17), 2f) * 0.11f;
                float Wide(int i) => i is 0 or 9 ? 0f : 0.012f + Noise.Random(i, side + 5, 23) * 0.055f;
                Vector2 Way(int i) { float angle = Mathf.Lerp(0.5f, 1.9f, i / 9f); return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); }
                Vector3 On(Vector2 way, float radius) => new(x, WheelY + way.y * radius, -WheelZ + way.x * radius);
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
            Pane(Top[0], Top[1], 0.10f, 0.94f, new Vector3(0f, 0.7f, 1f));
            Pane(Top[5], Top[4], 0.10f, 0.94f, new Vector3(0f, 0.8f, -1f));
            foreach (int side in new[] { -1, 1 })
            {
                Window(new Vector2(0.70f, 0.425f), new Vector2(0.23f, 0.76f), new Vector2(-0.24f, 0.80f), new Vector2(-0.24f, 0.425f));
                Window(new Vector2(-0.33f, 0.425f), new Vector2(-0.33f, 0.80f), new Vector2(-0.82f, 0.775f), new Vector2(-1.24f, 0.47f));

                void Window(params Vector2[] corners) =>
                    shape.Flat(corners.ToList(), p => new Vector3(side * (CabinWidth(p.y) + lift * 0.6f), p.y, p.x), new Vector3(side, 0.3f, 0f));
            }
            return shape.ToMesh("Glass");

            void Pane(Vector2 low, Vector2 high, float from, float to, Vector3 outside)
            {
                var rows = new List<Vector3[]>();
                foreach (float t in new[] { from, to })
                {
                    Vector2 p = Vector2.Lerp(low, high, t);
                    rows.Add(new[] { -0.9f, -0.8f, 0f, 0.8f, 0.9f }.Select((x, c) => new Vector3(x * CabinWidth(p.y), p.y + lift + (c is 0 or 4 ? 0.012f : c == 2 ? 0.037f : 0.022f), p.x + lift * Mathf.Sign(outside.z))).ToArray());
                }
                shape.Sheet(rows, _ => outside);
            }
        }

        static Mesh Trim()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (HalfWidth + 0.004f);
                Strip(0.92f, -0.92f, Bottom - 0.01f, -0.22f); // sill
                foreach (float z in new[] { 0.72f, -0.28f, -0.92f }) Strip(z + 0.006f, z - 0.006f, z < -0.5f ? 0.02f : -0.21f, 0.33f); // door gaps
                foreach (float z in new[] { -0.12f, -0.76f }) shape.Box(new Vector3(side * (HalfWidth + 0.01f), 0.24f, z), new Vector3(0.025f, 0.025f, 0.16f));
                foreach (float wheel in new[] { -WheelZ, WheelZ }) Opening(wheel);

                void Strip(float front, float back, float low, float high) =>
                    shape.Quad(new Vector3(x, low, back), new Vector3(x, high, back), new Vector3(x, high, front), new Vector3(x, low, front), Vector3.right * side);

                void Opening(float wheel)
                {
                    const int steps = 16;
                    const float lip = 0.035f, deep = 0.34f;
                    float start = Mathf.Asin((Bottom - WheelY) / Arch);
                    for (int i = 0; i < steps; i++)
                    {
                        Vector2 a = Round(i), b = Round(i + 1), hub = new(wheel, WheelY);
                        shape.Quad(On(a, Arch - 0.005f, x), On(a, Arch + lip, x), On(b, Arch + lip, x), On(b, Arch - 0.005f, x), Vector3.right * side);
                        shape.Quad(On(a, Arch, x), On(b, Arch, x), On(b, Arch, x - side * deep), On(a, Arch, x - side * deep), new Vector3(0f, -a.y, -a.x));
                        shape.Triangle(On(a, Arch, x - side * deep), On(b, Arch, x - side * deep), new Vector3(x - side * deep, hub.y, hub.x), Vector3.right * side);
                        Vector3 On(Vector2 way, float radius, float at) => new(at, hub.y + way.y * radius, hub.x + way.x * radius);
                    }
                    Vector2 Round(int i) { float angle = Mathf.Lerp(Mathf.PI - start, start, (float)i / steps); return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); }
                }
            }
            shape.Box(new Vector3(0f, 0.035f, 2.075f), new Vector3(0.86f, 0.11f, 0.07f)); // grille
            shape.Box(new Vector3(0f, -0.19f, 2.045f), new Vector3(1.10f, 0.10f, 0.09f)); // lower grille
            shape.Box(new Vector3(0f, -0.22f, -2.02f), new Vector3(1.50f, 0.10f, 0.12f));
            shape.Box(new Vector3(0f, 0.19f, -2.085f), new Vector3(0.80f, 0.05f, 0.05f)); // strip between the tail lights
            shape.Quad(new Vector3(-0.86f, Bottom, -1.9f), new Vector3(-0.86f, Bottom, 1.9f), new Vector3(0.86f, Bottom, 1.9f), new Vector3(0.86f, Bottom, -1.9f), Vector3.down);
            return shape.ToMesh("Trim");
        }

        static Mesh Lamps(bool front)
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
                if (front) shape.Box(new Vector3(side * 0.655f, 0.05f, 2.035f), new Vector3(0.36f, 0.105f, 0.10f), Quaternion.Euler(0f, side * 9f, 0f));
                else shape.Box(new Vector3(side * 0.64f, 0.19f, -2.045f), new Vector3(0.42f, 0.115f, 0.10f), Quaternion.Euler(0f, side * -6f, 0f));
            return shape.ToMesh(front ? "Headlights" : "Taillights");
        }

        static Mesh Glow()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 centre = new(side * 0.64f, 0.19f, -2.14f), x = Vector3.right * 0.55f, y = Vector3.up * 0.34f;
                shape.Quad(centre - x - y, centre - x + y, centre + x + y, centre + x - y, Vector3.back, new Rect(0f, 0f, 1f, 1f));
            }
            return shape.ToMesh("Brake glow");
        }

        static Mesh Tyre()
        {
            var shape = new SolidShape();
            const float half = 0.10f, radius = 0.35f;
            shape.Tube(new Vector3(-half * 0.75f, 0f, 0f), new Vector3(half * 0.75f, 0f, 0f), radius, radius, 24, false);
            foreach (int side in new[] { -1, 1 })
            {
                shape.Tube(new Vector3(side * half * 0.75f, 0f, 0f), new Vector3(side * half, 0f, 0f), radius, radius - 0.03f, 24, false);
                Disc(shape, side, side * half, radius - 0.03f, 0f, 24);
            }
            return shape.ToMesh("Tyre");
        }

        static Mesh Rim()
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Disc(shape, side, side * 0.103f, 0.255f, 0.215f, 24);
                Disc(shape, side, side * 0.106f, 0.06f, 0f, 12);
                for (int i = 0; i < 5; i++)
                {
                    Quaternion turn = Quaternion.Euler(i * 72f, 0f, 0f);
                    float x = side * 0.105f;
                    shape.Quad(turn * new Vector3(x, 0.03f, -0.036f), turn * new Vector3(x, 0.23f, -0.024f), turn * new Vector3(x, 0.23f, 0.024f), turn * new Vector3(x, 0.03f, 0.036f), Vector3.right * side);
                }
            }
            return shape.ToMesh("Rim");
        }

        static void Disc(SolidShape shape, int side, float x, float outer, float inner, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = Way(i), b = Way(i + 1), hub = Vector3.right * x;
                if (inner > 0f) shape.Quad(hub + a * inner, hub + a * outer, hub + b * outer, hub + b * inner, Vector3.right * side);
                else shape.Triangle(hub, hub + a * outer, hub + b * outer, Vector3.right * side);
            }
            Vector3 Way(int i) { float angle = i * Mathf.PI * 2f / steps; return new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)); }
        }

        static Renderer Part(Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static Material Load(string name, Color colour, float smoothness, Color? light = null)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            if (light is Color shine)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission;
                material.SetColor("_EmissionColor", shine);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GlowMaterial()
        {
            const string path = Materials + "BrakeGlow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("LilYpsi/Glow")), path);
            material.SetColor("_Color", new Color(0.75f, 0.05f, 0.03f));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
