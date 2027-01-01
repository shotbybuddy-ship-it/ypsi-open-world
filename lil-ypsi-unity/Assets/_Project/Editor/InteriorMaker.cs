using System;
using System.Collections.Generic;
using System.IO;
using LilYpsi.Crime;
using LilYpsi.Streaming;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Build The House Interiors. Makes the insides of robbable houses out of boxes: lived-in rooms with old
    /// wood floors, stained walls and warm lamps. All of it is made up. It never touches the map: HouseVisits puts a room
    /// far below its house when somebody goes in. Run Build The Menus And Minimap afterwards when the number of houses changes.
    /// </summary>
    public static class InteriorMaker
    {
        const string Looks = "Assets/_Project/Materials/Indoor/", Folder = "Assets/_Project/Prefabs/Houses/", Meshes = "Assets/_Project/Data/HouseInteriors.asset";
        const float High = 2.7f, Thick = 0.14f, DoorWide = 1.15f, DoorHigh = 2.08f;
        static readonly string[] Names = { "Bungalow", "Flat", "FamilyHome" };
        static readonly Color lampLight = new(1f, 0.68f, 0.38f);

        public static HouseInside[] Load() => Array.ConvertAll(Names, n => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + n + ".prefab").GetComponent<HouseInside>());

        [MenuItem("Lil Ypsi/Build The House Interiors")]
        public static void Make()
        {
            Directory.CreateDirectory(Looks);
            Directory.CreateDirectory(Folder);
            PaintSurfaces();
            var meshes = new List<Mesh>();
            Builder[] houses = { Bungalow(), Flat(), FamilyHome() };
            foreach (Builder b in houses) meshes.AddRange(b.Finish());
            MapFiles.SaveMeshes(meshes, Meshes);
            for (int i = 0; i < houses.Length; i++)
            {
                PrefabUtility.SaveAsPrefabAsset(houses[i].root, Folder + Names[i] + ".prefab");
                Object.DestroyImmediate(houses[i].root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Interiors] {houses.Length} houses built");
        }

        /// <summary>The rooms, the cruiser with its siren, and everything in the scene that uses them.</summary>
        [MenuItem("Lil Ypsi/Rebuild Houses, Sirens And Menus")]
        public static void RebuildAll()
        {
            Make();
            SoundSetup.Run();
            CrimeMaker.RebuildCar();
            ScreenMaker.Build();
        }

        // ---- The three houses. x is right, z goes into the house, and the front door is at 0. ----

        // 8 x 10 m: the living room in front, the bedroom and the kitchen behind it.
        static Builder Bungalow()
        {
            var b = new Builder(Names[0], 8f, 10f, "WallSage", "FloorWood");
            b.Wall(new(-4f, 5.4f), new(4f, 5.4f), -2f, 2.2f);
            b.Wall(new(0.2f, 5.4f), new(0.2f, 10f));
            b.Floor("FloorTile", 0.27f, 5.47f, 4f, 10f);
            b.Floor("Carpet", -4f, 5.47f, 0.13f, 10f);
            // Living room
            b.Rug(new(-1.6f, 2.9f), new(2.6f, 1.9f), "ClothMaroon");
            b.Sofa(new(-3.4f, 2.9f), 90f, "ClothOlive");
            b.CoffeeTable(new(-1.75f, 2.9f), 90f);
            b.TvStand(new(-0.3f, 5.05f), 180f);
            b.Shelf(new(3.72f, 2.3f), -90f);
            b.FloorLamp(new(-3.55f, 4.75f));
            b.Armchair(new(3.35f, 3.75f), -100f, "ClothBrown");
            b.Window(new(-4f, 2.9f), 90f);
            b.Picture(new(3.99f, 4.2f), -90f, "ClothMaroon");
            // Bedroom
            b.Bed(new(-2.9f, 8.6f), 180f, "ClothNavy");
            b.Dresser(new(-0.25f, 7.6f), -90f);
            b.NightStand(new(-1.35f, 9.65f), 180f);
            b.Window(new(-4f, 7.4f), 90f);
            // Kitchen
            b.Kitchen(new(3.68f, 7.6f), -90f, 3.2f);
            b.Fridge(new(0.68f, 9.55f), 180f);
            b.Table(new(1.75f, 7.3f), 0f);
            b.Ceiling(new(0f, 2.7f), 2.1f);
            b.Ceiling(new(-1.9f, 7.7f), 1.7f);
            b.Ceiling(new(2f, 7.7f), 2f);
            b.Take(LootKind.Cash, new(1.75f, 0.77f, 7.2f), 0f, new(1.75f, 0f, 6.35f));
            b.Take(LootKind.Jewelry, new(-0.3f, 0.87f, 7.6f), -90f, new(-1.1f, 0f, 7.6f));
            b.Take(LootKind.Electronics, new(-1.75f, 0.45f, 2.9f), 90f, new(-1f, 0f, 2.9f));
            b.Take(LootKind.Safe, new(3.6f, 0f, 9.55f), 180f, new(3f, 0f, 8.95f));
            return b;
        }

        // 6 x 12 m: a narrow student flat, one room behind the other.
        static Builder Flat()
        {
            var b = new Builder(Names[1], 6f, 12f, "WallCream", "FloorWood");
            b.Wall(new(-3f, 4.6f), new(3f, 4.6f), 1.6f);
            b.Wall(new(-3f, 8f), new(3f, 8f), -1.3f);
            b.Floor("FloorTile", -3f, 4.67f, 3f, 7.93f);
            b.Floor("Carpet", -3f, 8.07f, 3f, 12f);
            // Living room
            b.Rug(new(-0.5f, 2.9f), new(2.2f, 2.2f), "ClothNavy");
            b.Sofa(new(-2.45f, 2.7f), 90f, "ClothBrown");
            b.TvStand(new(2.65f, 2.9f), -90f);
            b.CoffeeTable(new(-0.95f, 2.7f), 90f);
            b.FloorLamp(new(-2.6f, 4.2f));
            b.Window(new(-3f, 2.7f), 90f);
            b.Picture(new(-0.4f, 4.52f), 180f, "ClothOlive");
            // Kitchen
            b.Kitchen(new(-2.68f, 6.3f), 90f, 2.6f);
            b.Fridge(new(2.55f, 7.5f), -90f);
            b.Table(new(0.5f, 6.5f), 90f);
            // Bedroom
            b.Bed(new(1.9f, 10.6f), 180f, "ClothMaroon");
            b.Dresser(new(-2.7f, 10f), 90f);
            b.Desk(new(-1.6f, 11.6f), 180f);
            b.NightStand(new(0.45f, 11.65f), 180f);
            b.Window(new(3f, 9.2f), -90f);
            b.Picture(new(-2.99f, 8.7f), 90f, "ClothNavy");
            b.Ceiling(new(0f, 2.5f), 2f);
            b.Ceiling(new(0.3f, 6.3f), 1.9f);
            b.Ceiling(new(0f, 10f), 1.7f);
            b.Take(LootKind.Cash, new(-0.95f, 0.45f, 2.7f), 90f, new(-0.25f, 0f, 2.7f));
            b.Take(LootKind.Cash, new(0.5f, 0.77f, 6.5f), 0f, new(0.5f, 0f, 5.65f));
            b.Take(LootKind.Jewelry, new(-2.65f, 0.87f, 10f), 90f, new(-1.9f, 0f, 10f));
            b.Take(LootKind.Electronics, new(-1.6f, 0.76f, 11.55f), 180f, new(-1.6f, 0f, 10.8f));
            b.Take(LootKind.Safe, new(2.6f, 0f, 8.45f), 0f, new(1.9f, 0f, 8.9f));
            return b;
        }

        // 11 x 8.5 m: a wide living room with an open kitchen, and a big bedroom with a study corner.
        static Builder FamilyHome()
        {
            var b = new Builder(Names[2], 11f, 8.5f, "WallBlue", "FloorWood");
            b.Wall(new(1.9f, 0f), new(1.9f, 8.5f), 3.2f);
            b.Wall(new(-5.5f, 5f), new(-2.6f, 5f));
            b.Floor("Carpet", 1.97f, 0f, 5.5f, 8.5f);
            b.Floor("FloorTile", -5.5f, 5.07f, -1.2f, 8.5f);
            // Living room
            b.Rug(new(-2.9f, 2.5f), new(2.8f, 2f), "ClothOlive");
            b.Sofa(new(-2.9f, 0.62f), 0f, "ClothNavy");
            b.Armchair(new(-4.75f, 2.5f), 90f, "ClothMaroon");
            b.CoffeeTable(new(-2.9f, 2.4f), 0f);
            b.TvStand(new(-3.9f, 4.66f), 180f);
            b.Shelf(new(0.4f, 8.22f), 180f);
            b.FloorLamp(new(-5f, 0.55f));
            b.Window(new(-5.5f, 2.5f), 90f);
            b.Picture(new(1.82f, 5.3f), -90f, "ClothMaroon");
            // Kitchen
            b.Kitchen(new(-3.9f, 8.18f), 180f, 3f);
            b.Fridge(new(-5.05f, 5.55f), 90f);
            b.Table(new(-2.2f, 6.55f), 0f);
            // Bedroom
            b.Bed(new(4.35f, 4.4f), -90f, "ClothOlive");
            b.NightStand(new(5.2f, 5.75f), -90f);
            b.Dresser(new(3.6f, 8.2f), 180f);
            b.Desk(new(3.9f, 0.4f), 0f);
            b.Window(new(5.5f, 2f), -90f);
            b.Picture(new(3.7f, 8.49f), 180f, "ClothBrown", 1.75f);
            b.Ceiling(new(-2f, 2.4f), 2.1f);
            b.Ceiling(new(-2f, 6.6f), 2f);
            b.Ceiling(new(3.7f, 2.4f), 1.7f);
            b.Ceiling(new(3.7f, 6.4f), 1.6f);
            b.Take(LootKind.Cash, new(-2.2f, 0.77f, 6.5f), 0f, new(-1.3f, 0f, 6.5f));
            b.Take(LootKind.Electronics, new(-2.9f, 0.45f, 2.4f), 0f, new(-2.9f, 0f, 3.15f));
            b.Take(LootKind.Jewelry, new(3.6f, 0.87f, 8.15f), 180f, new(3.6f, 0f, 7.4f));
            b.Take(LootKind.Electronics, new(3.9f, 0.76f, 0.42f), 0f, new(3.9f, 0f, 1.2f));
            b.Take(LootKind.Safe, new(2.45f, 0f, 0.5f), 0f, new(2.7f, 0f, 1.25f));
            return b;
        }

        // ---- Building ----

        /// <summary>One house on its way: a mesh for each material, and a collider for everything that is in the way.</summary>
        class Builder
        {
            public readonly GameObject root;
            readonly HouseInside house;
            readonly Transform solid;
            readonly Dictionary<string, Surface> surfaces = new();
            readonly List<Mesh> made = new();
            readonly List<HouseInside.Spot> loot = new();
            readonly List<Transform> marks = new();
            readonly string wall;
            Matrix4x4 place = Matrix4x4.identity;
            Quaternion turn = Quaternion.identity;

            class Surface
            {
                public readonly List<Vector3> points = new(), normals = new();
                public readonly List<Vector2> uvs = new();
                public readonly List<int> faces = new();
            }

            public Builder(string name, float wide, float deep, string wall, string floor)
            {
                this.wall = wall;
                root = new GameObject(name) { layer = ChunkStreamer.Layer };
                house = root.AddComponent<HouseInside>();
                (house.size, house.start) = (new Vector2(wide, deep), new Vector3(0f, 0.05f, 1.75f));
                solid = new GameObject("Solid") { layer = ChunkStreamer.Layer }.transform;
                solid.SetParent(root.transform, false);
                Box(floor, new(0f, -0.1f, deep / 2f), new(wide + 0.6f, 0.2f, deep + 0.6f));
                Box("Ceiling", new(0f, High + 0.1f, deep / 2f), new(wide + 0.6f, 0.2f, deep + 0.6f));
                float h = Thick / 2f;
                Wall(new(-wide / 2f - h, 0f), new(-wide / 2f - h, deep));
                Wall(new(wide / 2f + h, 0f), new(wide / 2f + h, deep));
                Wall(new(-wide / 2f, deep + h), new(wide / 2f, deep + h));
                Wall(new(-wide / 2f, -h), new(wide / 2f, -h));
                // The front door, shut, with its frame, a lamp beside it and a mat.
                Box("WoodDark", new(0f, 1.03f, 0.02f), new(0.98f, 2.06f, 0.05f), false);
                foreach (float y in new[] { 0.55f, 1.45f }) foreach (float x in new[] { -0.22f, 0.22f }) Box("WoodLight", new(x, y, 0.047f), new(0.3f, 0.66f, 0.012f), false);
                Box("Brass", new(0.4f, 1f, 0.075f), new(0.05f, 0.05f, 0.07f), false);
                foreach (int s in new[] { -1, 1 }) Box("Trim", new(s * 0.55f, 1.06f, 0.02f), new(0.11f, 2.12f, 0.07f), false);
                Box("Trim", new(0f, 2.15f, 0.02f), new(1.21f, 0.11f, 0.07f), false);
                Box("ClothBrown", new(0f, 0.008f, 0.62f), new(0.95f, 0.016f, 0.55f), false);
                Box("LampOn", new(0f, 2.34f, 0.05f), new(0.34f, 0.13f, 0.06f), false); // shows the way out
                Lamp(new(0f, 2.1f, 0.5f), 0.5f, 4f);
            }

            // ---- Basics ----

            /// <summary>Where the next pieces stand: on the floor, turned so that forward is into the room.</summary>
            void At(Vector2 spot, float yaw)
            {
                turn = Quaternion.Euler(0f, yaw, 0f);
                place = Matrix4x4.TRS(new Vector3(spot.x, 0f, spot.y), turn, Vector3.one);
            }
            void Home() => (place, turn) = (Matrix4x4.identity, Quaternion.identity);

            void Box(string look, Vector3 middle, Vector3 size, bool blocks = true) => Box(look, middle, size, Quaternion.identity, blocks);

            void Box(string look, Vector3 middle, Vector3 size, Quaternion tilt, bool blocks = false)
            {
                Add(look, place * Matrix4x4.TRS(middle, tilt, Vector3.one), size);
                if (blocks) Block(middle, size);
            }

            void Block(Vector3 middle, Vector3 size)
            {
                var box = new GameObject("Box") { layer = ChunkStreamer.Layer }.AddComponent<BoxCollider>();
                box.transform.SetParent(solid, false);
                box.transform.SetLocalPositionAndRotation(place.MultiplyPoint3x4(middle), turn);
                box.size = size;
            }

            // Pictures are laid on in metres, so a floorboard is as wide on a table as on the floor.
            void Add(string look, Matrix4x4 at, Vector3 size)
            {
                if (!surfaces.TryGetValue(look, out Surface s)) surfaces[look] = s = new Surface();
                Put(s, at, size);
            }

            static void Put(Surface s, Matrix4x4 at, Vector3 size)
            {
                Vector3 h = size / 2f;
                foreach ((Vector3 n, Vector3 u, Vector3 v) in new[] { (Vector3.right, Vector3.forward, Vector3.up), (Vector3.up, Vector3.right, Vector3.forward), (Vector3.forward, Vector3.right, Vector3.up) })
                    foreach (int side in new[] { -1, 1 })
                    {
                        int first = s.points.Count;
                        foreach ((int a, int b) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                        {
                            Vector3 p = Vector3.Scale(n * side + u * a + v * b, h);
                            s.points.Add(at.MultiplyPoint3x4(p));
                            s.normals.Add(at.MultiplyVector(n * side).normalized);
                            s.uvs.Add(new Vector2(Vector3.Dot(p, u) + at.m03 * 0.37f, Vector3.Dot(p, v) + at.m23 * 0.37f));
                        }
                        bool flip = Vector3.Dot(Vector3.Cross(s.points[first + 1] - s.points[first], s.points[first + 2] - s.points[first]), s.normals[first]) < 0f;
                        s.faces.AddRange(flip ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                    }
            }

            Renderer Show(Transform parent, string name, string look, Surface s)
            {
                var mesh = new Mesh { name = root.name + " " + name };
                mesh.SetVertices(s.points);
                mesh.SetNormals(s.normals);
                mesh.SetUVs(0, s.uvs);
                mesh.SetTriangles(s.faces, 0);
                mesh.RecalculateBounds();
                made.Add(mesh);
                Renderer shown = SedanMaker.Part(parent, mesh, Look(look));
                shown.gameObject.layer = ChunkStreamer.Layer;
                shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // no sun in here
                return shown;
            }

            void Lamp(Vector3 at, float strength, float reach)
            {
                CityLight light = SedanMaker.Light(root.transform, "Lamp", at, Quaternion.identity, lampLight, reach, 0f);
                light.Strength = strength;
            }

            public IEnumerable<Mesh> Finish()
            {
                foreach (KeyValuePair<string, Surface> s in surfaces) Show(root.transform, s.Key, s.Key, s.Value);
                (house.loot, house.marks) = (loot.ToArray(), marks.ToArray());
                return made;
            }

            // ---- The rooms ----

            /// <summary>A wall, with open doorways at these places: x for a wall across the house, z for one that goes into it.</summary>
            public void Wall(Vector2 from, Vector2 to, params float[] doors)
            {
                Home();
                bool across = Mathf.Abs(to.x - from.x) > Mathf.Abs(to.y - from.y);
                float a = across ? from.x : from.y, end = across ? to.x : to.y, fixedAt = across ? from.y : from.x;
                Array.Sort(doors);
                foreach (float door in doors)
                {
                    Piece(a, door - DoorWide / 2f, 0f, High, Thick, wall);
                    Piece(door - DoorWide / 2f, door + DoorWide / 2f, DoorHigh, High, Thick, wall);
                    foreach (int s in new[] { -1, 1 }) Piece(door + s * DoorWide / 2f - 0.05f, door + s * DoorWide / 2f + 0.05f, 0f, DoorHigh + 0.05f, Thick + 0.05f, "Trim", false);
                    Piece(door - DoorWide / 2f, door + DoorWide / 2f, DoorHigh - 0.03f, DoorHigh + 0.07f, Thick + 0.05f, "Trim", false);
                    a = door + DoorWide / 2f;
                }
                Piece(a, end, 0f, High, Thick, wall);

                void Piece(float p, float q, float low, float top, float thick, string look, bool blocks = true)
                {
                    if (q - p < 0.01f) return;
                    Vector3 middle = across ? new((p + q) / 2f, (low + top) / 2f, fixedAt) : new(fixedAt, (low + top) / 2f, (p + q) / 2f);
                    Vector3 size = across ? new(q - p, top - low, thick) : new(thick, top - low, q - p);
                    Box(look, middle, size, blocks);
                    if (low > 0f || !blocks) return;
                    Vector3 wider = across ? new(0f, 0f, 0.035f) : new(0.035f, 0f, 0f);
                    Box("Trim", new(middle.x, 0.06f, middle.z), new Vector3(size.x, 0.12f, size.z) + wider, false); // skirting board
                }
            }

            public void Floor(string look, float x0, float z0, float x1, float z1)
            {
                Home();
                Box(look, new((x0 + x1) / 2f, 0.004f, (z0 + z1) / 2f), new(x1 - x0, 0.008f, z1 - z0), false);
            }

            public void Ceiling(Vector2 at, float strength)
            {
                At(at, 0f);
                Box("Brass", new(0f, High - 0.03f, 0f), new(0.16f, 0.06f, 0.16f), false);
                Box("LampOn", new(0f, High - 0.11f, 0f), new(0.32f, 0.1f, 0.32f), false);
                Box("LampOn", new(0f, High - 0.11f, 0f), new(0.32f, 0.1f, 0.32f), Quaternion.Euler(0f, 45f, 0f));
                Lamp(new(at.x, High - 0.55f, at.y), strength, 9f);
            }

            // ---- Furniture. Its back is to -z, so against a wall it faces the room. ----

            public void Rug(Vector2 at, Vector2 size, string cloth)
            {
                At(at, 0f);
                Box(cloth, new(0f, 0.012f, 0f), new(size.x, 0.024f, size.y), false);
                Box("ClothSand", new(0f, 0.014f, 0f), new(size.x - 0.3f, 0.024f, size.y - 0.3f), false);
                Box(cloth, new(0f, 0.016f, 0f), new(size.x - 0.42f, 0.024f, size.y - 0.42f), false);
            }

            public void Sofa(Vector2 at, float yaw, string cloth) => Seat(at, yaw, cloth, 2.05f, 2);
            public void Armchair(Vector2 at, float yaw, string cloth) => Seat(at, yaw, cloth, 1f, 1);

            void Seat(Vector2 at, float yaw, string cloth, float wide, int seats)
            {
                At(at, yaw);
                Box(cloth, new(0f, 0.2f, 0f), new(wide, 0.26f, 0.9f), false);
                Box(cloth, new(0f, 0.56f, -0.36f), new(wide - 0.3f, 0.6f, 0.2f), Quaternion.Euler(-7f, 0f, 0f));
                foreach (int s in new[] { -1, 1 }) Box(cloth, new(s * (wide / 2f - 0.09f), 0.38f, 0f), new(0.2f, 0.5f, 0.92f), false);
                float one = (wide - 0.38f) / seats;
                for (int i = 0; i < seats; i++)
                {
                    float x = (i - (seats - 1) / 2f) * one;
                    Box(cloth, new(x, 0.4f, 0.06f), new(one - 0.03f, 0.16f, 0.74f), Quaternion.Euler(-2f, i * 1.5f, 0f));
                }
                Box("ClothSand", new(wide / 2f - 0.42f, 0.62f, -0.12f), new(0.4f, 0.38f, 0.13f), Quaternion.Euler(-22f, 8f, 9f));
                foreach (int s in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) Box("WoodDark", new(s * (wide / 2f - 0.1f), 0.04f, f * 0.38f), new(0.06f, 0.09f, 0.06f), false);
                Block(new(0f, 0.45f, 0f), new(wide, 0.9f, 0.92f));
            }

            void Legs(string look, float wide, float deep, float high, float thick = 0.055f)
            {
                foreach (int s in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) Box(look, new(s * (wide / 2f - 0.06f), high / 2f, f * (deep / 2f - 0.06f)), new(thick, high, thick), false);
            }

            public void CoffeeTable(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, 0.42f, 0f), new(1.05f, 0.05f, 0.55f), false);
                Box("WoodDark", new(0f, 0.16f, 0f), new(0.95f, 0.03f, 0.46f), false);
                Legs("WoodDark", 1.05f, 0.55f, 0.4f);
                Box("Paper", new(0.36f, 0.455f, 0.12f), new(0.21f, 0.012f, 0.28f), Quaternion.Euler(0f, 17f, 0f));
                Box("ClothMaroon", new(0.34f, 0.187f, 0f), new(0.24f, 0.03f, 0.3f), Quaternion.Euler(0f, -9f, 0f));
                Box("Metal", new(-0.4f, 0.505f, -0.13f), new(0.065f, 0.12f, 0.065f), false);
                Block(new(0f, 0.22f, 0f), new(1.05f, 0.44f, 0.55f));
            }

            public void Table(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodLight", new(0f, 0.74f, 0f), new(1.15f, 0.05f, 0.75f), false);
                Legs("WoodLight", 1.15f, 0.75f, 0.72f, 0.06f);
                Box("Ceramic", new(0.33f, 0.775f, 0.12f), new(0.2f, 0.02f, 0.2f), false);
                Box("Ceramic", new(-0.4f, 0.81f, 0.2f), new(0.075f, 0.09f, 0.075f), false);
                Block(new(0f, 0.38f, 0f), new(1.15f, 0.77f, 0.75f));
                Chair(new(0.1f, 0.68f), 184f);
                Chair(new(-0.95f, 0.05f), 80f);

                void Chair(Vector2 spot, float face)
                {
                    Quaternion q = Quaternion.Euler(0f, face, 0f);
                    void Part(Vector3 m, Vector3 s) => Box("WoodLight", new Vector3(spot.x, 0f, spot.y) + q * m, s, q);
                    Part(new(0f, 0.45f, 0f), new(0.42f, 0.04f, 0.42f));
                    foreach (float y in new[] { 0.64f, 0.84f }) Part(new(0f, y, -0.19f), new(0.42f, 0.1f, 0.025f));
                    foreach (int s in new[] { -1, 1 }) { Part(new(s * 0.185f, 0.45f, -0.19f), new(0.04f, 0.9f, 0.04f)); Part(new(s * 0.185f, 0.22f, 0.18f), new(0.04f, 0.44f, 0.04f)); }
                    Block(new(spot.x, 0.45f, spot.y), new(0.4f, 0.9f, 0.4f));
                }
            }

            public void Desk(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, 0.73f, 0f), new(1.25f, 0.05f, 0.62f), false);
                Legs("WoodDark", 1.25f, 0.62f, 0.71f);
                Box("WoodDark", new(0.4f, 0.42f, 0f), new(0.38f, 0.58f, 0.54f), false);
                foreach (float y in new[] { 0.28f, 0.46f, 0.63f }) Box("Brass", new(0.4f, y, 0.28f), new(0.12f, 0.02f, 0.02f), false);
                Box("Paper", new(-0.45f, 0.765f, 0.05f), new(0.21f, 0.03f, 0.28f), Quaternion.Euler(0f, -12f, 0f));
                Block(new(0f, 0.38f, 0f), new(1.25f, 0.76f, 0.62f));
            }

            public void TvStand(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, 0.25f, 0f), new(1.5f, 0.42f, 0.42f), false);
                foreach (int s in new[] { -1, 1 }) Box("WoodLight", new(s * 0.37f, 0.25f, 0.215f), new(0.66f, 0.34f, 0.015f), false);
                Box("Plastic", new(0f, 0.49f, 0f), new(0.45f, 0.03f, 0.24f), false);
                Box("Plastic", new(0f, 0.86f, -0.02f), new(1.12f, 0.67f, 0.06f), false);
                Box("ScreenOn", new(0f, 0.86f, 0.013f), new(1.06f, 0.6f, 0.005f), false);
                Block(new(0f, 0.6f, 0f), new(1.5f, 1.2f, 0.44f));
                Vector3 glow = place.MultiplyPoint3x4(new(0f, 0.95f, 0.5f));
                CityLight light = SedanMaker.Light(root.transform, "TV", glow, Quaternion.identity, new Color(0.35f, 0.55f, 1f), 3.2f, 0f);
                light.Strength = 0.45f;
            }

            public void Shelf(Vector2 at, float yaw)
            {
                At(at, yaw);
                foreach (int s in new[] { -1, 1 }) Box("WoodDark", new(s * 0.52f, 0.95f, 0f), new(0.04f, 1.9f, 0.32f), false);
                Box("WoodDark", new(0f, 0.95f, -0.15f), new(1.04f, 1.9f, 0.02f), false);
                string[] cloths = { "ClothMaroon", "ClothNavy", "ClothOlive", "Paper", "ClothBrown" };
                for (int row = 0; row < 5; row++)
                {
                    float y = 0.06f + row * 0.45f;
                    Box("WoodDark", new(0f, y, 0f), new(1.04f, 0.04f, 0.32f), false);
                    if (row == 4) continue;
                    float x = -0.47f;
                    for (int i = 0; x < 0.3f - row * 0.08f; i++)
                    {
                        float wide = 0.035f + 0.03f * Noise.Random(row, i, 5), high = 0.22f + 0.1f * Noise.Random(row, i, 9);
                        Box(cloths[(int)(Noise.Random(row, i, 13) * 4.99f)], new(x + wide / 2f, y + 0.02f + high / 2f, -0.02f), new(wide - 0.003f, high, 0.2f), false);
                        x += wide;
                    }
                }
                Block(new(0f, 0.95f, 0f), new(1.08f, 1.9f, 0.34f));
            }

            public void FloorLamp(Vector2 at)
            {
                At(at, 0f);
                Box("Plastic", new(0f, 0.02f, 0f), new(0.28f, 0.04f, 0.28f), false);
                Box("Plastic", new(0f, 0.75f, 0f), new(0.03f, 1.46f, 0.03f), false);
                foreach (float a in new[] { 0f, 30f, 60f }) Box("LampShade", new(0f, 1.57f, 0f), new(0.33f, 0.28f, 0.33f), Quaternion.Euler(0f, a, 0f));
                Block(new(0f, 0.85f, 0f), new(0.25f, 1.7f, 0.25f));
                Lamp(new(at.x, 1.55f, at.y), 0.9f, 4.5f);
            }

            /// <summary>The head of the bed is at the back.</summary>
            public void Bed(Vector2 at, float yaw, string cloth)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, 0.18f, 0f), new(1.5f, 0.24f, 2.1f), false);
                Box("WoodDark", new(0f, 0.55f, -1.05f), new(1.56f, 1.1f, 0.07f), false);
                Box("Paper", new(0f, 0.4f, 0f), new(1.42f, 0.22f, 2f), false);
                Box(cloth, new(0f, 0.43f, 0.3f), new(1.5f, 0.22f, 1.44f), false);
                Box(cloth, new(0.1f, 0.56f, 0.05f), new(1.3f, 0.07f, 0.5f), Quaternion.Euler(3f, 7f, 0f));
                foreach (int s in new[] { -1, 1 }) Box("Paper", new(s * 0.36f, 0.57f, -0.72f), new(0.6f, 0.14f, 0.38f), Quaternion.Euler(-9f, s * 5f, 0f));
                Block(new(0f, 0.32f, 0f), new(1.52f, 0.64f, 2.16f));
            }

            public void NightStand(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, 0.28f, 0f), new(0.46f, 0.52f, 0.4f), false);
                Box("Brass", new(0f, 0.38f, 0.205f), new(0.1f, 0.02f, 0.02f), false);
                Box("Ceramic", new(0f, 0.63f, 0f), new(0.09f, 0.18f, 0.09f), false);
                foreach (float a in new[] { 0f, 45f }) Box("LampShade", new(0f, 0.81f, 0f), new(0.22f, 0.2f, 0.22f), Quaternion.Euler(0f, a, 0f));
                Block(new(0f, 0.28f, 0f), new(0.46f, 0.56f, 0.4f));
            }

            public void Dresser(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("WoodLight", new(0f, 0.44f, 0f), new(1.25f, 0.82f, 0.46f), false);
                Box("WoodDark", new(0f, 0.855f, 0f), new(1.3f, 0.03f, 0.5f), false);
                foreach (float y in new[] { 0.2f, 0.45f, 0.7f })
                    foreach (int s in new[] { -1, 1 })
                    {
                        Box("WoodDark", new(s * 0.305f, y, 0.232f), new(0.57f, 0.21f, 0.012f), false);
                        Box("Brass", new(s * 0.305f, y, 0.25f), new(0.11f, 0.022f, 0.025f), false);
                    }
                Box("WoodDark", new(0f, 1.42f, -0.215f), new(0.9f, 0.8f, 0.03f), false);
                Box("Mirror", new(0f, 1.42f, -0.196f), new(0.8f, 0.7f, 0.01f), false);
                Block(new(0f, 0.435f, 0f), new(1.3f, 0.87f, 0.5f));
            }

            /// <summary>Counter with sink and stove, and cupboards on the wall over it.</summary>
            public void Kitchen(Vector2 at, float yaw, float wide)
            {
                At(at, yaw);
                Box("Cupboard", new(0f, 0.47f, 0f), new(wide, 0.78f, 0.58f), false);
                Box("Plastic", new(0f, 0.05f, -0.03f), new(wide, 0.1f, 0.5f), false);
                Box("Counter", new(0f, 0.885f, 0.01f), new(wide + 0.02f, 0.05f, 0.64f), false);
                Box("Cupboard", new(0f, 1.78f, -0.14f), new(wide, 0.68f, 0.34f), false);
                int doors = Mathf.RoundToInt(wide / 0.55f);
                float one = wide / doors;
                for (int i = 0; i < doors; i++)
                {
                    float x = (i - (doors - 1) / 2f) * one;
                    Box("Trim", new(x, 0.5f, 0.293f), new(one - 0.05f, 0.66f, 0.012f), false);
                    Box("Trim", new(x, 1.78f, 0.033f), new(one - 0.05f, 0.6f, 0.012f), false);
                    Box("Metal", new(x + one * 0.34f, 0.72f, 0.31f), new(0.02f, 0.12f, 0.025f), false);
                    Box("Metal", new(x + one * 0.34f, 1.56f, 0.05f), new(0.02f, 0.12f, 0.025f), false);
                }
                Box("Metal", new(-wide * 0.22f, 0.912f, 0.02f), new(0.56f, 0.01f, 0.4f), false); // sink
                Box("Plastic", new(-wide * 0.22f, 0.915f, 0.03f), new(0.46f, 0.01f, 0.3f), false);
                Box("Metal", new(-wide * 0.22f, 1.03f, -0.2f), new(0.03f, 0.24f, 0.03f), false);
                Box("Metal", new(-wide * 0.22f, 1.14f, -0.11f), new(0.03f, 0.03f, 0.2f), false);
                float stove = wide * 0.24f;
                Box("Plastic", new(stove, 0.915f, 0.01f), new(0.58f, 0.02f, 0.54f), false);
                Box("Plastic", new(stove, 0.5f, 0.302f), new(0.56f, 0.64f, 0.02f), false);
                foreach (int s in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) Box("Metal", new(stove + s * 0.14f, 0.93f, f * 0.13f), new(0.17f, 0.012f, 0.17f), false);
                Box("Metal", new(stove - 0.14f, 1f, 0.13f), new(0.2f, 0.13f, 0.2f), false); // a pot nobody washed
                Block(new(0f, 0.46f, 0f), new(wide, 0.92f, 0.64f));
                Block(new(0f, 1.78f, -0.14f), new(wide, 0.68f, 0.34f));
            }

            public void Fridge(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("Ceramic", new(0f, 0.9f, 0f), new(0.76f, 1.76f, 0.66f), false);
                Box("Plastic", new(0f, 1.22f, 0.332f), new(0.76f, 0.015f, 0.01f), false);
                foreach (float y in new[] { 0.95f, 1.42f }) Box("Metal", new(-0.31f, y, 0.355f), new(0.025f, 0.34f, 0.035f), false);
                Box("Paper", new(0.12f, 1.5f, 0.334f), new(0.15f, 0.2f, 0.004f), Quaternion.Euler(0f, 0f, 5f));
                Box("ClothMaroon", new(0.02f, 1.36f, 0.334f), new(0.05f, 0.05f, 0.01f), false);
                Block(new(0f, 0.9f, 0f), new(0.76f, 1.8f, 0.68f));
            }

            /// <summary>Curtains drawn: nobody is home, and nobody sees out.</summary>
            public void Window(Vector2 at, float yaw)
            {
                At(at, yaw);
                Box("Trim", new(0f, 1.5f, 0.02f), new(1.45f, 1.3f, 0.05f), false);
                Box("NightGlass", new(0f, 1.5f, 0.048f), new(1.3f, 1.15f, 0.005f), false);
                Box("WoodDark", new(0f, 2.24f, 0.1f), new(1.85f, 0.035f, 0.035f), false);
                for (int i = 0; i < 12; i++)
                {
                    if (i is 5 or 6) continue; // a gap in the middle
                    Box("ClothSand", new((i - 5.5f) * 0.145f, 1.45f, 0.1f + (i % 2) * 0.03f), new(0.15f, 1.55f, 0.03f), Quaternion.Euler(0f, i % 2 == 0 ? 16f : -16f, 0f));
                }
            }

            public void Picture(Vector2 at, float yaw, string inside, float high = 1.6f)
            {
                At(at, yaw);
                Box("WoodDark", new(0f, high, 0.02f), new(0.7f, 0.52f, 0.035f), false);
                Box("Paper", new(0f, high, 0.04f), new(0.62f, 0.44f, 0.005f), false);
                Box(inside, new(0f, high - 0.06f, 0.044f), new(0.46f, 0.16f, 0.005f), false);
                Box("ClothSand", new(0.08f, high + 0.08f, 0.044f), new(0.22f, 0.09f, 0.005f), false);
            }

            // ---- What there is to take ----

            /// <param name="at">Where it lies.</param>
            /// <param name="stand">On the floor in front of it.</param>
            public void Take(LootKind kind, Vector3 at, float yaw, Vector3 stand)
            {
                var thing = new GameObject(kind + " " + loot.Count) { layer = ChunkStreamer.Layer };
                thing.transform.SetParent(root.transform, false);
                thing.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                var parts = new Dictionary<string, Surface>();
                void Part(string look, Vector3 m, Vector3 s, float spin = 0f, float lean = 0f)
                {
                    if (!parts.TryGetValue(look, out Surface on)) parts[look] = on = new Surface();
                    Put(on, Matrix4x4.TRS(m, Quaternion.Euler(lean, spin, 0f), Vector3.one), s);
                }
                float top = 0.3f;
                switch (kind)
                {
                    case LootKind.Cash:
                        for (int i = 0; i < 5; i++)
                        {
                            var m = new Vector3((i % 3 - 1) * 0.1f, 0.018f + i / 3 * 0.036f, (i % 2) * 0.03f);
                            Part("Money", m, new(0.085f, 0.034f, 0.18f), i * 9f - 14f);
                            Part("Paper", m, new(0.088f, 0.036f, 0.035f), i * 9f - 14f);
                        }
                        break;
                    case LootKind.Jewelry:
                        Part("ClothMaroon", new(0f, 0.05f, 0f), new(0.28f, 0.1f, 0.18f));
                        Part("WoodDark", new(0f, 0.17f, -0.1f), new(0.28f, 0.17f, 0.02f), 0f, -14f);
                        for (int i = 0; i < 5; i++) Part("Gold", new((i - 2) * 0.048f, 0.108f, (i % 2) * 0.05f - 0.02f), new(0.04f, 0.022f, 0.04f), i * 33f);
                        break;
                    case LootKind.Electronics:
                        Part("Plastic", new(0f, 0.012f, 0.03f), new(0.36f, 0.022f, 0.25f));
                        Part("Plastic", new(0f, 0.13f, -0.115f), new(0.36f, 0.24f, 0.012f), 0f, -14f);
                        Part("ScreenOn", new(0f, 0.131f, -0.107f), new(0.33f, 0.21f, 0.005f), 0f, -14f);
                        Part("Metal", new(0.26f, 0.008f, 0.07f), new(0.07f, 0.014f, 0.14f), 12f);
                        break;
                    default:
                        Part("SafeSteel", new(0f, 0.33f, 0f), new(0.56f, 0.66f, 0.5f));
                        Part("Metal", new(0f, 0.33f, 0.252f), new(0.48f, 0.57f, 0.02f));
                        Part("SafeSteel", new(0f, 0.33f, 0.264f), new(0.45f, 0.54f, 0.015f));
                        foreach (float a in new[] { 0f, 45f }) Put(On("Brass"), Matrix4x4.TRS(new(0.05f, 0.36f, 0.285f), Quaternion.Euler(0f, 0f, a), Vector3.one), new(0.1f, 0.1f, 0.03f));
                        Part("Metal", new(-0.13f, 0.34f, 0.29f), new(0.03f, 0.15f, 0.04f));
                        Part("AlarmOn", new(0.17f, 0.54f, 0.275f), new(0.025f, 0.025f, 0.01f)); // somebody who looks can know
                        top = 0.9f;
                        break;
                }
                foreach (KeyValuePair<string, Surface> s in parts) Show(thing.transform, $"{kind} {loot.Count} {s.Key}", s.Key, s.Value);
                // The small floating light that says: this can be taken.
                var mark = new GameObject("Mark").transform;
                mark.SetParent(thing.transform, false);
                mark.localPosition = new Vector3(0f, top + 0.1f, 0f);
                var gem = new Surface();
                Put(gem, Matrix4x4.Rotate(Quaternion.Euler(45f, 0f, 35.3f)), Vector3.one * 0.055f);
                Show(mark, $"Mark {loot.Count}", "MarkOn", gem);
                marks.Add(mark);
                if (kind == LootKind.Safe)
                {
                    (place, turn) = (Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one), Quaternion.Euler(0f, yaw, 0f));
                    Block(new(0f, 0.33f, 0f), new(0.56f, 0.66f, 0.5f));
                    // The empty place, with the cable the burglar tore out.
                    Box("Plastic", new(0f, 0.006f, 0f), new(0.5f, 0.012f, 0.42f), false);
                }
                loot.Add(new HouseInside.Spot { kind = kind, thing = thing, at = stand });

                Surface On(string look) => parts.TryGetValue(look, out Surface on) ? on : parts[look] = new Surface();
            }
        }

        // ---- Surfaces ----

        static Material Look(string name) => AssetDatabase.LoadAssetAtPath<Material>(Looks + name + ".mat") is Material m && m != null ? m : throw new Exception("No look called " + name);

        static void PaintSurfaces()
        {
            // Pictures are 2 m wide. Everything is worn: scratches on the floor, smoke on the walls.
            Texture2D wood = Paint("Wood", (x, y) =>
            {
                float row = Mathf.Floor(y * 16f), across = Mathf.Repeat(y * 16f, 1f), shift = Noise.Random((int)row, 3, 41), along = Mathf.Repeat(x + shift, 1f);
                int board = Mathf.FloorToInt(along * 2f);
                float tone = 0.80f + 0.26f * Noise.Random((int)row, board, 47), grain = Noise.Tiling(x + shift, y * 16f % 1f * 0.06f + row / 16f, 6, 4, 51) * 0.5f + Noise.Tiling(x, y, 90, 2, 57) * 0.16f;
                float gap = Mathf.Min(across, 1f - across) < 0.035f || Mathf.Repeat(along * 2f, 1f) < 0.004f ? 0.45f : 1f;
                float worn = Noise.Tiling(x, y, 3, 4, 61);
                return Color.white * ((tone * (0.72f + grain) * gap) * (0.84f + worn * 0.28f));
            });
            Texture2D plaster = Paint("Plaster", (x, y) =>
            {
                float stain = Noise.Tiling(x, y, 3, 5, 71), fine = Noise.Tiling(x, y, 70, 2, 77), drip = Mathf.Clamp01((Noise.Tiling(x, y * 0.25f, 12, 3, 83) - 0.6f) * 3f);
                return Color.white * (0.86f + stain * 0.18f + fine * 0.05f - drip * 0.14f);
            });
            Texture2D cloth = Paint("Cloth", (x, y) =>
            {
                float weave = Mathf.Sin(x * Mathf.PI * 256f) * Mathf.Sin(y * Mathf.PI * 256f), fluff = Noise.Tiling(x, y, 110, 2, 91), trodden = Noise.Tiling(x, y, 4, 4, 97);
                return Color.white * (0.64f + fluff * 0.34f + trodden * 0.2f + weave * 0.05f);
            });
            Texture2D tiles = Paint("Tiles", (x, y) =>
            {
                float u = x * 6f, v = y * 6f, edge = Mathf.Min(Mathf.Min(Mathf.Repeat(u, 1f), 1f - Mathf.Repeat(u, 1f)), Mathf.Min(Mathf.Repeat(v, 1f), 1f - Mathf.Repeat(v, 1f)));
                bool dark = (Mathf.FloorToInt(u) + Mathf.FloorToInt(v)) % 2 == 0;
                float dirt = Noise.Tiling(x, y, 5, 4, 101), one = Noise.Random(Mathf.FloorToInt(u), Mathf.FloorToInt(v), 103);
                return edge < 0.022f ? new Color(0.36f, 0.33f, 0.29f) : (dark ? new Color(0.42f, 0.37f, 0.32f) : new Color(0.84f, 0.80f, 0.71f)) * (0.78f + dirt * 0.28f + one * 0.08f);
            });

            Make("FloorWood", new(0.34f, 0.205f, 0.115f), wood, 0.34f);
            Make("WoodDark", new(0.155f, 0.088f, 0.052f), wood, 0.36f);
            Make("WoodLight", new(0.36f, 0.235f, 0.135f), wood, 0.3f);
            Make("WallSage", new(0.33f, 0.34f, 0.255f), plaster, 0.08f, 0.55f);
            Make("WallCream", new(0.50f, 0.42f, 0.29f), plaster, 0.08f, 0.55f);
            Make("WallBlue", new(0.225f, 0.275f, 0.30f), plaster, 0.08f, 0.55f);
            Make("Ceiling", new(0.47f, 0.43f, 0.37f), plaster, 0.05f, 0.6f);
            Make("Trim", new(0.50f, 0.46f, 0.385f), plaster, 0.3f, 0.3f);
            Make("Cupboard", new(0.29f, 0.315f, 0.265f), plaster, 0.3f, 0.35f);
            Make("Counter", new(0.17f, 0.155f, 0.14f), plaster, 0.55f);
            Make("Ceramic", new(0.55f, 0.52f, 0.46f), plaster, 0.6f, 0.3f);
            Make("Paper", new(0.55f, 0.50f, 0.42f), plaster, 0.05f);
            Make("FloorTile", new(0.50f, 0.47f, 0.42f), tiles, 0.5f, 0.3f);
            Make("Carpet", new(0.215f, 0.175f, 0.145f), cloth, 0.03f, 0.6f);
            Make("ClothOlive", new(0.155f, 0.165f, 0.085f), cloth, 0.05f);
            Make("ClothNavy", new(0.07f, 0.095f, 0.165f), cloth, 0.05f);
            Make("ClothMaroon", new(0.215f, 0.055f, 0.05f), cloth, 0.05f);
            Make("ClothBrown", new(0.175f, 0.105f, 0.065f), cloth, 0.12f);
            Make("ClothSand", new(0.40f, 0.33f, 0.235f), cloth, 0.05f);
            Make("Money", new(0.165f, 0.26f, 0.135f), cloth, 0.1f);
            Make("Plastic", new(0.022f, 0.022f, 0.025f), null, 0.5f);
            Make("SafeSteel", new(0.075f, 0.085f, 0.085f), null, 0.45f, 0.4f, metal: 0.3f);
            Make("Metal", new(0.48f, 0.47f, 0.45f), null, 0.6f, metal: 0.6f);
            Make("Brass", new(0.55f, 0.37f, 0.13f), null, 0.6f, metal: 0.5f);
            Make("Gold", new(0.95f, 0.62f, 0.16f), null, 0.75f, light: new Color(0.30f, 0.17f, 0.03f), metal: 0.5f);
            Make("Mirror", new(0.16f, 0.17f, 0.175f), null, 0.9f);
            Make("NightGlass", new(0.02f, 0.026f, 0.04f), null, 0.85f);
            Make("LampOn", new(1f, 0.85f, 0.6f), null, 0.3f, light: new Color(1.5f, 0.92f, 0.44f));
            Make("LampShade", new(0.6f, 0.45f, 0.28f), cloth, 0.1f, light: new Color(0.95f, 0.52f, 0.22f));
            Make("ScreenOn", new(0.05f, 0.07f, 0.1f), null, 0.8f, light: new Color(0.14f, 0.30f, 0.62f));
            Make("AlarmOn", new(0.5f, 0.02f, 0.02f), null, 0.4f, light: new Color(3.5f, 0.12f, 0.08f));
            Make("MarkOn", new(1f, 0.75f, 0.2f), null, 0.6f, light: new Color(2.4f, 1.35f, 0.25f));
            AssetDatabase.SaveAssets();
        }

        static void Make(string name, Color colour, Texture2D picture, float smooth, float patchy = 0f, Color? light = null, float metal = 0f)
        {
            Material m = SedanMaker.Load("Indoor/" + name, colour, smooth, light, metal);
            m.SetTexture("_BaseMap", picture);
            m.SetTextureScale("_BaseMap", Vector2.one * 0.5f);
            m.SetFloat("_Patchy", patchy);
            EditorUtility.SetDirty(m);
        }

        static Texture2D Paint(string name, Func<float, float, Color> at)
        {
            const int size = 512;
            string path = Looks + name + ".png";
            var picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var dots = new Color[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    Color c = at((i + 0.5f) / size, (j + 0.5f) / size);
                    dots[j * size + i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b));
                }
            picture.SetPixels(dots);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            (importer.wrapMode, importer.anisoLevel, importer.maxTextureSize, importer.mipmapEnabled, importer.textureCompression) = (TextureWrapMode.Repeat, 4, size, true, TextureImporterCompression.Compressed);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
