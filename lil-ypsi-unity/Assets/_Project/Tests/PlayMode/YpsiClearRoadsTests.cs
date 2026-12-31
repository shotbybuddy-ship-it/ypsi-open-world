using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>
    /// Reads every chunk of the map and builds its roads the way the game does. Then checks that no water
    /// lies on them and that no tree or streetlight stands on them.
    /// </summary>
    public class YpsiClearRoadsTests
    {
        const float Asphalt = 0.05f, Square = 10f;
        const float BelowRoad = 0.15f; // water closer under a road than this could flicker through it from far away
        const float TreeFromCurb = 1.6f, LampFromCurb = 0.7f; // metres from the asphalt to the middle of a trunk or pole

        static Dictionary<Vector2Int, MapChunk> map;
        static List<(Vector3 a, Vector3 b, Vector3 c)> asphalt;

        [OneTimeSetUp]
        public void ReadTheMap()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Chunks");
            Vector2Int[] cells = JsonUtility.FromJson<MapManifest>(File.ReadAllText(Path.Combine(folder, "manifest.json"))).Cells().ToArray();
            map = cells.AsParallel().Select(c => MapChunk.Read(File.ReadAllBytes(Path.Combine(folder, MapChunk.FileName(c))))).ToDictionary(c => c.cell);
            asphalt = new List<(Vector3, Vector3, Vector3)>();
            foreach (MapChunk chunk in map.Values)
            {
                var roads = new RoadMeshBuilder();
                foreach (MapChunk.Strip s in chunk.roads) roads.Road(s.points, s.width, s.roundStart, s.roundEnd, p => chunk.HeightOn(s.bridge, p) + Asphalt);
                foreach (MapChunk.Strip s in chunk.runways) roads.Road(s.points, s.width, s.roundStart, s.roundEnd, p => chunk.Surface(p) + Asphalt);
                Mesh mesh = roads.ToMesh("Roads");
                if (mesh == null) continue;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3) asphalt.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]]));
                Object.DestroyImmediate(mesh);
            }
            Debug.Log($"[Clear] {map.Count} chunks, {asphalt.Count} pieces of asphalt");
        }

        [OneTimeTearDown]
        public void Forget()
        {
            map = null;
            asphalt = null;
        }

        // The water as it is drawn, also where it is hidden under the land.
        static bool WaterDrawn(Vector2 p, out float height)
        {
            height = 0f;
            if (!map.TryGetValue(MapChunk.CellAt(p), out MapChunk chunk) || chunk.water == null) return false;
            const int squares = MapChunk.WaterSquares, points = MapChunk.WaterPoints;
            Vector2 at = (p - chunk.Corner) / MapChunk.WaterSpacing;
            int x = Mathf.Clamp((int)at.x, 0, squares - 1), y = Mathf.Clamp((int)at.y, 0, squares - 1), k = y * points + x;
            if (!chunk.water[y * squares + x]) return false;
            float u = at.x - x, v = at.y - y;
            height = Mathf.Lerp(Mathf.Lerp(chunk.waterHeights[k], chunk.waterHeights[k + 1], u), Mathf.Lerp(chunk.waterHeights[k + points], chunk.waterHeights[k + points + 1], u), v) * 0.01f;
            return true;
        }

        [Test]
        public void WaterIsNeverOnARoad()
        {
            var wrong = new Dictionary<Vector2Int, (float over, Vector3 at, int count, bool wet)>();
            foreach ((Vector3 a, Vector3 b, Vector3 c) in asphalt)
                foreach (Vector3 p in new[] { a, b, c, (a + b + c) / 3f })
                {
                    var flat = new Vector2(p.x, p.z);
                    if (!WaterDrawn(flat, out float water) || water < p.y - BelowRoad) continue;
                    Vector2Int key = Vector2Int.FloorToInt(flat / 60f);
                    wrong.TryGetValue(key, out var worst);
                    bool wet = worst.wet || map[MapChunk.CellAt(flat)].Ground(flat) < water;
                    wrong[key] = worst.count == 0 || water - p.y > worst.over ? (water - p.y, p, worst.count + 1, wet) : (worst.over, worst.at, worst.count + 1, wet);
                }
            foreach (var w in wrong.Values.OrderByDescending(w => w.over)) Debug.Log($"[Clear] water {w.over:F2} m over the road at {w.at}, {w.count} spots, {(w.wet ? "ground is under water" : "ground is dry")}");
            Assert.AreEqual(0, wrong.Count, "places with water on a road");
        }

        [Test]
        public void NoTreeOrLampStandsOnARoad()
        {
            var squares = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < asphalt.Count; i++)
            {
                (Vector3 a, Vector3 b, Vector3 c) = asphalt[i];
                Vector3 low = Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * 2f, high = Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * 2f;
                for (int x = Mathf.FloorToInt(low.x / Square); x <= Mathf.FloorToInt(high.x / Square); x++)
                    for (int y = Mathf.FloorToInt(low.z / Square); y <= Mathf.FloorToInt(high.z / Square); y++)
                    {
                        if (!squares.TryGetValue((x, y), out List<int> list)) squares[(x, y)] = list = new List<int>();
                        list.Add(i);
                    }
            }
            int count = 0, on = 0, close = 0;
            foreach (CityScenery.Spot s in map.Values.SelectMany(c => c.scenery))
            {
                count++;
                if (!squares.TryGetValue((Mathf.FloorToInt(s.position.x / Square), Mathf.FloorToInt(s.position.z / Square)), out List<int> near)) continue;
                var p = new Vector2(s.position.x, s.position.z);
                float away = near.Min(i => Away(p, asphalt[i]));
                if (away >= (s.kind < 5 ? TreeFromCurb : LampFromCurb)) continue;
                if (away <= 0f) on++;
                if (close++ < 25) Debug.Log($"[Clear] kind {s.kind} is {away:F2} m from the asphalt at {s.position}");
            }
            Debug.Log($"[Clear] {count} trees and lamps, {on} on a road, {close} too close to one");
            Assert.AreEqual(0, close, "trees or lamps on a road, or too close to it");
        }

        // Metres from a spot to a triangle, seen from above. Zero is on it.
        static float Away(Vector2 p, (Vector3 a, Vector3 b, Vector3 c) t)
        {
            Vector2 a = new(t.a.x, t.a.z), b = new(t.b.x, t.b.z), c = new(t.c.x, t.c.z);
            float ab = Side(a, b), bc = Side(b, c), ca = Side(c, a);
            if (ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f) return 0f;
            return Mathf.Min(Line(a, b), Mathf.Min(Line(b, c), Line(c, a)));

            float Side(Vector2 from, Vector2 to) => (to.x - from.x) * (p.y - from.y) - (to.y - from.y) * (p.x - from.x);
            float Line(Vector2 from, Vector2 to)
            {
                Vector2 along = to - from;
                return Vector2.Distance(from + along * Mathf.Clamp01(Vector2.Dot(p - from, along) / Mathf.Max(along.sqrMagnitude, 1e-6f)), p);
            }
        }
    }
}
