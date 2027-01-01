using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Paint = LilYpsi.EditorTools.LandmarkSheet.Paint;
using Tile = LilYpsi.EditorTools.LandmarkSheet.Tile;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Build The Diners. Makes Roy's Squeeze Inn and the Chick-Inn Drive-In with their
    /// parking lots, and rebuilds the YpsiDiners prefab. The shapes follow photos of the real places.
    /// Sizes, parking lots, lettering and the chicken drawing are our own. See LANDMARKS.md.
    /// </summary>
    public static class DinerMaker
    {
        const string MeshPath = MapFiles.Folder + "YpsiDinerMeshes.asset", PrefabPath = "Assets/_Project/Prefabs/YpsiDiners.prefab";
        const float LotLift = 0.08f, CurbHeight = 0.15f;

        // Roy's: 1315 E Michigan Ave, where the public map has its rounded building. It stands 2.4 m further from
        // the street, because the street's width is an estimate. Drawn on a plan of its own with the street to the
        // south, then turned to face the real one.
        static readonly Rect RoysLot = Rect.MinMaxRect(426f, -536.6f, 476f, -505f);
        static readonly Vector2 Roys = new(446f, -516.5f), RoysReal = new(2033.9f, -84.9f);
        const float RoysTurn = 17.9f;

        // The Chick-Inn: its real corner, Holmes Rd and Prospect St, just clear of both roads.
        static readonly Rect ChickLot = Rect.MinMaxRect(583.2f, 827.4f, 634.7f, 869.6f);
        static readonly Vector2 Chick = new(613.7f, 853.6f);

        static readonly Quaternion South = Quaternion.identity, North = Quaternion.Euler(0f, 180f, 0f), West = Quaternion.Euler(0f, 90f, 0f), East = Quaternion.Euler(0f, -90f, 0f);

        /// <summary>True on or close to a diner's lot, where no trees or lamps should go.</summary>
        public static bool NeedsRoom(Vector2 p) => Close(RoysLot, Roys + Turn(p - RoysReal, -RoysTurn)) || Close(ChickLot, p);

        /// <summary>New lettering on the signs of the burger place. Its building, its lot and everything solid stay as they are.</summary>
        [MenuItem("Lil Ypsi/Repaint The Diner Signs")]
        public static void RepaintSigns()
        {
            Mesh old = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().First(m => m.name == "Roys Squeeze Inn Signs");
            SolidShape body = new(), signs = new();
            BuildRoys(body, signs);
            EditorUtility.CopySerialized(signs.ToMesh(old.name), old);
            EditorUtility.SetDirty(old);
            AssetDatabase.SaveAssets();
        }

        /// <summary>A spot beside the burger place as it stands on the map. South, to the street, is -z.</summary>
        internal static Vector2 AtSqueeze(float x, float z) => RoysReal + Turn(new Vector2(x, z), RoysTurn);
        internal const float SqueezeTurn = RoysTurn;

        static bool Close(Rect lot, Vector2 p) => new Rect(lot.min - Vector2.one * 4.5f, lot.size + Vector2.one * 9f).Contains(p);

        static Vector2 Turn(Vector2 p, float degrees) => Quaternion.Euler(0f, 0f, degrees) * p;

        [MenuItem("Lil Ypsi/Build The Diners")]
        public static void Import()
        {
            LandmarkSheet.Draw();
            var ground = BigMap.Load().ground;
            var meshes = new List<Mesh>();
            var root = new GameObject("YpsiDiners") { isStatic = true };
            Place("Roys Squeeze Inn", Roys, RoysLot, BuildRoys, RoysGround, RoysReal, RoysTurn);
            Place("Chick Inn", Chick, ChickLot, BuildChick, ChickGround, Chick, 0f);
            MapFiles.SaveMeshes(meshes, MeshPath);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Landmarks] Diners: {string.Join(", ", meshes.Select(m => $"{m.name} {m.vertexCount}"))} points");

            void Place(string name, Vector2 at, Rect lot, Action<SolidShape, SolidShape> build, Action<Lot> paint, Vector2 real, float turn)
            {
                Vector2 OnMap(Vector2 plan) => real + Turn(plan - at, turn);
                float highest = float.MinValue, lowest = float.MaxValue;
                for (float x = -9f; x <= 9f; x += 1.5f)
                    for (float y = -9f; y <= 6f; y += 1.5f)
                    {
                        float h = ground.Ground(OnMap(at + new Vector2(x, y)));
                        highest = Mathf.Max(highest, h);
                        lowest = Mathf.Min(lowest, h);
                    }
                var diner = new GameObject(name) { isStatic = true };
                diner.transform.SetParent(root.transform);
                diner.transform.position = new Vector3(real.x, highest + LotLift, real.y);
                diner.transform.rotation = Quaternion.Euler(0f, -turn, 0f);
                Vector2 zero = OnMap(Vector2.zero);
                var lotAt = new Vector3(zero.x, 0f, zero.y);
                SolidShape body = new(), signs = new();
                build(body, signs);
                Part("Building", body, LandmarkSheet.Plain, true);
                Part("Signs", signs, LandmarkSheet.Glowing, false);

                var parking = new Lot(p => ground.Ground(OnMap(p)), lot);
                paint(parking);
                Part("Lot", parking.asphalt, LandmarkSheet.LotAsphalt, true).transform.position = lotAt;
                Part("Lot Concrete", parking.concrete, LandmarkSheet.LotConcrete, true).transform.position = lotAt;
                Part("Lot Paint", parking.paint, LandmarkSheet.Plain, false).transform.position = lotAt;
                Debug.Log($"[Landmarks] {name}: ground slopes {highest - lowest:F2} m under it");

                GameObject Part(string part, SolidShape shape, Material material, bool solid)
                {
                    Mesh mesh = shape.ToMesh($"{name} {part}");
                    meshes.Add(mesh);
                    var piece = new GameObject(mesh.name) { isStatic = true };
                    piece.transform.SetParent(diner.transform, false);
                    piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                    piece.AddComponent<MeshRenderer>().sharedMaterial = material;
                    if (solid) piece.AddComponent<MeshCollider>().sharedMesh = mesh;
                    return piece;
                }
            }
        }

        // ---------------------------------------------------------------- Roy's Squeeze Inn
        // In both buildings: south (the street) is -z, the middle of the building is 0, the floor is y 0.

        const float RoysHalf = 4.6f, RoysBack = 5.5f;

        static List<Vector2> RoysOutline(float wider)
        {
            var line = new List<Vector2> { new(-RoysHalf - wider, RoysBack + wider) };
            line.AddRange(RoysFront(wider));
            line.Add(new Vector2(RoysHalf + wider, RoysBack + wider));
            return line;
        }

        static List<Vector2> RoysFront(float wider) => Enumerable.Range(0, 19).Select(i =>
        {
            float angle = Mathf.PI * (1f + i / 18f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (RoysHalf + wider);
        }).ToList();

        static void BuildRoys(SolidShape body, SolidShape signs)
        {
            const float floor = 0.12f, sill = 0.85f, glassTop = 2.55f, ceiling = 3f, roof = 3.4f, parapet = 3.95f;
            var middle = Vector2.zero;

            Slab(body, RoysOutline(1.3f), -1.2f, floor, Tile.Concrete, Paint.Gray);

            // Rounded front: field stone, glass, then a painted band.
            List<Vector2> front = RoysFront(0f), stone = RoysFront(0.14f);
            Wall(body, stone, floor, sill, Tile.FieldStone, 1.6f, middle);
            Ring(body, front, stone, sill, Paint.Cream, Vector3.up);
            for (int i = 1; i < front.Count; i++) Wall(body, new List<Vector2> { front[i - 1], front[i] }, sill, glassTop, Tile.Glass, 2f, middle);
            body.colour = LandmarkSheet.At(Paint.Metal);
            for (int i = 0; i < front.Count; i += 2) body.Box(new Vector3(front[i].x, (sill + glassTop) / 2f, front[i].y), new Vector3(0.09f, glassTop - sill, 0.09f));
            Wall(body, front, glassTop, ceiling, Tile.CreamBlock, 2f, middle);

            // Straight sides and back: painted block with a red stripe.
            var back = new List<Vector2> { new(-RoysHalf, 0f), new(-RoysHalf, RoysBack), new(RoysHalf, RoysBack), new(RoysHalf, 0f) };
            Wall(body, back, floor, ceiling, Tile.CreamBlock, 2f, middle);
            body.colour = LandmarkSheet.At(Paint.Red);
            foreach (int side in new[] { -1, 1 }) body.Box(new Vector3(side * RoysHalf, 0.55f, RoysBack / 2f), new Vector3(0.05f, 0.2f, RoysBack));
            body.Box(new Vector3(0f, 0.55f, RoysBack), new Vector3(RoysHalf * 2f, 0.2f, 0.05f));

            // Door on the west, an order window with a steel counter on each side, service door behind.
            Panel(body, new Vector3(-RoysHalf - 0.03f, floor, 0.85f), 1f, 2.15f, Tile.Door, West);
            Panel(body, new Vector3(2.6f, floor, RoysBack + 0.03f), 1f, 2.1f, Tile.Door, North);
            foreach (int side in new[] { -1, 1 })
            {
                float z = side < 0 ? 3.5f : 2.4f;
                Panel(body, new Vector3(side * (RoysHalf + 0.03f), 1.05f, z), 1.9f, 1.1f, Tile.OrderWindow, side < 0 ? West : East);
                Block(body, new Vector3(side * (RoysHalf + 0.24f), 1.02f, z), new Vector3(0.5f, 0.06f, 2.2f), Tile.Steel);
                body.colour = LandmarkSheet.At(Paint.Red);
                body.Box(new Vector3(side * (RoysHalf + 0.35f), 2.32f, z), new Vector3(0.7f, 0.05f, 2.2f), Quaternion.Euler(0f, 0f, side * -14f)); // small awning
            }

            // The canopy: cream underneath, yellow edge, thin red line.
            List<Vector2> edge = RoysOutline(1.7f), line = RoysOutline(1.72f);
            Slab(body, edge, ceiling, roof, null, Paint.Yellow, Paint.Cream, Tile.Gravel);
            Band(body, Closed(line), ceiling - 0.01f, ceiling + 0.07f, Paint.Red, middle);
            Slab(body, RoysOutline(0.35f), roof, parapet, null, Paint.White, null, Tile.Gravel);
            Block(body, new Vector3(-1.6f, parapet + 0.35f, 2.8f), new Vector3(1.5f, 0.7f, 1.1f), Tile.Steel);

            // Roof sign on a steel frame.
            body.colour = LandmarkSheet.At(Paint.DarkGray);
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                body.Tube(new Vector3(x, roof - 0.1f, -4.6f), new Vector3(x, 6.35f, -4.6f), 0.07f, 0.07f, 6);
                body.Tube(new Vector3(x, 5.6f, -4.6f), new Vector3(x, roof, -2.9f), 0.05f, 0.05f, 6);
            }
            Sign(signs, new Vector3(0f, 5.62f, -4.75f), 4.4f, 1.4f, Paint.Red, "LIL-", 0.9f, 0.13f, Paint.WarmWhite, Paint.Yellow, South);
            Sign(signs, new Vector3(0f, 4.5f, -4.75f), 4.4f, 0.65f, Paint.White, "SQUEEZE", 0.4f, 0.065f, Paint.Red, null, South);

            // Pole sign by the street, facing traffic both ways.
            const float px = 24.5f, pz = -17.2f;
            body.colour = LandmarkSheet.At(Paint.DarkGray);
            foreach (float z in new[] { -1f, 1f }) body.Tube(new Vector3(px, -1f, pz + z), new Vector3(px, 7.1f, pz + z), 0.1f, 0.1f, 8);
            foreach (Quaternion way in new[] { West, East })
            {
                Vector3 o = way * Vector3.back * 0.14f + new Vector3(px, 0f, pz);
                Sign(signs, o + Vector3.up * 6.2f, 3.6f, 1.4f, Paint.Red, "LIL-", 0.85f, 0.12f, Paint.WarmWhite, Paint.Yellow, way);
                Sign(signs, o + Vector3.up * 5.1f, 3.6f, 0.6f, Paint.White, "SQUEEZE", 0.36f, 0.055f, Paint.Red, null, way);
                Sign(signs, o + Vector3.up * 4.4f, 3.6f, 0.6f, Paint.Yellow, "CURB SERVICE", 0.29f, 0.05f, Paint.Black, null, way);
            }
        }

        static void RoysGround(Lot lot)
        {
            lot.Surface(_ => false);
            lot.Curb(new Vector2(426f, -536.6f), new Vector2(426f, -505f), new Vector2(476f, -505f), new Vector2(476f, -536.6f));
            foreach (int side in new[] { -1, 1 })
            {
                float wall = side < 0 ? 426.6f : 475.4f;
                for (int i = 0; i <= 9; i++)
                {
                    float y = -532f + i * 2.9f;
                    lot.Line(new Vector2(wall, y), new Vector2(wall - side * 5f, y), 0.11f);
                    if (i == 9) continue;
                    lot.Bumper(new Vector2(wall - side * 0.6f, y + 1.45f));
                    lot.Oil(new Vector2(wall - side * 2.6f, y + 1.45f), i * 2 + side);
                }
            }
            // Ramps over the curb from Michigan Ave.
            foreach (float x in new[] { 436f, 465f })
            {
                lot.Ramp(x - 3.8f, x + 3.8f, -541.6f, 0.02f, -539f, 0.17f);
                lot.Ramp(x - 3.8f, x + 3.8f, -539f, 0.17f, -536.7f, 0.17f);
                lot.Ramp(x - 3.8f, x + 3.8f, -536.7f, 0.17f, -535f, LotLift + 0.01f);
            }
        }

        // ---------------------------------------------------------------- Chick-Inn Drive-In

        const float ChickHalf = 7f, ChickFront = -4f, ChickBack = 4.5f, Tilt = 0.085f;

        // Underside of the tilted roof. It climbs towards the street.
        static float ChickCeiling(float z) => 3f + (ChickBack - z) * Tilt;

        static void BuildChick(SolidShape body, SolidShape signs)
        {
            const float floor = 0.12f, wallTop = 3f, corner = 0.8f;
            var middle = new Vector2(0f, 0.2f);
            Slab(body, Box(-8.6f, -8.2f, 8.6f, 5.4f), -1.2f, floor, Tile.Concrete, Paint.Gray);

            // West half: painted siding with a row of windows. East half: long stones and shop windows.
            Wall(body, new List<Vector2> { new(corner, ChickFront), new(-ChickHalf, ChickFront), new(-ChickHalf, ChickBack), new(ChickHalf, ChickBack) }, floor, wallTop, Tile.Siding, 2f, middle);
            Wall(body, new List<Vector2> { new(ChickHalf, ChickBack), new(ChickHalf, ChickFront), new(corner, ChickFront) }, floor, wallTop, Tile.LongStone, 2f, middle);
            Wall(body, new List<Vector2> { new(-ChickHalf, ChickFront), new(ChickHalf, ChickFront) }, wallTop, ChickCeiling(ChickFront), Tile.Siding, 2f, middle);
            body.colour = LandmarkSheet.At(Paint.White);
            foreach (int side in new[] { -1, 1 })
                body.Triangle(new Vector3(side * ChickHalf, wallTop, ChickBack), new Vector3(side * ChickHalf, wallTop, ChickFront), new Vector3(side * ChickHalf, ChickCeiling(ChickFront), ChickFront), Vector3.right * side);
            foreach (float x in new[] { -5.9f, -4.1f, -2.3f, -0.5f }) Panel(body, new Vector3(x, 1.35f, ChickFront - 0.03f), 1.5f, 1.2f, Tile.Glass, South);
            foreach (float x in new[] { 4.1f, 5.9f }) Panel(body, new Vector3(x, 0.75f, ChickFront - 0.03f), 1.6f, 1.85f, Tile.Glass, South);
            Panel(body, new Vector3(2f, floor, ChickFront - 0.03f), 1.05f, 2.25f, Tile.Door, South);
            Panel(body, new Vector3(ChickHalf + 0.03f, 1.05f, -1.2f), 2f, 1.15f, Tile.OrderWindow, East);
            Block(body, new Vector3(ChickHalf + 0.25f, 1.02f, -1.2f), new Vector3(0.5f, 0.06f, 2.3f), Tile.Steel);
            Panel(body, new Vector3(-3f, floor, ChickBack + 0.03f), 1f, 2.1f, Tile.Door, North);

            // Glass-block planter.
            Slab(body, Box(-6.8f, ChickFront - 0.95f, 0.3f, ChickFront - 0.2f), floor, 0.95f, Tile.GlassBlock, Paint.Gray);
            Vector2 leaf = LandmarkSheet.At(Paint.Green);
            for (int i = 0; i < 7; i++) body.Blob(new Vector3(-6.3f + i * 1.02f, 1.1f, ChickFront - 0.57f), new Vector3(0.36f, 0.32f + 0.12f * (i % 2), 0.3f), 1, 0.25f, i, leaf, leaf, 0f, 1f);

            // The tilted roof.
            const float left = -9.6f, right = 9.6f, roofFront = -8.5f, roofBack = 5.3f, thick = 0.62f;
            Vector3 At(float x, float z, float up) => new(x, ChickCeiling(z) + up, z);
            body.colour = LandmarkSheet.At(Paint.Cream);
            body.Quad(At(left, roofFront, 0f), At(left, roofBack, 0f), At(right, roofBack, 0f), At(right, roofFront, 0f), Vector3.down);
            body.Quad(At(left, roofFront, thick), At(left, roofBack, thick), At(right, roofBack, thick), At(right, roofFront, thick), Vector3.up, LandmarkSheet.At(Tile.Gravel));
            var corners = new[] { new Vector2(left, roofFront), new Vector2(right, roofFront), new Vector2(right, roofBack), new Vector2(left, roofBack) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4], way = (a + b) / 2f - (corners[0] + corners[2]) / 2f;
                var outward = new Vector3(way.x, 0f, way.y).normalized;
                Vector3 low = At(a.x, a.y, 0f), next = At(b.x, b.y, 0f), up = Vector3.up * thick, lip = outward * 0.03f;
                signs.colour = LandmarkSheet.At(Paint.White);
                signs.Quad(low, low + up, next + up, next, outward);
                body.colour = LandmarkSheet.At(Paint.Red);
                foreach (float t in new[] { 0f, 0.84f })
                    body.Quad(low + up * t + lip, low + up * (t + 0.16f) + lip, next + up * (t + 0.16f) + lip, next + up * t + lip, outward);
            }
            signs.colour = LandmarkSheet.At(Paint.Red);
            var slope = new Vector3(0f, 1f, Tilt);
            SignLetters.Write(signs, "CURB SERVICE", At(0f, roofFront - 0.05f, thick / 2f), 0.36f, 0.065f, South);
            SignLetters.Write(signs, "HAMBURGERS", At(left - 0.05f, -2f, thick / 2f), 0.3f, 0.055f, Quaternion.LookRotation(Vector3.right, slope));
            SignLetters.Write(signs, "HOT DOGS", At(right + 0.05f, -2f, thick / 2f), 0.3f, 0.055f, Quaternion.LookRotation(Vector3.left, slope));

            // Red V-shaped posts.
            body.colour = LandmarkSheet.At(Paint.Red);
            foreach (float x in new[] { -8.2f, 0f, 8.2f })
                foreach (int side in new[] { -1, 1 })
                    body.Tube(new Vector3(x, floor, -7.7f), new Vector3(x + side * 0.65f, ChickCeiling(-7.7f) + 0.02f, -7.7f), 0.055f, 0.055f, 6, false);

            // Stone tower with the main sign.
            Slab(body, Box(-6.4f, 0.5f, -3.4f, 1.8f), 3f, 7.2f, Tile.LongStone, Paint.Gray);
            Sign(signs, new Vector3(-3.7f, 5.75f, 0.3f), 5.2f, 1.9f, Paint.Navy, null, 0f, 0f, Paint.White, Paint.Pink, South);
            signs.colour = LandmarkSheet.At(Paint.Pink);
            SignLetters.Write(signs, "CHICK INN", new Vector3(-3.7f, 6.15f, 0.12f), 0.68f, 0.09f, South);
            signs.colour = LandmarkSheet.At(Paint.WarmWhite);
            SignLetters.Write(signs, "DRIVE-IN", new Vector3(-3.7f, 5.25f, 0.12f), 0.46f, 0.07f, South);
            Chicken(signs, new Vector3(-0.35f, 6.35f, 0.3f), 1.5f, South);

            // Yellow posts keep cars off the planter and the doors.
            body.colour = LandmarkSheet.At(Paint.Yellow);
            for (int i = 0; i < 7; i++) body.Tube(new Vector3(-8.9f + i * 2.97f, -0.4f, -8.9f), new Vector3(-8.9f + i * 2.97f, 1f, -8.9f), 0.09f, 0.09f, 8);

            // Menu islands where the car hops come out.
            foreach (float x in new[] { -5f, 3f, 11f }) Island(body, new Vector3(x, 0f, -15.5f));

            // Roadside sign.
            const float sx = -11.5f, sz = -21f;
            body.colour = LandmarkSheet.At(Paint.Black);
            foreach (float x in new[] { -1.6f, 1.6f }) body.Tube(new Vector3(sx + x, -1f, sz), new Vector3(sx + x, 6.3f, sz), 0.09f, 0.09f, 8);
            foreach (Quaternion way in new[] { South, North })
            {
                Vector3 o = new Vector3(sx, 0f, sz) + way * Vector3.back * 0.12f, along = way * Vector3.right;
                Sign(signs, o + Vector3.up * 5.4f, 5f, 1.6f, Paint.Black, null, 0f, 0f, Paint.White, null, way);
                for (int i = 0; i < 4; i++) Panel(signs, o + Vector3.up * 4.68f + along * (-1.83f + i * 1.22f) + way * Vector3.back * 0.13f, 1.14f, 1.44f, Tile.Menu, way);
                Sign(signs, o + Vector3.up * 3.85f + along * 0.75f, 3.5f, 1.1f, Paint.White, "GOOD EATS", 0.36f, 0.07f, Paint.Black, Paint.Pink, way);
                Chicken(signs, o + Vector3.up * 3.85f - along * 1.75f, 1.35f, way);
            }
        }

        static void Island(SolidShape body, Vector3 at)
        {
            List<Vector2> round = Enumerable.Range(0, 16).Select(i => new Vector2(at.x + Mathf.Cos(i * Mathf.PI / 8f) * 1.15f, at.z + Mathf.Sin(i * Mathf.PI / 8f) * 0.7f)).ToList();
            Slab(body, round, -0.5f, 0f, null, Paint.Gray);
            Wall(body, Closed(round), 0f, 0.24f, Tile.Checker, 0.5f, new Vector2(at.x, at.z));
            body.colour = LandmarkSheet.At(Paint.White);
            body.Flat(new List<Vector2>(round), p => new Vector3(p.x, 0.24f, p.y), Vector3.up);
            body.colour = LandmarkSheet.At(Paint.Metal);
            body.Tube(at + Vector3.up * 0.2f, at + Vector3.up * 1.5f, 0.05f, 0.05f, 6, false);
            body.Box(at + Vector3.up * 1.95f, new Vector3(1.2f, 0.92f, 0.16f));
            Panel(body, at + new Vector3(0f, 1.53f, -0.09f), 1.1f, 0.84f, Tile.Menu, South);
            Panel(body, at + new Vector3(0f, 1.53f, 0.09f), 1.1f, 0.84f, Tile.Menu, North);
            Block(body, at + Vector3.up * 1.4f, new Vector3(1.3f, 0.05f, 0.5f), Tile.Steel); // tray shelf
            body.colour = LandmarkSheet.At(Paint.DarkGray);
            body.Box(at + new Vector3(0.45f, 1.24f, -0.16f), new Vector3(0.2f, 0.26f, 0.14f)); // speaker
            body.colour = LandmarkSheet.At(Paint.Black);
            body.Tube(at + new Vector3(-0.75f, 0f, 0f), at + new Vector3(-0.75f, 0.95f, 0f), 0.07f, 0.07f, 8);
        }

        static void ChickGround(Lot lot)
        {
            static Vector2 Spot(float x, float y) => new(x + 9.7f, y + 5.6f);

            lot.Surface(y => y > 839.4f && y < 847.4f);
            lot.Curb(Spot(573.5f, 823f), Spot(573.5f, 864f), Spot(625f, 864f), Spot(625f, 821.8f), Spot(584f, 821.8f));
            for (int i = 0; i <= 8; i++)
            {
                float y = 826f + i * 2.9f + (i > 0 ? 6f : 0f);
                if (i == 0) continue; // room to drive in
                lot.Line(Spot(574.2f, y), Spot(579.2f, y), 0.11f);
                if (i == 8) continue;
                lot.Bumper(Spot(574.9f, y + 1.45f));
                lot.Oil(Spot(576.9f, y + 1.45f), i * 3);
            }
            for (int i = 0; i <= 10; i++)
            {
                float y = 826f + i * 2.9f;
                lot.Line(Spot(624.3f, y), Spot(619.3f, y), 0.11f);
                if (i == 10) continue;
                lot.Bumper(Spot(623.6f, y + 1.45f));
                lot.Oil(Spot(621.6f, y + 1.45f), i * 3 + 1);
            }
        }

        // ---------------------------------------------------------------- building blocks

        internal static List<Vector2> Box(float left, float front, float right, float back) => new() { new(left, front), new(right, front), new(right, back), new(left, back) };

        static List<Vector2> Closed(List<Vector2> line) => line.Append(line[0]).ToList();

        /// <summary>A textured wall along a line, cut into panels so the picture keeps its size.</summary>
        internal static void Wall(SolidShape shape, List<Vector2> line, float low, float high, Tile tile, float panel, Vector2 inside)
        {
            Rect picture = LandmarkSheet.At(tile);
            int rows = Mathf.Max(1, Mathf.RoundToInt((high - low) / panel));
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float length = Vector2.Distance(a, b);
                int columns = Mathf.Max(1, Mathf.RoundToInt(length / panel));
                // A piece much smaller than the picture only shows part of it.
                var part = new Rect(picture.position, Vector2.Scale(picture.size, new Vector2(Share(length / columns), Share((high - low) / rows))));
                Vector3 outside = Outward(a, b, inside);
                for (int c = 0; c < columns; c++)
                    for (int r = 0; r < rows; r++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, (float)c / columns), q = Vector2.Lerp(a, b, (c + 1f) / columns);
                        float y0 = Mathf.Lerp(low, high, (float)r / rows), y1 = Mathf.Lerp(low, high, (r + 1f) / rows);
                        shape.Quad(new Vector3(p.x, y0, p.y), new Vector3(p.x, y1, p.y), new Vector3(q.x, y1, q.y), new Vector3(q.x, y0, q.y), outside, tile == Tile.Glass || tile == Tile.Checker ? picture : part);
                    }
            }
            float Share(float size) => Mathf.Clamp01(size / panel);
        }

        static void Band(SolidShape shape, List<Vector2> line, float low, float high, Paint paint, Vector2 inside)
        {
            shape.colour = LandmarkSheet.At(paint);
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                shape.Quad(new Vector3(a.x, low, a.y), new Vector3(a.x, high, a.y), new Vector3(b.x, high, b.y), new Vector3(b.x, low, b.y), Outward(a, b, inside));
            }
        }

        static Vector3 Outward(Vector2 a, Vector2 b, Vector2 inside)
        {
            var side = new Vector2(b.y - a.y, a.x - b.x);
            if (Vector2.Dot(side, (a + b) / 2f - inside) < 0f) side = -side;
            return new Vector3(side.x, 0f, side.y).normalized;
        }

        static void Ring(SolidShape shape, List<Vector2> inner, List<Vector2> outer, float height, Paint paint, Vector3 outside)
        {
            shape.colour = LandmarkSheet.At(paint);
            for (int i = 1; i < inner.Count; i++)
                shape.Quad(On(inner[i - 1]), On(outer[i - 1]), On(outer[i]), On(inner[i]), outside);
            Vector3 On(Vector2 p) => new(p.x, height, p.y);
        }

        /// <summary>A flat block with any outline. Sides are painted, or textured if a tile is given.</summary>
        internal static void Slab(SolidShape shape, List<Vector2> outline, float low, float high, Tile? sides, Paint paint, Paint? under = null, Tile? top = null)
        {
            Vector2 middle = outline.Aggregate((a, b) => a + b) / outline.Count;
            if (sides is Tile tile) Wall(shape, Closed(outline), low, high, tile, 2f, middle);
            else Band(shape, Closed(outline), low, high, paint, middle);
            if (under is Paint below)
            {
                shape.colour = LandmarkSheet.At(below);
                shape.Flat(new List<Vector2>(outline), p => new Vector3(p.x, low, p.y), Vector3.down);
            }
            // The middle of the square is an even enough colour for gravel and concrete seen from above.
            shape.colour = top is Tile picture ? LandmarkSheet.At(picture).center : sides == Tile.Concrete ? LandmarkSheet.At(Tile.Concrete).center : LandmarkSheet.At(paint);
            shape.Flat(new List<Vector2>(outline), p => new Vector3(p.x, high, p.y), Vector3.up);
        }

        internal static void Block(SolidShape shape, Vector3 centre, Vector3 size, Tile tile)
        {
            shape.colour = LandmarkSheet.At(tile).center;
            shape.Box(centre, size);
        }

        /// <summary>A flat picture on a wall. <paramref name="foot"/> is the middle of its bottom edge.</summary>
        internal static void Panel(SolidShape shape, Vector3 foot, float width, float height, Tile tile, Quaternion turn)
        {
            Vector3 side = turn * Vector3.right * (width / 2f), up = Vector3.up * height;
            shape.Quad(foot - side, foot - side + up, foot + side + up, foot + side, turn * Vector3.back, LandmarkSheet.At(tile));
        }

        internal static void Sign(SolidShape signs, Vector3 centre, float width, float height, Paint board, string text, float letters, float thick, Paint ink, Paint? tubes, Quaternion turn)
        {
            const float deep = 0.24f;
            signs.colour = LandmarkSheet.At(board);
            signs.Box(centre, new Vector3(width, height, deep), turn);
            Vector3 face = centre + turn * Vector3.back * (deep / 2f + 0.03f);
            if (tubes is Paint neon)
            {
                signs.colour = LandmarkSheet.At(neon);
                foreach (int side in new[] { -1, 1 })
                {
                    signs.Box(face + turn * new Vector3(0f, side * (height / 2f - 0.09f), 0f), new Vector3(width - 0.14f, 0.05f, 0.05f), turn);
                    signs.Box(face + turn * new Vector3(side * (width / 2f - 0.09f), 0f, 0f), new Vector3(0.05f, height - 0.14f, 0.05f), turn);
                }
            }
            if (text == null) return;
            signs.colour = LandmarkSheet.At(ink);
            SignLetters.Write(signs, text, face, letters, thick, turn);
        }

        /// <summary>Our own simple rooster head: circles and triangles on a square panel.</summary>
        static void Chicken(SolidShape signs, Vector3 centre, float size, Quaternion turn)
        {
            Sign(signs, centre, size, size, Paint.WarmWhite, null, 0f, 0f, Paint.Black, Paint.Red, turn);
            Matrix4x4 before = signs.place;
            signs.place = before * Matrix4x4.TRS(centre + turn * Vector3.back * 0.13f, turn, Vector3.one * size);
            float layer = 0f;
            foreach ((float x, float y, float r) in new[] { (-0.10f, 0.24f, 0.075f), (0.02f, 0.29f, 0.09f), (0.13f, 0.24f, 0.075f), (-0.20f, -0.15f, 0.07f), (-0.13f, -0.18f, 0.06f) }) Disc(x, y, r, Paint.Red);
            Disc(0.05f, -0.24f, 0.17f, Paint.Orange);
            Disc(0.02f, 0.03f, 0.23f, Paint.White);
            Disc(0.02f, 0.03f, 0.205f, Paint.Yellow);
            Disc(-0.05f, 0.09f, 0.055f, Paint.White);
            Disc(-0.06f, 0.09f, 0.03f, Paint.Black);
            Next(Paint.Orange);
            signs.Triangle(new Vector3(-0.15f, 0.09f, layer), new Vector3(-0.38f, 0f, layer), new Vector3(-0.15f, -0.06f, layer), Vector3.back);
            signs.place = before;

            void Next(Paint paint) { layer -= 0.006f; signs.colour = LandmarkSheet.At(paint); }

            void Disc(float x, float y, float r, Paint paint)
            {
                Next(paint);
                float z = layer;
                signs.Flat(Enumerable.Range(0, 18).Select(i => new Vector2(x + Mathf.Cos(i * Mathf.PI / 9f) * r, y + Mathf.Sin(i * Mathf.PI / 9f) * r)).ToList(), p => new Vector3(p.x, p.y, z), Vector3.back);
            }
        }

        /// <summary>A parking lot that follows the ground. Positions are spots on the map.</summary>
        class Lot
        {
            const float Cell = 2f;
            public readonly SolidShape asphalt = new(), concrete = new(), paint = new();
            readonly Func<Vector2, float> ground;
            readonly Rect area;

            public Lot(Func<Vector2, float> ground, Rect area)
            {
                this.ground = ground;
                this.area = area;
            }

            Vector3 On(float x, float y, float up) => new(x, ground(new Vector2(x, y)) + up, y);

            public void Surface(Func<float, bool> isConcrete)
            {
                for (float x = area.xMin; x < area.xMax - 0.01f; x += Cell)
                    for (float y = area.yMin; y < area.yMax - 0.01f; y += Cell)
                    {
                        float right = Mathf.Min(x + Cell, area.xMax), top = Mathf.Min(y + Cell, area.yMax);
                        (isConcrete(y + 0.01f) ? concrete : asphalt).Quad(On(x, y, LotLift), On(x, top, LotLift), On(right, top, LotLift), On(right, y, LotLift), Vector3.up, new Rect(x, y, right - x, top - y));
                    }
            }

            /// <summary>An old oil stain where cars park. Not under every car.</summary>
            public void Oil(Vector2 at, int seed)
            {
                if (Noise.Random(seed, 1, 5) < 0.45f) return;
                paint.colour = LandmarkSheet.At(Paint.DarkGray);
                at += new Vector2(Noise.Random(seed, 2, 5) - 0.5f, Noise.Random(seed, 3, 5) - 0.5f) * 0.8f;
                float size = 0.25f + 0.3f * Noise.Random(seed, 4, 5);
                paint.Flat(Enumerable.Range(0, 14).Select(i => at + new Vector2(Mathf.Cos(i * Mathf.PI / 7f), Mathf.Sin(i * Mathf.PI / 7f)) * (size * (0.75f + 0.5f * Noise.Random(seed, i + 9, 5)))).ToList(), p => On(p.x, p.y, LotLift + 0.012f), Vector3.up);
            }

            /// <summary>A raised curb along a line, just inside the lot's edge.</summary>
            public void Curb(params Vector2[] line)
            {
                const float wide = 0.18f;
                Vector2 middle = area.center;
                concrete.colour = new Vector2(1.3f, 2.1f);
                for (int i = 1; i < line.Length; i++)
                {
                    int steps = Mathf.CeilToInt(Vector2.Distance(line[i - 1], line[i]) / Cell);
                    Vector3 outward = Outward(line[i - 1], line[i], middle);
                    Vector2 inward = new Vector2(outward.x, outward.z) * -wide;
                    for (int s = 0; s < steps; s++)
                    {
                        Vector2 a = Vector2.Lerp(line[i - 1], line[i], (float)s / steps), b = Vector2.Lerp(line[i - 1], line[i], (s + 1f) / steps), c = b + inward, d = a + inward;
                        const float top = LotLift + CurbHeight;
                        concrete.Quad(On(a.x, a.y, top), On(b.x, b.y, top), On(c.x, c.y, top), On(d.x, d.y, top), Vector3.up);
                        concrete.Quad(On(a.x, a.y, -0.4f), On(a.x, a.y, top), On(b.x, b.y, top), On(b.x, b.y, -0.4f), outward);
                        concrete.Quad(On(d.x, d.y, 0f), On(d.x, d.y, top), On(c.x, c.y, top), On(c.x, c.y, 0f), -outward);
                    }
                }
            }

            public void Line(Vector2 from, Vector2 to, float width)
            {
                paint.colour = LandmarkSheet.At(Paint.FadedYellow);
                Vector2 along = (to - from).normalized, side = new Vector2(-along.y, along.x) * (width / 2f);
                const int steps = 3;
                for (int i = 0; i < steps; i++)
                {
                    Vector2 a = Vector2.Lerp(from, to, (float)i / steps), b = Vector2.Lerp(from, to, (i + 1f) / steps);
                    const float up = LotLift + 0.015f;
                    paint.Quad(On(a.x - side.x, a.y - side.y, up), On(a.x + side.x, a.y + side.y, up), On(b.x + side.x, b.y + side.y, up), On(b.x - side.x, b.y - side.y, up), Vector3.up);
                }
            }

            public void Bumper(Vector2 at)
            {
                concrete.colour = new Vector2(1.3f, 2.1f);
                concrete.Box(On(at.x, at.y, LotLift + 0.06f), new Vector3(0.18f, 0.13f, 1.8f));
            }

            /// <summary>A sloping strip of concrete from one height above the ground to another.</summary>
            public void Ramp(float left, float right, float from, float fromUp, float to, float toUp)
            {
                concrete.Quad(On(left, from, fromUp), On(left, to, toUp), On(right, to, toUp), On(right, from, fromUp), Vector3.up, new Rect(left, from, right - left, to - from));
            }
        }
    }
}
