using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.People;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>Builds hard things out of curved sheets and tubes. Every point has a colour and, in alpha, how smooth it is.</summary>
    class GearShape
    {
        readonly List<Vector3> at = new(), ups = new();
        readonly List<Color> colours = new();
        readonly List<Vector2> uvs = new();
        readonly List<List<int>> parts = new() { new() };
        /// <summary>The material that everything added from now on gets.</summary>
        public int part;
        /// <summary>Everything added from now on keeps its own colour, whatever the colour of the hat.</summary>
        public bool ownColour;
        public Matrix4x4 place = Matrix4x4.identity;
        public int Points => at.Count;
        public IReadOnlyList<Vector3> At => at;

        public static Color Paint(string hex, float smooth) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); c = c.linear; c.a = smooth; return c; }

        void Point(Vector3 p, Vector3 up, Vector2 uv, Color c)
        {
            at.Add(place.MultiplyPoint3x4(p));
            ups.Add(place.inverse.transpose.MultiplyVector(up / Mathf.Max(up.magnitude, 1e-20f)).normalized); // Unity calls very short ones zero
            uvs.Add(new Vector2(Mathf.Repeat(uv.x, 1f) + (ownColour ? 2f : 0f), uv.y));
            colours.Add(c);
        }

        List<int> Part { get { while (parts.Count <= part) parts.Add(new()); return parts[part]; } }

        /// <summary>A curved sheet. f gives the place for two numbers from 0 to 1, colour the paint. flip turns it inside out.</summary>
        public void Sheet(int across, int along, Func<float, float, Vector3> f, Func<float, float, Color> colour, bool flip = false)
        {
            int v = at.Count;
            const float e = 0.002f;
            for (int j = 0; j <= along; j++)
                for (int i = 0; i <= across; i++)
                {
                    float a = (float)i / across, b = (float)j / along;
                    Vector3 x = f(a + e, b) - f(a - e, b), y = f(a, Mathf.Min(b + e, 1f)) - f(a, Mathf.Max(b - e, 0f)), up = Vector3.Cross(y, x);
                    if (up.sqrMagnitude < 1e-16f) up = Vector3.Cross(f(a, Mathf.Clamp(b + 0.02f, 0f, 1f)) - f(a, Mathf.Clamp(b - 0.02f, 0f, 1f)), f(a + 0.02f, Mathf.Clamp(b, 0.02f, 0.98f)) - f(a - 0.02f, Mathf.Clamp(b, 0.02f, 0.98f)));
                    Point(f(a, b), flip ? -up : up, new Vector2(a * 0.999f, b), colour(a, b));
                }
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int k = v + j * (across + 1) + i, n = k + across + 1;
                    Part.AddRange(flip ? new[] { k, k + 1, n + 1, k, n + 1, n } : new[] { k, n + 1, k + 1, k, n, n + 1 });
                }
        }

        /// <summary>A soft-cornered box, from ball (round = 1) to brick (near 0). Not closer to the eye than its points.</summary>
        public void Pillow(Vector3 centre, Vector3 half, float round, int around, int high, Func<Vector3, Color> colour)
        {
            static float Pow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);
            Vector3 F(float a, float b)
            {
                float t = a * Mathf.PI * 2f, p = (b - 0.5f) * Mathf.PI;
                return new Vector3(Pow(Mathf.Cos(p), round) * Pow(Mathf.Cos(t), round), Pow(Mathf.Sin(p), round), Pow(Mathf.Cos(p), round) * Pow(Mathf.Sin(t), round));
            }
            Sheet(around, high, (a, b) => centre + Vector3.Scale(F(a, b), half), (a, b) => colour(F(a, b)), true);
        }

        /// <summary>A round tube along points.</summary>
        public void Tube(IReadOnlyList<Vector3> path, float radius, int sides, Color colour, bool closed = false)
        {
            int n = path.Count, v = at.Count;
            Vector3 side = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 way = (path[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)] - path[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)]).normalized;
                side = i == 0 ? Vector3.Cross(way, Mathf.Abs(way.y) > 0.8f ? Vector3.right : Vector3.up).normalized : Vector3.ProjectOnPlane(side, way).normalized;
                Vector3 other = Vector3.Cross(way, side);
                for (int s = 0; s <= sides; s++)
                {
                    float t = s * Mathf.PI * 2f / sides;
                    Vector3 up = side * Mathf.Cos(t) + other * Mathf.Sin(t);
                    Point(path[i] + up * radius, up, new Vector2((float)s / sides * 0.999f, i * 0.03f), colour);
                }
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
                for (int s = 0; s < sides; s++)
                {
                    int k = v + i * (sides + 1) + s, m = v + (i + 1) % n * (sides + 1) + s;
                    Part.AddRange(new[] { k, k + 1, m + 1, k, m + 1, m });
                }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(at);
            mesh.SetNormals(ups);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Menu: Lil Ypsi > Characters > 2 Make The Accessories. Models the hats, shades and bags, all our own, and saves them
    /// with their materials in Resources/Gear. FitMaker then works out where they go on every character.
    /// </summary>
    public static class GearMaker
    {
        const string SetPath = "Assets/_Project/Resources/Gear.asset", Paints = "Assets/_Project/Materials/Gear/";

        /// <summary>The head the hats are made for: half as wide, half as deep and as high over the edge of the hat, in metres.</summary>
        public static readonly Vector3 HatHead = new(0.080f, 0.110f, 0.098f);
        /// <summary>From the middle of the nose to a temple of the shades.</summary>
        public const float ShadesHalf = 0.071f;

        [MenuItem("Lil Ypsi/Characters/2 Make The Accessories")]
        public static void Make()
        {
            System.IO.Directory.CreateDirectory(Paints);
            AssetDatabase.Refresh();
            Material hat = Paint("HatCloth", weave: 0.55f, twoSided: true), cloth = Paint("BagCloth", weave: 0.6f), strap = Paint("Strap", weave: 0.5f), plastic = Paint("ShadesFrame"), dark = Paint("DarkLens", solid: 0.93f, twoSided: true), tint = Paint("TintedLens", solid: 0.62f, twoSided: true);
            Material gold = Paint("Gold", metal: 1f, colour: new Color(1f, 0.76f, 0.33f)), silver = Paint("Silver", metal: 1f, colour: new Color(0.88f, 0.89f, 0.91f));

            var set = AssetDatabase.LoadAssetAtPath<GearSet>(SetPath);
            if (set == null) { set = ScriptableObject.CreateInstance<GearSet>(); AssetDatabase.CreateAsset(set, SetPath); }
            foreach (Mesh old in AssetDatabase.LoadAllAssetsAtPath(SetPath).OfType<Mesh>()) Object.DestroyImmediate(old, true);
            var none = new GearSet.Piece { materials = Array.Empty<Material>() };
            set.hats = new[] { none, Piece(Cap(), "Fitted Cap", hat), Piece(Skully(), "Skully", hat) };
            set.shades = new[] { none, Piece(DarkShades(), "Dark Shades", plastic, dark), Piece(Rimless(), "Rimless Tinted", gold, tint) };
            set.bags = new[] { none, Piece(Backpack(), "Street Backpack", cloth, silver), Piece(Duffel(), "Duffel Bag", cloth, silver) };
            set.chains = new[] { gold, silver };
            set.strap = strap;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log("[Gear] " + string.Join(", ", set.hats.Concat(set.shades).Concat(set.bags).Where(p => p.mesh != null).Select(p => $"{p.mesh.name} {p.mesh.triangles.Length / 3}")) + " triangles");

            GearSet.Piece Piece(GearShape shape, string name, params Material[] materials)
            {
                Mesh mesh = shape.ToMesh(name);
                AssetDatabase.AddObjectToAsset(mesh, set);
                return new GearSet.Piece { mesh = mesh, materials = materials };
            }
        }

        static Material Paint(string name, float weave = 0f, float metal = 0f, float solid = 1f, bool twoSided = false, Color? colour = null)
        {
            string path = Paints + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) AssetDatabase.CreateAsset(m = new Material(FitMaker.FitShader), path);
            m.shader = FitMaker.FitShader;
            m.EnableKeyword("_GEAR");
            m.SetFloat("_Gear", 1f);
            m.SetFloat("_Weave", weave);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Solid", solid);
            m.SetFloat("_Cull", (float)(twoSided ? CullMode.Off : CullMode.Back));
            m.SetColor("_GearColour", colour ?? Color.white);
            m.SetFloat("_Behind", solid < 1f ? (float)BlendMode.OneMinusSrcAlpha : 0f);
            m.SetFloat("_Depth", solid < 1f ? 0f : 1f);
            m.renderQueue = solid < 1f ? (int)RenderQueue.Transparent : -1;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- Hats. The edge of the head opening is at height 0, the face looks along z ----

        // 0 in front, going round over the left. Half a superellipse from the edge to the top.
        static Vector3 Crown(float a, float t, float wide, float high, float boxy, float front)
        {
            float w = a * Mathf.PI * 2f, r = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, boxy)), 1f / 2.1f), ahead = Mathf.Max(0f, Mathf.Cos(w));
            return new Vector3(Mathf.Sin(w) * (HatHead.x + wide) * r, high * t * (1f + front * ahead * (1f - t) * 1.2f), Mathf.Cos(w) * (HatHead.y + wide) * r);
        }

        static GearShape Cap()
        {
            var s = new GearShape();
            Color cloth = GearShape.Paint("FFFFFF", 0.16f), thread = GearShape.Paint("8C8C8C", 0.16f), patch = GearShape.Paint("E6DFCF", 0.25f);
            const float high = 0.118f;
            // Six panels, with a seam between them.
            float Seam(float a) { float d = Mathf.Abs(Mathf.Repeat(a * 6f + 0.5f, 1f) - 0.5f) / 6f; return Mathf.Exp(-d * d / 0.000012f); }
            Vector3 Shell(float a, float t)
            {
                float k = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
                Vector3 p = Crown(a, k, 0.004f, high, 2.9f, 0.10f);
                return p - new Vector3(p.x, 0f, p.z) * (0.012f * Seam(a) * (1f - t));
            }
            s.Sheet(96, 16, Shell, (a, t) => Color.Lerp(cloth, thread, Mathf.Max(Seam(a) * 0.75f, t < 0.03f ? 0.3f : 0f)));
            s.Pillow(new Vector3(0f, high + 0.001f, 0f), new Vector3(0.0075f, 0.0045f, 0.0075f), 1f, 12, 6, _ => cloth);

            // The brim: long in front, gone at the temples, bent down a little at the sides.
            const float Reach = 0.20f, Long = 0.070f;
            Vector3 Brim(float a, float r, float lift)
            {
                float u = a * 2f - 1f, turn = u * Reach;
                Vector3 edge = Crown(Mathf.Repeat(-turn, 1f), 0f, 0.003f, high, 2.9f, 0f), way = Vector3.Lerp(new Vector3(edge.x, 0f, edge.z).normalized, Vector3.forward, 0.72f).normalized;
                float far = Long * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(u), 3.2f)), 0.55f) * r;
                Vector3 p = edge + way * far;
                return p + Vector3.up * (lift + 0.002f - 0.24f * (p.z - edge.z) - 2.1f * p.x * p.x * r);
            }
            Color Stitch(float a, float r) => Color.Lerp(cloth, thread, Mathf.Abs(Mathf.Repeat(r * 6f, 1f) - 0.5f) < 0.07f ? 0.55f : 0f);
            s.Sheet(36, 24, (a, r) => Brim(a, r, 0.0016f), Stitch);
            s.Sheet(36, 8, (a, r) => Brim(a, r, -0.0016f), (_, _) => thread, true);
            s.Sheet(36, 1, (a, r) => Brim(a, 1f, 0.0016f - 0.0032f * r), (_, _) => cloth);

            // A stitched Y in front, for Ypsi. Our own letter.
            s.ownColour = true;
            void Bar(Vector2 from, Vector2 to, float half)
            {
                Vector2 way = (to - from).normalized, side = new(-way.y, way.x);
                Vector3 On(float a, float b)
                {
                    Vector2 p = Vector2.Lerp(from, to, b) + side * ((a - 0.5f) * 2f * half);
                    float t = p.y / high, turn = Mathf.Asin(Mathf.Clamp(p.x / (HatHead.x + 0.004f), -1f, 1f)) / (Mathf.PI * 2f);
                    Vector3 q = Shell(turn, Mathf.Asin(Mathf.Clamp01(t)) / (Mathf.PI * 0.5f));
                    float raised = 0.0030f * Mathf.Min(1f, Mathf.Min(a, 1f - a) * 8f + 0.25f);
                    return q + new Vector3(q.x, 0.03f, q.z).normalized * raised;
                }
                s.Sheet(8, 10, On, (_, _) => patch);
                s.Sheet(8, 10, On, (_, _) => patch, true);
            }
            Bar(new(0f, 0.022f), new(0f, 0.046f), 0.0052f);
            Bar(new(0.0012f, 0.042f), new(-0.0165f, 0.068f), 0.0052f);
            Bar(new(-0.0012f, 0.042f), new(0.0165f, 0.068f), 0.0052f);
            return s;
        }

        static GearShape Skully()
        {
            var s = new GearShape();
            Color wool = GearShape.Paint("FFFFFF", 0.06f), deep = GearShape.Paint("9A9A9A", 0.05f);
            const float high = 0.122f;
            const int ribs = 56;
            float Rib(float a) => Mathf.Cos(a * Mathf.PI * 2f * ribs);
            Color Knit(float a, float b) => Color.Lerp(deep, wool, Rib(a) * 0.5f + 0.5f);
            s.Sheet(ribs * 2, 16, (a, t) =>
            {
                Vector3 p = Crown(a, Mathf.Sin(t * Mathf.PI * 0.5f), 0.005f, high, 2.3f, -0.05f);
                return p + new Vector3(p.x, 0f, p.z) * (0.010f * Rib(a) * (1f - t)) + Vector3.back * (0.012f * t * t);
            }, Knit);
            // The folded edge.
            s.Sheet(ribs * 2, 10, (a, t) =>
            {
                float w = t * Mathf.PI, y = Mathf.Lerp(-0.006f, 0.043f, t), fat = 0.0055f + 0.0045f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(w)), 0.45f);
                Vector3 p = Crown(a, Mathf.Clamp01(y / high), fat, high, 2.3f, 0f);
                p.y = y;
                return p + new Vector3(p.x, 0f, p.z) * (0.014f * Rib(a) * Mathf.Sin(w));
            }, Knit);
            return s;
        }

        // ---- Shades. 0 is the bridge of the nose ----

        static float Wrap(float x) => -4.6f * x * x;

        static Vector3 Lens(float side, float w, float r, float halfWide, float halfHigh, float middle, float square)
        {
            static float Pow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);
            float x = Pow(Mathf.Cos(w), square) * halfWide * r, y = Pow(Mathf.Sin(w), square) * halfHigh * r;
            x -= y * 0.10f; // a little narrower below
            x = side * (middle + x);
            return new Vector3(x, y - 0.002f, Wrap(x));
        }

        static void Temples(GearShape s, Color colour, float thick, float high)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                // Straight back, and then down behind the ear.
                Vector3 Arm(float t) => new(side * (ShadesHalf + 0.0015f - 0.002f * t), 0.009f - 0.020f * Mathf.Pow(Mathf.Max(0f, t - 0.72f) / 0.28f, 1.6f), Wrap(ShadesHalf) - 0.108f * t);
                s.Sheet(8, 14, (a, t) =>
                {
                    float w = a * Mathf.PI * 2f, h = high * (1f - 0.35f * t);
                    Vector2 c = new(Mathf.Clamp(Mathf.Cos(w) * 1.5f, -1f, 1f), Mathf.Clamp(Mathf.Sin(w) * 1.5f, -1f, 1f));
                    return Arm(t) + new Vector3(c.x * thick, c.y * h, 0f);
                }, (_, _) => colour);
                s.Pillow(Arm(0f) + new Vector3(-side * 0.002f, 0f, 0.001f), new Vector3(0.0038f, high * 1.1f, 0.0028f), 0.4f, 12, 6, _ => colour);
            }
        }

        static GearShape DarkShades()
        {
            var s = new GearShape();
            Color black = GearShape.Paint("0C0C0E", 0.72f), glass = GearShape.Paint("060708", 0.93f);
            const float middle = 0.0335f, wide = 0.0295f, high = 0.0188f, square = 0.60f;
            foreach (float side in new[] { -1f, 1f })
            {
                s.part = 0;
                s.Tube(Enumerable.Range(0, 32).Select(i => Lens(side, i * Mathf.PI * 2f / 32f, 1f, wide, high, middle, square)).ToArray(), 0.0024f, 6, black, true);
                s.part = 1;
                s.Sheet(32, 4, (a, b) => Lens(side, a * Mathf.PI * 2f, b * 0.99f, wide, high, middle, square) + Vector3.forward * (0.0016f * (1f - b * b)), (_, _) => glass, side < 0f);
            }
            s.part = 0;
            s.Tube(Enumerable.Range(0, 7).Select(i => { float x = (i / 6f - 0.5f) * 0.013f; return new Vector3(x, 0.006f - 60f * x * x, 0.0012f); }).ToArray(), 0.0026f, 6, black);
            Temples(s, black, 0.0016f, 0.0050f);
            return s;
        }

        static GearShape Rimless()
        {
            var s = new GearShape();
            Color metal = GearShape.Paint("FFFFFF", 0.78f);
            const float middle = 0.0330f, wide = 0.0290f, high = 0.0190f, square = 0.62f;
            s.part = 1;
            foreach (float side in new[] { -1f, 1f })
                s.Sheet(32, 4, (a, b) => Lens(side, a * Mathf.PI * 2f, b, wide, high, middle, square) + Vector3.forward * (0.0016f * (1f - b * b)),
                    (a, b) => Color.Lerp(GearShape.Paint("4A2A12", 0.94f), GearShape.Paint("1E120A", 0.94f), 0.5f + 0.5f * b * Mathf.Sin(a * Mathf.PI * 2f)), side < 0f);
            s.part = 0;
            s.Tube(Enumerable.Range(0, 7).Select(i => { float x = (i / 6f - 0.5f) * 0.016f; return new Vector3(x, 0.005f - 40f * x * x, 0.0014f); }).ToArray(), 0.0011f, 6, metal);
            Temples(s, metal, 0.0009f, 0.0014f);
            return s;
        }

        // ---- Bags. The side that lies on the back is at z = 0, the bag goes behind it ----

        static GearShape Backpack()
        {
            var s = new GearShape();
            Color cloth = GearShape.Paint("26282C", 0.14f), darker = GearShape.Paint("141518", 0.18f), panel = GearShape.Paint("3A3D42", 0.14f), zip = GearShape.Paint("0B0B0C", 0.4f);
            s.Pillow(new(0f, 0f, -0.075f), new(0.145f, 0.215f, 0.075f), 0.42f, 40, 24, p => Mathf.Abs(p.z + 0.30f) < 0.045f && p.y > -0.4f ? zip : p.y < -0.72f ? darker : cloth);
            s.Pillow(new(0f, -0.070f, -0.150f), new(0.112f, 0.105f, 0.032f), 0.40f, 32, 18, p => Mathf.Abs(p.y - 0.62f) < 0.05f ? zip : panel);
            s.Pillow(new(0f, 0.095f, -0.145f), new(0.095f, 0.045f, 0.018f), 0.42f, 28, 12, p => Mathf.Abs(p.y - 0.45f) < 0.09f ? zip : cloth);
            foreach (float side in new[] { -1f, 1f }) s.Pillow(new(side * 0.146f, -0.105f, -0.070f), new(0.020f, 0.085f, 0.048f), 0.5f, 20, 12, p => p.y > 0.75f ? zip : darker);
            s.Tube(Enumerable.Range(0, 9).Select(i => { float w = i / 8f * Mathf.PI; return new Vector3(Mathf.Cos(w) * 0.036f, 0.205f + Mathf.Sin(w) * 0.032f, -0.030f); }).ToArray(), 0.0055f, 6, darker);
            s.part = 1;
            Color steel = GearShape.Paint("FFFFFF", 0.6f);
            s.Pillow(new(0.060f, 0.052f, -0.162f), new(0.0035f, 0.012f, 0.0025f), 0.5f, 10, 6, _ => steel);
            s.Pillow(new(-0.070f, -0.022f, -0.181f), new(0.0035f, 0.012f, 0.0025f), 0.5f, 10, 6, _ => steel);
            return s;
        }

        static GearShape Duffel()
        {
            var s = new GearShape();
            Color cloth = GearShape.Paint("2F3529", 0.14f), band = GearShape.Paint("12130F", 0.2f), zip = GearShape.Paint("0B0B0C", 0.4f);
            const float r = 0.118f, half = 0.235f;
            s.Sheet(40, 26, (a, t) =>
            {
                float x = t * 2f - 1f, w = a * Mathf.PI * 2f, k = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x), 9f)), 0.5f) * (1f - 0.03f * Mathf.Cos(x * 9f));
                return new Vector3(x * half, Mathf.Sin(w) * r * k, -r * 0.94f + Mathf.Cos(w) * r * k * 0.94f);
            }, (a, t) => Mathf.Abs(Mathf.Abs(t * 2f - 1f) - 0.48f) < 0.075f || Mathf.Abs(t * 2f - 1f) > 0.93f ? band : Mathf.Abs(a - 0.25f) < 0.014f ? zip : cloth);
            foreach (float z in new[] { -0.085f, -0.138f })
                s.Tube(Enumerable.Range(0, 13).Select(i => { float w = i / 12f * Mathf.PI; return new Vector3(Mathf.Cos(w) * 0.108f, 0.090f + Mathf.Pow(Mathf.Sin(w), 0.7f) * 0.085f, z); }).ToArray(), 0.0058f, 6, band);
            s.part = 1;
            foreach (float side in new[] { -1f, 1f }) s.Pillow(new(side * 0.236f, 0.012f, -0.110f), new(0.006f, 0.016f, 0.016f), 0.6f, 12, 8, _ => GearShape.Paint("FFFFFF", 0.6f));
            return s;
        }
    }
}
