using System;
using System.IO;
using System.IO.Compression;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Streaming
{
    /// <summary>
    /// One small square of the map: ground heights, water, and lists of what stands on it. The slicer in
    /// the editor writes these files and the game reads them. Positions are metres, x = east, y = north.
    /// </summary>
    public class MapChunk
    {
        public const float Size = 300f;
        /// <summary>Ground squares along one side. A power of two, because AdaptiveGrid needs that.</summary>
        public const int Squares = 128;
        /// <summary>Extra ground around the edge, because roads and sidewalks reach over it a little.</summary>
        public const int Margin = 7;
        public const int Points = Squares + 1, WidePoints = Points + Margin * 2;
        public const float Spacing = Size / Squares;
        public const int WaterSquares = 32, WaterPoints = WaterSquares + 1;
        public const float WaterSpacing = Size / WaterSquares;
        /// <summary>A deck less than this many metres above the ground counts as the same road surface.</summary>
        public const float SameLevel = 1.2f;
        const int Magic = 0x3259494C; // "LIY2"
        /// <summary>Area names are kept for squares of 50 m.</summary>
        public const int ZoneSquares = 6;

        public class Bridge
        {
            public Vector2 from, to;
            public float fromHeight, toHeight, width;
            public bool leftWall, rightWall;
            [Tooltip("No wall near this end, so side streets can join.")]
            public bool openFrom, openTo;
            [Tooltip("Everything here is on the bridge. Off when something also passes underneath.")]
            public bool nothingBelow;
            [Tooltip("Only one chunk builds the bridge. Its neighbours just need to know the height.")]
            public bool mine;
            [Tooltip("How far along each support stands, in metres.")]
            public float[] piers = Array.Empty<float>();

            public float HeightAt(Vector2 p)
            {
                Vector2 along = to - from;
                return Mathf.LerpUnclamped(fromHeight, toHeight, Vector2.Dot(p - from, along) / along.sqrMagnitude);
            }

            /// <summary>On the bridge, or less than this many metres beside it.</summary>
            public bool IsNear(Vector2 p, float beside)
            {
                Vector2 along = to - from;
                float length = along.magnitude, at = Vector2.Dot(p - from, along) / length;
                const float end = 0.3f; // a little extra, so nothing drops away right at the ends
                return at >= -end && at <= length + end && Mathf.Abs((p.x - from.x) * along.y - (p.y - from.y) * along.x) / length <= width / 2f + beside;
            }
        }

        public struct Strip
        {
            public float width;
            public bool roundStart, roundEnd;
            /// <summary>Which bridge it lies on, or -1 for the ground.</summary>
            public int bridge;
            /// <summary>Which street it is, in the manifest's list. 0 has no name.</summary>
            public short street;
            public Vector2[] points;
        }

        public struct Dash
        {
            public Vector2 from, to;
            public bool white;
            public int bridge;
        }

        public Vector2Int cell;
        public Vector2 Corner => new Vector2(cell.x, cell.y) * Size;
        /// <summary>WidePoints x WidePoints heights in centimetres, row by row from the south.</summary>
        public int[] heights = new int[WidePoints * WidePoints];
        /// <summary>Points x Points: the grass dips here so it never shows through a road.</summary>
        public bool[] underRoad = new bool[Points * Points];
        /// <summary>Squares x Squares: mown park grass.</summary>
        public bool[] park = new bool[Squares * Squares];
        /// <summary>Which big squares have water, and how high it is at their corners in centimetres. Null without water.</summary>
        public bool[] water;
        public int[] waterHeights;
        public Bridge[] bridges = Array.Empty<Bridge>();
        public Strip[] roads = Array.Empty<Strip>(), sidewalks = Array.Empty<Strip>(), crosswalks = Array.Empty<Strip>();
        public Dash[] dashes = Array.Empty<Dash>();
        /// <summary>The airport: runways and taxiways, and the lines painted on them.</summary>
        public Strip[] runways = Array.Empty<Strip>(), whiteLines = Array.Empty<Strip>(), yellowLines = Array.Empty<Strip>();
        /// <summary>Concrete, three corners at a time, clockwise.</summary>
        public Vector2[] concrete = Array.Empty<Vector2>();
        /// <summary>ZoneSquares x ZoneSquares: which area name, in the manifest's list.</summary>
        public byte[] zones = new byte[ZoneSquares * ZoneSquares];
        public CityBuildings.Building[] buildings = Array.Empty<CityBuildings.Building>();
        public CityScenery.Spot[] scenery = Array.Empty<CityScenery.Spot>();

        public static Vector2Int CellAt(Vector2 p) => new(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.y / Size));
        public static string FileName(Vector2Int cell) => $"c_{cell.x}_{cell.y}.bin";

        /// <summary>Metres. Also answers a little way outside the chunk.</summary>
        public float Ground(Vector2 p)
        {
            Vector2 at = (p - Corner) / Spacing + Vector2.one * Margin;
            float x = Mathf.Clamp(at.x, 0f, WidePoints - 1.001f), y = Mathf.Clamp(at.y, 0f, WidePoints - 1.001f);
            int i = (int)x, j = (int)y, k = j * WidePoints + i;
            float south = heights[k] + (heights[k + 1] - heights[k]) * (x - i), north = heights[k + WidePoints] + (heights[k + WidePoints + 1] - heights[k + WidePoints]) * (x - i);
            return (south + (north - south) * (y - j)) * 0.01f;
        }

        /// <summary>The ground, or the deck of a bridge when it has nothing below it or is hardly higher than the ground.</summary>
        public float Surface(Vector2 p)
        {
            foreach (Bridge b in bridges)
                if (b.IsNear(p, 0f) && (b.nothingBelow || Mathf.Abs(b.HeightAt(p) - Ground(p)) < SameLevel)) return b.HeightAt(p);
            return Ground(p);
        }

        /// <summary>The road height on a bridge, or on the ground with -1. Where two decks overlap almost level, the higher one.</summary>
        public float HeightOn(int bridge, Vector2 p)
        {
            if (bridge < 0) return Surface(p);
            float own = bridges[bridge].HeightAt(p), height = own;
            foreach (Bridge b in bridges)
                if (b.IsNear(p, 0f) && b.HeightAt(p) - own < 0.35f) height = Mathf.Max(height, b.HeightAt(p));
            return height;
        }

        /// <summary>How high the water is here. False on dry land.</summary>
        public bool WaterAt(Vector2 p, out float height)
        {
            height = 0f;
            if (water == null) return false;
            Vector2 at = (p - Corner) / WaterSpacing;
            int x = Mathf.Clamp((int)at.x, 0, WaterSquares - 1), y = Mathf.Clamp((int)at.y, 0, WaterSquares - 1), k = y * WaterPoints + x;
            if (!water[y * WaterSquares + x]) return false;
            float right = Mathf.Clamp01(at.x - x), up = Mathf.Clamp01(at.y - y);
            height = Mathf.Lerp(Mathf.Lerp(waterHeights[k], waterHeights[k + 1], right), Mathf.Lerp(waterHeights[k + WaterPoints], waterHeights[k + WaterPoints + 1], right), up) * 0.01f;
            return Ground(p) < height;
        }

        /// <summary>Frees the lists that are only needed for building. Ground, water, bridges, roads and names stay.</summary>
        public void LeaveOutWhatIsBuilt()
        {
            underRoad = park = null;
            sidewalks = crosswalks = whiteLines = yellowLines = null;
            concrete = null;
            dashes = null;
            buildings = null;
            scenery = null;
        }

        public byte[] ToBytes()
        {
            var packed = new MemoryStream();
            using (var zip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal, true))
            using (var w = new BinaryWriter(zip))
            {
                w.Write(Magic);
                w.Write(cell.x);
                w.Write(cell.y);
                WriteGrid(w, heights, WidePoints);
                WriteBits(w, underRoad);
                WriteBits(w, park);
                w.Write(water != null);
                if (water != null)
                {
                    WriteBits(w, water);
                    WriteGrid(w, waterHeights, WaterPoints);
                }
                WriteList(w, bridges, b =>
                {
                    Write(w, b.from);
                    Write(w, b.to);
                    w.Write(b.fromHeight);
                    w.Write(b.toHeight);
                    w.Write(b.width);
                    foreach (bool flag in new[] { b.leftWall, b.rightWall, b.openFrom, b.openTo, b.nothingBelow, b.mine }) w.Write(flag);
                    WriteList(w, b.piers, p => w.Write(p));
                });
                foreach (Strip[] list in new[] { roads, sidewalks, crosswalks, runways, whiteLines, yellowLines })
                    WriteList(w, list, s =>
                    {
                        w.Write(s.width);
                        w.Write(s.roundStart);
                        w.Write(s.roundEnd);
                        w.Write((short)s.bridge);
                        w.Write(s.street);
                        WriteList(w, s.points, p => Write(w, p));
                    });
                WriteList(w, concrete, p => Write(w, p));
                w.Write(zones);
                WriteList(w, dashes, d =>
                {
                    Write(w, d.from);
                    Write(w, d.to);
                    w.Write(d.white);
                    w.Write((short)d.bridge);
                });
                WriteList(w, buildings, b =>
                {
                    w.Write(b.height);
                    w.Write(b.groundHeight);
                    w.Write(b.floorHeight);
                    w.Write((byte)b.floors);
                    w.Write((byte)b.useCode);
                    w.Write(b.isHome);
                    w.Write(b.flatRoof);
                    w.Write((short)b.frontWall);
                    WriteList(w, b.streetWalls, i => w.Write((short)i));
                    WriteList(w, b.outline, p => Write(w, p));
                });
                WriteList(w, scenery, s =>
                {
                    w.Write((byte)s.kind);
                    w.Write(s.position.x);
                    w.Write(s.position.y);
                    w.Write(s.position.z);
                    w.Write(s.turn);
                    w.Write(s.size);
                });
            }
            return packed.ToArray();
        }

        public static MapChunk Read(byte[] file)
        {
            var plain = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(file), CompressionMode.Decompress)) zip.CopyTo(plain);
            plain.Position = 0;
            using var r = new BinaryReader(plain);
            if (r.ReadInt32() != Magic) throw new InvalidDataException("Not a map chunk");
            var chunk = new MapChunk { cell = new Vector2Int(r.ReadInt32(), r.ReadInt32()) };
            ReadGrid(r, chunk.heights, WidePoints);
            ReadBits(r, chunk.underRoad);
            ReadBits(r, chunk.park);
            if (r.ReadBoolean())
            {
                ReadBits(r, chunk.water = new bool[WaterSquares * WaterSquares]);
                ReadGrid(r, chunk.waterHeights = new int[WaterPoints * WaterPoints], WaterPoints);
            }
            chunk.bridges = ReadList(r, () => new Bridge
            {
                from = ReadPoint(r), to = ReadPoint(r), fromHeight = r.ReadSingle(), toHeight = r.ReadSingle(), width = r.ReadSingle(),
                leftWall = r.ReadBoolean(), rightWall = r.ReadBoolean(), openFrom = r.ReadBoolean(), openTo = r.ReadBoolean(), nothingBelow = r.ReadBoolean(), mine = r.ReadBoolean(), piers = ReadList(r, () => r.ReadSingle()),
            });
            Strip[] Strips() => ReadList(r, () => new Strip
            {
                width = r.ReadSingle(), roundStart = r.ReadBoolean(), roundEnd = r.ReadBoolean(), bridge = r.ReadInt16(), street = r.ReadInt16(), points = ReadList(r, () => ReadPoint(r)),
            });
            chunk.roads = Strips();
            chunk.sidewalks = Strips();
            chunk.crosswalks = Strips();
            chunk.runways = Strips();
            chunk.whiteLines = Strips();
            chunk.yellowLines = Strips();
            chunk.concrete = ReadList(r, () => ReadPoint(r));
            chunk.zones = r.ReadBytes(ZoneSquares * ZoneSquares);
            chunk.dashes = ReadList(r, () => new Dash { from = ReadPoint(r), to = ReadPoint(r), white = r.ReadBoolean(), bridge = r.ReadInt16() });
            chunk.buildings = ReadList(r, () => new CityBuildings.Building
            {
                address = "", height = r.ReadSingle(), groundHeight = r.ReadSingle(), floorHeight = r.ReadSingle(), floors = r.ReadByte(), useCode = r.ReadByte(),
                isHome = r.ReadBoolean(), flatRoof = r.ReadBoolean(), frontWall = r.ReadInt16(),
                streetWalls = ReadList(r, () => (int)r.ReadInt16()), outline = ReadList(r, () => ReadPoint(r)),
            });
            chunk.scenery = ReadList(r, () => new CityScenery.Spot
                { kind = r.ReadByte(), position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), turn = r.ReadSingle(), size = r.ReadSingle() });
            return chunk;
        }

        static void Write(BinaryWriter w, Vector2 p)
        {
            w.Write(p.x);
            w.Write(p.y);
        }

        static Vector2 ReadPoint(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());

        static void WriteList<T>(BinaryWriter w, T[] list, Action<T> write)
        {
            w.Write((ushort)list.Length);
            foreach (T item in list) write(item);
        }

        static T[] ReadList<T>(BinaryReader r, Func<T> read)
        {
            var list = new T[r.ReadUInt16()];
            for (int i = 0; i < list.Length; i++) list[i] = read();
            return list;
        }

        static void WriteBits(BinaryWriter w, bool[] bits)
        {
            for (int i = 0; i < bits.Length; i += 8)
            {
                int b = 0;
                for (int k = 0; k < 8 && i + k < bits.Length; k++) if (bits[i + k]) b |= 1 << k;
                w.Write((byte)b);
            }
        }

        static void ReadBits(BinaryReader r, bool[] bits)
        {
            for (int i = 0; i < bits.Length; i += 8)
            {
                int b = r.ReadByte();
                for (int k = 0; k < 8 && i + k < bits.Length; k++) bits[i + k] = (b & 1 << k) != 0;
            }
        }

        // Stores how far each height is from what its neighbours suggest. On smooth ground that is
        // almost always a tiny number, which packs very small.
        static void WriteGrid(BinaryWriter w, int[] grid, int side)
        {
            for (int k = 0; k < grid.Length; k++)
            {
                int d = grid[k] - Guess(grid, k, side);
                uint z = (uint)(d << 1 ^ d >> 31);
                for (; z > 127; z >>= 7) w.Write((byte)(z & 127 | 128));
                w.Write((byte)z);
            }
        }

        static void ReadGrid(BinaryReader r, int[] grid, int side)
        {
            for (int k = 0; k < grid.Length; k++)
            {
                uint z = 0;
                for (int shift = 0; ; shift += 7)
                {
                    uint b = r.ReadByte();
                    z |= (b & 127) << shift;
                    if (b < 128) break;
                }
                grid[k] = Guess(grid, k, side) + ((int)(z >> 1) ^ -(int)(z & 1));
            }
        }

        static int Guess(int[] grid, int k, int side)
        {
            bool first = k % side == 0;
            if (k < side) return first ? 0 : grid[k - 1];
            return first ? grid[k - side] : grid[k - 1] + grid[k - side] - grid[k - side - 1];
        }
    }
}
