using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// The whole city as a flat map: roads joined up at their junctions for the GPS, water, and names. One
    /// small file per city, made by CityMapMaker from the finished chunks. x = east, y = north, in metres.
    /// </summary>
    public class CityMap
    {
        public enum Kind : byte { Street, Main, Small, Ramp, Highway, Private }
        public enum PlaceKind : byte { Area, Landmark, Police, Gas, Diner, Transit, Clothing }

        /// <summary>A piece of road from one junction to the next.</summary>
        public class Road
        {
            public int from, to;
            public int street;
            public float width, length;
            public Kind kind;
            /// <summary>Cars go from the first point to the last.</summary>
            public bool oneWay;
            /// <summary>Not joined to the rest of the city. Drawn, but the GPS leaves it alone.</summary>
            public bool island;
            public Vector2[] points;
            /// <summary>The corners of the box around it.</summary>
            public Vector2 low, high;
        }

        public class Place
        {
            public string name;
            public Vector2 at;
            /// <summary>Metres from the middle to the edge, for areas.</summary>
            public float size;
            public PlaceKind kind;
        }

        const int Magic = 0x3150594C; // "LYP1"

        public string[] streets = Array.Empty<string>();
        public Vector2[] junctions = Array.Empty<Vector2>();
        public Road[] roads = Array.Empty<Road>();
        public Place[] places = Array.Empty<Place>();
        /// <summary>How deep the water is, row by row over the bounds. From 128 it is wet. The shore runs between the spots.</summary>
        public byte[] water = Array.Empty<byte>();
        public int waterWide, waterHigh;
        /// <summary>Where the map is, as long rows.</summary>
        public Rect[] land = Array.Empty<Rect>();
        public Rect bounds;

        public byte[] ToBytes()
        {
            var packed = new MemoryStream();
            using (var zip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal, true))
            using (var w = new BinaryWriter(zip))
            {
                w.Write(Magic);
                List(streets, w.Write);
                List(junctions, Point);
                List(roads, r =>
                {
                    w.Write(r.from);
                    w.Write(r.to);
                    w.Write((short)r.street);
                    w.Write(r.width);
                    w.Write((byte)r.kind);
                    w.Write(r.oneWay);
                    w.Write(r.island);
                    List(r.points, Point);
                });
                List(places, p => { w.Write(p.name); Point(p.at); w.Write(p.size); w.Write((byte)p.kind); });
                w.Write(waterWide);
                w.Write(waterHigh);
                w.Write(water);
                List(land, Box);
                Box(bounds);

                void Point(Vector2 p) { w.Write(p.x); w.Write(p.y); }
                void Box(Rect r) { Point(r.position); Point(r.size); }
                void List<T>(T[] list, Action<T> write) { w.Write(list.Length); foreach (T item in list) write(item); }
            }
            return packed.ToArray();
        }

        public static CityMap Read(byte[] file)
        {
            var plain = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(file), CompressionMode.Decompress)) zip.CopyTo(plain);
            plain.Position = 0;
            using var r = new BinaryReader(plain);
            if (r.ReadInt32() != Magic) throw new InvalidDataException("Not a city map");
            var map = new CityMap
            {
                streets = List(r.ReadString),
                junctions = List(Point),
                roads = List(() => new Road
                {
                    from = r.ReadInt32(), to = r.ReadInt32(), street = r.ReadInt16(), width = r.ReadSingle(), kind = (Kind)r.ReadByte(),
                    oneWay = r.ReadBoolean(), island = r.ReadBoolean(), points = List(Point),
                }),
                places = List(() => new Place { name = r.ReadString(), at = Point(), size = r.ReadSingle(), kind = (PlaceKind)r.ReadByte() }),
                waterWide = r.ReadInt32(), waterHigh = r.ReadInt32(),
            };
            map.water = r.ReadBytes(map.waterWide * map.waterHigh);
            map.land = List(Box);
            map.bounds = Box();
            foreach (Road road in map.roads)
            {
                (road.low, road.high) = (road.points[0], road.points[0]);
                for (int i = 1; i < road.points.Length; i++)
                {
                    road.length += Vector2.Distance(road.points[i - 1], road.points[i]);
                    (road.low, road.high) = (Vector2.Min(road.low, road.points[i]), Vector2.Max(road.high, road.points[i]));
                }
            }
            return map;

            Vector2 Point() => new(r.ReadSingle(), r.ReadSingle());
            Rect Box() => new(Point(), Point());
            T[] List<T>(Func<T> read)
            {
                var list = new T[r.ReadInt32()];
                for (int i = 0; i < list.Length; i++) list[i] = read();
                return list;
            }
        }
    }
}
