using System.Collections;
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

        [UnityTest]
        public IEnumerator TowersAreInPlaceAndTheRightSize()
        {
            Bounds water = GameObject.Find("Water Tower").GetComponent<Collider>().bounds;
            Assert.AreEqual(44.8f, water.max.y - GameObject.Find("Water Tower").transform.position.y, 1.5f); // 147 feet
            Assert.AreEqual(-1206f, water.center.x, 1f);
            Assert.AreEqual(-57f, water.center.z, 1f);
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

        [UnityTest]
        public IEnumerator WaterTowerStopsTheCar()
        {
            Vector3 tower = GameObject.Find("Water Tower").transform.position;
            body.position = tower + new Vector3(0f, 0.8f, 28f);
            body.rotation = Quaternion.LookRotation(Vector3.back);
            yield return Hold(4f, Key.W);
            float gap = Vector2.Distance(new Vector2(body.position.x, body.position.z), new Vector2(tower.x, tower.z));
            Assert.Greater(gap, 8f);
            Assert.Less(gap, 16f);
        }
    }
}
