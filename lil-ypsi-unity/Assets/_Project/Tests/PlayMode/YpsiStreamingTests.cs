using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks loading and unloading the map in chunks, and jumping all over the city and township.</summary>
    public class YpsiStreamingTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        static MapChunk Read(Vector2Int cell) => MapChunk.Read(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Chunks", MapChunk.FileName(cell))));

        IEnumerable<Vector2Int> ReadyCells => streamer.Manifest.Cells().Where(streamer.IsReady);

        [UnityTest]
        public IEnumerator OnlyLoadsWhatIsNear()
        {
            Assert.Greater(streamer.Manifest.Cells().Count, 1000);
            Assert.That(streamer.Ready, Is.InRange(20, 40));
            var at = new Vector2(body.position.x, body.position.z);
            foreach (Vector2Int c in ReadyCells) Assert.Less(Vector2.Distance((c + Vector2.one * 0.5f) * MapChunk.Size, at), 1200f);
            Assert.AreEqual(streamer.Ready, streamer.transform.childCount);
            yield return null;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryJumpLandsOnTheRoadAndDrives()
        {
            Assert.AreEqual(9, streamer.Manifest.spots.Length);
            var wrong = new List<string>();
            foreach (MapManifest.Spot spot in streamer.Manifest.spots)
            {
                streamer.Jump(spot);
                yield return MapToLoad();
                yield return Hold(1f);
                var at = new Vector2(body.position.x, body.position.z);
                Assert.Less(Vector2.Distance(at, new Vector2(spot.x, spot.z)), 0.5f, spot.name);
                Assert.AreEqual(4, car.WheelsOnGround, spot.name);
                Assert.AreEqual("Roads", SurfaceAt(at).collider.name, spot.name);
                Photo("jump_" + spot.name.Replace(" ", "_").ToLower());
                CheckRoads(spot.name, wrong);
                CheckSeams(spot.name, wrong);
                Vector3 from = body.position;
                yield return Hold(3f, Key.W);
                Assert.Greater(Vector3.Distance(from, body.position), 15f, spot.name);
                Assert.Greater(body.transform.up.y, 0.9f, spot.name);
                Assert.Less(streamer.InMemory, 45, spot.name);
                Press();
            }
            Assert.IsEmpty(wrong);
        }

        // Every road in the loaded chunks: solid, at the right height, with no grass on it and room to drive through.
        void CheckRoads(string where, List<string> wrong)
        {
            int before = wrong.Count, spots = 0;
            foreach (MapChunk chunk in ReadyCells.Select(Read))
                foreach (MapChunk.Strip road in chunk.roads)
                    for (int i = 1; i < road.points.Length; i++)
                    {
                        Vector2 a = road.points[i - 1], along = road.points[i] - a, side = new Vector2(along.y, -along.x).normalized * (road.width * 0.42f);
                        for (float s = 1f, length = along.magnitude; s < length; s += 4f)
                            foreach (int across in new[] { -1, 0, 1 })
                            {
                                Vector2 p = a + along * (s / length) + side * across;
                                float y = chunk.HeightOn(road.bridge, p);
                                spots++;
                                string found = null;
                                if (!Physics.Raycast(new Vector3(p.x, y + 0.6f, p.y), Vector3.down, out RaycastHit hit, 1.2f)) found = "nothing";
                                else if (hit.collider.name != "Roads" && Mathf.Abs(hit.point.y - y) > 0.25f) found = hit.collider.name;
                                else if (Physics.Raycast(new Vector3(p.x, y + 0.6f, p.y), Vector3.up, out RaycastHit above, 1.4f) && above.collider.name is "Deck" or "Pier" or "Wall") found = $"{above.collider.name} {above.distance + 0.6f:F1} m above";
                                // The public map draws a few buildings right up against the edge of a road. Never across the middle.
                                if (across != 0 && found != null && found.StartsWith("Buildings")) found = null;
                                if (found != null && wrong.Count - before < 12) wrong.Add($"{where}: {found} at {p}, bridge {road.bridge}");
                            }
                    }
            Debug.Log($"[Stream] {where}: {streamer.Ready} chunks, {spots} road spots checked, {wrong.Count - before} wrong");
        }

        // The ground must be the same height on both sides of a chunk border.
        void CheckSeams(string where, List<string> wrong)
        {
            var ready = new HashSet<Vector2Int>(ReadyCells);
            foreach (Vector2Int c in ready)
                foreach (Vector2Int next in new[] { Vector2Int.right, Vector2Int.up })
                {
                    if (!ready.Contains(c + next)) continue;
                    Collider here = Grass(c), there = Grass(c + next);
                    Vector2 corner = (Vector2)(c + next) * MapChunk.Size, along = next.x == 1 ? Vector2.up : Vector2.right;
                    for (float s = 1f; s < MapChunk.Size; s += 7f)
                    {
                        Vector2 p = corner + along * s;
                        Vector2 a = p - (Vector2)next * 0.01f, b = p + (Vector2)next * 0.01f;
                        if (here.Raycast(Down(a), out RaycastHit first, 400f) && there.Raycast(Down(b), out RaycastHit second, 400f) && Mathf.Abs(first.point.y - second.point.y) < 0.06f) continue;
                        wrong.Add($"{where}: ground does not join at {p}");
                        break;
                    }
                }

            Collider Grass(Vector2Int c) => streamer.transform.Find($"Chunk {c.x},{c.y}/Grass {c.x},{c.y}").GetComponent<Collider>();
            Ray Down(Vector2 p) => new(new Vector3(p.x, 200f, p.y), Vector3.down);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator MemoryStaysFlat()
        {
            int first = 0;
            for (int round = 0; round < 3; round++)
            {
                foreach (int i in new[] { 0, 4, 1 })
                {
                    streamer.Jump(streamer.Manifest.spots[i]);
                    yield return MapToLoad();
                }
                yield return null;
                int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                Debug.Log($"[Stream] round {round + 1}: {meshes} meshes, {streamer.InMemory} chunks, longest step {streamer.LongestStep:F0} ms");
                if (round == 0) first = meshes;
                else Assert.LessOrEqual(meshes, first + 5);
            }
        }

        [UnityTest]
        public IEnumerator DrivingLoadsAheadAndUnloadsBehind()
        {
            var before = new HashSet<Vector2Int>(ReadyCells);
            streamer.Hurry = false; // at the speed the game does it
            for (float x = 0f; x < 1500f; x += 60f)
            {
                // Two seconds at top speed, squeezed into a few frames each.
                Vector2 p = new(body.position.x + 60f, -15f);
                body.position = new Vector3(p.x, 60f, p.y);
                body.linearVelocity = Vector3.zero;
                float until = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < until) { body.linearVelocity = Vector3.zero; yield return null; }
                Assert.IsFalse(streamer.Covered, $"the loading screen came up at {p}");
            }
            streamer.Hurry = true;
            yield return MapToLoad();
            Assert.IsTrue(before.Any(c => !streamer.IsReady(c)), "nothing was unloaded");
            Assert.Less(streamer.InMemory, 45);
        }

        [UnityTest]
        public IEnumerator DrivingIntoFordLakeStartsOver()
        {
            streamer.Jump(streamer.Manifest.spots.First(s => s.name == "Ford Lake"));
            yield return MapToLoad();
            yield return Hold(0.5f);
            Vector3 start = body.position;
            Vector2 lake = default;
            float level = 0f;
            bool found = false;
            for (float d = 40f; d < 400f && !found; d += 10f)
                for (int k = 0; k < 16 && !found; k++)
                {
                    lake = new Vector2(start.x, start.z) + (Vector2)(Quaternion.Euler(0f, 0f, k * 22.5f) * Vector2.right) * d;
                    MapChunk chunk = streamer.ChunkAt(new Vector3(lake.x, 0f, lake.y));
                    found = chunk != null && chunk.WaterAt(lake, out level) && chunk.Ground(lake) < level - 2f;
                }
            Assert.IsTrue(found, "no lake here");
            body.position = new Vector3(lake.x, level + 1f, lake.y);
            body.linearVelocity = Vector3.zero;
            yield return Hold(3f);
            Assert.Less(Vector3.Distance(start, body.position), 3f);
        }

        [UnityTest]
        public IEnumerator MenuOpensWithTAndJumpsFromOnFoot()
        {
            var menu = Object.FindAnyObjectByType<JumpMenu>();
            var player = Object.FindAnyObjectByType<GetInAndOut>();
            Assert.IsFalse(menu.Open);
            yield return Hold(0.1f, Key.E);
            yield return Hold(0.4f);
            Assert.IsTrue(player.Walking);
            yield return Hold(0.1f, Key.T);
            yield return Hold(0.7f);
            Assert.IsTrue(menu.Open);
            Assert.IsFalse(Object.FindAnyObjectByType<MouseLook>(FindObjectsInactive.Include).enabled);
            yield return Hold(0.1f, Key.T);
            yield return Hold(0.1f);
            Assert.IsFalse(menu.Open);
            yield return Hold(0.1f, Key.T);
            yield return Hold(0.1f);
            menu.Buttons[2].onClick.Invoke();
            yield return MapToLoad();
            Assert.IsFalse(menu.Open);
            Assert.IsFalse(player.Walking);
            Assert.Less(body.position.x, -3000f);
            Assert.Less(Vector3.Distance(Camera.main.transform.position, body.position), 12f);
            yield return Hold(0.1f, Key.T);
            yield return Hold(0.1f);
            yield return Hold(0.1f, Key.Digit2);
            yield return MapToLoad();
            yield return Hold(0.5f);
            Assert.Less(new Vector2(body.position.x, body.position.z).magnitude, 30f);
        }

        [UnityTest]
        public IEnumerator WaterTowerShowsFromFarAway()
        {
            var tower = GameObject.Find("Water Tower").transform;
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.farClipPlane = 6000f;
            eye.fieldOfView = 40f;
            eye.transform.position = new Vector3(-420f, 45f, -200f);
            eye.transform.LookAt(tower.position + Vector3.up * 25f);
            yield return null;
            Photo("far_water_tower_800", eye);
            eye.transform.position = new Vector3(100f, 60f, -300f);
            eye.transform.LookAt(tower.position + Vector3.up * 25f);
            Photo("far_water_tower_1300", eye);
            Assert.Greater(Camera.main.farClipPlane, 5000f);
        }
    }
}
