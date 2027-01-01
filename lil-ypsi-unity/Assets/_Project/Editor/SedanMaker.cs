using System.Linq;
using LilYpsi.Vehicles;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Rebuild The Sedan. Puts a real 3D model on the car: the player's old Midwest beater, or the
    /// cruiser of the police. The models are in Assets/Models/Vehicles; CarModel makes them fit and CarPainter paints
    /// them. Only looks: the wheel positions, springs, weight and collision box stay as they are.
    /// </summary>
    public static class SedanMaker
    {
        const string PrefabPath = "Assets/_Project/Prefabs/TestCar.prefab", MeshFolder = "Assets/_Project/Data/Cars/";
        const string Materials = "Assets/_Project/Materials/", Tyre = "CarTyre";

        /// <summary>One car: its model, its paint and how shiny that is.</summary>
        internal class Style
        {
            public string name;
            public CarModel.Source model;
            public CarPainter.Brush brush;
            public float coat;
            public Color rim;
            /// <summary>Somebody can be seen in it, so it needs room for legs.</summary>
            public bool driven;
        }

        internal static readonly Style Beater = new()
        {
            name = "Sedan", driven = true, brush = CarPainter.Beater, coat = 0.35f, rim = new Color(0.17f, 0.165f, 0.16f),
            model = new CarModel.Source
            {
                file = "1980s-sedan", frontWheel = 1.3804f, backWheel = -1.2695f, wheelHeight = 0.30f, wheelRadius = 0.30f, arch = 0.36f,
                wide = 1.045f, high = 1.04f, frontEnd = 2.245f, backEnd = 2.355f, end = 2.17f,
                isPaint = c => c.b > c.r + 0.12f && c.g > 0.5f, // sky blue
            },
        };

        internal static readonly Style Cruiser = new()
        {
            name = "Cruiser", brush = CarPainter.Cruiser, coat = 0.9f, rim = new Color(0.10f, 0.10f, 0.105f),
            model = new CarModel.Source
            {
                file = "1990s-police-car", frontWheel = 1.4702f, backWheel = -1.4898f, wheelHeight = 0.34f, wheelRadius = 0.34f, arch = 0.405f,
                high = 0.98f, frontEnd = 2.55f, backEnd = 2.53f, end = 2.21f,
                isPaint = c => c.g > 0.86f && c.b > 0.84f && c.r > 0.87f || c.b > c.r + 0.12f && c.g > 0.5f && c.r < 0.7f, // white and sky blue
            },
        };

        [MenuItem("Lil Ypsi/Rebuild The Sedan")]
        public static void Rebuild()
        {
            GameObject car = PrefabUtility.LoadPrefabContents(PrefabPath);
            Dress(car, Beater);
            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
            PrefabUtility.UnloadPrefabContents(car);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Gives a car a new body, lamps and wheels. The model comes back for whoever wants to add more.</summary>
        internal static (Transform body, CarModel model) Dress(GameObject car, Style style)
        {
            var model = new CarModel(style.model);
            CarPainter.Paint(model, style.model, style.name + "Paint", style.brush);
            Mesh paint = model.ToMesh("Paint", "Paint"), inside = model.ToMesh("Inside", "Inside"), chrome = model.ToMesh("Chrome", "Chrome"), glass = model.ToMesh("Glass", "Glass"), heads = model.ToMesh("Headlights", "Headlights"), tails = model.ToMesh("Taillights", "Taillights");
            if (style.driven) CabinMaker.Open(inside, paint);
            Mesh glow = Glow("Brake glow", tails.bounds, Vector3.back), headGlow = Glow("Headlight glow", heads.bounds, Vector3.forward), shade = Shade();
            Mesh tyre = model.ToMesh("Tyre", "Tyre"), rim = model.ToMesh("Rim", "Rim1", "Rim2", "Rim3");
            MapFiles.SaveMeshes(new[] { paint, inside, chrome, glass, heads, tails, glow, headGlow, shade, tyre, rim }, MeshFolder + style.name + "Meshes.asset");

            foreach (string old in new[] { "Body", "Cabin", "Sedan" })
                if (car.transform.Find(old) is Transform t) Object.DestroyImmediate(t.gameObject);
            var sedan = new GameObject("Sedan").transform;
            sedan.SetParent(car.transform, false);
            Part(sedan, paint, Pictured(style.name + "Body", style.name + "Paint", style.coat, 1f));
            Part(sedan, inside, Pictured(style.name + "Inside", style.name + "Paint", 0f, 1f));
            if (chrome.vertexCount > 0) Part(sedan, chrome, Load("CarChrome", new Color(0.44f, 0.44f, 0.43f), 0.70f, metal: 0.95f));
            Renderer panes = Part(sedan, glass, Glass());
            panes.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

            Material rubber = Rubber(), rimLook = Load(style.name + "Rim", style.rim, 0.5f, metal: 0.65f);
            foreach (string wheel in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" })
            {
                Transform hub = car.transform.Find(wheel);
                foreach (Transform child in hub.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                bool right = hub.localPosition.x > 0f;
                foreach ((Mesh mesh, Material look) in new[] { (tyre, rubber), (rim, rimLook) }) // the model's wheel is a left one
                    Part(hub, mesh, look).transform.SetLocalPositionAndRotation(new Vector3(right ? -0.07f : 0.07f, 0f, 0f), Quaternion.Euler(0f, right ? 180f : 0f, 0f)); // tucked under the body
            }

            CarLights lights = car.TryGetComponent(out CarLights found) ? found : car.AddComponent<CarLights>();
            var fields = new SerializedObject(lights);
            foreach ((string field, Object value) in new (string, Object)[] { ("tailLights", tail), ("dim", dim), ("running", running), ("bright", bright), ("glow", shine.gameObject), ("headLights", head), ("headOff", headOff), ("headOn", headOn), ("headGlow", headShine.gameObject), ("beam", beam), ("tail", back) })
                fields.FindProperty(field).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
            shine.gameObject.SetActive(false);
            headShine.gameObject.SetActive(false);
            Bounds all = paint.bounds;
            Debug.Log($"[Car] {style.name}: " + string.Join(", ", new[] { paint, inside, chrome, glass, heads, tails, tyre, rim }.Select(m => $"{m.name} {m.triangles.Length / 3}")) + $" triangles, paint from {all.min} to {all.max}");
            return (sedan, model);
        }

        internal static CityLight Light(Transform parent, string name, Vector3 at, Quaternion way, Color colour, float reach, float beam)
        {
            var light = new GameObject(name).AddComponent<CityLight>();
            light.transform.SetParent(parent, false);
            light.transform.SetLocalPositionAndRotation(at, way);
            (light.Colour, light.Strength, light.Reach, light.Beam) = (colour, 0f, reach, beam);
            return light;
        }

        // Two soft spots of light, just in front of the lamps.
        static Mesh Glow(string name, Bounds lamps, Vector3 way)
        {
            var shape = new SolidShape();
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 centre = new(side * lamps.max.x * 0.8f, lamps.center.y, way.z * (Mathf.Abs(lamps.center.z) + lamps.extents.z + 0.07f)), x = Vector3.right * 0.52f, y = Vector3.up * 0.34f;
                shape.Quad(centre - x - y, centre - x + y, centre + x + y, centre + x - y, way, new Rect(0f, 0f, 1f, 1f));
            }
            return shape.ToMesh(name);
        }

        static Mesh Shade()
        {
            var shape = new SolidShape();
            const float x = 1.32f, z = 2.62f;
            shape.Quad(new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z), Vector3.up, new Rect(0f, 0f, 1f, 1f));
            return shape.ToMesh("Contact shade");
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

        // Paint with a picture and a relief: colour, rust and shine come from there.
        static Material Pictured(string name, string picture, float coat, float bump)
        {
            Material material = Load(name, Color.white, 0.5f, coat: coat);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Materials + picture + ".png"));
            material.SetTexture("_ReliefMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Materials + picture + "Relief.png"));
            material.SetFloat("_Bump", bump);
            material.SetFloat("_Relief", 1f);
            material.EnableKeyword("_RELIEF");
            return material;
        }

        // Dark tinted, but the seats show through.
        static Material Glass()
        {
            Material material = Load("CarGlass", new Color(0.012f, 0.015f, 0.018f), 0.95f);
            material.SetFloat("_Solid", 0.70f);
            material.SetFloat("_Behind", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_Depth", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return material;
        }

        static Material Rubber()
        {
            const string from = "Assets/Models/Vehicles/Textures/1980s-sedan_tire_";
            Color[] bumps = CarModel.Read("1980s-sedan_tire_normal").GetPixels();
            var relief = new Texture2D(64, 256, TextureFormat.RGBA32, false);
            relief.SetPixels(bumps.Select(b => new Color(1f - b.r, 1f - b.g, 0.2f, 0.25f)).ToArray());
            System.IO.File.WriteAllBytes(Materials + Tyre + "Relief.png", relief.EncodeToPNG());
            System.IO.File.Copy(from + "color.png", Materials + Tyre + ".png", true);
            ReliefPicture.Import(Materials + Tyre + ".png", 256, true, false);
            ReliefPicture.Import(Materials + Tyre + "Relief.png", 256, true, true);
            Material material = Pictured("Rubber", Tyre, 0f, 1f);
            material.SetColor("_BaseColor", new Color(0.62f, 0.60f, 0.58f));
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
