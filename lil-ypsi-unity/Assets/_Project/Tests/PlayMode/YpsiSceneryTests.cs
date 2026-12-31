using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that trees and streetlights stand in sensible places and that trunks are solid.</summary>
    public class YpsiSceneryTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 2300f;

        [UnityTest]
        public IEnumerator TreesAndLampsStandOnGrassClearOfEverything()
        {
            var scenery = AssetDatabase.LoadAssetAtPath<CityScenery>("Assets/_Project/Data/Ypsi/YpsiScenery.asset");
            Assert.Greater(scenery.spots.Count(s => s.kind < 5), 1500);
            Assert.Greater(scenery.spots.Count(s => s.kind >= 5), 400);
            var bad = new List<string>();
            foreach (CityScenery.Spot spot in scenery.spots)
            {
                // Apart from its own trunk, the first thing from above must be the grass it stands on, not a roof, road or sidewalk.
                Vector3 p = spot.position;
                if (!Physics.Raycast(new Vector3(p.x, 150f, p.z), Vector3.down, out RaycastHit hit, 300f, ~(1 << TreeTrunks.Layer))) bad.Add($"{p}: nothing");
                else if (!hit.collider.name.StartsWith("Grass")) bad.Add($"{p}: {hit.collider.name}");
                else if (Mathf.Abs(hit.point.y - p.y) > 0.35f) bad.Add($"{p}: {hit.point.y - p.y:F2} m off the ground");
            }
            Assert.IsEmpty(bad);
            yield return null;
        }

        // Every tree in the loaded chunks has a trunk to bump into, right where it is drawn. Streetlights do not, yet.
        [UnityTest]
        public IEnumerator EveryTrunkIsSolidAndPolesAreNot()
        {
            yield return new WaitForFixedUpdate();
            var spots = AssetDatabase.LoadAssetAtPath<CityScenery>("Assets/_Project/Data/Ypsi/YpsiScenery.asset").spots;
            var wrong = new List<string>();
            foreach (CityScenery.Spot spot in spots)
            {
                bool solid = Physics.CheckSphere(spot.position + Vector3.up * 0.6f, 0.05f, 1 << TreeTrunks.Layer);
                if (solid != spot.kind < 5) wrong.Add($"kind {spot.kind} at {spot.position} solid: {solid}");
            }
            Assert.IsEmpty(wrong.Take(20));
        }

        // At full speed into a street tree: the car must stop at the trunk, not come out behind it.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator CarsHitTreesInsteadOfPassingThrough()
        {
            var spots = AssetDatabase.LoadAssetAtPath<CityScenery>("Assets/_Project/Data/Ypsi/YpsiScenery.asset").spots;
            int tried = 0;
            foreach (float speed in new[] { 8f, 18f, 30f })
                foreach (int kind in new[] { 0, 1, 2, 3 })
                {
                    // One with nothing but flat grass around it, and a clear run at it.
                    CityScenery.Spot tree = default;
                    Vector3 way = default;
                    foreach (CityScenery.Spot s in spots.Where(s => s.kind == kind).Skip(tried * 7))
                    {
                        way = Enumerable.Range(0, 8).Select(k => Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward).FirstOrDefault(d =>
                            !Physics.SphereCast(s.position + Vector3.up * 1.6f - d * 13f, 1.1f, d, out _, 11.5f) && !Physics.CheckSphere(s.position + Vector3.up * 1.6f - d * 13f, 1.2f)
                            && Enumerable.Range(0, 7).All(n => Mathf.Abs(SurfaceAt(new Vector2(s.position.x, s.position.z) - new Vector2(d.x, d.z) * (n * 2f)).point.y - s.position.y) < 0.35f));
                        if (way == default) continue;
                        tree = s;
                        break;
                    }
                    Assert.AreNotEqual(Vector3.zero, way, $"no clear tree of kind {kind}");
                    tried++;
                    Vector3 from = tree.position - way * 9f;
                    Place(new Vector2(from.x, from.z), new Vector2(way.x, way.z));
                    Press();
                    yield return new WaitForFixedUpdate();
                    body.linearVelocity = way * speed;
                    float until = Time.time + 1.6f, furthest = float.MinValue;
                    Vector3 across = Vector3.Cross(Vector3.up, way);
                    while (Time.time < until)
                    {
                        Vector3 off = body.position - tree.position;
                        if (Mathf.Abs(Vector3.Dot(off, across)) < 0.7f) furthest = Mathf.Max(furthest, Vector3.Dot(off, way));
                        yield return new WaitForFixedUpdate();
                    }
                    // The middle of the car stays half a car length short of the trunk.
                    Assert.Less(furthest, -1.2f, $"went through a tree of kind {kind} at {speed} m/s, {tree.position}");
                    Assert.Greater(furthest, -4f, $"never reached the tree of kind {kind} at {speed} m/s, {tree.position}");
                }
        }

        [UnityTest]
        public IEnumerator SceneryIsDrawn()
        {
            var drawer = Object.FindAnyObjectByType<SceneryDrawer>();
            yield return null;
            Debug.Log($"[Streets] {drawer.Drawn} trees and lamps drawn at the start");
            Assert.Greater(drawer.Drawn, 100);

            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 55f;
            eye.farClipPlane = 3000f;
            Look("scenery_depot_town", new Vector2(-40f, -22f), 1.7f, new Vector2(30f, -4f), 3f);
            Look("scenery_homes", new Vector2(-700f, -160f), 14f, new Vector2(-760f, -110f), 2f);
            Look("scenery_street", new Vector2(-640f, -196f), 2f, new Vector2(-760f, -110f), 4f);
            Look("scenery_michigan_ave", new Vector2(-330f, -551f), 1.7f, new Vector2(-400f, -545f), 5f);
            Look("scenery_city", new Vector2(-330f, -900f), 170f, new Vector2(-330f, -500f), 0f);

            void Look(string name, Vector2 from, float up, Vector2 at, float atUp)
            {
                eye.transform.position = SurfaceAt(from).point + Vector3.up * up;
                eye.transform.LookAt(SurfaceAt(at).point + Vector3.up * atUp);
                Photo(name, eye);
            }
        }
    }
}
