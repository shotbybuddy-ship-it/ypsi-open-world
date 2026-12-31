using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that the Water Tower and Signal Tower are in place, the right size and solid.</summary>
    public class YpsiLandmarksTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 1300f;

        [UnityTest]
        public IEnumerator TowersAreInPlaceAndTheRightSize()
        {
            Bounds water = GameObject.Find("Water Tower").GetComponent<Collider>().bounds;
            Assert.AreEqual(44.8f, water.max.y - GameObject.Find("Water Tower").transform.position.y, 1.5f); // 147 feet
            Assert.AreEqual(-1218.5f, water.center.x, 1f);
            Assert.AreEqual(-58.25f, water.center.z, 1f);
            Assert.Greater(GameObject.Find("Signal Tower").GetComponent<Collider>().bounds.size.y, 5f);

            Transform tower = GameObject.Find("Water Tower").transform;
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.farClipPlane = 2000f;
            eye.transform.position = tower.position + new Vector3(62f, 3f, 24f);
            eye.transform.LookAt(tower.position + Vector3.up * 21f);
            Photo("landmark_water_tower", eye);
            Transform signal = GameObject.Find("Signal Tower").transform;
            eye.transform.position = signal.position + new Vector3(-14f, 4f, -10f);
            eye.transform.LookAt(signal.position + Vector3.up * 4f);
            Photo("landmark_signal_tower", eye);
            yield return null;
        }

        // The stone wall and two metres around it: grass or footpath, never a street.
        [UnityTest]
        public IEnumerator WaterTowerStandsOnItsIsland()
        {
            Vector3 tower = GameObject.Find("Water Tower").transform.position;
            var middle = new Vector2(tower.x, tower.z);
            var streets = new HashSet<string>();
            for (int k = 0; k < 72; k++)
            {
                Vector2 way = Quaternion.Euler(0f, 0f, k * 5f) * Vector2.right;
                for (float d = 0f; d <= 10.8f; d += 0.6f)
                {
                    string under = SurfaceAt(middle + way * d).collider.name;
                    Assert.IsTrue(under.StartsWith("Grass") || under.StartsWith("Sidewalks"), $"{under} {d:F1} m from the middle of the tower");
                }
                // Streets on all three sides, so it really is the island.
                for (float d = 11f; d < 45f; d += 1f)
                    if (SurfaceAt(middle + way * d).collider.name == "Roads") { streets.Add(streamer.NamesAt(SurfaceAt(middle + way * d).point).street); break; }
            }
            Assert.That(streets, Is.SupersetOf(new[] { "Cross St", "Washtenaw Ave", "Summit St" }), string.Join(", ", streets));

            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.farClipPlane = 2000f;
            eye.transform.position = tower + new Vector3(5f, 95f, -50f);
            eye.transform.LookAt(tower);
            Photo("landmark_water_tower_above", eye);
            eye.transform.position = tower + new Vector3(60f, 14f, 30f);
            eye.transform.LookAt(tower + Vector3.up * 12f);
            Photo("landmark_water_tower_summit", eye);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WaterTowerStopsTheCar()
        {
            Vector3 tower = GameObject.Find("Water Tower").transform.position;
            Place(new Vector2(tower.x, tower.z + 28f), Vector2.down);
            yield return Hold(4f, Key.W);
            float gap = Vector2.Distance(new Vector2(body.position.x, body.position.z), new Vector2(tower.x, tower.z));
            Assert.Greater(gap, 8f);
            Assert.Less(gap, 16f);
        }
    }
}
