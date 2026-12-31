using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// How high the ground, the roads and the bridges are at any spot in Ypsi.
    /// Inside the web game's map this reads data/height.png. Outside it, the same hill and river
    /// shapes carry on (from tools/prep_map.py). The river's path is real. The hills are estimates.
    /// </summary>
    class GroundHeights
    {
        public const float WaterLevel = -6f;
        const float Cell = 2f, EdgeBlend = 60f, FarBank = 500f;

        public class Bridge
        {
            public string name;
            public Vector2 from, to;
            public float width, roadWidth, fromHeight, toHeight;

            public bool Covers(Vector2 p, out float height) => IsNear(p, 0f, out height);

            /// <summary>On the bridge, or less than this many metres beside it.</summary>
            public bool IsNear(Vector2 p, float beside, out float height)
            {
                Vector2 along = to - from;
                float length = along.magnitude, t = Vector2.Dot(p - from, along) / (length * length);
                float side = Mathf.Abs((p.x - from.x) * along.y - (p.y - from.y) * along.x) / length;
                height = Mathf.Lerp(fromHeight, toHeight, t);
                const float end = 0.3f; // a little extra, so nothing drops away right at the ends
                return t * length >= -end && t * length <= length + end && side <= width / 2f + beside;
            }
        }

        readonly float[] heights;
        readonly int columns, rows;
        readonly float west, east, north, south;
        readonly Vector2[] river;

        public List<Bridge> Bridges { get; } = new();
        public Vector2[] WestBank { get; }
        public Vector2[] EastBank { get; }

        public GroundHeights()
        {
            JObject world = MapFiles.ReadWorld();
            JToken bounds = world["bounds"];
            west = (float)bounds[0];
            north = -(float)bounds[1];
            east = (float)bounds[2];
            south = -(float)bounds[3];

            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(MapFiles.WebPath("data/height.png")));
            columns = picture.width;
            rows = picture.height;
            heights = picture.GetPixels32().Select(c => (c.r * 256 + c.g) / 65535f * 48f - 12f).ToArray();
            Object.DestroyImmediate(picture);

            WestBank = Extend(MapFiles.Points(world["west"]));
            EastBank = Extend(MapFiles.Points(world["east"]));
            river = WestBank.Concat(EastBank.Reverse()).ToArray();
            ReadBridges(world);
        }

        /// <summary>The road surface: a bridge if there is one here, otherwise the ground.</summary>
        public float Road(Vector2 p)
        {
            foreach (Bridge b in Bridges)
                if (b.Covers(p, out float height)) return height;
            return Ground(p);
        }

        public float Ground(Vector2 p)
        {
            float outside = Mathf.Max(west - p.x, p.x - east, south - p.y, p.y - north);
            if (outside <= 0f) return FromMap(p);
            return Mathf.Lerp(FromMap(p), FromShape(p), Mathf.SmoothStep(0f, 1f, outside / EdgeBlend));
        }

        float FromMap(Vector2 p)
        {
            // Unity's pictures start at the bottom row, which is the south edge.
            float x = Mathf.Clamp((p.x - west) / Cell - 0.5f, 0f, columns - 1.001f);
            float y = Mathf.Clamp((p.y - south) / Cell - 0.5f, 0f, rows - 1.001f);
            int i = (int)x, j = (int)y, k = j * columns + i;
            return Mathf.Lerp(Mathf.Lerp(heights[k], heights[k + 1], x - i),
                              Mathf.Lerp(heights[k + columns], heights[k + columns + 1], x - i), y - j);
        }

        // The same recipe tools/prep_map.py used to make height.png.
        float FromShape(Vector2 p)
        {
            // South of the map the river doubles back, so measure from where it leaves the map.
            float toRiver = BankX(Mathf.Clamp(p.y, south, north)) - p.x, z = -p.y;
            float hill = toRiver > 0f
                ? 5.2f * Step(15f, 95f, toRiver) + 16.5f * Step(230f, 1010f, toRiver) + 0.9f * Step(330f, 620f, z)
                : 3.6f * Step(260f, 620f, -toRiver) - 2.2f * Step(230f, 620f, z);

            float bank = DistanceToRiver(p, out bool inRiver);
            if (inRiver) return WaterLevel - 2f * Step(0f, 7f, bank);
            float low = Mathf.Min(hill, -4.2f);
            float land = Mathf.Lerp(low, hill, Step(1f, 24f, bank - 15f));
            return Mathf.Lerp(WaterLevel, land, Step(0f, 6.5f, bank));
        }

        static float Step(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        float BankX(float y)
        {
            for (int i = 1; i < WestBank.Length; i++)
            {
                Vector2 a = WestBank[i - 1], b = WestBank[i];
                if (y <= Mathf.Max(a.y, b.y) && y >= Mathf.Min(a.y, b.y) && a.y != b.y) return Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
            }
            return y > WestBank[0].y ? WestBank[0].x : WestBank[^1].x;
        }

        float DistanceToRiver(Vector2 p, out bool inside)
        {
            inside = false;
            float best = float.MaxValue;
            for (int i = 0, j = river.Length - 1; i < river.Length; j = i++)
            {
                Vector2 a = river[j], b = river[i], along = b - a;
                if (a.y > p.y != b.y > p.y && p.x < along.x * (p.y - a.y) / along.y + a.x) inside = !inside;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, (a + along * t - p).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        static Vector2[] Extend(List<Vector2> bank)
        {
            Vector2 start = bank[0] + (bank[0] - bank[3]).normalized * FarBank;
            Vector2 end = bank[^1] + (bank[^1] - bank[^4]).normalized * FarBank;
            return bank.Prepend(start).Append(end).ToArray();
        }

        // ground.json holds the web game's corrected bridge ends. Some bridges have a flat part, then a slope.
        void ReadBridges(JObject world)
        {
            JObject ground = JObject.Parse(File.ReadAllText(MapFiles.WebPath("data/ground.json")));
            foreach (JToken entry in ground["fix"]["bridges"])
            {
                JToken original = world["bridges"][(int)entry[0]], fix = entry[1];
                if ((string)original["k"] != "road") continue; // the railroad is not in the game yet

                var bridge = new Bridge
                {
                    name = (string)original["n"],
                    from = Point(fix["a"]),
                    to = Point(fix["b"]),
                    width = (float)fix["w"],
                    roadWidth = (float)fix["road"],
                    fromHeight = (float)fix["ya"],
                    toHeight = (float)fix["yb"],
                };
                if (fix["mid"] is JArray mid)
                {
                    Bridges.Add(new Bridge
                    {
                        name = bridge.name, width = bridge.width, roadWidth = bridge.roadWidth,
                        from = bridge.from, fromHeight = bridge.fromHeight,
                        to = Point(mid), toHeight = (float)mid[2],
                    });
                    bridge.from = Point(mid);
                    bridge.fromHeight = (float)mid[2];
                }
                Bridges.Add(bridge);
            }
        }

        static Vector2 Point(JToken p) => new((float)p[0], -(float)p[1]);
    }
}
