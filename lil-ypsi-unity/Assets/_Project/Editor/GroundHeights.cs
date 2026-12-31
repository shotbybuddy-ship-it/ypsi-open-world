using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LilYpsi.Streaming;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// How high the ground and the water are at any spot in the city and the township, on one big grid.
    /// In the middle (the web game's map) this is data/height.png, unchanged: the river's path is real and
    /// the hills are estimates. Everywhere else the heights are real, from the U.S. Geological Survey, and
    /// they are bent a little near the old map so that the two meet.
    /// </summary>
    class GroundHeights
    {
        /// <summary>The Huron River in the middle of the map.</summary>
        public const float WaterLevel = -6f;

        /// <summary>The web game's map.</summary>
        public static readonly Rect OldMap = Rect.MinMaxRect(-1380f, -820f, 580f, 640f);

        // Depot Town is 0 in the game. This makes the real heights match the old map on average.
        const float SeaLevel = 217.3f;
        const float Bend = 400f, Seam = 40f, Shore = 25f, Bank = 10f;
        const float Spacing = MapChunk.Spacing, OldCell = 2f;
        const int Step = MapChunk.Squares / MapChunk.WaterSquares; // small squares in one water square

        // The grid in chunks. One chunk bigger than the download on every side.
        static readonly Vector2Int First = new(-23, -30), Across = new(55, 43);
        readonly int columns = Across.x * MapChunk.Squares + 1, rows = Across.y * MapChunk.Squares + 1;
        readonly int waterColumns = Across.x * MapChunk.WaterSquares + 1, waterRows = Across.y * MapChunk.WaterSquares + 1;
        readonly Vector2 corner = (Vector2)First * MapChunk.Size;

        readonly float[] heights, water;
        readonly bool[] wet;
        readonly byte[] inside; // 0 land, 1 pond, 2 lake or river
        readonly float[] oldHeights;
        readonly int oldColumns, oldRows;

        public GroundHeights(RawMap map)
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(MapFiles.WebPath("data/height.png")));
            oldColumns = picture.width;
            oldRows = picture.height;
            oldHeights = picture.GetPixels32().Select(c => (c.r * 256 + c.g) / 65535f * 48f - 12f).ToArray();
            UnityEngine.Object.DestroyImmediate(picture);
            heights = new float[columns * rows];
            water = Enumerable.Repeat(float.NaN, waterColumns * waterRows).ToArray();
            inside = new byte[columns * rows];
            wet = new bool[water.Length];
            if (ReadSaved()) return;

            var real = new RealHeights();
            float[] difference = Differences(real);
            Parallel.For(0, rows, j =>
            {
                for (int i = 0; i < columns; i++)
                {
                    Vector2 p = At(i, j);
                    float away = Away(p);
                    heights[j * columns + i] = away <= 0f ? OldGround(p) : real.At(p) - SeaLevel + Correction(difference, p, away);
                }
            });

            var shore = Enumerable.Repeat(float.MaxValue, columns * rows).ToArray();
            foreach (RawMap.Area area in map.water) AddWater(area, shore);
            foreach ((int k, Vector2 p) in WaterCorners(OldMap))
                if (OldGround(p) < WaterLevel - 0.05f) water[k] = WaterLevel;
            SpreadWater();
            Dig(shore);

            // Join the two maps.
            Parallel.For(0, rows, j =>
            {
                for (int i = 0; i < columns; i++)
                {
                    Vector2 p = At(i, j);
                    float away = Away(p);
                    if (away > 0f && away < Seam) heights[j * columns + i] = Mathf.Lerp(OldGround(p), heights[j * columns + i], Mathf.SmoothStep(0f, 1f, away / Seam));
                }
            });
            FindWet().CopyTo(wet, 0);
            Save();
        }

        // Working all this out takes a minute, so the answer is kept until this code or the map changes.
        const string Saved = "MapDownloads/ground.saved";

        static string Fingerprint() => string.Join("|", new[] { "Assets/_Project/Editor/GroundHeights.cs", "Assets/_Project/Editor/RawMap.cs", MapFiles.WebPath("data/height.png") }
            .Select(f => Hash128.Compute(File.ReadAllBytes(f)).ToString()).Concat(Directory.GetFiles("MapDownloads").Where(f => !f.EndsWith(".saved")).OrderBy(f => f).Select(f => f + new FileInfo(f).Length + File.GetLastWriteTimeUtc(f).Ticks)));

        bool ReadSaved()
        {
            if (!File.Exists(Saved)) return false;
            using var r = new BinaryReader(new BufferedStream(File.OpenRead(Saved), 1 << 20));
            if (r.ReadString() != Fingerprint()) return false;
            Buffer.BlockCopy(r.ReadBytes(heights.Length * 4), 0, heights, 0, heights.Length * 4);
            Buffer.BlockCopy(r.ReadBytes(water.Length * 4), 0, water, 0, water.Length * 4);
            Buffer.BlockCopy(r.ReadBytes(inside.Length), 0, inside, 0, inside.Length);
            Buffer.BlockCopy(r.ReadBytes(wet.Length), 0, wet, 0, wet.Length);
            return true;
        }

        void Save()
        {
            using var w = new BinaryWriter(File.Create(Saved));
            w.Write(Fingerprint());
            foreach ((Array list, int bytes) in new (Array, int)[] { (heights, heights.Length * 4), (water, water.Length * 4), (inside, inside.Length), (wet, wet.Length) })
            {
                var plain = new byte[bytes];
                Buffer.BlockCopy(list, 0, plain, 0, bytes);
                w.Write(plain);
            }
        }

        Vector2 At(int i, int j) => corner + new Vector2(i, j) * Spacing;

        /// <summary>Metres outside the old map. Zero inside.</summary>
        public static float Away(Vector2 p) =>
            new Vector2(Mathf.Max(OldMap.xMin - p.x, 0f, p.x - OldMap.xMax), Mathf.Max(OldMap.yMin - p.y, 0f, p.y - OldMap.yMax)).magnitude;

        public float Ground(Vector2 p)
        {
            Vector2 at = (p - corner) / Spacing;
            float x = Mathf.Clamp(at.x, 0f, columns - 1.001f), y = Mathf.Clamp(at.y, 0f, rows - 1.001f);
            int i = (int)x, j = (int)y, k = j * columns + i;
            return Mathf.Lerp(Mathf.Lerp(heights[k], heights[k + 1], x - i), Mathf.Lerp(heights[k + columns], heights[k + columns + 1], x - i), y - j);
        }

        /// <summary>In a lake, a pond or the river.</summary>
        public bool InWater(Vector2 p)
        {
            Vector2 at = (p - corner) / Spacing;
            return UnderWater(Mathf.Clamp(Mathf.RoundToInt(at.x), 0, columns - 1), Mathf.Clamp(Mathf.RoundToInt(at.y), 0, rows - 1));
        }

        bool UnderWater(int i, int j)
        {
            int k = j * columns + i;
            if (inside[k] > 0) return true;
            if (Away(At(i, j)) >= Seam) return false;
            // Where the maps meet, low ground is under water only beside the river. A pond just outside the old
            // map has its own height, and must not spread over streets that happen to lie lower.
            float level = Level(i, j);
            return level < WaterLevel + 1f && heights[k] < level - 0.02f;
        }

        /// <summary>In water, or a few metres from it.</summary>
        public bool NearWater(Vector2 p) => new[] { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right }.Any(d => InWater(p + d * 4f));

        /// <summary>Lowers the ground so it stays below something, such as the deck of a bridge.</summary>
        public void KeepBelow(Rect area, Func<Vector2, float> most)
        {
            for (int j = Mathf.Max(0, Mathf.CeilToInt((area.yMin - corner.y) / Spacing)); j < rows && At(0, j).y <= area.yMax; j++)
                for (int i = Mathf.Max(0, Mathf.CeilToInt((area.xMin - corner.x) / Spacing)); i < columns && At(i, j).x <= area.xMax; i++)
                    heights[j * columns + i] = Mathf.Min(heights[j * columns + i], most(At(i, j)));
        }

        /// <summary>Lifts the ground along a road or path that runs close to water, so the water always stays below it.</summary>
        public void KeepDry(Vector2[] line, float half, float above, Func<Vector2, bool> leave)
        {
            const float slope = 0.5f, reach = 3f;
            foreach ((Vector2 at, _, _) in BigMap.Along(line, 1.5f))
            {
                Vector2 low = (at - Vector2.one * (half + reach) - corner) / Spacing, high = (at + Vector2.one * (half + reach) - corner) / Spacing;
                if (!Wet((int)low.x, (int)low.y) && !Wet((int)high.x, (int)low.y) && !Wet((int)low.x, (int)high.y) && !Wet((int)high.x, (int)high.y) && !Wet((int)(low.x + high.x) / 2, (int)(low.y + high.y) / 2)) continue;
                for (int j = Mathf.Max(1, Mathf.CeilToInt(low.y)); j <= Mathf.Min(rows - 2, high.y); j++)
                    for (int i = Mathf.Max(1, Mathf.CeilToInt(low.x)); i <= Mathf.Min(columns - 2, high.x); i++)
                    {
                        Vector2 p = At(i, j);
                        if (Away(p) <= 0f || !Wet(i, j) && !Wet(i - 1, j) && !Wet(i, j - 1) && !Wet(i - 1, j - 1) || leave(p)) continue;
                        float least = Level(i, j) + above - Mathf.Max(0f, Vector2.Distance(at, p) - half) * slope;
                        if (heights[j * columns + i] < least) heights[j * columns + i] = least;
                    }
            }

            // Is water drawn in the square with this point in its south-west corner?
            bool Wet(int i, int j) => i >= 0 && j >= 0 && i < columns - 1 && j < rows - 1 && wet[j / Step * waterColumns + i / Step];
        }

        /// <summary>Changes the ground in a small area. The function gets a spot and its height, and answers with the new height.</summary>
        public void Shape(Rect area, Func<Vector2, float, float> change)
        {
            for (int j = Mathf.Max(0, Mathf.CeilToInt((area.yMin - corner.y) / Spacing)); j < rows && At(0, j).y <= area.yMax; j++)
                for (int i = Mathf.Max(0, Mathf.CeilToInt((area.xMin - corner.x) / Spacing)); i < columns && At(i, j).x <= area.xMax; i++)
                    if (Away(At(i, j)) > 0f) heights[j * columns + i] = change(At(i, j), heights[j * columns + i]);
        }

        /// <summary>Copies one chunk's piece of the grid.</summary>
        public void Fill(MapChunk chunk)
        {
            Vector2Int from = (chunk.cell - First) * MapChunk.Squares - Vector2Int.one * MapChunk.Margin;
            for (int j = 0; j < MapChunk.WidePoints; j++)
                for (int i = 0; i < MapChunk.WidePoints; i++)
                    chunk.heights[j * MapChunk.WidePoints + i] = Mathf.RoundToInt(heights[(from.y + j) * columns + from.x + i] * 100f);

            Vector2Int first = (chunk.cell - First) * MapChunk.WaterSquares;
            var squares = new bool[MapChunk.WaterSquares * MapChunk.WaterSquares];
            for (int j = 0; j < MapChunk.WaterSquares; j++)
                for (int i = 0; i < MapChunk.WaterSquares; i++)
                    squares[j * MapChunk.WaterSquares + i] = wet[(first.y + j) * waterColumns + first.x + i];
            if (!squares.Any(s => s)) return;
            chunk.water = squares;
            chunk.waterHeights = new int[MapChunk.WaterPoints * MapChunk.WaterPoints];
            for (int j = 0; j < MapChunk.WaterPoints; j++)
                for (int i = 0; i < MapChunk.WaterPoints; i++)
                {
                    float h = water[(first.y + j) * waterColumns + first.x + i];
                    chunk.waterHeights[j * MapChunk.WaterPoints + i] = float.IsNaN(h) ? 0 : Mathf.RoundToInt(h * 100f);
                }
        }

        float OldGround(Vector2 p)
        {
            // Unity's pictures start at the bottom row, which is the south edge.
            float x = Mathf.Clamp((p.x - OldMap.xMin) / OldCell - 0.5f, 0f, oldColumns - 1.001f);
            float y = Mathf.Clamp((p.y - OldMap.yMin) / OldCell - 0.5f, 0f, oldRows - 1.001f);
            int i = (int)x, j = (int)y, k = j * oldColumns + i;
            return Mathf.Lerp(Mathf.Lerp(oldHeights[k], oldHeights[k + 1], x - i),
                              Mathf.Lerp(oldHeights[k + oldColumns], oldHeights[k + oldColumns + 1], x - i), y - j);
        }

        // ---- Where the old map and the real heights meet ----

        const float EdgeStep = 10f;
        static readonly float EdgeLength = (OldMap.width + OldMap.height) * 2f;

        // How much higher the old map is than the real ground, all the way around its edge.
        float[] Differences(RealHeights real)
        {
            int count = Mathf.RoundToInt(EdgeLength / EdgeStep);
            var raw = new float[count];
            var known = new bool[count];
            for (int n = 0; n < count; n++)
            {
                Vector2 p = OnEdge(n * EdgeStep);
                float old = OldGround(p);
                known[n] = old > WaterLevel + 1.5f; // the river bed is not a good place to compare
                raw[n] = old - (real.At(p) - SeaLevel);
            }
            return Enumerable.Range(0, count).Select(n =>
            {
                float sum = 0f, total = 0f;
                for (int k = -30; k <= 30; k++)
                {
                    int m = (n + k + count) % count;
                    float weight = known[m] ? Mathf.Exp(-k * k / 50f) + 1e-5f : 0f;
                    sum += raw[m] * weight;
                    total += weight;
                }
                return total > 0f ? sum / total : 0f;
            }).ToArray();
        }

        static Vector2 OnEdge(float s)
        {
            if (s < OldMap.width) return new Vector2(OldMap.xMin + s, OldMap.yMin);
            s -= OldMap.width;
            if (s < OldMap.height) return new Vector2(OldMap.xMax, OldMap.yMin + s);
            s -= OldMap.height;
            return s < OldMap.width ? new Vector2(OldMap.xMax - s, OldMap.yMax) : new Vector2(OldMap.xMin, OldMap.yMax - (s - OldMap.width));
        }

        static float Correction(float[] difference, Vector2 p, float away)
        {
            if (away >= Bend) return 0f;
            var q = new Vector2(Mathf.Clamp(p.x, OldMap.xMin, OldMap.xMax), Mathf.Clamp(p.y, OldMap.yMin, OldMap.yMax));
            float s = q.y <= OldMap.yMin ? q.x - OldMap.xMin
                : q.x >= OldMap.xMax ? OldMap.width + q.y - OldMap.yMin
                : q.y >= OldMap.yMax ? OldMap.width + OldMap.height + OldMap.xMax - q.x
                : OldMap.width * 2f + OldMap.height + OldMap.yMax - q.y;
            float n = s / EdgeStep;
            int a = (int)n % difference.Length, b = (a + 1) % difference.Length;
            return Mathf.Lerp(difference[a], difference[b], n - (int)n) * (1f - Mathf.SmoothStep(0f, 1f, away / Bend));
        }

        // ---- Lakes, ponds and the river ----

        IEnumerable<(int k, Vector2 p)> WaterCorners(Rect area)
        {
            for (int j = Mathf.Max(0, Mathf.CeilToInt((area.yMin - corner.y) / MapChunk.WaterSpacing)); j < waterRows; j++)
            {
                float y = corner.y + j * MapChunk.WaterSpacing;
                if (y > area.yMax) yield break;
                for (int i = Mathf.Max(0, Mathf.CeilToInt((area.xMin - corner.x) / MapChunk.WaterSpacing)); i < waterColumns; i++)
                {
                    float x = corner.x + i * MapChunk.WaterSpacing;
                    if (x > area.xMax) break;
                    yield return (j * waterColumns + i, new Vector2(x, y));
                }
            }
        }

        void AddWater(RawMap.Area area, float[] shore)
        {
            Rect box = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            foreach (List<Vector2> ring in area.rings)
            {
                Rect r = RawMap.Around(ring);
                box = Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax));
            }
            int low = Mathf.Max(0, Mathf.CeilToInt((box.yMin - corner.y) / Spacing)), high = Mathf.Min(rows - 1, Mathf.FloorToInt((box.yMax - corner.y) / Spacing));
            if (low > high || box.xMax < corner.x || box.xMin > At(columns - 1, 0).x) return;

            // Fill row by row, between each pair of edges.
            var found = new List<float>();
            var cells = new List<int>();
            for (int j = low; j <= high; j++)
            {
                float y = At(0, j).y;
                found.Clear();
                foreach (List<Vector2> ring in area.rings)
                    for (int a = 0, b = ring.Count - 1; a < ring.Count; b = a++)
                        if (ring[a].y > y != ring[b].y > y) found.Add((ring[b].x - ring[a].x) * (y - ring[a].y) / (ring[b].y - ring[a].y) + ring[a].x);
                found.Sort();
                for (int n = 0; n + 1 < found.Count; n += 2)
                    for (int i = Mathf.Max(0, Mathf.CeilToInt((found[n] - corner.x) / Spacing)); i < columns && At(i, j).x <= found[n + 1]; i++)
                        if (Away(At(i, j)) > 0f) cells.Add(j * columns + i);
            }
            if (cells.Count < 12) return; // smaller than about 60 square metres

            // Still water is flat. The river drops slowly, so it keeps the height measured nearby.
            float[] sorted = cells.Where((_, n) => n % Mathf.Max(1, cells.Count / 2000) == 0).Select(k => heights[k]).OrderBy(h => h).ToArray();
            bool flows = area.kind == "river" || sorted[sorted.Length * 9 / 10] - sorted[sorted.Length / 10] > 0.6f && cells.Count > 4000;
            float level = sorted[sorted.Length / 4];
            foreach (int k in cells)
            {
                inside[k] = (byte)(cells.Count < 550 ? 1 : 2); // ponds are shallow
                int i = k % columns, j = k / columns;
                if (i % Step != 0 || j % Step != 0) continue;
                float away = Away(At(i, j)), here = flows ? Mathf.Lerp(WaterLevel, heights[k], Mathf.SmoothStep(0f, 1f, away / Bend)) : level;
                water[j / Step * waterColumns + i / Step] = here;
            }
            if (!cells.Any(k => k % columns % Step == 0 && k / columns % Step == 0))
                water[cells[0] / columns / Step * waterColumns + cells[0] % columns / Step] = level;

            foreach (List<Vector2> ring in area.rings)
                for (int a = 0, b = ring.Count - 1; a < ring.Count; b = a++) NearShore(ring[a], ring[b], shore);
            if (flows) Smooth(box);
        }

        void NearShore(Vector2 a, Vector2 b, float[] shore)
        {
            Vector2 along = b - a, low = (Vector2.Min(a, b) - Vector2.one * Shore - corner) / Spacing, high = (Vector2.Max(a, b) + Vector2.one * Shore - corner) / Spacing;
            for (int j = Mathf.Max(0, Mathf.CeilToInt(low.y)); j <= Mathf.Min(rows - 1, high.y); j++)
                for (int i = Mathf.Max(0, Mathf.CeilToInt(low.x)); i <= Mathf.Min(columns - 1, high.x); i++)
                {
                    Vector2 p = At(i, j) - a;
                    float d = (p - along * Mathf.Clamp01(Vector2.Dot(p, along) / Mathf.Max(along.sqrMagnitude, 1e-6f))).magnitude;
                    if (d < shore[j * columns + i]) shore[j * columns + i] = d;
                }
        }

        void Smooth(Rect box)
        {
            const int reach = 5;
            (int k, Vector2 p)[] cells = WaterCorners(box).Where(c => !float.IsNaN(water[c.k])).ToArray();
            for (int pass = 0; pass < 3; pass++)
            {
                var next = new float[cells.Length];
                Parallel.For(0, cells.Length, n =>
                {
                    int x = cells[n].k % waterColumns, y = cells[n].k / waterColumns, count = 0;
                    float sum = 0f;
                    for (int j = Mathf.Max(0, y - reach); j <= Mathf.Min(waterRows - 1, y + reach); j++)
                        for (int i = Mathf.Max(0, x - reach); i <= Mathf.Min(waterColumns - 1, x + reach); i++)
                        {
                            float h = water[j * waterColumns + i];
                            if (float.IsNaN(h) || Mathf.Abs(h - water[cells[n].k]) > 1.5f) continue; // not over a dam
                            sum += h;
                            count++;
                        }
                    next[n] = sum / count;
                });
                for (int n = 0; n < cells.Length; n++) water[cells[n].k] = next[n];
            }
        }

        // The banks need to know the water height too.
        void SpreadWater()
        {
            for (int pass = 0; pass < 4; pass++)
            {
                float[] before = (float[])water.Clone();
                for (int j = 1; j < waterRows - 1; j++)
                    for (int i = 1; i < waterColumns - 1; i++)
                    {
                        int k = j * waterColumns + i, count = 0;
                        if (!float.IsNaN(before[k])) continue;
                        float sum = 0f;
                        for (int y = -1; y <= 1; y++)
                            for (int x = -1; x <= 1; x++)
                            {
                                float h = before[k + y * waterColumns + x];
                                if (float.IsNaN(h)) continue;
                                sum += h;
                                count++;
                            }
                        if (count > 0) water[k] = sum / count;
                    }
            }
        }

        // Digs the beds and makes sure the land beside the water is higher than the water.
        void Dig(float[] shore)
        {
            Parallel.For(0, rows, j =>
            {
                for (int i = 0; i < columns; i++)
                {
                    int k = j * columns + i;
                    if (inside[k] == 0 && shore[k] >= Shore) continue;
                    if (Away(At(i, j)) <= 0f) continue;
                    float level = Level(i, j), d = shore[k];
                    if (float.IsNaN(level)) continue;
                    if (inside[k] > 0) heights[k] = level - (inside[k] == 1 ? 0.9f : 2.2f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 7f)) - 0.05f;
                    else
                    {
                        float land = Mathf.Max(heights[k], level + 0.7f);
                        // Beside the old map this bank would end in a sudden step across E Cross St. Let it run out slowly.
                        if (d > Bank && Away(At(i, j)) < 100f) land = Mathf.Lerp(land, heights[k], Mathf.SmoothStep(0f, 1f, (d - Bank) / (Shore - Bank)));
                        heights[k] = Mathf.Lerp(level, land, Mathf.SmoothStep(0f, 1f, d / 6.5f));
                    }
                }
            });
        }

        // The water height at a point of the fine grid, from whichever corners know it.
        float Level(int i, int j)
        {
            int x = Mathf.Min(i / Step, waterColumns - 2), y = Mathf.Min(j / Step, waterRows - 2);
            float u = i / (float)Step - x, v = j / (float)Step - y, sum = 0f, total = 0f;
            for (int n = 0; n < 4; n++)
            {
                float h = water[(y + n / 2) * waterColumns + x + n % 2];
                if (float.IsNaN(h)) continue;
                float weight = (n % 2 == 0 ? 1f - u : u) * (n / 2 == 0 ? 1f - v : v) + 1e-4f;
                sum += h * weight;
                total += weight;
            }
            return total > 0f ? sum / total : float.NaN;
        }

        // A square is wet when any of its ground is under water. One more square all around hides the edge under the land.
        bool[] FindWet()
        {
            var under = new bool[waterColumns * waterRows];
            Parallel.For(0, waterRows - 1, y =>
            {
                for (int x = 0; x < waterColumns - 1; x++)
                    for (int j = 0; j <= Step && !under[y * waterColumns + x]; j++)
                        for (int i = 0; i <= Step; i++)
                        if (UnderWater(x * Step + i, y * Step + j)) { under[y * waterColumns + x] = true; break; }
            });
            var result = new bool[under.Length];
            for (int y = 1; y < waterRows - 2; y++)
                for (int x = 1; x < waterColumns - 2; x++)
                {
                    int k = y * waterColumns + x;
                    bool near = false;
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++) near |= under[k + j * waterColumns + i];
                    result[k] = near && !float.IsNaN(water[k]) && !float.IsNaN(water[k + 1]) && !float.IsNaN(water[k + waterColumns]) && !float.IsNaN(water[k + waterColumns + 1]);
                }
            return result;
        }

        /// <summary>The downloaded heights, in metres above sea level.</summary>
        class RealHeights
        {
            const int Columns = MapDownload.HeightColumns, Rows = MapDownload.HeightRows;
            readonly float[] heights = new float[Columns * Rows];

            public RealHeights()
            {
                const int tiles = MapDownload.HeightTiles, w = Columns / tiles, h = Rows / tiles;
                var part = new float[w * h];
                for (int y = 0; y < tiles; y++)
                    for (int x = 0; x < tiles; x++)
                    {
                        Buffer.BlockCopy(File.ReadAllBytes($"{MapDownload.Folder}heights_{x}_{y}.f32"), 0, part, 0, w * h * 4);
                        for (int j = 0; j < h; j++) Array.Copy(part, j * w, heights, (y * h + j) * Columns + x * w, w);
                    }
                // Softens ditches and other small bumps, about 5 m wide.
                float[] soft = new float[heights.Length];
                Blur(heights, soft, 1);
                Blur(soft, heights, Columns);
            }

            static void Blur(float[] from, float[] to, int step) => Parallel.For(0, Rows, j =>
            {
                for (int k = j * Columns; k < (j + 1) * Columns; k++)
                {
                    float before = k - step >= 0 ? from[k - step] : from[k], after = k + step < from.Length ? from[k + step] : from[k];
                    to[k] = from[k] * 0.5f + (before + after) * 0.25f;
                }
            });

            public float At(Vector2 p)
            {
                double x = (RawMap.Longitude(p.x) - MapDownload.HeightWest) / (MapDownload.HeightEast - MapDownload.HeightWest) * Columns - 0.5;
                double y = (MapDownload.HeightNorth - RawMap.Latitude(p.y)) / (MapDownload.HeightNorth - MapDownload.HeightSouth) * Rows - 0.5;
                x = Math.Max(0, Math.Min(Columns - 1.001, x));
                y = Math.Max(0, Math.Min(Rows - 1.001, y));
                int i = (int)x, j = (int)y, k = j * Columns + i;
                return Mathf.Lerp(Mathf.Lerp(heights[k], heights[k + 1], (float)(x - i)), Mathf.Lerp(heights[k + Columns], heights[k + Columns + 1], (float)(x - i)), (float)(y - j));
            }
        }
    }
}
