using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Turns building outlines into walls with windows and doors, and roofs. Each wall is split into
    /// panels about 3 m wide and one floor high, and each panel shows one piece of BuildingFronts.png.
    /// Neighbours are joined into one mesh per square of the map, so the browser draws a few big pieces
    /// and can skip the ones out of view. The fronts are made up, not real ones.
    /// </summary>
    public static class BuildingMeshBuilder
    {
        public const float SquareSize = 200f;
        const float PanelWidth = 3f, RoofPanel = 3f;
        public const float Overhang = 0.4f;
        const float CapHeight = 0.3f;
        static readonly Rect Trim = FrontTiles.Uv(FrontTiles.Trim, FrontTiles.RoofRow), Cap = FrontTiles.Uv(FrontTiles.Cap, FrontTiles.CapRow);

        /// <summary>One square of the map: what you see, and a simpler version that things bump into.</summary>
        public struct Square
        {
            public Mesh visible, solid;
        }

        public static List<Square> Build(CityBuildings city)
        {
            var neighbours = new Neighbours(city.buildings);
            var squares = new SortedDictionary<(int, int), Builder>();
            foreach (CityBuildings.Building b in city.buildings)
            {
                Vector2 at = b.outline[0];
                var key = (Mathf.FloorToInt(at.x / SquareSize), Mathf.FloorToInt(at.y / SquareSize));
                if (!squares.TryGetValue(key, out Builder square)) squares[key] = square = new Builder(neighbours);
                square.Add(b);
            }

            var result = new List<Square>();
            foreach (KeyValuePair<(int x, int y), Builder> s in squares)
            {
                string name = $"Buildings {s.Key.x},{s.Key.y}";
                result.Add(s.Value.ToMeshes(name));
            }
            return result;
        }

        enum Kind { Home, Shop, Other }

        static Kind KindOf(CityBuildings.Building b)
        {
            if (b.isHome) return Kind.Home;
            // Shops, offices, food, garages, and flats above shops.
            return b.useCode is 21 or 23 or 31 or 65 or 82 or 83 ? Kind.Shop : Kind.Other;
        }

        // The same building always gets the same look.
        static float Chance(int seed, int a, int b = 0)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093 ^ a * 19349663 ^ b * 83492791);
                h = (h ^ h >> 13) * 1274126177;
                return ((h ^ h >> 16) & 0xffff) / 65536f;
            }
        }

        /// <summary>Makes one mesh to look at and one to bump into, a building at a time.</summary>
        public class Builder
        {
            readonly Shape visible = new(), solid = new();
            readonly Neighbours neighbours;
            readonly List<int> fill = new();

            public Builder(Neighbours neighbours) => this.neighbours = neighbours;

            public Square ToMeshes(string name) => new() { visible = visible.ToMesh(name, true), solid = solid.ToMesh(name + " solid", false) };

            public void Add(CityBuildings.Building b)
            {
                Vector2[] outline = b.outline;
                visible.tint = Tint(outline[0]);
                var roof = new RoofPlan(b);
                Kind kind = KindOf(b);
                int seed = Mathf.RoundToInt(outline[0].x * 7f) + Mathf.RoundToInt(outline[0].y * 13f), pick = Mathf.Abs(seed);
                int row = kind == Kind.Home ? FrontTiles.HomeRow(pick) : FrontTiles.ShopRow(pick);

                float bottom = b.groundHeight - 1f, top = b.groundHeight + roof.wallTop;
                float floor = Mathf.Min(b.groundHeight + b.floorHeight, top - 2.2f);
                for (int i = 0; i < outline.Length; i++)
                    AddWall(b, kind, i, row, seed, bottom, floor, top);

                if (roof.pitched) AddPitchedRoof(b, roof, row, pick / 7);
                else
                {
                    AddFlatRoof(b, kind, top, pick / 7);
                    if (kind != Kind.Home) AddCoolers(b, seed, top);
                }
            }

            // Each building a little lighter, darker, warmer or colder, so a street is not one paint job.
            static Color Tint(Vector2 corner)
            {
                int seed = Mathf.RoundToInt(corner.x * 11f) + Mathf.RoundToInt(corner.y * 17f);
                float light = 0.80f + 0.30f * Chance(seed, 41), warm = (Chance(seed, 43) - 0.5f) * 0.12f;
                return new Color(light * (1f + warm), light, light * (1f - warm));
            }

            // Air conditioners on flat roofs. Only to look at.
            void AddCoolers(CityBuildings.Building b, int seed, float top)
            {
                Vector2 middle = Vector2.zero, along = (b.outline[1] - b.outline[0]).normalized;
                float around = 0f;
                for (int i = 0; i < b.outline.Length; i++)
                {
                    middle += b.outline[i] / b.outline.Length;
                    around += Vector2.Distance(b.outline[i], b.outline[(i + 1) % b.outline.Length]);
                }
                int count = Mathf.Clamp(Mathf.FloorToInt(around / 45f), 0, 4);
                Vector2 across = new(-along.y, along.x);
                Rect steel = FrontTiles.Uv(FrontTiles.Foundation, FrontTiles.RoofRow);
                for (int i = 0; i < count; i++)
                {
                    float reach = around * 0.085f;
                    Vector2 at = middle + along * ((Chance(seed, 60 + i) - 0.5f) * 2f * reach) + across * ((Chance(seed, 70 + i) - 0.5f) * reach);
                    Vector2 x = along * (0.7f + 0.6f * Chance(seed, 80 + i)), y = across * (0.6f + 0.4f * Chance(seed, 90 + i));
                    if (!b.Contains(at + x + y) || !b.Contains(at + x - y) || !b.Contains(at - x + y) || !b.Contains(at - x - y)) continue;
                    float high = top + 0.8f + 0.5f * Chance(seed, 95 + i);
                    Vector2[] c = { at - x - y, at - x + y, at + x + y, at + x - y };
                    for (int k = 0; k < 4; k++)
                    {
                        Vector2 l = c[(k + 1) % 4], r = c[k], way = ((l + r) / 2f - at).normalized;
                        // Either way round: Panel needs left and right as seen from outside.
                        if (Vector2.Dot(new Vector2((r - l).y, -(r - l).x), way) < 0f) (l, r) = (r, l);
                        visible.Panel(At(l, top - 0.1f), At(l, high), At(r, high), At(r, top - 0.1f), new Vector3(way.x, 0f, way.y), steel);
                    }
                    Vector2 p = c[0], q = c[1], s = c[2], t = c[3];
                    if ((q - p).x * (s - q).y - (q - p).y * (s - q).x > 0f) (q, t) = (t, q);
                    visible.Panel(At(p, high), At(q, high), At(s, high), At(t, high), Vector3.up, steel);
                }
            }

            void AddWall(CityBuildings.Building b, Kind kind, int index, int row, int seed, float bottom, float floor, float top)
            {
                // The outline runs clockwise, so seen from outside a wall goes from its end (left) to its start.
                Vector2 right = b.outline[index], left = b.outline[(index + 1) % b.outline.Length], along = (right - left).normalized;
                var outward = new Vector3(along.y, 0f, -along.x);
                float length = Vector2.Distance(left, right);
                solid.Panel(At(left, bottom), At(left, top), At(right, top), At(right, bottom), outward, default);

                bool street = System.Array.IndexOf(b.streetWalls, index) >= 0, front = index == b.frontWall;
                int columns = Mathf.Max(1, Mathf.RoundToInt(length / PanelWidth));
                bool blank = length < 1.5f;
                float room = top - floor;
                int floors = Mathf.Clamp(b.floors, 1, Mathf.Max(1, Mathf.FloorToInt(room / 2.3f)));
                float ground = floors == 1 ? room : kind == Kind.Shop ? Mathf.Clamp(room / floors * 1.15f, 2.8f, 4.3f) : room / floors;
                float upper = floors == 1 ? 0f : (room - ground) / (floors - 1);
                // A single tall storey keeps its door and windows a normal size, with bare wall above.
                float tallest = kind == Kind.Home ? 3.4f : 4.3f, bare = 0f;
                if (floors == 1 && room > tallest + 0.8f) { ground = tallest; bare = room - tallest; }

                int doorColumn = columns / 2 - (columns % 2 == 0 && Chance(seed, 5) < 0.5f ? 1 : 0);
                Rect foundation = FrontTiles.Uv(kind == Kind.Home ? FrontTiles.Foundation : FrontTiles.Wall, kind == Kind.Home ? FrontTiles.RoofRow : row);
                Rect plain = FrontTiles.Uv(FrontTiles.Wall, row);
                for (int c = 0; c < columns; c++)
                {
                    Vector2 l = Vector2.Lerp(left, right, (float)c / columns), r = Vector2.Lerp(left, right, (c + 1f) / columns);
                    Vector2 outside = (l + r) / 2f + new Vector2(outward.x, outward.z) * 0.4f;
                    Piece(bottom, floor, foundation);
                    float y = floor;
                    for (int f = 0; f < floors; f++)
                    {
                        float next = f == 0 ? floor + ground : y + upper;
                        bool hidden = blank || neighbours.Cover(b, outside, (y + next) / 2f);
                        int column = hidden ? FrontTiles.Wall
                            : kind == Kind.Home ? HomePiece(seed, index, c, f, front && c == doorColumn, front || street)
                            : kind == Kind.Shop ? ShopPiece(seed, index, c, f, front, street, doorColumn)
                            : OtherPiece(seed, index, c, f, front && c == doorColumn);
                        visible.tint.a = 0.004f + 0.99f * Chance(seed + index * 131, c, f + 77); // decides whether somebody has the light on
                        Piece(y, next, FrontTiles.Uv(column, row));
                        visible.tint.a = 1f;
                        if (column == FrontTiles.HomeDoor && kind == Kind.Home) AddStep((l + r) / 2f, along, outward, bottom, floor);
                        y = next;
                    }
                    if (bare > 0f) Piece(y, top, plain);

                    void Piece(float low, float high, Rect uv) => visible.Panel(At(l, low), At(l, high), At(r, high), At(r, low), outward, uv);
                }

                if (kind != Kind.Home && length > 1f && (street || front) && !neighbours.Cover(b, (left + right) / 2f + new Vector2(outward.x, outward.z) * 0.4f, top - 0.3f))
                    AddLedge(left, right, along, outward, top - CapHeight + 0.1f, kind == Kind.Shop ? 0.4f : 0.2f, kind == Kind.Shop ? 0.25f : 0.12f, Trim);
            }

            static int HomePiece(int seed, int wall, int column, int floor, bool door, bool front)
            {
                if (door && floor == 0) return FrontTiles.HomeDoor;
                float roll = Chance(seed + wall * 31, column, floor), style = Chance(seed, 1);
                if (!front)
                {
                    if (floor == 0 && roll > 0.94f) return FrontTiles.HomeBackDoor;
                    if (roll < 0.35f) return FrontTiles.Wall;
                    if (roll < 0.5f) return FrontTiles.HomeSmall;
                    return FrontTiles.HomeWindow;
                }
                if (roll < 0.06f) return FrontTiles.Wall;
                return style < 0.45f ? FrontTiles.HomeWindow : style < 0.75f ? FrontTiles.HomePair : FrontTiles.HomeShutters;
            }

            static int ShopPiece(int seed, int wall, int column, int floor, bool front, bool street, int doorColumn)
            {
                float roll = Chance(seed + wall * 31, column, floor);
                if (floor == 0)
                {
                    // One shop about every four panels, each with its own door.
                    if (front || street) return Mathf.Abs(column - doorColumn) % 4 == 0 ? FrontTiles.ShopDoor : FrontTiles.ShopWindow;
                    return roll < 0.12f ? FrontTiles.SteelDoor : roll < 0.35f ? FrontTiles.SmallWindow : FrontTiles.Wall;
                }
                if (!front && !street && roll < 0.35f) return FrontTiles.Wall;
                return Chance(seed, 2) < 0.4f ? FrontTiles.ArchedWindow : FrontTiles.Window;
            }

            static int OtherPiece(int seed, int wall, int column, int floor, bool door)
            {
                if (door && floor == 0) return FrontTiles.ShopDoor;
                float roll = Chance(seed + wall * 31, column, floor);
                if (floor == 0 && roll > 0.96f) return FrontTiles.SteelDoor;
                if (roll < 0.25f) return FrontTiles.Wall;
                return Chance(seed, 3) < 0.6f ? FrontTiles.WideWindow : FrontTiles.Window;
            }

            void AddStep(Vector2 middle, Vector2 along, Vector3 outward, float bottom, float top)
            {
                const float halfWidth = 0.8f, depth = 1.1f;
                Vector2 outward2 = new(outward.x, outward.z), l = middle - along * halfWidth, r = middle + along * halfWidth;
                Box(l, r, outward2 * depth, outward, bottom, top, FrontTiles.Uv(FrontTiles.Foundation, FrontTiles.RoofRow), true);
            }

            void AddLedge(Vector2 left, Vector2 right, Vector2 along, Vector3 outward, float top, float height, float depth, Rect look)
            {
                Vector2 outward2 = new(outward.x, outward.z);
                Box(left - along * depth * 0.5f, right + along * depth * 0.5f, outward2 * depth, outward, top - height, top, look, false);
            }

            // A box standing out from a wall. The side against the wall is left out.
            void Box(Vector2 l, Vector2 r, Vector2 depth, Vector3 outward, float low, float high, Rect uv, bool bumpInto)
            {
                Vector2 fl = l + depth, fr = r + depth;
                Vector3 side = new Vector3(r.x - l.x, 0f, r.y - l.y).normalized;
                foreach (Shape shape in bumpInto ? new[] { visible, solid } : new[] { visible })
                {
                    shape.Panel(At(fl, low), At(fl, high), At(fr, high), At(fr, low), outward, uv);
                    shape.Panel(At(l, low), At(l, high), At(fl, high), At(fl, low), -side, uv);
                    shape.Panel(At(fr, low), At(fr, high), At(r, high), At(r, low), side, uv);
                    shape.Panel(At(fl, high), At(l, high), At(r, high), At(fr, high), Vector3.up, uv);
                    shape.Panel(At(l, low), At(fl, low), At(fr, low), At(r, low), Vector3.down, uv);
                }
            }

            void AddFlatRoof(CityBuildings.Building b, Kind kind, float top, int pick)
            {
                fill.Clear();
                if (!Polygon.Fill(b.outline, fill)) Debug.LogWarning($"[Buildings] Odd outline near {b.outline[0]}, roof may be wrong");
                Rect tile = FrontTiles.Uv(kind == Kind.Home ? FrontTiles.Shingles + pick % 3 : FrontTiles.FlatRoof + pick % 3, FrontTiles.RoofRow);
                visible.Fill(b.outline, fill, top, tile.center);
                solid.Fill(b.outline, fill, top, default);
                // A dark metal cap along the top of the walls.
                for (int i = 0; i < b.outline.Length; i++)
                {
                    Vector2 right = b.outline[i], left = b.outline[(i + 1) % b.outline.Length], along = (right - left).normalized;
                    if (Vector2.Distance(left, right) > 0.8f) AddLedge(left, right, along, new Vector3(along.y, 0f, -along.x), top + 0.1f, CapHeight, kind == Kind.Home ? 0.3f : 0.14f, Cap);
                }
            }

            void AddPitchedRoof(CityBuildings.Building b, RoofPlan plan, int row, int pick)
            {
                const float thickness = 0.12f;
                float eave = b.groundHeight + plan.wallTop, peak = b.groundHeight + plan.ridgeTop;
                float slope = (plan.ridgeTop - plan.wallTop) / plan.halfSpan;
                float length = plan.halfLength + Overhang, span = plan.halfSpan + Overhang, low = eave - Overhang * slope;
                float ridge = plan.hipped ? length - span : length;
                Vector2 across = new(plan.ridge.y, -plan.ridge.x);
                Rect shingles = FrontTiles.Uv(FrontTiles.Shingles + pick % 3, FrontTiles.RoofRow);
                Rect trim = FrontTiles.Uv(FrontTiles.Trim, FrontTiles.RoofRow), wall = FrontTiles.Uv(FrontTiles.Wall, row);
                Vector3 Spot(float l, float s, float y) => At(plan.centre + plan.ridge * l + across * s, y);

                foreach (int side in new[] { -1, 1 })
                {
                    // Seen from outside each slope, left to right.
                    Slope(Spot(-side * length, side * span, low), Spot(-side * ridge, 0f, peak), Spot(side * ridge, 0f, peak), Spot(side * length, side * span, low));
                    if (plan.hipped) Slope(Spot(side * length, side * span, low), Spot(side * ridge, 0f, peak), Spot(side * ridge, 0f, peak), Spot(side * length, -side * span, low));
                    else
                    {
                        // The wall under the end of the ridge.
                        Vector3 outward = new Vector3(plan.ridge.x, 0f, plan.ridge.y) * side;
                        Vector3 a = Spot(side * plan.halfLength, side * plan.halfSpan, eave), c = Spot(side * plan.halfLength, -side * plan.halfSpan, eave);
                        Vector3 tip = Spot(side * plan.halfLength, 0f, peak);
                        visible.Triangle(a, tip, c, outward, wall);
                        solid.Triangle(a, tip, c, outward, wall);
                    }
                }
                // Closes the roof from below, where the outline does not fill the rectangle.
                visible.Panel(Spot(-plan.halfLength, plan.halfSpan, eave), Spot(plan.halfLength, plan.halfSpan, eave),
                              Spot(plan.halfLength, -plan.halfSpan, eave), Spot(-plan.halfLength, -plan.halfSpan, eave), Vector3.down, trim);

                void Slope(Vector3 lowLeft, Vector3 highLeft, Vector3 highRight, Vector3 lowRight)
                {
                    Vector3 up = (highLeft + highRight - lowLeft - lowRight) / 2f, normal = Vector3.Cross(up, lowRight - lowLeft).normalized;
                    int wide = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(lowLeft, lowRight) / RoofPanel)), high = Mathf.Max(1, Mathf.RoundToInt(up.magnitude / RoofPanel));
                    for (int i = 0; i < wide; i++)
                        for (int j = 0; j < high; j++)
                            visible.Panel(On(i, j), On(i, j + 1), On(i + 1, j + 1), On(i + 1, j), normal, shingles);
                    solid.Panel(lowLeft, highLeft, highRight, lowRight, normal, default);

                    // The underside and the edges.
                    Vector3 down = Vector3.down * thickness;
                    visible.Panel(lowRight + down, highRight + down, highLeft + down, lowLeft + down, -normal, trim);
                    Vector3 outward = new Vector3(normal.x, 0f, normal.z).normalized, sideways = (lowRight - lowLeft).normalized;
                    visible.Panel(lowLeft + down, lowLeft, lowRight, lowRight + down, outward, trim);
                    if (plan.hipped) return;
                    visible.Panel(highLeft + down, highLeft, lowLeft, lowLeft + down, -sideways, trim);
                    visible.Panel(lowRight + down, lowRight, highRight, highRight + down, sideways, trim);

                    Vector3 On(int i, int j) => Vector3.Lerp(Vector3.Lerp(lowLeft, lowRight, (float)i / wide), Vector3.Lerp(highLeft, highRight, (float)i / wide), (float)j / high);
                }
            }

            static Vector3 At(Vector2 p, float y) => new(p.x, y, p.y);
        }

        /// <summary>Finds walls hidden behind the building next door.</summary>
        public class Neighbours
        {
            const float Size = 50f;
            readonly Dictionary<(int, int), List<CityBuildings.Building>> squares = new();

            public Neighbours(CityBuildings.Building[] buildings)
            {
                foreach (CityBuildings.Building b in buildings)
                {
                    Vector2 min = b.outline[0], max = min;
                    foreach (Vector2 p in b.outline) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                    for (int x = Mathf.FloorToInt(min.x / Size); x <= Mathf.FloorToInt(max.x / Size); x++)
                        for (int y = Mathf.FloorToInt(min.y / Size); y <= Mathf.FloorToInt(max.y / Size); y++)
                        {
                            if (!squares.TryGetValue((x, y), out List<CityBuildings.Building> list)) squares[(x, y)] = list = new();
                            list.Add(b);
                        }
                }
            }

            public bool Cover(CityBuildings.Building self, Vector2 p, float height)
            {
                if (!squares.TryGetValue((Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.y / Size)), out List<CityBuildings.Building> list)) return false;
                foreach (CityBuildings.Building b in list)
                    if (b != self && b.groundHeight + b.height > height && b.Contains(p)) return true;
                return false;
            }
        }

        class Shape
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<Color32> tints = new();
            readonly List<int> triangles = new();

            /// <summary>For everything added from now on. Its alpha is for the lights in the windows, 1 is never lit.</summary>
            public Color tint = Color.white;

            /// <summary>Corners: bottom left, top left, top right, bottom right, seen from the front.</summary>
            public void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect uv)
            {
                int v = vertices.Count;
                Point(a, normal, uv.min);
                Point(b, normal, new Vector2(uv.xMin, uv.yMax));
                Point(c, normal, uv.max);
                Point(d, normal, new Vector2(uv.xMax, uv.yMin));
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Rect uv)
            {
                int v = vertices.Count;
                Point(a, normal, uv.min);
                Point(b, normal, new Vector2(uv.center.x, uv.yMax));
                Point(c, normal, new Vector2(uv.xMax, uv.yMin));
                triangles.AddRange(new[] { v, v + 1, v + 2 });
            }

            public void Fill(Vector2[] outline, List<int> fill, float height, Vector2 uv)
            {
                int first = vertices.Count;
                foreach (Vector2 p in outline) Point(new Vector3(p.x, height, p.y), Vector3.up, uv);
                foreach (int i in fill) triangles.Add(first + i);
            }

            void Point(Vector3 p, Vector3 normal, Vector2 uv)
            {
                vertices.Add(p);
                normals.Add(normal);
                uvs.Add(uv);
                tints.Add(new Color(tint.r / 1.25f, tint.g / 1.25f, tint.b / 1.25f, tint.a));
            }

            public Mesh ToMesh(string name, bool look)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                if (look)
                {
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uvs);
                    mesh.SetColors(tints);
                }
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
